using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Audit;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace EPMS.Tests;

public sealed class CascadingAndCloningTests
{
    private static EpmsDbContext CreateInMemoryDb(string name)
    {
        var opts = new DbContextOptionsBuilder<EpmsDbContext>()
            .UseInMemoryDatabase(name)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new EpmsDbContext(opts);
    }

    [Fact]
    public void CascadeGraph_DetectsSelfLinkDuplicatesAndMultiHopCycles()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var edges = new List<(Guid Parent, Guid Child)> { (a, b), (b, c) };

        Assert.True(CascadeGraph.WouldCreateCycle(edges, a, a));
        Assert.True(CascadeGraph.WouldCreateCycle(edges, c, a));
        Assert.False(CascadeGraph.WouldCreateCycle(edges, a, c));
        Assert.True(CascadeGraph.IsDuplicate(edges, a, b));
        Assert.False(CascadeGraph.IsDuplicate(edges, c, b));
    }

    [Fact]
    public async Task CascadingCloneService_SelectiveClone_ClonesOnlySelectedTreeWithoutHistoricalFacts()
    {
        using var db = CreateInMemoryDb("clone-selective-" + Guid.NewGuid());
        var unitEnt = new OrganizationalUnit { UnitCode = "ENT", NameEn = "Headquarters", LevelStage = 1, UnitType = "ENTERPRISE", HierarchyPathText = "ENT/", EffectiveFrom = DateTime.Today, IsActive = true, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = "test" };
        var unitBranch = new OrganizationalUnit { UnitCode = "HAW", NameEn = "Hawassa Branch", ParentUnitId = unitEnt.UnitId, LevelStage = 2, UnitType = "BRANCH", HierarchyPathText = "ENT.HAW/", EffectiveFrom = DateTime.Today, IsActive = true, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = "test" };
        db.OrganizationalUnits.AddRange(unitEnt, unitBranch);

        var sourceCycle = new PlanningCycle
        {
            FiscalYearLabel = "FY2026-SRC",
            PlanCode = "STRAT-2026",
            PlanType = "STRATEGIC_PLAN",
            CalendarType = "GC",
            Status = "ACTIVE",
            OwnerUnitId = unitEnt.UnitId,
            StartDateUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            EndDateUtc = new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero),
            CapPolicyDefaultPct = 120m,
            WeightTolerancePct = 0.01m,
            FinalizationCompletenessGatePct = 100m,
            PipTriggerThresholdPct = 70m,
            AdvisoryWarningThresholdPct = 80m
        };
        db.PlanningCycles.Add(sourceCycle);

        var q1 = new FiscalPeriod
        {
            CycleId = sourceCycle.CycleId,
            PeriodCode = "Q1",
            PeriodType = "QUARTERLY",
            SequenceNo = 1,
            LabelEn = "Quarter 1",
            StartDateUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            EndDateUtc = new DateTimeOffset(2026, 3, 31, 0, 0, 0, TimeSpan.Zero),
            MonthsFrom = 1,
            MonthsTo = 3,
            IsLocked = true
        };
        db.FiscalPeriods.Add(q1);

        var pFin = new Perspective { CycleId = sourceCycle.CycleId, PerspectiveCode = "FIN", NameEn = "Financial", WeightPct = 50m, DisplayOrder = 1, IsActive = true };
        var pCust = new Perspective { CycleId = sourceCycle.CycleId, PerspectiveCode = "CUS", NameEn = "Customer", WeightPct = 50m, DisplayOrder = 2, IsActive = true };
        db.Perspectives.AddRange(pFin, pCust);

        var objFin = new StrategicObjective { CycleId = sourceCycle.CycleId, PerspectiveId = pFin.PerspectiveId, OwnerUnitId = unitEnt.UnitId, ObjectiveCode = "FIN-01", TitleEn = "Revenue Growth", WeightPct = 100m, ApprovalStatus = "APPROVED", VersionNo = 1 };
        var objCust = new StrategicObjective { CycleId = sourceCycle.CycleId, PerspectiveId = pCust.PerspectiveId, OwnerUnitId = unitEnt.UnitId, ObjectiveCode = "CUS-01", TitleEn = "Customer SLA", WeightPct = 100m, ApprovalStatus = "APPROVED", VersionNo = 1 };
        db.StrategicObjectives.AddRange(objFin, objCust);

        var kpi1 = new KPI { ObjectiveId = objFin.ObjectiveId, KpiCode = "K-FIN-1", NameEn = "Margin %", KpiType = ScoringCodes.HigherIsBetter, Direction = "UP", AccumulationMethod = ScoringCodes.PointInTime, UnitOfMeasure = "%", AnnualTargetValue = 100m, WeightPct = 60m, FloorPct = 0m, CapPct = 120m, EvidenceRequired = "OPTIONAL", MinVerificationLevel = "SELF", Status = "ACTIVE" };
        var kpi2 = new KPI { ObjectiveId = objFin.ObjectiveId, KpiCode = "K-FIN-2", NameEn = "Cash Cycle", KpiType = ScoringCodes.LowerIsBetter, Direction = "DOWN", AccumulationMethod = ScoringCodes.PointInTime, UnitOfMeasure = "Days", AnnualTargetValue = 30m, WeightPct = 40m, FloorPct = 0m, CapPct = 120m, EvidenceRequired = "OPTIONAL", MinVerificationLevel = "SELF", Status = "ACTIVE" };
        var kpi3 = new KPI { ObjectiveId = objCust.ObjectiveId, KpiCode = "K-CUS-1", NameEn = "NPS", KpiType = ScoringCodes.HigherIsBetter, Direction = "UP", AccumulationMethod = ScoringCodes.PointInTime, UnitOfMeasure = "Score", AnnualTargetValue = 70m, WeightPct = 100m, FloorPct = 0m, CapPct = 120m, EvidenceRequired = "OPTIONAL", MinVerificationLevel = "SELF", Status = "ACTIVE" };
        db.KPIs.AddRange(kpi1, kpi2, kpi3);

        // Historical actual on source KPI must NEVER be cloned into target cycle
        db.PerformanceActuals.Add(new PerformanceActual
        {
            KpiId = kpi1.KpiId,
            PeriodId = q1.PeriodId,
            SubjectType = ScoringCodes.SubjectUnit,
            SubjectId = unitEnt.UnitId,
            TargetValue = 100m,
            RawActualValue = 95m,
            AchievementPct = 95m,
            Status = ScoringCodes.Finalized
        });
        await db.SaveChangesAsync();

        var audit = new AuditService(db);
        var service = new CascadingCloneService(db, audit);

        var summary = await service.CloneAsync(new PlanCloneRequest
        {
            SourceCycleId = sourceCycle.CycleId,
            NewPlanLabel = "FY2026 Hawassa Child Plan",
            PlanType = "SUBORDINATE_CHILD",
            CloneMode = "SELECTIVE",
            TargetOwnerUnitId = unitBranch.UnitId,
            KpiIds = new List<Guid> { kpi1.KpiId },
            TargetAdjustmentPct = 10m,
            ResetApprovalsToDraft = true
        }, "test-user");

        Assert.Equal(1, summary.PerspectivesCloned);
        Assert.Equal(1, summary.ObjectivesCloned);
        Assert.Equal(1, summary.KpisCloned);
        Assert.Equal(1, summary.PeriodsCloned);

        var clonedCycle = await db.PlanningCycles.FirstAsync(c => c.CycleId == summary.TargetCycleId);
        Assert.Equal(sourceCycle.CycleId, clonedCycle.ParentCycleId);
        Assert.Equal(unitBranch.UnitId, clonedCycle.OwnerUnitId);
        Assert.Equal("DRAFT", clonedCycle.Status);

        var clonedKpis = await db.KPIs.Where(k => k.SourceKpiId == kpi1.KpiId).ToListAsync();
        Assert.Single(clonedKpis);
        Assert.Equal(110m, clonedKpis[0].AnnualTargetValue);
        Assert.True(clonedKpis[0].IsInheritedConfig);
        Assert.Equal(1, await db.PerformanceActuals.CountAsync()); // historical actual remained strictly on source
    }

    [Fact]
    public async Task AuditService_VerifyChain_DetectsPayloadTampering()
    {
        using var db = CreateInMemoryDb("audit-chain-" + Guid.NewGuid());
        var audit = new AuditService(db);

        await audit.AppendAsync("KPI", Guid.NewGuid(), "CREATED", "alice", null, "{\"v\":1}", null);
        await audit.AppendAsync("KPI", Guid.NewGuid(), "UPDATED", "bob", "{\"v\":1}", "{\"v\":2}", 5m);
        Assert.True(await audit.VerifyChainAsync());

        var second = await db.ScoreAuditTrails.OrderBy(a => a.EventSeq).LastAsync();
        second.AfterPayloadJson = "{\"v\":999}";
        await db.SaveChangesAsync();

        Assert.False(await audit.VerifyChainAsync());
    }
}
