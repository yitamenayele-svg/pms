using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Phase 3 governance API: atomic multi-row draft saving, multi-branch coverage report,
/// properly grouped reconciliation detail, and one-click share rebalancing.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/cascading-governance")]
public sealed class ApiCascadingGovernanceController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly CascadingGovernanceService _svc;
    private readonly ICurrentUser _user;

    public ApiCascadingGovernanceController(EpmsDbContext db, CascadingGovernanceService svc, ICurrentUser user)
    {
        _db = db;
        _svc = svc;
        _user = user;
    }

    private bool Exempt => DataAccessRules.IsScopeExempt(_user.Roles);

    private bool IsDraftAuthorRole =>
        _user.Roles.Any(r => r is "SystemAdmin" or "PlanningDirector" or "DirectorGeneral" or "DeputyDG" or "BranchManager" or "Director" or "DepartmentHead" or "TeamLeader" or "Manager");

    public sealed class BatchDraftRequest
    {
        public Guid CycleId { get; set; }
        public Guid? PerspectiveId { get; set; }
        public Guid? ParentObjectiveId { get; set; }
        public Guid? ParentKpiId { get; set; }
        public string? CascadeMode { get; set; }
        public List<BatchDraftRowDto> Rows { get; set; } = new();

        public sealed class BatchDraftRowDto
        {
            public Guid? ChildObjectiveId { get; set; }
            public Guid? ChildKpiId { get; set; }
            public decimal? ContributionWeightPct { get; set; }
            public decimal? AllocatedTargetValue { get; set; }
            public decimal? AllocationSharePct { get; set; }
        }
    }

    public sealed class RebalanceSharesRequest
    {
        public Guid ParentObjectiveId { get; set; }
        public Guid? ParentKpiId { get; set; }
    }

    [HttpPost("drafts/batch")]
    public async Task<IActionResult> SaveBatchDrafts([FromBody] BatchDraftRequest req, CancellationToken ct)
    {
        if (!IsDraftAuthorRole)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Your role cannot create cascading drafts." });

        if (!Exempt && req.ParentObjectiveId is Guid pid && pid != Guid.Empty)
        {
            var ownerUnitId = await _db.StrategicObjectives.AsNoTracking()
                .Where(o => o.ObjectiveId == pid)
                .Select(o => (Guid?)o.OwnerUnitId)
                .FirstOrDefaultAsync(ct);
            if (ownerUnitId is Guid uid && uid != Guid.Empty)
            {
                string? prefix = _user.OrgPathPrefix;
                if (string.IsNullOrWhiteSpace(prefix) && _user.EmployeeId is Guid empId)
                {
                    var puid = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == empId).Select(e => e.PrimaryUnitId).FirstOrDefaultAsync(ct);
                    if (puid is Guid pu)
                        prefix = await _db.OrganizationalUnits.AsNoTracking().Where(x => x.UnitId == pu).Select(x => x.HierarchyPathText).FirstOrDefaultAsync(ct);
                }
                bool allowed = !string.IsNullOrWhiteSpace(prefix) && await _db.OrganizationalUnits.AsNoTracking()
                    .AnyAsync(u => u.UnitId == uid && u.HierarchyPathText.StartsWith(prefix), ct);
                if (!allowed)
                    return StatusCode(StatusCodes.Status403Forbidden, new { error = "Selected parent objective is outside your organizational scope." });
            }
        }

        var cmd = new CascadingGovernanceService.BatchDraftCommand(
            req.CycleId,
            req.PerspectiveId,
            req.ParentObjectiveId,
            req.ParentKpiId,
            req.CascadeMode,
            (req.Rows ?? new()).Select(r => new CascadingGovernanceService.BatchDraftRow(
                r.ChildObjectiveId,
                r.ChildKpiId,
                r.ContributionWeightPct,
                r.AllocatedTargetValue,
                r.AllocationSharePct)).ToList());

        var res = await _svc.SaveBatchDraftsAsync(cmd, _user.UserId, ct);
        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message, missingFields = res.Details });

        return StatusCode(res.StatusCode, new { count = res.Data!.Count, items = res.Data });
    }

    [HttpGet("cycles/{cycleId:guid}/reconciliation-detail")]
    public async Task<IActionResult> ReconciliationDetail(Guid cycleId, CancellationToken ct)
    {
        var exists = await _db.PlanningCycles.AsNoTracking().AnyAsync(c => c.CycleId == cycleId, ct);
        if (!exists) return NotFound(new { error = "ERR_CYCLE_NOT_FOUND", details = "Planning cycle not found." });
        return Ok(await _svc.EvaluateReconciliationDetailAsync(cycleId, ct));
    }

    [HttpGet("cycles/{cycleId:guid}/coverage-report")]
    public async Task<IActionResult> CoverageReport(Guid cycleId, CancellationToken ct)
    {
        var exists = await _db.PlanningCycles.AsNoTracking().AnyAsync(c => c.CycleId == cycleId, ct);
        if (!exists) return NotFound(new { error = "ERR_CYCLE_NOT_FOUND", details = "Planning cycle not found." });
        return Ok(await _svc.EvaluateCoverageAsync(cycleId, ct));
    }

    [HttpPost("cycles/{cycleId:guid}/rebalance-shares")]
    [Authorize(Policy = EpmsPolicies.CascadingAllocate)]
    public async Task<IActionResult> RebalanceShares(Guid cycleId, [FromBody] RebalanceSharesRequest req, CancellationToken ct)
    {
        var res = await _svc.AutoBalanceSharesAsync(cycleId, req.ParentObjectiveId, req.ParentKpiId, _user.UserId, ct);
        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message });
        return Ok(res.Data);
    }
}
