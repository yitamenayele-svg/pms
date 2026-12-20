using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>Maintains the OrgClosureNode transitive closure hierarchy for O(1) subtree and RLS lookups.</summary>
public sealed class OrgClosureService
{
    private readonly EpmsDbContext _db;
    public OrgClosureService(EpmsDbContext db) { _db = db; }

    public async Task<int> RebuildAsync(CancellationToken ct = default)
    {
        var units = await _db.OrganizationalUnits.AsNoTracking()
            .Select(u => new { u.UnitId, u.ParentUnitId })
            .ToListAsync(ct);

        var pairs = EnterpriseV4Calculators.BuildOrgClosure(units.Select(u => (u.UnitId, u.ParentUnitId)));
        var existing = await _db.OrgClosureNodes.ToListAsync(ct);
        if (existing.Count > 0)
            _db.OrgClosureNodes.RemoveRange(existing);

        var now = DateTimeOffset.UtcNow;
        foreach (var p in pairs)
        {
            _db.OrgClosureNodes.Add(new OrgClosureNode
            {
                AncestorUnitId = p.AncestorUnitId,
                DescendantUnitId = p.DescendantUnitId,
                Depth = p.Depth,
                RebuiltAtUtc = now
            });
        }
        await _db.SaveChangesAsync(ct);
        return pairs.Count;
    }

    public Task<List<Guid>> GetDescendantIdsAsync(Guid rootUnitId, CancellationToken ct = default)
        => _db.OrgClosureNodes.AsNoTracking()
            .Where(c => c.AncestorUnitId == rootUnitId)
            .OrderBy(c => c.Depth)
            .Select(c => c.DescendantUnitId)
            .ToListAsync(ct);
}

/// <summary>Converts monetary KPI values across currencies using effective ExchangeRates and stores audit metadata.</summary>
public sealed class CurrencyConversionService
{
    private readonly EpmsDbContext _db;
    public CurrencyConversionService(EpmsDbContext db) { _db = db; }

    public async Task<EnterpriseV4Calculators.CurrencyConversionResult> ConvertAsync(
        decimal amount, string fromCurrency, string toCurrency, DateTime? asOfDate = null, CancellationToken ct = default)
    {
        var rates = await _db.ExchangeRates.AsNoTracking().ToListAsync(ct);
        return EnterpriseV4Calculators.ConvertCurrency(amount, fromCurrency, toCurrency, asOfDate ?? DateTime.UtcNow.Date, rates);
    }
}

/// <summary>Executes CascadeMap allocation/formula rules with manual-override preservation and lineage logging.</summary>
public sealed class CascadeExecutionService
{
    private readonly EpmsDbContext _db;
    public CascadeExecutionService(EpmsDbContext db) { _db = db; }

