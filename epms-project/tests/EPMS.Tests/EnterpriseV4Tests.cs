using System.Net;
using System.Net.Http.Json;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EPMS.Tests;

public sealed class EnterpriseV4Tests : IClassFixture<EpmsWebFactory>
{
    private readonly EpmsWebFactory _factory;

    public EnterpriseV4Tests(EpmsWebFactory factory) => _factory = factory;

    private static EpmsDbContext CreateDb(string name)
    {
        var opts = new DbContextOptionsBuilder<EpmsDbContext>()
            .UseInMemoryDatabase(name)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new EpmsDbContext(opts);
    }

    [Fact]
    public void BuildOrgClosure_BuildsReflexiveAndTransitivePairsWithExactDepth()
    {
        var root = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var team = Guid.NewGuid();

        var pairs = EnterpriseV4Calculators.BuildOrgClosure(new[]
        {
            (root, (Guid?)null),
            (branch, (Guid?)root),
            (team, (Guid?)branch)
        });

        Assert.Contains(pairs, p => p.AncestorUnitId == root && p.DescendantUnitId == root && p.Depth == 0);
        Assert.Contains(pairs, p => p.AncestorUnitId == root && p.DescendantUnitId == branch && p.Depth == 1);
        Assert.Contains(pairs, p => p.AncestorUnitId == root && p.DescendantUnitId == team && p.Depth == 2);
        Assert.Contains(pairs, p => p.AncestorUnitId == branch && p.DescendantUnitId == team && p.Depth == 1);
        Assert.Equal(6, pairs.Count);
    }

    [Fact]
    public void ConvertCurrency_SupportsDirectInverseAndIdentityRates()
    {
        var rates = new[]
        {
            new ExchangeRate { FromCurrency = "USD", ToCurrency = "ETB", RateDate = new DateTime(2026, 1, 1), Rate = 125m }
        };

        var direct = EnterpriseV4Calculators.ConvertCurrency(10m, "USD", "ETB", new DateTime(2026, 6, 1), rates);
        Assert.Equal(1250m, direct.ConvertedAmount);
        Assert.Equal(125m, direct.ExchangeRateUsed);

        var inverse = EnterpriseV4Calculators.ConvertCurrency(250m, "ETB", "USD", new DateTime(2026, 6, 1), rates);
        Assert.Equal(2m, inverse.ConvertedAmount);

        var identity = EnterpriseV4Calculators.ConvertCurrency(99.5m, "ETB", "ETB", new DateTime(2026, 6, 1), rates);
        Assert.Equal(99.5m, identity.ConvertedAmount);
        Assert.Equal(1m, identity.ExchangeRateUsed);

        Assert.Throws<InvalidOperationException>(() =>
            EnterpriseV4Calculators.ConvertCurrency(10m, "EUR", "JPY", new DateTime(2026, 6, 1), rates));
    }

    [Fact]
    public void EvaluateCascadeValue_HandlesCopyAllocateAndFormula()
    {
        Assert.Equal(500m, EnterpriseV4Calculators.EvaluateCascadeValue("Copy", 500m, 0.2m, null));
        Assert.Equal(125m, EnterpriseV4Calculators.EvaluateCascadeValue("Allocate", 500m, 0.25m, null));
        Assert.Equal(250m, EnterpriseV4Calculators.EvaluateCascadeValue("Formula", 500m, 0.5m, "SOURCE * FACTOR"));
        Assert.Equal(550m, EnterpriseV4Calculators.EvaluateCascadeValue("Formula", 500m, 1m, "SOURCE + 50"));
    }

    [Fact]
    public void EvaluateBand_UsesKpiSpecificBandBeforeGlobalBand()
    {
        var kpiId = Guid.NewGuid();
        var bands = new[]
        {
            new ScoringBand { KpiId = null, BandName = "Global Green", MinValue = 90m, MaxValue = 120m, Score = 95m, RagCode = "Green", ColorCode = "#059669" },
            new ScoringBand { KpiId = kpiId, BandName = "Strict Amber", MinValue = 85m, MaxValue = 96m, Score = 82m, RagCode = "Amber", ColorCode = "#D97706" }
        };

        var kpiEval = EnterpriseV4Calculators.EvaluateBand(92m, kpiId, bands);
        Assert.Equal("Amber", kpiEval.RagStatus);
        Assert.Equal(82m, kpiEval.Score);

        var globalEval = EnterpriseV4Calculators.EvaluateBand(92m, Guid.NewGuid(), bands);
        Assert.Equal("Green", globalEval.RagStatus);
        Assert.Equal(95m, globalEval.Score);
    }

