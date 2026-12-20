using System.Globalization;

namespace EPMS.Application.Scoring;

/// <summary>
/// Safe KPI formula evaluator (v2.0 Phase 0): recursive-descent parser/evaluator over a whitelisted
/// variable set — no arbitrary code execution, no reflection, bounded input length. Grammar:
///   expr    := term (('+'|'-') term)*
///   term    := factor (('*'|'/'|'%') factor)*
///   factor  := ('-'|'+') factor | primary
///   primary := number | ident | ident '(' expr (',' expr)* ')' | '(' expr ')'
///   compare := expr (('>'|'<'|'>='|'<='|'=='|'!=') expr)?  (returns 1/0) — via ternary-free design:
/// Comparisons are supported by <see cref="EvaluateCondition"/> too.
/// Variables (case-insensitive): actual, target, annualTarget, baseline, volume, numerator, denominator,
/// weight, daysElapsed, daysTotal. Functions: min, max, abs, round(x[,dp]), coalesce(a,b), clamp(x,lo,hi).
/// Division by zero yields null (NOT_REPORTED semantics — never fabricates a score).
/// </summary>
public static class FormulaEvaluator
{
    public const int MaxExpressionLength = 500;

    public sealed record FormulaVariableSet(
        decimal? Actual = null, decimal? Target = null, decimal? AnnualTarget = null,
        decimal? Baseline = null, decimal? Volume = null, decimal? Numerator = null,
        decimal? Denominator = null, decimal? Weight = null, decimal? DaysElapsed = null, decimal? DaysTotal = null);

    /// <summary>Parse + evaluate. Returns null when any referenced variable is missing or a division by zero occurs.</summary>
    public static decimal? Evaluate(string? expression, FormulaVariableSet vars)
    {
        if (string.IsNullOrWhiteSpace(expression)) return null;
        if (expression.Length > MaxExpressionLength) throw new FormulaException("Expression exceeds maximum length.");
        var parser = new Parser(expression, vars);
        var value = parser.ParseComparison();
        parser.SkipWs();
        if (!parser.AtEnd) throw new FormulaException($"Unexpected character at position {parser.Pos}: '{parser.Peek}'.");
        return value;
    }

