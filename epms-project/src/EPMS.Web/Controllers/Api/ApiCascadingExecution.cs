using System.Security.Cryptography;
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

/// <summary>API §18.3 Cascading + §18.4 Execution (incl. evidence custody, Spec §11/§12).</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiCascadingExecutionController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly IFileStorage _storage;
    private readonly IScoringEngine _engine;
    private readonly ICurrentUser _user;

    private readonly SettingsResolver _settings;
    private readonly CascadingGovernanceService _cascadingGov;
    private readonly ExecutionGovernanceService _execGov;

    public ApiCascadingExecutionController(EpmsDbContext db, IAuditService audit, IFileStorage storage, IScoringEngine engine, ICurrentUser user, SettingsResolver settings, CascadingGovernanceService cascadingGov, ExecutionGovernanceService execGov)
    { _db = db; _audit = audit; _storage = storage; _engine = engine; _user = user; _settings = settings; _cascadingGov = cascadingGov; _execGov = execGov; }

    // ---- v2.0 scoping helpers ----
    private bool Exempt => DataAccessRules.IsScopeExempt(_user.Roles);

    private async Task<string?> CallerPrefixAsync()
    {
        if (!string.IsNullOrWhiteSpace(_user.OrgPathPrefix)) return _user.OrgPathPrefix;
        if (_user.EmployeeId is Guid empId)
        {
            var puid = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == empId).Select(e => e.PrimaryUnitId).FirstOrDefaultAsync();
            if (puid is Guid u)
                return await _db.OrganizationalUnits.AsNoTracking().Where(x => x.UnitId == u).Select(x => x.HierarchyPathText).FirstOrDefaultAsync();
        }
        return null;
    }

    private async Task<List<Guid>> SubtreeUnitIdsAsync()
    {
        string? prefix = await CallerPrefixAsync();
        if (string.IsNullOrWhiteSpace(prefix)) return new List<Guid>();
        return await _db.OrganizationalUnits.AsNoTracking().Where(u => u.HierarchyPathText.StartsWith(prefix!)).Select(u => u.UnitId).ToListAsync();
    }

    private async Task<bool> CanWriteSubjectAsync(string subjectType, Guid subjectId)
    {
        if (Exempt) return true;
        if (string.Equals(subjectType, ScoringCodes.SubjectUnit, StringComparison.OrdinalIgnoreCase))
        {
            var ids = await SubtreeUnitIdsAsync();
            return ids.Contains(subjectId);
        }
        if (_user.EmployeeId is Guid self && self == subjectId) return true;
        bool isSupervisor = await _db.EmployeeAssignments.AsNoTracking()
            .AnyAsync(a => a.EmployeeId == subjectId && a.SupervisorId == _user.EmployeeId);
        if (isSupervisor) return true;
        string? prefix = await CallerPrefixAsync();
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        var empUnitPath = await (from e in _db.Employees.AsNoTracking()
                                 join u in _db.OrganizationalUnits.AsNoTracking() on e.PrimaryUnitId equals u.UnitId
                                 where e.EmployeeId == subjectId
                                 select u.HierarchyPathText).FirstOrDefaultAsync();
        return empUnitPath is not null && empUnitPath.StartsWith(prefix!);
    }

    private IActionResult ScopeForbidden() => StatusCode(StatusCodes.Status403Forbidden, new { error = "This subject is outside your data scope." });

    // ---- Cascading (§18.3) ----
    [HttpGet("cascading/tree")]
    public async Task<IActionResult> CascadeTree(Guid cycleId, Guid? rootObjectiveId, Guid? perspectiveId = null)
    {
        var perspNames = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycleId)
            .ToDictionaryAsync(p => p.PerspectiveId, p => new { p.PerspectiveCode, p.NameEn });
        var objPersp = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycleId)
            .ToDictionaryAsync(o => o.ObjectiveId, o => new { o.PerspectiveId, o.ObjectiveCode, o.TitleEn });
        var q = _db.ObjectiveCascadingLinks.AsNoTracking().Where(l => l.CycleId == cycleId);
        if (perspectiveId is Guid pid && pid != Guid.Empty)
            q = q.Where(l => l.PerspectiveId == pid);
        var raw = await q.ToListAsync();
        var links = raw.Select(l =>
        {
            objPersp.TryGetValue(l.ParentObjectiveId, out var po);
            objPersp.TryGetValue(l.ChildObjectiveId, out var co);
            var resolvedPid = l.PerspectiveId ?? po?.PerspectiveId;
            var pInfo = resolvedPid is Guid rp && perspNames.TryGetValue(rp, out var pn) ? pn : null;
            return new
            {
                l.LinkId, l.CycleId,
                perspectiveId = resolvedPid,
                perspectiveCode = pInfo?.PerspectiveCode,
                perspectiveName = pInfo?.NameEn,
                l.ParentObjectiveId,
                parentObjectiveCode = po?.ObjectiveCode,
                parentObjectiveTitle = po?.TitleEn,
                l.ChildObjectiveId,
                childObjectiveCode = co?.ObjectiveCode,
                childObjectiveTitle = co?.TitleEn,
                l.ParentKpiId, l.ChildKpiId,
                l.CascadeMode, l.ContributionWeightPct,
                l.AllocatedTargetValue, l.AllocationSharePct,
                l.ApprovalStatus, l.EffectiveFrom, l.SourceResultId
            };
        }).ToList();
        return Ok(new { cycleId, rootObjectiveId, perspectiveId, links });
    }

    public sealed class AllocateRequest
    {
        public Guid CycleId { get; set; } public Guid ParentObjectiveId { get; set; } public Guid? ParentKpiId { get; set; }
        public Guid? PerspectiveId { get; set; }
        public string CascadeMode { get; set; } = "ALLOCATED_VOLUME";
        public List<ChildAllocation> Children { get; set; } = new();
        public sealed class ChildAllocation { public Guid ChildObjectiveId { get; set; } public Guid? ChildKpiId { get; set; } public decimal ContributionWeightPct { get; set; } public decimal AllocatedTargetValue { get; set; } public decimal AllocationSharePct { get; set; } public Guid? SourceResultId { get; set; } }
    }

    [HttpPost("cascading/allocate")]
    [Authorize(Policy = EpmsPolicies.CascadingAllocate)]
    public async Task<IActionResult> Allocate(AllocateRequest req)
    {
        if (req.CycleId == Guid.Empty)
            return BadRequest(new { error = "ERR_CYCLE_REQUIRED", details = "Select a Planning Cycle before allocating targets." });

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.CycleId);
        if (cycle is null)
            return NotFound(new { error = "ERR_CYCLE_NOT_FOUND", details = "Selected Planning Cycle does not exist." });
        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot allocate cascading targets inside a CLOSED planning cycle." });

        // Enforce Balanced Scorecard Perspective & Cycle preservation across parent objective, child objectives, and KPIs
        var parentObj = await _db.StrategicObjectives.AsNoTracking()
            .FirstOrDefaultAsync(o => o.ObjectiveId == req.ParentObjectiveId);
        if (parentObj is null)
            return BadRequest(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "Parent Strategic Objective does not exist." });
        if (parentObj.CycleId != req.CycleId)
            return BadRequest(new { error = "ERR_CROSS_CYCLE_LINK", details = $"Parent Objective '{parentObj.ObjectiveCode}' does not belong to the selected Planning Cycle." });

        var targetPerspId = parentObj.PerspectiveId;
        var persp = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == targetPerspId);
        var perspLabel = persp?.NameEn ?? "the same perspective";

        if (req.PerspectiveId is Guid reqPid && reqPid != Guid.Empty && reqPid != targetPerspId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = $"Selected Parent Objective belongs to '{perspLabel}', which does not match the chosen perspective." });

        decimal? parentAnnualTarget = null;
        if (req.ParentKpiId is Guid parentKpiCheck)
        {
            var pk = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == parentKpiCheck);
            if (pk is null)
                return BadRequest(new { error = "ERR_KPI_NOT_FOUND", details = "Selected Parent KPI does not exist." });
            if (pk.PerspectiveId is Guid pkp && pkp != targetPerspId)
                return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = $"Parent KPI '{pk.KpiCode}' does not belong to '{perspLabel}'." });
            parentAnnualTarget = pk.AnnualTargetValue;
        }

        var childObjIds = req.Children.Select(c => c.ChildObjectiveId).Where(id => id != Guid.Empty).Distinct().ToList();
        var childObjs = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => childObjIds.Contains(o.ObjectiveId)).ToDictionaryAsync(o => o.ObjectiveId);
        var childKpiIds = req.Children.Where(c => c.ChildKpiId.HasValue).Select(c => c.ChildKpiId!.Value).Distinct().ToList();
        var childKpis = childKpiIds.Count > 0
            ? await _db.KPIs.AsNoTracking().Where(k => childKpiIds.Contains(k.KpiId)).ToDictionaryAsync(k => k.KpiId)
            : new Dictionary<Guid, KPI>();

        foreach (var c in req.Children)
        {
            if (!childObjs.TryGetValue(c.ChildObjectiveId, out var co))
                return BadRequest(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "One or more selected Child Objectives do not exist." });
            if (co.CycleId != req.CycleId)
                return BadRequest(new { error = "ERR_CROSS_CYCLE_LINK", details = $"Cross-cycle cascade blocked: Child Objective '{co.ObjectiveCode}' belongs to a different Planning Cycle." });
            if (co.PerspectiveId != targetPerspId)
                return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = $"Cross-perspective cascade blocked: Child Objective '{co.ObjectiveCode}' does not belong to '{perspLabel}'. Both parent and child must share the same Balanced Scorecard Perspective." });
            if (c.ChildKpiId is Guid ckid)
            {
                if (!childKpis.TryGetValue(ckid, out var ck))
                    return BadRequest(new { error = "ERR_KPI_NOT_FOUND", details = "Selected Child KPI does not exist." });
                if (ck.PerspectiveId is Guid ckp && ckp != targetPerspId)
                    return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = $"Cross-perspective cascade blocked: Child KPI '{ck.KpiCode}' does not belong to '{perspLabel}'." });
            }
        }

        // Phase 3 unified validation: mode, non-negative bounds, share overflow, target reconciliation, duplicate & cycle safety.
        var existingEdges = await _db.ObjectiveCascadingLinks.AsNoTracking().Where(l => l.CycleId == req.CycleId)
            .Select(l => new { l.ParentObjectiveId, l.ChildObjectiveId }).ToListAsync();
        var edgeList = existingEdges.Select(e => (e.ParentObjectiveId, e.ChildObjectiveId)).ToList();

        var validationErrors = CascadeGovernanceValidator.ValidateBatchAllocation(
            req.ParentObjectiveId,
            req.CascadeMode,
            parentAnnualTarget,
            req.Children.Select(c => new CascadeGovernanceValidator.AllocationRowInput(
                c.ChildObjectiveId,
                c.ChildKpiId,
                c.ContributionWeightPct,
                c.AllocatedTargetValue,
                c.AllocationSharePct > 0m ? c.AllocationSharePct : (decimal?)null)).ToList(),
            edgeList);
        if (validationErrors.Count > 0)
            return BadRequest(new { error = "ERR_ALLOCATION_VALIDATION", details = string.Join(" ", validationErrors), errors = validationErrors });

        var now = DateTimeOffset.UtcNow;
        var created = new List<ObjectiveCascadingLink>();
        foreach (var c in req.Children)
        {
            var link = new ObjectiveCascadingLink
            {
                CycleId = req.CycleId, PerspectiveId = targetPerspId,
                ParentObjectiveId = req.ParentObjectiveId, ChildObjectiveId = c.ChildObjectiveId,
                ParentKpiId = req.ParentKpiId, ChildKpiId = c.ChildKpiId, CascadeMode = req.CascadeMode,
                ContributionWeightPct = c.ContributionWeightPct, AllocatedTargetValue = c.AllocatedTargetValue,
                AllocationSharePct = c.AllocationSharePct, SourceResultId = c.SourceResultId, ApprovalStatus = "DRAFT",
                EffectiveFrom = DateTime.Today,
                ModifiedAtUtc = now
            };
            _db.ObjectiveCascadingLinks.Add(link);
            created.Add(link);
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("ObjectiveCascadingLink", req.ParentObjectiveId, "ALLOCATED", _user.UserId, null, $"{created.Count} children ({perspLabel})", null);
        return Ok(created);
    }

    [HttpGet("cascading/reconciliation")]
    public async Task<IActionResult> Reconciliation(Guid cycleId)
    {
        var links = await _db.ObjectiveCascadingLinks.AsNoTracking()
            .Where(l => l.CycleId == cycleId)
            .ToListAsync();
        var kpiIds = links.Where(l => l.ParentKpiId.HasValue).Select(l => l.ParentKpiId!.Value).Distinct().ToList();
        var parentTargets = kpiIds.Count == 0
            ? new Dictionary<Guid, decimal?>()
            : await _db.KPIs.AsNoTracking()
                .Where(k => kpiIds.Contains(k.KpiId))
                .ToDictionaryAsync(k => k.KpiId, k => k.AnnualTargetValue);

        var snapshots = links.Select(l => new CascadeGovernanceValidator.LinkSnapshot(
            l.LinkId, l.CycleId, l.ParentObjectiveId, l.ChildObjectiveId,
            l.ParentKpiId, l.ChildKpiId, l.CascadeMode,
            l.ContributionWeightPct, l.AllocatedTargetValue, l.AllocationSharePct,
            l.ApprovalStatus)).ToList();

        var groups = CascadeGovernanceValidator.EvaluateReconciliation(snapshots, parentTargets);
        var parents = groups.Select(g => new
        {
            parentObjectiveId = g.ParentObjectiveId,
            parentKpiId = g.ParentKpiId,
            groupLevel = g.GroupLevel,
            cascadeMode = g.CascadeMode,
            parentAnnualTargetValue = g.ParentAnnualTargetValue,
            children = g.CommittedChildrenCount,
            draftCount = g.DraftChildrenCount,
            rejectedCount = g.RejectedChildrenCount,
            shareSum = g.CommittedShareSumPct,
            shareVariance = g.ShareVariancePct,
            targetSum = g.CommittedTargetSum,
            targetVariance = g.TargetVariance,
            weightSum = g.CommittedWeightSumPct,
            status = g.Status
        }).ToList();
        return Ok(parents);
    }

    private bool IsApproverRole =>
        _user.Roles.Any(r => r is "SystemAdmin" or "PlanningDirector" or "DirectorGeneral" or "DeputyDG" or "Director" or "BranchManager");

    private bool IsDraftAuthorRole =>
        _user.Roles.Any(r => r is "SystemAdmin" or "PlanningDirector" or "DirectorGeneral" or "DeputyDG" or "BranchManager" or "Director" or "DepartmentHead" or "TeamLeader" or "Manager");

    private async Task<bool> CanAccessObjectiveUnitAsync(Guid? objectiveId)
    {
        if (Exempt) return true;
        if (objectiveId is not Guid oid || oid == Guid.Empty) return IsDraftAuthorRole;
        var ownerUnitId = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.ObjectiveId == oid)
            .Select(o => (Guid?)o.OwnerUnitId)
            .FirstOrDefaultAsync();
        if (ownerUnitId is not Guid uid || uid == Guid.Empty) return IsDraftAuthorRole;
        var subtree = await SubtreeUnitIdsAsync();
        return subtree.Contains(uid);
    }

    public sealed class DraftSaveRequest
    {
        public Guid CycleId { get; set; }
        public Guid? PerspectiveId { get; set; }
        public Guid? ParentObjectiveId { get; set; }
        public Guid? ChildObjectiveId { get; set; }
        public Guid? ParentKpiId { get; set; }
        public Guid? ChildKpiId { get; set; }
        public string CascadeMode { get; set; } = "ALLOCATED_VOLUME";
        public decimal? ContributionWeightPct { get; set; }
        public decimal? AllocatedTargetValue { get; set; }
        public decimal? AllocationSharePct { get; set; }
    }

    /// <summary>
    /// Unified Drafts listing across ObjectiveCascadingLinks, StrategicObjectives, KPIs, and CascadeSessions.
    /// Excludes other users' out-of-scope drafts; returns readiness guidance (missingFields) for each item.
    /// </summary>
    [HttpGet("cascading/drafts")]
    public async Task<IActionResult> ListDrafts(Guid? cycleId = null, string? status = null, string? entityType = null, string? search = null)
    {
        if (!Exempt && !_user.Roles.Any(r => r is "SystemAdmin" or "PlanningDirector" or "DirectorGeneral" or "DeputyDG" or "BranchManager" or "Director" or "DepartmentHead" or "TeamLeader" or "Manager" or "Auditor"))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "You do not have permission to view planning drafts." });

        var subtree = Exempt ? new List<Guid>() : await SubtreeUnitIdsAsync();
        var activeStatuses = new[] { "DRAFT", "SUBMITTED", "UNDER_REVIEW", "RETURNED", "REJECTED" };
        var objQuery = _db.StrategicObjectives.AsNoTracking().AsQueryable();
        if (cycleId is Guid cid && cid != Guid.Empty) objQuery = objQuery.Where(o => o.CycleId == cid);
        var objList = await objQuery.ToListAsync();
        var objMap = objList.ToDictionary(o => o.ObjectiveId);

        var perspMap = await _db.Perspectives.AsNoTracking()
            .ToDictionaryAsync(p => p.PerspectiveId, p => p.NameEn);
        var unitMap = await _db.OrganizationalUnits.AsNoTracking()
            .ToDictionaryAsync(u => u.UnitId, u => u.NameEn);

        var items = new List<object>();

        // 1. Cascading Links
        if (string.IsNullOrWhiteSpace(entityType) || entityType.Equals("ALL", StringComparison.OrdinalIgnoreCase) || entityType.Equals("CASCADE_LINK", StringComparison.OrdinalIgnoreCase))
        {
            var lq = _db.ObjectiveCascadingLinks.AsNoTracking()
                .Where(l => activeStatuses.Contains(l.ApprovalStatus));
            if (cycleId is Guid lcid && lcid != Guid.Empty) lq = lq.Where(l => l.CycleId == lcid);
            var links = await lq.ToListAsync();
            foreach (var l in links)
            {
                if (_user.Roles.Contains("Auditor") && !Exempt && l.ApprovalStatus == "DRAFT") continue;
                objMap.TryGetValue(l.ParentObjectiveId, out var po);
                objMap.TryGetValue(l.ChildObjectiveId, out var co);
                if (!Exempt)
                {
                    bool inScope = (po != null && subtree.Contains(po.OwnerUnitId)) || (co != null && subtree.Contains(co.OwnerUnitId));
                    if (!inScope) continue;
                }
                var missing = new List<string>();
                if (l.ParentObjectiveId == Guid.Empty) missing.Add("Parent Objective");
                if (l.ChildObjectiveId == Guid.Empty) missing.Add("Child Objective");
                if (l.PerspectiveId is null || l.PerspectiveId == Guid.Empty) missing.Add("BSC Perspective");
                if (l.ContributionWeightPct <= 0) missing.Add("Contribution Weight %");
                if (string.Equals(l.CascadeMode, ScoringCodes.CascadeAllocatedVolume, StringComparison.OrdinalIgnoreCase) && (l.AllocatedTargetValue is null || l.AllocatedTargetValue <= 0))
                    missing.Add("Allocated Target Value");
                string perspName = l.PerspectiveId is Guid pid && perspMap.TryGetValue(pid, out var pn) ? pn : (po != null && perspMap.TryGetValue(po.PerspectiveId, out var ppn) ? ppn : "Unassigned");
                string unitName = co != null && unitMap.TryGetValue(co.OwnerUnitId, out var cun) ? cun : (po != null && unitMap.TryGetValue(po.OwnerUnitId, out var pun) ? pun : "Unassigned");
                items.Add(new
                {
                    id = l.LinkId,
                    entityType = "CASCADE_LINK",
                    code = $"CL-{(po?.ObjectiveCode ?? "PARENT")}-{(co?.ObjectiveCode ?? "TBD")}",
                    title = $"{po?.TitleEn ?? "Pending Parent"} → {co?.TitleEn ?? "Pending Child"}",
                    cycleId = l.CycleId,
                    perspectiveId = l.PerspectiveId,
                    perspectiveName = perspName,
                    parentObjectiveId = l.ParentObjectiveId,
                    childObjectiveId = l.ChildObjectiveId,
                    parentKpiId = l.ParentKpiId,
                    childKpiId = l.ChildKpiId,
                    cascadeMode = l.CascadeMode,
                    weightPct = l.ContributionWeightPct,
                    targetValue = l.AllocatedTargetValue,
                    sharePct = l.AllocationSharePct,
                    ownerUnit = unitName,
                    status = l.ApprovalStatus,
                    missingFields = missing,
                    isReadyToSubmit = missing.Count == 0,
                    canEdit = IsDraftAuthorRole && (l.ApprovalStatus == "DRAFT" || l.ApprovalStatus == "RETURNED"),
                    canDelete = IsDraftAuthorRole && (l.ApprovalStatus == "DRAFT" || l.ApprovalStatus == "RETURNED" || l.ApprovalStatus == "REJECTED"),
                    canApprove = IsApproverRole,
                    returnedReason = l.ReturnedReason,
                    submittedBy = l.SubmittedBy,
                    approvedBy = l.ApprovedBy,
                    updatedAt = l.ModifiedAtUtc ?? (DateTimeOffset)l.EffectiveFrom
                });
            }
        }

        // 2. Strategic Objectives in Draft / Review / Returned / Rejected
        if (string.IsNullOrWhiteSpace(entityType) || entityType.Equals("ALL", StringComparison.OrdinalIgnoreCase) || entityType.Equals("OBJECTIVE", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var o in objList.Where(x => activeStatuses.Contains(x.ApprovalStatus)))
            {
                if (_user.Roles.Contains("Auditor") && !Exempt && o.ApprovalStatus == "DRAFT") continue;
                if (!Exempt && !subtree.Contains(o.OwnerUnitId)) continue;
                var missing = new List<string>();
                if (string.IsNullOrWhiteSpace(o.ObjectiveCode)) missing.Add("Objective Code");
                if (string.IsNullOrWhiteSpace(o.TitleEn)) missing.Add("Title");
                if (o.PerspectiveId == Guid.Empty) missing.Add("BSC Perspective");
                if (o.WeightPct <= 0) missing.Add("Weight %");
                items.Add(new
                {
                    id = o.ObjectiveId,
                    entityType = "OBJECTIVE",
                    code = o.ObjectiveCode,
                    title = o.TitleEn,
                    cycleId = o.CycleId,
                    perspectiveId = (Guid?)o.PerspectiveId,
                    perspectiveName = perspMap.TryGetValue(o.PerspectiveId, out var opn) ? opn : "Unassigned",
                    weightPct = o.WeightPct,
                    targetValue = (decimal?)null,
                    ownerUnit = unitMap.TryGetValue(o.OwnerUnitId, out var oun) ? oun : "Unassigned",
                    status = o.ApprovalStatus,
                    missingFields = missing,
                    isReadyToSubmit = missing.Count == 0,
                    canEdit = IsDraftAuthorRole && (o.ApprovalStatus == "DRAFT" || o.ApprovalStatus == "RETURNED"),
                    canDelete = IsDraftAuthorRole && (o.ApprovalStatus == "DRAFT" || o.ApprovalStatus == "RETURNED" || o.ApprovalStatus == "REJECTED"),
                    canApprove = IsApproverRole,
                    updatedAt = o.CreatedAtUtc ?? DateTimeOffset.UtcNow
                });
            }
        }

        // 3. KPIs in Draft / Review / Returned / Rejected
        if (string.IsNullOrWhiteSpace(entityType) || entityType.Equals("ALL", StringComparison.OrdinalIgnoreCase) || entityType.Equals("KPI", StringComparison.OrdinalIgnoreCase))
        {
            var kpis = await _db.KPIs.AsNoTracking()
                .Where(k => activeStatuses.Contains(k.Status))
                .ToListAsync();
            foreach (var k in kpis)
            {
                objMap.TryGetValue(k.ObjectiveId, out var po);
                if (cycleId is Guid kcid && kcid != Guid.Empty && po != null && po.CycleId != kcid) continue;
                if (_user.Roles.Contains("Auditor") && !Exempt && k.Status == "DRAFT") continue;
                Guid? ownerUnit = k.OwnerUnitId ?? po?.OwnerUnitId;
                if (!Exempt && (ownerUnit is null || !subtree.Contains(ownerUnit.Value))) continue;
                var missing = new List<string>();
                if (string.IsNullOrWhiteSpace(k.KpiCode)) missing.Add("KPI Code");
                if (string.IsNullOrWhiteSpace(k.NameEn)) missing.Add("KPI Name");
                if (k.PerspectiveId is null || k.PerspectiveId == Guid.Empty) missing.Add("BSC Perspective");
                if (k.WeightPct <= 0) missing.Add("Weight %");
                if (k.AnnualTargetValue is null) missing.Add("Annual Target");
                items.Add(new
                {
                    id = k.KpiId,
                    entityType = "KPI",
                    code = k.KpiCode,
                    title = k.NameEn,
                    cycleId = po?.CycleId,
                    perspectiveId = k.PerspectiveId,
                    perspectiveName = k.PerspectiveId is Guid kpid && perspMap.TryGetValue(kpid, out var kpn) ? kpn : "Unassigned",
                    weightPct = k.WeightPct,
                    targetValue = k.AnnualTargetValue,
                    ownerUnit = ownerUnit is Guid ou && unitMap.TryGetValue(ou, out var kun) ? kun : "Unassigned",
                    status = k.Status,
                    missingFields = missing,
                    isReadyToSubmit = missing.Count == 0,
                    canEdit = IsDraftAuthorRole && (k.Status == "DRAFT" || k.Status == "RETURNED"),
                    canDelete = IsDraftAuthorRole && (k.Status == "DRAFT" || k.Status == "RETURNED" || k.Status == "REJECTED"),
                    canApprove = IsApproverRole,
                    updatedAt = k.ModifiedAtUtc ?? k.CreatedAtUtc ?? DateTimeOffset.UtcNow
                });
            }
        }

        // 4. Cascade Sessions in Draft
        if (string.IsNullOrWhiteSpace(entityType) || entityType.Equals("ALL", StringComparison.OrdinalIgnoreCase) || entityType.Equals("CASCADE_SESSION", StringComparison.OrdinalIgnoreCase))
        {
            var sq = _db.CascadeSessions.AsNoTracking().Where(s => activeStatuses.Contains(s.Status));
            if (cycleId is Guid scid && scid != Guid.Empty) sq = sq.Where(s => s.CycleId == scid);
            foreach (var s in await sq.ToListAsync())
            {
                if (_user.Roles.Contains("Auditor") && !Exempt && s.Status == "DRAFT") continue;
                var missing = new List<string>();
                if (string.IsNullOrWhiteSpace(s.Title)) missing.Add("Session Title");
                items.Add(new
                {
                    id = s.SessionId,
                    entityType = "CASCADE_SESSION",
                    code = s.SessionCode,
                    title = s.Title,
                    cycleId = s.CycleId,
                    perspectiveName = "Multi-Perspective",
                    weightPct = (decimal?)null,
                    targetValue = (decimal?)null,
                    ownerUnit = s.InitiatedBy ?? "Planning",
                    status = s.Status,
                    missingFields = missing,
                    isReadyToSubmit = missing.Count == 0,
                    canEdit = IsDraftAuthorRole && (s.Status == "DRAFT" || s.Status == "RETURNED"),
                    canDelete = IsDraftAuthorRole && s.Status == "DRAFT",
                    canApprove = IsApproverRole,
                    updatedAt = s.CreatedAtUtc
                });
            }
        }

        IEnumerable<object> filtered = items;
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(x => string.Equals((string?)x.GetType().GetProperty("status")?.GetValue(x), status, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string qText = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(x =>
            {
                var c = ((string?)x.GetType().GetProperty("code")?.GetValue(x) ?? "").ToLowerInvariant();
                var t = ((string?)x.GetType().GetProperty("title")?.GetValue(x) ?? "").ToLowerInvariant();
                var u = ((string?)x.GetType().GetProperty("ownerUnit")?.GetValue(x) ?? "").ToLowerInvariant();
                return c.Contains(qText) || t.Contains(qText) || u.Contains(qText);
            });
        }

        var result = filtered.ToList();
        return Ok(new { items = result, total = result.Count });
    }

    /// <summary>
    /// Save as Draft endpoint: allows partial cascading target / link records without triggering
    /// target-sum reconciliation, notifications, or approval workflows.
    /// </summary>
    [HttpPost("cascading/drafts")]
    public async Task<IActionResult> SaveCascadeDraft(DraftSaveRequest req)
    {
        if (!IsDraftAuthorRole)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Your role cannot create cascading drafts." });
        if (req.CycleId == Guid.Empty)
            return BadRequest(new { error = "ERR_CYCLE_REQUIRED", details = "Select a Planning Cycle to save a draft." });
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.CycleId);
        if (cycle is null)
            return NotFound(new { error = "ERR_CYCLE_NOT_FOUND", details = "Selected Planning Cycle does not exist." });
        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot save cascading drafts inside a CLOSED planning cycle." });
        if (!await CanAccessObjectiveUnitAsync(req.ParentObjectiveId))
            return ScopeForbidden();
        if (req.ParentObjectiveId is not Guid pid || pid == Guid.Empty || req.ChildObjectiveId is not Guid cid || cid == Guid.Empty)
            return BadRequest(new { error = "ERR_OBJECTIVES_REQUIRED", details = "Select both a Parent Objective and a Child Objective to save a cascading draft link (required by database foreign keys)." });

        var po = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == pid);
        var co = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == cid);
        if (po is null || co is null)
            return NotFound(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "Selected Parent or Child objective does not exist." });
        if (cid == pid)
            return BadRequest(new { error = "ERR_CASCADE_SELF_LINK", details = "An objective cannot cascade to itself." });
        if (po.CycleId != req.CycleId || co.CycleId != req.CycleId)
            return BadRequest(new { error = "ERR_CROSS_CYCLE_LINK", details = "Parent and Child objectives must belong to the selected Planning Cycle." });
        if (co.PerspectiveId != po.PerspectiveId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = "Parent and Child objectives must share the same BSC Perspective." });
        if (req.ContributionWeightPct is < 0m or > 100m)
            return BadRequest(new { error = "ERR_WEIGHT_RANGE", details = "Contribution Weight % must be between 0 and 100." });
        if (req.AllocationSharePct is < 0m or > 100m)
            return BadRequest(new { error = "ERR_SHARE_RANGE", details = "Allocation Share % must be between 0 and 100." });
        if (req.AllocatedTargetValue is < 0m)
            return BadRequest(new { error = "ERR_TARGET_NEGATIVE", details = "Allocated Target Value cannot be negative." });

        var draft = new ObjectiveCascadingLink
        {
            CycleId = req.CycleId,
            PerspectiveId = po.PerspectiveId,
            ParentObjectiveId = pid,
            ChildObjectiveId = cid,
            ParentKpiId = req.ParentKpiId,
            ChildKpiId = req.ChildKpiId,
            CascadeMode = string.IsNullOrWhiteSpace(req.CascadeMode) ? ScoringCodes.CascadeAllocatedVolume : req.CascadeMode.Trim().ToUpperInvariant(),
            ContributionWeightPct = req.ContributionWeightPct ?? 0m,
            AllocatedTargetValue = req.AllocatedTargetValue,
            AllocationSharePct = req.AllocationSharePct,
            ApprovalStatus = "DRAFT",
            EffectiveFrom = DateTime.Today,
            ModifiedAtUtc = DateTimeOffset.UtcNow
        };
        _db.ObjectiveCascadingLinks.Add(draft);
        await _db.SaveChangesAsync();
        // Audit only — intentionally DO NOT create notifications or workflow instances on Save as Draft.
        await _audit.AppendAsync("ObjectiveCascadingLink", draft.LinkId, "DRAFT_SAVED", _user.UserId, null, "DRAFT", null);
        return Created($"/api/v1/cascading/links/{draft.LinkId}", draft);
    }

    /// <summary>Continue editing a saved DRAFT or RETURNED cascading link.</summary>
    [HttpPut("cascading/links/{linkId:guid}")]
    public async Task<IActionResult> UpdateCascadeDraft(Guid linkId, DraftSaveRequest req)
    {
        if (!IsDraftAuthorRole)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Your role cannot edit cascading drafts." });
        var link = await _db.ObjectiveCascadingLinks.FirstOrDefaultAsync(l => l.LinkId == linkId);
        if (link is null) return NotFound();
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == link.CycleId);
        if (cycle != null && string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot edit cascading links in a CLOSED planning cycle." });
        if (link.ApprovalStatus is not ("DRAFT" or "RETURNED"))
            return Conflict(new { error = "ERR_DRAFT_LOCKED", details = $"Cannot edit a cascading link in status {link.ApprovalStatus}. Only DRAFT or RETURNED items may be edited." });
        if (!await CanAccessObjectiveUnitAsync(link.ParentObjectiveId))
            return ScopeForbidden();

        if (req.ParentObjectiveId.HasValue && req.ParentObjectiveId.Value != Guid.Empty) link.ParentObjectiveId = req.ParentObjectiveId.Value;
        if (req.ChildObjectiveId.HasValue && req.ChildObjectiveId.Value != Guid.Empty) link.ChildObjectiveId = req.ChildObjectiveId.Value;
        if (req.PerspectiveId.HasValue) link.PerspectiveId = req.PerspectiveId.Value;
        if (req.ParentKpiId.HasValue) link.ParentKpiId = req.ParentKpiId;
        if (req.ChildKpiId.HasValue) link.ChildKpiId = req.ChildKpiId;
        if (!string.IsNullOrWhiteSpace(req.CascadeMode)) link.CascadeMode = req.CascadeMode.Trim().ToUpperInvariant();
        if (req.ContributionWeightPct.HasValue) link.ContributionWeightPct = req.ContributionWeightPct.Value;
        if (req.AllocatedTargetValue.HasValue) link.AllocatedTargetValue = req.AllocatedTargetValue.Value;
        if (req.AllocationSharePct.HasValue) link.AllocationSharePct = req.AllocationSharePct.Value;

        if (link.ParentObjectiveId == link.ChildObjectiveId)
            return BadRequest(new { error = "ERR_CASCADE_SELF_LINK", details = "An objective cannot cascade to itself." });
        if (link.ContributionWeightPct is < 0m or > 100m)
            return BadRequest(new { error = "ERR_WEIGHT_RANGE", details = "Contribution Weight % must be between 0 and 100." });
        if (link.AllocationSharePct is < 0m or > 100m)
            return BadRequest(new { error = "ERR_SHARE_RANGE", details = "Allocation Share % must be between 0 and 100." });
        if (link.AllocatedTargetValue is < 0m)
            return BadRequest(new { error = "ERR_TARGET_NEGATIVE", details = "Allocated Target Value cannot be negative." });

        var po = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == link.ParentObjectiveId);
        var co = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == link.ChildObjectiveId);
        if (po is null || co is null)
            return NotFound(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "Selected Parent or Child objective does not exist." });
        if (po.CycleId != link.CycleId || co.CycleId != link.CycleId)
            return BadRequest(new { error = "ERR_CROSS_CYCLE_LINK", details = "Parent and Child objectives must belong to the link's Planning Cycle." });
        if (po.PerspectiveId != co.PerspectiveId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = "Parent and Child objectives must share the same BSC Perspective." });
        link.PerspectiveId = po.PerspectiveId;
        link.ModifiedAtUtc = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();
        await _audit.AppendAsync("ObjectiveCascadingLink", link.LinkId, "DRAFT_UPDATED", _user.UserId, null, link.ApprovalStatus, null);
        return Ok(link);
    }

    /// <summary>Delete an unsubmitted DRAFT, RETURNED, or REJECTED cascading link.</summary>
    [HttpDelete("cascading/links/{linkId:guid}")]
    public async Task<IActionResult> DeleteCascadeDraft(Guid linkId)
    {
        if (!IsDraftAuthorRole)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Your role cannot delete cascading drafts." });
        var link = await _db.ObjectiveCascadingLinks.FirstOrDefaultAsync(l => l.LinkId == linkId);
        if (link is null) return NotFound();
        if (link.ApprovalStatus is not ("DRAFT" or "RETURNED" or "REJECTED"))
            return Conflict(new { error = "ERR_DRAFT_LOCKED", details = $"Cannot delete a cascading link in status {link.ApprovalStatus}." });
        if (!await CanAccessObjectiveUnitAsync(link.ParentObjectiveId))
            return ScopeForbidden();

        _db.ObjectiveCascadingLinks.Remove(link);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("ObjectiveCascadingLink", linkId, "DRAFT_DELETED", _user.UserId, null, "DELETED", null);
        return NoContent();
    }

    public sealed class TransitionRequest { public string Action { get; set; } = ""; public string? Comment { get; set; } }

    [HttpPost("cascading/links/{linkId:guid}/transition")]
    public async Task<IActionResult> LinkTransition(Guid linkId, TransitionRequest req)
    {
        var linkCheck = await _db.ObjectiveCascadingLinks.AsNoTracking().FirstOrDefaultAsync(l => l.LinkId == linkId);
        if (linkCheck is null) return NotFound();

        string act = (req.Action ?? "").Trim().ToUpperInvariant();
        if (act == "SUBMIT" && !await CanAccessObjectiveUnitAsync(linkCheck.ParentObjectiveId))
            return ScopeForbidden();

        bool isSysAdmin = _user.Roles.Contains("SystemAdmin");
        var res = await _cascadingGov.TransitionLinkAsync(
            linkId,
            act,
            req.Comment,
            _user.UserId,
            isApprover: IsApproverRole,
            isDraftAuthor: IsDraftAuthorRole,
            isSystemAdmin: isSysAdmin);

        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message, missingFields = res.Details });

        return Ok(res.Data);
    }

    [HttpGet("org/composition-policies")]
    public async Task<IActionResult> CompositionPolicies(Guid? unitId)
    {
        var q = _db.UnitScoreCompositionPolicies.AsNoTracking().AsQueryable();
        if (unitId is Guid u) q = q.Where(p => p.UnitId == u);
        return Ok(await q.ToListAsync());
    }

    public sealed class CompositionRequest { public decimal AlphaDirectPct { get; set; } public decimal AlphaRollupPct { get; set; } public decimal AlphaSharedPct { get; set; } public decimal ManagerOwnWeightMinPct { get; set; } = 40; }

    [HttpPut("org/units/{unitId:guid}/composition-policy")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> SetComposition(Guid unitId, CompositionRequest req)
    {
        if (Math.Abs(req.AlphaDirectPct + req.AlphaRollupPct + req.AlphaSharedPct - 100m) > 0.01m)
            return BadRequest(new { error = "ERR_ALPHA_SUM", details = "Alphas must sum to 100." });
        var unit = await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == unitId);
        if (unit is null) return NotFound();
        var policy = new UnitScoreCompositionPolicy
        {
            UnitId = unitId, LevelStage = unit.LevelStage, AlphaDirectPct = req.AlphaDirectPct,
            AlphaRollupPct = req.AlphaRollupPct, AlphaSharedPct = req.AlphaSharedPct,
            ManagerOwnWeightMinPct = Math.Max(40m, req.ManagerOwnWeightMinPct), EffectiveFrom = DateTime.Today
        };
        _db.UnitScoreCompositionPolicies.Add(policy);
        await _db.SaveChangesAsync();
        return Ok(policy);
    }

    // ---- Execution: tasks (§18.4) ----
    [HttpGet("tasks")]
    public async Task<IActionResult> ListTasks(Guid? unitId, Guid? assigneeId, string? status, int page = 1, int pageSize = 100)
    {
        var q = _db.OperationalTasks.AsNoTracking().AsQueryable();
        if (!Exempt)
        {
            var subtree = await SubtreeUnitIdsAsync();
            Guid? self = _user.EmployeeId;
            q = q.Where(t => subtree.Contains(t.UnitId) || (self != null && t.AssignedToEmployeeId == self));
        }
        if (unitId is Guid u) q = q.Where(t => t.UnitId == u);
        if (assigneeId is Guid a) q = q.Where(t => t.AssignedToEmployeeId == a);
        if (!string.IsNullOrEmpty(status)) q = q.Where(t => t.Status == status);
        var total = await q.CountAsync();
        var items = await q.OrderBy(t => t.DueDateUtc).Skip((Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 500)).Take(Math.Clamp(pageSize, 1, 500)).ToListAsync();
        return Ok(new { items, total, page, pageSize });
    }

    public sealed class TaskRequest { public Guid UnitId { get; set; } public Guid? LinkedKpiId { get; set; } public string Title { get; set; } = ""; public string? Description { get; set; } public Guid? AssignedToEmployeeId { get; set; } public DateTimeOffset DueDateUtc { get; set; } public string Priority { get; set; } = "NORMAL"; public bool IsUnplanned { get; set; } }

    private async Task<OperationalTask> CreateTask(TaskRequest req)
    {
        var t = new OperationalTask
        {
            UnitId = req.UnitId, LinkedKpiId = req.LinkedKpiId, Title = req.Title, Description = req.Description,
            IsUnplanned = req.IsUnplanned, AssignedToEmployeeId = req.AssignedToEmployeeId,
            AssignedByManagerId = _user.EmployeeId ?? Guid.Empty, DueDateUtc = req.DueDateUtc, Status = ScoringCodes.Draft, Priority = req.Priority
        };
        _db.OperationalTasks.Add(t);
        await _db.SaveChangesAsync();
        return t;
    }

    [HttpPost("tasks")]
    public async Task<IActionResult> CreateTaskAction(TaskRequest req)
    {
        if (!await CanWriteSubjectAsync(ScoringCodes.SubjectUnit, req.UnitId)) return ScopeForbidden();
        req.IsUnplanned = false;
        var t = await CreateTask(req);
        return Created($"/api/v1/tasks/{t.TaskId}", t);
    }

    [HttpPost("tasks/unplanned")]
    public async Task<IActionResult> CreateUnplannedTask(TaskRequest req)
    {
        if (!await CanWriteSubjectAsync(ScoringCodes.SubjectUnit, req.UnitId)) return ScopeForbidden();
        req.IsUnplanned = true;
        var t = await CreateTask(req);
        await _audit.AppendAsync("OperationalTask", t.TaskId, "UNPLANNED_CAPTURED", _user.UserId, null, t.Title, null);
        return Created($"/api/v1/tasks/{t.TaskId}", t);
    }

    [HttpPost("tasks/{taskId:guid}/transition")]
    public async Task<IActionResult> TaskTransition(Guid taskId, TransitionRequest req)
    {
        var t = await _db.OperationalTasks.FirstOrDefaultAsync(x => x.TaskId == taskId);
        if (t is null) return NotFound();
        string act = (req.Action ?? "").ToUpperInvariant();
        // v2.0: only assignee / assigning manager / scope-exempt roles may transition; VERIFY needs a verifier ≠ assignee.
        bool isAssignee = t.AssignedToEmployeeId != null && _user.EmployeeId == t.AssignedToEmployeeId;
        bool isAssigner = _user.EmployeeId != null && t.AssignedByManagerId == _user.EmployeeId;
        if (!Exempt && !isAssignee && !isAssigner)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only the assignee or the assigning manager may transition this task." });
        if (act is "VERIFY" or "RETURN" && isAssignee && !Exempt)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "The assignee cannot verify or return their own task (segregation of duties)." });
        var (ok, nextStatus, err) = ExecutionGovernanceValidator.ValidateTaskTransition(t.Status, act, req.Comment);
        if (!ok)
            return BadRequest(new { error = "ERR_INVALID_TRANSITION", details = err });
        string prev = t.Status;
        t.Status = nextStatus;
        if (t.Status == "COMPLETED") t.CompletedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("OperationalTask", t.TaskId, $"TRANSITION_{act}", _user.UserId, prev, t.Status, req.Comment);
        return Ok(t);
    }

    // ---- Execution: actuals + evidence (§18.4) ----
    [HttpGet("actuals")]
    public async Task<IActionResult> ListActuals(Guid? periodId, Guid? subjectId, string? status, int page = 1, int pageSize = 100)
    {
        var q = _db.PerformanceActuals.AsNoTracking().AsQueryable();
        if (!Exempt)
        {
            var subtree = await SubtreeUnitIdsAsync();
            Guid? self = _user.EmployeeId;
            q = q.Where(a => a.SubjectId == self || (a.SubjectType == ScoringCodes.SubjectUnit && subtree.Contains(a.SubjectId)));
        }
        if (periodId is Guid p) q = q.Where(a => a.PeriodId == p);
        if (subjectId is Guid s) q = q.Where(a => a.SubjectId == s);
        if (!string.IsNullOrEmpty(status)) q = q.Where(a => a.Status == status);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(a => a.ServerReceivedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total, page, pageSize });
    }

    public sealed class ActualUpsertRequest { public decimal? ActualValue { get; set; } public decimal? RawActualValue { get; set; } public decimal? TargetValue { get; set; } public decimal? VolumeWeight { get; set; } public string? QualifierValue { get; set; } }

    private async Task<PerformanceActual> UpsertActual(Guid kpiId, Guid periodId, Guid subjectId, string subjectType, ActualUpsertRequest req)
    {
        // v2.0 integrity: locked periods reject writes; VERIFIED rows are never mutated — a restatement
        // row chains via SupersedesActualId instead (audit-preserving).
        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == periodId);
        if (period is not null && period.IsLocked)
            throw new InvalidOperationException("ERR_PERIOD_LOCKED: the fiscal period is locked; actuals cannot be changed.");
        var existing = await _db.PerformanceActuals
            .Where(x => x.KpiId == kpiId && x.PeriodId == periodId && x.SubjectId == subjectId)
            .OrderByDescending(x => x.ServerReceivedAtUtc).FirstOrDefaultAsync();
        PerformanceActual a;
        if (existing is not null && existing.Status == ScoringCodes.Verified)
        {
            a = new PerformanceActual
            {
                KpiId = kpiId, PeriodId = periodId, SubjectType = subjectType, SubjectId = subjectId,
                Status = ScoringCodes.Draft, SupersedesActualId = existing.ActualId,
                SourceSystem = "MANUAL", SubmittedBy = _user.UserId
            };
            _db.PerformanceActuals.Add(a);
        }
        else if (existing is not null)
        {
            a = existing;
            // A submitted actual edited before verification stays SUBMITTED (re-verification required).
            if (a.Status != ScoringCodes.Submitted) a.Status = ScoringCodes.Draft;
            a.SubmittedBy = _user.UserId;
        }
        else
        {
            a = new PerformanceActual { KpiId = kpiId, PeriodId = periodId, SubjectType = subjectType, SubjectId = subjectId, Status = ScoringCodes.Draft, SubmittedBy = _user.UserId };
            _db.PerformanceActuals.Add(a);
        }
        a.RawActualValue = req.ActualValue ?? req.RawActualValue; a.TargetValue = req.TargetValue; a.VolumeWeight = req.VolumeWeight;
        a.QualifierValue = req.QualifierValue;
        if (a.Status != ScoringCodes.Submitted)
            a.Status = a.RawActualValue.HasValue ? ScoringCodes.Reported : ScoringCodes.NotReported;
        a.ServerReceivedAtUtc = DateTimeOffset.UtcNow;
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        a.FormulaVersionId = kpi?.CurrentFormulaVersionId;
        if (kpi is not null && a.RawActualValue.HasValue)
        {
            a.AchievementPct = _engine.ComputeKpiAchievement(new KpiScoreInput
            {
                Code = kpi.KpiCode, KpiType = kpi.KpiType, WeightPct = kpi.WeightPct,
                Actual = a.RawActualValue, Target = req.TargetValue ?? kpi.AnnualTargetValue, Baseline = kpi.BaselineValue,
                IsBaselineRelative = kpi.IsBaselineRelative, FloorPct = kpi.FloorPct, CapPct = kpi.CapPct <= 0 ? 100m : kpi.CapPct,
                PenaltyScale = kpi.ZeroTargetPenaltyScale, DeadbandInner = kpi.ToleranceInner, DeadbandOuter = kpi.ToleranceOuter,
                BinaryVerifiedComplete = a.Status == ScoringCodes.Verified
            });
        }
        await _db.SaveChangesAsync();
        return a;
    }

    [HttpPut("actuals/{kpiId:guid}/periods/{periodId:guid}")]
    public async Task<IActionResult> PutActual(Guid kpiId, Guid periodId, ActualUpsertRequest req, Guid? subjectId = null, string subjectType = "UNIT")
    {
        var sid = subjectId ?? _user.EmployeeId ?? Guid.Empty;
        if (sid == Guid.Empty) return BadRequest(new { error = "ERR_VALIDATION", details = "subjectId is required (or sign in with a linked employee record)." });
        if (!await CanWriteSubjectAsync(subjectType, sid)) return ScopeForbidden();
        var res = await _execGov.SaveActualAsync(new ExecutionGovernanceService.ActualSaveInput(
            kpiId, periodId, sid, subjectType, req.ActualValue ?? req.RawActualValue, req.TargetValue, req.VolumeWeight, req.QualifierValue), _user.UserId);
        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message });
        return Ok(res.Data);
    }

    public sealed class ActualBatchItem { public Guid KpiId { get; set; } public Guid PeriodId { get; set; } public Guid SubjectId { get; set; } public string SubjectType { get; set; } = "UNIT"; public decimal? ActualValue { get; set; } public decimal? TargetValue { get; set; } public decimal? VolumeWeight { get; set; } }

    public sealed class ActualBatchRequest { public List<ActualBatchItem> Items { get; set; } = new(); }

    [HttpPost("actuals/batch")]
    public async Task<IActionResult> PostActualsBatch(ActualBatchRequest req)
    {
        foreach (var i in req.Items)
            if (!await CanWriteSubjectAsync(i.SubjectType, i.SubjectId)) return ScopeForbidden();
        var saved = new List<PerformanceActual>();
        foreach (var i in req.Items)
        {
            var res = await _execGov.SaveActualAsync(new ExecutionGovernanceService.ActualSaveInput(
                i.KpiId, i.PeriodId, i.SubjectId, i.SubjectType, i.ActualValue, i.TargetValue, i.VolumeWeight, null), _user.UserId);
            if (!res.Ok)
                return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message });
            saved.Add(res.Data!);
        }
        await _audit.AppendAsync("PerformanceActual", null, "BATCH_SAVED", _user.UserId, null, $"{saved.Count} rows", null);
        return Ok(new { saved = saved.Count, items = saved });
    }

    [HttpPost("actuals/{actualId:guid}/submit")]
    public async Task<IActionResult> SubmitActual(Guid actualId, [FromBody] TransitionRequest? req = null)
    {
        var existing = await _db.PerformanceActuals.AsNoTracking().FirstOrDefaultAsync(x => x.ActualId == actualId);
        if (existing is null) return NotFound();
        if (!await CanWriteSubjectAsync(existing.SubjectType, existing.SubjectId)) return ScopeForbidden();
        bool isSysAdmin = _user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase);
        var res = await _execGov.TransitionActualAsync(actualId, "SUBMIT", req?.Comment, _user.UserId, IsApproverRole, isSysAdmin);
        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message, missingFields = res.Details });
        return Ok(res.Data);
    }

    [HttpPost("evidence/upload")]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> UploadEvidence(IFormFile? file, Guid? actualId, Guid? taskId)
    {
        if (file is null || file.Length == 0) return BadRequest(new { error = "No file uploaded." });

        string? kpiAllowedCsv = null;
        if (actualId is Guid aid && aid != Guid.Empty)
        {
            var actual = await _db.PerformanceActuals.AsNoTracking().FirstOrDefaultAsync(a => a.ActualId == aid);
            if (actual is null) return NotFound(new { error = "ERR_ACTUAL_NOT_FOUND", details = "Linked performance actual was not found." });
            if (!await CanWriteSubjectAsync(actual.SubjectType, actual.SubjectId)) return ScopeForbidden();
            if (actual.IsLocked) return Conflict(new { error = "ERR_ACTUAL_LOCKED", details = "Cannot attach evidence to a finalized/locked actual." });
            var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == actual.PeriodId);
            if (period is not null && period.IsLocked)
                return Conflict(new { error = "ERR_PERIOD_LOCKED", details = "Cannot attach evidence inside a locked fiscal period." });
            if (period is not null)
            {
                var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == period.CycleId);
                if (cycle is not null && string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
                    return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot attach evidence inside a CLOSED planning cycle." });
            }
            kpiAllowedCsv = await _db.KPIs.AsNoTracking().Where(k => k.KpiId == actual.KpiId).Select(k => k.AllowedFileTypes).FirstOrDefaultAsync();
        }
        else if (taskId is Guid tid && tid != Guid.Empty)
        {
            var task = await _db.OperationalTasks.AsNoTracking().FirstOrDefaultAsync(t => t.TaskId == tid);
            if (task is null) return NotFound(new { error = "ERR_TASK_NOT_FOUND", details = "Linked operational task was not found." });
            if (!Exempt && task.AssignedToEmployeeId != _user.EmployeeId && !await CanWriteSubjectAsync(ScoringCodes.SubjectUnit, task.UnitId))
                return ScopeForbidden();
        }

        // §2.4 upload policy from General Settings + KPI-specific AllowedFileTypes
        int maxMb = await _settings.GetIntAsync("Application.MaxUploadMb", 25);
        long maxBytes = (long)(maxMb > 0 ? maxMb : 25) * 1024L * 1024L;
        var allowedRaw = await _settings.GetAsync("Application.AllowedUploadExtensions");
        var allowed = allowedRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var (ok, errCode, errMsg) = ExecutionGovernanceValidator.ValidateEvidenceUpload(file.FileName, file.Length, maxBytes, allowed, kpiAllowedCsv);
        if (!ok)
            return BadRequest(new { error = errCode, details = errMsg });

        string safeName = Path.GetFileName(file.FileName);
        string stored = $"{Guid.NewGuid():N}_{safeName}";
        await using (var stream = file.OpenReadStream())
            await _storage.SaveAsync(stream, stored);
        string hash = await _storage.ComputeSha256Async(stored);
        var doc = new EvidenceDocument
        {
            EvidenceId = Guid.NewGuid(), ActualId = actualId, TaskId = taskId, StorageBlobUri = stored,
            Sha256Hash = hash, OriginalFileName = safeName, MimeType = file.ContentType,
            FileSizeBytes = file.Length, UploadedBy = _user.UserId ?? "system", UploadedAtUtc = DateTimeOffset.UtcNow, TamperStatus = "OK"
        };
        _db.EvidenceDocuments.Add(doc);
        _db.EvidenceCustodyLogs.Add(new EvidenceCustodyLog { EvidenceId = doc.EvidenceId, EventType = "UPLOADED", ActorUserId = _user.UserId ?? "system", PrincipalUserId = _user.UserId, CorrelationId = Guid.NewGuid(), CreatedAtUtc = DateTimeOffset.UtcNow });
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("EvidenceDocument", doc.EvidenceId, "UPLOADED", _user.UserId, null, hash, null);
        return Created($"/api/v1/evidence/{doc.EvidenceId}", new { doc.EvidenceId, doc.OriginalFileName, doc.Sha256Hash, doc.FileSizeBytes });
    }

    [HttpGet("evidence/{evidenceId:guid}/download")]
    public async Task<IActionResult> DownloadEvidence(Guid evidenceId)
    {
        var doc = await _db.EvidenceDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.EvidenceId == evidenceId);
        if (doc is null) return NotFound();
        if (!Exempt && doc.UploadedBy != _user.UserId)
        {
            if (doc.IsRestricted) return ScopeForbidden();
            if (doc.ActualId is Guid aid)
            {
                var actual = await _db.PerformanceActuals.AsNoTracking().FirstOrDefaultAsync(a => a.ActualId == aid);
                if (actual is not null && !await CanWriteSubjectAsync(actual.SubjectType, actual.SubjectId))
                    return ScopeForbidden();
            }
            else if (doc.TaskId is Guid tid)
            {
                var task = await _db.OperationalTasks.AsNoTracking().FirstOrDefaultAsync(t => t.TaskId == tid);
                if (task is not null && task.AssignedToEmployeeId != _user.EmployeeId && !await CanWriteSubjectAsync(ScoringCodes.SubjectUnit, task.UnitId))
                    return ScopeForbidden();
            }
        }
        await _audit.AppendAsync("EvidenceDocument", evidenceId, "DOWNLOADED", _user.UserId, null, doc.OriginalFileName, null);
        var stream = await _storage.OpenReadAsync(doc.StorageBlobUri);
        return File(stream, doc.MimeType ?? "application/octet-stream", doc.OriginalFileName);
    }

    [HttpPost("evidence/{evidenceId:guid}/verify")]
    [Authorize(Roles = "SystemAdmin,PlanningDirector,DirectorGeneral,DeputyDG,Director,BranchManager,Manager,Auditor")]
    public async Task<IActionResult> VerifyEvidence(Guid evidenceId, [FromBody] TransitionRequest? req = null)
    {
        bool isSysAdmin = _user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase);
        var res = await _execGov.ReviewEvidenceAsync(evidenceId, "VERIFY", req?.Comment, _user.UserId, isSysAdmin);
        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message });
        return Ok(res.Data);
    }
}
