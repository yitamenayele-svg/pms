using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Phase 4 execution governance API: multi-level actual verification workflow,
/// verification history timeline, evidence custody review (VERIFY/REJECT/FLAG_TAMPER),
/// and execution queue summary KPIs.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/execution-governance")]
public sealed class ApiExecutionGovernanceController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly ExecutionGovernanceService _execGov;
    private readonly ICurrentUser _user;

    public ApiExecutionGovernanceController(EpmsDbContext db, ExecutionGovernanceService execGov, ICurrentUser user)
    {
        _db = db;
        _execGov = execGov;
        _user = user;
    }

    private bool Exempt => DataAccessRules.IsScopeExempt(_user.Roles);

    private bool IsApproverRole =>
        _user.Roles.Any(r => r is "SystemAdmin" or "PlanningDirector" or "DirectorGeneral" or "DeputyDG" or "Director" or "BranchManager" or "Manager" or "Auditor");

    private async Task<string?> CallerPrefixAsync(CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(_user.OrgPathPrefix)) return _user.OrgPathPrefix;
        if (_user.EmployeeId is Guid empId)
        {
            var puid = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == empId).Select(e => e.PrimaryUnitId).FirstOrDefaultAsync(ct);
            if (puid is Guid u)
                return await _db.OrganizationalUnits.AsNoTracking().Where(x => x.UnitId == u).Select(x => x.HierarchyPathText).FirstOrDefaultAsync(ct);
        }
        return null;
    }

    private async Task<bool> CanAccessSubjectAsync(string subjectType, Guid subjectId, CancellationToken ct)
    {
        if (Exempt) return true;
        if (_user.EmployeeId is Guid self && self == subjectId) return true;
        string? prefix = await CallerPrefixAsync(ct);
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        if (string.Equals(subjectType, ScoringCodes.SubjectUnit, StringComparison.OrdinalIgnoreCase))
            return await _db.OrganizationalUnits.AsNoTracking().AnyAsync(u => u.UnitId == subjectId && u.HierarchyPathText.StartsWith(prefix), ct);
        return await (from e in _db.Employees.AsNoTracking()
                      join u in _db.OrganizationalUnits.AsNoTracking() on e.PrimaryUnitId equals u.UnitId
                      where e.EmployeeId == subjectId && u.HierarchyPathText.StartsWith(prefix)
                      select e.EmployeeId).AnyAsync(ct);
    }

    public sealed class ActionRequest { public string Action { get; set; } = ""; public string? Comment { get; set; } }

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid? periodId = null, CancellationToken ct = default)
        => Ok(await _execGov.GetSummaryAsync(periodId, ct));

    [HttpPost("actuals/{actualId:guid}/transition")]
    public async Task<IActionResult> TransitionActual(Guid actualId, [FromBody] ActionRequest req, CancellationToken ct)
    {
        var a = await _db.PerformanceActuals.AsNoTracking().FirstOrDefaultAsync(x => x.ActualId == actualId, ct);
        if (a is null) return NotFound(new { error = "ERR_ACTUAL_NOT_FOUND", details = "Performance actual not found." });

        string act = (req.Action ?? "").Trim().ToUpperInvariant();
        if (act == "SUBMIT" && !await CanAccessSubjectAsync(a.SubjectType, a.SubjectId, ct))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "This actual is outside your organizational scope." });

        bool isSysAdmin = _user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase);
        var res = await _execGov.TransitionActualAsync(actualId, act, req.Comment, _user.UserId, IsApproverRole, isSysAdmin, ct);
        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message, missingFields = res.Details });

        return Ok(res.Data);
    }

    [HttpGet("actuals/{actualId:guid}/history")]
    public async Task<IActionResult> GetActualHistory(Guid actualId, CancellationToken ct)
    {
        var a = await _db.PerformanceActuals.AsNoTracking().FirstOrDefaultAsync(x => x.ActualId == actualId, ct);
        if (a is null) return NotFound(new { error = "ERR_ACTUAL_NOT_FOUND", details = "Performance actual not found." });
        if (!await CanAccessSubjectAsync(a.SubjectType, a.SubjectId, ct))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "This actual is outside your organizational scope." });

        var rows = await _db.ActualVerificationHistorys.AsNoTracking()
            .Where(h => h.ActualId == actualId)
            .OrderByDescending(h => h.CreatedAtUtc)
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("actuals/{actualId:guid}/evidence")]
    public async Task<IActionResult> GetActualEvidence(Guid actualId, CancellationToken ct)
    {
        var a = await _db.PerformanceActuals.AsNoTracking().FirstOrDefaultAsync(x => x.ActualId == actualId, ct);
        if (a is null) return NotFound(new { error = "ERR_ACTUAL_NOT_FOUND", details = "Performance actual not found." });
        if (!await CanAccessSubjectAsync(a.SubjectType, a.SubjectId, ct))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "This actual is outside your organizational scope." });

        var docs = await _db.EvidenceDocuments.AsNoTracking()
            .Where(d => d.ActualId == actualId)
            .OrderByDescending(d => d.UploadedAtUtc)
            .Select(d => new
            {
                d.EvidenceId,
                d.OriginalFileName,
                d.MimeType,
                d.FileSizeBytes,
                d.Sha256Hash,
                d.TamperStatus,
                d.UploadedBy,
                d.UploadedAtUtc,
                d.ReviewedBy,
                d.ReviewedAtUtc,
                d.RejectionReason
            })
            .ToListAsync(ct);
        return Ok(docs);
    }

    [HttpPost("evidence/{evidenceId:guid}/review")]
    [Authorize(Roles = "SystemAdmin,PlanningDirector,DirectorGeneral,DeputyDG,Director,BranchManager,Manager,Auditor")]
    public async Task<IActionResult> ReviewEvidence(Guid evidenceId, [FromBody] ActionRequest req, CancellationToken ct)
    {
        bool isSysAdmin = _user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase);
        var res = await _execGov.ReviewEvidenceAsync(evidenceId, req.Action, req.Comment, _user.UserId, isSysAdmin, ct);
        if (!res.Ok)
            return StatusCode(res.StatusCode, new { error = res.ErrorCode, details = res.Message });

        return Ok(res.Data);
    }
}
