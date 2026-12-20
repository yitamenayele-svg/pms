using EPMS.Domain;

namespace EPMS.Application.Scoring;

/// <summary>KPI configuration validation matrix (Spec §11.6) — field-level errors, ERR_KPI_CONFIG_INVALID.</summary>
public static class KpiValidator
{
    public sealed record KpiConfig(
        string KpiType, decimal? Target, decimal? Baseline, bool IsBaselineRelative,
        decimal WeightPct, decimal FloorPct, decimal CapPct,
        decimal? DeadbandInner, decimal? DeadbandOuter, decimal? PenaltyScale,
        decimal? MilestoneWeightSum, bool HasAllRubricAnchors, bool AccumulationMethodSet,
        bool EvidenceMandatoryNeedsLevel, bool HasMinVerificationLevel,
        // v1.2 independent measurement configuration (§4/§5) — optional for backward compatibility.
        string? MeasurementFrequency = null,
        DateTimeOffset? TargetStart = null, DateTimeOffset? TargetCompletion = null,
        DateTimeOffset? MeasurementStart = null, DateTimeOffset? MeasurementEnd = null);

    public static IReadOnlyList<string> Validate(KpiConfig c)
    {
        var errors = new List<string>();
        if (c.WeightPct <= 0m || c.WeightPct > 100m) errors.Add("WeightPct must be in (0,100]");
        if (c.FloorPct >= c.CapPct) errors.Add("FloorPct must be < CapPct");
        if (!c.AccumulationMethodSet) errors.Add("AccumulationMethod is required");
        if (c.EvidenceMandatoryNeedsLevel && !c.HasMinVerificationLevel)
            errors.Add("MinVerificationLevel is required when EvidenceRequired=MANDATORY");

        // v1.2: measurement frequency + independent target/measurement windows must be coherent (§5).
        if (!MeasurementFrequencies.IsKnown(c.MeasurementFrequency))
            errors.Add($"Unknown MeasurementFrequency '{c.MeasurementFrequency}'");
        if (c.TargetStart is not null && c.TargetCompletion is not null && c.TargetCompletion < c.TargetStart)
            errors.Add("TargetCompletionDate must be >= TargetStartDate");
        if (c.MeasurementStart is not null && c.MeasurementEnd is not null && c.MeasurementEnd < c.MeasurementStart)
            errors.Add("MeasurementEndDate must be >= MeasurementStartDate");
        if (c.MeasurementFrequency == MeasurementFrequencies.MilestoneBased && c.MilestoneWeightSum is null)
            errors.Add("MILESTONE_BASED frequency requires milestone configuration");

        switch (c.KpiType)
        {
            case ScoringCodes.HigherIsBetter:
                if (c.Target is null || c.Target <= 0m) errors.Add("HIGHER_IS_BETTER requires Target > 0");
                if (c.IsBaselineRelative && c.Target.HasValue && c.Baseline.HasValue && c.Target <= c.Baseline)
                    errors.Add("Baseline-relative KPI requires Target > Baseline");
                break;
            case ScoringCodes.LowerIsBetter:
                if (c.Target is null || c.Target < 0m) errors.Add("LOWER_IS_BETTER requires Target >= 0");
                if (c.Target == 0m && c.PenaltyScale is not > 0m) errors.Add("Zero-target LOWER_IS_BETTER requires PenaltyScale > 0");
                if (c.PenaltyScale is <= 0m) errors.Add("PenaltyScale must be > 0");
                break;
            case ScoringCodes.ExactTarget:
                if (c.DeadbandInner is null || c.DeadbandOuter is null || c.DeadbandInner < 0m || c.DeadbandOuter <= c.DeadbandInner)
                    errors.Add("EXACT_TARGET requires 0 <= deadbandInner < deadbandOuter");
                break;
            case ScoringCodes.MilestoneBased:
                if (c.MilestoneWeightSum is null || c.MilestoneWeightSum != 100m)
                    errors.Add("MILESTONE_BASED milestone weights must sum to 100");
                break;
            case ScoringCodes.BinaryCompletion:
                if (c.CapPct != 100m) errors.Add("BINARY_COMPLETION requires Cap = 100");
                break;
            case ScoringCodes.QualitativeRubric:
                if (!c.HasAllRubricAnchors) errors.Add("QUALITATIVE_RUBRIC requires anchors for levels 1..5 (EN and AM)");
                break;
            default:
                errors.Add($"Unknown KpiType '{c.KpiType}'");
                break;
        }
        return errors;
    }
}
