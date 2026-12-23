using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>
/// Transactional hierarchical plan & selective cascading/cloning service.
/// Clones full cycles, subordinate child plans, or selectively chosen Perspectives, Objectives, and KPIs
/// with optional target scaling, owner reassignment, formula versions, and milestones—strictly never
/// copying historical actuals, finalized snapshots, workflows, or evidence documents.
/// </summary>
public sealed class CascadingCloneService
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;

    public CascadingCloneService(EpmsDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<PlanCloneSummary> CloneAsync(PlanCloneRequest req, string actorUserId, CancellationToken ct = default)
    {
        var errors = PlanningValidators.ValidateCloneRequest(req);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        var source = await _db.PlanningCycles.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == req.SourceCycleId, ct)
            ?? throw new KeyNotFoundException($"Source planning cycle {req.SourceCycleId} was not found.");

        bool labelExists = await _db.PlanningCycles.AnyAsync(c => c.FiscalYearLabel == req.NewPlanLabel.Trim(), ct);
        if (labelExists)
            throw new InvalidOperationException($"ERR_CYCLE_EXISTS: A plan labeled '{req.NewPlanLabel}' already exists.");

        Guid? parentCycleId = req.ParentCycleId ?? (string.Equals(req.CloneMode, "SUBORDINATE_CHILD", StringComparison.OrdinalIgnoreCase)
            ? source.CycleId
            : null);

        var sourcePeriods = await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == source.CycleId).OrderBy(p => p.SequenceNo).ToListAsync(ct);
        var sourceThemes = req.CopyThemes
            ? await _db.StrategicThemes.AsNoTracking().Where(t => t.CycleId == source.CycleId && t.Status == "ACTIVE").ToListAsync(ct)
            : new List<StrategicTheme>();
        var allPerspectives = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == source.CycleId).OrderBy(p => p.DisplayOrder).ToListAsync(ct);
        var allObjectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == source.CycleId).OrderBy(o => o.ObjectiveCode).ToListAsync(ct);
        var allObjIds = allObjectives.Select(o => o.ObjectiveId).ToHashSet();
        var allKpis = allObjIds.Count == 0
            ? new List<KPI>()
            : await _db.KPIs.AsNoTracking().Where(k => allObjIds.Contains(k.ObjectiveId)).OrderBy(k => k.KpiCode).ToListAsync(ct);

        // Determine selected items (full vs selective)
        HashSet<Guid> selectedKpiIds;
        HashSet<Guid> selectedObjIds;
        HashSet<Guid> selectedPerspIds;

        if (string.Equals(req.CloneMode, "SELECTIVE", StringComparison.OrdinalIgnoreCase))
        {
            var explicitPersp = req.PerspectiveIds.ToHashSet();
            var explicitObj = req.ObjectiveIds.ToHashSet();
            var explicitKpi = req.KpiIds.ToHashSet();

            selectedKpiIds = new HashSet<Guid>(explicitKpi);
            // Any explicitly selected objective also pulls its KPIs if no specific KPIs under that objective were listed
            foreach (var objId in explicitObj)
            {
                var kpisUnder = allKpis.Where(k => k.ObjectiveId == objId).Select(k => k.KpiId).ToList();
                if (!kpisUnder.Any(id => explicitKpi.Contains(id)))
                    foreach (var kid in kpisUnder) selectedKpiIds.Add(kid);
            }
            // Any explicitly selected perspective pulls all its objectives/KPIs unless narrower selections exist under it
            foreach (var pid in explicitPersp)
            {
                var objsUnder = allObjectives.Where(o => o.PerspectiveId == pid).ToList();
                bool hasNarrowerObj = objsUnder.Any(o => explicitObj.Contains(o.ObjectiveId));
                if (!hasNarrowerObj)
                {
                    foreach (var o in objsUnder)
                    {
                        explicitObj.Add(o.ObjectiveId);
                        foreach (var k in allKpis.Where(k => k.ObjectiveId == o.ObjectiveId))
                            selectedKpiIds.Add(k.KpiId);
                    }
                }
            }

            // Ensure parent objectives and parent perspectives are automatically included for closure
            selectedObjIds = new HashSet<Guid>(explicitObj);
            foreach (var k in allKpis.Where(k => selectedKpiIds.Contains(k.KpiId)))
                selectedObjIds.Add(k.ObjectiveId);

            selectedPerspIds = new HashSet<Guid>(explicitPersp);
            foreach (var o in allObjectives.Where(o => selectedObjIds.Contains(o.ObjectiveId)))
                selectedPerspIds.Add(o.PerspectiveId);
        }
        else
        {
            selectedPerspIds = allPerspectives.Select(p => p.PerspectiveId).ToHashSet();
            selectedObjIds = allObjectives.Select(o => o.ObjectiveId).ToHashSet();
            selectedKpiIds = allKpis.Select(k => k.KpiId).ToHashSet();
        }

        var chosenPerspectives = allPerspectives.Where(p => selectedPerspIds.Contains(p.PerspectiveId)).ToList();
        var chosenObjectives = allObjectives.Where(o => selectedObjIds.Contains(o.ObjectiveId)).ToList();
        var chosenKpis = allKpis.Where(k => selectedKpiIds.Contains(k.KpiId)).ToList();

        // Execute atomically inside a transaction (skipped only for InMemory test provider)
        var useTx = _db.Database.IsRelational();
        await using var tx = useTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        DateTimeOffset targetStart = req.StartDateUtc ?? (parentCycleId.HasValue ? source.StartDateUtc : source.StartDateUtc.AddYears(1));
        DateTimeOffset targetEnd = req.EndDateUtc ?? (parentCycleId.HasValue ? source.EndDateUtc : source.EndDateUtc.AddYears(1));
        TimeSpan shift = targetStart - source.StartDateUtc;

        var newCycle = new PlanningCycle
        {
            CycleId = Guid.NewGuid(),
            FiscalYearLabel = req.NewPlanLabel.Trim(),
            PlanCode = string.IsNullOrWhiteSpace(req.PlanCode) ? $"PLN-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}" : req.PlanCode.Trim(),
            PlanType = req.PlanType.ToUpperInvariant(),
            ParentCycleId = parentCycleId,
            SourceCycleId = source.CycleId,
            OwnerUnitId = req.TargetOwnerUnitId ?? source.OwnerUnitId,
            Description = req.Description ?? $"Cloned from {source.FiscalYearLabel} ({req.CloneMode})",
            VersionNo = 1,
            CalendarType = source.CalendarType,
            StartDateUtc = targetStart,
            EndDateUtc = targetEnd,
            Status = req.ResetApprovalsToDraft ? "DRAFT" : "SUBMITTED",
            CapPolicyDefaultPct = source.CapPolicyDefaultPct,
            WeightTolerancePct = source.WeightTolerancePct,
            FinalizationCompletenessGatePct = source.FinalizationCompletenessGatePct,
            PipTriggerThresholdPct = source.PipTriggerThresholdPct,
            AdvisoryWarningThresholdPct = source.AdvisoryWarningThresholdPct
        };
        _db.PlanningCycles.Add(newCycle);
        await _db.SaveChangesAsync(ct);

        // Periods
        var periodMap = new Dictionary<Guid, Guid>();
        foreach (var p in sourcePeriods)
        {
            var np = new FiscalPeriod
            {
                PeriodId = Guid.NewGuid(),
                CycleId = newCycle.CycleId,
                PeriodCode = p.PeriodCode,
                PeriodType = p.PeriodType,
                SequenceNo = p.SequenceNo,
                LabelEn = p.LabelEn,
                LabelAm = p.LabelAm,
                StartDateUtc = p.StartDateUtc.Add(shift),
                EndDateUtc = p.EndDateUtc.Add(shift),
                MonthsFrom = p.MonthsFrom,
                MonthsTo = p.MonthsTo,
                SubmissionOpensAtUtc = p.SubmissionOpensAtUtc?.Add(shift),
                SubmissionClosesAtUtc = p.SubmissionClosesAtUtc?.Add(shift),
                IsLocked = false
            };
            _db.FiscalPeriods.Add(np);
            periodMap[p.PeriodId] = np.PeriodId;
        }

        // Themes
        var themeMap = new Dictionary<Guid, Guid>();
        foreach (var th in sourceThemes)
        {
            var codeSuffix = parentCycleId.HasValue ? $"-{Guid.NewGuid().ToString("N")[..3].ToUpperInvariant()}" : "";
            var nth = new StrategicTheme
            {
                ThemeId = Guid.NewGuid(),
                CycleId = newCycle.CycleId,
                ThemeCode = th.ThemeCode + codeSuffix,
                NameEn = th.NameEn,
                NameAm = th.NameAm,
                Description = th.Description,
                OwnerEmployeeId = req.TargetOwnerEmployeeId ?? th.OwnerEmployeeId,
                DisplayOrder = th.DisplayOrder,
                Status = "ACTIVE",
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _db.StrategicThemes.Add(nth);
            themeMap[th.ThemeId] = nth.ThemeId;
        }
        await _db.SaveChangesAsync(ct);

        // Perspectives (normalize weights if selective subset and PreserveWeights == false)
        decimal perspTotalWeight = chosenPerspectives.Sum(p => p.WeightPct);
        var perspectiveMap = new Dictionary<Guid, Guid>();
        foreach (var p in chosenPerspectives)
        {
            decimal w = (!req.PreserveWeights && perspTotalWeight > 0)
                ? Math.Round(p.WeightPct / perspTotalWeight * 100m, 2)
                : p.WeightPct;
            var np = new Perspective
            {
                PerspectiveId = Guid.NewGuid(),
                CycleId = newCycle.CycleId,
                PerspectiveCode = p.PerspectiveCode,
                NameEn = p.NameEn,
                NameAm = p.NameAm,
                WeightPct = w,
                DisplayOrder = p.DisplayOrder,
                IsActive = p.IsActive,
                SourcePerspectiveId = p.PerspectiveId,
                IsInheritedConfig = true,
                IsLocallyOverridden = false
            };
            _db.Perspectives.Add(np);
            perspectiveMap[p.PerspectiveId] = np.PerspectiveId;
        }
        await _db.SaveChangesAsync(ct);

        // Strategic Objectives
        var objectiveMap = new Dictionary<Guid, Guid>();
        var objectivePerspectiveMap = new Dictionary<Guid, Guid>();
        foreach (var o in chosenObjectives)
        {
            var newPerspId = perspectiveMap[o.PerspectiveId];
            var no = new StrategicObjective
            {
                ObjectiveId = Guid.NewGuid(),
                CycleId = newCycle.CycleId,
                PerspectiveId = newPerspId,
                OwnerUnitId = req.TargetOwnerUnitId ?? o.OwnerUnitId,
                OwnerEmployeeId = req.TargetOwnerEmployeeId ?? o.OwnerEmployeeId,
                ThemeId = o.ThemeId is Guid tid && themeMap.TryGetValue(tid, out var ntid) ? ntid : null,
                ObjectiveCode = o.ObjectiveCode,
                TitleEn = o.TitleEn,
                TitleAm = o.TitleAm,
                Description = o.Description,
                WeightPct = o.WeightPct,
                ApprovalStatus = req.ResetApprovalsToDraft ? "DRAFT" : "APPROVED",
                VersionNo = 1,
                SupersedesObjectiveId = o.ObjectiveId,
                SourceObjectiveId = o.ObjectiveId,
                IsInheritedConfig = true,
                IsLocallyOverridden = false,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _db.StrategicObjectives.Add(no);
            objectiveMap[o.ObjectiveId] = no.ObjectiveId;
            objectivePerspectiveMap[o.ObjectiveId] = newPerspId;
        }
        await _db.SaveChangesAsync(ct);

        // KPIs
        decimal factor = 1m + (req.TargetAdjustmentPct / 100m);
        var kpiMap = new Dictionary<Guid, Guid>();
        foreach (var k in chosenKpis)
        {
            if (!objectiveMap.TryGetValue(k.ObjectiveId, out var newObjId)) continue;
            decimal? scaledTarget = k.AnnualTargetValue.HasValue
                ? Math.Round(k.AnnualTargetValue.Value * factor, 4)
                : null;
            if (req.TargetOverrides is not null && req.TargetOverrides.TryGetValue(k.KpiId, out var overrideVal))
                scaledTarget = overrideVal;

            var nk = new KPI
            {
                KpiId = Guid.NewGuid(),
                ObjectiveId = newObjId,
                PerspectiveId = objectivePerspectiveMap.TryGetValue(k.ObjectiveId, out var mappedPerspId) ? mappedPerspId : null,
                KpiCode = k.KpiCode,
                NameEn = k.NameEn,
                NameAm = k.NameAm,
                Description = k.Description,
                KpiType = k.KpiType,
                Direction = k.Direction,
                AccumulationMethod = k.AccumulationMethod,
                UnitOfMeasure = k.UnitOfMeasure,
                CurrencyCode = k.CurrencyCode,
                BaselineValue = k.BaselineValue,
                AnnualTargetValue = scaledTarget,
                IsBaselineRelative = k.IsBaselineRelative,
                WeightPct = k.WeightPct,
                FloorPct = k.FloorPct,
                CapPct = k.CapPct,
                ToleranceInner = k.ToleranceInner,
                ToleranceOuter = k.ToleranceOuter,
                ZeroTargetPenaltyScale = k.ZeroTargetPenaltyScale,
                LateCreditPct = k.LateCreditPct,
                EvidenceRequired = k.EvidenceRequired,
                AllowedFileTypes = k.AllowedFileTypes,
                MinVerificationLevel = k.MinVerificationLevel,
                Status = req.ResetApprovalsToDraft ? "DRAFT" : "SUBMITTED",
                CreatedAtUtc = DateTimeOffset.UtcNow,
                MeasurementFrequency = k.MeasurementFrequency,
                TargetStartDateUtc = k.TargetStartDateUtc?.Add(shift),
                TargetCompletionDateUtc = k.TargetCompletionDateUtc?.Add(shift),
                MeasurementStartDateUtc = k.MeasurementStartDateUtc?.Add(shift),
                MeasurementEndDateUtc = k.MeasurementEndDateUtc?.Add(shift),
                Category = k.Category,
                IsLeadingIndicator = k.IsLeadingIndicator,
                OwnerUnitId = req.TargetOwnerUnitId ?? k.OwnerUnitId,
                OwnerEmployeeId = req.TargetOwnerEmployeeId ?? k.OwnerEmployeeId,
                SourceKpiId = k.KpiId,
                IsInheritedConfig = true,
                IsLocallyOverridden = req.TargetOverrides?.ContainsKey(k.KpiId) == true || req.TargetAdjustmentPct != 0m
            };
            _db.KPIs.Add(nk);
            kpiMap[k.KpiId] = nk.KpiId;
        }
        await _db.SaveChangesAsync(ct);

        // Formula versions (cloned as unapproved draft)
        int formulasCloned = 0;
        if (kpiMap.Count > 0)
        {
            var srcFormulaVersions = await _db.KPIFormulaVersions.AsNoTracking()
                .Where(fv => kpiMap.Keys.Contains(fv.KpiId)).ToListAsync(ct);
            foreach (var fv in srcFormulaVersions)
            {
                var newKpiId = kpiMap[fv.KpiId];
                var nfv = new KPIFormulaVersion
                {
                    FormulaVersionId = Guid.NewGuid(),
                    KpiId = newKpiId,
                    VersionNo = fv.VersionNo,
                    ExpressionAst = fv.ExpressionAst,
                    ExpressionText = fv.ExpressionText,
                    Direction = fv.Direction,
                    AccumulationMethod = fv.AccumulationMethod,
                    FloorPct = fv.FloorPct,
                    CapPct = fv.CapPct,
                    ToleranceInner = fv.ToleranceInner,
                    ToleranceOuter = fv.ToleranceOuter,
                    ZeroTargetPenaltyScale = fv.ZeroTargetPenaltyScale,
                    LateCreditPct = fv.LateCreditPct,
                    EffectiveFromPeriodId = fv.EffectiveFromPeriodId is Guid efp && periodMap.TryGetValue(efp, out var nefp) ? nefp : null,
                    ApprovedBy = null,
                    CreatedAtUtc = DateTimeOffset.UtcNow
                };
                _db.KPIFormulaVersions.Add(nfv);
                formulasCloned++;

                var srcKpi = chosenKpis.FirstOrDefault(k => k.KpiId == fv.KpiId);
                if (srcKpi?.CurrentFormulaVersionId == fv.FormulaVersionId)
                {
                    var trackedKpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == newKpiId, ct);
                    if (trackedKpi is not null) trackedKpi.CurrentFormulaVersionId = nfv.FormulaVersionId;
                }
            }
        }

        // Milestones (dates shifted, completion/verified cleared)
        int milestonesCloned = 0;
        if (kpiMap.Count > 0)
        {
            var srcMilestones = await _db.KPIMilestones.AsNoTracking()
                .Where(m => kpiMap.Keys.Contains(m.KpiId)).ToListAsync(ct);
            foreach (var m in srcMilestones)
            {
                _db.KPIMilestones.Add(new KPIMilestone
                {
                    MilestoneId = Guid.NewGuid(),
                    KpiId = kpiMap[m.KpiId],
                    TitleEn = m.TitleEn,
                    TitleAm = m.TitleAm,
                    WeightPct = m.WeightPct,
                    DueDateUtc = m.DueDateUtc.Add(shift),
                    CompletionFactorPct = m.CompletionFactorPct,
                    CompletedAtUtc = null,
                    VerifiedBy = null
                });
                milestonesCloned++;
            }
        }

        // Cascading links internal to the selected objectives/KPIs
        int linksCloned = 0;
        if (req.CopyCascadingLinks && objectiveMap.Count > 0)
        {
            var srcLinks = await _db.ObjectiveCascadingLinks.AsNoTracking()
                .Where(l => l.CycleId == source.CycleId).ToListAsync(ct);
            foreach (var l in srcLinks)
            {
                if (!objectiveMap.TryGetValue(l.ParentObjectiveId, out var pNew)
                    || !objectiveMap.TryGetValue(l.ChildObjectiveId, out var cNew))
                    continue;
                if (!objectivePerspectiveMap.TryGetValue(l.ParentObjectiveId, out var pPersp)
                    || !objectivePerspectiveMap.TryGetValue(l.ChildObjectiveId, out var cPersp)
                    || pPersp != cPersp)
                    continue;
                _db.ObjectiveCascadingLinks.Add(new ObjectiveCascadingLink
                {
                    LinkId = Guid.NewGuid(),
                    CycleId = newCycle.CycleId,
                    PerspectiveId = pPersp,
                    ParentObjectiveId = pNew,
                    ChildObjectiveId = cNew,
                    ParentKpiId = l.ParentKpiId is Guid pk && kpiMap.TryGetValue(pk, out var npk) ? npk : null,
                    ChildKpiId = l.ChildKpiId is Guid ck && kpiMap.TryGetValue(ck, out var nck) ? nck : null,
                    CascadeMode = l.CascadeMode,
                    ContributionWeightPct = l.ContributionWeightPct,
                    AllocatedTargetValue = l.AllocatedTargetValue.HasValue ? Math.Round(l.AllocatedTargetValue.Value * factor, 4) : null,
                    AllocationSharePct = l.AllocationSharePct,
                    ApprovalStatus = req.ResetApprovalsToDraft ? "DRAFT" : "SUBMITTED",
                    EffectiveFrom = targetStart.UtcDateTime.Date
                });
                linksCloned++;
            }
        }

        var cloneLog = new StrategicPlanCloneLog
        {
            CloneId = Guid.NewGuid(),
            SourceCycleId = source.CycleId,
            TargetCycleId = newCycle.CycleId,
            CloneMode = req.CloneMode.ToUpperInvariant(),
            ClonedPerspectivesCount = chosenPerspectives.Count,
            ClonedObjectivesCount = chosenObjectives.Count,
            ClonedKpisCount = chosenKpis.Count,
            PreserveWeights = req.PreserveWeights,
            TargetAdjustmentPct = req.TargetAdjustmentPct,
            SelectionSummaryJson = JsonSerializer.Serialize(new
            {
                req.PlanType,
                req.ParentCycleId,
                req.TargetOwnerUnitId,
                perspectives = chosenPerspectives.Select(p => p.PerspectiveCode),
                objectives = chosenObjectives.Select(o => o.ObjectiveCode),
                kpis = chosenKpis.Select(k => k.KpiCode)
            }),
            ActorUserId = actorUserId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.StrategicPlanCloneLogs.Add(cloneLog);
        await _db.SaveChangesAsync(ct);

        if (tx is not null) await tx.CommitAsync(ct);

        await _audit.AppendAsync("PlanningCycle", newCycle.CycleId, "PLAN_CLONED", actorUserId, null, cloneLog.SelectionSummaryJson ?? "{}", null, ct: ct);

        return new PlanCloneSummary
        {
            CloneId = cloneLog.CloneId,
            SourceCycleId = source.CycleId,
            TargetCycleId = newCycle.CycleId,
            ParentCycleId = newCycle.ParentCycleId,
            FiscalYearLabel = newCycle.FiscalYearLabel,
            PlanType = newCycle.PlanType,
            CloneMode = cloneLog.CloneMode,
            PeriodsCloned = sourcePeriods.Count,
            ThemesCloned = themeMap.Count,
            PerspectivesCloned = chosenPerspectives.Count,
            ObjectivesCloned = chosenObjectives.Count,
            KpisCloned = chosenKpis.Count,
            FormulasCloned = formulasCloned,
            MilestonesCloned = milestonesCloned,
            LinksCloned = linksCloned
        };
    }
}
