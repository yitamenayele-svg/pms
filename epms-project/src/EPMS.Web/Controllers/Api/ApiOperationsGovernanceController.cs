using EPMS.Application;
using EPMS.Application.Alerts;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>Phase 6 REST API: KPI Variance Alerts, Governed PIPs, Notifications &amp; Production Readiness.</summary>
[ApiController]
[Authorize]
[Route("api/v1/operations")]
public sealed class ApiOperationsGovernanceController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly OperationsGovernanceService _ops;
    private readonly ICurrentUser _user;

    public ApiOperationsGovernanceController(EpmsDbContext db, OperationsGovernanceService ops, ICurrentUser user)
    {
        _db = db;
        _ops = ops;
        _user = user;
    }

    private bool Exempt => DataAccessRules.IsScopeExempt(_user.Roles);
    private string Actor => _user.UserId ?? "system";

    private async Task<List<Guid>> CallerSubtreeEmployeesAsync()
    {
        if (Exempt) return new List<Guid>();
        string? prefix = _user.OrgPathPrefix;
        if (string.IsNullOrWhiteSpace(prefix) && _user.EmployeeId is Guid empId)
        {
            var puid = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == empId).Select(e => e.PrimaryUnitId).FirstOrDefaultAsync();
            if (puid is Guid u)
                prefix = await _db.OrganizationalUnits.AsNoTracking().Where(x => x.UnitId == u).Select(x => x.HierarchyPathText).FirstOrDefaultAsync();
        }
        if (string.IsNullOrWhiteSpace(prefix)) return new List<Guid>();
        var units = await _db.OrganizationalUnits.AsNoTracking().Where(u => u.HierarchyPathText.StartsWith(prefix!)).Select(u => u.UnitId).ToListAsync();
        if (units.Count == 0) return new List<Guid>();
        return await _db.Employees.AsNoTracking().Where(e => e.PrimaryUnitId != null && units.Contains(e.PrimaryUnitId.Value)).Select(e => e.EmployeeId).ToListAsync();
    }

    private async Task<bool> CanAccessEmployeeAsync(Guid employeeId)
    {
        if (Exempt) return true;
        if (_user.EmployeeId is Guid self && self == employeeId) return true;
        bool isSup = await _db.EmployeeAssignments.AsNoTracking().AnyAsync(a => a.EmployeeId == employeeId && a.SupervisorId == _user.EmployeeId);
        if (isSup) return true;
        var subtree = await CallerSubtreeEmployeesAsync();
        return subtree.Contains(employeeId);
    }

    // ---- Alerts Policy & Rules ----
    [HttpGet("alerts/policy")]
    public async Task<IActionResult> GetPolicy() => Ok(await _ops.GetTolerancePolicyAsync());

    [HttpPut("alerts/policy")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> SavePolicy([FromBody] TolerancePolicy policy)
    {
        try { return Ok(await _ops.SaveTolerancePolicyAsync(policy, Actor)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_INVALID_POLICY", details = ex.Message }); }
    }

    [HttpGet("alerts/rules")]
    public async Task<IActionResult> ListRules()
        => Ok(await _db.AlertRules.AsNoTracking().OrderBy(r => r.EntityType).ThenBy(r => r.RuleName).ToListAsync());

    public sealed class AlertRuleRequest
    {
        public string RuleName { get; set; } = "";
        public string EntityType { get; set; } = "KPI";
        public string ConditionExpression { get; set; } = "";
        public string Severity { get; set; } = "WARNING";
        public bool IsActive { get; set; } = true;
        public decimal? WatchFloorPct { get; set; }
        public decimal? CriticalFloorPct { get; set; }
        public decimal? MaxRegressionDropPts { get; set; }
    }

    [HttpPost("alerts/rules")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateRule([FromBody] AlertRuleRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.RuleName))
            return BadRequest(new { error = "Rule name is required." });
        var rule = new AlertRule
        {
            AlertRuleId = Guid.NewGuid(),
            RuleName = req.RuleName.Trim(),
            EntityType = string.IsNullOrWhiteSpace(req.EntityType) ? "KPI" : req.EntityType.Trim(),
            ConditionExpression = req.ConditionExpression?.Trim() ?? "",
            Severity = string.IsNullOrWhiteSpace(req.Severity) ? "WARNING" : req.Severity.Trim().ToUpperInvariant(),
            IsActive = req.IsActive,
            WatchFloorPct = req.WatchFloorPct,
            CriticalFloorPct = req.CriticalFloorPct,
            MaxRegressionDropPts = req.MaxRegressionDropPts
        };
        _db.AlertRules.Add(rule);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/operations/alerts/rules/{rule.AlertRuleId}", rule);
    }

    [HttpPut("alerts/rules/{ruleId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateRule(Guid ruleId, [FromBody] AlertRuleRequest req)
    {
        var rule = await _db.AlertRules.FirstOrDefaultAsync(r => r.AlertRuleId == ruleId);
        if (rule is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.RuleName)) rule.RuleName = req.RuleName.Trim();
        if (!string.IsNullOrWhiteSpace(req.EntityType)) rule.EntityType = req.EntityType.Trim();
        rule.ConditionExpression = req.ConditionExpression?.Trim() ?? rule.ConditionExpression;
        if (!string.IsNullOrWhiteSpace(req.Severity)) rule.Severity = req.Severity.Trim().ToUpperInvariant();
        rule.IsActive = req.IsActive;
        rule.WatchFloorPct = req.WatchFloorPct;
        rule.CriticalFloorPct = req.CriticalFloorPct;
        rule.MaxRegressionDropPts = req.MaxRegressionDropPts;
        await _db.SaveChangesAsync();
        return Ok(rule);
    }

    [HttpGet("alerts/scan")]
    public async Task<IActionResult> ScanBreaches(Guid? cycleId = null, Guid? periodId = null, bool persistNotifications = false)
    {
        if (persistNotifications && !Exempt && !_user.Roles.Any(r => r is "PlanningDirector" or "DirectorGeneral" or "BranchManager" or "Director" or "SystemAdmin"))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Insufficient permissions to dispatch alerts." });
        return Ok(await _ops.ScanKpiBreachesAsync(cycleId, periodId, persistNotifications, Actor));
    }

    public sealed class EscalateAlertToPipRequest
    {
        public Guid KpiId { get; set; }
        public Guid EmployeeId { get; set; }
        public decimal TriggerScore { get; set; }
        public DateTimeOffset? DueDateUtc { get; set; }
        public string? Notes { get; set; }
    }

    [HttpPost("alerts/escalate-to-pip")]
    public async Task<IActionResult> EscalateToPip([FromBody] EscalateAlertToPipRequest req)
    {
        if (!await CanAccessEmployeeAsync(req.EmployeeId))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Outside your authorized organizational scope." });
        try
        {
            var pip = await _ops.CreatePipAsync(req.EmployeeId, null, req.KpiId, null, "KPI_BREACH", req.TriggerScore, req.DueDateUtc, req.Notes, Actor);
            return Created($"/api/v1/pips/{pip.PipId}", pip);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_PIP_ESCALATE", details = ex.Message }); }
    }

    // ---- Governed PIP Operations ----
    [HttpGet("pips/summary")]
    public async Task<IActionResult> PipSummary()
    {
        if (Exempt) return Ok(await _ops.GetPipSummaryAsync(null, null));
        var subtree = await CallerSubtreeEmployeesAsync();
        return Ok(await _ops.GetPipSummaryAsync(_user.EmployeeId, subtree));
    }

    [HttpGet("pips/{pipId:guid}/detail")]
    public async Task<IActionResult> PipDetail(Guid pipId)
    {
        var pip = await _db.ImprovementPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PipId == pipId);
        if (pip is null) return NotFound();
        if (!await CanAccessEmployeeAsync(pip.EmployeeId))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Outside your authorized organizational scope." });
        return Ok(await _ops.GetPipDetailAsync(pipId));
    }

    public sealed class PipTransitionRequest
    {
        public string TargetStatus { get; set; } = "";
        public string? Reason { get; set; }
        public string? ClosureOutcome { get; set; }
        public bool OverrideIncompleteActions { get; set; }
    }

    [HttpPost("pips/{pipId:guid}/transition")]
    public async Task<IActionResult> TransitionPip(Guid pipId, [FromBody] PipTransitionRequest req)
    {
        var pip = await _db.ImprovementPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PipId == pipId);
        if (pip is null) return NotFound();
        if (!await CanAccessEmployeeAsync(pip.EmployeeId))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Outside your authorized organizational scope." });
        try
        {
            return Ok(await _ops.TransitionPipAsync(pipId, req.TargetStatus, req.Reason, req.ClosureOutcome, req.OverrideIncompleteActions, Actor));
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_PIP_TRANSITION", details = ex.Message }); }
    }

    public sealed class UpdatePipActionRequest
    {
        public string? Title { get; set; }
        public string? Description { get; set; }
        public decimal CompletionPct { get; set; }
        public string Status { get; set; } = "";
        public DateTimeOffset? DueDateUtc { get; set; }
        public string? Notes { get; set; }
    }

    [HttpPut("pips/{pipId:guid}/actions/{actionId:guid}")]
    public async Task<IActionResult> UpdatePipAction(Guid pipId, Guid actionId, [FromBody] UpdatePipActionRequest req)
    {
        var pip = await _db.ImprovementPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PipId == pipId);
        if (pip is null) return NotFound();
        if (!await CanAccessEmployeeAsync(pip.EmployeeId))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Outside your authorized organizational scope." });
        try
        {
            return Ok(await _ops.UpdatePipActionAsync(pipId, actionId, req.Title, req.Description, req.CompletionPct, req.Status, req.DueDateUtc, req.Notes, Actor));
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_PIP_ACTION", details = ex.Message }); }
    }

    // ---- Notifications & Production Readiness ----
    [HttpPost("notifications/read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        int updated = await _ops.MarkAllNotificationsReadAsync(Actor);
        return Ok(new { updated });
    }

    [HttpGet("readiness")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> ProductionReadiness()
        => Ok(await _ops.GetProductionReadinessAsync());

    [HttpPost("outbox/retry-failed")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> RetryOutbox()
    {
        int requeued = await _ops.RetryFailedOutboxAsync(Actor);
        return Ok(new { requeued });
    }
}
