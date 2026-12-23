using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Authoritative Phase 1 API: Company &amp; Multi-Branch Setup, Cycle-Safe Org Hierarchy,
/// Position Structure, Employee Registration/Transfer/Promotion/Acting Lifecycle,
/// Integrity Diagnostics, Setup Readiness, and Scoped Security Role Assignments.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/org-setup")]
public sealed class ApiOrgSetupController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly OrgLifecycleService _org;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;
    private readonly UserManager<IdentityUser> _users;
    private readonly RoleManager<IdentityRole> _roles;

    public ApiOrgSetupController(
        EpmsDbContext db,
        OrgLifecycleService org,
        ICurrentUser user,
        IAuditService audit,
        UserManager<IdentityUser> users,
        RoleManager<IdentityRole> roles)
    {
        _db = db;
        _org = org;
        _user = user;
        _audit = audit;
        _users = users;
        _roles = roles;
    }

    private string Actor => _user.UserId ?? "system";

    private IActionResult MapError(Exception ex) => ex switch
    {
        KeyNotFoundException => NotFound(new { error = "ERR_NOT_FOUND", details = ex.Message }),
        InvalidOperationException when ex.Message.StartsWith("ERR_DUPLICATE", StringComparison.Ordinal)
            => Conflict(new { error = "ERR_CONFLICT", details = ex.Message }),
        InvalidOperationException when ex.Message.Contains("ERR_UNIT_HAS_", StringComparison.Ordinal)
            => Conflict(new { error = "ERR_UNIT_IN_USE", details = ex.Message }),
        InvalidOperationException => BadRequest(new { error = "ERR_VALIDATION", details = ex.Message }),
        _ => StatusCode(500, new { error = "ERR_INTERNAL", details = "An unexpected error occurred." })
    };

    // ---- 1. Readiness, Tiers & Integrity Diagnostics ----
    [HttpGet("tiers")]
    public IActionResult GetTiers() => Ok(OrgHierarchyValidator.StandardTiers);

    [HttpGet("readiness")]
    public async Task<IActionResult> GetReadiness(CancellationToken ct)
    {
        var report = await _org.ValidateHierarchyIntegrityAsync(ct);
        return Ok(report.Readiness);
    }

    [HttpGet("integrity-report")]
    public async Task<IActionResult> GetIntegrityReport(CancellationToken ct)
    {
        var report = await _org.ValidateHierarchyIntegrityAsync(ct);
        return Ok(report);
    }

    // ---- 2. Company Setup (LegalEntity) ----
    [HttpGet("company")]
    public async Task<IActionResult> GetCompany(CancellationToken ct)
    {
        var company = await _db.LegalEntitys.AsNoTracking()
            .OrderByDescending(l => l.IsActive)
            .ThenBy(l => l.EntityCode)
            .FirstOrDefaultAsync(ct);
        return Ok(company);
    }

    [HttpPut("company")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> SaveCompany([FromBody] OrgLifecycleService.CompanySetupRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.UpsertCompanyAsync(req, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    // ---- 3. Headquarters & Multi-Branch Setup ----
    [HttpGet("branches")]
    public async Task<IActionResult> ListBranches(CancellationToken ct)
    {
        var branches = await _db.Branchs.AsNoTracking().OrderBy(b => b.BranchCode).ToListAsync(ct);
        var empIds = branches.SelectMany(b => new[] { b.ManagerEmployeeId, b.ExecutiveEmployeeId })
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var empNames = empIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmployeeId))
                .ToDictionaryAsync(e => e.EmployeeId, e => e.FullNameEn, ct);
        var unitCounts = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.BranchId != null && u.EffectiveTo == null && u.IsActive)
            .GroupBy(u => u.BranchId!.Value)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count, ct);
        var empCounts = await _db.Employees.AsNoTracking()
            .Where(e => e.BranchId != null && e.EmploymentStatus == "ACTIVE")
            .GroupBy(e => e.BranchId!.Value)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count, ct);

        return Ok(branches.Select(b => new
        {
            b.BranchId, b.BranchCode, b.NameEn, b.NameAm, b.RegionCode, b.RegionId,
            b.BranchType, b.CostCenterCode, b.Address, b.TimeZoneId, b.ParentBranchId,
            b.ManagerEmployeeId,
            managerName = b.ManagerEmployeeId is Guid m && empNames.TryGetValue(m, out var mn) ? mn : null,
            b.ExecutiveEmployeeId,
            executiveName = b.ExecutiveEmployeeId is Guid ex && empNames.TryGetValue(ex, out var en) ? en : null,
            b.IsActive,
            unitCount = unitCounts.TryGetValue(b.BranchId, out var uc) ? uc : 0,
            employeeCount = empCounts.TryGetValue(b.BranchId, out var ec) ? ec : 0
        }));
    }

    [HttpPost("branches")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> CreateBranch([FromBody] OrgLifecycleService.BranchUpsertRequest req, CancellationToken ct)
    {
        try
        {
            var b = await _org.CreateBranchAsync(req, Actor, ct);
            return Created($"/api/v1/org-setup/branches/{b.BranchId}", b);
        }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpPut("branches/{branchId:guid}")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> UpdateBranch(Guid branchId, [FromBody] OrgLifecycleService.BranchUpsertRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.UpdateBranchAsync(branchId, req, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpPost("branches/{branchId:guid}/toggle-active")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> ToggleBranchActive(Guid branchId, CancellationToken ct)
    {
        var b = await _db.Branchs.FirstOrDefaultAsync(x => x.BranchId == branchId, ct);
        if (b is null) return NotFound();
        if (b.IsActive && await _db.Employees.AnyAsync(e => e.BranchId == branchId && e.EmploymentStatus == "ACTIVE", ct))
            return Conflict(new { error = "ERR_BRANCH_HAS_EMPLOYEES", details = "Transfer active employees out of this branch before deactivating it." });
        b.IsActive = !b.IsActive;
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("Branch", b.BranchId, b.IsActive ? "ACTIVATED" : "DEACTIVATED", Actor, null, b.BranchCode, null, ct: ct);
        return Ok(b);
    }

    // ---- 4. Organizational Units (Cycle-Safe CRUD + Reparent + Archive) ----
    [HttpPost("units")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> CreateUnit([FromBody] OrgLifecycleService.UnitUpsertRequest req, CancellationToken ct)
    {
        try
        {
            var u = await _org.CreateUnitAsync(req, Actor, ct);
            return Created($"/api/v1/org/units/{u.UnitId}", u);
        }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpPut("units/{unitId:guid}")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> UpdateUnit(Guid unitId, [FromBody] OrgLifecycleService.UnitUpsertRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.UpdateUnitAsync(unitId, req, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    public sealed class ReparentRequest { public Guid? NewParentUnitId { get; set; } public string? Reason { get; set; } }

    [HttpPost("units/{unitId:guid}/reparent")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> ReparentUnit(Guid unitId, [FromBody] ReparentRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.ReparentUnitAsync(unitId, req.NewParentUnitId, req.Reason, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    public sealed class ReasonRequest { public string? Reason { get; set; } }

    [HttpPost("units/{unitId:guid}/archive")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> ArchiveUnit(Guid unitId, [FromBody] ReasonRequest? req, CancellationToken ct)
    {
        try { return Ok(await _org.ArchiveUnitAsync(unitId, req?.Reason, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    // ---- 5. Positions & Reporting Hierarchy ----
    [HttpGet("positions")]
    public async Task<IActionResult> ListPositions(CancellationToken ct)
    {
        var positions = await _db.JobPositions.AsNoTracking().OrderBy(p => p.TierRank ?? 99).ThenBy(p => p.PositionCode).ToListAsync(ct);
        var byId = positions.ToDictionary(p => p.JobPositionId, p => $"{p.PositionCode} — {p.TitleEn}");
        var fams = await _db.JobFamilies.AsNoTracking().ToDictionaryAsync(f => f.JobFamilyId, f => f.NameEn, ct);
        return Ok(positions.Select(p => new
        {
            p.JobPositionId, p.PositionCode, p.TitleEn, p.TitleAm, p.JobFamilyId,
            jobFamilyName = p.JobFamilyId is Guid fid && fams.TryGetValue(fid, out var fn) ? fn : null,
            p.TierCode, p.TierRank, p.ReportsToPositionId,
            reportsToLabel = p.ReportsToPositionId is Guid rid && byId.TryGetValue(rid, out var rl) ? rl : null,
            p.MaxHeadcount, p.Responsibilities, p.IsManagerial, p.DefaultCompetencyWeightPct, p.IsActive
        }));
    }

    [HttpPost("positions")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> CreatePosition([FromBody] OrgLifecycleService.PositionUpsertRequest req, CancellationToken ct)
    {
        try
        {
            var p = await _org.UpsertPositionAsync(null, req, Actor, ct);
            return Created($"/api/v1/org-setup/positions/{p.JobPositionId}", p);
        }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpPut("positions/{positionId:guid}")]
    [Authorize(Policy = EpmsPolicies.OrgSetupManage)]
    public async Task<IActionResult> UpdatePosition(Guid positionId, [FromBody] OrgLifecycleService.PositionUpsertRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.UpsertPositionAsync(positionId, req, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    // ---- 6. Employee Lifecycle (Register, Update, Transfer, Promote, Acting, History) ----
    [HttpPost("employees")]
    [Authorize(Policy = EpmsPolicies.EmployeeLifecycleManage)]
    public async Task<IActionResult> RegisterEmployee([FromBody] OrgLifecycleService.RegisterEmployeeRequest req, CancellationToken ct)
    {
        try
        {
            var emp = await _org.RegisterEmployeeAsync(req, Actor, ct);
            return Created($"/api/v1/employees/{emp.EmployeeId}", emp);
        }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpPut("employees/{employeeId:guid}")]
    [Authorize(Policy = EpmsPolicies.EmployeeLifecycleManage)]
    public async Task<IActionResult> UpdateEmployeeProfile(Guid employeeId, [FromBody] OrgLifecycleService.RegisterEmployeeRequest req, CancellationToken ct)
    {
        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId, ct);
        if (emp is null) return NotFound();
        if (string.IsNullOrWhiteSpace(req.FullNameEn)) return BadRequest(new { error = "ERR_VALIDATION", details = "FullNameEn is required." });
        if (!OrgHierarchyValidator.IsValidEmploymentStatus(req.EmploymentStatus))
            return BadRequest(new { error = "ERR_VALIDATION", details = $"Invalid EmploymentStatus '{req.EmploymentStatus}'." });

        if (req.SupervisorEmployeeId is Guid newSup && newSup != Guid.Empty && newSup != emp.SupervisorEmployeeId)
        {
            var edges = await _db.Employees.AsNoTracking()
                .Where(e => e.EmploymentStatus == "ACTIVE")
                .Select(e => new { e.EmployeeId, e.SupervisorEmployeeId })
                .ToListAsync(ct);
            if (OrgHierarchyValidator.WouldCreateSupervisorCycle(edges.Select(e => (e.EmployeeId, e.SupervisorEmployeeId)), employeeId, newSup))
                return BadRequest(new { error = "ERR_SUPERVISOR_CYCLE", details = "Supervisor assignment would create a circular reporting relationship." });
        }

        emp.FullNameEn = req.FullNameEn.Trim();
        emp.FullNameAm = req.FullNameAm?.Trim();
        emp.Email = req.Email?.Trim().ToLowerInvariant();
        emp.GradeCode = req.GradeCode?.Trim().ToUpperInvariant();
        emp.EmploymentStatus = req.EmploymentStatus.Trim().ToUpperInvariant();
        emp.EmploymentType = string.IsNullOrWhiteSpace(req.EmploymentType) ? emp.EmploymentType : req.EmploymentType.Trim().ToUpperInvariant();
        emp.WorkLocation = req.WorkLocation?.Trim();
        emp.PreferredCalendar = string.IsNullOrWhiteSpace(req.PreferredCalendar) ? emp.PreferredCalendar : req.PreferredCalendar.Trim().ToUpperInvariant();
        emp.PreferredLanguage = string.IsNullOrWhiteSpace(req.PreferredLanguage) ? emp.PreferredLanguage : req.PreferredLanguage.Trim().ToLowerInvariant();
        emp.FtePct = Math.Clamp(req.FtePct <= 0 ? 100m : req.FtePct, 1m, 100m);
        emp.ModifiedAtUtc = DateTimeOffset.UtcNow;

        // Note: unit/position/supervisor structural changes should use Transfer/Promote to keep full history.
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("Employee", emp.EmployeeId, "PROFILE_UPDATED", Actor, null, emp.FullNameEn, null, ct: ct);
        return Ok(emp);
    }

    [HttpPost("employees/{employeeId:guid}/transfer")]
    [Authorize(Policy = EpmsPolicies.EmployeeLifecycleManage)]
    public async Task<IActionResult> TransferOrPromote(Guid employeeId, [FromBody] OrgLifecycleService.TransferPromoteRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.TransferOrPromoteAsync(employeeId, req, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpPost("employees/{employeeId:guid}/acting")]
    [Authorize(Policy = EpmsPolicies.EmployeeLifecycleManage)]
    public async Task<IActionResult> CreateActingAssignment(Guid employeeId, [FromBody] OrgLifecycleService.ActingAssignmentRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.CreateActingOrSecondaryAssignmentAsync(employeeId, req, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    public sealed class EndAssignmentRequest { public DateTime EffectiveTo { get; set; } = DateTime.Today; public string? Reason { get; set; } }

    [HttpPost("assignments/{assignmentId:guid}/end")]
    [Authorize(Policy = EpmsPolicies.EmployeeLifecycleManage)]
    public async Task<IActionResult> EndAssignment(Guid assignmentId, [FromBody] EndAssignmentRequest req, CancellationToken ct)
    {
        try { return Ok(await _org.EndAssignmentAsync(assignmentId, req.EffectiveTo, req.Reason, Actor, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpGet("employees/{employeeId:guid}/history")]
    public async Task<IActionResult> EmployeeHistory(Guid employeeId, CancellationToken ct)
    {
        var assignments = await _db.EmployeeAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId)
            .OrderByDescending(a => a.EffectiveFrom)
            .ToListAsync(ct);
        var events = await _db.OrganizationalChangeEvents.AsNoTracking()
            .Where(e => e.EmployeeId == employeeId)
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(100)
            .ToListAsync(ct);
        var unitMap = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => $"{u.UnitCode} — {u.NameEn}", ct);
        var posMap = await _db.JobPositions.AsNoTracking().ToDictionaryAsync(p => p.JobPositionId, p => $"{p.PositionCode} — {p.TitleEn}", ct);
        var supIds = assignments.Where(a => a.SupervisorId.HasValue).Select(a => a.SupervisorId!.Value).Distinct().ToList();
        var supMap = supIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.Employees.AsNoTracking().Where(e => supIds.Contains(e.EmployeeId)).ToDictionaryAsync(e => e.EmployeeId, e => e.FullNameEn, ct);

        return Ok(new
        {
            assignments = assignments.Select(a => new
            {
                a.AssignmentId, a.UnitId,
                unitLabel = unitMap.TryGetValue(a.UnitId, out var ul) ? ul : a.UnitId.ToString(),
                a.JobPositionId,
                positionLabel = a.JobPositionId is Guid pid && posMap.TryGetValue(pid, out var pl) ? pl : null,
                a.SupervisorId,
                supervisorName = a.SupervisorId is Guid sid && supMap.TryGetValue(sid, out var sn) ? sn : null,
                a.AssignmentType, a.IsActing, a.AllocationPct, a.IsPrimaryScorecard,
                a.EffectiveFrom, a.EffectiveTo, a.AssignmentReason, a.EndedReason
            }),
            events
        });
    }

    [HttpGet("change-events")]
    public async Task<IActionResult> ListChangeEvents(Guid? unitId, Guid? employeeId, string? changeType, int take = 150, CancellationToken ct = default)
    {
        var q = _db.OrganizationalChangeEvents.AsNoTracking().AsQueryable();
        if (unitId is Guid u) q = q.Where(e => e.UnitId == u);
        if (employeeId is Guid emp) q = q.Where(e => e.EmployeeId == emp);
        if (!string.IsNullOrWhiteSpace(changeType)) q = q.Where(e => e.ChangeType == changeType.Trim().ToUpperInvariant());
        return Ok(await q.OrderByDescending(e => e.CreatedAtUtc).Take(Math.Clamp(take, 1, 500)).ToListAsync(ct));
    }

    // ---- 7. Security Role & Org-Scope Separation (Multi-Role RBAC) ----
    [HttpGet("role-assignments")]
    [Authorize(Policy = EpmsPolicies.RoleManage)]
    public async Task<IActionResult> ListRoleAssignments(CancellationToken ct)
    {
        var scopes = await _db.RoleScopeAssignments.AsNoTracking().OrderBy(r => r.RoleName).Take(500).ToListAsync(ct);
        var userIds = scopes.Select(s => s.UserId).Distinct().ToList();
        var userEmails = await _users.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email ?? u.UserName ?? u.Id, ct);
        var unitMap = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => $"{u.UnitCode} — {u.NameEn}", ct);
        return Ok(scopes.Select(s => new
        {
            s.RoleScopeId, s.UserId,
            userEmail = userEmails.TryGetValue(s.UserId, out var em) ? em : s.UserId,
            s.RoleName, s.ScopeUnitId,
            unitLabel = unitMap.TryGetValue(s.ScopeUnitId, out var ul) ? ul : null,
            s.ScopePathPrefix, s.EffectiveFrom, s.EffectiveTo, s.GrantedBy
        }));
    }

    public sealed class RoleScopeRequest
    {
        public string UserEmail { get; set; } = "";
        public string RoleName { get; set; } = "";
        public Guid ScopeUnitId { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
    }

    [HttpPost("role-assignments")]
    [Authorize(Policy = EpmsPolicies.RoleManage)]
    public async Task<IActionResult> GrantRoleScope([FromBody] RoleScopeRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.UserEmail) || string.IsNullOrWhiteSpace(req.RoleName) || req.ScopeUnitId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "UserEmail, RoleName, and ScopeUnitId are required." });
        var user = await _users.FindByEmailAsync(req.UserEmail.Trim());
        if (user is null) return NotFound(new { error = "ERR_USER_NOT_FOUND", details = $"User '{req.UserEmail}' was not found." });
        if (!await _roles.RoleExistsAsync(req.RoleName.Trim()))
            return BadRequest(new { error = "ERR_ROLE_NOT_FOUND", details = $"Security role '{req.RoleName}' does not exist." });
        var unit = await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == req.ScopeUnitId, ct);
        if (unit is null) return BadRequest(new { error = "ERR_UNIT_NOT_FOUND", details = "Selected scope unit does not exist." });

        if (!await _users.IsInRoleAsync(user, req.RoleName.Trim()))
            await _users.AddToRoleAsync(user, req.RoleName.Trim());

        var scope = new RoleScopeAssignment
        {
            RoleScopeId = Guid.NewGuid(),
            UserId = user.Id,
            RoleName = req.RoleName.Trim(),
            ScopeUnitId = unit.UnitId,
            ScopePathPrefix = unit.HierarchyPathText,
            EffectiveFrom = req.EffectiveFrom ?? DateTime.Today,
            EffectiveTo = req.EffectiveTo,
            GrantedBy = Actor
        };
        _db.RoleScopeAssignments.Add(scope);
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("RoleScopeAssignment", scope.RoleScopeId, "ROLE_SCOPE_GRANTED", Actor, null, $"{req.UserEmail}:{req.RoleName}@{unit.UnitCode}", null, ct: ct);
        return Created($"/api/v1/org-setup/role-assignments/{scope.RoleScopeId}", scope);
    }

    [HttpDelete("role-assignments/{roleScopeId:guid}")]
    [Authorize(Policy = EpmsPolicies.RoleManage)]
    public async Task<IActionResult> RevokeRoleScope(Guid roleScopeId, CancellationToken ct)
    {
        var scope = await _db.RoleScopeAssignments.FirstOrDefaultAsync(r => r.RoleScopeId == roleScopeId, ct);
        if (scope is null) return NotFound();
        _db.RoleScopeAssignments.Remove(scope);
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("RoleScopeAssignment", roleScopeId, "ROLE_SCOPE_REVOKED", Actor, scope.RoleName, scope.ScopePathPrefix, null, ct: ct);
        return NoContent();
    }

    // ---- 8. Performance Cycle Readiness Validation ----
    [HttpPost("cycles/{cycleId:guid}/validate-readiness")]
    public async Task<IActionResult> ValidateCycleReadiness(Guid cycleId, CancellationToken ct)
    {
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId, ct);
        if (cycle is null) return NotFound();

        var integrity = await _org.ValidateHierarchyIntegrityAsync(ct);
        var configErrors = OrgHierarchyValidator.ValidateCycleConfiguration(
            cycle.FiscalYearLabel, cycle.StartDateUtc, cycle.EndDateUtc, cycle.CalendarType,
            cycle.CapPolicyDefaultPct, cycle.PipTriggerThresholdPct, cycle.AdvisoryWarningThresholdPct,
            cycle.FinalizationCompletenessGatePct, cycle.WeightTolerancePct);

        var periods = await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycleId).ToListAsync(ct);
        var perspSum = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycleId && p.IsActive).SumAsync(p => (decimal?)p.WeightPct, ct) ?? 0m;
        var issues = new List<string>(integrity.Readiness.Blockers);
        issues.AddRange(configErrors);
        if (periods.Count == 0) issues.Add("No fiscal periods are configured for this performance cycle.");
        if (perspSum > 0 && Math.Abs(perspSum - 100m) > cycle.WeightTolerancePct)
            issues.Add($"Active BSC perspective weights sum to {perspSum:0.##}% (must equal 100%).");

        return Ok(new
        {
            cycleId,
            cycleLabel = cycle.FiscalYearLabel,
            status = cycle.Status,
            isReady = issues.Count == 0,
            readinessPct = integrity.Readiness.ReadinessPct,
            periodsCount = periods.Count,
            perspectiveWeightSumPct = perspSum,
            issues
        });
    }
}