    public async Task<CascadeRun> ExecuteRunAsync(Guid cycleId, Guid periodId, string actorUserId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var run = new CascadeRun
        {
            RunCode = $"CR-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
            CycleId = cycleId,
            PeriodId = periodId,
            Status = "Running",
            StartedAtUtc = now,
            TriggeredBy = actorUserId,
            CreatedAtUtc = now
        };
        _db.CascadeRuns.Add(run);
        await _db.SaveChangesAsync(ct);

        var maps = await _db.CascadeMaps.AsNoTracking().Where(m => m.IsActive).ToListAsync(ct);
        var rules = await _db.CascadeAllocationRules.AsNoTracking().Where(r => r.IsActive).ToListAsync(ct);
        var kpis = await _db.KPIs.AsNoTracking().ToDictionaryAsync(k => k.KpiId, ct);

        int order = 1;
        int succeeded = 0;
        int skipped = 0;

        foreach (var map in maps)
        {
            var step = new CascadeRunStep
            {
                CascadeRunId = run.CascadeRunId,
                CascadeMapId = map.CascadeMapId,
                StepOrder = order++,
                ProcessedAtUtc = DateTimeOffset.UtcNow
            };

            if (!kpis.TryGetValue(map.SourceKpiId, out var srcKpi) || !kpis.TryGetValue(map.TargetKpiId, out var tgtKpi))
            {
                step.Status = "Skipped";
                step.ErrorMessage = "Source or target KPI not found.";
                skipped++;
                _db.CascadeRunSteps.Add(step);
                continue;
            }

            decimal sourceVal = srcKpi.AnnualTargetValue ?? 100m;
            var mapRules = rules.Where(r => r.CascadeMapId == map.CascadeMapId && (r.PeriodId == null || r.PeriodId == periodId)).ToList();
            if (mapRules.Count == 0 && tgtKpi.OwnerUnitId is Guid ownerUid)
                mapRules.Add(new CascadeAllocationRule { CascadeMapId = map.CascadeMapId, OrgUnitId = ownerUid, FactorValue = 1m });

            foreach (var r in mapRules)
            {
                decimal computed = EnterpriseV4Calculators.EvaluateCascadeValue(map.CascadeType, sourceVal, r.FactorValue, map.FormulaExpression);
                var existingTarget = await _db.KpiPeriodTargets
                    .FirstOrDefaultAsync(t => t.KpiId == tgtKpi.KpiId && t.PeriodId == periodId && t.SubjectId == r.OrgUnitId, ct);

                if (existingTarget is not null && map.PreserveManualAdjustments && existingTarget.TargetKind == "MANUAL_OVERRIDE")
                {
                    skipped++;
                    continue;
                }

                if (existingTarget is null)
                {
                    _db.KpiPeriodTargets.Add(new KpiPeriodTarget
                    {
                        KpiId = tgtKpi.KpiId,
                        PeriodId = periodId,
                        SubjectType = ScoringCodes.SubjectUnit,
                        SubjectId = r.OrgUnitId,
                        TargetValue = computed,
                        ConvertedTargetValue = computed,
                        TargetKind = "CASCADE_RUN",
                        VersionNo = 1,
                        Status = "DRAFT",
                        CreatedAtUtc = DateTimeOffset.UtcNow,
                        CreatedBy = actorUserId
                    });
                }
                else
                {
                    existingTarget.TargetValue = computed;
                    existingTarget.ConvertedTargetValue = computed;
                    existingTarget.VersionNo += 1;
                }

                _db.CascadeLineages.Add(new CascadeLineage
                {
                    CascadeRunId = run.CascadeRunId,
                    ParentKpiId = map.SourceKpiId,
                    ChildKpiId = map.TargetKpiId,
                    OrgUnitId = r.OrgUnitId,
                    PeriodId = periodId,
                    ComputedValue = computed,
                    CascadeType = map.CascadeType,
                    ComputedAtUtc = DateTimeOffset.UtcNow
                });
            }

            step.Status = "Completed";
            succeeded++;
            _db.CascadeRunSteps.Add(step);
        }

        run.StepsSucceeded = succeeded;
        run.StepsSkipped = skipped;
        run.Status = skipped > 0 && succeeded == 0 ? "Partial" : "Completed";
        run.CompletedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return run;
    }
}

/// <summary>Executes versioned ScoreCalculationRuns emitting multi-grain ScorecardLines and unit Scorecards.</summary>
public sealed class ScoreCalculationRunService
{
    private readonly EpmsDbContext _db;
    public ScoreCalculationRunService(EpmsDbContext db) { _db = db; }

