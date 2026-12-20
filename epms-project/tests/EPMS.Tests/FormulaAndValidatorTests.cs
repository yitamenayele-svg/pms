using EPMS.Application.Scoring;
using EPMS.Domain;
using Xunit;

namespace EPMS.Tests;

public sealed class FormulaAndValidatorTests
{
    [Fact]
    public void FormulaEvaluator_ValidExpression_ComputesExpectedResult()
    {
        var vars = new FormulaEvaluator.FormulaVariableSet(Actual: 92m, Target: 100m, Baseline: 60m);
        var val = FormulaEvaluator.Evaluate("clamp((actual / target) * 100, 0, 120)", vars);
        Assert.Equal(92m, val);
    }

    [Fact]
    public void FormulaEvaluator_DivisionByZero_YieldsNull_NeverThrowsOrFabricates()
    {
        var vars = new FormulaEvaluator.FormulaVariableSet(Actual: 50m, Target: 0m);
        var val = FormulaEvaluator.Evaluate("(actual / target) * 100", vars);
        Assert.Null(val);
    }

    [Fact]
    public void FormulaEvaluator_RejectsDisallowedIdentifiersAndCodeInjection()
    {
        var errors1 = FormulaEvaluator.Validate("System.IO.File.ReadAllText('x')");
        var errors2 = FormulaEvaluator.Validate("unknownVar + 10");

        Assert.NotEmpty(errors1);
        Assert.NotEmpty(errors2);
        Assert.Throws<FormulaEvaluator.FormulaException>(() =>
            FormulaEvaluator.Evaluate("Process.Start('cmd')", new FormulaEvaluator.FormulaVariableSet()));
    }

    [Fact]
    public void PlanningValidators_ValidateCloneRequest_EnforcesSelectiveRequirements()
    {
        var bad = new PlanCloneRequest
        {
            SourceCycleId = Guid.NewGuid(),
            NewPlanLabel = "FY2027 Branch Plan",
            PlanType = "SUBORDINATE_CHILD",
            CloneMode = "SELECTIVE"
        };

        var errors = PlanningValidators.ValidateCloneRequest(bad);
        Assert.Contains(errors, e => e.Contains("at least one", StringComparison.OrdinalIgnoreCase));

        var good = new PlanCloneRequest
        {
            SourceCycleId = Guid.NewGuid(),
            NewPlanLabel = "FY2027 Branch Plan",
            PlanType = "SUBORDINATE_CHILD",
            CloneMode = "SELECTIVE",
            ObjectiveIds = new List<Guid> { Guid.NewGuid() }
        };
        Assert.Empty(PlanningValidators.ValidateCloneRequest(good));
    }

    [Fact]
    public void PlanningValidators_CycleTransitionsAndRiskBands_FollowGovernanceRules()
    {
        var submit = PlanningValidators.ValidateCycleTransition("DRAFT", "SUBMIT");
        Assert.True(submit.Ok);
        Assert.Equal("SUBMITTED", submit.NextStatus);

        var invalid = PlanningValidators.ValidateCycleTransition("DRAFT", "CLOSE");
        Assert.False(invalid.Ok);

        Assert.Equal("CRITICAL", PlanningValidators.RiskSeverityBand(5, 3));
        Assert.Equal("HIGH", PlanningValidators.RiskSeverityBand(5, 2));
        Assert.Equal("MODERATE", PlanningValidators.RiskSeverityBand(2, 3));
        Assert.Equal("LOW", PlanningValidators.RiskSeverityBand(2, 2));
    }

    [Fact]
    public void PerformanceEngine_RollupQuartersStrictAndPartial_RespectMissingSemantics()
    {
        var incomplete = new Dictionary<string, decimal?>
        {
            [PeriodHierarchy.Q1] = 80m,
            [PeriodHierarchy.Q2] = 90m,
            [PeriodHierarchy.Q3] = 85m,
            [PeriodHierarchy.Q4] = null
        };

        var strict = PerformanceEngine.RollupQuarters(incomplete, allowPartial: false);
        Assert.Equal(85m, strict.Scores[PeriodHierarchy.S1]);
        Assert.Null(strict.Scores[PeriodHierarchy.S2]);
        Assert.Null(strict.Scores[PeriodHierarchy.Annual]);
        Assert.False(strict.IsComplete);
        Assert.Equal(75m, strict.QuarterCompletenessPct);

        var partial = PerformanceEngine.RollupQuarters(incomplete, allowPartial: true);
        Assert.Equal(85m, partial.Scores[PeriodHierarchy.S2]);
        Assert.Equal(85m, partial.Scores[PeriodHierarchy.Annual]);
    }
}
