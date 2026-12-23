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
/// Phase 5 governed API surface for period-close readiness, period lock/reopen,
/// snapshot SHA-256 integrity verification, and calibration session workflow transitions.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/scoring-governance")]
public sealed class ApiScoringGovernanceController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly ScoringGovernanceService _governance;
    private readonly ICurrentUser _user;

    public ApiScoringGovernanceController(
        EpmsDbContext db,
        ScoringGovernanceService governance,
        ICurrentUser user)
    {
        _db = db;
        _governance = governance;
        _user = user;
    }

    private string Actor => _user.UserId ?? "system";

    [HttpGet("periods/{periodId:guid}/close-readiness")]
    public async Task<IActionResult> PeriodCloseReadiness(Guid periodId, [FromQuery] Guid? cycleId, CancellationToken ct)
    {
        try
        {
            var readiness = await _governance.EvaluatePeriodCloseReadinessAsync(cycleId, periodId, ct);
            return Ok(readiness);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_VALIDATION", details = ex.Message }); }
    }

    public sealed class PeriodLockRequest
    {
        public bool ForceOverride { get; set; }
        public string? Reason { get; set; }
    }

    [HttpPost("periods/{periodId:guid}/lock")]
    [Authorize(Policy = EpmsPolicies.ScoringFinalize)]
    public async Task<IActionResult> LockPeriod(Guid periodId, [FromBody] PeriodLockRequest? req, CancellationToken ct)
    {
        try
        {
            var p = await _governance.LockPeriodWithGovernanceAsync(
                periodId, req?.ForceOverride ?? false, req?.Reason, Actor, ct);
            return Ok(new { p.PeriodId, p.CycleId, p.PeriodCode, p.LabelEn, p.IsLocked });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_INVALID_TRANSITION", details = ex.Message }); }
    }

    public sealed class PeriodReopenRequest
    {
        public string Reason { get; set; } = string.Empty;
    }

    [HttpPost("periods/{periodId:guid}/reopen")]
    [Authorize(Policy = EpmsPolicies.ScoringFinalize)]
    public async Task<IActionResult> ReopenPeriod(Guid periodId, [FromBody] PeriodReopenRequest req, CancellationToken ct)
    {
        try
        {
            var p = await _governance.ReopenPeriodWithGovernanceAsync(periodId, req.Reason, Actor, ct);
            return Ok(new { p.PeriodId, p.CycleId, p.PeriodCode, p.LabelEn, p.IsLocked });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_INVALID_TRANSITION", details = ex.Message }); }
    }

    [HttpPost("snapshots/{snapshotId:guid}/verify-integrity")]
    public async Task<IActionResult> VerifySnapshotIntegrity(Guid snapshotId, CancellationToken ct)
    {
        try
        {
            var report = await _governance.VerifySnapshotIntegrityAsync(snapshotId, ct);
            return Ok(report);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
    }

    [HttpGet("snapshots/{snapshotId:guid}/lineage")]
    public async Task<IActionResult> SnapshotLineage(Guid snapshotId, CancellationToken ct)
    {
        var current = await _db.ScorecardSnapshots.AsNoTracking()
            .FirstOrDefaultAsync(s => s.SnapshotId == snapshotId, ct);
        if (current is null) return NotFound(new { error = "Snapshot not found." });

        var versions = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectId == current.SubjectId
                && s.PeriodId == current.PeriodId
                && s.SubjectType == current.SubjectType)
            .OrderByDescending(s => s.SnapshotVersion)
            .Select(s => new
            {
                s.SnapshotId,
                s.SnapshotVersion,
                s.ParentSnapshotId,
                s.FinalScore,
                s.FinalRating,
                s.CompletenessPct,
                s.IsWaivedCompleteness,
                s.FinalizedBy,
                s.FinalizedAtUtc,
                s.FinalizationReason,
                s.PayloadSha256
            })
            .ToListAsync(ct);

        return Ok(new { snapshotId, subjectId = current.SubjectId, periodId = current.PeriodId, versions });
    }

    public sealed class CalibrationTransitionRequest
    {
        public string TargetStatus { get; set; } = string.Empty;
        public string? Reason { get; set; }
    }

    [HttpPost("calibration/sessions/{sessionId:guid}/transition")]
    [Authorize(Policy = EpmsPolicies.CalibrationModerate)]
    public async Task<IActionResult> TransitionCalibration(Guid sessionId, [FromBody] CalibrationTransitionRequest req, CancellationToken ct)
    {
        try
        {
            var session = await _governance.TransitionCalibrationSessionAsync(
                sessionId, req.TargetStatus, req.Reason, Actor, ct);
            return Ok(session);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_INVALID_TRANSITION", details = ex.Message }); }
    }

    [HttpGet("calibration/sessions/{sessionId:guid}/adjustments")]
    public async Task<IActionResult> ListSessionAdjustments(Guid sessionId, CancellationToken ct)
    {
        var session = await _db.CalibrationSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.SessionId == sessionId, ct);
        if (session is null) return NotFound(new { error = "Calibration session not found." });

        var items = await _db.CalibrationAdjustments.AsNoTracking()
            .Where(a => a.SessionId == sessionId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);

        return Ok(new { session, adjustments = items });
    }
}
