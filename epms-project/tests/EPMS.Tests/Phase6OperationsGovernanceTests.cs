using EPMS.Application.Alerts;
using EPMS.Domain;
using Xunit;

namespace EPMS.Tests;

public class Phase6OperationsGovernanceTests
{
    private static KpiAlertEvaluationInput MakeInput(decimal? score, decimal? prev = null)
        => new(
            Guid.NewGuid(), "FIN-01", "Budget Execution Rate", "FIN", "Financial",
            score, prev, 100m, score, "%",
            Guid.NewGuid(), "Ada Lovelace", "ada@epss.gov.et",
            Guid.NewGuid(), "HQ Finance",
            Guid.NewGuid(), "FY26-Q2");

    [Fact]
    public void ValidateTolerancePolicy_RejectsInvertedOrOutOfRangeFloors()
    {
        Assert.True(KpiAlertEvaluator.ValidateTolerancePolicy(new TolerancePolicy(80m, 70m, -2m)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidateTolerancePolicy(new TolerancePolicy(70m, 70m, -2m)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidateTolerancePolicy(new TolerancePolicy(60m, 80m, -2m)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidateTolerancePolicy(new TolerancePolicy(80m, 70m, 1m)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidateTolerancePolicy(new TolerancePolicy(110m, 70m, -2m)).IsValid);
    }

    [Fact]
    public void EvaluateKpiTolerance_ClassifiesCriticalWatchRegressionAndNullSafely()
    {
        var policy = new TolerancePolicy(80m, 70m, -2.0m);

        Assert.Null(KpiAlertEvaluator.EvaluateKpiTolerance(MakeInput(null, 85m), policy));
        Assert.Null(KpiAlertEvaluator.EvaluateKpiTolerance(MakeInput(88m, 89m), policy));

        var crit = KpiAlertEvaluator.EvaluateKpiTolerance(MakeInput(64.5m, 75m), policy);
        Assert.NotNull(crit);
        Assert.Equal(ScoringCodes.AlertSeverityCritical, crit!.Severity);
        Assert.Equal(KpiAlertEvaluator.RuleCriticalFloor, crit.RuleCode);
        Assert.Equal(-5.5m, crit.DeviationPts);

        var watch = KpiAlertEvaluator.EvaluateKpiTolerance(MakeInput(76.0m, 78m), policy);
        Assert.NotNull(watch);
        Assert.Equal(ScoringCodes.AlertSeverityWarning, watch!.Severity);
        Assert.Equal(KpiAlertEvaluator.RuleWatchFloor, watch.RuleCode);

        var reg = KpiAlertEvaluator.EvaluateKpiTolerance(MakeInput(86.0m, 90.0m), policy);
        Assert.NotNull(reg);
        Assert.Equal(ScoringCodes.AlertSeverityWarning, reg!.Severity);
        Assert.Equal(KpiAlertEvaluator.RulePeriodRegression, reg.RuleCode);
        Assert.Equal(-4.0m, reg.PeriodDeltaPts);
    }

    [Fact]
    public void ValidatePipCreate_ChecksEmployeeScoreAndDueDate()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.True(KpiAlertEvaluator.ValidatePipCreate(Guid.NewGuid(), 55m, now, now.AddDays(30)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidatePipCreate(Guid.Empty, 55m, now, now.AddDays(30)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidatePipCreate(Guid.NewGuid(), -1m, now, now.AddDays(30)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidatePipCreate(Guid.NewGuid(), 250m, now, now.AddDays(30)).IsValid);
        Assert.False(KpiAlertEvaluator.ValidatePipCreate(Guid.NewGuid(), 55m, now, now).IsValid);
    }

    [Fact]
    public void ValidatePipTransition_EnforcesStateMachineJustificationAndOverride()
    {
        Assert.True(KpiAlertEvaluator.ValidatePipTransition(ScoringCodes.PipOpen, ScoringCodes.PipInProgress, null, null, 2, false).IsValid);
        Assert.False(KpiAlertEvaluator.ValidatePipTransition(ScoringCodes.PipOpen, ScoringCodes.PipClosed, "done now", ScoringCodes.PipOutcomeRemediated, 0, false).IsValid);

        // Closing requires reason and zero incomplete actions unless override enabled
        Assert.False(KpiAlertEvaluator.ValidatePipTransition(ScoringCodes.PipUnderReview, ScoringCodes.PipClosed, null, ScoringCodes.PipOutcomeRemediated, 0, false).IsValid);
        Assert.False(KpiAlertEvaluator.ValidatePipTransition(ScoringCodes.PipUnderReview, ScoringCodes.PipClosed, "Valid reason", ScoringCodes.PipOutcomeRemediated, 1, false).IsValid);
        Assert.True(KpiAlertEvaluator.ValidatePipTransition(ScoringCodes.PipUnderReview, ScoringCodes.PipClosed, "Executive override reason", ScoringCodes.PipOutcomeExtended, 1, true).IsValid);
        Assert.True(KpiAlertEvaluator.ValidatePipTransition(ScoringCodes.PipClosed, ScoringCodes.PipInProgress, "Reopened due to repeat breach", null, 0, false).IsValid);
    }

    [Fact]
    public void ComputePipProgressPct_ExcludesCancelledActions()
    {
        var actions = new[]
        {
            new ImprovementPlanAction { Status = ScoringCodes.PipActionCompleted, CompletionPct = 100m },
            new ImprovementPlanAction { Status = ScoringCodes.PipActionInProgress, CompletionPct = 50m },
            new ImprovementPlanAction { Status = ScoringCodes.PipActionCancelled, CompletionPct = 0m }
        };
        Assert.Equal(75.0m, KpiAlertEvaluator.ComputePipProgressPct(actions));
        Assert.Equal(0m, KpiAlertEvaluator.ComputePipProgressPct(Array.Empty<ImprovementPlanAction>()));
    }

    [Fact]
    public void EvaluateProductionReadiness_ComputesScoreAndOverallStatus()
    {
        var allPass = KpiAlertEvaluator.EvaluateProductionReadiness(new[]
        {
            new ReadinessCheckItem("DB", "DB1", "Connect", "PASS", "OK", null),
            new ReadinessCheckItem("Org", "ORG1", "Units", "PASS", "OK", null)
        });
        Assert.Equal(100m, allPass.ReadinessScorePct);
        Assert.Equal("READY", allPass.OverallStatus);

        var withWarn = KpiAlertEvaluator.EvaluateProductionReadiness(new[]
        {
            new ReadinessCheckItem("DB", "DB1", "Connect", "PASS", "OK", null),
            new ReadinessCheckItem("SMTP", "S1", "Email", "WARN", "Unset", "Configure")
        });
        Assert.Equal(75m, withWarn.ReadinessScorePct);
        Assert.Equal("READY_WITH_WARNINGS", withWarn.OverallStatus);

        var withFail = KpiAlertEvaluator.EvaluateProductionReadiness(new[]
        {
            new ReadinessCheckItem("DB", "DB1", "Connect", "FAIL", "Down", "Check conn"),
            new ReadinessCheckItem("SMTP", "S1", "Email", "PASS", "OK", null)
        });
        Assert.Equal(50m, withFail.ReadinessScorePct);
        Assert.Equal("NOT_READY", withFail.OverallStatus);
    }
}
