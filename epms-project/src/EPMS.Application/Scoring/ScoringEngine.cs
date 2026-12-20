using EPMS.Domain;

namespace EPMS.Application.Scoring;

/// <summary>
/// The single pure scoring function (Spec §11). Deterministic decimal arithmetic, no IO/clock/culture.
/// Rounding happens only where the spec demands it (rating banding on ROUND_HALF_UP 2dp, DEC-11).
/// All 26 mandatory test vectors (§11.7) are covered by EPMS.Tests/ScoringEngineTests.cs.
/// </summary>
public interface IScoringEngine
{
    decimal? ComputeKpiAchievement(KpiScoreInput input);
    ScorecardResult Evaluate(IReadOnlyList<KpiScoreInput> lines, PolicySnapshot policy);
    decimal? ConsolidateUnit(decimal? direct, decimal? rollup, decimal? shared, decimal alphaDirectPct, decimal alphaRollupPct, decimal alphaSharedPct);
    decimal? ManagerScore(decimal ownDirectPct, decimal unitAccountablePct, decimal wOwnPct);
    decimal? DualTrack(decimal? results, decimal? competency, decimal? multiRater, decimal betaResultsPct, decimal betaCompetencyPct, decimal beta360Pct);
    decimal ApplyCalibration(decimal preCalibrationPct, IReadOnlyList<CalibrationAdjustmentInput> lockedAdjustments);
    int Rating(decimal scorePct);
    decimal RoundHalfUp2(decimal value);
}

public sealed class ScoringEngine : IScoringEngine
{
    private static readonly IReadOnlyDictionary<int, decimal> DefaultRubricMap = new Dictionary<int, decimal>
    {
        [1] = 40m, [2] = 70m, [3] = 90m, [4] = 100m, [5] = 115m
    };

