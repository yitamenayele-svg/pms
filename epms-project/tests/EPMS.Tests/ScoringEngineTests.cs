using EPMS.Application.Scoring;
using EPMS.Domain;
using Xunit;

namespace EPMS.Tests;

public sealed class ScoringEngineTests
{
    private readonly ScoringEngine _engine = new();

    [Fact]
    public void HigherIsBetter_StandardAndClampedToCap_ReturnsExpectedPct()
    {
        var std = new KpiScoreInput
        {
            Code = "KPI-H1",
            KpiType = ScoringCodes.HigherIsBetter,
            Actual = 85m,
            Target = 100m,
            FloorPct = 0m,
            CapPct = 120m
        };
        var overCap = new KpiScoreInput
        {
            Code = "KPI-H2",
            KpiType = ScoringCodes.HigherIsBetter,
            Actual = 160m,
            Target = 100m,
            FloorPct = 0m,
            CapPct = 120m
        };

        Assert.Equal(85m, _engine.ComputeKpiAchievement(std));
        Assert.Equal(120m, _engine.ComputeKpiAchievement(overCap));
    }

    [Fact]
    public void HigherIsBetter_BaselineRelative_ScalesBetweenBaselineAndTarget()
    {
        var atBaseline = new KpiScoreInput
        {
            Code = "KPI-BR1",
            KpiType = ScoringCodes.HigherIsBetter,
            IsBaselineRelative = true,
            Baseline = 50m,
            Target = 80m,
            Actual = 65m,
            CapPct = 120m
        };
        var aboveTarget = new KpiScoreInput
        {
            Code = "KPI-BR2",
            KpiType = ScoringCodes.HigherIsBetter,
            IsBaselineRelative = true,
            Baseline = 50m,
            Target = 80m,
            Actual = 95m,
            CapPct = 120m
        };

        Assert.Equal(50m, _engine.ComputeKpiAchievement(atBaseline));
        Assert.Equal(110m, _engine.ComputeKpiAchievement(aboveTarget));
    }

    [Fact]
    public void LowerIsBetter_PositiveAndZeroTargetPenaltyScale_WorkCorrectly()
    {
        var positiveTarget = new KpiScoreInput
        {
            Code = "KPI-L1",
            KpiType = ScoringCodes.LowerIsBetter,
            Target = 10m,
            Actual = 12.5m,
            CapPct = 120m
        };
        var zeroTarget = new KpiScoreInput
        {
            Code = "KPI-L2",
            KpiType = ScoringCodes.LowerIsBetter,
            Target = 0m,
            Actual = 2m,
            PenaltyScale = 10m,
            ZeroTargetCreditPct = 100m,
            CapPct = 100m
        };

        Assert.Equal(80m, _engine.ComputeKpiAchievement(positiveTarget));
        Assert.Equal(80m, _engine.ComputeKpiAchievement(zeroTarget));
    }

    [Fact]
    public void ExactTarget_DeadbandInnerAndOuter_InterpolatesCleanly()
    {
        var inner = new KpiScoreInput
        {
            Code = "KPI-EX1",
            KpiType = ScoringCodes.ExactTarget,
            Target = 100m,
            Actual = 101m,
            DeadbandInner = 2m,
            DeadbandOuter = 10m
        };
        var mid = new KpiScoreInput
        {
            Code = "KPI-EX2",
            KpiType = ScoringCodes.ExactTarget,
            Target = 100m,
            Actual = 106m,
            DeadbandInner = 2m,
            DeadbandOuter = 10m
        };
        var outer = new KpiScoreInput
        {
            Code = "KPI-EX3",
            KpiType = ScoringCodes.ExactTarget,
            Target = 100m,
            Actual = 115m,
            DeadbandInner = 2m,
            DeadbandOuter = 10m
        };

        Assert.Equal(100m, _engine.ComputeKpiAchievement(inner));
        Assert.Equal(50m, _engine.ComputeKpiAchievement(mid));
        Assert.Equal(0m, _engine.ComputeKpiAchievement(outer));
    }

    [Fact]
    public void MilestoneBinaryAndQualitativeRubric_ComputeDeterministicScores()
    {
        var milestone = new KpiScoreInput
        {
            Code = "KPI-MS",
            KpiType = ScoringCodes.MilestoneBased,
            Milestones = new[] { new MilestoneInput(40m, 100m), new MilestoneInput(60m, 50m) }
        };
        var binaryYes = new KpiScoreInput
        {
            Code = "KPI-BIN",
            KpiType = ScoringCodes.BinaryCompletion,
            BinaryVerifiedComplete = true
        };
        var rubric = new KpiScoreInput
        {
            Code = "KPI-RUB",
            KpiType = ScoringCodes.QualitativeRubric,
            RubricRating = 4,
            CapPct = 120m
        };

        Assert.Equal(70m, _engine.ComputeKpiAchievement(milestone));
        Assert.Equal(100m, _engine.ComputeKpiAchievement(binaryYes));
        Assert.Equal(100m, _engine.ComputeKpiAchievement(rubric));
    }

    [Fact]
    public void Evaluate_NotReportedNeverZeroFilled_AndEnforcesCompletenessGate()
    {
        var lines = new[]
        {
            new KpiScoreInput { Code = "K1", WeightPct = 60m, Actual = 90m, Target = 100m, IsReported = true, IsApplicable = true },
            new KpiScoreInput { Code = "K2", WeightPct = 40m, Actual = null, Target = 100m, IsReported = false, IsApplicable = true }
        };

        var result = _engine.Evaluate(lines, new PolicySnapshot(FinalizationCompletenessGatePct: 100m));

        Assert.Null(result.Lines[1].AchievementPct);
        Assert.Equal(90m, result.ProvisionalPct);
        Assert.Equal(54m, result.ConservativePct);
        Assert.Equal(60m, result.CompletenessPct);
        Assert.False(result.CanFinalize);
        Assert.Null(result.FinalPct);
        Assert.Equal("INCOMPLETE_NOT_REPORTED", result.BlockReason);
    }

    [Fact]
    public void ConsolidationDualTrackCalibrationAndRating_RespectRoundingAndPrecedence()
    {
        var unit = _engine.ConsolidateUnit(90m, 80m, null, 60m, 40m, 0m);
        Assert.Equal(86m, unit);

        var mgr = _engine.ManagerScore(90m, 80m, 30m);
        Assert.Equal(83m, mgr);

        var dual = _engine.DualTrack(90m, 80m, 100m, 70m, 20m, 10m);
        Assert.Equal(89m, dual);

        var adj = new[]
        {
            new CalibrationAdjustmentInput(-3m, 1, DateTimeOffset.UtcNow.AddHours(-2)),
            new CalibrationAdjustmentInput(+4m, 2, DateTimeOffset.UtcNow.AddHours(-3))
        };
        Assert.Equal(94m, _engine.ApplyCalibration(90m, adj));

        Assert.Equal(4, _engine.Rating(99.996m)); // rounds half-up to 100.00 -> band 4
        Assert.Equal(3, _engine.Rating(99.994m)); // rounds half-up to 99.99  -> band 3
    }
}
