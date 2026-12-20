using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// v1.2 Master-Instruction upgrade APIs (§3–§8): framework-neutral Q→S→ANN period rollup over
/// finalized snapshots, independent KPI measurement configuration, strategic-plan cloning
/// (no historical actuals/approvals copied), and the configurable early-completion bonus policy.
/// Read paths never mutate finalized snapshots — historical evaluations stay immutable (§10/§11).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiPerformanceUpgradeController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    private readonly SettingsResolver _settings;
    public ApiPerformanceUpgradeController(EpmsDbContext db, IAuditService audit, ICurrentUser user, SettingsResolver settings) { _db = db; _audit = audit; _user = user; _settings = settings; }

    // ---- §4/§9.4: Quarter → Semester → Annual rollup (computed from FINALIZED snapshots) ----
    [HttpGet("performance/period-rollup")]
    public async Task<IActionResult> PeriodRollup(Guid cycleId, string subjectType = "EMPLOYEE", Guid? subjectId = null, bool? allowPartial = null)
    {
        // v2.0 Phase 0 (#6): default partial-rollup behaviour comes from Performance.AllowPartialRollup.
        bool allowPartialValue = allowPartial ?? await _settings.GetBoolAsync("Performance.AllowPartialRollup");
        var periods = await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycleId).ToListAsync();
        var codeByPeriod = periods.ToDictionary(p => p.PeriodId, p => p.PeriodCode);
        var snaps = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.CycleId == cycleId && s.SubjectType == subjectType && (subjectId == null || s.SubjectId == subjectId.Value))
            .ToListAsync();
        // Latest version per (subject, period)
        var latest = snaps.GroupBy(s => new { s.SubjectId, s.PeriodId })
            .Select(g => g.OrderByDescending(s => s.SnapshotVersion).First()).ToList();

        object RollupFor(Guid sid)
        {
            var quarters = new Dictionary<string, decimal?>();
            var stored = new Dictionary<string, decimal?>();
            foreach (var q in PeriodHierarchy.Quarters)
            {
                var p = periods.FirstOrDefault(x => x.PeriodCode == q);
                var snap = p is null ? null : latest.FirstOrDefault(s => s.SubjectId == sid && s.PeriodId == p.PeriodId);
                quarters[q] = snap?.FinalScore;
            }
            foreach (var code in PeriodHierarchy.Semesters.Concat(new[] { PeriodHierarchy.Annual }))
            {
                var p = periods.FirstOrDefault(x => x.PeriodCode == code);
                var snap = p is null ? null : latest.FirstOrDefault(s => s.SubjectId == sid && s.PeriodId == p.PeriodId);
                stored[code] = snap?.FinalScore;
            }
            var rollup = PerformanceEngine.RollupQuarters(quarters, allowPartialValue);
            return new
            {
                subjectId = sid,
                quarters = rollup.Scores.Where(kv => PeriodHierarchy.IsQuarter(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value),
                computed = new { S1 = rollup.Scores[PeriodHierarchy.S1], S2 = rollup.Scores[PeriodHierarchy.S2], ANN = rollup.Scores[PeriodHierarchy.Annual] },
                storedFormalSnapshots = stored, // independently finalized S/ANN snapshots, if any (DEC-03 formal canon)
                missingQuarters = rollup.MissingQuarters,
                incomplete = rollup.IncompleteSemesters,
                isComplete = rollup.IsComplete,
                quarterCompletenessPct = rollup.QuarterCompletenessPct
            };
        }

        var subjectIds = subjectId is Guid sid2 ? new List<Guid> { sid2 } : latest.Select(s => s.SubjectId).Distinct().ToList();
        var results = subjectIds.Select(RollupFor).ToList();
        return Ok(new
        {
            cycleId, subjectType, allowPartial = allowPartialValue,
            formulas = new { S1 = "(Q1+Q2)/2", S2 = "(Q3+Q4)/2", ANN = "(S1+S2)/2" },
            concepts = new { period = PerformanceConceptMap.NeutralFor("Fiscal Period"), scorecard = PerformanceConceptMap.NeutralFor("Scorecard") },
            subjects = results
        });
    }

    // ---- §5/§9.2: independent KPI measurement configuration ----
    public sealed class MeasurementConfigRequest
    {
        public string? MeasurementFrequency { get; set; }
        public DateTimeOffset? TargetStartDateUtc { get; set; }
        public DateTimeOffset? TargetCompletionDateUtc { get; set; }
        public DateTimeOffset? MeasurementStartDateUtc { get; set; }
        public DateTimeOffset? MeasurementEndDateUtc { get; set; }
    }

    private async Task<List<string>> ValidateMeasurementConfigAsync(KPI kpi, MeasurementConfigRequest req)
    {
        // Only v1.2 measurement-config rules gate this endpoint; pre-existing §11.6 KPI rules stay authoritative on KPI save.
        decimal? milestoneSum = await _db.KPIMilestones.AsNoTracking().Where(m => m.KpiId == kpi.KpiId).SumAsync(m => (decimal?)m.WeightPct);
        return KpiValidator.Validate(new KpiValidator.KpiConfig(
            kpi.KpiType, kpi.AnnualTargetValue, kpi.BaselineValue, kpi.IsBaselineRelative, kpi.WeightPct, kpi.FloorPct, kpi.CapPct,
            kpi.ToleranceInner, kpi.ToleranceOuter, kpi.ZeroTargetPenaltyScale, milestoneSum, true,
            !string.IsNullOrWhiteSpace(kpi.AccumulationMethod), kpi.EvidenceRequired == "MANDATORY", !string.IsNullOrWhiteSpace(kpi.MinVerificationLevel),
            req.MeasurementFrequency, req.TargetStartDateUtc, req.TargetCompletionDateUtc, req.MeasurementStartDateUtc, req.MeasurementEndDateUtc))
            .Where(e => e.StartsWith("Unknown MeasurementFrequency") || e.StartsWith("TargetCompletionDate") || e.StartsWith("MeasurementEndDate") || e.StartsWith("MILESTONE_BASED frequency")).ToList();
    }

    [HttpGet("kpis/{kpiId:guid}/measurement-config")]
    public async Task<IActionResult> GetMeasurementConfig(Guid kpiId)
    {
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var now = DateTimeOffset.UtcNow;
        return Ok(new
        {
            kpi.KpiId, kpi.KpiCode, kpi.NameEn, kpi.Direction, kpi.AccumulationMethod,
            kpi.MeasurementFrequency, kpi.TargetStartDateUtc, kpi.TargetCompletionDateUtc,
            kpi.MeasurementStartDateUtc, kpi.MeasurementEndDateUtc,
            kpi.BaselineValue, kpi.AnnualTargetValue, kpi.WeightPct, kpi.FloorPct, kpi.CapPct, kpi.EvidenceRequired,
            expectedProgressPct = kpi.TargetStartDateUtc is { } ts && kpi.TargetCompletionDateUtc is { } tc
                ? PerformanceEngine.ExpectedProgressPct(ts, tc, now) : (decimal?)null,
            isOverdue = kpi.TargetCompletionDateUtc is { } due && PerformanceEngine.IsOverdue(due, null, now),
            concepts = new { measure = PerformanceConceptMap.NeutralFor("KPI"), target = PerformanceConceptMap.NeutralFor("KPI Target"), weight = PerformanceConceptMap.NeutralFor("KPI Weight") }
        });
    }

    [HttpPut("kpis/{kpiId:guid}/measurement-config")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateMeasurementConfig(Guid kpiId, MeasurementConfigRequest req)
    {
        var kpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var errors = await ValidateMeasurementConfigAsync(kpi, req);
        if (errors.Count > 0) return BadRequest(new { error = "ERR_MEASUREMENT_CONFIG", details = errors });
        kpi.MeasurementFrequency = string.IsNullOrWhiteSpace(req.MeasurementFrequency) ? null : req.MeasurementFrequency.ToUpperInvariant();
        kpi.TargetStartDateUtc = req.TargetStartDateUtc;
        kpi.TargetCompletionDateUtc = req.TargetCompletionDateUtc;
        kpi.MeasurementStartDateUtc = req.MeasurementStartDateUtc;
        kpi.MeasurementEndDateUtc = req.MeasurementEndDateUtc;
        kpi.ModifiedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpiId, "MEASUREMENT_CONFIG_UPDATED", _user.UserId, null, kpi.MeasurementFrequency ?? "(legacy)", null);
        return Ok(new { kpi.KpiId, kpi.MeasurementFrequency, kpi.TargetStartDateUtc, kpi.TargetCompletionDateUtc, kpi.MeasurementStartDateUtc, kpi.MeasurementEndDateUtc });
    }

    // ---- §8: clone a complete strategic plan into a new evaluation year (no history copied) ----
    public sealed class CloneCycleRequest { public string NewFiscalYearLabel { get; set; } = ""; public bool CopyCascadingLinks { get; set; } = true; }

    [HttpPost("cycles/{cycleId:guid}/clone")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CloneCycle(Guid cycleId, CloneCycleRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NewFiscalYearLabel)) return BadRequest(new { error = "NewFiscalYearLabel is required." });
        var source = await _db.PlanningCycles.FirstOrDefaultAsync(c => c.CycleId == cycleId);
        if (source is null) return NotFound();
        if (await _db.PlanningCycles.AnyAsync(c => c.FiscalYearLabel == req.NewFiscalYearLabel))
            return Conflict(new { error = "ERR_CYCLE_EXISTS", details = $"A cycle labeled '{req.NewFiscalYearLabel}' already exists." });

        var clone = new PlanningCycle
        {
            FiscalYearLabel = req.NewFiscalYearLabel, CalendarType = source.CalendarType,
            StartDateUtc = source.StartDateUtc.AddYears(1), EndDateUtc = source.EndDateUtc.AddYears(1),
            Status = "DRAFT", CapPolicyDefaultPct = source.CapPolicyDefaultPct, WeightTolerancePct = source.WeightTolerancePct,
            FinalizationCompletenessGatePct = source.FinalizationCompletenessGatePct, PipTriggerThresholdPct = source.PipTriggerThresholdPct,
            AdvisoryWarningThresholdPct = source.AdvisoryWarningThresholdPct
        };
        _db.PlanningCycles.Add(clone);
        await _db.SaveChangesAsync();

        // Periods: same structure (Q1..Q4,S1,S2,N1,ANN), dates shifted +1 year, unlocked.
        var sourcePeriods = await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycleId).ToListAsync();
        var periodMap = new Dictionary<Guid, Guid>();
        foreach (var p in sourcePeriods)
        {
            var np = new FiscalPeriod
            {
                CycleId = clone.CycleId, PeriodCode = p.PeriodCode, PeriodType = p.PeriodType, SequenceNo = p.SequenceNo,
                LabelEn = p.LabelEn, LabelAm = p.LabelAm, StartDateUtc = p.StartDateUtc.AddYears(1), EndDateUtc = p.EndDateUtc.AddYears(1),
                MonthsFrom = p.MonthsFrom, MonthsTo = p.MonthsTo, SubmissionOpensAtUtc = p.SubmissionOpensAtUtc?.AddYears(1),
                SubmissionClosesAtUtc = p.SubmissionClosesAtUtc?.AddYears(1), IsLocked = false
            };
            _db.FiscalPeriods.Add(np);
            periodMap[p.PeriodId] = np.PeriodId;
        }

        // v2.0: strategic themes clone with the plan (objectives remap their ThemeId below).
        var themeMap = new Dictionary<Guid, Guid>();
        foreach (var th in await _db.StrategicThemes.AsNoTracking().Where(x => x.CycleId == cycleId).ToListAsync())
        {
            var nth = new StrategicTheme
            {
                CycleId = clone.CycleId, ThemeCode = th.ThemeCode, NameEn = th.NameEn, NameAm = th.NameAm,
                Description = th.Description, OwnerEmployeeId = th.OwnerEmployeeId, DisplayOrder = th.DisplayOrder, Status = "ACTIVE"
            };
            _db.StrategicThemes.Add(nth);
            themeMap[th.ThemeId] = nth.ThemeId;
        }
        await _db.SaveChangesAsync();

        var perspectiveMap = new Dictionary<Guid, Guid>();
        foreach (var p in await _db.Perspectives.AsNoTracking().Where(x => x.CycleId == cycleId).ToListAsync())
        {
            var np = new Perspective
            {
                CycleId = clone.CycleId, PerspectiveCode = p.PerspectiveCode, NameEn = p.NameEn, NameAm = p.NameAm,
                WeightPct = p.WeightPct, DisplayOrder = p.DisplayOrder, IsActive = p.IsActive
            };
            _db.Perspectives.Add(np);
            perspectiveMap[p.PerspectiveId] = np.PerspectiveId;
        }
        await _db.SaveChangesAsync();

        var objectiveMap = new Dictionary<Guid, Guid>();
        var objectivePerspectiveMap = new Dictionary<Guid, Guid>();
        var sourceObjectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycleId).ToListAsync();
        foreach (var o in sourceObjectives)
        {
            var newPerspId = perspectiveMap.TryGetValue(o.PerspectiveId, out var pid) ? pid : o.PerspectiveId;
            var no = new StrategicObjective
            {
                CycleId = clone.CycleId,
                PerspectiveId = newPerspId,
                OwnerUnitId = o.OwnerUnitId, ObjectiveCode = o.ObjectiveCode, TitleEn = o.TitleEn, TitleAm = o.TitleAm,
                ThemeId = o.ThemeId is Guid thid && themeMap.TryGetValue(thid, out var nthid) ? nthid : null,
                Description = o.Description, WeightPct = o.WeightPct, ApprovalStatus = "DRAFT", VersionNo = 1,
                SupersedesObjectiveId = o.ObjectiveId, CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _db.StrategicObjectives.Add(no);
            objectiveMap[o.ObjectiveId] = no.ObjectiveId;
            objectivePerspectiveMap[o.ObjectiveId] = newPerspId;
        }
        await _db.SaveChangesAsync();

        var kpiMap = new Dictionary<Guid, Guid>();
        var sourceKpis = await _db.KPIs.AsNoTracking().Where(k => sourceObjectives.Select(o => o.ObjectiveId).Contains(k.ObjectiveId)).ToListAsync();
        var clonedKpis = 0;
        foreach (var k in sourceKpis)
        {
            if (!objectiveMap.TryGetValue(k.ObjectiveId, out var noid)) continue;
            var nk = new KPI
            {
                ObjectiveId = noid,
                PerspectiveId = objectivePerspectiveMap.TryGetValue(k.ObjectiveId, out var mappedPid) ? mappedPid : null,
                Category = k.Category,
                KpiCode = k.KpiCode, NameEn = k.NameEn, NameAm = k.NameAm, Description = k.Description,
                KpiType = k.KpiType, Direction = k.Direction, AccumulationMethod = k.AccumulationMethod, UnitOfMeasure = k.UnitOfMeasure,
                CurrencyCode = k.CurrencyCode, BaselineValue = k.BaselineValue, AnnualTargetValue = k.AnnualTargetValue,
                IsBaselineRelative = k.IsBaselineRelative, WeightPct = k.WeightPct, FloorPct = k.FloorPct, CapPct = k.CapPct,
                ToleranceInner = k.ToleranceInner, ToleranceOuter = k.ToleranceOuter, ZeroTargetPenaltyScale = k.ZeroTargetPenaltyScale,
                LateCreditPct = k.LateCreditPct, EvidenceRequired = k.EvidenceRequired, AllowedFileTypes = k.AllowedFileTypes,
                MinVerificationLevel = k.MinVerificationLevel, Status = "DRAFT", CreatedAtUtc = DateTimeOffset.UtcNow,
                MeasurementFrequency = k.MeasurementFrequency, TargetStartDateUtc = k.TargetStartDateUtc?.AddYears(1),
                TargetCompletionDateUtc = k.TargetCompletionDateUtc?.AddYears(1),
                MeasurementStartDateUtc = k.MeasurementStartDateUtc?.AddYears(1), MeasurementEndDateUtc = k.MeasurementEndDateUtc?.AddYears(1)
            };
            _db.KPIs.Add(nk);
            kpiMap[k.KpiId] = nk.KpiId;
            clonedKpis++;
        }
        await _db.SaveChangesAsync();

        // v2.0: formula versions clone as UNAPPROVED drafts bound to the cloned KPIs (re-approval required).
        var clonedFormulas = 0;
        foreach (var fv in await _db.KPIFormulaVersions.AsNoTracking().Where(x => kpiMap.Keys.Contains(x.KpiId)).ToListAsync())
        {
            var nfv = new KPIFormulaVersion
            {
                KpiId = kpiMap[fv.KpiId], VersionNo = fv.VersionNo, ExpressionText = fv.ExpressionText, ExpressionAst = fv.ExpressionAst,
                Direction = fv.Direction, AccumulationMethod = fv.AccumulationMethod, FloorPct = fv.FloorPct, CapPct = fv.CapPct,
                ToleranceInner = fv.ToleranceInner, ToleranceOuter = fv.ToleranceOuter, ZeroTargetPenaltyScale = fv.ZeroTargetPenaltyScale,
                LateCreditPct = fv.LateCreditPct, EffectiveFromPeriodId = fv.EffectiveFromPeriodId is Guid efp && periodMap.TryGetValue(efp, out var nefp) ? nefp : null,
                ApprovedBy = null, CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _db.KPIFormulaVersions.Add(nfv);
            clonedFormulas++;
            if (fv.FormulaVersionId == sourceKpis.FirstOrDefault(k => k.KpiId == fv.KpiId)?.CurrentFormulaVersionId)
            {
                var clonedKpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == nfv.KpiId);
                if (clonedKpi is not null) _db.Entry(clonedKpi).Property(k => k.CurrentFormulaVersionId).CurrentValue = nfv.FormulaVersionId;
            }
        }
        if (clonedFormulas > 0) await _db.SaveChangesAsync();

        var clonedMilestones = 0;
        foreach (var m in await _db.KPIMilestones.AsNoTracking().Where(x => kpiMap.Keys.Contains(x.KpiId)).ToListAsync())
        {
            _db.KPIMilestones.Add(new KPIMilestone
            {
                KpiId = kpiMap[m.KpiId], TitleEn = m.TitleEn, TitleAm = m.TitleAm, WeightPct = m.WeightPct,
                DueDateUtc = m.DueDateUtc.AddYears(1), CompletionFactorPct = m.CompletionFactorPct
                // CompletedAtUtc / VerifiedBy intentionally NOT copied — history is never cloned (§8).
            });
            clonedMilestones++;
        }

        var clonedLinks = 0;
        if (req.CopyCascadingLinks)
        {
            foreach (var l in await _db.ObjectiveCascadingLinks.AsNoTracking().Where(x => x.CycleId == cycleId).ToListAsync())
            {
                if (!objectiveMap.TryGetValue(l.ParentObjectiveId, out var pNew) || !objectiveMap.TryGetValue(l.ChildObjectiveId, out var cNew)) continue;
                if (!objectivePerspectiveMap.TryGetValue(l.ParentObjectiveId, out var pPersp)
                    || !objectivePerspectiveMap.TryGetValue(l.ChildObjectiveId, out var cPersp)
                    || pPersp != cPersp) continue;
                _db.ObjectiveCascadingLinks.Add(new ObjectiveCascadingLink
                {
                    CycleId = clone.CycleId, PerspectiveId = pPersp, ParentObjectiveId = pNew, ChildObjectiveId = cNew,
                    ParentKpiId = l.ParentKpiId is Guid pk && kpiMap.TryGetValue(pk, out var npk) ? npk : null,
                    ChildKpiId = l.ChildKpiId is Guid ck && kpiMap.TryGetValue(ck, out var nck) ? nck : null,
                    CascadeMode = l.CascadeMode, ContributionWeightPct = l.ContributionWeightPct,
                    AllocatedTargetValue = l.AllocatedTargetValue, AllocationSharePct = l.AllocationSharePct,
                    ApprovalStatus = "DRAFT", EffectiveFrom = DateTime.Today
                });
                clonedLinks++;
            }
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("PlanningCycle", clone.CycleId, "CLONED_FROM", _user.UserId, null, $"{{\"sourceCycleId\":\"{cycleId}\",\"objectives\":{objectiveMap.Count},\"kpis\":{clonedKpis},\"milestones\":{clonedMilestones},\"links\":{clonedLinks}}}", null);
        return Created($"/api/v1/cycles/{clone.CycleId}", new
        {
            clone.CycleId, clone.FiscalYearLabel, clone.Status, clone.StartDateUtc, clone.EndDateUtc,
            sourceCycleId = cycleId, periods = sourcePeriods.Count, perspectives = perspectiveMap.Count,
            objectives = objectiveMap.Count, kpis = clonedKpis, milestones = clonedMilestones, links = clonedLinks,
            note = "Independent clone: historical actuals, approvals and finalized evaluations were NOT copied (§8)."
        });
    }

    // ---- §6: early-completion bonus policy preview (configurable; base achievement never distorted) ----
    public sealed class EarlyBonusRequest { public DateTimeOffset DueDateUtc { get; set; } public DateTimeOffset? CompletedAtUtc { get; set; } }

    [HttpPost("performance/early-bonus/preview")]
    public async Task<IActionResult> EarlyBonusPreview(EarlyBonusRequest req)
    {
        // v2.0 Phase 0 (#6): catalog keys Performance.EarlyBonus* are authoritative; the legacy JSON
        // SystemPolicy Performance.EarlyCompletionBonus is still honored when present.
        bool enabled = await _settings.GetBoolAsync("Performance.EarlyBonusEnabled");
        decimal pctPerDay = await _settings.GetDecimalAsync("Performance.EarlyBonusPctPerDay", 0.5m);
        decimal maxPct = await _settings.GetDecimalAsync("Performance.EarlyBonusMaxPct", 5m);
        string source = "General Settings (Performance.EarlyBonus*)";
        string? policyJson = await _settings.GetPolicyRawAsync("Performance.EarlyCompletionBonus");
        if (!string.IsNullOrWhiteSpace(policyJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(policyJson);
                var r = doc.RootElement;
                enabled = r.TryGetProperty("enabled", out var e) && e.GetBoolean();
                pctPerDay = r.TryGetProperty("pctPerDay", out var pp) ? pp.GetDecimal() : pctPerDay;
                maxPct = r.TryGetProperty("maxPct", out var mp) ? mp.GetDecimal() : maxPct;
                source = "SystemPolicy Performance.EarlyCompletionBonus (legacy JSON override)";
            }
            catch (JsonException) { /* malformed legacy policy → catalog values stand */ }
        }
        var bonus = PerformanceEngine.EarlyCompletionBonus(req.DueDateUtc, req.CompletedAtUtc, enabled, pctPerDay, maxPct);
        return Ok(new
        {
            enabled, pctPerDay, maxPct, policySource = source,
            bonusPct = bonus,
            varianceDays = PerformanceEngine.CompletionVarianceDays(req.DueDateUtc, req.CompletedAtUtc),
            isOverdue = PerformanceEngine.IsOverdue(req.DueDateUtc, req.CompletedAtUtc, DateTimeOffset.UtcNow),
            note = "Bonus applies to the performance SCORE only (capped by the measure CapPct at aggregation); underlying achievement % is unchanged (§6)."
        });
    }
}