    public decimal RoundHalfUp2(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal Clamp(decimal raw, decimal floor, decimal cap)
        => raw < floor ? floor : raw > cap ? cap : raw;

    /// <summary>Accumulate monthly series into the formal-period actual/target (Spec §11.2). Null = NOT_REPORTED.</summary>
    public (decimal? Actual, decimal? Target) Accumulate(KpiScoreInput input)
    {
        var months = input.MonthlySeries;
        if (months.Count == 0) return (input.Actual, input.Target);
        bool allReported = months.All(m => m.Reported && m.Actual.HasValue);
        switch (input.AccumulationMethod)
        {
            case ScoringCodes.CumulativeSum:
            {
                if (!allReported && !input.AllowPartialAccumulation) return (null, null);
                var used = months.Where(m => m.Reported && m.Actual.HasValue).ToList();
                return (used.Sum(m => m.Actual!.Value), used.Sum(m => m.Target ?? 0m));
            }
            case ScoringCodes.PointInTime:
            {
                var last = months[^1];
                return last.Reported && last.Actual.HasValue ? (last.Actual, last.Target ?? input.Target) : (null, null);
            }
            case ScoringCodes.WeightedAverage:
                return WeightedAverage(months);
            case ScoringCodes.PeriodRate:
            {
                var used = months.Where(m => m.Reported && m.Denominator.HasValue && m.Denominator.Value != 0m).ToList();
                if (used.Count > 0 && (!allReported && !input.AllowPartialAccumulation)) return (null, null);
                if (used.Count == 0) return WeightedAverage(months); // DEC-08 fallback
                decimal num = used.Sum(m => m.Numerator ?? 0m);
                decimal den = used.Sum(m => m.Denominator!.Value);
                return (den == 0m ? null : num / den * 100m, input.Target);
            }
            default:
                return (input.Actual, input.Target);
        }
    }

    private static (decimal? Actual, decimal? Target) WeightedAverage(IReadOnlyList<MonthInput> months)
    {
        var used = months.Where(m => m.Reported && m.Actual.HasValue && (m.Volume ?? 0m) > 0m).ToList();
        if (used.Count == 0) return (null, null);
        decimal vol = used.Sum(m => m.Volume!.Value);
        decimal actual = used.Sum(m => m.Actual!.Value * m.Volume!.Value) / vol;
        decimal target = used.Sum(m => (m.Target ?? 0m) * m.Volume!.Value) / vol;
        return (actual, target);
    }

    public decimal? ComputeKpiAchievement(KpiScoreInput input)
    {
        var (actual, target) = Accumulate(input);
        if (!input.IsReported) return null;

        decimal raw;
        switch (input.KpiType)
        {
            case ScoringCodes.HigherIsBetter:
            {
                if (!actual.HasValue || !target.HasValue || target.Value <= 0m) return null;
                if (input.IsBaselineRelative)
                {
                    decimal b = input.Baseline ?? 0m, t = target.Value, x = actual.Value;
                    if (t <= b) return null;
                    raw = x >= t ? 100m + (x - t) / (t - b) * 20m
                        : x >= b ? (x - b) / (t - b) * 100m
                        : 0m;
                }
                else raw = actual.Value / target.Value * 100m;
                break;
            }
            case ScoringCodes.LowerIsBetter:
            {
                if (!target.HasValue || !actual.HasValue) return null;
                decimal t = target.Value, x = actual.Value;
                if (t > 0m) raw = x == 0m ? input.CapPct : t / x * 100m;
                else
                {
                    if (input.PenaltyScale is not > 0m) return null;
                    raw = x == 0m ? input.ZeroTargetCreditPct : Math.Max(0m, 100m * (1m - x / input.PenaltyScale.Value));
                }
                break;
            }
            case ScoringCodes.ExactTarget:
            {
                if (!actual.HasValue || !target.HasValue || input.DeadbandInner is null || input.DeadbandOuter is null) return null;
                decimal d = input.IsPercentKpi && target.Value != 0m
                    ? Math.Abs(actual.Value - target.Value) / Math.Abs(target.Value) * 100m
                    : Math.Abs(actual.Value - target.Value);
                decimal di = input.DeadbandInner.Value, dob = input.DeadbandOuter.Value;
                raw = d <= di ? 100m
                    : d >= dob ? 0m
                    : 100m * (1m - (d - di) / (dob - di));
                break;
            }
            case ScoringCodes.MilestoneBased:
                raw = input.Milestones.Sum(m => m.WeightPct * m.FactorPct / 100m);
                break;
            case ScoringCodes.BinaryCompletion:
                raw = input.BinaryVerifiedComplete ? 100m : 0m;
                break;
            case ScoringCodes.QualitativeRubric:
            {
                if (input.RubricRating is null || !DefaultRubricMap.TryGetValue(input.RubricRating.Value, out var mapped)) return null;
                raw = mapped;
                break;
            }
            default:
                return null;
        }
        return Clamp(raw, input.FloorPct, input.CapPct);
    }

    public ScorecardResult Evaluate(IReadOnlyList<KpiScoreInput> lines, PolicySnapshot policy)
    {
        var scored = lines.OrderBy(l => l.Code, StringComparer.Ordinal)
            .Select(l => new KpiScoreLine(l.Code, ComputeKpiAchievement(l), l.WeightPct, l.IsApplicable, l.IsReported))
            .ToList();
        var applicable = scored.Where(l => l.Applicable).ToList();
        var reported = applicable.Where(l => l.AchievementPct.HasValue).ToList();
        decimal wApp = applicable.Sum(l => l.WeightPct);
        decimal wRep = reported.Sum(l => l.WeightPct);
        if (wApp == 0m)
            return new ScorecardResult(scored, null, null, null, 0m, false, "NO_APPLICABLE_KPIS");

        decimal weightedSum = reported.Sum(l => l.AchievementPct!.Value * l.WeightPct);
        decimal? provisional = wRep == 0m ? null : weightedSum / wRep;
        decimal conservative = weightedSum / wApp;
        decimal completeness = wRep / wApp * 100m;
        bool canFinalize = completeness >= policy.FinalizationCompletenessGatePct;
        return new ScorecardResult(scored, provisional, conservative,
            canFinalize ? conservative : null, completeness, canFinalize,
            canFinalize ? null : "INCOMPLETE_NOT_REPORTED");
    }

    public decimal? ConsolidateUnit(decimal? direct, decimal? rollup, decimal? shared,
        decimal alphaDirectPct, decimal alphaRollupPct, decimal alphaSharedPct)
    {
        decimal total = 0m, weight = 0m;
        if (direct.HasValue) { total += alphaDirectPct * direct.Value; weight += alphaDirectPct; }
        if (rollup.HasValue) { total += alphaRollupPct * rollup.Value; weight += alphaRollupPct; }
        if (shared.HasValue) { total += alphaSharedPct * shared.Value; weight += alphaSharedPct; }
        return weight == 0m ? null : total / weight;
    }

    public decimal? ManagerScore(decimal ownDirectPct, decimal unitAccountablePct, decimal wOwnPct)
        => (wOwnPct * ownDirectPct + (100m - wOwnPct) * unitAccountablePct) / 100m;

    public decimal? DualTrack(decimal? results, decimal? competency, decimal? multiRater,
        decimal betaResultsPct, decimal betaCompetencyPct, decimal beta360Pct)
    {
        decimal total = 0m, weight = 0m;
        if (results.HasValue && betaResultsPct > 0m) { total += betaResultsPct * results.Value; weight += betaResultsPct; }
        if (competency.HasValue && betaCompetencyPct > 0m) { total += betaCompetencyPct * competency.Value; weight += betaCompetencyPct; }
        if (multiRater.HasValue && beta360Pct > 0m) { total += beta360Pct * multiRater.Value; weight += beta360Pct; }
        return weight == 0m ? null : total / weight;
    }

    public decimal ApplyCalibration(decimal preCalibrationPct, IReadOnlyList<CalibrationAdjustmentInput> lockedAdjustments)
    {
        if (lockedAdjustments.Count == 0) return preCalibrationPct;
        // DEC-10 deterministic tie-break: most specific scope, then latest lock time wins.
        var winner = lockedAdjustments
            .OrderByDescending(a => a.ScopeSpecificity)
            .ThenByDescending(a => a.LockedAtUtc)
            .First();
        return preCalibrationPct + winner.DeltaPct;
    }

    public int Rating(decimal scorePct)
    {
        decimal s = RoundHalfUp2(scorePct); // DEC-11: band on the 2dp-rounded value.
        return s >= 110m ? 5 : s >= 100m ? 4 : s >= 90m ? 3 : s >= 70m ? 2 : 1;
    }
}