    [Fact]
    public void EvaluateValidationRule_DetectsNonNegativeRequiredTargetAndRange()
    {
        var nonNegRule = new ValidationRule { RuleCode = "DQ-NN", RuleType = "NonNegative", Severity = "Error" };
        var reqTargetRule = new ValidationRule { RuleCode = "DQ-RT", RuleType = "RequiredTarget", Severity = "Warning" };
        var rangeRule = new ValidationRule { RuleCode = "DQ-RG", RuleType = "Range", Expression = "BETWEEN 0 AND 150", Severity = "Error" };

        var badActual = new PerformanceActual { RawActualValue = -5m, TargetValue = null, AchievementPct = 180m };
        Assert.NotNull(EnterpriseV4Calculators.EvaluateValidationRule(nonNegRule, badActual));
        Assert.NotNull(EnterpriseV4Calculators.EvaluateValidationRule(reqTargetRule, badActual));
        Assert.NotNull(EnterpriseV4Calculators.EvaluateValidationRule(rangeRule, badActual));

        var goodActual = new PerformanceActual { RawActualValue = 110m, TargetValue = 100m, AchievementPct = 110m };
        Assert.Null(EnterpriseV4Calculators.EvaluateValidationRule(nonNegRule, goodActual));
        Assert.Null(EnterpriseV4Calculators.EvaluateValidationRule(reqTargetRule, goodActual));
        Assert.Null(EnterpriseV4Calculators.EvaluateValidationRule(rangeRule, goodActual));
    }

    [Fact]
    public async Task CascadeAndScoreAndDataQualityServices_ExecuteEndToEndInMemory()
    {
        using var db = CreateDb("v4-svc-" + Guid.NewGuid());
        var unit = new OrganizationalUnit { UnitCode = "HQ", NameEn = "HQ", LevelStage = 1, UnitType = "ENTERPRISE", HierarchyPathText = "HQ/", EffectiveFrom = DateTime.Today, IsActive = true, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = "test" };
        var branch = new OrganizationalUnit { UnitCode = "BR1", NameEn = "Branch 1", ParentUnitId = unit.UnitId, LevelStage = 2, UnitType = "BRANCH", HierarchyPathText = "HQ/BR1/", EffectiveFrom = DateTime.Today, IsActive = true, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = "test" };
        db.OrganizationalUnits.AddRange(unit, branch);

        var cycle = new PlanningCycle { FiscalYearLabel = "FY2027", PlanCode = "P27", PlanType = "STRATEGIC_PLAN", CalendarType = "GC", Status = "ACTIVE", OwnerUnitId = unit.UnitId, StartDateUtc = DateTimeOffset.UtcNow.AddDays(-10), EndDateUtc = DateTimeOffset.UtcNow.AddDays(350) };
        var period = new FiscalPeriod { CycleId = cycle.CycleId, PeriodCode = "Q1", PeriodType = "QUARTERLY", SequenceNo = 1, LabelEn = "Q1", StartDateUtc = cycle.StartDateUtc, EndDateUtc = cycle.StartDateUtc.AddMonths(3), MonthsFrom = 1, MonthsTo = 3 };
        var persp = new Perspective { CycleId = cycle.CycleId, PerspectiveCode = "FIN", NameEn = "Financial", WeightPct = 100m, DisplayOrder = 1, IsActive = true };
        var obj = new StrategicObjective { CycleId = cycle.CycleId, PerspectiveId = persp.PerspectiveId, OwnerUnitId = unit.UnitId, ObjectiveCode = "OBJ-1", TitleEn = "Revenue", WeightPct = 100m, ApprovalStatus = "APPROVED", VersionNo = 1 };
        var srcKpi = new KPI { ObjectiveId = obj.ObjectiveId, OwnerUnitId = unit.UnitId, KpiCode = "K1", NameEn = "Total Revenue", KpiType = ScoringCodes.HigherIsBetter, Direction = "UP", AccumulationMethod = ScoringCodes.PointInTime, UnitOfMeasure = "ETB", AnnualTargetValue = 1000m, WeightPct = 50m, FloorPct = 0m, CapPct = 120m, EvidenceRequired = "OPTIONAL", MinVerificationLevel = "SELF", Status = "ACTIVE" };
        var tgtKpi = new KPI { ObjectiveId = obj.ObjectiveId, OwnerUnitId = branch.UnitId, KpiCode = "K2", NameEn = "Branch Revenue", KpiType = ScoringCodes.HigherIsBetter, Direction = "UP", AccumulationMethod = ScoringCodes.PointInTime, UnitOfMeasure = "ETB", AnnualTargetValue = 400m, WeightPct = 50m, FloorPct = 0m, CapPct = 120m, EvidenceRequired = "OPTIONAL", MinVerificationLevel = "SELF", Status = "ACTIVE" };
        db.PlanningCycles.Add(cycle);
        db.FiscalPeriods.Add(period);
        db.Perspectives.Add(persp);
        db.StrategicObjectives.Add(obj);
        db.KPIs.AddRange(srcKpi, tgtKpi);

        var map = new CascadeMap { SourceKpiId = srcKpi.KpiId, TargetKpiId = tgtKpi.KpiId, CascadeType = "Allocate", PreserveManualAdjustments = true, IsActive = true };
        db.CascadeMaps.Add(map);
        db.CascadeAllocationRules.Add(new CascadeAllocationRule { CascadeMapId = map.CascadeMapId, OrgUnitId = branch.UnitId, FactorValue = 0.4m, IsActive = true });

        db.PerformanceActuals.Add(new PerformanceActual
        {
            KpiId = srcKpi.KpiId,
            PeriodId = period.PeriodId,
            SubjectType = ScoringCodes.SubjectUnit,
            SubjectId = unit.UnitId,
            TargetValue = 1000m,
            RawActualValue = 950m,
            AchievementPct = 95m,
            VerificationStatus = "VERIFIED",
            ReportingStatus = "REPORTED",
            SubmittedBy = "test",
            ClientRecordedAtUtc = DateTimeOffset.UtcNow,
            ServerReceivedAtUtc = DateTimeOffset.UtcNow
        });
        db.ScoringBands.Add(new ScoringBand { BandName = "Green", MinValue = 90m, MaxValue = 120m, Score = 95m, RagCode = "Green", ColorCode = "#059669" });
        db.ValidationRules.Add(new ValidationRule { RuleCode = "DQ-NN", RuleType = "NonNegative", Severity = "Error", IsActive = true });
        await db.SaveChangesAsync();

        var closureCount = await new OrgClosureService(db).RebuildAsync();
        Assert.Equal(3, closureCount);

        var cascadeRun = await new CascadeExecutionService(db).ExecuteRunAsync(cycle.CycleId, period.PeriodId, "tester");
        Assert.Equal("Completed", cascadeRun.Status);
        Assert.Equal(1, cascadeRun.StepsSucceeded);
        Assert.True(await db.CascadeLineages.AnyAsync(l => l.CascadeRunId == cascadeRun.CascadeRunId && l.ComputedValue == 400m));

        var scoreRun = await new ScoreCalculationRunService(db).ExecuteRunAsync(cycle.CycleId, period.PeriodId, unit.UnitId, true, "tester");
        Assert.Equal("Completed", scoreRun.Status);
        Assert.True(scoreRun.LinesGenerated >= 4);

        var dqBatch = await new DataQualityEngineService(db).ValidatePeriodAsync(period.PeriodId, "ERP", "tester");
        Assert.Equal("Validated", dqBatch.Status);
        Assert.Equal(0, dqBatch.ErrorCount);
    }

