using System.Globalization;
using System.Text.RegularExpressions;
using EPMS.Domain;

namespace EPMS.Application.Scoring;

/// <summary>
/// Pure Schema v4.0 domain calculators (zero EF dependencies, unit-testable).
/// Covers org closure expansion, currency conversion, cascade formulas, scoring bands, and data-quality rule checks.
/// </summary>
public static class EnterpriseV4Calculators
{
    public sealed record ClosurePair(Guid AncestorUnitId, Guid DescendantUnitId, int Depth);

    public static List<ClosurePair> BuildOrgClosure(IEnumerable<(Guid UnitId, Guid? ParentUnitId)> units)
    {
        var list = units.ToList();
        var parentMap = list.ToDictionary(u => u.UnitId, u => u.ParentUnitId);
        var pairs = new List<ClosurePair>();

        foreach (var (unitId, _) in list)
        {
            pairs.Add(new ClosurePair(unitId, unitId, 0));
            var visited = new HashSet<Guid> { unitId };
            var cur = parentMap[unitId];
            int depth = 1;
            while (cur is Guid pid && visited.Add(pid) && parentMap.ContainsKey(pid))
            {
                pairs.Add(new ClosurePair(pid, unitId, depth++));
                cur = parentMap[pid];
            }
        }
        return pairs;
    }

    public sealed record CurrencyConversionResult(
        decimal OriginalAmount,
        decimal ConvertedAmount,
        decimal ExchangeRateUsed,
        string FromCurrency,
        string ToCurrency,
        DateTime RateDate);

    public static CurrencyConversionResult ConvertCurrency(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        DateTime asOfDate,
        IEnumerable<ExchangeRate> rates)
    {
        string from = (fromCurrency ?? "ETB").Trim().ToUpperInvariant();
        string to = (toCurrency ?? "ETB").Trim().ToUpperInvariant();
        if (from == to)
            return new CurrencyConversionResult(amount, Math.Round(amount, 4), 1m, from, to, asOfDate.Date);

        var rateList = rates.ToList();
        var direct = rateList
            .Where(r => string.Equals(r.FromCurrency, from, StringComparison.OrdinalIgnoreCase)
                     && string.Equals(r.ToCurrency, to, StringComparison.OrdinalIgnoreCase)
                     && r.RateDate.Date <= asOfDate.Date
                     && (r.EffectiveTo == null || r.EffectiveTo.Value.Date >= asOfDate.Date))
            .OrderByDescending(r => r.RateDate)
            .FirstOrDefault();

        if (direct is not null && direct.Rate > 0)
        {
            return new CurrencyConversionResult(
                amount,
                Math.Round(amount * direct.Rate, 4),
                direct.Rate,
                from,
                to,
                direct.RateDate.Date);
        }

        var inverse = rateList
            .Where(r => string.Equals(r.FromCurrency, to, StringComparison.OrdinalIgnoreCase)
                     && string.Equals(r.ToCurrency, from, StringComparison.OrdinalIgnoreCase)
                     && r.RateDate.Date <= asOfDate.Date
                     && (r.EffectiveTo == null || r.EffectiveTo.Value.Date >= asOfDate.Date))
            .OrderByDescending(r => r.RateDate)
            .FirstOrDefault();

        if (inverse is not null && inverse.Rate > 0)
        {
            decimal invRate = Math.Round(1m / inverse.Rate, 8);
            return new CurrencyConversionResult(
                amount,
                Math.Round(amount * invRate, 4),
                invRate,
                from,
                to,
                inverse.RateDate.Date);
        }

        throw new InvalidOperationException($"No active exchange rate found for {from} -> {to} as of {asOfDate:yyyy-MM-dd}.");
    }

