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

/// <summary>API §18.1 Identity &amp; Org + §18.2 Planning &amp; Hierarchical Plan Cloning.</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiOrgPlanningController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    private readonly CascadingCloneService _cloneService;
    private readonly StrategicPlanningService _planning;

    private bool IsAdmin => _user.Roles.Any(r => string.Equals(r, ScoringCodes.RoleSystemAdmin, StringComparison.OrdinalIgnoreCase));

    private IActionResult MapPlanningError(Exception ex) => ex switch
    {
        KeyNotFoundException => NotFound(new { error = "ERR_NOT_FOUND", details = ex.Message }),
        InvalidOperationException when ex.Message.StartsWith("ERR_INVALID_TRANSITION", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_SOD_VIOLATION", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_CYCLE_CLOSED", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_PLAN_NOT_READY", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_ORG_NOT_READY", StringComparison.Ordinal)
            => Conflict(new { error = "ERR_CONFLICT", details = ex.Message }),
        InvalidOperationException => BadRequest(new { error = "ERR_VALIDATION", details = ex.Message }),
        _ => StatusCode(500, new { error = "ERR_INTERNAL", details = "An unexpected error occurred." })
    };

    public ApiOrgPlanningController(EpmsDbContext db, IAuditService audit, ICurrentUser user, CascadingCloneService cloneService, StrategicPlanningService planning)
    { _db = db; _audit = audit; _user = user; _cloneService = cloneService; _planning = planning; }

    private async Task<IActionResult> PagedAsync<T>(IQueryable<T> q, int page, int pageSize)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 500);
        var total = await q.CountAsync();
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total, page, pageSize });
    }

    // ---- Org (§18.1) ----
    [HttpGet("org/tree")]
    public async Task<IActionResult> OrgTree(Guid cycleId)
    {
        var units = await _db.OrganizationalUnits.AsNoTracking().Where(u => u.EffectiveTo == null)
            .OrderBy(u => u.HierarchyPathText).ToListAsync();
        return Ok(units.Select(u => new { u.UnitId, u.ParentUnitId, u.UnitCode, u.NameEn, u.LevelStage, u.UnitType, u.HierarchyPathText, u.ManagerEmployeeId }));
    }

    [HttpGet("org/units/{unitId:guid}")]
    public async Task<IActionResult> GetUnit(Guid unitId)
        => await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == unitId) is { } u ? Ok(u) : NotFound();

    public sealed class UnitRequest { public string UnitCode { get; set; } = ""; public string NameEn { get; set; } = ""; public string? NameAm { get; set; } public Guid? ParentUnitId { get; set; } public byte LevelStage { get; set; } public string UnitType { get; set; } = "SECTION"; public Guid? ManagerEmployeeId { get; set; } public string? RegionCode { get; set; } }

    [HttpPost("org/units")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> CreateUnit(UnitRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.UnitCode) || string.IsNullOrWhiteSpace(req.NameEn))
            return BadRequest(new { error = "ERR_VALIDATION", details = "UnitCode and NameEn are required." });
        var code = req.UnitCode.Trim().ToUpperInvariant();
        if (await _db.OrganizationalUnits.AnyAsync(u => u.UnitCode == code && u.EffectiveTo == null))
            return Conflict(new { error = "ERR_DUPLICATE_UNIT", details = $"Active unit code '{code}' already exists." });
        string? parentPath = null;
        byte stage = req.LevelStage == 0 ? (byte)1 : req.LevelStage;
        if (req.ParentUnitId is Guid pid)
        {
            var parent = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitId == pid && u.EffectiveTo == null);
            if (parent is null) return BadRequest(new { error = "Parent unit not found" });
            parentPath = parent.HierarchyPathText;
            if (req.LevelStage == 0) stage = (byte)Math.Min(7, parent.LevelStage + 1);
        }
        var unit = new OrganizationalUnit
        {
            UnitCode = code, NameEn = req.NameEn.Trim(), NameAm = req.NameAm, ParentUnitId = req.ParentUnitId,
            LevelStage = stage, UnitType = req.UnitType, ManagerEmployeeId = req.ManagerEmployeeId, RegionCode = req.RegionCode,
            HierarchyPathText = OrgHierarchyValidator.NormalizeHierarchyPath(parentPath, code), HierarchyPath = "", EffectiveFrom = DateTime.Today, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = _user.UserId ?? "system", IsActive = true
        };
        _db.OrganizationalUnits.Add(unit);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("OrganizationalUnit", unit.UnitId, "CREATED", _user.UserId, null, unit.UnitCode, null);
        return Created($"/api/v1/org/units/{unit.UnitId}", unit);
    }

    [HttpPut("org/units/{unitId:guid}")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> UpdateUnit(Guid unitId, UnitRequest req)
    {
        var unit = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitId == unitId);
        if (unit is null) return NotFound();
        if (req.ParentUnitId != unit.ParentUnitId)
        {
            var edges = await _db.OrganizationalUnits.AsNoTracking().Where(u => u.EffectiveTo == null)
                .Select(u => new { u.UnitId, u.ParentUnitId }).ToListAsync();
            if (OrgHierarchyValidator.WouldCreateUnitCycle(edges.Select(e => (e.UnitId, e.ParentUnitId)), unitId, req.ParentUnitId))
                return BadRequest(new { error = "ERR_UNIT_CYCLE", details = "Reparenting would create a circular organizational hierarchy." });
        }
        unit.NameEn = req.NameEn; unit.NameAm = req.NameAm; unit.UnitType = req.UnitType;
        unit.ManagerEmployeeId = req.ManagerEmployeeId; unit.RegionCode = req.RegionCode;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("OrganizationalUnit", unit.UnitId, "UPDATED", _user.UserId, null, unit.NameEn, null);
        return Ok(unit);
    }

    /// <summary>v2.0: non-exempt callers only see their subtree employees (DataAccessRules row scoping).</summary>
    private async Task<IQueryable<Employee>> ScopedEmployeesAsync()
    {
        var q = _db.Employees.AsNoTracking().AsQueryable();
        if (DataAccessRules.IsScopeExempt(_user.Roles)) return q;
        var subtree = await SubtreeUnitIdsAsync();
        Guid? self = _user.EmployeeId;
        return q.Where(e => e.EmployeeId == self || (e.PrimaryUnitId != null && subtree.Contains(e.PrimaryUnitId.Value)));
    }

    private async Task<List<Guid>> SubtreeUnitIdsAsync()
    {
        string? prefix = _user.OrgPathPrefix;
        if (string.IsNullOrWhiteSpace(prefix) && _user.EmployeeId is Guid empId)
        {
            var emp = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == empId).Select(e => new { e.PrimaryUnitId }).FirstOrDefaultAsync();
            if (emp?.PrimaryUnitId is Guid puid)
                prefix = await _db.OrganizationalUnits.AsNoTracking().Where(u => u.UnitId == puid).Select(u => u.HierarchyPathText).FirstOrDefaultAsync();
        }
        if (string.IsNullOrWhiteSpace(prefix)) return new List<Guid>();
        string pfx = prefix!;
        return await _db.OrganizationalUnits.AsNoTracking().Where(u => u.HierarchyPathText.StartsWith(pfx)).Select(u => u.UnitId).ToListAsync();
    }

    [HttpGet("employees")]
    public async Task<IActionResult> ListEmployees(Guid? unitId, string? status, string? search, int page = 1, int pageSize = 50)
    {
        var q = await ScopedEmployeesAsync();
        if (unitId is Guid u) q = q.Where(e => e.PrimaryUnitId == u);
        if (!string.IsNullOrEmpty(status)) q = q.Where(e => e.EmploymentStatus == status);
        if (!string.IsNullOrEmpty(search)) q = q.Where(e => e.FullNameEn.Contains(search) || e.HrExternalId.Contains(search));
        return await PagedAsync(q.OrderBy(e => e.FullNameEn), page, pageSize);
    }

    [HttpGet("employees/{employeeId:guid}")]
    public async Task<IActionResult> GetEmployee(Guid employeeId)
    {
        var q = await ScopedEmployeesAsync();
        return await q.FirstOrDefaultAsync(e => e.EmployeeId == employeeId) is { } e ? Ok(e) : NotFound();
    }

    public sealed class AssignmentRequest { public Guid EmployeeId { get; set; } public Guid UnitId { get; set; } public Guid? SupervisorId { get; set; } public string AssignmentType { get; set; } = "PRIMARY"; public decimal AllocationPct { get; set; } = 100; public bool IsPrimaryScorecard { get; set; } = true; }

    [HttpPost("employees/assignments")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> CreateAssignment(AssignmentRequest req)
    {
        var valErrors = OrgHierarchyValidator.ValidateAssignment(req.AssignmentType, DateTime.Today, null, req.AllocationPct, req.EmployeeId, req.UnitId, req.SupervisorId);
        valErrors = valErrors.Where(e => !e.Contains("EffectiveTo")).ToList(); // keep legacy callers working if omitting end date
        if (valErrors.Count > 0) return BadRequest(new { error = "ERR_VALIDATION", details = string.Join(" ", valErrors) });

        if (req.SupervisorId is Guid supId && supId != Guid.Empty)
        {
            var edges = await _db.Employees.AsNoTracking().Where(e => e.EmploymentStatus == "ACTIVE")
                .Select(e => new { e.EmployeeId, e.SupervisorEmployeeId }).ToListAsync();
            if (OrgHierarchyValidator.WouldCreateSupervisorCycle(edges.Select(e => (e.EmployeeId, e.SupervisorEmployeeId)), req.EmployeeId, supId))
                return BadRequest(new { error = "ERR_SUPERVISOR_CYCLE", details = "Assignment would create a circular reporting relationship." });
        }

        var normType = (req.AssignmentType ?? "PRIMARY").Trim().ToUpperInvariant();
        var a = new EmployeeAssignment
        {
            EmployeeId = req.EmployeeId, UnitId = req.UnitId, SupervisorId = req.SupervisorId,
            AssignmentType = normType, IsActing = normType is "ACTING" or "TEMPORARY",
            AllocationPct = req.AllocationPct, IsPrimaryScorecard = req.IsPrimaryScorecard,
            EffectiveFrom = DateTime.Today, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = _user.UserId ?? "system"
        };
        _db.EmployeeAssignments.Add(a);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("EmployeeAssignment", a.AssignmentId, "CREATED", _user.UserId, null, $"{req.EmployeeId}@{req.UnitId}", null);
        return Created($"/api/v1/employees/{req.EmployeeId}", a);
    }

    [HttpGet("positions")]
    public Task<IActionResult> ListPositions(int page = 1, int pageSize = 100)
        => PagedAsync(_db.JobPositions.AsNoTracking().OrderBy(p => p.PositionCode), page, pageSize);

    // ---- Planning & Hierarchical Cascading Plans (§18.2) ----
    [HttpGet("cycles")]
    public async Task<IActionResult> ListCycles() => Ok(await _db.PlanningCycles.AsNoTracking().OrderByDescending(c => c.StartDateUtc).ToListAsync());

    [HttpGet("plans/tree")]
    public async Task<IActionResult> PlanHierarchyTree()
    {
        var cycles = await _db.PlanningCycles.AsNoTracking().OrderByDescending(c => c.StartDateUtc).ToListAsync();
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        var perspCounts = await _db.Perspectives.AsNoTracking().GroupBy(p => p.CycleId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        var objCounts = await _db.StrategicObjectives.AsNoTracking().GroupBy(o => o.CycleId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        var kpiCounts = await (from k in _db.KPIs.AsNoTracking()
                               join o in _db.StrategicObjectives.AsNoTracking() on k.ObjectiveId equals o.ObjectiveId
                               group k by o.CycleId into g
                               select new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        var cloneLogs = await _db.StrategicPlanCloneLogs.AsNoTracking().OrderByDescending(l => l.CreatedAtUtc).Take(50).ToListAsync();

        var nodes = cycles.Select(c => new
        {
            id = c.CycleId,
            parentId = c.ParentCycleId,
            sourceCycleId = c.SourceCycleId,
            planCode = c.PlanCode ?? c.FiscalYearLabel,
            fiscalYearLabel = c.FiscalYearLabel,
            planType = c.PlanType,
            status = c.Status,
            calendarType = c.CalendarType,
            startDateUtc = c.StartDateUtc,
            endDateUtc = c.EndDateUtc,
            ownerUnitId = c.OwnerUnitId,
            ownerUnitName = c.OwnerUnitId is Guid uid && units.TryGetValue(uid, out var un) ? un : "Enterprise",
            versionNo = c.VersionNo,
            perspectivesCount = perspCounts.TryGetValue(c.CycleId, out var pc) ? pc : 0,
            objectivesCount = objCounts.TryGetValue(c.CycleId, out var oc) ? oc : 0,
            kpisCount = kpiCounts.TryGetValue(c.CycleId, out var kc) ? kc : 0,
            approvedBy = c.ApprovedBy,
            approvedAtUtc = c.ApprovedAtUtc
        }).ToList();

        return Ok(new { nodes, cloneLogs });
    }

    [HttpPost("plans/clone")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> ClonePlanSelective([FromBody] PlanCloneRequest req)
    {
        try
        {
            var summary = await _cloneService.CloneAsync(req, _user.UserId ?? "system", HttpContext.RequestAborted);
            return Created($"/api/v1/cycles/{summary.TargetCycleId}", summary);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = "ERR_NOT_FOUND", details = ex.Message }); }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.StartsWith("ERR_CYCLE_EXISTS", StringComparison.Ordinal))
                return Conflict(new { error = "ERR_CYCLE_EXISTS", details = ex.Message });
            return BadRequest(new { error = "ERR_CLONE_VALIDATION", details = ex.Message });
        }
    }

    public sealed class CycleRequest
    {
        public string FiscalYearLabel { get; set; } = "";
        public string CalendarType { get; set; } = "GC";
        public DateTimeOffset StartDateUtc { get; set; }
        public DateTimeOffset EndDateUtc { get; set; }
        public string PlanType { get; set; } = "STRATEGIC_PLAN";
        public string? PlanCode { get; set; }
        public Guid? ParentCycleId { get; set; }
        public Guid? OwnerUnitId { get; set; }
        public string? Description { get; set; }
        public decimal CapPolicyDefaultPct { get; set; } = 120m;
        public decimal WeightTolerancePct { get; set; } = 0.01m;
        public decimal FinalizationCompletenessGatePct { get; set; } = 100m;
        public decimal PipTriggerThresholdPct { get; set; } = 70m;
        public decimal AdvisoryWarningThresholdPct { get; set; } = 80m;
    }

    [HttpPost("cycles")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateCycle(CycleRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.FiscalYearLabel)) return BadRequest(new { error = "FiscalYearLabel is required." });
        if (req.EndDateUtc <= req.StartDateUtc) return BadRequest(new { error = "EndDateUtc must be after StartDateUtc." });
        if (await _db.PlanningCycles.AnyAsync(c => c.FiscalYearLabel == req.FiscalYearLabel.Trim()))
            return Conflict(new { error = "ERR_CYCLE_EXISTS", details = $"Cycle '{req.FiscalYearLabel}' already exists." });

        var cycle = new PlanningCycle
        {
            FiscalYearLabel = req.FiscalYearLabel.Trim(),
            PlanCode = string.IsNullOrWhiteSpace(req.PlanCode) ? req.FiscalYearLabel.Trim() : req.PlanCode.Trim(),
            PlanType = string.IsNullOrWhiteSpace(req.PlanType) ? "STRATEGIC_PLAN" : req.PlanType.ToUpperInvariant(),
            ParentCycleId = req.ParentCycleId,
            OwnerUnitId = req.OwnerUnitId,
            Description = req.Description,
            CalendarType = req.CalendarType,
            StartDateUtc = req.StartDateUtc,
            EndDateUtc = req.EndDateUtc,
            Status = "DRAFT",
            VersionNo = 1,
            CapPolicyDefaultPct = req.CapPolicyDefaultPct > 0 ? req.CapPolicyDefaultPct : 120m,
            WeightTolerancePct = req.WeightTolerancePct,
            FinalizationCompletenessGatePct = req.FinalizationCompletenessGatePct,
            PipTriggerThresholdPct = req.PipTriggerThresholdPct,
            AdvisoryWarningThresholdPct = req.AdvisoryWarningThresholdPct
        };
        _db.PlanningCycles.Add(cycle);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("PlanningCycle", cycle.CycleId, "CREATED", _user.UserId, null, cycle.FiscalYearLabel, null);
        return Created($"/api/v1/cycles/{cycle.CycleId}", cycle);
    }

    [HttpPut("cycles/{cycleId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateCycle(Guid cycleId, CycleRequest req)
    {
        var cycle = await _db.PlanningCycles.FirstOrDefaultAsync(c => c.CycleId == cycleId);
        if (cycle is null) return NotFound();
        if (cycle.Status == "CLOSED") return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Closed plans cannot be edited." });
        if (string.IsNullOrWhiteSpace(req.FiscalYearLabel)) return BadRequest(new { error = "FiscalYearLabel is required." });
        if (req.EndDateUtc <= req.StartDateUtc) return BadRequest(new { error = "ERR_INVALID_DATES", details = "EndDateUtc must be strictly after StartDateUtc." });
        if (req.ParentCycleId != cycle.ParentCycleId)
        {
            var edges = await _db.PlanningCycles.AsNoTracking().Select(c => new { c.CycleId, c.ParentCycleId }).ToListAsync();
            if (PlanningValidators.WouldCreatePlanCycle(edges.Select(e => (e.CycleId, e.ParentCycleId)), cycleId, req.ParentCycleId))
                return BadRequest(new { error = "ERR_PLAN_CYCLE", details = "Setting this parent plan would create a circular plan hierarchy." });
        }
        cycle.FiscalYearLabel = req.FiscalYearLabel.Trim();
        cycle.PlanCode = string.IsNullOrWhiteSpace(req.PlanCode) ? cycle.PlanCode : req.PlanCode.Trim();
        cycle.PlanType = string.IsNullOrWhiteSpace(req.PlanType) ? cycle.PlanType : req.PlanType.ToUpperInvariant();
        cycle.ParentCycleId = req.ParentCycleId;
        cycle.OwnerUnitId = req.OwnerUnitId;
        cycle.Description = req.Description;
        cycle.CalendarType = req.CalendarType;
        cycle.StartDateUtc = req.StartDateUtc;
        cycle.EndDateUtc = req.EndDateUtc;
        cycle.CapPolicyDefaultPct = req.CapPolicyDefaultPct >= 100m ? req.CapPolicyDefaultPct : cycle.CapPolicyDefaultPct;
        cycle.PipTriggerThresholdPct = Math.Clamp(req.PipTriggerThresholdPct, 0m, 100m);
        cycle.AdvisoryWarningThresholdPct = Math.Clamp(req.AdvisoryWarningThresholdPct, 0m, 100m);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("PlanningCycle", cycle.CycleId, "UPDATED", _user.UserId, null, cycle.FiscalYearLabel, null);
        return Ok(cycle);
    }

    public sealed class CycleTransitionRequest { public string Action { get; set; } = ""; public string? Comment { get; set; } }

    [HttpPost("cycles/{cycleId:guid}/transition")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> TransitionCycle(Guid cycleId, CycleTransitionRequest req)
    {
        try
        {
            var cycle = await _planning.TransitionCycleAsync(cycleId, req.Action, req.Comment, _user.UserId ?? "system", IsAdmin, HttpContext.RequestAborted);
            return Ok(cycle);
        }
        catch (Exception ex) { return MapPlanningError(ex); }
    }

    [HttpDelete("cycles/{cycleId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeleteCycle(Guid cycleId)
    {
        var cycle = await _db.PlanningCycles.FirstOrDefaultAsync(c => c.CycleId == cycleId);
        if (cycle is null) return NotFound();
        if (cycle.Status == "ACTIVE" || cycle.Status == "CLOSED")
            return Conflict(new { error = "ERR_CYCLE_PROTECTED", details = $"Cannot delete a {cycle.Status} plan. Close or archive it instead." });
        if (await _db.PlanningCycles.AnyAsync(c => c.ParentCycleId == cycleId))
            return Conflict(new { error = "ERR_HAS_CHILD_PLANS", details = "Delete child/subordinate plans first." });
        if (await _db.ScorecardSnapshots.AnyAsync(s => s.CycleId == cycleId))
            return Conflict(new { error = "ERR_HAS_SNAPSHOTS", details = "This plan already has finalized scorecard snapshots." });

        var objs = await _db.StrategicObjectives.Where(o => o.CycleId == cycleId).ToListAsync();
        var objIds = objs.Select(o => o.ObjectiveId).ToList();
        var kpis = await _db.KPIs.Where(k => objIds.Contains(k.ObjectiveId)).ToListAsync();
        var kpiIds = kpis.Select(k => k.KpiId).ToList();
        if (await _db.PerformanceActuals.AnyAsync(a => kpiIds.Contains(a.KpiId)))
            return Conflict(new { error = "ERR_HAS_ACTUALS", details = "Cannot delete a plan that already has performance actuals." });

        _db.KPIFormulaVersions.RemoveRange(_db.KPIFormulaVersions.Where(f => kpiIds.Contains(f.KpiId)));
        _db.KPIMilestones.RemoveRange(_db.KPIMilestones.Where(m => kpiIds.Contains(m.KpiId)));
        _db.ObjectiveCascadingLinks.RemoveRange(_db.ObjectiveCascadingLinks.Where(l => l.CycleId == cycleId));
        _db.KPIs.RemoveRange(kpis);
        _db.StrategicObjectives.RemoveRange(objs);
        _db.Perspectives.RemoveRange(_db.Perspectives.Where(p => p.CycleId == cycleId));
        _db.FiscalPeriods.RemoveRange(_db.FiscalPeriods.Where(p => p.CycleId == cycleId));
        _db.StrategicThemes.RemoveRange(_db.StrategicThemes.Where(t => t.CycleId == cycleId));
        _db.StrategicPlanCloneLogs.RemoveRange(_db.StrategicPlanCloneLogs.Where(l => l.TargetCycleId == cycleId || l.SourceCycleId == cycleId));
        _db.PlanningCycles.Remove(cycle);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("PlanningCycle", cycleId, "DELETED", _user.UserId, null, cycle.FiscalYearLabel, null);
        return NoContent();
    }

    [HttpGet("cycles/{cycleId:guid}/periods")]
    public async Task<IActionResult> ListPeriods(Guid cycleId)
        => Ok(await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycleId).OrderBy(p => p.SequenceNo).ToListAsync());

    [HttpPost("cycles/{cycleId:guid}/periods/{periodId:guid}/lock")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> LockPeriod(Guid cycleId, Guid periodId)
    {
        var p = await _db.FiscalPeriods.FirstOrDefaultAsync(x => x.PeriodId == periodId && x.CycleId == cycleId);
        if (p is null) return NotFound();
        p.IsLocked = true;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("FiscalPeriod", p.PeriodId, "LOCKED", _user.UserId, null, p.PeriodCode, null);
        return Ok(new { p.PeriodId, p.PeriodCode, p.IsLocked });
    }

    [HttpGet("perspectives")]
    public async Task<IActionResult> ListPerspectives(Guid cycleId)
        => Ok(await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycleId).OrderBy(p => p.DisplayOrder).ToListAsync());

    public sealed class PerspectiveRequest { public Guid CycleId { get; set; } public string PerspectiveCode { get; set; } = ""; public string NameEn { get; set; } = ""; public string? NameAm { get; set; } public decimal WeightPct { get; set; } public byte DisplayOrder { get; set; } = 1; public bool IsActive { get; set; } = true; }

    [HttpPost("perspectives")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreatePerspective(PerspectiveRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.PerspectiveCode) || string.IsNullOrWhiteSpace(req.NameEn))
            return BadRequest(new { error = "PerspectiveCode and NameEn are required." });
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.CycleId);
        if (cycle is null) return BadRequest(new { error = "ERR_CYCLE_NOT_FOUND", details = "Planning cycle not found." });
        if (cycle.Status == "CLOSED") return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot add perspectives to a closed planning cycle." });
        var code = req.PerspectiveCode.Trim().ToUpperInvariant();
        if (await _db.Perspectives.AnyAsync(x => x.CycleId == req.CycleId && x.PerspectiveCode == code))
            return Conflict(new { error = "ERR_DUPLICATE_PERSPECTIVE", details = $"Perspective code '{code}' already exists in this planning cycle." });
        var p = new Perspective
        {
            CycleId = req.CycleId, PerspectiveCode = code, NameEn = req.NameEn.Trim(),
            NameAm = req.NameAm, WeightPct = Math.Clamp(req.WeightPct, 0, 100), DisplayOrder = req.DisplayOrder, IsActive = req.IsActive
        };
        _db.Perspectives.Add(p);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Perspective", p.PerspectiveId, "CREATED", _user.UserId, null, p.NameEn, null);
        return Created($"/api/v1/perspectives/{p.PerspectiveId}", p);
    }

    [HttpPut("perspectives/{perspectiveId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdatePerspective(Guid perspectiveId, PerspectiveRequest req)
    {
        var p = await _db.Perspectives.FirstOrDefaultAsync(x => x.PerspectiveId == perspectiveId);
        if (p is null) return NotFound();
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == p.CycleId);
        if (cycle is not null && cycle.Status == "CLOSED") return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot edit perspectives in a closed planning cycle." });
        var code = req.PerspectiveCode.Trim().ToUpperInvariant();
        if (await _db.Perspectives.AnyAsync(x => x.PerspectiveId != perspectiveId && x.CycleId == p.CycleId && x.PerspectiveCode == code))
            return Conflict(new { error = "ERR_DUPLICATE_PERSPECTIVE", details = $"Perspective code '{code}' already exists in this planning cycle." });
        p.PerspectiveCode = code;
        p.NameEn = req.NameEn.Trim(); p.NameAm = req.NameAm;
        p.WeightPct = Math.Clamp(req.WeightPct, 0, 100); p.DisplayOrder = req.DisplayOrder; p.IsActive = req.IsActive;
        if (p.IsInheritedConfig) p.IsLocallyOverridden = true;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Perspective", p.PerspectiveId, "UPDATED", _user.UserId, null, p.NameEn, null);
        return Ok(p);
    }

    [HttpDelete("perspectives/{perspectiveId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeletePerspective(Guid perspectiveId)
    {
        var p = await _db.Perspectives.FirstOrDefaultAsync(x => x.PerspectiveId == perspectiveId);
        if (p is null) return NotFound();
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == p.CycleId);
        if (cycle is not null && cycle.Status is "ACTIVE" or "CLOSED")
            return Conflict(new { error = "ERR_CYCLE_PROTECTED", details = $"Cannot delete a perspective from a {cycle.Status} planning cycle." });
        if (await _db.StrategicObjectives.AnyAsync(o => o.PerspectiveId == perspectiveId))
            return Conflict(new { error = "ERR_PERSPECTIVE_IN_USE", details = "Remove or reassign strategic objectives under this perspective first." });
        _db.Perspectives.Remove(p);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Perspective", p.PerspectiveId, "DELETED", _user.UserId, null, p.PerspectiveCode, null);
        return NoContent();
    }

    public sealed class PerspectiveWeightsRequest { public Guid? CycleId { get; set; } public List<WeightItem> Items { get; set; } = new(); public sealed class WeightItem { public Guid PerspectiveId { get; set; } public decimal WeightPct { get; set; } } }

    [HttpPut("perspectives/weights")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdatePerspectiveWeights(PerspectiveWeightsRequest req)
    {
        try
        {
            var sum = await _planning.RebalancePerspectiveWeightsAsync(
                req.CycleId,
                req.Items.Select(i => (i.PerspectiveId, i.WeightPct)).ToList(),
                _user.UserId ?? "system",
                HttpContext.RequestAborted);
            return Ok(new { sum });
        }
        catch (Exception ex) { return MapPlanningError(ex); }
    }

    private static string CanonicalCategoryForPerspective(string? code)
        => PerspectiveClassificationValidator.CanonicalCategoryForCode(code);

    [HttpGet("objectives")]
    public Task<IActionResult> ListObjectives(Guid? cycleId, Guid? unitId, Guid? perspectiveId, string? status, int page = 1, int pageSize = 100)
    {
        var q = _db.StrategicObjectives.AsNoTracking().AsQueryable();
        if (cycleId is Guid c) q = q.Where(o => o.CycleId == c);
        if (unitId is Guid u) q = q.Where(o => o.OwnerUnitId == u);
        if (perspectiveId is Guid pid) q = q.Where(o => o.PerspectiveId == pid);
        if (!string.IsNullOrEmpty(status)) q = q.Where(o => o.ApprovalStatus == status);
        return PagedAsync(q.OrderBy(o => o.ObjectiveCode), page, pageSize);
    }

    [HttpGet("objectives/check-duplicate")]
    public async Task<IActionResult> CheckDuplicateObjective(Guid? cycleId, Guid? perspectiveId, string? code, string? title, Guid? excludeId)
    {
        if (perspectiveId is null || perspectiveId == Guid.Empty)
            return Ok(new { duplicate = false, matches = Array.Empty<object>() });
        var normCode = (code ?? "").Trim().ToLowerInvariant();
        var normTitle = (title ?? "").Trim().ToLowerInvariant();
        if (normCode.Length == 0 && normTitle.Length == 0)
            return Ok(new { duplicate = false, matches = Array.Empty<object>() });
        var q = _db.StrategicObjectives.AsNoTracking().Where(o => o.PerspectiveId == perspectiveId.Value);
        if (cycleId is Guid cid && cid != Guid.Empty) q = q.Where(o => o.CycleId == cid);
        if (excludeId is Guid eid && eid != Guid.Empty) q = q.Where(o => o.ObjectiveId != eid);
        var matches = await q
            .Where(o => (normCode.Length > 0 && o.ObjectiveCode.ToLower() == normCode)
                     || (normTitle.Length > 0 && o.TitleEn.ToLower() == normTitle))
            .OrderBy(o => o.ObjectiveCode)
            .Take(5)
            .Select(o => new
            {
                id = o.ObjectiveId,
                code = o.ObjectiveCode,
                title = o.TitleEn,
                perspectiveId = o.PerspectiveId,
                matchField = (normCode.Length > 0 && o.ObjectiveCode.ToLower() == normCode) ? "CODE" : "TITLE"
            })
            .ToListAsync();
        return Ok(new { duplicate = matches.Count > 0, matches });
    }

    public sealed class ObjectiveRequest { public Guid CycleId { get; set; } public Guid PerspectiveId { get; set; } public Guid OwnerUnitId { get; set; } public Guid? OwnerEmployeeId { get; set; } public string ObjectiveCode { get; set; } = ""; public string TitleEn { get; set; } = ""; public string? TitleAm { get; set; } public string? Description { get; set; } public decimal WeightPct { get; set; } public Guid? ThemeId { get; set; } }

    [HttpPost("objectives")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateObjective(ObjectiveRequest req)
    {
        if (req.CycleId == Guid.Empty)
            return BadRequest(new { error = "ERR_CYCLE_REQUIRED", details = "Planning cycle is required." });
        if (req.PerspectiveId == Guid.Empty)
            return BadRequest(new { error = "ERR_PERSPECTIVE_REQUIRED", details = "A Balanced Scorecard Perspective (Financial, Customer, Internal Business Processes, or Learning & Growth) must be assigned to every Strategic Objective." });
        if (string.IsNullOrWhiteSpace(req.ObjectiveCode) || string.IsNullOrWhiteSpace(req.TitleEn))
            return BadRequest(new { error = "ObjectiveCode and TitleEn are required." });

        var persp = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == req.PerspectiveId);
        if (persp is null)
            return BadRequest(new { error = "ERR_PERSPECTIVE_NOT_FOUND", details = "Selected Balanced Scorecard Perspective does not exist." });
        if (persp.CycleId != req.CycleId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_CYCLE_MISMATCH", details = "Selected Perspective does not belong to the chosen Planning Cycle." });
        var targetCycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.CycleId);
        if (targetCycle is not null && targetCycle.Status == "CLOSED")
            return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot create objectives in a closed planning cycle." });

        var codeTrim = req.ObjectiveCode.Trim();
        var titleTrim = req.TitleEn.Trim();
        var codeLower = codeTrim.ToLowerInvariant();
        var titleLower = titleTrim.ToLowerInvariant();

        var existingObj = await _db.StrategicObjectives.AsNoTracking()
            .FirstOrDefaultAsync(o => o.CycleId == req.CycleId && o.PerspectiveId == req.PerspectiveId
                && (o.ObjectiveCode.ToLower() == codeLower || o.TitleEn.ToLower() == titleLower));
        if (existingObj is not null)
        {
            var field = string.Equals(existingObj.ObjectiveCode, codeTrim, StringComparison.OrdinalIgnoreCase) ? "code" : "title";
            return Conflict(new
            {
                error = "ERR_DUPLICATE_OBJECTIVE",
                details = $"An objective with the same {field} already exists under '{persp.NameEn}': {existingObj.ObjectiveCode} — {existingObj.TitleEn}. Please reuse the existing objective instead of creating a duplicate.",
                existingId = existingObj.ObjectiveId,
                existingCode = existingObj.ObjectiveCode,
                existingTitle = existingObj.TitleEn,
                perspectiveId = persp.PerspectiveId
            });
        }

        var o = new StrategicObjective
        {
            CycleId = req.CycleId, PerspectiveId = req.PerspectiveId, OwnerUnitId = req.OwnerUnitId, OwnerEmployeeId = req.OwnerEmployeeId,
            ObjectiveCode = codeTrim, TitleEn = titleTrim, TitleAm = req.TitleAm, Description = req.Description,
            WeightPct = Math.Clamp(req.WeightPct, 0, 100), ApprovalStatus = "DRAFT", VersionNo = 1, ThemeId = req.ThemeId, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.StrategicObjectives.Add(o);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicObjective", o.ObjectiveId, "CREATED", _user.UserId, null, o.ObjectiveCode, null);
        return Created($"/api/v1/objectives/{o.ObjectiveId}", o);
    }

    [HttpPut("objectives/{objectiveId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateObjective(Guid objectiveId, ObjectiveRequest req)
    {
        var o = await _db.StrategicObjectives.FirstOrDefaultAsync(x => x.ObjectiveId == objectiveId);
        if (o is null) return NotFound();
        var targetPerspId = req.PerspectiveId != Guid.Empty ? req.PerspectiveId : o.PerspectiveId;
        var persp = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == targetPerspId);
        if (persp is null)
            return BadRequest(new { error = "ERR_PERSPECTIVE_NOT_FOUND", details = "Selected Balanced Scorecard Perspective does not exist." });
        if (persp.CycleId != o.CycleId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_CYCLE_MISMATCH", details = "Selected Perspective does not belong to this objective's Planning Cycle." });
        var objCycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == o.CycleId);
        if (objCycle is not null && objCycle.Status == "CLOSED")
            return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot edit objectives in a closed planning cycle." });

        if (targetPerspId != o.PerspectiveId)
        {
            var hasLinks = await _db.ObjectiveCascadingLinks.AnyAsync(l => l.ParentObjectiveId == objectiveId || l.ChildObjectiveId == objectiveId);
            if (hasLinks)
                return Conflict(new { error = "ERR_PERSPECTIVE_LOCKED_BY_LINKS", details = "Cannot change an objective's perspective while it has cascading links. Remove cascading links first to preserve traceability." });
        }

        var codeTrim = string.IsNullOrWhiteSpace(req.ObjectiveCode) ? o.ObjectiveCode : req.ObjectiveCode.Trim();
        var titleTrim = string.IsNullOrWhiteSpace(req.TitleEn) ? o.TitleEn : req.TitleEn.Trim();
        var codeLower = codeTrim.ToLowerInvariant();
        var titleLower = titleTrim.ToLowerInvariant();

        var existingObj = await _db.StrategicObjectives.AsNoTracking()
            .FirstOrDefaultAsync(x => x.ObjectiveId != objectiveId && x.CycleId == o.CycleId && x.PerspectiveId == targetPerspId
                && (x.ObjectiveCode.ToLower() == codeLower || x.TitleEn.ToLower() == titleLower));
        if (existingObj is not null)
        {
            var field = string.Equals(existingObj.ObjectiveCode, codeTrim, StringComparison.OrdinalIgnoreCase) ? "code" : "title";
            return Conflict(new
            {
                error = "ERR_DUPLICATE_OBJECTIVE",
                details = $"An objective with the same {field} already exists under '{persp.NameEn}': {existingObj.ObjectiveCode} — {existingObj.TitleEn}. Please reuse the existing objective instead of creating a duplicate.",
                existingId = existingObj.ObjectiveId,
                existingCode = existingObj.ObjectiveCode,
                existingTitle = existingObj.TitleEn,
                perspectiveId = persp.PerspectiveId
            });
        }

        var perspChanged = o.PerspectiveId != targetPerspId;
        o.PerspectiveId = targetPerspId;
        o.ObjectiveCode = codeTrim;
        o.TitleEn = titleTrim; o.TitleAm = req.TitleAm; o.Description = req.Description;
        o.WeightPct = Math.Clamp(req.WeightPct, 0, 100); o.OwnerUnitId = req.OwnerUnitId;
        o.OwnerEmployeeId = req.OwnerEmployeeId ?? o.OwnerEmployeeId; o.ThemeId = req.ThemeId;
        if (o.IsInheritedConfig) o.IsLocallyOverridden = true;
        if (perspChanged)
        {
            var canonCat = CanonicalCategoryForPerspective(persp.PerspectiveCode);
            var childKpis = await _db.KPIs.Where(k => k.ObjectiveId == objectiveId).ToListAsync();
            foreach (var ck in childKpis) { ck.PerspectiveId = targetPerspId; ck.Category = canonCat; }
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicObjective", o.ObjectiveId, "UPDATED", _user.UserId, null, o.ObjectiveCode, null);
        return Ok(o);
    }

    [HttpPost("objectives/{objectiveId:guid}/transition")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> TransitionObjective(Guid objectiveId, CycleTransitionRequest req)
    {
        try
        {
            var o = await _planning.TransitionObjectiveAsync(objectiveId, req.Action, req.Comment, _user.UserId ?? "system", IsAdmin, HttpContext.RequestAborted);
            return Ok(o);
        }
        catch (Exception ex) { return MapPlanningError(ex); }
    }

    [HttpDelete("objectives/{objectiveId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeleteObjective(Guid objectiveId)
    {
        var o = await _db.StrategicObjectives.FirstOrDefaultAsync(x => x.ObjectiveId == objectiveId);
        if (o is null) return NotFound();
        if (await _db.KPIs.AnyAsync(k => k.ObjectiveId == objectiveId))
            return Conflict(new { error = "ERR_OBJECTIVE_HAS_KPIS", details = "Delete or reassign KPIs under this objective first." });
        if (await _db.ObjectiveCascadingLinks.AnyAsync(l => l.ParentObjectiveId == objectiveId || l.ChildObjectiveId == objectiveId))
            return Conflict(new { error = "ERR_OBJECTIVE_CASCADED", details = "Remove cascading links referencing this objective first." });
        _db.StrategicObjectives.Remove(o);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicObjective", objectiveId, "DELETED", _user.UserId, null, o.ObjectiveCode, null);
        return NoContent();
    }

    [HttpGet("kpis")]
    public Task<IActionResult> ListKpis(Guid? objectiveId, Guid? cycleId, Guid? perspectiveId, int page = 1, int pageSize = 100)
    {
        var q = _db.KPIs.AsNoTracking().AsQueryable();
        if (objectiveId is Guid oid) q = q.Where(k => k.ObjectiveId == oid);
        if (perspectiveId is Guid pid)
        {
            var objIdsInPersp = _db.StrategicObjectives.AsNoTracking().Where(o => o.PerspectiveId == pid).Select(o => o.ObjectiveId);
            q = q.Where(k => k.PerspectiveId == pid || objIdsInPersp.Contains(k.ObjectiveId));
        }
        else if (cycleId is Guid cid && objectiveId is null)
        {
            var objIds = _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cid).Select(o => o.ObjectiveId);
            q = q.Where(k => objIds.Contains(k.ObjectiveId));
        }
        return PagedAsync(q.OrderBy(k => k.KpiCode), page, pageSize);
    }

    [HttpGet("kpis/check-duplicate")]
    public async Task<IActionResult> CheckDuplicateKpi(Guid? objectiveId, Guid? perspectiveId, string? code, string? name, Guid? excludeId)
    {
        Guid? resolvedPerspId = perspectiveId is Guid pid && pid != Guid.Empty ? pid : null;
        if (resolvedPerspId is null && objectiveId is Guid oid && oid != Guid.Empty)
        {
            resolvedPerspId = await _db.StrategicObjectives.AsNoTracking()
                .Where(o => o.ObjectiveId == oid).Select(o => (Guid?)o.PerspectiveId).FirstOrDefaultAsync();
        }
        if (resolvedPerspId is null)
            return Ok(new { duplicate = false, matches = Array.Empty<object>() });

        var normCode = (code ?? "").Trim().ToLowerInvariant();
        var normName = (name ?? "").Trim().ToLowerInvariant();
        if (normCode.Length == 0 && normName.Length == 0)
            return Ok(new { duplicate = false, matches = Array.Empty<object>() });

        var objIdsInPersp = _db.StrategicObjectives.AsNoTracking().Where(o => o.PerspectiveId == resolvedPerspId.Value).Select(o => o.ObjectiveId);
        var q = _db.KPIs.AsNoTracking().Where(k => k.PerspectiveId == resolvedPerspId.Value || objIdsInPersp.Contains(k.ObjectiveId));
        if (excludeId is Guid eid && eid != Guid.Empty) q = q.Where(k => k.KpiId != eid);
        var matches = await q
            .Where(k => (normCode.Length > 0 && k.KpiCode.ToLower() == normCode)
                     || (normName.Length > 0 && k.NameEn.ToLower() == normName))
            .OrderBy(k => k.KpiCode)
            .Take(5)
            .Select(k => new
            {
                id = k.KpiId,
                code = k.KpiCode,
                name = k.NameEn,
                objectiveId = k.ObjectiveId,
                perspectiveId = k.PerspectiveId ?? resolvedPerspId,
                matchField = (normCode.Length > 0 && k.KpiCode.ToLower() == normCode) ? "CODE" : "NAME"
            })
            .ToListAsync();
        return Ok(new { duplicate = matches.Count > 0, matches });
    }

    public sealed class KpiRequest
    {
        public Guid ObjectiveId { get; set; } public Guid? PerspectiveId { get; set; } public string KpiCode { get; set; } = ""; public string NameEn { get; set; } = ""; public string? NameAm { get; set; } public string? Description { get; set; }
        public string KpiType { get; set; } = "HIGHER_IS_BETTER"; public string AccumulationMethod { get; set; } = "POINT_IN_TIME";
        public string UnitOfMeasure { get; set; } = ""; public decimal? BaselineValue { get; set; } public decimal? AnnualTargetValue { get; set; }
        public bool IsBaselineRelative { get; set; } public decimal WeightPct { get; set; } public decimal FloorPct { get; set; }
        public string? MeasurementFrequency { get; set; } public DateTimeOffset? TargetStartDateUtc { get; set; } public DateTimeOffset? TargetCompletionDateUtc { get; set; } public DateTimeOffset? MeasurementStartDateUtc { get; set; } public DateTimeOffset? MeasurementEndDateUtc { get; set; }
        public decimal CapPct { get; set; } = 120; public decimal? ToleranceInner { get; set; } public decimal? ToleranceOuter { get; set; }
        public decimal? ZeroTargetPenaltyScale { get; set; } public string EvidenceRequired { get; set; } = "OPTIONAL"; public string? MinVerificationLevel { get; set; }
        public string? Category { get; set; } public bool IsLeadingIndicator { get; set; } public Guid? OwnerUnitId { get; set; } public Guid? OwnerEmployeeId { get; set; }
        public bool SaveAsDraft { get; set; }
    }

    [HttpPost("kpis")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateKpi(KpiRequest req)
    {
        if (req.ObjectiveId == Guid.Empty)
            return BadRequest(new { error = "ERR_OBJECTIVE_REQUIRED", details = "Every KPI must be linked to a Strategic Objective under its Balanced Scorecard Perspective." });
        var obj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == req.ObjectiveId);
        if (obj is null)
            return BadRequest(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "Selected Strategic Objective does not exist." });
        var kpiCycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == obj.CycleId);
        if (kpiCycle is not null && kpiCycle.Status == "CLOSED")
            return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot create KPIs in a closed planning cycle." });
        if (req.PerspectiveId is Guid reqPid && reqPid != Guid.Empty && reqPid != obj.PerspectiveId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = "Selected KPI perspective does not match the parent Strategic Objective's perspective. Please select an objective from the same perspective." });
        var persp = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == obj.PerspectiveId);
        var perspName = persp?.NameEn ?? "selected perspective";

        if (string.IsNullOrWhiteSpace(req.KpiCode) || string.IsNullOrWhiteSpace(req.NameEn))
            return BadRequest(new { error = "ERR_KPI_CONFIG_INVALID", details = new[] { "KpiCode and NameEn are required." } });

        var codeTrim = req.KpiCode.Trim();
        var nameTrim = req.NameEn.Trim();
        var codeLower = codeTrim.ToLowerInvariant();
        var nameLower = nameTrim.ToLowerInvariant();

        var existingKpi = await _db.KPIs.AsNoTracking()
            .FirstOrDefaultAsync(k => k.PerspectiveId == obj.PerspectiveId
                && (k.KpiCode.ToLower() == codeLower || k.NameEn.ToLower() == nameLower));
        if (existingKpi is not null)
        {
            var field = string.Equals(existingKpi.KpiCode, codeTrim, StringComparison.OrdinalIgnoreCase) ? "code" : "name";
            return Conflict(new
            {
                error = "ERR_DUPLICATE_KPI",
                details = $"A KPI with the same {field} already exists under '{perspName}': {existingKpi.KpiCode} — {existingKpi.NameEn}. Please reuse the existing KPI instead of creating a duplicate.",
                existingId = existingKpi.KpiId,
                existingCode = existingKpi.KpiCode,
                existingName = existingKpi.NameEn,
                perspectiveId = obj.PerspectiveId
            });
        }

        if (!req.SaveAsDraft)
        {
            var errors = EPMS.Application.Scoring.KpiValidator.Validate(new EPMS.Application.Scoring.KpiValidator.KpiConfig(
                req.KpiType, req.AnnualTargetValue, req.BaselineValue, req.IsBaselineRelative, req.WeightPct, req.FloorPct, req.CapPct,
                req.ToleranceInner, req.ToleranceOuter, req.ZeroTargetPenaltyScale, null, true, !string.IsNullOrWhiteSpace(req.AccumulationMethod),
                req.EvidenceRequired == "MANDATORY", !string.IsNullOrWhiteSpace(req.MinVerificationLevel),
                req.MeasurementFrequency, req.TargetStartDateUtc, req.TargetCompletionDateUtc, req.MeasurementStartDateUtc, req.MeasurementEndDateUtc));
            if (errors.Count > 0) return BadRequest(new { error = "ERR_KPI_CONFIG_INVALID", details = errors });
        }

        var kpi = new KPI
        {
            ObjectiveId = req.ObjectiveId, PerspectiveId = obj.PerspectiveId, KpiCode = codeTrim, NameEn = nameTrim, NameAm = req.NameAm, Description = req.Description,
            KpiType = req.KpiType, Direction = req.KpiType, AccumulationMethod = req.AccumulationMethod, UnitOfMeasure = req.UnitOfMeasure,
            BaselineValue = req.BaselineValue, AnnualTargetValue = req.AnnualTargetValue, IsBaselineRelative = req.IsBaselineRelative,
            WeightPct = req.WeightPct, FloorPct = req.FloorPct, CapPct = req.CapPct, ToleranceInner = req.ToleranceInner,
            ToleranceOuter = req.ToleranceOuter, ZeroTargetPenaltyScale = req.ZeroTargetPenaltyScale,
            EvidenceRequired = req.EvidenceRequired, MinVerificationLevel = req.MinVerificationLevel ?? string.Empty, Status = req.SaveAsDraft ? "DRAFT" : "ACTIVE", CreatedAtUtc = DateTimeOffset.UtcNow,
            MeasurementFrequency = req.MeasurementFrequency, TargetStartDateUtc = req.TargetStartDateUtc, TargetCompletionDateUtc = req.TargetCompletionDateUtc,
            MeasurementStartDateUtc = req.MeasurementStartDateUtc, MeasurementEndDateUtc = req.MeasurementEndDateUtc,
            Category = CanonicalCategoryForPerspective(persp?.PerspectiveCode ?? req.Category), IsLeadingIndicator = req.IsLeadingIndicator, OwnerUnitId = req.OwnerUnitId, OwnerEmployeeId = req.OwnerEmployeeId
        };
        _db.KPIs.Add(kpi);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpi.KpiId, req.SaveAsDraft ? "DRAFT_SAVED" : "CREATED", _user.UserId, null, kpi.KpiCode, null);
        return Created($"/api/v1/kpis/{kpi.KpiId}", kpi);
    }

    [HttpPost("kpis/{kpiId:guid}/transition")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> TransitionKpi(Guid kpiId, CycleTransitionRequest req)
    {
        try
        {
            var k = await _planning.TransitionKpiAsync(kpiId, req.Action, req.Comment, _user.UserId ?? "system", IsAdmin, HttpContext.RequestAborted);
            return Ok(k);
        }
        catch (Exception ex) { return MapPlanningError(ex); }
    }

    [HttpPut("kpis/{kpiId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateKpi(Guid kpiId, KpiRequest req)
    {
        var kpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var targetObjId = req.ObjectiveId != Guid.Empty ? req.ObjectiveId : kpi.ObjectiveId;
        var obj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == targetObjId);
        if (obj is null)
            return BadRequest(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "Selected Strategic Objective does not exist." });
        if (req.PerspectiveId is Guid reqPid && reqPid != Guid.Empty && reqPid != obj.PerspectiveId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = "Selected KPI perspective does not match the parent Strategic Objective's perspective." });
        if (kpi.PerspectiveId is Guid existingPid && existingPid != obj.PerspectiveId)
            return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = "A KPI cannot be moved to a Strategic Objective in a different Balanced Scorecard Perspective." });

        var persp = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == obj.PerspectiveId);
        var perspName = persp?.NameEn ?? "selected perspective";
        var codeTrim = string.IsNullOrWhiteSpace(req.KpiCode) ? kpi.KpiCode : req.KpiCode.Trim();
        var nameTrim = string.IsNullOrWhiteSpace(req.NameEn) ? kpi.NameEn : req.NameEn.Trim();
        var codeLower = codeTrim.ToLowerInvariant();
        var nameLower = nameTrim.ToLowerInvariant();

        var existingKpi = await _db.KPIs.AsNoTracking()
            .FirstOrDefaultAsync(k => k.KpiId != kpiId && k.PerspectiveId == obj.PerspectiveId
                && (k.KpiCode.ToLower() == codeLower || k.NameEn.ToLower() == nameLower));
        if (existingKpi is not null)
        {
            var field = string.Equals(existingKpi.KpiCode, codeTrim, StringComparison.OrdinalIgnoreCase) ? "code" : "name";
            return Conflict(new
            {
                error = "ERR_DUPLICATE_KPI",
                details = $"A KPI with the same {field} already exists under '{perspName}': {existingKpi.KpiCode} — {existingKpi.NameEn}. Please reuse the existing KPI instead of creating a duplicate.",
                existingId = existingKpi.KpiId,
                existingCode = existingKpi.KpiCode,
                existingName = existingKpi.NameEn,
                perspectiveId = obj.PerspectiveId
            });
        }

        var objCycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == obj.CycleId);
        if (objCycle is not null && objCycle.Status == "CLOSED")
            return Conflict(new { error = "ERR_CYCLE_CLOSED", details = "Cannot edit KPIs belonging to a closed planning cycle." });

        bool isDraftSave = req.SaveAsDraft || string.Equals(kpi.Status, "DRAFT", StringComparison.OrdinalIgnoreCase);
        if (!isDraftSave)
        {
            var errors = EPMS.Application.Scoring.KpiValidator.Validate(new EPMS.Application.Scoring.KpiValidator.KpiConfig(
                req.KpiType, req.AnnualTargetValue, req.BaselineValue, req.IsBaselineRelative, req.WeightPct, req.FloorPct, req.CapPct,
                req.ToleranceInner, req.ToleranceOuter, req.ZeroTargetPenaltyScale, null, true, !string.IsNullOrWhiteSpace(req.AccumulationMethod),
                req.EvidenceRequired == "MANDATORY", !string.IsNullOrWhiteSpace(req.MinVerificationLevel),
                req.MeasurementFrequency, req.TargetStartDateUtc, req.TargetCompletionDateUtc, req.MeasurementStartDateUtc, req.MeasurementEndDateUtc));
            if (errors.Count > 0) return BadRequest(new { error = "ERR_KPI_CONFIG_INVALID", details = errors });
        }

        kpi.ObjectiveId = obj.ObjectiveId; kpi.PerspectiveId = obj.PerspectiveId; kpi.KpiCode = codeTrim;
        kpi.NameEn = nameTrim; kpi.NameAm = req.NameAm; kpi.Description = req.Description;
        kpi.KpiType = req.KpiType; kpi.Direction = req.KpiType; kpi.AccumulationMethod = req.AccumulationMethod;
        kpi.UnitOfMeasure = req.UnitOfMeasure; kpi.BaselineValue = req.BaselineValue; kpi.AnnualTargetValue = req.AnnualTargetValue;
        kpi.IsBaselineRelative = req.IsBaselineRelative; kpi.WeightPct = req.WeightPct; kpi.FloorPct = req.FloorPct; kpi.CapPct = req.CapPct;
        kpi.ToleranceInner = req.ToleranceInner; kpi.ToleranceOuter = req.ToleranceOuter; kpi.ZeroTargetPenaltyScale = req.ZeroTargetPenaltyScale;
        kpi.EvidenceRequired = req.EvidenceRequired; kpi.MinVerificationLevel = req.MinVerificationLevel ?? string.Empty;
        kpi.MeasurementFrequency = req.MeasurementFrequency; kpi.TargetStartDateUtc = req.TargetStartDateUtc; kpi.TargetCompletionDateUtc = req.TargetCompletionDateUtc;
        kpi.MeasurementStartDateUtc = req.MeasurementStartDateUtc; kpi.MeasurementEndDateUtc = req.MeasurementEndDateUtc;
        kpi.Category = CanonicalCategoryForPerspective(persp?.PerspectiveCode ?? req.Category); kpi.IsLeadingIndicator = req.IsLeadingIndicator; kpi.OwnerUnitId = req.OwnerUnitId; kpi.OwnerEmployeeId = req.OwnerEmployeeId;
        kpi.ModifiedAtUtc = DateTimeOffset.UtcNow;
        if (kpi.IsInheritedConfig) kpi.IsLocallyOverridden = true;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpi.KpiId, "UPDATED", _user.UserId, null, kpi.KpiCode, null);
        return Ok(kpi);
    }

    [HttpDelete("kpis/{kpiId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeleteKpi(Guid kpiId)
    {
        var kpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        if (await _db.PerformanceActuals.AnyAsync(a => a.KpiId == kpiId))
            return Conflict(new { error = "ERR_KPI_HAS_ACTUALS", details = "Cannot delete a KPI that already has recorded performance actuals." });
        if (await _db.SnapshotKpiLines.AnyAsync(l => l.KpiId == kpiId))
            return Conflict(new { error = "ERR_KPI_IN_SNAPSHOT", details = "Cannot delete a KPI referenced in finalized scorecard snapshots." });

        _db.KPIFormulaVersions.RemoveRange(_db.KPIFormulaVersions.Where(f => f.KpiId == kpiId));
        _db.KPIMilestones.RemoveRange(_db.KPIMilestones.Where(m => m.KpiId == kpiId));
        _db.RiskKpiLinks.RemoveRange(_db.RiskKpiLinks.Where(r => r.KpiId == kpiId));
        _db.KPIs.Remove(kpi);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpiId, "DELETED", _user.UserId, null, kpi.KpiCode, null);
        return NoContent();
    }

    public sealed class FormulaVersionRequest { public string Direction { get; set; } = ""; public string AccumulationMethod { get; set; } = ""; public decimal FloorPct { get; set; } public decimal CapPct { get; set; } public decimal? ToleranceInner { get; set; } public decimal? ToleranceOuter { get; set; } public decimal? ZeroTargetPenaltyScale { get; set; } public decimal? LateCreditPct { get; set; } public Guid? EffectiveFromPeriodId { get; set; } public string? ExpressionText { get; set; } }

    [HttpPost("kpis/{kpiId:guid}/formula-versions")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateFormulaVersion(Guid kpiId, FormulaVersionRequest req)
    {
        var kpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.ExpressionText))
        {
            var formulaErrors = FormulaEvaluator.Validate(req.ExpressionText);
            if (formulaErrors.Count > 0)
                return BadRequest(new { error = "ERR_FORMULA_INVALID", details = formulaErrors });
        }
        int next = (await _db.KPIFormulaVersions.Where(v => v.KpiId == kpiId).MaxAsync(v => (int?)v.VersionNo) ?? 0) + 1;
        var fv = new KPIFormulaVersion
        {
            KpiId = kpiId, VersionNo = next, Direction = req.Direction, AccumulationMethod = req.AccumulationMethod,
            FloorPct = req.FloorPct, CapPct = req.CapPct, ToleranceInner = req.ToleranceInner, ToleranceOuter = req.ToleranceOuter,
            ZeroTargetPenaltyScale = req.ZeroTargetPenaltyScale, LateCreditPct = req.LateCreditPct,
            EffectiveFromPeriodId = req.EffectiveFromPeriodId, ExpressionText = req.ExpressionText ?? "", ExpressionAst = req.ExpressionText ?? "", ApprovedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.KPIFormulaVersions.Add(fv);
        kpi.CurrentFormulaVersionId = fv.FormulaVersionId;
        await _db.SaveChangesAsync();
        return Created($"/api/v1/kpis/{kpiId}/formula-versions/{fv.FormulaVersionId}", fv);
    }

    [HttpGet("kpis/{kpiId:guid}/formula-versions")]
    public async Task<IActionResult> ListFormulaVersions(Guid kpiId)
        => Ok(await _db.KPIFormulaVersions.AsNoTracking().Where(v => v.KpiId == kpiId).OrderBy(v => v.VersionNo).ToListAsync());

    [HttpGet("kpis/{kpiId:guid}/milestones")]
    public async Task<IActionResult> ListMilestones(Guid kpiId)
        => Ok(await _db.KPIMilestones.AsNoTracking().Where(m => m.KpiId == kpiId).OrderBy(m => m.DueDateUtc).ToListAsync());

    public sealed class MilestonesRequest { public List<MilestoneItem> Items { get; set; } = new(); public sealed class MilestoneItem { public string TitleEn { get; set; } = ""; public string? TitleAm { get; set; } public decimal WeightPct { get; set; } public DateTimeOffset DueDateUtc { get; set; } public decimal CompletionFactorPct { get; set; } } }

    [HttpPut("kpis/{kpiId:guid}/milestones")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> ReplaceMilestones(Guid kpiId, MilestonesRequest req)
    {
        var kpi = await _db.KPIs.FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        decimal sum = req.Items.Sum(i => i.WeightPct);
        if (Math.Abs(sum - 100m) > 0.001m) return BadRequest(new { error = "ERR_KPI_CONFIG_INVALID", details = new[] { "Milestone weights must sum to 100." } });
        var existing = await _db.KPIMilestones.Where(m => m.KpiId == kpiId).ToListAsync();
        _db.KPIMilestones.RemoveRange(existing);
        foreach (var i in req.Items)
            _db.KPIMilestones.Add(new KPIMilestone { KpiId = kpiId, TitleEn = i.TitleEn, TitleAm = i.TitleAm, WeightPct = i.WeightPct, DueDateUtc = i.DueDateUtc, CompletionFactorPct = i.CompletionFactorPct });
        await _db.SaveChangesAsync();
        return Ok(new { count = req.Items.Count });
    }
}
