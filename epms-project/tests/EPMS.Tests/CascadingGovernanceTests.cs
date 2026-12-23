using EPMS.Application.Scoring;
using EPMS.Domain;
using Xunit;

namespace EPMS.Tests;

public sealed class CascadingGovernanceTests
{
    [Fact]
    public void LinkTransition_FollowsStrictLifecycleAndBlocksBypass()
    {
        Assert.Equal("SUBMITTED", CascadeGovernanceValidator.ValidateLinkTransition("DRAFT", "SUBMIT").NextStatus);
        Assert.Equal("UNDER_REVIEW", CascadeGovernanceValidator.ValidateLinkTransition("SUBMITTED", "REVIEW").NextStatus);
        Assert.Equal("APPROVED", CascadeGovernanceValidator.ValidateLinkTransition("UNDER_REVIEW", "APPROVE").NextStatus);
        Assert.Equal("APPROVED", CascadeGovernanceValidator.ValidateLinkTransition("SUBMITTED", "APPROVE").NextStatus);
        Assert.Equal("SUBMITTED", CascadeGovernanceValidator.ValidateLinkTransition("RETURNED", "SUBMIT").NextStatus);

        // Illegal direct jumps from DRAFT
        Assert.False(CascadeGovernanceValidator.ValidateLinkTransition("DRAFT", "APPROVE").Ok);
        Assert.False(CascadeGovernanceValidator.ValidateLinkTransition("DRAFT", "REVIEW").Ok);
        Assert.False(CascadeGovernanceValidator.ValidateLinkTransition("APPROVED", "SUBMIT").Ok);
        Assert.False(CascadeGovernanceValidator.ValidateLinkTransition("REJECTED", "APPROVE").Ok);
    }

    [Fact]
    public void LinkTransition_ReturnAndRejectRequireReasonComment()
    {
        Assert.False(CascadeGovernanceValidator.ValidateLinkTransition("SUBMITTED", "RETURN", "").Ok);
        Assert.False(CascadeGovernanceValidator.ValidateLinkTransition("UNDER_REVIEW", "RETURN", "   ").Ok);
        Assert.False(CascadeGovernanceValidator.ValidateLinkTransition("SUBMITTED", "REJECT", null).Ok);

        var retOk = CascadeGovernanceValidator.ValidateLinkTransition("SUBMITTED", "RETURN", "Adjust share % for HQ");
        Assert.True(retOk.Ok);
        Assert.Equal("RETURNED", retOk.NextStatus);

        var rejOk = CascadeGovernanceValidator.ValidateLinkTransition("UNDER_REVIEW", "REJECT", "Outside unit mandate");
        Assert.True(rejOk.Ok);
        Assert.Equal("REJECTED", rejOk.NextStatus);
    }

    [Fact]
    public void ValidateLinkForSubmit_CatchesIncompleteOrInvalidDraft()
    {
        var p = Guid.NewGuid();
        var c = Guid.NewGuid();
        var persp = Guid.NewGuid();

        var errors = CascadeGovernanceValidator.ValidateLinkForSubmit(
            p, c, null, ScoringCodes.CascadeAllocatedVolume, 0m, 0m, 120m);
        Assert.Contains(errors, e => e.Contains("BSC Perspective"));
        Assert.Contains(errors, e => e.Contains("Contribution Weight"));
        Assert.Contains(errors, e => e.Contains("Allocated Target Value"));
        Assert.Contains(errors, e => e.Contains("Allocation Share"));

        var valid = CascadeGovernanceValidator.ValidateLinkForSubmit(
            p, c, persp, ScoringCodes.CascadeAllocatedVolume, 40m, 250m, 50m);
        Assert.Empty(valid);
    }

    [Fact]
    public void ValidateBatchAllocation_BlocksCyclesDuplicatesShareOverflowAndTargetMismatch()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        // Self-link + duplicate + share > 100 + target sum 80 != 100
        var rows = new List<CascadeGovernanceValidator.AllocationRowInput>
        {
            new(b, null, 50m, 50m, 60m),
            new(b, null, 50m, 30m, 60m),
            new(a, null, 10m, 0m, 10m)
        };
        var errors = CascadeGovernanceValidator.ValidateBatchAllocation(
            a, ScoringCodes.CascadeAllocatedVolume, 100m, rows, Array.Empty<(Guid, Guid)>());
        Assert.Contains(errors, e => e.Contains("ERR_CASCADE_SELF_LINK"));
        Assert.Contains(errors, e => e.Contains("ERR_CASCADE_DUPLICATE"));
        Assert.Contains(errors, e => e.Contains("ERR_SHARE_OVERFLOW"));
        Assert.Contains(errors, e => e.Contains("ERR_ALLOCATION_RECONCILIATION"));

        // Circular cascade: existing edge c -> a, now attempting a -> c
        var cycleErrs = CascadeGovernanceValidator.ValidateBatchAllocation(
            a, ScoringCodes.CascadeScoreContribution, null,
            new[] { new CascadeGovernanceValidator.AllocationRowInput(c, null, 50m, null, 100m) },
            new[] { (c, a) });
        Assert.Contains(cycleErrs, e => e.Contains("ERR_CASCADE_CYCLE"));

