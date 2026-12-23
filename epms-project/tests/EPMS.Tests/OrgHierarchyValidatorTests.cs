using EPMS.Application.Security;
using Xunit;

namespace EPMS.Tests;

public sealed class OrgHierarchyValidatorTests
{
    [Fact]
    public void UnitCycleDetection_RejectsSelfAndTransitiveLoops()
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

        Assert.True(OrgHierarchyValidator.WouldCreateUnitCycle(edges, a, a));
        Assert.True(OrgHierarchyValidator.WouldCreateUnitCycle(edges, a, c));
        Assert.False(OrgHierarchyValidator.WouldCreateUnitCycle(edges, c, a));
        Assert.False(OrgHierarchyValidator.WouldCreateUnitCycle(edges, Guid.NewGuid(), c));
    }

    [Fact]
    public void SupervisorCycleDetection_RejectsSelfAndCircularReporting()
    {
        var dg = Guid.NewGuid();
        var ddg = Guid.NewGuid();
        var mgr = Guid.NewGuid();
        var edges = new[]
        {
            (dg, (Guid?)null),
            (ddg, (Guid?)dg),
            (mgr, (Guid?)ddg)
        };

        Assert.True(OrgHierarchyValidator.WouldCreateSupervisorCycle(edges, mgr, mgr));
        Assert.True(OrgHierarchyValidator.WouldCreateSupervisorCycle(edges, dg, mgr));
        Assert.False(OrgHierarchyValidator.WouldCreateSupervisorCycle(edges, mgr, dg));
    }

    [Fact]
    public void FindCycles_IdentifiesAllMembersOfExistingLoop()
    {
        var x = Guid.NewGuid();
        var y = Guid.NewGuid();
        var z = Guid.NewGuid();
        var clean = Guid.NewGuid();

        var found = OrgHierarchyValidator.FindCycles(new[]
        {
            (x, (Guid?)z),
            (y, (Guid?)x),
            (z, (Guid?)y),
            (clean, (Guid?)null)
        });

        Assert.Equal(3, found.Count);
        Assert.Contains(x, found);
        Assert.Contains(y, found);
        Assert.Contains(z, found);
        Assert.DoesNotContain(clean, found);
    }

    [Fact]
    public void ActingAssignment_RequiresEndDateAndRejectsSelfSupervisor()
    {
        var emp = Guid.NewGuid();
        var unit = Guid.NewGuid();

        var missingEnd = OrgHierarchyValidator.ValidateAssignment("ACTING", DateTime.Today, null, 100m, emp, unit, null);
        Assert.Contains(missingEnd, e => e.Contains("EffectiveTo"));

        var selfSup = OrgHierarchyValidator.ValidateAssignment("ACTING", DateTime.Today, DateTime.Today.AddMonths(3), 100m, emp, unit, emp);
        Assert.Contains(selfSup, e => e.Contains("ERR_SELF_SUPERVISOR"));

        var valid = OrgHierarchyValidator.ValidateAssignment("ACTING", DateTime.Today, DateTime.Today.AddMonths(3), 100m, emp, unit, Guid.NewGuid());
        Assert.Empty(valid);
    }

    [Fact]
    public void SetupReadiness_ReportsIncompleteWhenCyclesOrMissingPrimaryExist()
    {
        var summary = OrgHierarchyValidator.EvaluateSetupReadiness(new OrgHierarchyValidator.SetupReadinessInput(
            HasCompanyProfile: true,
            BranchCount: 2,
            ActiveUnitCount: 5,
            PositionCount: 4,
            ActiveEmployeeCount: 10,
            EmployeesWithPrimaryAssignment: 8,
            UnitCycleCount: 0,
            SupervisorCycleCount: 1,
            PositionCycleCount: 0,
            HasActiveOrReadyCycle: true));

        Assert.False(summary.IsReadyForPlanning);
        Assert.Equal(4, summary.CompletedSteps);
        Assert.Equal(80, summary.ReadinessPct);
        Assert.Single(summary.Blockers);
    }

    [Fact]
    public void CycleConfiguration_ValidatesDatesAndThresholds()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var bad = OrgHierarchyValidator.ValidateCycleConfiguration("FY2026", start, start.AddDays(5), "GC", 120m, 85m, 70m, 100m, 0.01m);
        Assert.NotEmpty(bad);

        var ok = OrgHierarchyValidator.ValidateCycleConfiguration("FY2026", start, start.AddYears(1), "GC", 120m, 70m, 80m, 100m, 0.01m);
        Assert.Empty(ok);
    }

    [Fact]
    public void DataAccessRules_DeniesUnknownEntitiesByDefault()
    {
        Assert.False(DataAccessRules.CanReadEntity("UnregisteredFutureEntity", new[] { "Employee" }));
        Assert.True(DataAccessRules.CanReadEntity("OrganizationalUnit", new[] { "Employee" }));
        Assert.True(DataAccessRules.CanReadEntity("UnregisteredFutureEntity", new[] { "SystemAdmin" }));
        Assert.True(DataAccessRules.IsSupervisoryRole(new[] { "DeputyDG" }));
        Assert.True(DataAccessRules.IsSupervisoryRole(new[] { "Director" }));
        Assert.True(DataAccessRules.IsSupervisoryRole(new[] { "DepartmentHead" }));
        Assert.True(DataAccessRules.IsSupervisoryRole(new[] { "TeamLeader" }));
    }
}
