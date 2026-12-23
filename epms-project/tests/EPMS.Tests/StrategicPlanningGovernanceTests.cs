using EPMS.Application.Scoring;
using EPMS.Domain;
using Xunit;

namespace EPMS.Tests;

public sealed class StrategicPlanningGovernanceTests
{
    [Fact]
    public void CycleTransition_BlocksDirectDraftBypass_AllowsStrictWorkflow()
    {
        // Illegal bypasses must fail
        var directApprove = PlanningValidators.ValidateCycleTransition("DRAFT", "APPROVE");
        Assert.False(directApprove.Ok);
        var directActivate = PlanningValidators.ValidateCycleTransition("DRAFT", "ACTIVATE");
        Assert.False(directActivate.Ok);

        // Legal sequence: DRAFT -> SUBMITTED -> UNDER_REVIEW -> APPROVED -> ACTIVE -> CLOSED
        Assert.Equal("SUBMITTED", PlanningValidators.ValidateCycleTransition("DRAFT", "SUBMIT").NextStatus);
        Assert.Equal("UNDER_REVIEW", PlanningValidators.ValidateCycleTransition("SUBMITTED", "REVIEW").NextStatus);
        Assert.Equal("APPROVED", PlanningValidators.ValidateCycleTransition("UNDER_REVIEW", "APPROVE").NextStatus);
        Assert.Equal("ACTIVE", PlanningValidators.ValidateCycleTransition("APPROVED", "ACTIVATE").NextStatus);
        Assert.Equal("CLOSED", PlanningValidators.ValidateCycleTransition("ACTIVE", "CLOSE").NextStatus);

        // Return loop
        Assert.Equal("RETURNED", PlanningValidators.ValidateCycleTransition("SUBMITTED", "RETURN").NextStatus);
        Assert.Equal("SUBMITTED", PlanningValidators.ValidateCycleTransition("RETURNED", "SUBMIT").NextStatus);
    }

    [Fact]
    public void WouldCreatePlanCycle_DetectsSelfAndTransitiveLoops()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var edges = new[]
        {
            (a, (Guid?)null),
            (b, (Guid?)a),
            (c, (Guid?)b)
        };

        Assert.True(PlanningValidators.WouldCreatePlanCycle(edges, a, a));
        Assert.True(PlanningValidators.WouldCreatePlanCycle(edges, a, c));
        Assert.False(PlanningValidators.WouldCreatePlanCycle(edges, c, a));
    }

    [Fact]
    public void BuildFiscalPeriods_GeneratesNonOverlappingPeriodsForAllFrequencies()
    {
        var start = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2027, 6, 30, 0, 0, 0, TimeSpan.Zero);

        var cases = new[] { ("MONTHLY", 12), ("QUARTERLY", 4), ("SEMI_ANNUAL", 2), ("ANNUAL", 1) };
        foreach (var (freq, expectedCount) in cases)
        {
            var periods = PlanningValidators.BuildFiscalPeriods(start, end, freq);
            Assert.Equal(expectedCount, periods.Count);
            Assert.Equal(start.Date, periods[0].StartDateUtc.Date);
            Assert.Equal(end.Date, periods[^1].EndDateUtc.Date);
            for (int i = 1; i < periods.Count; i++)
            {
                Assert.True(periods[i].StartDateUtc > periods[i - 1].EndDateUtc);
                Assert.Equal(periods[i - 1].EndDateUtc.AddDays(1).Date, periods[i].StartDateUtc.Date);
            }
        }
    }

    [Fact]
    public void EvaluatePlanWeightBalance_ValidatesThreeLevels()
    {
        var pFin = Guid.NewGuid();
        var pCus = Guid.NewGuid();
        var o1 = Guid.NewGuid();
        var o2 = Guid.NewGuid();

        var balanced = PlanningValidators.EvaluatePlanWeightBalance(
            new[] { (pFin, "FIN", "Financial", 40m, true), (pCus, "CUS", "Customer", 60m, true) },
            new[] { (o1, pFin, "O1", "Rev", 50m), (o2, pFin, "O2", "Cost", 50m) },
            new[] { (Guid.NewGuid(), o1, "K1", 60m), (Guid.NewGuid(), o1, "K2", 40m) });
        Assert.True(balanced.IsBalanced);
        Assert.Empty(balanced.Issues);

        var imbalanced = PlanningValidators.EvaluatePlanWeightBalance(
            new[] { (pFin, "FIN", "Financial", 50m, true), (pCus, "CUS", "Customer", 30m, true) },
            new[] { (o1, pFin, "O1", "Rev", 40m) },
            new[] { (Guid.NewGuid(), o1, "K1", 70m) });
        Assert.False(imbalanced.IsBalanced);
        Assert.Equal(3, imbalanced.Issues.Count);
    }

    [Fact]
    public void SegregationOfDuties_BlocksSelfApprovalUnlessAdminOverride()
    {
        Assert.False(PlanningValidators.CanApproveWithSoD("planner@epss.gov.et", "planner@epss.gov.et", allowAdminOverride: false));
        Assert.True(PlanningValidators.CanApproveWithSoD("planner@epss.gov.et", "director@epss.gov.et", allowAdminOverride: false));
        Assert.True(PlanningValidators.CanApproveWithSoD("planner@epss.gov.et", "planner@epss.gov.et", allowAdminOverride: true));
    }

    [Fact]
    public void SubmitValidators_CatchIncompleteObjectivesAndKpis()
    {
        var objErrs = PlanningValidators.ValidateObjectiveForSubmit("", "", Guid.Empty, Guid.Empty, 0m);
        Assert.True(objErrs.Count >= 5);

        var kpiErrs = PlanningValidators.ValidateKpiForSubmit(
            "KPI-1",
            "On-Time Delivery",
            Guid.NewGuid(),
            new KpiValidator.KpiConfig(
                ScoringCodes.HigherIsBetter, null, null, false, 0m, 0m, 120m,
                null, null, null, null, true, false, false, false));
        Assert.True(kpiErrs.Count >= 3);
    }
}
