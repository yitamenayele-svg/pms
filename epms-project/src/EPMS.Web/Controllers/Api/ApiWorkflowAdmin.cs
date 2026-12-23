using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quartz;

namespace EPMS.Web.Controllers.Api;

/// <summary>API §18.7 Workflow + §18.8 Admin + §18.9 Reporting + §18.10 Audit.</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiWorkflowAdminController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    private readonly IntegrationSyncService _sync;
    private readonly ReportExportService _exports;
    private readonly ISchedulerFactory _schedulerFactory;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<IdentityUser> _userManager;

    private static readonly HashSet<string> CoreSystemRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        ScoringCodes.RoleSystemAdmin, ScoringCodes.RoleDirectorGeneral, ScoringCodes.RoleDeputyDirectorGeneral,
        ScoringCodes.RolePlanningDirector, ScoringCodes.RoleBranchManager, ScoringCodes.RoleDirector,
        ScoringCodes.RoleDepartmentHead, ScoringCodes.RoleTeamLeader, ScoringCodes.RoleManager,
        ScoringCodes.RoleEmployee, ScoringCodes.RoleAuditor, ScoringCodes.RoleHrOfficer
    };

    public ApiWorkflowAdminController(EpmsDbContext db, IAuditService audit, ICurrentUser user,
        IntegrationSyncService sync, ReportExportService exports, ISchedulerFactory schedulerFactory,
        RoleManager<IdentityRole> roleManager, UserManager<IdentityUser> userManager)
    {
        _db = db; _audit = audit; _user = user; _sync = sync; _exports = exports; _schedulerFactory = schedulerFactory;
        _roleManager = roleManager; _userManager = userManager;
    }

    public sealed class TransitionRequest { public string Action { get; set; } = ""; public string? Comment { get; set; } public string? NextAssigneeUserId { get; set; } public Guid? DelegationId { get; set; } }

    // ---- Workflow (§18.7) ----
    [HttpGet("workflows/inbox")]
    public async Task<IActionResult> Inbox(string? status = "RUNNING", int page = 1, int pageSize = 50)
    {
        var q = _db.WorkflowInstances.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(status)) q = q.Where(w => w.Status == status);
        if (!string.IsNullOrEmpty(_user.UserId)) q = q.Where(w => w.CurrentAssigneeUserId == _user.UserId || w.SubmittedByUserId == _user.UserId);
        var total = await q.CountAsync();
        var items = await q.OrderBy(w => w.SlaDueAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total, page, pageSize });
    }

    /// <summary>
    /// Workflow transition with v2.0 semantics: actor must be the current assignee, the submitter,
    /// an active delegate of the assignee, or a SystemAdmin; APPROVE honours the step quorum
    /// (ApprovalsReceived &lt; QuorumRequired keeps the instance RUNNING); when a WorkflowDefinition
    /// is bound, approval advances StepIndex/CurrentStepCode and RETURN steps back.
    /// </summary>
    [HttpPost("workflows/{instanceId:guid}/transition")]
    public async Task<IActionResult> WorkflowTransition(Guid instanceId, TransitionRequest req)
    {
        var w = await _db.WorkflowInstances.FirstOrDefaultAsync(x => x.WorkflowInstanceId == instanceId);
        if (w is null) return NotFound();
        string action = (req.Action ?? "").ToUpperInvariant();
        string actor = _user.UserId ?? "";
        var now = DateTimeOffset.UtcNow;

        bool isAdmin = _user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase);
        bool isAssignee = w.CurrentAssigneeUserId == actor;
        bool isSubmitter = w.SubmittedByUserId == actor;
        bool isDelegate = false;
        if (!string.IsNullOrEmpty(w.CurrentAssigneeUserId))
        {
            isDelegate = await _db.Delegations.AnyAsync(d => d.IsActive && d.DelegatorUserId == w.CurrentAssigneeUserId
                && d.DelegateUserId == actor && d.EffectiveFromUtc <= now && d.EffectiveToUtc >= now);
        }
        if (!isAdmin && !isAssignee && !isSubmitter && !isDelegate)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only the current assignee, submitter, their active delegate, or a SystemAdmin may act on this step." });
        if (w.Status is "APPROVED" or "REJECTED" or "COMPLETED" or "CANCELLED")
            return Conflict(new { error = $"Workflow instance is already {w.Status}." });

        // Definition steps (ordered JSON) drive advancement when bound.
        JsonElement[] steps = Array.Empty<JsonElement>();
        if (w.WorkflowDefinitionId is Guid defId)
        {
            var def = await _db.WorkflowDefinitions.AsNoTracking().FirstOrDefaultAsync(d => d.DefinitionId == defId);
            if (def is not null)
            {
                try
                {
                    using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(def.DefinitionJson) ? "[]" : def.DefinitionJson);
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                        steps = doc.RootElement.EnumerateArray().Select(e => e.Clone()).ToArray();
                }
                catch { steps = Array.Empty<JsonElement>(); }
            }
        }
        string? StepCodeAt(int idx) => idx >= 0 && idx < steps.Length && steps[idx].ValueKind == JsonValueKind.Object
            && steps[idx].TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
        int StepQuorumAt(int idx)
        {
            if (idx >= 0 && idx < steps.Length && steps[idx].ValueKind == JsonValueKind.Object
                && steps[idx].TryGetProperty("quorum", out var q) && q.TryGetInt32(out var n) && n > 0) return n;
            return 1;
        }
        double? StepSlaAt(int idx)
        {
            if (idx >= 0 && idx < steps.Length && steps[idx].ValueKind == JsonValueKind.Object
                && steps[idx].TryGetProperty("slaHours", out var s)) { if (s.TryGetDouble(out var h)) return h; }
            return null;
        }

        void AdvanceTo(int idx, string status)
        {
            w.StepIndex = idx;
            w.CurrentStepCode = StepCodeAt(idx) ?? w.CurrentStepCode;
            w.Status = status;
            w.ApprovalsReceived = 0;
            w.QuorumRequired = StepQuorumAt(idx);
            var sla = StepSlaAt(idx);
            w.SlaDueAtUtc = sla.HasValue ? now.AddHours(sla.Value) : w.SlaDueAtUtc;
        }

        switch (action)
        {
            case "APPROVE":
                w.ApprovalsReceived++;
                if (w.ApprovalsReceived < Math.Max(1, w.QuorumRequired))
                {
                    w.Status = "RUNNING"; // quorum not yet met — stay on step
                }
                else if (steps.Length > 0 && w.StepIndex + 1 < steps.Length)
                {
                    AdvanceTo(w.StepIndex + 1, "RUNNING");
                }
                else
                {
                    w.Status = "APPROVED";
                }
                break;
            case "REJECT":
                w.Status = "REJECTED";
                break;
            case "RETURN":
                if (steps.Length > 0 && w.StepIndex > 0) AdvanceTo(w.StepIndex - 1, "RUNNING");
                else w.Status = "RETURNED";
                break;
            case "SUBMIT":
                w.Status = "RUNNING";
                if (steps.Length > 0 && string.IsNullOrEmpty(w.CurrentStepCode)) { w.CurrentStepCode = StepCodeAt(0) ?? w.CurrentStepCode; w.QuorumRequired = StepQuorumAt(0); }
                break;
            default:
                return BadRequest(new { error = $"Unknown workflow action '{req.Action}'. Use APPROVE, REJECT, RETURN or SUBMIT." });
        }
        if (!string.IsNullOrEmpty(req.NextAssigneeUserId)) w.CurrentAssigneeUserId = req.NextAssigneeUserId;
        _db.WorkflowActionLogs.Add(new WorkflowActionLog
        {
            WorkflowInstanceId = instanceId, ToStep = w.CurrentStepCode, Action = action,
            ActorUserId = actor == "" ? "system" : actor, Comment = req.Comment, CreatedAtUtc = now
        });
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("WorkflowInstance", instanceId, $"WORKFLOW_{action}", _user.UserId, null, w.Status, null);
        return Ok(w);
    }

    [HttpGet("workflows/{instanceId:guid}/history")]
    public async Task<IActionResult> WorkflowHistory(Guid instanceId)
        => Ok(await _db.WorkflowActionLogs.AsNoTracking().Where(l => l.WorkflowInstanceId == instanceId).OrderBy(l => l.CreatedAtUtc).ToListAsync());

    public sealed class DelegationRequest { public string DelegateUserId { get; set; } = ""; public Guid? ScopeUnitId { get; set; } public DateTimeOffset EffectiveFromUtc { get; set; } public DateTimeOffset EffectiveToUtc { get; set; } public string? Reason { get; set; } }

    [HttpPost("delegations")]
    public async Task<IActionResult> CreateDelegation(DelegationRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.DelegateUserId)) return BadRequest(new { error = "DelegateUserId is required." });
        if (req.DelegateUserId == _user.UserId) return BadRequest(new { error = "You cannot delegate to yourself." });
        if (req.EffectiveToUtc <= req.EffectiveFromUtc) return BadRequest(new { error = "EffectiveToUtc must be after EffectiveFromUtc." });
        var d = new Delegation
        {
            DelegatorUserId = _user.UserId ?? "", DelegateUserId = req.DelegateUserId, ScopeUnitId = req.ScopeUnitId,
            EffectiveFromUtc = req.EffectiveFromUtc, EffectiveToUtc = req.EffectiveToUtc, IsActive = true, Reason = req.Reason
        };
        _db.Delegations.Add(d);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/delegations/{d.DelegationId}", d);
    }

    [HttpDelete("delegations/{delegationId:guid}")]
    public async Task<IActionResult> DeleteDelegation(Guid delegationId)
    {
        var d = await _db.Delegations.FirstOrDefaultAsync(x => x.DelegationId == delegationId);
        if (d is null) return NotFound();
        if (!(_user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase) || d.DelegatorUserId == _user.UserId))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only the delegator or a SystemAdmin may cancel a delegation." });
        d.IsActive = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> Notifications(bool unreadOnly = false, int page = 1, int pageSize = 50)
    {
        var q = _db.Notifications.AsNoTracking().Where(n => n.UserId == _user.UserId).AsQueryable();
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(n => n.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var unreadCount = await _db.Notifications.CountAsync(n => n.UserId == _user.UserId && !n.IsRead);
        return Ok(new { items, total, unreadCount });
    }

    [HttpPost("notifications/{notificationId:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid notificationId)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.NotificationId == notificationId);
        if (n is null) return NotFound();
        if (n.UserId != _user.UserId) return StatusCode(StatusCodes.Status403Forbidden, new { error = "You can only mark your own notifications as read." });
        n.IsRead = true; n.ReadAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(n);
    }

    [HttpPost("notifications/read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        var unread = await _db.Notifications.Where(n => n.UserId == _user.UserId && !n.IsRead).ToListAsync();
        var now = DateTimeOffset.UtcNow;
        foreach (var n in unread) { n.IsRead = true; n.ReadAtUtc = now; }
        if (unread.Count > 0) await _db.SaveChangesAsync();
        return Ok(new { updated = unread.Count });
    }

    // ---- Admin & Enterprise RBAC (§18.8) ----
    [HttpGet("admin/roles/matrix")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> RolesMatrix()
    {
        var perms = await _db.Permissions.AsNoTracking().OrderBy(p => p.Module).ThenBy(p => p.PermissionCode).ToListAsync();
        var grants = await _db.RolePermissions.AsNoTracking().ToListAsync();
        var roles = await _roleManager.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync();

        var matrix = perms.Select(p => new
        {
            permissionId = p.PermissionId,
            capability = p.PermissionCode,
            nameEn = p.NameEn ?? p.PermissionCode,
            module = p.Module ?? "General",
            description = p.Description,
            dataClassification = p.DataClassification ?? "INTERNAL",
            roles = grants.Where(g => string.Equals(g.PermissionCode, p.PermissionCode, StringComparison.OrdinalIgnoreCase))
                          .Select(g => g.RoleName).Distinct().OrderBy(x => x).ToArray()
        }).ToList();

        var assignments = await _db.RoleScopeAssignments.AsNoTracking().Take(500).ToListAsync();
        return Ok(new
        {
            matrix,
            roles = roles.Select(r => new
            {
                id = r.Id,
                name = r.Name ?? "",
                isSystemRole = CoreSystemRoles.Contains(r.Name ?? "")
            }),
            permissions = perms,
            rolePermissions = grants,
            assignments
        });
    }

    public sealed class RoleCreateRequest { public string Name { get; set; } = ""; public string? CloneFromRole { get; set; } }
    public sealed class RoleRenameRequest { public string NewName { get; set; } = ""; }
    public sealed class RolePermissionUpdateRequest { public List<RoleGrantItem> Grants { get; set; } = new(); }
    public sealed class RoleGrantItem { public string PermissionCode { get; set; } = ""; public string ScopeType { get; set; } = "GLOBAL"; public string ScopeValue { get; set; } = "*"; }

    [HttpGet("admin/roles")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> ListRoles()
    {
        var allRoles = await _roleManager.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync();
        var grants = await _db.RolePermissions.AsNoTracking().ToListAsync();
        var scopeCounts = await _db.RoleScopeAssignments.AsNoTracking()
            .GroupBy(s => s.RoleName)
            .Select(g => new { RoleName = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleName, x => x.Count, StringComparer.OrdinalIgnoreCase);

        var result = new List<object>(allRoles.Count);
        foreach (var r in allRoles)
        {
            string name = r.Name ?? "";
            var assignedUsers = await _userManager.GetUsersInRoleAsync(name);
            var permCount = grants.Count(g => string.Equals(g.RoleName, name, StringComparison.OrdinalIgnoreCase));
            result.Add(new
            {
                id = r.Id,
                name,
                isSystemRole = CoreSystemRoles.Contains(name),
                userCount = assignedUsers.Count,
                permissionCount = permCount,
                scopeCount = scopeCounts.GetValueOrDefault(name, 0)
            });
        }
        return Ok(result);
    }

    [HttpPost("admin/roles")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> CreateRole(RoleCreateRequest req)
    {
        string name = (req.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length < 2 || name.Length > 64)
            return BadRequest(new { error = "ERR_VALIDATION", details = "Role name must be between 2 and 64 characters." });
        if (await _roleManager.RoleExistsAsync(name))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"Role '{name}' already exists." });

        var role = new IdentityRole(name);
        var created = await _roleManager.CreateAsync(role);
        if (!created.Succeeded)
            return BadRequest(new { error = "ERR_IDENTITY", details = string.Join(" ", created.Errors.Select(e => e.Description)) });

        int clonedCount = 0;
        if (!string.IsNullOrWhiteSpace(req.CloneFromRole))
        {
            var srcGrants = await _db.RolePermissions.AsNoTracking()
                .Where(rp => rp.RoleName == req.CloneFromRole.Trim()).ToListAsync();
            foreach (var g in srcGrants)
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    RoleName = name,
                    PermissionCode = g.PermissionCode,
                    ScopeType = g.ScopeType,
                    ScopeValue = g.ScopeValue,
                    GrantedBy = _user.UserId ?? "system",
                    GrantedAtUtc = DateTimeOffset.UtcNow
                });
                clonedCount++;
            }
            if (clonedCount > 0) await _db.SaveChangesAsync();
        }

        await _audit.AppendAsync("IdentityRole", null, "ROLE_CREATED", _user.UserId, null, $"{name} (cloned:{clonedCount})", null);
        return Created($"/api/v1/admin/roles/{Uri.EscapeDataString(name)}", new { id = role.Id, name = role.Name, isSystemRole = false, clonedPermissions = clonedCount });
    }

    [HttpPut("admin/roles/{roleName}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> RenameRole(string roleName, RoleRenameRequest req)
    {
        if (CoreSystemRoles.Contains(roleName))
            return BadRequest(new { error = "ERR_SYSTEM_ROLE", details = $"Core system role '{roleName}' cannot be renamed." });
        var role = await _roleManager.FindByNameAsync(roleName);
        if (role is null) return NotFound();

        string newName = (req.NewName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(newName) || newName.Length < 2)
            return BadRequest(new { error = "ERR_VALIDATION", details = "NewName must be at least 2 characters." });
        if (!string.Equals(roleName, newName, StringComparison.OrdinalIgnoreCase) && await _roleManager.RoleExistsAsync(newName))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"Role '{newName}' already exists." });

        role.Name = newName;
        var res = await _roleManager.UpdateAsync(role);
        if (!res.Succeeded)
            return BadRequest(new { error = "ERR_IDENTITY", details = string.Join(" ", res.Errors.Select(e => e.Description)) });

        var perms = await _db.RolePermissions.Where(p => p.RoleName == roleName).ToListAsync();
        foreach (var p in perms) p.RoleName = newName;
        var scopes = await _db.RoleScopeAssignments.Where(s => s.RoleName == roleName).ToListAsync();
        foreach (var s in scopes) s.RoleName = newName;
        var fields = await _db.FieldAccessPolicys.Where(f => f.RoleName == roleName).ToListAsync();
        foreach (var f in fields) f.RoleName = newName;
        await _db.SaveChangesAsync();

        await _audit.AppendAsync("IdentityRole", null, "ROLE_RENAMED", _user.UserId, roleName, newName, null);
        return Ok(new { id = role.Id, name = role.Name });
    }

    [HttpDelete("admin/roles/{roleName}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> DeleteRole(string roleName)
    {
        if (CoreSystemRoles.Contains(roleName))
            return BadRequest(new { error = "ERR_SYSTEM_ROLE", details = $"Built-in role '{roleName}' is protected and cannot be deleted." });
        var role = await _roleManager.FindByNameAsync(roleName);
        if (role is null) return NotFound();

        var assignedUsers = await _userManager.GetUsersInRoleAsync(roleName);
        if (assignedUsers.Count > 0)
            return Conflict(new { error = "ERR_DEPENDENCY", details = $"Role '{roleName}' is currently assigned to {assignedUsers.Count} user(s). Reassign users first." });

        var res = await _roleManager.DeleteAsync(role);
        if (!res.Succeeded)
            return BadRequest(new { error = "ERR_IDENTITY", details = string.Join(" ", res.Errors.Select(e => e.Description)) });

        var staleGrants = await _db.RolePermissions.Where(p => p.RoleName == roleName).ToListAsync();
        if (staleGrants.Count > 0) _db.RolePermissions.RemoveRange(staleGrants);
        var staleScopes = await _db.RoleScopeAssignments.Where(s => s.RoleName == roleName).ToListAsync();
        if (staleScopes.Count > 0) _db.RoleScopeAssignments.RemoveRange(staleScopes);
        await _db.SaveChangesAsync();

        await _audit.AppendAsync("IdentityRole", null, "ROLE_DELETED", _user.UserId, roleName, null, null);
        return NoContent();
    }

    [HttpGet("admin/permissions")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> ListPermissions()
        => Ok(await _db.Permissions.AsNoTracking().OrderBy(p => p.Module).ThenBy(p => p.PermissionCode).ToListAsync());

    [HttpPost("admin/permissions")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> CreatePermission(Permission req)
    {
        string code = (req.PermissionCode ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(code))
            return BadRequest(new { error = "ERR_VALIDATION", details = "PermissionCode is required." });
        if (await _db.Permissions.AnyAsync(p => p.PermissionCode == code))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"Permission '{code}' already exists." });

        var p = new Permission
        {
            PermissionCode = code,
            NameEn = string.IsNullOrWhiteSpace(req.NameEn) ? code : req.NameEn.Trim(),
            Module = string.IsNullOrWhiteSpace(req.Module) ? "Custom" : req.Module.Trim(),
            Description = req.Description?.Trim(),
            DataClassification = string.IsNullOrWhiteSpace(req.DataClassification) ? "INTERNAL" : req.DataClassification.Trim().ToUpperInvariant()
        };
        _db.Permissions.Add(p);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Permission", p.PermissionId, "PERMISSION_CREATED", _user.UserId, null, code, null);
        return Created($"/api/v1/admin/permissions/{p.PermissionId}", p);
    }

    [HttpPut("admin/permissions/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> UpdatePermission(Guid id, Permission req)
    {
        var p = await _db.Permissions.FirstOrDefaultAsync(x => x.PermissionId == id);
        if (p is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.NameEn)) p.NameEn = req.NameEn.Trim();
        if (!string.IsNullOrWhiteSpace(req.Module)) p.Module = req.Module.Trim();
        p.Description = req.Description?.Trim();
        if (!string.IsNullOrWhiteSpace(req.DataClassification)) p.DataClassification = req.DataClassification.Trim().ToUpperInvariant();
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Permission", p.PermissionId, "PERMISSION_UPDATED", _user.UserId, null, p.PermissionCode, null);
        return Ok(p);
    }

    [HttpDelete("admin/permissions/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> DeletePermission(Guid id)
    {
        var p = await _db.Permissions.FirstOrDefaultAsync(x => x.PermissionId == id);
        if (p is null) return NotFound();
        var grants = await _db.RolePermissions.Where(g => g.PermissionCode == p.PermissionCode).ToListAsync();
        if (grants.Count > 0) _db.RolePermissions.RemoveRange(grants);
        _db.Permissions.Remove(p);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Permission", id, "PERMISSION_DELETED", _user.UserId, p.PermissionCode, null, null);
        return NoContent();
    }

    [HttpPut("admin/roles/{roleName}/permissions")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> SetRolePermissions(string roleName, RolePermissionUpdateRequest req)
    {
        var role = await _roleManager.FindByNameAsync(roleName);
        if (role is null) return NotFound(new { error = "ERR_NOT_FOUND", details = $"Role '{roleName}' not found." });

        var existing = await _db.RolePermissions.Where(rp => rp.RoleName == role.Name).ToListAsync();
        _db.RolePermissions.RemoveRange(existing);

        var now = DateTimeOffset.UtcNow;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var added = new List<RolePermission>();
        foreach (var g in req.Grants ?? new List<RoleGrantItem>())
        {
            var code = (g.PermissionCode ?? "").Trim();
            if (string.IsNullOrWhiteSpace(code) || !seen.Add(code)) continue;
            var rp = new RolePermission
            {
                RoleName = role.Name!,
                PermissionCode = code,
                ScopeType = string.IsNullOrWhiteSpace(g.ScopeType) ? "GLOBAL" : g.ScopeType.Trim().ToUpperInvariant(),
                ScopeValue = string.IsNullOrWhiteSpace(g.ScopeValue) ? "*" : g.ScopeValue.Trim(),
                GrantedBy = _user.UserId ?? "system",
                GrantedAtUtc = now
            };
            _db.RolePermissions.Add(rp);
            added.Add(rp);
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("RolePermission", null, "ROLE_PERMISSIONS_UPDATED", _user.UserId, null, $"{role.Name}: {added.Count} grants", null);
        return Ok(new { roleName = role.Name, grantCount = added.Count, grants = added });
    }

    [HttpGet("admin/users")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> ListAdminUsers()
    {
        var allUsers = await _userManager.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync();
        var links = await _db.AspNetUserLinks.AsNoTracking().ToDictionaryAsync(l => l.UserId);
        var emps = await _db.Employees.AsNoTracking().ToDictionaryAsync(e => e.EmployeeId);
        var now = DateTimeOffset.UtcNow;

        var rows = new List<object>(allUsers.Count);
        foreach (var u in allUsers)
        {
            var userRoles = await _userManager.GetRolesAsync(u);
            links.TryGetValue(u.Id, out var link);
            Employee? emp = link?.EmployeeId is Guid eid && emps.TryGetValue(eid, out var eObj) ? eObj : null;
            bool isLocked = u.LockoutEnd.HasValue && u.LockoutEnd.Value > now;
            rows.Add(new
            {
                userId = u.Id,
                userName = u.UserName,
                email = u.Email,
                roles = userRoles.OrderBy(r => r).ToArray(),
                rolesDisplay = string.Join(", ", userRoles.OrderBy(r => r)),
                employeeId = link?.EmployeeId,
                employeeName = emp?.FullNameEn,
                hrExternalId = emp?.HrExternalId,
                authorizedOrgPathPrefix = link?.AuthorizedOrgPathPrefix ?? "",
                scopeLevelStageMax = link?.ScopeLevelStageMax ?? (byte)7,
                isDelegationContext = link?.IsDelegationContext ?? false,
                isLocked,
                emailConfirmed = u.EmailConfirmed
            });
        }
        return Ok(rows);
    }

    public sealed class CreateAdminUserRequest
    {
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
        public List<string> Roles { get; set; } = new();
        public Guid? EmployeeId { get; set; }
        public string? AuthorizedOrgPathPrefix { get; set; }
        public byte? ScopeLevelStageMax { get; set; } = 7;
    }

    [HttpPost("admin/users")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> CreateAdminUser(CreateAdminUserRequest req)
    {
        string email = (req.Email ?? "").Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { error = "ERR_VALIDATION", details = "Email and initial Password are required." });

        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var res = await _userManager.CreateAsync(user, req.Password);
        if (!res.Succeeded)
            return BadRequest(new { error = "ERR_IDENTITY", details = string.Join(" ", res.Errors.Select(e => e.Description)) });

        var requestedRoles = (req.Roles ?? new List<string>()).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
        if (requestedRoles.Count > 0)
            await _userManager.AddToRolesAsync(user, requestedRoles);

        _db.AspNetUserLinks.Add(new AspNetUserLink
        {
            UserId = user.Id,
            EmployeeId = req.EmployeeId,
            AuthorizedOrgPathPrefix = string.IsNullOrWhiteSpace(req.AuthorizedOrgPathPrefix) ? "ENT/" : req.AuthorizedOrgPathPrefix.Trim(),
            ScopeLevelStageMax = req.ScopeLevelStageMax ?? 7,
            IsDelegationContext = false
        });
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("IdentityUser", null, "USER_CREATED", _user.UserId, null, $"{email} ({string.Join(",", requestedRoles)})", null);
        return Created($"/api/v1/admin/users/{user.Id}", new { userId = user.Id, email = user.Email, roles = requestedRoles });
    }

    public sealed class UpdateUserRolesRequest
    {
        public List<string> Roles { get; set; } = new();
        public Guid? EmployeeId { get; set; }
        public string? AuthorizedOrgPathPrefix { get; set; }
        public byte? ScopeLevelStageMax { get; set; }
        public bool IsDelegationContext { get; set; }
    }

    [HttpPut("admin/users/{userId}/roles")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> UpdateUserRoles(string userId, UpdateUserRolesRequest req)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return NotFound();

        var desired = (req.Roles ?? new List<string>()).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (desired.Count == 0)
            return BadRequest(new { error = "ERR_VALIDATION", details = "Assign at least one role to the user." });

        var currentRoles = await _userManager.GetRolesAsync(user);
        bool wasAdmin = currentRoles.Contains(ScoringCodes.RoleSystemAdmin, StringComparer.OrdinalIgnoreCase);
        bool willBeAdmin = desired.Contains(ScoringCodes.RoleSystemAdmin, StringComparer.OrdinalIgnoreCase);

        if (wasAdmin && !willBeAdmin)
        {
            if (string.Equals(user.Id, _user.UserId, StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { error = "ERR_SELF_LOCKOUT", details = "You cannot remove SystemAdmin from your own active session." });
            var admins = await _userManager.GetUsersInRoleAsync(ScoringCodes.RoleSystemAdmin);
            if (admins.Count <= 1)
                return Conflict(new { error = "ERR_LAST_ADMIN", details = "At least one SystemAdmin must remain active in the platform." });
        }

        var toRemove = currentRoles.Where(r => !desired.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();
        var toAdd = desired.Where(r => !currentRoles.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();
        if (toRemove.Count > 0) await _userManager.RemoveFromRolesAsync(user, toRemove);
        if (toAdd.Count > 0) await _userManager.AddToRolesAsync(user, toAdd);

        var link = await _db.AspNetUserLinks.FirstOrDefaultAsync(l => l.UserId == user.Id);
        if (link is null)
        {
            link = new AspNetUserLink { UserId = user.Id };
            _db.AspNetUserLinks.Add(link);
        }
        link.EmployeeId = req.EmployeeId;
        link.AuthorizedOrgPathPrefix = string.IsNullOrWhiteSpace(req.AuthorizedOrgPathPrefix) ? null : req.AuthorizedOrgPathPrefix.Trim();
        link.ScopeLevelStageMax = req.ScopeLevelStageMax ?? link.ScopeLevelStageMax ?? 7;
        link.IsDelegationContext = req.IsDelegationContext;
        await _db.SaveChangesAsync();

        await _audit.AppendAsync("IdentityUser", null, "USER_ROLES_UPDATED", _user.UserId, string.Join(",", currentRoles), string.Join(",", desired), null);
        return Ok(new { userId = user.Id, roles = desired, link.AuthorizedOrgPathPrefix, link.ScopeLevelStageMax });
    }

    public sealed class UserStatusRequest { public bool Locked { get; set; } }

    [HttpPut("admin/users/{userId}/status")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> SetUserStatus(string userId, UserStatusRequest req)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return NotFound();
        if (req.Locked && string.Equals(user.Id, _user.UserId, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "ERR_SELF_LOCKOUT", details = "You cannot lock your own administrator account." });

        await _userManager.SetLockoutEnabledAsync(user, true);
        await _userManager.SetLockoutEndDateAsync(user, req.Locked ? DateTimeOffset.UtcNow.AddYears(100) : null);
        await _audit.AppendAsync("IdentityUser", null, req.Locked ? "USER_LOCKED" : "USER_UNLOCKED", _user.UserId, null, user.Email, null);
        return Ok(new { userId = user.Id, isLocked = req.Locked });
    }

    public sealed class RoleScopeRequest
    {
        public string UserId { get; set; } = "";
        public string RoleName { get; set; } = "";
        public Guid? ScopeUnitId { get; set; }
        public string? ScopePathPrefix { get; set; }
        public DateTimeOffset? EffectiveFrom { get; set; }
        public DateTimeOffset? EffectiveTo { get; set; }
    }

    [HttpPost("admin/role-scopes")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> CreateRoleScope(RoleScopeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.UserId) || string.IsNullOrWhiteSpace(req.RoleName))
            return BadRequest(new { error = "ERR_VALIDATION", details = "UserId and RoleName are required." });
        string? pathPrefix = req.ScopePathPrefix;
        if (string.IsNullOrWhiteSpace(pathPrefix) && req.ScopeUnitId is Guid uid)
            pathPrefix = await _db.OrganizationalUnits.AsNoTracking().Where(u => u.UnitId == uid).Select(u => u.HierarchyPathText).FirstOrDefaultAsync();

        var item = new RoleScopeAssignment
        {
            UserId = req.UserId.Trim(),
            RoleName = req.RoleName.Trim(),
            ScopeUnitId = req.ScopeUnitId,
            ScopePathPrefix = pathPrefix,
            EffectiveFrom = req.EffectiveFrom ?? DateTimeOffset.UtcNow,
            EffectiveTo = req.EffectiveTo,
            GrantedBy = _user.UserId ?? "system"
        };
        _db.RoleScopeAssignments.Add(item);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("RoleScopeAssignment", item.RoleScopeId, "ROLE_SCOPE_CREATED", _user.UserId, null, $"{item.UserId} -> {item.RoleName}", null);
        return Created($"/api/v1/admin/role-scopes/{item.RoleScopeId}", item);
    }

    [HttpPut("admin/role-scopes/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> UpdateRoleScope(Guid id, RoleScopeRequest req)
    {
        var item = await _db.RoleScopeAssignments.FirstOrDefaultAsync(x => x.RoleScopeId == id);
        if (item is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.RoleName)) item.RoleName = req.RoleName.Trim();
        if (!string.IsNullOrWhiteSpace(req.UserId)) item.UserId = req.UserId.Trim();
        item.ScopeUnitId = req.ScopeUnitId;
        item.ScopePathPrefix = !string.IsNullOrWhiteSpace(req.ScopePathPrefix)
            ? req.ScopePathPrefix.Trim()
            : (req.ScopeUnitId is Guid uid
                ? await _db.OrganizationalUnits.AsNoTracking().Where(u => u.UnitId == uid).Select(u => u.HierarchyPathText).FirstOrDefaultAsync()
                : item.ScopePathPrefix);
        if (req.EffectiveFrom.HasValue) item.EffectiveFrom = req.EffectiveFrom.Value;
        item.EffectiveTo = req.EffectiveTo;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("RoleScopeAssignment", item.RoleScopeId, "ROLE_SCOPE_UPDATED", _user.UserId, null, $"{item.UserId} -> {item.RoleName}", null);
        return Ok(item);
    }

    [HttpDelete("admin/role-scopes/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> DeleteRoleScope(Guid id)
    {
        var item = await _db.RoleScopeAssignments.FirstOrDefaultAsync(x => x.RoleScopeId == id);
        if (item is null) return NotFound();
        _db.RoleScopeAssignments.Remove(item);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("RoleScopeAssignment", id, "ROLE_SCOPE_DELETED", _user.UserId, $"{item.UserId} -> {item.RoleName}", null, null);
        return NoContent();
    }

    [HttpGet("admin/field-policies")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> ListFieldPolicies()
        => Ok(await _db.FieldAccessPolicys.AsNoTracking().OrderBy(f => f.EntityName).ThenBy(f => f.FieldName).ToListAsync());

    [HttpPost("admin/field-policies")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> CreateFieldPolicy(FieldAccessPolicy req)
    {
        if (string.IsNullOrWhiteSpace(req.EntityName) || string.IsNullOrWhiteSpace(req.FieldName) || string.IsNullOrWhiteSpace(req.RoleName))
            return BadRequest(new { error = "ERR_VALIDATION", details = "EntityName, FieldName, and RoleName are required." });
        var policy = new FieldAccessPolicy
        {
            EntityName = req.EntityName.Trim(),
            FieldName = req.FieldName.Trim(),
            RoleName = req.RoleName.Trim(),
            AccessLevel = string.IsNullOrWhiteSpace(req.AccessLevel) ? "READ" : req.AccessLevel.Trim().ToUpperInvariant(),
            DataClassification = string.IsNullOrWhiteSpace(req.DataClassification) ? "CONFIDENTIAL" : req.DataClassification.Trim().ToUpperInvariant()
        };
        _db.FieldAccessPolicys.Add(policy);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("FieldAccessPolicy", policy.PolicyId, "FIELD_POLICY_CREATED", _user.UserId, null, $"{policy.EntityName}.{policy.FieldName} ({policy.RoleName})", null);
        return Created($"/api/v1/admin/field-policies/{policy.PolicyId}", policy);
    }

    [HttpPut("admin/field-policies/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> UpdateFieldPolicy(Guid id, FieldAccessPolicy req)
    {
        var policy = await _db.FieldAccessPolicys.FirstOrDefaultAsync(f => f.PolicyId == id);
        if (policy is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.EntityName)) policy.EntityName = req.EntityName.Trim();
        if (!string.IsNullOrWhiteSpace(req.FieldName)) policy.FieldName = req.FieldName.Trim();
        if (!string.IsNullOrWhiteSpace(req.RoleName)) policy.RoleName = req.RoleName.Trim();
        if (!string.IsNullOrWhiteSpace(req.AccessLevel)) policy.AccessLevel = req.AccessLevel.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(req.DataClassification)) policy.DataClassification = req.DataClassification.Trim().ToUpperInvariant();
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("FieldAccessPolicy", policy.PolicyId, "FIELD_POLICY_UPDATED", _user.UserId, null, $"{policy.EntityName}.{policy.FieldName} ({policy.RoleName})", null);
        return Ok(policy);
    }

    [HttpDelete("admin/field-policies/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> DeleteFieldPolicy(Guid id)
    {
        var policy = await _db.FieldAccessPolicys.FirstOrDefaultAsync(f => f.PolicyId == id);
        if (policy is null) return NotFound();
        _db.FieldAccessPolicys.Remove(policy);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("FieldAccessPolicy", id, "FIELD_POLICY_DELETED", _user.UserId, $"{policy.EntityName}.{policy.FieldName}", null, null);
        return NoContent();
    }

    public sealed class PolicyRequest { public string ValueJson { get; set; } = ""; }

    [HttpPut("admin/policies/{key}")]
    [Authorize(Policy = EpmsPolicies.PoliciesManage)]
    public async Task<IActionResult> SetPolicy(string key, PolicyRequest req)
    {
        var p = await _db.SystemPolicies.FirstOrDefaultAsync(x => x.PolicyKey == key);
        if (p is null)
        {
            p = new SystemPolicy { PolicyKey = key, PolicyValueJson = req.ValueJson, ValueType = "JSON", VersionNo = 1, ModifiedBy = _user.UserId, ModifiedAtUtc = DateTimeOffset.UtcNow };
            _db.SystemPolicies.Add(p);
        }
        else { p.PolicyValueJson = req.ValueJson; p.VersionNo += 1; p.ModifiedBy = _user.UserId; p.ModifiedAtUtc = DateTimeOffset.UtcNow; }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("SystemPolicy", null, "POLICY_UPDATED", _user.UserId, null, key, null);
        return Ok(p);
    }

    [HttpGet("admin/calendars/holidays")]
    public async Task<IActionResult> Holidays(int? year)
    {
        var q = _db.EthiopianHolidays.AsNoTracking().AsQueryable();
        if (year is int y) q = q.Where(h => h.HolidayDate.Year == y || h.IsRecurringAnnual);
        return Ok(await q.OrderBy(h => h.HolidayDate).ToListAsync());
    }

    public sealed class HolidayRequest { public DateTime HolidayDate { get; set; } public string NameEn { get; set; } = ""; public string? NameAm { get; set; } public bool IsRecurringAnnual { get; set; } }

    [HttpPost("admin/calendars/holidays")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateHoliday(HolidayRequest req)
    {
        var h = new EthiopianHoliday { HolidayDate = req.HolidayDate, NameEn = req.NameEn, NameAm = req.NameAm, IsRecurringAnnual = req.IsRecurringAnnual, YearKey = req.IsRecurringAnnual ? null : req.HolidayDate.Year };
        _db.EthiopianHolidays.Add(h);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/admin/calendars/holidays/{h.HolidayId}", h);
    }

    [HttpGet("admin/jobs")]
    public IActionResult Jobs() => Ok(new[]
    {
        new { code = "JOB-01", name = "Enterprise Consolidation Engine" },
        new { code = "JOB-02", name = "Overdue Task & SLA Escalation Sweep" },
        new { code = "JOB-03", name = "Evidence Integrity Verifier" },
        new { code = "JOB-04", name = "Anomaly & Gaming Pattern Detector" },
        new { code = "JOB-05", name = "Auto-PIP Trigger" },
        new { code = "JOB-06", name = "HR & ERP Idempotent Sync" },
        new { code = "JOB-07", name = "Transactional Outbox Dispatcher" },
        new { code = "JOB-08", name = "Retention & WORM Archive Sweep" },
        new { code = "JOB-09", name = "Report Subscription Runner" }
    });

    [HttpPost("admin/jobs/{jobCode}/run")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> RunJob(string jobCode)
    {
        string code = jobCode.ToUpperInvariant();
        if (!code.StartsWith("JOB-")) return BadRequest(new { error = "Unknown job code." });
        var scheduler = await _schedulerFactory.GetScheduler();
        await scheduler.TriggerJob(new JobKey(code, "DEFAULT"));
        await _audit.AppendAsync("BackgroundJob", null, "JOB_TRIGGERED", _user.UserId, null, code, null);
        return Accepted(new { jobCode = code, status = "TRIGGERED", note = "Quartz immediate trigger issued; watch JobRunLogs / SCR-50 monitor for completion." });
    }

    [HttpGet("admin/integrations")]
    [Authorize(Policy = EpmsPolicies.IntegrationsManage)]
    public async Task<IActionResult> Integrations() => Ok(await _db.IntegrationRegistries.AsNoTracking().ToListAsync());

    public sealed class SyncRequest { public Guid? IntegrationId { get; set; } public List<JsonElement> Records { get; set; } = new(); }

    [HttpPost("integrations/hr/sync")]
    [Authorize(Policy = EpmsPolicies.IntegrationsManage)]
    public async Task<IActionResult> HrSync(SyncRequest req)
    {
        var outcome = await _sync.HrSyncAsync(req.Records ?? new List<JsonElement>(), req.IntegrationId);
        await _audit.AppendAsync("IntegrationRegistry", req.IntegrationId, "HR_SYNC", _user.UserId, null, $"{outcome.Accepted} accepted, {outcome.Rejected} rejected", null);
        return Ok(new { outcome.BatchId, outcome.Accepted, outcome.Rejected, outcome.Skipped, outcome.Errors });
    }

    [HttpPost("integrations/erp/actuals")]
    [Authorize(Policy = EpmsPolicies.IntegrationsManage)]
    public async Task<IActionResult> ErpActuals(SyncRequest req)
    {
        var outcome = await _sync.ErpActualsAsync(req.Records ?? new List<JsonElement>(), req.IntegrationId);
        await _audit.AppendAsync("IntegrationRegistry", req.IntegrationId, "ERP_ACTUALS_SYNC", _user.UserId, null, $"{outcome.Accepted} accepted, {outcome.Rejected} rejected", null);
        return Ok(new { outcome.BatchId, outcome.Accepted, outcome.Rejected, outcome.Skipped, outcome.Errors });
    }

    // ---- Reporting & dashboards (§18.9) ----
    [HttpGet("reports/catalogue")]
    public IActionResult ReportCatalogue()
        => Ok(ReportDataService.Catalogue.Select(c => new { code = c.Code, name = c.Name, kind = c.Kind }));

    public sealed class ExportRequest { public string ReportCode { get; set; } = ""; public string Format { get; set; } = "CSV"; public string? ParametersJson { get; set; } }

    /// <summary>Governed report export (v2.0): executes real RPT data and stores the artifact.</summary>
    [HttpPost("reports/export-async")]
    public async Task<IActionResult> ExportAsync(ExportRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.ReportCode)) return BadRequest(new { error = "ReportCode is required." });
        var job = await _exports.ExecuteAsync(req.ReportCode, req.Format, req.ParametersJson, _user.UserId ?? "system");
        if (job.Status == "FAILED") return StatusCode(500, new { job.ExportId, job.Status, job.Error });
        await _audit.AppendAsync("ReportExportJob", job.ExportId, "REPORT_EXPORTED", _user.UserId, null, $"{job.ReportCode} {job.Format}", null);
        return Accepted(new { job.ExportId, job.Status, job.ReportCode, job.Format, job.ArtifactBlobUri, job.ContentType, job.ArtifactSizeBytes });
    }

    [HttpGet("reports/exports/{exportId:guid}")]
    public async Task<IActionResult> ExportStatus(Guid exportId)
    {
        var job = await _db.ReportExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.ExportId == exportId);
        if (job is null) return NotFound(new { error = "Export not found." });
        return Ok(new { job.ExportId, job.ReportCode, job.Format, job.Status, job.ArtifactBlobUri, job.ContentType, job.ArtifactSizeBytes, job.Error, job.CreatedAtUtc, job.CompletedAtUtc });
    }

    [HttpGet("dashboards/executive")]
    public async Task<IActionResult> ExecutiveDashboard(Guid? cycleId, Guid? periodId)
    {
        // v2.0: honours cycle/period filters with latest-snapshot selection; perspective rollup via KPI lines.
        var snapQ = _db.ScorecardSnapshots.AsNoTracking().Where(s => s.SubjectType == ScoringCodes.SubjectUnit);
        if (cycleId is Guid c) snapQ = snapQ.Where(s => s.CycleId == c);
        if (periodId is Guid p) snapQ = snapQ.Where(s => s.PeriodId == p);
        var all = await snapQ.ToListAsync();
        var latest = all.GroupBy(s => new { s.SubjectId, s.PeriodId })
            .Select(g => g.OrderByDescending(s => s.SnapshotVersion).First()).ToList();
        var topUnits = latest.OrderByDescending(s => s.FinalScore).Take(50)
            .Select(s => new { s.SubjectId, s.FinalScore, s.FinalRating, s.CompletenessPct, s.PeriodId }).ToList();

        var latestIds = latest.Select(s => s.SnapshotId).ToHashSet();
        var lines = await (from l in _db.SnapshotKpiLines.AsNoTracking()
                           join k in _db.KPIs.AsNoTracking() on l.KpiId equals k.KpiId
                           join o in _db.StrategicObjectives.AsNoTracking() on k.ObjectiveId equals o.ObjectiveId
                           join pr in _db.Perspectives.AsNoTracking() on o.PerspectiveId equals pr.PerspectiveId
                           where l.LineType == "KPI" && latestIds.Contains(l.SnapshotId)
                           select new { pr.PerspectiveCode, pr.NameEn, l.AchievementPct }).ToListAsync();
        var byPerspective = lines.GroupBy(l => new { l.PerspectiveCode, l.NameEn })
            .Select(g => new
            {
                perspectiveCode = g.Key.PerspectiveCode,
                perspective = g.Key.NameEn,
                avgAchievementPct = g.Where(x => x.AchievementPct.HasValue).Select(x => x.AchievementPct!.Value).DefaultIfEmpty(0m).Average(),
                kpiLines = g.Count()
            }).OrderBy(x => x.perspectiveCode).ToList();

        var totalEmployees = await _db.Employees.CountAsync();
        return Ok(new { topUnits, byPerspective, totalEmployees, latestSnapshots = latest.Count });
    }

    [HttpGet("dashboards/mine")]
    public async Task<IActionResult> MyDashboard()
    {
        var empId = _user.EmployeeId;
        var snapshot = empId is Guid eid ? await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectId == eid).OrderByDescending(s => s.FinalizedAtUtc).FirstOrDefaultAsync() : null;
        var myTasks = empId is Guid e2 ? await _db.OperationalTasks.CountAsync(t => t.AssignedToEmployeeId == e2 && t.Status != "COMPLETED") : 0;
        var notifications = await _db.Notifications.CountAsync(n => n.UserId == _user.UserId && !n.IsRead);
        return Ok(new { employeeId = empId, latestScore = snapshot?.FinalScore, latestRating = snapshot?.FinalRating, openTasks = myTasks, unreadNotifications = notifications });
    }

    // ---- Audit (§18.10) ----
    [HttpGet("audit/score-trail")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> ScoreTrail(string? entityType, Guid? entityId, DateTimeOffset? from, DateTimeOffset? to, int page = 1, int pageSize = 50)
    {
        var q = _db.ScoreAuditTrails.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(entityType)) q = q.Where(a => a.EntityType == entityType);
        if (entityId is Guid e) q = q.Where(a => a.EntityId == e);
        if (from is DateTimeOffset f) q = q.Where(a => a.CreatedAtUtc >= f);
        if (to is DateTimeOffset t) q = q.Where(a => a.CreatedAtUtc <= t);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(a => a.EventSeq).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total, page, pageSize });
    }

    [HttpGet("audit/evidence-custody/{evidenceId:guid}")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> EvidenceCustody(Guid evidenceId)
        => Ok(await _db.EvidenceCustodyLogs.AsNoTracking().Where(c => c.EvidenceId == evidenceId).OrderBy(c => c.CreatedAtUtc).ToListAsync());

    public sealed class LegalHoldRequest { public string SubjectType { get; set; } = "EVIDENCE"; public Guid SubjectId { get; set; } public string Reason { get; set; } = ""; }

    [HttpPost("audit/legal-holds")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> PlaceLegalHold(LegalHoldRequest req)
    {
        var hold = new LegalHold { SubjectType = req.SubjectType, SubjectId = req.SubjectId, Reason = req.Reason, PlacedBy = _user.UserId ?? "system", PlacedAtUtc = DateTimeOffset.UtcNow };
        _db.LegalHolds.Add(hold);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("LegalHold", hold.LegalHoldId, "PLACED", _user.UserId, null, req.Reason, null);
        return Created($"/api/v1/audit/legal-holds/{hold.LegalHoldId}", hold);
    }

    [HttpPost("audit/legal-holds/{holdId:guid}/release")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> ReleaseLegalHold(Guid holdId)
    {
        var hold = await _db.LegalHolds.FirstOrDefaultAsync(h => h.LegalHoldId == holdId);
        if (hold is null) return NotFound();
        hold.ReleasedBy = _user.UserId; hold.ReleasedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(hold);
    }
}
