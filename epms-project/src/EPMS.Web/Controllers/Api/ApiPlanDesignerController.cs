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
/// Enterprise Strategic Plan Designer API: provides unified hierarchical TreeList + Gantt payloads,
/// structural drag-and-drop moves/reordering, node cloning, quarterly target configuration,
/// weight rebalancing & validation, Save As versioning, optimistic concurrency, and change history.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/plan-designer")]
public sealed class ApiPlanDesignerController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    private readonly CascadingCloneService _cloneService;

    public ApiPlanDesignerController(
        EpmsDbContext db,
        IAuditService audit,
        ICurrentUser user,
        CascadingCloneService cloneService)
    {
        _db = db;
        _audit = audit;
        _user = user;
        _cloneService = cloneService;
    }

    private bool CanConfigure =>
        _user.Roles.Any(r => r is ScoringCodes.RoleSystemAdmin or ScoringCodes.RolePlanningDirector);

    private static string EncodeRowVersion(byte[]? rv)
        => rv is { Length: > 0 } ? Convert.ToBase64String(rv) : string.Empty;

    private static bool RowVersionMatches(byte[]? current, string? suppliedBase64)
    {
        if (string.IsNullOrWhiteSpace(suppliedBase64) || current is not { Length: > 0 })
            return true;
        return string.Equals(Convert.ToBase64String(current), suppliedBase64.Trim(), StringComparison.Ordinal);
    }

    private async Task<(bool Ok, IActionResult? ErrorResult)> GuardPlanEditableAsync(Guid cycleId, bool confirmLockedEdit)
    {
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId);
        if (cycle is null)
            return (false, NotFound(new { error = "ERR_CYCLE_NOT_FOUND", details = "Strategic plan not found." }));
        if (string.Equals(cycle.Status, "CLOSED", StringComparison.OrdinalIgnoreCase))
            return (false, Conflict(new { error = "ERR_PLAN_CLOSED", details = "Closed strategic plans are read-only and cannot be modified." }));
        if (cycle.Status is "APPROVED" or "ACTIVE" && !confirmLockedEdit)
        {
            return (false, Conflict(new
            {
                error = "ERR_PLAN_LOCK_CONFIRM_REQUIRED",
                details = $"Plan '{cycle.FiscalYearLabel}' is {cycle.Status}. Confirm structural modification to proceed."
            }));
        }
        return (true, null);
    }

    [HttpGet("tree")]
    public async Task<IActionResult> GetTree(Guid? cycleId = null)
    {
        var cycles = await _db.PlanningCycles.AsNoTracking()
            .OrderByDescending(c => c.StartDateUtc)
            .ToListAsync();

        if (cycles.Count == 0)
        {
            return Ok(new
            {
                plans = Array.Empty<object>(),
                activeCycleId = (Guid?)null,
                canEdit = CanConfigure,
                nodes = Array.Empty<object>(),
                ganttTasks = Array.Empty<object>(),
                weightValidation = new { valid = true, issues = Array.Empty<string>() }
            });
        }

        var active = (cycleId.HasValue ? cycles.FirstOrDefault(c => c.CycleId == cycleId.Value) : null)
                     ?? cycles.FirstOrDefault(c => c.Status == "ACTIVE")
                     ?? cycles.First();

        var units = await _db.OrganizationalUnits.AsNoTracking()
            .ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        var employees = await _db.Employees.AsNoTracking()
            .ToDictionaryAsync(e => e.EmployeeId, e => e.FullNameEn);

        var perspectives = await _db.Perspectives.AsNoTracking()
            .Where(p => p.CycleId == active.CycleId)
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.PerspectiveCode)
            .ToListAsync();

        var objectives = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.CycleId == active.CycleId)
            .OrderBy(o => o.ObjectiveCode)
            .ToListAsync();

        var objIds = objectives.Select(o => o.ObjectiveId).ToList();
        var kpis = objIds.Count == 0
            ? new List<KPI>()
            : await _db.KPIs.AsNoTracking()
                .Where(k => objIds.Contains(k.ObjectiveId))
                .OrderBy(k => k.KpiCode)
                .ToListAsync();

        var initiatives = await _db.StrategicInitiatives.AsNoTracking()
            .Where(i => i.CycleId == active.CycleId)
            .OrderBy(i => i.InitiativeCode)
            .ToListAsync();
        var initIds = initiatives.Select(i => i.InitiativeId).ToList();
        var initLinks = initIds.Count == 0
            ? new List<InitiativeObjectiveLink>()
            : await _db.InitiativeObjectiveLinks.AsNoTracking()
                .Where(l => initIds.Contains(l.InitiativeId))
                .ToListAsync();

        var periods = await _db.FiscalPeriods.AsNoTracking()
            .Where(p => p.CycleId == active.CycleId)
            .OrderBy(p => p.SequenceNo)
            .ToListAsync();

        var kpiIds = kpis.Select(k => k.KpiId).ToList();
        var periodTargets = kpiIds.Count == 0
            ? new List<KpiPeriodTarget>()
            : await _db.KpiPeriodTargets.AsNoTracking()
                .Where(t => kpiIds.Contains(t.KpiId))
                .ToListAsync();

        string planNodeId = $"PLAN:{active.CycleId}";
        string UnitName(Guid? id) => id is Guid g && units.TryGetValue(g, out var n) ? n : "Enterprise";
        string EmpName(Guid? id) => id is Guid g && employees.TryGetValue(g, out var n) ? n : string.Empty;

        var nodes = new List<object>();
        var ganttTasks = new List<object>();

        nodes.Add(new
        {
            nodeId = planNodeId,
            parentId = (string?)null,
            entityId = active.CycleId,
            nodeType = "PLAN",
            code = active.PlanCode ?? active.FiscalYearLabel,
            name = active.FiscalYearLabel,
            description = active.Description ?? string.Empty,
            weightPct = 100m,
            displayOrder = 0,
            ownerUnitId = active.OwnerUnitId,
            ownerUnitName = UnitName(active.OwnerUnitId),
            ownerEmployeeId = (Guid?)null,
            ownerName = UnitName(active.OwnerUnitId),
            status = active.Status,
            startDate = active.StartDateUtc.UtcDateTime.ToString("yyyy-MM-dd"),
            endDate = active.EndDateUtc.UtcDateTime.ToString("yyyy-MM-dd"),
            isInheritedConfig = active.ParentCycleId.HasValue,
            isLocallyOverridden = false,
            rowVersionBase64 = EncodeRowVersion(active.RowVersion),
            meta = new
            {
                active.CalendarType,
                active.PlanType,
                active.VersionNo,
                active.CapPolicyDefaultPct,
                active.WeightTolerancePct,
                active.FinalizationCompletenessGatePct,
                active.PipTriggerThresholdPct,
                active.AdvisoryWarningThresholdPct,
                startYear = active.StartDateUtc.Year,
                endYear = active.EndDateUtc.Year
            }
        });

        ganttTasks.Add(new
        {
            id = planNodeId,
            parentId = (string?)null,
            title = $"{active.PlanCode ?? active.FiscalYearLabel} · {active.FiscalYearLabel}",
            start = active.StartDateUtc.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            end = active.EndDateUtc.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            progress = 0,
            nodeType = "PLAN",
            entityId = active.CycleId
        });

        var weightIssues = new List<string>();
        decimal pSum = perspectives.Where(p => p.IsActive).Sum(p => p.WeightPct);
        if (perspectives.Count > 0 && Math.Abs(pSum - 100m) > active.WeightTolerancePct)
            weightIssues.Add($"Perspective weights sum to {pSum:0.##}% (expected 100% ± {active.WeightTolerancePct:0.##}%).");

        foreach (var p in perspectives)
        {
            string pNodeId = $"PERSPECTIVE:{p.PerspectiveId}";
            var pObjs = objectives.Where(o => o.PerspectiveId == p.PerspectiveId).ToList();
            var pObjIds = pObjs.Select(o => o.ObjectiveId).ToHashSet();
            var pKpis = kpis.Where(k => pObjIds.Contains(k.ObjectiveId)).ToList();

            DateTimeOffset pStart = pKpis.Where(k => k.TargetStartDateUtc.HasValue).Select(k => k.TargetStartDateUtc!.Value).DefaultIfEmpty(active.StartDateUtc).Min();
            DateTimeOffset pEnd = pKpis.Where(k => k.TargetCompletionDateUtc.HasValue).Select(k => k.TargetCompletionDateUtc!.Value).DefaultIfEmpty(active.EndDateUtc).Max();
            if (pEnd < pStart) pEnd = pStart.AddDays(30);

            decimal oSum = pObjs.Sum(o => o.WeightPct);
            if (pObjs.Count > 0 && Math.Abs(oSum - 100m) > active.WeightTolerancePct && Math.Abs(oSum - p.WeightPct) > active.WeightTolerancePct)
                weightIssues.Add($"Objectives under '{p.NameEn}' sum to {oSum:0.##}% (expected 100% or perspective weight {p.WeightPct:0.##}%).");

            nodes.Add(new
            {
                nodeId = pNodeId,
                parentId = planNodeId,
                entityId = p.PerspectiveId,
                nodeType = "PERSPECTIVE",
                code = p.PerspectiveCode,
                name = p.NameEn,
                description = p.NameAm ?? string.Empty,
                weightPct = p.WeightPct,
                displayOrder = (int)p.DisplayOrder,
                ownerUnitId = active.OwnerUnitId,
                ownerUnitName = UnitName(active.OwnerUnitId),
                ownerEmployeeId = (Guid?)null,
                ownerName = UnitName(active.OwnerUnitId),
                status = p.IsActive ? "ACTIVE" : "INACTIVE",
                startDate = pStart.UtcDateTime.ToString("yyyy-MM-dd"),
                endDate = pEnd.UtcDateTime.ToString("yyyy-MM-dd"),
                isInheritedConfig = p.IsInheritedConfig,
                isLocallyOverridden = p.IsLocallyOverridden,
                rowVersionBase64 = EncodeRowVersion(p.RowVersion),
                meta = new
                {
                    p.PerspectiveCode,
                    p.NameAm,
                    p.IsActive,
                    objectiveWeightSum = oSum,
                    childCount = pObjs.Count
                }
            });

            ganttTasks.Add(new
            {
                id = pNodeId,
                parentId = planNodeId,
                title = $"{p.PerspectiveCode} · {p.NameEn}",
                start = pStart.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                end = pEnd.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                progress = 0,
                nodeType = "PERSPECTIVE",
                entityId = p.PerspectiveId
            });

            int objOrd = 1;
            foreach (var o in pObjs)
            {
                string oNodeId = $"OBJECTIVE:{o.ObjectiveId}";
                var oKpis = kpis.Where(k => k.ObjectiveId == o.ObjectiveId).ToList();
                var oInitLinks = initLinks.Where(l => l.ObjectiveId == o.ObjectiveId).ToList();

                DateTimeOffset oStart = oKpis.Where(k => k.TargetStartDateUtc.HasValue).Select(k => k.TargetStartDateUtc!.Value).DefaultIfEmpty(active.StartDateUtc).Min();
                DateTimeOffset oEnd = oKpis.Where(k => k.TargetCompletionDateUtc.HasValue).Select(k => k.TargetCompletionDateUtc!.Value).DefaultIfEmpty(active.EndDateUtc).Max();
                if (oEnd < oStart) oEnd = oStart.AddDays(30);

                decimal kSum = oKpis.Sum(k => k.WeightPct);
                if (oKpis.Count > 0 && Math.Abs(kSum - 100m) > active.WeightTolerancePct)
                    weightIssues.Add($"KPIs under objective '{o.ObjectiveCode}' sum to {kSum:0.##}% (expected 100%).");

                string ownerLabel = !string.IsNullOrWhiteSpace(EmpName(o.OwnerEmployeeId))
                    ? $"{EmpName(o.OwnerEmployeeId)} ({UnitName(o.OwnerUnitId)})"
                    : UnitName(o.OwnerUnitId);

                nodes.Add(new
                {
                    nodeId = oNodeId,
                    parentId = pNodeId,
                    entityId = o.ObjectiveId,
                    nodeType = "OBJECTIVE",
                    code = o.ObjectiveCode,
                    name = o.TitleEn,
                    description = o.Description ?? string.Empty,
                    weightPct = o.WeightPct,
                    displayOrder = objOrd++,
                    ownerUnitId = o.OwnerUnitId,
                    ownerUnitName = UnitName(o.OwnerUnitId),
                    ownerEmployeeId = o.OwnerEmployeeId,
                    ownerName = ownerLabel,
                    status = string.IsNullOrWhiteSpace(o.ApprovalStatus) ? "DRAFT" : o.ApprovalStatus,
                    startDate = oStart.UtcDateTime.ToString("yyyy-MM-dd"),
                    endDate = oEnd.UtcDateTime.ToString("yyyy-MM-dd"),
                    isInheritedConfig = o.IsInheritedConfig,
                    isLocallyOverridden = o.IsLocallyOverridden,
                    rowVersionBase64 = EncodeRowVersion(o.RowVersion),
                    meta = new
                    {
                        o.PerspectiveId,
                        o.ThemeId,
                        o.TitleAm,
                        kpiWeightSum = kSum,
                        childCount = oKpis.Count + oInitLinks.Count
                    }
                });

                ganttTasks.Add(new
                {
                    id = oNodeId,
                    parentId = pNodeId,
                    title = $"{o.ObjectiveCode} · {o.TitleEn}",
                    start = oStart.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    end = oEnd.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    progress = 0,
                    nodeType = "OBJECTIVE",
                    entityId = o.ObjectiveId
                });

                int kOrd = 1;
                foreach (var k in oKpis)
                {
                    string kNodeId = $"KPI:{k.KpiId}";
                    DateTimeOffset kStart = k.TargetStartDateUtc ?? active.StartDateUtc;
                    DateTimeOffset kEnd = k.TargetCompletionDateUtc ?? active.EndDateUtc;
                    if (kEnd < kStart) kEnd = kStart.AddDays(14);

                    string kOwner = !string.IsNullOrWhiteSpace(EmpName(k.OwnerEmployeeId))
                        ? EmpName(k.OwnerEmployeeId)
                        : UnitName(k.OwnerUnitId ?? o.OwnerUnitId);

                    var kTargets = periodTargets.Where(t => t.KpiId == k.KpiId)
                        .Select(t => new { t.PeriodTargetId, t.PeriodId, t.TargetValue, t.BaselineValue, t.Status })
                        .ToList();

                    nodes.Add(new
                    {
                        nodeId = kNodeId,
                        parentId = oNodeId,
                        entityId = k.KpiId,
                        nodeType = "KPI",
                        code = k.KpiCode,
                        name = k.NameEn,
                        description = k.Description ?? string.Empty,
                        weightPct = k.WeightPct,
                        displayOrder = kOrd++,
                        ownerUnitId = k.OwnerUnitId ?? o.OwnerUnitId,
                        ownerUnitName = UnitName(k.OwnerUnitId ?? o.OwnerUnitId),
                        ownerEmployeeId = k.OwnerEmployeeId,
                        ownerName = kOwner,
                        status = string.IsNullOrWhiteSpace(k.Status) ? "ACTIVE" : k.Status,
                        startDate = kStart.UtcDateTime.ToString("yyyy-MM-dd"),
                        endDate = kEnd.UtcDateTime.ToString("yyyy-MM-dd"),
                        isInheritedConfig = k.IsInheritedConfig,
                        isLocallyOverridden = k.IsLocallyOverridden,
                        rowVersionBase64 = EncodeRowVersion(k.RowVersion),
                        meta = new
                        {
                            k.ObjectiveId,
                            perspectiveId = k.PerspectiveId ?? o.PerspectiveId,
                            perspectiveName = p.NameEn,
                            perspectiveCode = p.PerspectiveCode,
                            k.KpiType,
                            k.Direction,
                            k.AccumulationMethod,
                            k.UnitOfMeasure,
                            k.BaselineValue,
                            k.AnnualTargetValue,
                            k.IsBaselineRelative,
                            k.FloorPct,
                            k.CapPct,
                            k.ToleranceInner,
                            k.ToleranceOuter,
                            k.ZeroTargetPenaltyScale,
                            k.EvidenceRequired,
                            k.MinVerificationLevel,
                            k.MeasurementFrequency,
                            k.Category,
                            k.IsLeadingIndicator,
                            measurementStart = k.MeasurementStartDateUtc?.UtcDateTime.ToString("yyyy-MM-dd"),
                            measurementEnd = k.MeasurementEndDateUtc?.UtcDateTime.ToString("yyyy-MM-dd"),
                            periodTargets = kTargets
                        }
                    });

                    ganttTasks.Add(new
                    {
                        id = kNodeId,
                        parentId = oNodeId,
                        title = $"{k.KpiCode} · {k.NameEn}",
                        start = kStart.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        end = kEnd.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        progress = 0,
                        nodeType = "KPI",
                        entityId = k.KpiId
                    });
                }

                // Linked Initiatives under Strategic Objective
                var linkedInits = (from l in oInitLinks
                                   join init in initiatives on l.InitiativeId equals init.InitiativeId
                                   select new { l, init }).ToList();
                foreach (var entry in linkedInits)
                {
                    var init = entry.init;
                    string iNodeId = $"INITIATIVE:{init.InitiativeId}:{o.ObjectiveId}";
                    DateTimeOffset iStart = init.StartDateUtc ?? active.StartDateUtc;
                    DateTimeOffset iEnd = init.EndDateUtc ?? active.EndDateUtc;
                    if (iEnd < iStart) iEnd = iStart.AddDays(14);

                    string iOwner = !string.IsNullOrWhiteSpace(EmpName(init.OwnerEmployeeId))
                        ? EmpName(init.OwnerEmployeeId)
                        : UnitName(init.OwnerUnitId);

                    nodes.Add(new
                    {
                        nodeId = iNodeId,
                        parentId = oNodeId,
                        entityId = init.InitiativeId,
                        nodeType = "INITIATIVE",
                        code = init.InitiativeCode,
                        name = init.NameEn,
                        description = init.Description ?? string.Empty,
                        weightPct = entry.l.ContributionPct,
                        displayOrder = kOrd++,
                        ownerUnitId = init.OwnerUnitId,
                        ownerUnitName = UnitName(init.OwnerUnitId),
                        ownerEmployeeId = (Guid?)init.OwnerEmployeeId,
                        ownerName = iOwner,
                        status = init.Status,
                        startDate = iStart.UtcDateTime.ToString("yyyy-MM-dd"),
                        endDate = iEnd.UtcDateTime.ToString("yyyy-MM-dd"),
                        isInheritedConfig = false,
                        isLocallyOverridden = false,
                        rowVersionBase64 = EncodeRowVersion(init.RowVersion),
                        meta = new
                        {
                            objectiveId = o.ObjectiveId,
                            linkId = entry.l.LinkId,
                            init.Priority,
                            init.HealthStatus,
                            init.ProgressPct,
                            init.BudgetAmount
                        }
                    });

                    ganttTasks.Add(new
                    {
                        id = iNodeId,
                        parentId = oNodeId,
                        title = $"{init.InitiativeCode} · {init.NameEn}",
                        start = iStart.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        end = iEnd.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        progress = (int)Math.Clamp(init.ProgressPct, 0, 100),
                        nodeType = "INITIATIVE",
                        entityId = init.InitiativeId
                    });
                }
            }
        }

        return Ok(new
        {
            plans = cycles.Select(c => new
            {
                id = c.CycleId,
                code = c.PlanCode ?? c.FiscalYearLabel,
                label = c.FiscalYearLabel,
                status = c.Status,
                planType = c.PlanType,
                startDate = c.StartDateUtc.UtcDateTime.ToString("yyyy-MM-dd"),
                endDate = c.EndDateUtc.UtcDateTime.ToString("yyyy-MM-dd")
            }),
            activeCycleId = active.CycleId,
            activeStatus = active.Status,
            canEdit = CanConfigure,
            periods = periods.Select(p => new { p.PeriodId, p.PeriodCode, p.PeriodType, p.LabelEn, p.SequenceNo, p.StartDateUtc, p.EndDateUtc }),
            nodes,
            ganttTasks,
            weightValidation = new
            {
                valid = weightIssues.Count == 0,
                perspectiveWeightSum = pSum,
                tolerancePct = active.WeightTolerancePct,
                issues = weightIssues
            }
        });
    }

    public sealed class MoveNodeRequest
    {
        public Guid CycleId { get; set; }
        public string NodeType { get; set; } = string.Empty;
        public Guid EntityId { get; set; }
        public string? TargetParentType { get; set; }
        public Guid? TargetParentId { get; set; }
        public int? TargetOrderIndex { get; set; }
        public bool AutoRebalanceWeights { get; set; }
        public bool ConfirmLockedPlanEdit { get; set; }
        public string? RowVersionBase64 { get; set; }
    }

    [HttpPost("nodes/move")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> MoveNode([FromBody] MoveNodeRequest req)
    {
        var (ok, errResult) = await GuardPlanEditableAsync(req.CycleId, req.ConfirmLockedPlanEdit);
        if (!ok) return errResult!;

        string kind = (req.NodeType ?? string.Empty).ToUpperInvariant();
        if (kind == "PERSPECTIVE")
        {
            var p = await _db.Perspectives.FirstOrDefaultAsync(x => x.PerspectiveId == req.EntityId && x.CycleId == req.CycleId);
            if (p is null) return NotFound(new { error = "Perspective not found." });
            if (!RowVersionMatches(p.RowVersion, req.RowVersionBase64))
                return Conflict(new { error = "ERR_CONCURRENCY", details = "Perspective was modified by another user. Reload and retry." });

            var siblings = await _db.Perspectives.Where(x => x.CycleId == req.CycleId).OrderBy(x => x.DisplayOrder).ToListAsync();
            siblings.RemoveAll(x => x.PerspectiveId == p.PerspectiveId);
            int idx = Math.Clamp(req.TargetOrderIndex ?? siblings.Count, 0, siblings.Count);
            siblings.Insert(idx, p);
            for (int i = 0; i < siblings.Count; i++) siblings[i].DisplayOrder = (byte)(i + 1);
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("Perspective", p.PerspectiveId, "REORDERED", _user.UserId, null, $"Order={p.DisplayOrder}", null);
            return Ok(new { status = "MOVED", entityId = p.PerspectiveId });
        }

        if (kind == "OBJECTIVE")
        {
            var obj = await _db.StrategicObjectives.FirstOrDefaultAsync(o => o.ObjectiveId == req.EntityId && o.CycleId == req.CycleId);
            if (obj is null) return NotFound(new { error = "Strategic Objective not found." });
            if (!RowVersionMatches(obj.RowVersion, req.RowVersionBase64))
                return Conflict(new { error = "ERR_CONCURRENCY", details = "Objective was modified concurrently. Reload and retry." });

            if (!req.TargetParentId.HasValue || !string.Equals(req.TargetParentType, "PERSPECTIVE", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { error = "ERR_INVALID_PARENT", details = "A Strategic Objective can only reside inside a Perspective." });

            var targetPersp = await _db.Perspectives.AsNoTracking()
                .FirstOrDefaultAsync(p => p.PerspectiveId == req.TargetParentId.Value && p.CycleId == req.CycleId);
            if (targetPersp is null)
                return BadRequest(new { error = "ERR_PARENT_NOT_FOUND", details = "Target Perspective does not belong to the active plan." });

            Guid oldPerspId = obj.PerspectiveId;
            if (oldPerspId != targetPersp.PerspectiveId)
            {
                var hasLinks = await _db.ObjectiveCascadingLinks.AnyAsync(l => l.ParentObjectiveId == obj.ObjectiveId || l.ChildObjectiveId == obj.ObjectiveId);
                if (hasLinks)
                    return Conflict(new { error = "ERR_PERSPECTIVE_LOCKED_BY_LINKS", details = "Cannot move an objective to a different perspective while it has cascading links." });
                var codeLower = obj.ObjectiveCode.Trim().ToLowerInvariant();
                var titleLower = obj.TitleEn.Trim().ToLowerInvariant();
                var dupObj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(x =>
                    x.ObjectiveId != obj.ObjectiveId && x.CycleId == req.CycleId && x.PerspectiveId == targetPersp.PerspectiveId
                    && (x.ObjectiveCode.ToLower() == codeLower || x.TitleEn.ToLower() == titleLower));
                if (dupObj is not null)
                    return Conflict(new { error = "ERR_DUPLICATE_OBJECTIVE", details = $"Cannot move objective: '{targetPersp.NameEn}' already contains {dupObj.ObjectiveCode} — {dupObj.TitleEn}." });
                var childKpis = await _db.KPIs.Where(k => k.ObjectiveId == obj.ObjectiveId).ToListAsync();
                foreach (var ck in childKpis)
                {
                    ck.PerspectiveId = targetPersp.PerspectiveId;
                    ck.Category = targetPersp.PerspectiveCode.ToUpperInvariant() switch
                    {
                        "FIN" => "FINANCIAL",
                        "CUS" => "CUSTOMER",
                        "INT" or "PROC" => "PROCESS",
                        "LRN" => "LEARNING",
                        _ => "PROCESS"
                    };
                }
            }
            obj.PerspectiveId = targetPersp.PerspectiveId;
            if (obj.IsInheritedConfig) obj.IsLocallyOverridden = true;

            if (req.AutoRebalanceWeights)
            {
                await RebalanceObjectivesInPerspectiveAsync(oldPerspId, obj.ObjectiveId, false);
                await RebalanceObjectivesInPerspectiveAsync(targetPersp.PerspectiveId, obj.ObjectiveId, true);
            }

            await _db.SaveChangesAsync();
            await _audit.AppendAsync("StrategicObjective", obj.ObjectiveId, "MOVED", _user.UserId, oldPerspId.ToString(), targetPersp.PerspectiveId.ToString(), null);
            return Ok(new { status = "MOVED", entityId = obj.ObjectiveId, targetParentId = targetPersp.PerspectiveId });
        }

        if (kind == "KPI")
        {
            var kpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == req.EntityId);
            if (kpi is null) return NotFound(new { error = "KPI not found." });
            if (!RowVersionMatches(kpi.RowVersion, req.RowVersionBase64))
                return Conflict(new { error = "ERR_CONCURRENCY", details = "KPI was modified concurrently. Reload and retry." });

            if (!req.TargetParentId.HasValue || !string.Equals(req.TargetParentType, "OBJECTIVE", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { error = "ERR_INVALID_PARENT", details = "A KPI can only be placed inside a Strategic Objective." });

            var targetObj = await _db.StrategicObjectives.AsNoTracking()
                .FirstOrDefaultAsync(o => o.ObjectiveId == req.TargetParentId.Value && o.CycleId == req.CycleId);
            if (targetObj is null)
                return BadRequest(new { error = "ERR_PARENT_NOT_FOUND", details = "Target Strategic Objective does not belong to the active plan." });

            var sourceObj = await _db.StrategicObjectives.AsNoTracking()
                .FirstOrDefaultAsync(o => o.ObjectiveId == kpi.ObjectiveId);
            var sourcePerspId = kpi.PerspectiveId ?? sourceObj?.PerspectiveId;
            if (sourcePerspId is Guid spid && spid != targetObj.PerspectiveId)
                return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = "Cannot move a KPI to an Objective in a different Balanced Scorecard Perspective." });

            Guid oldObjId = kpi.ObjectiveId;
            kpi.ObjectiveId = targetObj.ObjectiveId;
            kpi.PerspectiveId = targetObj.PerspectiveId;
            kpi.ModifiedAtUtc = DateTimeOffset.UtcNow;
            if (kpi.IsInheritedConfig) kpi.IsLocallyOverridden = true;

            if (req.AutoRebalanceWeights)
            {
                await RebalanceKpisInObjectiveAsync(oldObjId, kpi.KpiId, false);
                await RebalanceKpisInObjectiveAsync(targetObj.ObjectiveId, kpi.KpiId, true);
            }

            await _db.SaveChangesAsync();
            await _audit.AppendAsync("KPI", kpi.KpiId, "MOVED", _user.UserId, oldObjId.ToString(), targetObj.ObjectiveId.ToString(), null);
            return Ok(new { status = "MOVED", entityId = kpi.KpiId, targetParentId = targetObj.ObjectiveId });
        }

        return BadRequest(new { error = "ERR_UNSUPPORTED_MOVE", details = $"Cannot move nodes of type '{kind}'." });
    }

    public sealed class ReorderRequest
    {
        public Guid CycleId { get; set; }
        public string NodeType { get; set; } = string.Empty;
        public Guid EntityId { get; set; }
        public string Direction { get; set; } = "UP"; // UP | DOWN
        public bool ConfirmLockedPlanEdit { get; set; }
    }

    [HttpPost("nodes/reorder")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> ReorderNode([FromBody] ReorderRequest req)
    {
        var (ok, errResult) = await GuardPlanEditableAsync(req.CycleId, req.ConfirmLockedPlanEdit);
        if (!ok) return errResult!;

        if (!string.Equals(req.NodeType, "PERSPECTIVE", StringComparison.OrdinalIgnoreCase))
            return Ok(new { status = "NO_OP", message = "Siblings under this level are ordered alphabetically by code." });

        var list = await _db.Perspectives.Where(p => p.CycleId == req.CycleId)
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.PerspectiveCode)
            .ToListAsync();

        int idx = list.FindIndex(p => p.PerspectiveId == req.EntityId);
        if (idx < 0) return NotFound();

        int swapWith = string.Equals(req.Direction, "UP", StringComparison.OrdinalIgnoreCase) ? idx - 1 : idx + 1;
        if (swapWith < 0 || swapWith >= list.Count)
            return Ok(new { status = "BOUNDARY" });

        (list[idx], list[swapWith]) = (list[swapWith], list[idx]);
        for (int i = 0; i < list.Count; i++) list[i].DisplayOrder = (byte)(i + 1);

        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Perspective", req.EntityId, $"MOVED_{req.Direction.ToUpperInvariant()}", _user.UserId, null, $"Order={swapWith + 1}", null);
        return Ok(new { status = "REORDERED" });
    }

    public sealed class CloneNodeRequest
    {
        public Guid CycleId { get; set; }
        public string NodeType { get; set; } = string.Empty; // PLAN | PERSPECTIVE | OBJECTIVE | KPI
        public Guid EntityId { get; set; }
        public string? NewCode { get; set; }
        public string? NewName { get; set; }
        public bool ConfirmLockedPlanEdit { get; set; }
    }

    [HttpPost("nodes/clone")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CloneNode([FromBody] CloneNodeRequest req)
    {
        string kind = (req.NodeType ?? string.Empty).ToUpperInvariant();
        if (kind == "PLAN")
        {
            var src = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.EntityId);
            if (src is null) return NotFound(new { error = "Source plan not found." });
            string label = string.IsNullOrWhiteSpace(req.NewName) ? $"{src.FiscalYearLabel} (Copy {DateTime.UtcNow:MMddHHmm})" : req.NewName.Trim();
            var summary = await _cloneService.CloneAsync(new PlanCloneRequest
            {
                SourceCycleId = src.CycleId,
                NewPlanLabel = label,
                PlanCode = string.IsNullOrWhiteSpace(req.NewCode) ? $"{src.PlanCode ?? src.FiscalYearLabel}-COPY" : req.NewCode.Trim(),
                PlanType = src.PlanType,
                CloneMode = "FULL",
                PreserveWeights = true,
                CopyCascadingLinks = true,
                CopyThemes = true
            }, _user.UserId ?? "system", HttpContext.RequestAborted);
            return Created($"/api/v1/cycles/{summary.TargetCycleId}", summary);
        }

        var (ok, errResult) = await GuardPlanEditableAsync(req.CycleId, req.ConfirmLockedPlanEdit);
        if (!ok) return errResult!;

        if (kind == "PERSPECTIVE")
        {
            var src = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == req.EntityId && p.CycleId == req.CycleId);
            if (src is null) return NotFound();
            byte maxOrder = await _db.Perspectives.Where(p => p.CycleId == req.CycleId).MaxAsync(p => (byte?)p.DisplayOrder) ?? (byte)0;
            var np = new Perspective
            {
                CycleId = req.CycleId,
                PerspectiveCode = string.IsNullOrWhiteSpace(req.NewCode) ? $"{src.PerspectiveCode}-C" : req.NewCode.Trim().ToUpperInvariant(),
                NameEn = string.IsNullOrWhiteSpace(req.NewName) ? $"{src.NameEn} (Copy)" : req.NewName.Trim(),
                NameAm = src.NameAm,
                WeightPct = 0m, // prevent silently pushing weights over 100%
                DisplayOrder = (byte)(maxOrder + 1),
                IsActive = src.IsActive,
                SourcePerspectiveId = src.PerspectiveId
            };
            _db.Perspectives.Add(np);
            await CloneObjectivesUnderPerspectiveAsync(src.PerspectiveId, np.PerspectiveId, req.CycleId);
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("Perspective", np.PerspectiveId, "CLONED", _user.UserId, src.PerspectiveId.ToString(), np.PerspectiveCode, null);
            return Created($"/api/v1/perspectives/{np.PerspectiveId}", np);
        }

        if (kind == "OBJECTIVE")
        {
            var src = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == req.EntityId && o.CycleId == req.CycleId);
            if (src is null) return NotFound();
            var no = new StrategicObjective
            {
                CycleId = src.CycleId,
                PerspectiveId = src.PerspectiveId,
                OwnerUnitId = src.OwnerUnitId,
                OwnerEmployeeId = src.OwnerEmployeeId,
                ThemeId = src.ThemeId,
                ObjectiveCode = string.IsNullOrWhiteSpace(req.NewCode) ? $"{src.ObjectiveCode}-C" : req.NewCode.Trim(),
                TitleEn = string.IsNullOrWhiteSpace(req.NewName) ? $"{src.TitleEn} (Copy)" : req.NewName.Trim(),
                TitleAm = src.TitleAm,
                Description = src.Description,
                WeightPct = src.WeightPct,
                ApprovalStatus = "DRAFT",
                VersionNo = 1,
                SourceObjectiveId = src.ObjectiveId,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _db.StrategicObjectives.Add(no);
            await CloneKpisUnderObjectiveAsync(src.ObjectiveId, no.ObjectiveId, no.PerspectiveId);
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("StrategicObjective", no.ObjectiveId, "CLONED", _user.UserId, src.ObjectiveId.ToString(), no.ObjectiveCode, null);
            return Created($"/api/v1/objectives/{no.ObjectiveId}", no);
        }

        if (kind == "KPI")
        {
            var src = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == req.EntityId);
            if (src is null) return NotFound();
            var srcObjPersp = await _db.StrategicObjectives.AsNoTracking()
                .Where(o => o.ObjectiveId == src.ObjectiveId).Select(o => (Guid?)o.PerspectiveId).FirstOrDefaultAsync();
            var resolvedPid = src.PerspectiveId ?? srcObjPersp;
            var newCode = string.IsNullOrWhiteSpace(req.NewCode) ? $"{src.KpiCode}-C" : req.NewCode.Trim();
            var newName = string.IsNullOrWhiteSpace(req.NewName) ? $"{src.NameEn} (Copy)" : req.NewName.Trim();
            var dupKpi = resolvedPid is Guid rp && await _db.KPIs.AsNoTracking()
                .AnyAsync(k => k.PerspectiveId == rp && (k.KpiCode.ToLower() == newCode.ToLower() || k.NameEn.ToLower() == newName.ToLower()));
            if (dupKpi)
                return Conflict(new { error = "ERR_DUPLICATE_KPI", details = $"A KPI with code '{newCode}' or name '{newName}' already exists in this perspective. Specify a unique code/name." });
            var nk = await DuplicateKpiEntityAsync(src, src.ObjectiveId, resolvedPid, newCode, newName);
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("KPI", nk.KpiId, "CLONED", _user.UserId, src.KpiId.ToString(), nk.KpiCode, null);
            return Created($"/api/v1/kpis/{nk.KpiId}", nk);
        }

        return BadRequest(new { error = $"Unsupported clone nodeType '{kind}'." });
    }

    public sealed class UpdateDatesRequest
    {
        public Guid CycleId { get; set; }
        public DateTimeOffset StartDateUtc { get; set; }
        public DateTimeOffset EndDateUtc { get; set; }
        public bool ConfirmLockedPlanEdit { get; set; }
        public string? RowVersionBase64 { get; set; }
    }

    [HttpPut("nodes/{nodeType}/{entityId:guid}/dates")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateNodeDates(string nodeType, Guid entityId, [FromBody] UpdateDatesRequest req)
    {
        if (req.EndDateUtc < req.StartDateUtc)
            return BadRequest(new { error = "ERR_INVALID_DATE_RANGE", details = "End date must be on or after start date." });

        var (ok, errResult) = await GuardPlanEditableAsync(req.CycleId, req.ConfirmLockedPlanEdit);
        if (!ok) return errResult!;

        string kind = (nodeType ?? string.Empty).ToUpperInvariant();
        if (kind == "PLAN")
        {
            var c = await _db.PlanningCycles.FirstOrDefaultAsync(x => x.CycleId == entityId);
            if (c is null) return NotFound();
            if (!RowVersionMatches(c.RowVersion, req.RowVersionBase64))
                return Conflict(new { error = "ERR_CONCURRENCY", details = "Plan changed concurrently." });
            c.StartDateUtc = req.StartDateUtc;
            c.EndDateUtc = req.EndDateUtc;
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("PlanningCycle", c.CycleId, "DATES_UPDATED", _user.UserId, null, $"{c.StartDateUtc:yyyy-MM-dd}..{c.EndDateUtc:yyyy-MM-dd}", null);
            return Ok(new { entityId, startDate = c.StartDateUtc, endDate = c.EndDateUtc });
        }
        if (kind == "KPI")
        {
            var k = await _db.KPIs.FirstOrDefaultAsync(x => x.KpiId == entityId);
            if (k is null) return NotFound();
            if (!RowVersionMatches(k.RowVersion, req.RowVersionBase64))
                return Conflict(new { error = "ERR_CONCURRENCY", details = "KPI changed concurrently." });
            k.TargetStartDateUtc = req.StartDateUtc;
            k.TargetCompletionDateUtc = req.EndDateUtc;
            k.ModifiedAtUtc = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("KPI", k.KpiId, "DATES_UPDATED", _user.UserId, null, $"{req.StartDateUtc:yyyy-MM-dd}..{req.EndDateUtc:yyyy-MM-dd}", null);
            return Ok(new { entityId, startDate = k.TargetStartDateUtc, endDate = k.TargetCompletionDateUtc });
        }
        if (kind == "INITIATIVE")
        {
            var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == entityId);
            if (init is null) return NotFound();
            init.StartDateUtc = req.StartDateUtc;
            init.EndDateUtc = req.EndDateUtc;
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("StrategicInitiative", init.InitiativeId, "DATES_UPDATED", _user.UserId, null, $"{req.StartDateUtc:yyyy-MM-dd}..{req.EndDateUtc:yyyy-MM-dd}", null);
            return Ok(new { entityId, startDate = init.StartDateUtc, endDate = init.EndDateUtc });
        }

        return BadRequest(new { error = "ERR_DATES_NOT_DIRECT", details = "Perspectives and Objectives derive timeline rollups from child KPIs and Initiatives." });
    }

    public sealed class RebalanceWeightsRequest
    {
        public Guid CycleId { get; set; }
        public string Level { get; set; } = "PERSPECTIVE"; // PERSPECTIVE | OBJECTIVE | KPI
        public Guid? ParentEntityId { get; set; }
        public List<WeightEntry>? ExplicitWeights { get; set; }
        public bool ConfirmLockedPlanEdit { get; set; }

        public sealed class WeightEntry
        {
            public Guid EntityId { get; set; }
            public decimal WeightPct { get; set; }
        }
    }

    [HttpPost("weights/rebalance")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> RebalanceWeights([FromBody] RebalanceWeightsRequest req)
    {
        var (ok, errResult) = await GuardPlanEditableAsync(req.CycleId, req.ConfirmLockedPlanEdit);
        if (!ok) return errResult!;

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstAsync(c => c.CycleId == req.CycleId);
        string lvl = (req.Level ?? string.Empty).ToUpperInvariant();

        if (req.ExplicitWeights is { Count: > 0 })
        {
            decimal sum = req.ExplicitWeights.Sum(w => w.WeightPct);
            if (Math.Abs(sum - 100m) > cycle.WeightTolerancePct)
                return BadRequest(new { error = "ERR_WEIGHT_SUM", details = $"Weights must sum to 100% (±{cycle.WeightTolerancePct}%). Got {sum:0.##}%." });

            var map = req.ExplicitWeights.ToDictionary(w => w.EntityId, w => w.WeightPct);
            if (lvl == "PERSPECTIVE")
            {
                var items = await _db.Perspectives.Where(p => p.CycleId == req.CycleId && map.Keys.Contains(p.PerspectiveId)).ToListAsync();
                foreach (var item in items) { item.WeightPct = map[item.PerspectiveId]; if (item.IsInheritedConfig) item.IsLocallyOverridden = true; }
            }
            else if (lvl == "OBJECTIVE")
            {
                var items = await _db.StrategicObjectives.Where(o => o.CycleId == req.CycleId && map.Keys.Contains(o.ObjectiveId)).ToListAsync();
                foreach (var item in items) { item.WeightPct = map[item.ObjectiveId]; if (item.IsInheritedConfig) item.IsLocallyOverridden = true; }
            }
            else if (lvl == "KPI")
            {
                var items = await _db.KPIs.Where(k => map.Keys.Contains(k.KpiId)).ToListAsync();
                foreach (var item in items) { item.WeightPct = map[item.KpiId]; item.ModifiedAtUtc = DateTimeOffset.UtcNow; if (item.IsInheritedConfig) item.IsLocallyOverridden = true; }
            }
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("PlanningCycle", req.CycleId, $"WEIGHTS_UPDATED_{lvl}", _user.UserId, null, JsonSerializer.Serialize(req.ExplicitWeights), null);
            return Ok(new { level = lvl, sum });
        }

        // Equal auto-rebalance to exactly 100.00%
        if (lvl == "PERSPECTIVE")
        {
            var items = await _db.Perspectives.Where(p => p.CycleId == req.CycleId && p.IsActive).OrderBy(p => p.DisplayOrder).ToListAsync();
            Distribute100(items.Count, (i, w) => { items[i].WeightPct = w; if (items[i].IsInheritedConfig) items[i].IsLocallyOverridden = true; });
        }
        else if (lvl == "OBJECTIVE" && req.ParentEntityId.HasValue)
        {
            await RebalanceObjectivesInPerspectiveAsync(req.ParentEntityId.Value, Guid.Empty, true);
        }
        else if (lvl == "KPI" && req.ParentEntityId.HasValue)
        {
            await RebalanceKpisInObjectiveAsync(req.ParentEntityId.Value, Guid.Empty, true);
        }
        else
        {
            return BadRequest(new { error = "ERR_REBALANCE_TARGET", details = "ParentEntityId is required to rebalance Objectives or KPIs." });
        }

        await _db.SaveChangesAsync();
        await _audit.AppendAsync("PlanningCycle", req.CycleId, $"WEIGHTS_REBALANCED_{lvl}", _user.UserId, null, req.ParentEntityId?.ToString() ?? "ALL", null);
        return Ok(new { level = lvl, rebalanced = true });
    }

    public sealed class QuarterlyTargetsRequest
    {
        public Guid CycleId { get; set; }
        public List<PeriodTargetItem> Targets { get; set; } = new();
        public bool ConfirmLockedPlanEdit { get; set; }

        public sealed class PeriodTargetItem
        {
            public Guid PeriodId { get; set; }
            public decimal? TargetValue { get; set; }
            public decimal? BaselineValue { get; set; }
        }
    }

    [HttpGet("kpis/{kpiId:guid}/targets")]
    public async Task<IActionResult> GetKpiTargets(Guid kpiId, Guid cycleId)
    {
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var periods = await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycleId).OrderBy(p => p.SequenceNo).ToListAsync();
        var existing = await _db.KpiPeriodTargets.AsNoTracking().Where(t => t.KpiId == kpiId).ToListAsync();

        return Ok(new
        {
            kpiId,
            kpi.KpiCode,
            kpi.NameEn,
            kpi.AnnualTargetValue,
            kpi.BaselineValue,
            periods = periods.Select(p =>
            {
                var t = existing.FirstOrDefault(x => x.PeriodId == p.PeriodId);
                return new
                {
                    p.PeriodId,
                    p.PeriodCode,
                    p.PeriodType,
                    p.LabelEn,
                    targetValue = t?.TargetValue,
                    baselineValue = t?.BaselineValue ?? kpi.BaselineValue,
                    status = t?.Status ?? "DRAFT"
                };
            })
        });
    }

    [HttpPut("kpis/{kpiId:guid}/targets")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> SaveKpiTargets(Guid kpiId, [FromBody] QuarterlyTargetsRequest req)
    {
        var (ok, errResult) = await GuardPlanEditableAsync(req.CycleId, req.ConfirmLockedPlanEdit);
        if (!ok) return errResult!;

        var kpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var obj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == kpi.ObjectiveId);
        Guid subjectId = kpi.OwnerUnitId ?? obj?.OwnerUnitId ?? Guid.Empty;

        var existing = await _db.KpiPeriodTargets.Where(t => t.KpiId == kpiId).ToListAsync();
        foreach (var item in req.Targets)
        {
            var row = existing.FirstOrDefault(x => x.PeriodId == item.PeriodId);
            if (row is null)
            {
                _db.KpiPeriodTargets.Add(new KpiPeriodTarget
                {
                    KpiId = kpiId,
                    PeriodId = item.PeriodId,
                    SubjectType = ScoringCodes.SubjectUnit,
                    SubjectId = subjectId,
                    TargetValue = item.TargetValue,
                    BaselineValue = item.BaselineValue,
                    TargetKind = "PLAN_DESIGNER",
                    VersionNo = 1,
                    Status = "ACTIVE",
                    CreatedAtUtc = DateTimeOffset.UtcNow,
                    CreatedBy = _user.UserId
                });
            }
            else
            {
                row.TargetValue = item.TargetValue;
                row.BaselineValue = item.BaselineValue;
            }
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpiId, "PERIOD_TARGETS_UPDATED", _user.UserId, null, $"{req.Targets.Count} period target(s)", null);
        return Ok(new { kpiId, updated = req.Targets.Count });
    }

    public sealed class LinkInitiativeRequest
    {
        public Guid CycleId { get; set; }
        public Guid ObjectiveId { get; set; }
        public string InitiativeCode { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid OwnerUnitId { get; set; }
        public Guid? OwnerEmployeeId { get; set; }
        public string Priority { get; set; } = "NORMAL";
        public DateTimeOffset? StartDateUtc { get; set; }
        public DateTimeOffset? EndDateUtc { get; set; }
        public decimal ContributionPct { get; set; } = 100m;
        public decimal BudgetAmount { get; set; }
    }

    [HttpPost("initiatives")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateAndLinkInitiative([FromBody] LinkInitiativeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.InitiativeCode) || string.IsNullOrWhiteSpace(req.NameEn))
            return BadRequest(new { error = "InitiativeCode and NameEn are required." });

        var obj = await _db.StrategicObjectives.AsNoTracking()
            .FirstOrDefaultAsync(o => o.ObjectiveId == req.ObjectiveId && o.CycleId == req.CycleId);
        if (obj is null) return NotFound(new { error = "Strategic Objective not found in this cycle." });

        Guid me = _user.EmployeeId ?? Guid.Empty;
        var init = new StrategicInitiative
        {
            CycleId = req.CycleId,
            InitiativeCode = req.InitiativeCode.Trim(),
            NameEn = req.NameEn.Trim(),
            Description = req.Description,
            OwnerUnitId = req.OwnerUnitId != Guid.Empty ? req.OwnerUnitId : obj.OwnerUnitId,
            SponsorEmployeeId = me,
            OwnerEmployeeId = req.OwnerEmployeeId ?? me,
            Status = "DRAFT",
            Priority = (req.Priority ?? "NORMAL").ToUpperInvariant(),
            HealthStatus = "ON_TRACK",
            StartDateUtc = req.StartDateUtc,
            EndDateUtc = req.EndDateUtc,
            BudgetAmount = req.BudgetAmount,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = _user.UserId
        };
        _db.StrategicInitiatives.Add(init);
        _db.InitiativeObjectiveLinks.Add(new InitiativeObjectiveLink
        {
            InitiativeId = init.InitiativeId,
            ObjectiveId = obj.ObjectiveId,
            ContributionPct = Math.Clamp(req.ContributionPct, 0, 100),
            LinkType = "SUPPORTS",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicInitiative", init.InitiativeId, "CREATED_LINKED", _user.UserId, null, init.InitiativeCode, null);
        return Created($"/api/v1/initiatives/{init.InitiativeId}", init);
    }

    public sealed class SaveAsRequest
    {
        public Guid SourceCycleId { get; set; }
        public string NewPlanLabel { get; set; } = string.Empty;
        public string? NewPlanCode { get; set; }
        public string? PlanType { get; set; }
        public string? Description { get; set; }
    }

    [HttpPost("save-as")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> SaveAsNewPlan([FromBody] SaveAsRequest req)
    {
        var src = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.SourceCycleId);
        if (src is null) return NotFound(new { error = "Source plan not found." });
        if (string.IsNullOrWhiteSpace(req.NewPlanLabel))
            return BadRequest(new { error = "NewPlanLabel is required." });

        try
        {
            var summary = await _cloneService.CloneAsync(new PlanCloneRequest
            {
                SourceCycleId = src.CycleId,
                NewPlanLabel = req.NewPlanLabel.Trim(),
                PlanCode = string.IsNullOrWhiteSpace(req.NewPlanCode) ? req.NewPlanLabel.Trim() : req.NewPlanCode.Trim(),
                PlanType = string.IsNullOrWhiteSpace(req.PlanType) ? src.PlanType : req.PlanType.ToUpperInvariant(),
                CloneMode = "FULL",
                Description = req.Description ?? src.Description,
                StartDateUtc = src.StartDateUtc,
                EndDateUtc = src.EndDateUtc,
                PreserveWeights = true,
                CopyCascadingLinks = true,
                CopyThemes = true
            }, _user.UserId ?? "system", HttpContext.RequestAborted);
            return Created($"/api/v1/cycles/{summary.TargetCycleId}", summary);
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.StartsWith("ERR_CYCLE_EXISTS", StringComparison.Ordinal))
                return Conflict(new { error = "ERR_CYCLE_EXISTS", details = ex.Message });
            return BadRequest(new { error = "ERR_SAVE_AS", details = ex.Message });
        }
    }

    [HttpGet("history/{entityId:guid}")]
    public async Task<IActionResult> GetNodeHistory(Guid entityId)
    {
        var logs = await _db.ScoreAuditTrails.AsNoTracking()
            .Where(a => a.EntityId == entityId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(50)
            .Select(a => new
            {
                a.EntityType,
                a.EntityId,
                a.EventType,
                a.ActorUserId,
                a.BeforePayloadJson,
                a.AfterPayloadJson,
                a.CreatedAtUtc
            })
            .ToListAsync();
        return Ok(logs);
    }

    // ---- Internal Helpers ----

    private static void Distribute100(int count, Action<int, decimal> assign)
    {
        if (count <= 0) return;
        decimal baseW = Math.Round(100m / count, 2, MidpointRounding.AwayFromZero);
        decimal assigned = 0m;
        for (int i = 0; i < count; i++)
        {
            decimal w = (i == count - 1) ? Math.Round(100m - assigned, 2) : baseW;
            assigned += w;
            assign(i, w);
        }
    }

    private async Task RebalanceObjectivesInPerspectiveAsync(Guid perspectiveId, Guid _, bool includeAll)
    {
        var list = await _db.StrategicObjectives
            .Where(o => o.PerspectiveId == perspectiveId)
            .OrderBy(o => o.ObjectiveCode)
            .ToListAsync();
        if (!includeAll && list.Count == 0) return;
        Distribute100(list.Count, (i, w) => { list[i].WeightPct = w; if (list[i].IsInheritedConfig) list[i].IsLocallyOverridden = true; });
    }

    private async Task RebalanceKpisInObjectiveAsync(Guid objectiveId, Guid _, bool includeAll)
    {
        var list = await _db.KPIs
            .Where(k => k.ObjectiveId == objectiveId)
            .OrderBy(k => k.KpiCode)
            .ToListAsync();
        if (!includeAll && list.Count == 0) return;
        Distribute100(list.Count, (i, w) => { list[i].WeightPct = w; list[i].ModifiedAtUtc = DateTimeOffset.UtcNow; if (list[i].IsInheritedConfig) list[i].IsLocallyOverridden = true; });
    }

    private async Task CloneObjectivesUnderPerspectiveAsync(Guid sourcePerspId, Guid targetPerspId, Guid cycleId)
    {
        var objs = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.PerspectiveId == sourcePerspId)
            .ToListAsync();
        foreach (var o in objs)
        {
            var no = new StrategicObjective
            {
                CycleId = cycleId,
                PerspectiveId = targetPerspId,
                OwnerUnitId = o.OwnerUnitId,
                OwnerEmployeeId = o.OwnerEmployeeId,
                ThemeId = o.ThemeId,
                ObjectiveCode = $"{o.ObjectiveCode}-C",
                TitleEn = o.TitleEn,
                TitleAm = o.TitleAm,
                Description = o.Description,
                WeightPct = o.WeightPct,
                ApprovalStatus = "DRAFT",
                VersionNo = 1,
                SourceObjectiveId = o.ObjectiveId,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _db.StrategicObjectives.Add(no);
            await CloneKpisUnderObjectiveAsync(o.ObjectiveId, no.ObjectiveId, targetPerspId);
        }
    }

    private async Task CloneKpisUnderObjectiveAsync(Guid sourceObjectiveId, Guid targetObjectiveId, Guid? targetPerspectiveId)
    {
        var kpis = await _db.KPIs.AsNoTracking()
            .Where(k => k.ObjectiveId == sourceObjectiveId)
            .ToListAsync();
        foreach (var k in kpis)
            await DuplicateKpiEntityAsync(k, targetObjectiveId, targetPerspectiveId, null, null);
    }

    private async Task<KPI> DuplicateKpiEntityAsync(KPI src, Guid targetObjectiveId, Guid? targetPerspectiveId, string? newCode, string? newName)
    {
        var nk = new KPI
        {
            ObjectiveId = targetObjectiveId,
            PerspectiveId = targetPerspectiveId ?? src.PerspectiveId,
            KpiCode = string.IsNullOrWhiteSpace(newCode) ? $"{src.KpiCode}-C" : newCode.Trim(),
            NameEn = string.IsNullOrWhiteSpace(newName) ? $"{src.NameEn} (Copy)" : newName.Trim(),
            NameAm = src.NameAm,
            Description = src.Description,
            KpiType = src.KpiType,
            Direction = src.Direction,
            AccumulationMethod = src.AccumulationMethod,
            UnitOfMeasure = src.UnitOfMeasure,
            CurrencyCode = src.CurrencyCode,
            BaselineValue = src.BaselineValue,
            AnnualTargetValue = src.AnnualTargetValue,
            IsBaselineRelative = src.IsBaselineRelative,
            WeightPct = src.WeightPct,
            FloorPct = src.FloorPct,
            CapPct = src.CapPct,
            ToleranceInner = src.ToleranceInner,
            ToleranceOuter = src.ToleranceOuter,
            ZeroTargetPenaltyScale = src.ZeroTargetPenaltyScale,
            LateCreditPct = src.LateCreditPct,
            EvidenceRequired = src.EvidenceRequired,
            AllowedFileTypes = src.AllowedFileTypes,
            MinVerificationLevel = src.MinVerificationLevel,
            Status = "ACTIVE",
            MeasurementFrequency = src.MeasurementFrequency,
            TargetStartDateUtc = src.TargetStartDateUtc,
            TargetCompletionDateUtc = src.TargetCompletionDateUtc,
            MeasurementStartDateUtc = src.MeasurementStartDateUtc,
            MeasurementEndDateUtc = src.MeasurementEndDateUtc,
            Category = src.Category,
            IsLeadingIndicator = src.IsLeadingIndicator,
            OwnerUnitId = src.OwnerUnitId,
            OwnerEmployeeId = src.OwnerEmployeeId,
            SourceKpiId = src.KpiId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.KPIs.Add(nk);

        var formulas = await _db.KPIFormulaVersions.AsNoTracking()
            .Where(f => f.KpiId == src.KpiId)
            .OrderByDescending(f => f.VersionNo)
            .Take(1)
            .ToListAsync();
        foreach (var f in formulas)
        {
            var nf = new KPIFormulaVersion
            {
                KpiId = nk.KpiId,
                VersionNo = 1,
                ExpressionAst = f.ExpressionAst,
                ExpressionText = f.ExpressionText,
                Direction = f.Direction,
                AccumulationMethod = f.AccumulationMethod,
                FloorPct = f.FloorPct,
                CapPct = f.CapPct,
                ToleranceInner = f.ToleranceInner,
                ToleranceOuter = f.ToleranceOuter,
                ZeroTargetPenaltyScale = f.ZeroTargetPenaltyScale,
                LateCreditPct = f.LateCreditPct,
                ApprovedBy = _user.UserId,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _db.KPIFormulaVersions.Add(nf);
            nk.CurrentFormulaVersionId = nf.FormulaVersionId;
        }

        var milestones = await _db.KPIMilestones.AsNoTracking()
            .Where(m => m.KpiId == src.KpiId)
            .ToListAsync();
        foreach (var m in milestones)
        {
            _db.KPIMilestones.Add(new KPIMilestone
            {
                KpiId = nk.KpiId,
                TitleEn = m.TitleEn,
                TitleAm = m.TitleAm,
                WeightPct = m.WeightPct,
                DueDateUtc = m.DueDateUtc,
                CompletionFactorPct = 0m
            });
        }
        return nk;
    }
}
