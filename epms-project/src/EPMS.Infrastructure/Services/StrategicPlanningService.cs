using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>
/// Authoritative Phase 2 service for Strategic Planning Governance:
/// - Strict cycle/objective/KPI approval workflows with Segregation of Duties (SoD)
/// - Fiscal period generation (MONTHLY / QUARTERLY / SEMI_ANNUAL / ANNUAL)
/// - Default 4 Balanced Scorecard perspective initialization
/// - 3-level weight-balance verification &amp; equal rebalancing (Perspectives, Objectives, KPIs)
/// - Cycle activation readiness gate combining Phase 1 Org Readiness + periods + weights
/// </summary>
public sealed class StrategicPlanningService
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly OrgLifecycleService _org;

    public StrategicPlanningService(EpmsDbContext db, IAuditService audit, OrgLifecycleService org)
    {
        _db = db;
        _audit = audit;
        _org = org;
    }

    public sealed record ApprovalBreakdown(
        int Draft,
        int Submitted,
        int UnderReview,
        int Approved,
        int Returned,
        int Rejected,
        int Active,
        int Total);

    public sealed record PlanGovernanceReport(
        Guid CycleId,
        string CycleLabel,
        string Status,
        bool IsReadyToSubmit,
        bool IsReadyToActivate,
        decimal OrgReadinessPct,
        int PeriodsCount,
        int LockedPeriodsCount,
        PlanningValidators.PlanWeightBalanceResult WeightBalance,
        ApprovalBreakdown Objectives,
        ApprovalBreakdown Kpis,
        IReadOnlyList<string> Blockers,
        IReadOnlyList<string> Warnings);

    private static ApprovalBreakdown CountStatuses(IEnumerable<string> statuses)
    {
        int draft = 0, submitted = 0, underReview = 0, approved = 0, returned = 0, rejected = 0, active = 0, total = 0;
        foreach (var raw in statuses)
        {
            total++;
            switch ((raw ?? "DRAFT").Trim().ToUpperInvariant())
            {
                case "DRAFT": draft++; break;
                case "SUBMITTED": submitted++; break;
                case "UNDER_REVIEW": underReview++; break;
                case "APPROVED": approved++; break;
                case "RETURNED": returned++; break;
                case "REJECTED": rejected++; break;
                case "ACTIVE": active++; break;
                default: draft++; break;
            }
        }
        return new ApprovalBreakdown(draft, submitted, underReview, approved, returned, rejected, active, total);
    }

    private static void Distribute100(int count, Action<int, decimal> assign)
    {
        if (count <= 0) return;
        decimal baseShare = Math.Floor((100m / count) * 100m) / 100m;
        decimal remainder = 100m - baseShare * count;
        for (int i = 0; i < count; i++)
        {
            assign(i, i == count - 1 ? baseShare + remainder : baseShare);
        }
    }

    public async Task<PlanGovernanceReport> EvaluatePlanReadinessAndBalanceAsync(Guid cycleId, CancellationToken ct = default)
    {
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId, ct)
            ?? throw new KeyNotFoundException($"Planning cycle '{cycleId}' was not found.");

        var orgReport = await _org.ValidateHierarchyIntegrityAsync(ct);
        var configErrors = OrgHierarchyValidator.ValidateCycleConfiguration(
            cycle.FiscalYearLabel, cycle.StartDateUtc, cycle.EndDateUtc, cycle.CalendarType,
            cycle.CapPolicyDefaultPct, cycle.PipTriggerThresholdPct, cycle.AdvisoryWarningThresholdPct,
            cycle.FinalizationCompletenessGatePct, cycle.WeightTolerancePct);

        var periods = await _db.FiscalPeriods.AsNoTracking()
            .Where(p => p.CycleId == cycleId)
            .OrderBy(p => p.SequenceNo)
            .ToListAsync(ct);

        var perspectives = await _db.Perspectives.AsNoTracking()
            .Where(p => p.CycleId == cycleId)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);

        var objectives = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.CycleId == cycleId)
            .OrderBy(o => o.ObjectiveCode)
            .ToListAsync(ct);

        var objIds = objectives.Select(o => o.ObjectiveId).ToList();
        var kpis = objIds.Count == 0
            ? new List<KPI>()
            : await _db.KPIs.AsNoTracking()
                .Where(k => objIds.Contains(k.ObjectiveId))
                .OrderBy(k => k.KpiCode)
                .ToListAsync(ct);

        var balance = PlanningValidators.EvaluatePlanWeightBalance(
            perspectives.Select(p => (p.PerspectiveId, p.PerspectiveCode, p.NameEn, p.WeightPct, p.IsActive)),
            objectives.Select(o => (o.ObjectiveId, o.PerspectiveId, o.ObjectiveCode, o.TitleEn, o.WeightPct)),
            kpis.Select(k => (k.KpiId, k.ObjectiveId, k.KpiCode, k.WeightPct)),
            cycle.WeightTolerancePct);

        var objBreakdown = CountStatuses(objectives.Select(o => o.ApprovalStatus));
        var kpiBreakdown = CountStatuses(kpis.Select(k => k.Status));

        var blockers = new List<string>();
        var warnings = new List<string>();

        blockers.AddRange(configErrors);
        if (periods.Count == 0)
            blockers.Add("No fiscal periods are configured for this cycle. Use Generate Periods first.");
        foreach (var issue in balance.Issues)
            blockers.Add(issue.Message);

        // Org readiness warnings/blockers
        if (!orgReport.Readiness.IsReady)
            warnings.AddRange(orgReport.Readiness.Blockers.Select(b => $"Org Setup: {b}"));

        if (objectives.Count == 0)
            warnings.Add("No strategic objectives defined yet under this cycle.");
        if (objBreakdown.Draft > 0 || objBreakdown.Returned > 0)
            warnings.Add($"{objBreakdown.Draft + objBreakdown.Returned} objective(s) remain in DRAFT/RETURNED status.");
        if (kpiBreakdown.Draft > 0 || kpiBreakdown.Returned > 0)
            warnings.Add($"{kpiBreakdown.Draft + kpiBreakdown.Returned} KPI(s) remain in DRAFT/RETURNED status.");

        // Check for overlapping fiscal periods
        for (int i = 1; i < periods.Count; i++)
        {
            if (periods[i].StartDateUtc <= periods[i - 1].EndDateUtc)
                blockers.Add($"Fiscal periods '{periods[i - 1].PeriodCode}' and '{periods[i].PeriodCode}' overlap.");
        }

        bool readySubmit = blockers.Count == 0;
        bool readyActivate = blockers.Count == 0 && orgReport.Readiness.IsReady;

        return new PlanGovernanceReport(
            cycle.CycleId,
            cycle.FiscalYearLabel,
            cycle.Status,
            readySubmit,
            readyActivate,
            orgReport.Readiness.ReadinessPct,
            periods.Count,
            periods.Count(p => p.IsLocked),
            balance,
            objBreakdown,
            kpiBreakdown,
            blockers,
            warnings);
    }

    public async Task<IReadOnlyList<FiscalPeriod>> GenerateFiscalPeriodsAsync(
        Guid cycleId,
        string frequency,
        bool replaceUnlocked,
        string actor,
        CancellationToken ct = default)
    {
        var cycle = await _db.PlanningCycles.FirstOrDefaultAsync(c => c.CycleId == cycleId, ct)
            ?? throw new KeyNotFoundException($"Planning cycle '{cycleId}' was not found.");

        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ERR_CYCLE_CLOSED: Cannot generate or modify periods on a closed planning cycle.");

        var existing = await _db.FiscalPeriods.Where(p => p.CycleId == cycleId).ToListAsync(ct);
        if (existing.Any(p => p.IsLocked))
            throw new InvalidOperationException("ERR_PERIOD_LOCKED: This cycle already has locked fiscal periods and cannot be regenerated.");

        if (existing.Count > 0 && !replaceUnlocked)
            throw new InvalidOperationException("ERR_PERIODS_EXIST: Fiscal periods already exist for this cycle. Enable 'Replace Existing Unlocked Periods' to regenerate.");

        var defs = PlanningValidators.BuildFiscalPeriods(cycle.StartDateUtc, cycle.EndDateUtc, frequency);

        if (existing.Count > 0)
            _db.FiscalPeriods.RemoveRange(existing);

        var created = defs.Select(d => new FiscalPeriod
        {
            CycleId = cycleId,
            PeriodCode = d.PeriodCode,
            PeriodType = d.PeriodType,
            SequenceNo = d.SequenceNo,
            LabelEn = d.LabelEn,
            StartDateUtc = d.StartDateUtc,
            EndDateUtc = d.EndDateUtc,
            MonthsFrom = d.MonthsFrom,
            MonthsTo = d.MonthsTo,
            IsLocked = false
        }).ToList();

        _db.FiscalPeriods.AddRange(created);
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("PlanningCycle", cycleId, "PERIODS_GENERATED", actor, $"{existing.Count} old", $"{created.Count} {frequency.ToUpperInvariant()}", null, ct: ct);
        return created;
    }

    public async Task<IReadOnlyList<Perspective>> SeedDefaultPerspectivesAsync(
        Guid cycleId,
        string actor,
        CancellationToken ct = default)
    {
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId, ct)
            ?? throw new KeyNotFoundException($"Planning cycle '{cycleId}' was not found.");

        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ERR_CYCLE_CLOSED: Cannot add perspectives to a closed planning cycle.");

        var existingCodes = (await _db.Perspectives.AsNoTracking()
            .Where(p => p.CycleId == cycleId)
            .Select(p => p.PerspectiveCode)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = new List<Perspective>();
        foreach (var def in PlanningValidators.DefaultBscPerspectives)
        {
            if (existingCodes.Contains(def.Code)) continue;
            var p = new Perspective
            {
                CycleId = cycleId,
                PerspectiveCode = def.Code,
                NameEn = def.NameEn,
                WeightPct = existingCodes.Count == 0 ? def.WeightPct : 0m,
                DisplayOrder = def.DisplayOrder,
                IsActive = true
            };
            _db.Perspectives.Add(p);
            added.Add(p);
        }

        if (added.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
            await _audit.AppendAsync("PlanningCycle", cycleId, "BSC_PERSPECTIVES_SEEDED", actor, null,
                string.Join(",", added.Select(a => a.PerspectiveCode)), null, ct: ct);
        }

        return await _db.Perspectives.AsNoTracking()
            .Where(p => p.CycleId == cycleId)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);
    }

    public async Task<PlanningCycle> TransitionCycleAsync(
        Guid cycleId,
        string action,
        string? comment,
        string actor,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var cycle = await _db.PlanningCycles.FirstOrDefaultAsync(c => c.CycleId == cycleId, ct)
            ?? throw new KeyNotFoundException($"Planning cycle '{cycleId}' was not found.");

        string act = (action ?? "").Trim().ToUpperInvariant();
        var (ok, nextStatus, err) = PlanningValidators.ValidateCycleTransition(cycle.Status, act);
        if (!ok)
            throw new InvalidOperationException($"ERR_INVALID_TRANSITION: {err}");

        if (act is "RETURN" or "REOPEN" && string.IsNullOrWhiteSpace(comment))
            throw new InvalidOperationException($"ERR_COMMENT_REQUIRED: A reason/comment is required to {act} a planning cycle.");

        if (act == "APPROVE" && !PlanningValidators.CanApproveWithSoD(cycle.SubmittedBy, actor, allowAdminOverride: isAdmin))
            throw new InvalidOperationException("ERR_SOD_VIOLATION: Segregation of Duties prevents the submitter from approving their own strategic plan.");

        if (act is "SUBMIT" or "ACTIVATE")
        {
            var report = await EvaluatePlanReadinessAndBalanceAsync(cycleId, ct);
            if (report.Blockers.Count > 0)
                throw new InvalidOperationException($"ERR_PLAN_NOT_READY: {string.Join(" | ", report.Blockers)}");
            if (act == "ACTIVATE" && !report.IsReadyToActivate && !isAdmin)
                throw new InvalidOperationException($"ERR_ORG_NOT_READY: Complete Phase 1 Organizational Setup before activating this cycle. {string.Join(" | ", report.Warnings.Where(w => w.StartsWith("Org Setup:", StringComparison.Ordinal)))}");
        }

        string prevStatus = cycle.Status;
        cycle.Status = nextStatus;

        switch (act)
        {
            case "SUBMIT":
                cycle.SubmittedBy = actor;
                cycle.SubmittedAtUtc = DateTimeOffset.UtcNow;
                cycle.ReturnedReason = null;
                break;
            case "APPROVE":
                cycle.ApprovedBy = actor;
                cycle.ApprovedAtUtc = DateTimeOffset.UtcNow;
                cycle.ReturnedReason = null;
                break;
            case "RETURN":
                cycle.ReturnedReason = comment?.Trim();
                break;
            case "ACTIVATE":
                cycle.ActivatedAtUtc = DateTimeOffset.UtcNow;
                break;
            case "CLOSE":
                cycle.ClosedAtUtc = DateTimeOffset.UtcNow;
                cycle.ClosedBy = actor;
                break;
            case "REOPEN":
                cycle.ClosedAtUtc = null;
                cycle.ClosedBy = null;
                cycle.ReturnedReason = comment?.Trim();
                break;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("PlanningCycle", cycleId, $"CYCLE_{act}", actor, prevStatus,
            string.IsNullOrWhiteSpace(comment) ? nextStatus : $"{nextStatus} ({comment.Trim()})", null, ct: ct);
        return cycle;
    }

    public async Task<decimal> RebalancePerspectiveWeightsAsync(
        Guid? cycleId,
        IReadOnlyList<(Guid PerspectiveId, decimal WeightPct)> items,
        string actor,
        CancellationToken ct = default)
    {
        if (items.Count == 0)
            throw new InvalidOperationException("ERR_VALIDATION: At least one perspective weight entry is required.");

        if (items.Any(i => i.WeightPct < 0m || i.WeightPct > 100m))
            throw new InvalidOperationException("ERR_WEIGHT_RANGE: Every perspective weight must be between 0% and 100%.");

        var ids = items.Select(i => i.PerspectiveId).Distinct().ToList();
        var persps = await _db.Perspectives.Where(p => ids.Contains(p.PerspectiveId)).ToListAsync(ct);
        if (persps.Count != ids.Count)
            throw new InvalidOperationException("ERR_PERSPECTIVE_NOT_FOUND: One or more perspective records could not be found.");

        var distinctCycles = persps.Select(p => p.CycleId).Distinct().ToList();
        if (distinctCycles.Count != 1)
            throw new InvalidOperationException("ERR_CROSS_CYCLE: All perspectives must belong to the same planning cycle.");

        Guid resolvedCycleId = cycleId is Guid cid && cid != Guid.Empty ? cid : distinctCycles[0];
        if (distinctCycles[0] != resolvedCycleId)
            throw new InvalidOperationException("ERR_CROSS_CYCLE: Submitted perspectives do not belong to the requested planning cycle.");

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == resolvedCycleId, ct)
            ?? throw new KeyNotFoundException($"Planning cycle '{resolvedCycleId}' was not found.");

        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ERR_CYCLE_CLOSED: Closed planning cycles cannot be modified.");

        decimal sum = items.Sum(i => i.WeightPct);
        if (Math.Abs(sum - 100m) > cycle.WeightTolerancePct)
            throw new InvalidOperationException($"PERSPECTIVE_WEIGHT_SUM: Active perspective weights must sum to 100% (±{cycle.WeightTolerancePct:0.##}%). Got {sum:0.##}%.");

        var map = items.ToDictionary(i => i.PerspectiveId, i => i.WeightPct);
        foreach (var p in persps)
        {
            p.WeightPct = map[p.PerspectiveId];
            if (p.IsInheritedConfig) p.IsLocallyOverridden = true;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("PlanningCycle", resolvedCycleId, "PERSPECTIVE_WEIGHTS_UPDATED", actor, null,
            JsonSerializer.Serialize(items.Select(i => new { i.PerspectiveId, i.WeightPct })), null, ct: ct);
        return sum;
    }

    public async Task<object> AutoRebalanceCycleWeightsAsync(Guid cycleId, string level, string actor, CancellationToken ct = default)
    {
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId, ct)
            ?? throw new KeyNotFoundException($"Planning cycle '{cycleId}' was not found.");

        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ERR_CYCLE_CLOSED: Closed planning cycles cannot be rebalanced.");

        string lvl = (level ?? "ALL").Trim().ToUpperInvariant();
        int groupsUpdated = 0;

        if (lvl is "ALL" or "PERSPECTIVE")
        {
            var persps = await _db.Perspectives.Where(p => p.CycleId == cycleId && p.IsActive).OrderBy(p => p.DisplayOrder).ToListAsync(ct);
            if (persps.Count > 0)
            {
                Distribute100(persps.Count, (i, w) => { persps[i].WeightPct = w; if (persps[i].IsInheritedConfig) persps[i].IsLocallyOverridden = true; });
                groupsUpdated++;
            }
        }

        var objs = await _db.StrategicObjectives.Where(o => o.CycleId == cycleId).OrderBy(o => o.ObjectiveCode).ToListAsync(ct);
        if (lvl is "ALL" or "OBJECTIVE")
        {
            foreach (var grp in objs.GroupBy(o => o.PerspectiveId))
            {
                var list = grp.ToList();
                Distribute100(list.Count, (i, w) => { list[i].WeightPct = w; if (list[i].IsInheritedConfig) list[i].IsLocallyOverridden = true; });
                groupsUpdated++;
            }
        }

        if (lvl is "ALL" or "KPI")
        {
            var objIds = objs.Select(o => o.ObjectiveId).ToList();
            if (objIds.Count > 0)
            {
                var kpis = await _db.KPIs.Where(k => objIds.Contains(k.ObjectiveId)).OrderBy(k => k.KpiCode).ToListAsync(ct);
                foreach (var grp in kpis.GroupBy(k => k.ObjectiveId))
                {
                    var list = grp.ToList();
                    Distribute100(list.Count, (i, w) => { list[i].WeightPct = w; list[i].ModifiedAtUtc = DateTimeOffset.UtcNow; if (list[i].IsInheritedConfig) list[i].IsLocallyOverridden = true; });
                    groupsUpdated++;
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("PlanningCycle", cycleId, $"WEIGHTS_AUTO_REBALANCED_{lvl}", actor, null, $"{groupsUpdated} group(s)", null, ct: ct);
        return new { cycleId, level = lvl, groupsUpdated };
    }

    public async Task<StrategicObjective> TransitionObjectiveAsync(
        Guid objectiveId,
        string action,
        string? comment,
        string actor,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var o = await _db.StrategicObjectives.FirstOrDefaultAsync(x => x.ObjectiveId == objectiveId, ct)
            ?? throw new KeyNotFoundException($"Strategic Objective '{objectiveId}' was not found.");

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == o.CycleId, ct);
        if (cycle is not null && string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ERR_CYCLE_CLOSED: Cannot transition objectives in a closed planning cycle.");

        string act = (action ?? "").Trim().ToUpperInvariant();
        string[] allowed = act switch
        {
            "SUBMIT" => new[] { "DRAFT", "RETURNED" },
            "REVIEW" => new[] { "SUBMITTED" },
            "APPROVE" => new[] { "SUBMITTED", "UNDER_REVIEW" },
            "RETURN" => new[] { "SUBMITTED", "UNDER_REVIEW" },
            "REJECT" => new[] { "SUBMITTED", "UNDER_REVIEW" },
            _ => Array.Empty<string>()
        };
        if (allowed.Length == 0)
            throw new InvalidOperationException($"ERR_VALIDATION: Unknown objective transition '{action}'. Use SUBMIT, REVIEW, APPROVE, RETURN, or REJECT.");
        if (!allowed.Contains(o.ApprovalStatus))
            throw new InvalidOperationException($"ERR_INVALID_TRANSITION: Cannot {act} an objective in status '{o.ApprovalStatus}'. Drafts must be submitted first.");

        if (act == "SUBMIT")
        {
            var errs = PlanningValidators.ValidateObjectiveForSubmit(o.ObjectiveCode, o.TitleEn, o.PerspectiveId, o.OwnerUnitId, o.WeightPct);
            if (errs.Count > 0)
                throw new InvalidOperationException($"ERR_SUBMIT_VALIDATION: {string.Join(" ", errs)}");
        }
        if (act is "RETURN" or "REJECT" && string.IsNullOrWhiteSpace(comment))
            throw new InvalidOperationException($"ERR_COMMENT_REQUIRED: A reason/comment is required to {act} an objective.");
        if (act == "APPROVE" && !PlanningValidators.CanApproveWithSoD(o.SubmittedBy, actor, allowAdminOverride: isAdmin))
            throw new InvalidOperationException("ERR_SOD_VIOLATION: Segregation of Duties prevents the submitter from approving their own strategic objective.");

        string prev = o.ApprovalStatus;
        o.ApprovalStatus = act switch
        {
            "SUBMIT" => "SUBMITTED",
            "REVIEW" => "UNDER_REVIEW",
            "APPROVE" => "APPROVED",
            "RETURN" => "RETURNED",
            "REJECT" => "REJECTED",
            _ => o.ApprovalStatus
        };

        switch (act)
        {
            case "SUBMIT":
                o.SubmittedBy = actor;
                o.SubmittedAtUtc = DateTimeOffset.UtcNow;
                o.ReturnedReason = null;
                break;
            case "APPROVE":
                o.ApprovedBy = actor;
                o.ApprovedAtUtc = DateTimeOffset.UtcNow;
                o.ReturnedReason = null;
                break;
            case "RETURN":
            case "REJECT":
                o.ReturnedReason = comment?.Trim();
                break;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("StrategicObjective", o.ObjectiveId, $"OBJECTIVE_{act}", actor, prev,
            string.IsNullOrWhiteSpace(comment) ? o.ApprovalStatus : $"{o.ApprovalStatus} ({comment.Trim()})", null, ct: ct);
        return o;
    }

    public async Task<KPI> TransitionKpiAsync(
        Guid kpiId,
        string action,
        string? comment,
        string actor,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var k = await _db.KPIs.FirstOrDefaultAsync(x => x.KpiId == kpiId, ct)
            ?? throw new KeyNotFoundException($"KPI '{kpiId}' was not found.");

        var obj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == k.ObjectiveId, ct);
        if (obj is not null)
        {
            var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == obj.CycleId, ct);
            if (cycle is not null && string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("ERR_CYCLE_CLOSED: Cannot transition KPIs in a closed planning cycle.");
        }

        string act = (action ?? "").Trim().ToUpperInvariant();
        string[] allowed = act switch
        {
            "SUBMIT" => new[] { "DRAFT", "RETURNED" },
            "REVIEW" => new[] { "SUBMITTED" },
            "APPROVE" => new[] { "SUBMITTED", "UNDER_REVIEW" },
            "RETURN" => new[] { "SUBMITTED", "UNDER_REVIEW" },
            "REJECT" => new[] { "SUBMITTED", "UNDER_REVIEW" },
            _ => Array.Empty<string>()
        };
        if (allowed.Length == 0)
            throw new InvalidOperationException($"ERR_VALIDATION: Unknown KPI transition '{action}'. Use SUBMIT, REVIEW, APPROVE, RETURN, or REJECT.");
        if (!allowed.Contains(k.Status))
            throw new InvalidOperationException($"ERR_INVALID_TRANSITION: Cannot {act} a KPI in status '{k.Status}'. Drafts must be submitted first.");

        if (act == "SUBMIT")
        {
            var errs = PlanningValidators.ValidateKpiForSubmit(
                k.KpiCode, k.NameEn, k.PerspectiveId,
                new KpiValidator.KpiConfig(
                    k.KpiType, k.AnnualTargetValue, k.BaselineValue, k.IsBaselineRelative,
                    k.WeightPct, k.FloorPct, k.CapPct,
                    k.ToleranceInner, k.ToleranceOuter, k.ZeroTargetPenaltyScale,
                    null, true, !string.IsNullOrWhiteSpace(k.AccumulationMethod),
                    string.Equals(k.EvidenceRequired, "MANDATORY", StringComparison.OrdinalIgnoreCase),
                    !string.IsNullOrWhiteSpace(k.MinVerificationLevel),
                    k.MeasurementFrequency, k.TargetStartDateUtc, k.TargetCompletionDateUtc,
                    k.MeasurementStartDateUtc, k.MeasurementEndDateUtc));
            if (errs.Count > 0)
                throw new InvalidOperationException($"ERR_SUBMIT_VALIDATION: {string.Join(" ", errs)}");
        }
        if (act is "RETURN" or "REJECT" && string.IsNullOrWhiteSpace(comment))
            throw new InvalidOperationException($"ERR_COMMENT_REQUIRED: A reason/comment is required to {act} a KPI.");
        if (act == "APPROVE" && !PlanningValidators.CanApproveWithSoD(k.SubmittedBy, actor, allowAdminOverride: isAdmin))
            throw new InvalidOperationException("ERR_SOD_VIOLATION: Segregation of Duties prevents the submitter from approving their own KPI.");

        string prev = k.Status;
        k.Status = act switch
        {
            "SUBMIT" => "SUBMITTED",
            "REVIEW" => "UNDER_REVIEW",
            "APPROVE" => "APPROVED",
            "RETURN" => "RETURNED",
            "REJECT" => "REJECTED",
            _ => k.Status
        };
        k.ModifiedAtUtc = DateTimeOffset.UtcNow;

        switch (act)
        {
            case "SUBMIT":
                k.SubmittedBy = actor;
                k.SubmittedAtUtc = DateTimeOffset.UtcNow;
                k.ReturnedReason = null;
                break;
            case "APPROVE":
                k.ApprovedBy = actor;
                k.ApprovedAtUtc = DateTimeOffset.UtcNow;
                k.ReturnedReason = null;
                break;
            case "RETURN":
            case "REJECT":
                k.ReturnedReason = comment?.Trim();
                break;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("KPI", k.KpiId, $"KPI_{act}", actor, prev,
            string.IsNullOrWhiteSpace(comment) ? k.Status : $"{k.Status} ({comment.Trim()})", null, ct: ct);
        return k;
    }
}