    [Fact]
    public async Task AuthenticatedAdmin_CanCallV4EnterpriseEndpoints()
    {
        using var authedFactory = _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureServices(services =>
            {
                services.AddAuthentication("Test")
                    .AddScheme<AuthenticationSchemeOptions, TestAdminAuthHandler>("Test", _ => { });
            });
        });
        using var client = authedFactory.CreateClient();

        var regionResp = await client.PostAsJsonAsync("/api/v1/v4/regions", new { regionCode = "R-V4TEST", regionName = "Addis Central" });
        Assert.Equal(HttpStatusCode.Created, regionResp.StatusCode);

        var curResp = await client.PostAsJsonAsync("/api/v1/v4/currencies", new { currencyCode = "GBP", currencyName = "Pound Sterling", symbol = "GBP" });
        Assert.Equal(HttpStatusCode.Created, curResp.StatusCode);

        var rateResp = await client.PostAsJsonAsync("/api/v1/v4/exchange-rates", new { fromCurrency = "GBP", toCurrency = "ETB", rate = 158m });
        Assert.Equal(HttpStatusCode.Created, rateResp.StatusCode);

        var fxResp = await client.PostAsJsonAsync("/api/v1/v4/currencies/convert", new { amount = 10m, fromCurrency = "GBP", toCurrency = "ETB" });
        Assert.Equal(HttpStatusCode.OK, fxResp.StatusCode);

        var closureResp = await client.PostAsJsonAsync("/api/v1/v4/org-closure/rebuild", new { });
        Assert.Equal(HttpStatusCode.OK, closureResp.StatusCode);
    }
}