    public static decimal EvaluateCascadeValue(
        string cascadeType,
        decimal sourceValue,
        decimal? allocationFactor,
        string? formulaExpression)
    {
        string kind = (cascadeType ?? "Copy").Trim().ToUpperInvariant();
        return kind switch
        {
            "COPY" => Math.Round(sourceValue, 4),
            "ALLOCATE" => Math.Round(sourceValue * (allocationFactor ?? 1m), 4),
            "FORMULA" => Math.Round(EvaluateSimpleSourceFormula(sourceValue, allocationFactor ?? 1m, formulaExpression), 4),
            _ => Math.Round(sourceValue, 4)
        };
    }

    private static decimal EvaluateSimpleSourceFormula(decimal source, decimal factor, string? expr)
    {
        if (string.IsNullOrWhiteSpace(expr)) return source * factor;
        string s = expr.Trim().ToUpperInvariant()
            .Replace("SOURCE", source.ToString(CultureInfo.InvariantCulture))
            .Replace("FACTOR", factor.ToString(CultureInfo.InvariantCulture))
            .Replace(" ", "");

        // Safe expression evaluation supporting + - * / over decimal literals (no dynamic compilation)
        var match = Regex.Match(s, @"^(-?\d+(?:\.\d+)?)([*/+-])(-?\d+(?:\.\d+)?)$");
        if (match.Success &&
            decimal.TryParse(match.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var left) &&
            decimal.TryParse(match.Groups[3].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var right))
        {
            return match.Groups[2].Value switch
            {
                "*" => left * right,
                "/" => right == 0 ? 0 : left / right,
                "+" => left + right,
                "-" => left - right,
                _ => source * factor
            };
        }
        return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var literal)
            ? literal
            : source * factor;
    }

    public static (decimal Score, string RagStatus, string ColorCode, string BandName) EvaluateBand(
        decimal value,
        Guid? kpiId,
        IEnumerable<ScoringBand> bands)
    {
        var all = bands.ToList();
        var kpiBands = kpiId is Guid kid ? all.Where(b => b.KpiId == kid).ToList() : new List<ScoringBand>();
        var candidates = kpiBands.Count > 0 ? kpiBands : all.Where(b => b.KpiId == null).ToList();

        var match = candidates
            .OrderBy(b => b.MinValue)
            .FirstOrDefault(b => value >= b.MinValue && value <= b.MaxValue);

        if (match is not null)
            return (match.Score, match.RagCode, match.ColorCode, match.BandName);

        string fallbackRag = value >= 90m ? "Green" : value >= 70m ? "Amber" : "Red";
        string fallbackColor = fallbackRag == "Green" ? "#059669" : fallbackRag == "Amber" ? "#D97706" : "#DC2626";
        return (Math.Round(Math.Clamp(value, 0m, 120m), 2), fallbackRag, fallbackColor, "Computed");
    }

    public static string? EvaluateValidationRule(ValidationRule rule, PerformanceActual actual)
    {
        string rt = (rule.RuleType ?? "").Trim().ToUpperInvariant();
        if (rt == "NONNEGATIVE" && actual.RawActualValue is decimal v && v < 0m)
            return $"Actual value ({v:N2}) violates rule '{rule.RuleCode}' (must be >= 0).";

        if (rt == "REQUIREDTARGET" && actual.TargetValue is null)
            return $"Target value is missing (required by rule '{rule.RuleCode}').";

        if (rt == "RANGE" && actual.AchievementPct is decimal pct)
        {
            var rangeMatch = Regex.Match(rule.Expression ?? "", @"(-?\d+(?:\.\d+)?)\s+AND\s+(-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
            decimal min = rangeMatch.Success && decimal.TryParse(rangeMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var lo) ? lo : 0m;
            decimal max = rangeMatch.Success && decimal.TryParse(rangeMatch.Groups[2].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var hi) ? hi : 200m;
            if (pct < min || pct > max)
                return $"Achievement {pct:N2}% is outside permitted range [{min:N0}%..{max:N0}%] ({rule.RuleCode}).";
        }

        return null;
    }
}