    public async Task<ScoreCalculationRun> ExecuteRunAsync(Guid cycleId, Guid periodId, Guid? orgUnitId, bool isFinal, string actorUserId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var priorCount = await _db.ScoreCalculationRuns.CountAsync(r => r.CycleId == cycleId && r.PeriodId == periodId, ct);
        var run = new ScoreCalculationRun
        {
            RunCode = $"SCR-{DateTime.UtcNow:yyyyMMddHHmmss}-V{priorCount + 1}",
            CycleId = cycleId,
            PeriodId = periodId,
            OrgUnitId = orgUnitId,
            CalculationVersion = priorCount + 1,
            Status = "Running",
            StartedAtUtc = now,
            TriggeredBy = actorUserId,
            IsFinal = isFinal,
            CreatedAtUtc = now
        };
        _db.ScoreCalculationRuns.Add(run);
        await _db.SaveChangesAsync(ct);

        var perspectives = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycleId).ToListAsync(ct);
        var objectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycleId).ToListAsync(ct);
        var kpis = await _db.KPIs.AsNoTracking().ToListAsync(ct);
        var actuals = await _db.PerformanceActuals.AsNoTracking().Where(a => a.PeriodId == periodId).ToListAsync(ct);
        var bands = await _db.ScoringBands.AsNoTracking().ToListAsync(ct);
        var units = orgUnitId is Guid uid
            ? await _db.OrganizationalUnits.AsNoTracking().Where(u => u.UnitId == uid).ToListAsync(ct)
            : await _db.OrganizationalUnits.AsNoTracking().Where(u => u.IsActive).ToListAsync(ct);

        int lineCount = 0;

        foreach (var unit in units)
        {
            var unitObjs = objectives.Where(o => o.OwnerUnitId == unit.UnitId).ToList();
            if (unitObjs.Count == 0 && unit.LevelStage == 1)
                unitObjs = objectives;
            if (unitObjs.Count == 0) continue;

            var scorecard = await _db.Scorecards.FirstOrDefaultAsync(s => s.OrgUnitId == unit.UnitId && s.PeriodId == periodId, ct);
            if (scorecard is null)
            {
                scorecard = new Scorecard
                {
                    CycleId = cycleId,
                    OrgUnitId = unit.UnitId,
                    PeriodId = periodId,
                    Status = isFinal ? "Published" : "Draft",
                    CreatedAtUtc = now
                };
                _db.Scorecards.Add(scorecard);
                await _db.SaveChangesAsync(ct);
            }

            var perspectiveScores = new List<(Guid PerspectiveId, decimal Score, decimal Weight)>();

            foreach (var persp in perspectives)
            {
                var pObjs = unitObjs.Where(o => o.PerspectiveId == persp.PerspectiveId).ToList();
                if (pObjs.Count == 0) continue;

                var objScores = new List<(Guid ObjectiveId, decimal Score, decimal Weight)>();
                foreach (var obj in pObjs)
                {
                    var objKpis = kpis.Where(k => k.ObjectiveId == obj.ObjectiveId).ToList();
                    if (objKpis.Count == 0) continue;

                    decimal kpiWeightedSum = 0m;
                    decimal kpiWeightTotal = 0m;
                    foreach (var kpi in objKpis)
                    {
                        var actual = actuals.Where(a => a.KpiId == kpi.KpiId && (a.SubjectId == unit.UnitId || unit.LevelStage == 1))
                            .OrderByDescending(a => a.ServerReceivedAtUtc)
                            .FirstOrDefault();
                        decimal ach = actual?.AchievementPct ?? 0m;
                        var (_, rag, _, _) = EnterpriseV4Calculators.EvaluateBand(ach, kpi.KpiId, bands);
                        decimal w = kpi.WeightPct > 0 ? kpi.WeightPct : 100m / objKpis.Count;
                        decimal ws = Math.Round(ach * w / 100m, 4);

                        _db.ScorecardLines.Add(new ScorecardLine
                        {
                            ScoreCalculationRunId = run.ScoreCalculationRunId,
                            ScorecardId = scorecard.ScorecardId,
                            OrgUnitId = unit.UnitId,
                            PerspectiveId = persp.PerspectiveId,
                            ObjectiveId = obj.ObjectiveId,
                            KpiId = kpi.KpiId,
                            LineType = "KPI",
                            RawScore = ach,
                            WeightedScore = ws,
                            Weight = w,
                            AchievementPct = ach,
                            RAGStatus = rag,
                            CalculatedAtUtc = DateTimeOffset.UtcNow
                        });
                        lineCount++;
                        kpiWeightedSum += ach * w;
                        kpiWeightTotal += w;
                    }

                    decimal objScore = kpiWeightTotal > 0 ? Math.Round(kpiWeightedSum / kpiWeightTotal, 4) : 0m;
                    var (_, objRag, _, _) = EnterpriseV4Calculators.EvaluateBand(objScore, null, bands);
                    _db.ScorecardLines.Add(new ScorecardLine
                    {
                        ScoreCalculationRunId = run.ScoreCalculationRunId,
                        ScorecardId = scorecard.ScorecardId,
                        OrgUnitId = unit.UnitId,
                        PerspectiveId = persp.PerspectiveId,
                        ObjectiveId = obj.ObjectiveId,
                        LineType = "Objective",
                        RawScore = objScore,
                        WeightedScore = Math.Round(objScore * obj.WeightPct / 100m, 4),
                        Weight = obj.WeightPct,
                        AchievementPct = objScore,
                        RAGStatus = objRag,
                        CalculatedAtUtc = DateTimeOffset.UtcNow
                    });
                    lineCount++;
                    objScores.Add((obj.ObjectiveId, objScore, obj.WeightPct > 0 ? obj.WeightPct : 100m));
                }

                if (objScores.Count == 0) continue;
                decimal oW = objScores.Sum(x => x.Weight);
                decimal perspScore = oW > 0 ? Math.Round(objScores.Sum(x => x.Score * x.Weight) / oW, 4) : 0m;
                var (_, perspRag, _, _) = EnterpriseV4Calculators.EvaluateBand(perspScore, null, bands);
                _db.ScorecardLines.Add(new ScorecardLine
                {
                    ScoreCalculationRunId = run.ScoreCalculationRunId,
                    ScorecardId = scorecard.ScorecardId,
                    OrgUnitId = unit.UnitId,
                    PerspectiveId = persp.PerspectiveId,
                    LineType = "Perspective",
                    RawScore = perspScore,
                    WeightedScore = Math.Round(perspScore * persp.WeightPct / 100m, 4),
                    Weight = persp.WeightPct,
                    AchievementPct = perspScore,
                    RAGStatus = perspRag,
                    CalculatedAtUtc = DateTimeOffset.UtcNow
                });
                lineCount++;
                perspectiveScores.Add((persp.PerspectiveId, perspScore, persp.WeightPct > 0 ? persp.WeightPct : 25m));
            }

            if (perspectiveScores.Count > 0)
            {
                decimal pW = perspectiveScores.Sum(x => x.Weight);
                decimal overall = pW > 0 ? Math.Round(perspectiveScores.Sum(x => x.Score * x.Weight) / pW, 4) : 0m;
                var (_, overallRag, _, _) = EnterpriseV4Calculators.EvaluateBand(overall, null, bands);
                scorecard.OverallScore = overall;
                scorecard.OverallRAG = overallRag;
                scorecard.LastCalculationRunId = run.ScoreCalculationRunId;
                if (isFinal) scorecard.Status = "Published";

                _db.ScorecardLines.Add(new ScorecardLine
                {
                    ScoreCalculationRunId = run.ScoreCalculationRunId,
                    ScorecardId = scorecard.ScorecardId,
                    OrgUnitId = unit.UnitId,
                    LineType = "Scorecard",
                    RawScore = overall,
                    WeightedScore = overall,
                    Weight = 100m,
                    AchievementPct = overall,
                    RAGStatus = overallRag,
                    CalculatedAtUtc = DateTimeOffset.UtcNow
                });
                lineCount++;
            }
        }

        run.LinesGenerated = lineCount;
        run.Status = "Completed";
        run.CompletedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return run;
    }
}

