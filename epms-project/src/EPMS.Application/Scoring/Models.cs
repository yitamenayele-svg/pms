namespace EPMS.Application.Scoring;

/// <summary>One monthly input row for period accumulation (Spec §11.2).</summary>
public sealed record MonthInput(
    decimal? Actual,
    decimal? Target,
    decimal? Volume = null,
    decimal? Numerator = null,
    decimal? Denominator = null,
    bool Reported = true);

/// <summary>One milestone of a MILESTONE_BASED KPI (Spec §11.1).</summary>
public sealed record MilestoneInput(decimal WeightPct, decimal FactorPct);

/// <summary>Resolved KPI definition + period inputs fed to the pure scoring engine (Spec §11.8).</summary>
public sealed class KpiScoreInput
{
    public required string Code { get; init; }
    public string KpiType { get; init; } = "HIGHER_IS_BETTER";
    public string AccumulationMethod { get; init; } = "POINT_IN_TIME";
    public decimal WeightPct { get; init; }
    public decimal? Target { get; init; }
    public decimal? Actual { get; init; }
    public decimal? Baseline { get; init; }
    public bool IsBaselineRelative { get; init; }
    public bool IsPercentKpi { get; init; }
    public decimal FloorPct { get; init; } = 0m;
    public decimal CapPct { get; init; } = 100m;
    public decimal? PenaltyScale { get; init; }
    public decimal ZeroTargetCreditPct { get; init; } = 100m;
    public decimal? DeadbandInner { get; init; }
    public decimal? DeadbandOuter { get; init; }
    public bool IsReported { get; init; } = true;
    public bool IsApplicable { get; init; } = true;
    public int? RubricRating { get; init; }
    public bool BinaryVerifiedComplete { get; init; }
    public IReadOnlyList<MilestoneInput> Milestones { get; init; } = Array.Empty<MilestoneInput>();
    public IReadOnlyList<MonthInput> MonthlySeries { get; init; } = Array.Empty<MonthInput>();
    public bool AllowPartialAccumulation { get; init; }
}

public sealed record KpiScoreLine(string Code, decimal? AchievementPct, decimal WeightPct, bool Applicable, bool Reported);

public sealed record ScorecardResult(
    IReadOnlyList<KpiScoreLine> Lines,
    decimal? ProvisionalPct,
    decimal? ConservativePct,
    decimal? FinalPct,
    decimal CompletenessPct,
    bool CanFinalize,
    string? BlockReason);

public sealed record PolicySnapshot(
    decimal FinalizationCompletenessGatePct = 100m,
    bool AllowPartialAccumulation = false);

public sealed record CalibrationAdjustmentInput(decimal DeltaPct, int ScopeSpecificity, DateTimeOffset LockedAtUtc);