    /// <summary>Structural validation without data (variables/functions must be known). Returns error list (empty = valid).</summary>
    public static IReadOnlyList<string> Validate(string? expression)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(expression)) { errors.Add("Formula expression is empty."); return errors; }
        if (expression.Length > MaxExpressionLength) { errors.Add("Formula expression exceeds maximum length."); return errors; }
        try
        {
            // Probe with a full set of dummy variables so unknown identifiers surface as errors.
            var probe = new FormulaVariableSet(1m, 1m, 1m, 1m, 1m, 1m, 1m, 1m, 1m, 1m);
            Evaluate(expression, probe);
        }
        catch (FormulaException ex) { errors.Add(ex.Message); }
        catch (Exception ex) { errors.Add(ex.Message); }
        return errors;
    }

    public sealed class FormulaException(string message) : Exception(message);

    private sealed class Parser(string text, FormulaVariableSet v)
    {
        public int Pos { get; private set; }
        public char Peek => Pos < text.Length ? text[Pos] : '\0';
        public bool AtEnd => Pos >= text.Length;

        public void SkipWs() { while (Pos < text.Length && char.IsWhiteSpace(text[Pos])) Pos++; }

        public decimal? ParseComparison()
        {
            var left = ParseAdditive();
            SkipWs();
            string? op = null;
            if (Match(">=")) op = ">="; else if (Match("<=")) op = "<=";
            else if (Match("==")) op = "=="; else if (Match("!=")) op = "!=";
            else if (Match(">")) op = ">"; else if (Match("<")) op = "<";
            if (op is null) return left;
            var right = ParseAdditive();
            if (left is null || right is null) return null;
            bool r = op switch
            {
                ">" => left.Value > right.Value,
                "<" => left.Value < right.Value,
                ">=" => left.Value >= right.Value,
                "<=" => left.Value <= right.Value,
                "==" => left.Value == right.Value,
                "!=" => left.Value != right.Value,
                _ => false
            };
            return r ? 1m : 0m;
        }

        private decimal? ParseAdditive()
        {
            var acc = ParseMultiplicative();
            while (true)
            {
                SkipWs();
                if (Match("+")) { var r = ParseMultiplicative(); acc = acc is null || r is null ? null : acc.Value + r.Value; }
                else if (Match("-")) { var r = ParseMultiplicative(); acc = acc is null || r is null ? null : acc.Value - r.Value; }
                else return acc;
            }
        }

        private decimal? ParseMultiplicative()
        {
            var acc = ParseFactor();
            while (true)
            {
                SkipWs();
                if (Match("*")) { var r = ParseFactor(); acc = acc is null || r is null ? null : acc.Value * r.Value; }
                else if (Match("/")) { var r = ParseFactor(); acc = acc is null || r is null || r.Value == 0m ? null : acc.Value / r.Value; }
                else if (Match("%")) { var r = ParseFactor(); acc = acc is null || r is null || r.Value == 0m ? null : acc.Value % r.Value; }
                else return acc;
            }
        }

        private decimal? ParseFactor()
        {
            SkipWs();
            if (Match("-")) { var x = ParseFactor(); return x is null ? null : -x.Value; }
            if (Match("+")) return ParseFactor();
            return ParsePrimary();
        }

        private decimal? ParsePrimary()
        {
            SkipWs();
            if (AtEnd) throw new FormulaException("Unexpected end of expression.");
            if (Match("("))
            {
                var inner = ParseComparison();
                SkipWs();
                if (!Match(")")) throw new FormulaException($"Expected ')' at position {Pos}.");
                return inner;
            }
            if (char.IsDigit(Peek) || Peek == '.')
            {
                int start = Pos;
                while (!AtEnd && (char.IsDigit(Peek) || Peek == '.')) Pos++;
                var s = text[start..Pos];
                if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var num))
                    throw new FormulaException($"Invalid number '{s}' at position {start}.");
                return num;
            }
            if (char.IsLetter(Peek) || Peek == '_')
            {
                int start = Pos;
                while (!AtEnd && (char.IsLetterOrDigit(Peek) || Peek == '_')) Pos++;
                string name = text[start..Pos];
                SkipWs();
                if (Match("("))
                {
                    var args = new List<decimal?>();
                    SkipWs();
                    if (!Match(")"))
                    {
                        while (true)
                        {
                            args.Add(ParseComparison());
                            SkipWs();
                            if (Match(",")) continue;
                            if (Match(")")) break;
                            throw new FormulaException($"Expected ',' or ')' in function call at position {Pos}.");
                        }
                    }
                    return ApplyFunction(name, args);
                }
                return Lookup(name, start);
            }
            throw new FormulaException($"Unexpected character '{Peek}' at position {Pos}.");
        }

        private bool Match(string token)
        {
            SkipWs();
            if (Pos + token.Length <= text.Length && string.CompareOrdinal(text, Pos, token, 0, token.Length) == 0)
            { Pos += token.Length; return true; }
            return false;
        }

        private decimal? Lookup(string name, int pos) => name.ToLowerInvariant() switch
        {
            "actual" => v.Actual,
            "target" => v.Target,
            "annualtarget" => v.AnnualTarget,
            "baseline" => v.Baseline,
            "volume" => v.Volume,
            "numerator" => v.Numerator,
            "denominator" => v.Denominator,
            "weight" => v.Weight,
            "dayselapsed" => v.DaysElapsed,
            "daystotal" => v.DaysTotal,
            _ => throw new FormulaException($"Unknown variable '{name}' at position {pos}.")
        };

        private static decimal? ApplyFunction(string name, List<decimal?> args)
        {
            decimal? A(int i) => i < args.Count ? args[i] : null;
            switch (name.ToLowerInvariant())
            {
                case "min": return args.Any(a => a is null) ? null : args.Min(a => a!.Value);
                case "max": return args.Any(a => a is null) ? null : args.Max(a => a!.Value);
                case "abs": return A(0) is decimal xAbs ? Math.Abs(xAbs) : null;
                case "round":
                    {
                        if (A(0) is not decimal xRound) return null;
                        int dp = A(1) is decimal d ? (int)Math.Clamp(Math.Round(d), 0, 6) : 2;
                        return Math.Round(xRound, dp, MidpointRounding.AwayFromZero);
                    }
                case "coalesce": return A(0) ?? A(1);
                case "clamp":
                    {
                        if (A(0) is not decimal xClamp || A(1) is null || A(2) is null) return null;
                        return Math.Clamp(xClamp, A(1)!.Value, A(2)!.Value);
                    }
                default: throw new FormulaException($"Unknown function '{name}'.");
            }
        }
    }
}