/// <summary>Evaluates DataLoadBatches against ValidationRules and manages ValidationResult resolution.</summary>
public sealed class DataQualityEngineService
{
    private readonly EpmsDbContext _db;
    public DataQualityEngineService(EpmsDbContext db) { _db = db; }

    public async Task<DataLoadBatch> ValidatePeriodAsync(Guid periodId, string sourceSystem, string actorUserId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var actuals = await _db.PerformanceActuals.AsNoTracking().Where(a => a.PeriodId == periodId).ToListAsync(ct);
        var rules = await _db.ValidationRules.AsNoTracking().Where(r => r.IsActive).ToListAsync(ct);

        var batch = new DataLoadBatch
        {
            BatchCode = $"DQ-{DateTime.UtcNow:yyyyMMddHHmmss}",
            SourceSystem = string.IsNullOrWhiteSpace(sourceSystem) ? "MANUAL" : sourceSystem.ToUpperInvariant(),
            PeriodId = periodId,
            LoadedAtUtc = now,
            LoadedBy = actorUserId,
            RowCount = actuals.Count,
            Status = "Pending"
        };
        _db.DataLoadBatches.Add(batch);
        await _db.SaveChangesAsync(ct);

        int errors = 0;
        foreach (var actual in actuals)
        {
            var applicableRules = rules.Where(r => r.KpiId == null || r.KpiId == actual.KpiId);
            foreach (var rule in applicableRules)
            {
                var err = EnterpriseV4Calculators.EvaluateValidationRule(rule, actual);
                if (err is null) continue;
                errors++;
                _db.ValidationResults.Add(new ValidationResult
                {
                    ValidationRuleId = rule.ValidationRuleId,
                    DataLoadBatchId = batch.DataLoadBatchId,
                    ActualId = actual.ActualId,
                    KpiId = actual.KpiId,
                    Severity = rule.Severity,
                    ErrorDescription = err,
                    ResolutionStatus = "Open",
                    CreatedAtUtc = DateTimeOffset.UtcNow
                });
            }
        }

        batch.ErrorCount = errors;
        batch.Status = errors > 0 ? "HasErrors" : "Validated";
        await _db.SaveChangesAsync(ct);
        return batch;
    }
}