        // Valid balanced batch
        var okErrs = CascadeGovernanceValidator.ValidateBatchAllocation(
            a, ScoringCodes.CascadeAllocatedVolume, 100m,
            new[]
            {
                new CascadeGovernanceValidator.AllocationRowInput(b, null, 40m, 40m, 40m),
                new CascadeGovernanceValidator.AllocationRowInput(c, null, 60m, 60m, 60m)
            },
            Array.Empty<(Guid, Guid)>());
        Assert.Empty(okErrs);
    }

    [Fact]
    public void EvaluateReconciliation_GroupsByObjectiveAndKpiAndIsolatesDrafts()
    {
        var cycle = Guid.NewGuid();
        var obj1 = Guid.NewGuid();
        var obj2 = Guid.NewGuid();
        var child1 = Guid.NewGuid();
        var child2 = Guid.NewGuid();
        var kpi1 = Guid.NewGuid();

        var links = new List<CascadeGovernanceValidator.LinkSnapshot>
        {
            // Two separate objective-level parents (ParentKpiId == null) must NOT be merged into one group
            new(Guid.NewGuid(), cycle, obj1, child1, null, null, ScoringCodes.CascadeScoreContribution, 100m, null, 100m, "APPROVED"),
            new(Guid.NewGuid(), cycle, obj2, child2, null, null, ScoringCodes.CascadeScoreContribution, 50m, null, 50m, "SUBMITTED"),
            // KPI-level group: 1 approved (60) + 1 draft (40) => committed target sum = 60 vs parent 100 => TARGET_VARIANCE
            new(Guid.NewGuid(), cycle, obj1, child1, kpi1, null, ScoringCodes.CascadeAllocatedVolume, 60m, 60m, 60m, "APPROVED"),
            new(Guid.NewGuid(), cycle, obj1, child2, kpi1, null, ScoringCodes.CascadeAllocatedVolume, 40m, 40m, 40m, "DRAFT")
        };

        var targets = new Dictionary<Guid, decimal?> { [kpi1] = 100m };
        var groups = CascadeGovernanceValidator.EvaluateReconciliation(links, targets);

        Assert.Equal(3, groups.Count);
        var gObj1 = groups.Single(g => g.ParentObjectiveId == obj1 && g.ParentKpiId == null);
        var gObj2 = groups.Single(g => g.ParentObjectiveId == obj2 && g.ParentKpiId == null);
        var gKpi = groups.Single(g => g.ParentObjectiveId == obj1 && g.ParentKpiId == kpi1);

        Assert.Equal("RECONCILED", gObj1.Status);
        Assert.Equal("SHARE_VARIANCE", gObj2.Status);
        Assert.Equal(1, gKpi.CommittedChildrenCount);
        Assert.Equal(1, gKpi.DraftChildrenCount);
        Assert.Equal(60m, gKpi.CommittedTargetSum);
        Assert.Equal(-40m, gKpi.TargetVariance);
        Assert.Equal("TARGET_AND_SHARE_VARIANCE", gKpi.Status);
    }

    [Fact]
    public void EvaluateCoverage_AndEqualShares_ComputeAccurateMetrics()
    {
        var u1 = Guid.NewGuid();
        var u2 = Guid.NewGuid();
        var u3 = Guid.NewGuid();
        var o1 = Guid.NewGuid();
        var o2 = Guid.NewGuid();

        var cov = CascadeGovernanceValidator.EvaluateCoverage(
            new[]
            {
                (o1, "OBJ-1", "HQ Strategy", u1),
                (o2, "OBJ-2", "Branch Ops", u2)
            },
            new[] { (Guid.NewGuid(), o1) },
            new[]
            {
                (u1, "HQ", "Headquarters", "HQ", true),
                (u2, "BR1", "Branch 1", "BRANCH", true),
                (u3, "BR2", "Branch 2", "BRANCH", true)
            },
            new[]
            {
                new CascadeGovernanceValidator.LinkSnapshot(Guid.NewGuid(), Guid.NewGuid(), o1, o2, null, null, ScoringCodes.CascadeScoreContribution, 100m, null, 100m, "APPROVED")
            });

        Assert.Equal(3, cov.TotalUnits);
        Assert.Equal(2, cov.CoveredUnitsCount);
        Assert.Equal(1, cov.UncoveredUnitsCount);
        Assert.Equal(1, cov.ObjectivesWithoutKpiCount);
        Assert.Equal(1, cov.ObjectivesWithoutDownstreamLinkCount);
        Assert.Equal(66.7m, cov.UnitCoveragePct);

        var shares3 = CascadeGovernanceValidator.ComputeEqualShares(3);
        Assert.Equal(new[] { 33.33m, 33.33m, 33.34m }, shares3);
        Assert.Equal(100m, shares3.Sum());
    }
}
