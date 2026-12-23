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

/// <summary>API §18.5 Scoring + §18.6 People (Spec §11 engine, calibration, dual-track, PIPs).</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiScoringPeopleController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IScoringEngine _engine;
    private readonly ConsolidationService _consolidation;
    private readonly ScoringGovernanceService _governance;
    private readonly OperationsGovernanceService _ops;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;

    public ApiScoringPeopleController(EpmsDbContext db, IScoringEngine engine, ConsolidationService consolidation, ScoringGovernanceService governance, OperationsGovernanceService ops, IAuditService audit, ICurrentUser user)
    { _db = db; _engine = engine; _consolidation = consolidation; _governance = governance; _ops = ops; _audit = audit; _user = user; }

    // ---- v2.0 row-scoping helpers (mirror DataController rules) ----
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

    private async Task<bool> CanAccessEmployeeAsync(Guid employeeId)
    {
        if (Exempt) return true;
        if (_user.EmployeeId is Guid self && (self == employeeId)) return true;
        // direct supervisor may view
        bool isSupervisor = await _db.EmployeeAssignments.AsNoTracking()
            .AnyAsync(a => a.EmployeeId == employeeId && a.SupervisorId == _user.EmployeeId);
        if (isSupervisor) return true;
        string? prefix = await CallerPrefixAsync();
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        var empUnitPath = await (from e in _db.Employees.AsNoTracking()
                                 join u in _db.OrganizationalUnits.AsNoTracking() on e.PrimaryUnitId equals u.UnitId
                                 where e.EmployeeId == employeeId
                                 select u.HierarchyPathText).FirstOrDefaultAsync();
        return empUnitPath is not null && empUnitPath.StartsWith(prefix!);
    }

    private async Task<bool> CanAccessUnitAsync(Guid unitId)
    {
        if (Exempt) return true;
        string? prefix = await CallerPrefixAsync();
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        var path = await _db.OrganizationalUnits.AsNoTracking().Where(u => u.UnitId == unitId).Select(u => u.HierarchyPathText).FirstOrDefaultAsync();
        return path is not null && path.StartsWith(prefix!);
    }

    private async Task<bool> CanAccessSubjectAsync(string subjectType, Guid subjectId)
        => string.Equals(subjectType, ScoringCodes.SubjectUnit, StringComparison.OrdinalIgnoreCase)
            ? await CanAccessUnitAsync(subjectId)
            : await CanAccessEmployeeAsync(subjectId);

    private bool IsPeoplePrivileged => _user.Roles.Any(r => r is "SystemAdmin" or "HrOfficer" or "PlanningDirector" or "DirectorGeneral");

    private async Task<bool> IsManagerOfAsync(Guid employeeId)
    {
        if (IsPeoplePrivileged) return true;
        if (_user.EmployeeId is not Guid self) return false;
        return await _db.EmployeeAssignments.AsNoTracking()
            .AnyAsync(a => a.EmployeeId == employeeId && a.SupervisorId == self);
    }

    private IActionResult ScopeForbidden() => StatusCode(StatusCodes.Status403Forbidden, new { error = "This record is outside your data scope." });

    public sealed class PreviewLine
    {
        public string Code { get; set; } = ""; public string KpiType { get; set; } = "HIGHER_IS_BETTER";
        public string AccumulationMethod { get; set; } = "POINT_IN_TIME"; public decimal WeightPct { get; set; }
        public decimal? Target { get; set; } public decimal? Actual { get; set; } public decimal? Baseline { get; set; }
        public bool IsBaselineRelative { get; set; } public decimal FloorPct { get; set; } public decimal CapPct { get; set; } = 120;
        public decimal? PenaltyScale { get; set; } public decimal? DeadbandInner { get; set; } public decimal? DeadbandOuter { get; set; }
        public bool IsReported { get; set; } = true; public bool IsApplicable { get; set; } = true; public int? RubricRating { get; set; }
    }
    public sealed class PreviewRequest { public List<PreviewLine> Lines { get; set; } = new(); public decimal GatePct { get; set; } = 100; }

    private static KpiScoreInput Map(PreviewLine l) => new()
    {
        Code = l.Code, KpiType = l.KpiType, AccumulationMethod = l.AccumulationMethod, WeightPct = l.WeightPct,
        Target = l.Target, Actual = l.Actual, Baseline = l.Baseline, IsBaselineRelative = l.IsBaselineRelative,
        FloorPct = l.FloorPct, CapPct = l.CapPct, PenaltyScale = l.PenaltyScale, DeadbandInner = l.DeadbandInner,
        DeadbandOuter = l.DeadbandOuter, IsReported = l.IsReported, IsApplicable = l.IsApplicable, RubricRating = l.RubricRating
    };

    [HttpPost("scoring/evaluate-preview")]
    public IActionResult EvaluatePreview(PreviewRequest req)
    {
        var inputs = req.Lines.Select(Map).ToList();
        var result = _engine.Evaluate(inputs, new PolicySnapshot(req.GatePct <= 0 ? 100m : req.GatePct));
        return Ok(new
        {
            provisional = result.ProvisionalPct, conservative = result.ConservativePct, final = result.FinalPct,
            completeness = result.CompletenessPct, canFinalize = result.CanFinalize, blockReason = result.BlockReason,
            rating = result.FinalPct is decimal f ? _engine.Rating(f) : (int?)null,
            lines = result.Lines.Select(l => new { l.Code, achievement = l.AchievementPct, l.WeightPct, l.Applicable, l.Reported })
        });
    }

    public sealed class StressRequest { public PreviewLine Line { get; set; } = new(); public List<decimal> Actuals { get; set; } = new(); }

    [HttpPost("scoring/stress-test")]
    public IActionResult StressTest(StressRequest req)
    {
        var outputs = new List<object>();
        foreach (var a in req.Actuals)
        {
            var input = Map(req.Line);
            var probe = new KpiScoreInput
            {
                Code = input.Code, KpiType = input.KpiType, AccumulationMethod = input.AccumulationMethod, WeightPct = input.WeightPct,
                Target = input.Target, Actual = a, Baseline = input.Baseline, IsBaselineRelative = input.IsBaselineRelative,
                FloorPct = input.FloorPct, CapPct = input.CapPct, PenaltyScale = input.PenaltyScale,
                DeadbandInner = input.DeadbandInner, DeadbandOuter = input.DeadbandOuter, IsReported = true
            };
            outputs.Add(new { actual = a, achievement = _engine.ComputeKpiAchievement(probe) });
        }
        return Ok(new { outputs });
    }

    [HttpGet("scorecards/{subjectType}/{subjectId:guid}/periods/{periodId:guid}")]
    public async Task<IActionResult> GetScorecard(string subjectType, Guid subjectId, Guid periodId)
    {
        if (!await CanAccessSubjectAsync(subjectType, subjectId)) return ScopeForbidden();
        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == periodId);
        if (period is null) return NotFound();
        if (string.Equals(subjectType, "UNIT", StringComparison.OrdinalIgnoreCase))
        {
            var eval = await _consolidation.EvaluateUnitAsync(subjectId, periodId);
            return Ok(new { subjectType, subjectId, periodId, eval.Result.ProvisionalPct, eval.Result.ConservativePct, eval.Result.FinalPct, eval.Result.CompletenessPct, eval.Result.CanFinalize, lines = eval.Result.Lines });
        }
        var snapshot = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectId == subjectId && s.PeriodId == periodId).OrderByDescending(s => s.SnapshotVersion).FirstOrDefaultAsync();
        if (snapshot is null) return NotFound(new { error = "No snapshot for subject/period." });
        return Ok(snapshot);
    }

    public sealed class ConsolidationRunRequest { public Guid? CycleId { get; set; } }

    [HttpPost("consolidation/cycles/{cycleId:guid}/periods/{periodId:guid}/run")]
    [Authorize(Policy = EpmsPolicies.ScoringFinalize)]
    public async Task<IActionResult> RunConsolidation(Guid cycleId, Guid periodId)
    {
        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == periodId);
        if (period is null) return NotFound(new { error = "Fiscal period not found." });
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId);
        if (cycle is null) return NotFound(new { error = "Planning cycle not found." });
        var align = ScoringGovernanceValidator.ValidateCyclePeriodAlignment(cycleId, period.CycleId, cycle.Status);
        if (!align.IsValid) return BadRequest(new { error = align.ErrorCode, details = align.ErrorMessage });

        var scores = await _consolidation.ConsolidateAsync(cycleId, periodId);
        var jobId = Guid.NewGuid();
        await _audit.AppendAsync("PlanningCycle", cycleId, "CONSOLIDATION_RUN", _user.UserId, null, $"{{\"periodId\":\"{periodId}\",\"units\":{scores.Count}}}", null);
        return Accepted(new { jobId, status = "COMPLETED", unitsScored = scores.Count });
    }

    [HttpGet("consolidation/runs/{jobId:guid}")]
    public IActionResult ConsolidationRun(Guid jobId) => Ok(new { jobId, status = "COMPLETED" });

    [HttpGet("scoring/hierarchical-rollup")]
    public async Task<IActionResult> HierarchicalRollup(Guid? cycleId, Guid? periodId)
    {
        var cid = cycleId ?? await _db.PlanningCycles.AsNoTracking()
            .OrderByDescending(c => c.Status == "ACTIVE").ThenByDescending(c => c.StartDateUtc)
            .Select(c => (Guid?)c.CycleId).FirstOrDefaultAsync();
        if (cid is null) return Ok(new { nodes = Array.Empty<object>(), tierSummary = Array.Empty<object>(), companyScorePct = (decimal?)null });

        var pid = periodId ?? await _db.FiscalPeriods.AsNoTracking()
            .Where(p => p.CycleId == cid.Value)
            .OrderByDescending(p => p.PeriodType == "QUARTER").ThenByDescending(p => p.SequenceNo)
            .Select(p => (Guid?)p.PeriodId).FirstOrDefaultAsync();
        if (pid is null) return Ok(new { cycleId = cid, nodes = Array.Empty<object>(), tierSummary = Array.Empty<object>(), companyScorePct = (decimal?)null });

        var report = await _consolidation.ComputeHierarchicalRollupAsync(cid.Value, pid.Value);
        return Ok(report);
    }

    public sealed class ApplyRollupRequest { public Guid CycleId { get; set; } public Guid PeriodId { get; set; } }

    [HttpPost("scoring/hierarchical-rollup/apply")]
    [Authorize(Policy = EpmsPolicies.ScoringFinalize)]
    public async Task<IActionResult> ApplyHierarchicalRollup(ApplyRollupRequest req)
    {
        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == req.PeriodId);
        if (period is null) return NotFound(new { error = "Fiscal period not found." });
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.CycleId);
        if (cycle is null) return NotFound(new { error = "Planning cycle not found." });
        var align = ScoringGovernanceValidator.ValidateCyclePeriodAlignment(req.CycleId, period.CycleId, cycle.Status);
        if (!align.IsValid) return BadRequest(new { error = align.ErrorCode, details = align.ErrorMessage });

        var report = await _consolidation.ComputeHierarchicalRollupAsync(req.CycleId, req.PeriodId);
        var defaultPerspId = await _db.Perspectives.AsNoTracking()
            .Where(p => p.CycleId == req.CycleId)
            .Select(p => p.PerspectiveId).FirstOrDefaultAsync();

        var existingSummaries = await _db.UnitPerformanceSummarys
            .Where(s => s.CycleId == req.CycleId && s.PeriodId == req.PeriodId && s.PerspectiveId == defaultPerspId)
            .ToListAsync();
        var byUnit = existingSummaries.ToDictionary(s => s.UnitId);
        var now = DateTimeOffset.UtcNow;
        int persisted = 0;

        foreach (var node in report.Nodes.Where(n => n.SubjectType == ScoringCodes.SubjectUnit && n.EffectiveScorePct.HasValue))
        {
            if (byUnit.TryGetValue(node.SubjectId, out var row))
            {
                row.AvgAchievementPct = node.DirectScorePct ?? node.EffectiveScorePct;
                row.AvgFinalScore = node.EffectiveScorePct;
                row.KpiLineCount = node.KpiCount;
                row.EmployeeCount = report.Nodes.Count(e => e.ParentNodeId == node.NodeId && e.SubjectType == "EMPLOYEE");
                row.RefreshedAtUtc = now;
            }
            else
            {
                _db.UnitPerformanceSummarys.Add(new UnitPerformanceSummary
                {
                    SummaryId = Guid.NewGuid(),
                    UnitId = node.SubjectId,
                    CycleId = req.CycleId,
                    PeriodId = req.PeriodId,
                    PerspectiveId = defaultPerspId,
                    AvgAchievementPct = node.DirectScorePct ?? node.EffectiveScorePct,
                    AvgFinalScore = node.EffectiveScorePct,
                    KpiLineCount = node.KpiCount,
                    EmployeeCount = report.Nodes.Count(e => e.ParentNodeId == node.NodeId && e.SubjectType == "EMPLOYEE"),
                    RefreshedAtUtc = now
                });
            }
            persisted++;
        }

        await _db.SaveChangesAsync();
        await _audit.AppendAsync("PlanningCycle", req.CycleId, "HIERARCHICAL_ROLLUP_PERSISTED", _user.UserId, null,
            $"{{\"periodId\":\"{req.PeriodId}\",\"unitsPersisted\":{persisted},\"employeesEvaluated\":{report.EmployeesEvaluated},\"companyScore\":{report.CompanyScorePct?.ToString("0.00") ?? "null"}}}",
            report.CompanyScorePct);

        return Ok(new { persistedUnits = persisted, computedAtUtc = now, report });
    }

    public sealed class FinalizeRequest { public string? Reason { get; set; } public bool WaiveCompleteness { get; set; } }

    [HttpPost("scorecards/{subjectId:guid}/periods/{periodId:guid}/finalize")]
    [Authorize(Policy = EpmsPolicies.ScoringFinalize)]
    public async Task<IActionResult> Finalize(Guid subjectId, Guid periodId, [FromBody] FinalizeRequest? req = null)
    {
        if (!await CanAccessUnitAsync(subjectId)) return ScopeForbidden();
        try
        {
            var snapshot = await _governance.FinalizeUnitWithGovernanceAsync(
                subjectId, periodId, _user.UserId ?? "system", req?.Reason, req?.WaiveCompleteness ?? false);
            return Ok(new
            {
                snapshot.SnapshotId,
                snapshot.FinalScore,
                snapshot.FinalRating,
                snapshot.CompletenessPct,
                snapshot.SnapshotVersion,
                snapshot.IsWaivedCompleteness,
                snapshot.PayloadSha256
            });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_INVALID_TRANSITION", details = ex.Message }); }
    }

    public sealed class RestateRequest { public string Reason { get; set; } = ""; public bool AllowLockedOverride { get; set; } }

    [HttpPost("scorecards/{snapshotId:guid}/restate")]
    [Authorize(Policy = EpmsPolicies.ScoringFinalize)]
    public async Task<IActionResult> Restate(Guid snapshotId, RestateRequest req)
    {
        var existing = await _db.ScorecardSnapshots.AsNoTracking().FirstOrDefaultAsync(s => s.SnapshotId == snapshotId);
        if (existing is null) return NotFound();
        if (!await CanAccessSubjectAsync(existing.SubjectType, existing.SubjectId)) return ScopeForbidden();
        try
        {
            var fresh = await _governance.RestateSnapshotAsync(
                snapshotId, req.Reason, req.AllowLockedOverride, _user.UserId ?? "system");
            return Ok(new
            {
                fresh.SnapshotId,
                fresh.SnapshotVersion,
                fresh.ParentSnapshotId,
                fresh.FinalScore,
                fresh.FinalRating,
                fresh.PayloadSha256
            });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_INVALID_TRANSITION", details = ex.Message }); }
    }

    [HttpGet("snapshots/{snapshotId:guid}")]
    public async Task<IActionResult> GetSnapshot(Guid snapshotId)
    {
        var s = await _db.ScorecardSnapshots.AsNoTracking().FirstOrDefaultAsync(x => x.SnapshotId == snapshotId);
        if (s is null) return NotFound();
        if (!await CanAccessSubjectAsync(s.SubjectType, s.SubjectId)) return ScopeForbidden();
        var lines = await _db.SnapshotKpiLines.AsNoTracking().Where(l => l.SnapshotId == snapshotId).ToListAsync();
        return Ok(new { snapshot = s, lines });
    }

    [HttpPost("snapshots/{snapshotId:guid}/verify-chain")]
    public async Task<IActionResult> VerifyChain(Guid snapshotId)
    {
        var exists = await _db.ScorecardSnapshots.AsNoTracking().AnyAsync(s => s.SnapshotId == snapshotId);
        if (!exists)
        {
            bool ok = await _audit.VerifyChainAsync();
            return Ok(new { snapshotId, chainValid = ok, payloadHashValid = (bool?)null, status = ok ? "CHAIN_ONLY_VERIFIED" : "AUDIT_CHAIN_BROKEN" });
        }
        var report = await _governance.VerifySnapshotIntegrityAsync(snapshotId);
        return Ok(new
        {
            snapshotId,
            chainValid = report.AuditChainValid,
            payloadHashValid = report.PayloadHashValid,
            status = report.Status,
            storedSha256 = report.StoredSha256,
            recomputedSha256 = report.RecomputedSha256
        });
    }

    // ---- People (§18.6) ----
    [HttpGet("competency/frameworks")]
    public async Task<IActionResult> Frameworks(Guid? jobFamilyId)
    {
        var q = _db.CompetencyFrameworks.AsNoTracking().AsQueryable();
        if (jobFamilyId is Guid f) q = q.Where(x => x.JobFamilyId == f);
        return Ok(await q.ToListAsync());
    }

    public sealed class CompetencyBatchRequest { public List<Item> Items { get; set; } = new(); public sealed class Item { public Guid EmployeeId { get; set; } public Guid PeriodId { get; set; } public Guid ItemId { get; set; } public Guid AssessorEmployeeId { get; set; } public string RaterType { get; set; } = "SUPERVISOR"; public decimal RatingValue { get; set; } public string? Comment { get; set; } } }

    private static readonly Dictionary<int, decimal> Rubric = new() { [1] = 40m, [2] = 70m, [3] = 90m, [4] = 100m, [5] = 115m };

    [HttpPut("competency/assessments/batch")]
    public async Task<IActionResult> SaveAssessments(CompetencyBatchRequest req)
    {
        // v2.0: only the named assessor, the employee's supervisor, or people-privileged roles may record assessments.
        foreach (var probe in req.Items)
        {
            bool selfAssessor = _user.EmployeeId is Guid ce && ce == probe.AssessorEmployeeId;
            if (!selfAssessor && !IsPeoplePrivileged && !await IsManagerOfAsync(probe.EmployeeId))
                return StatusCode(StatusCodes.Status403Forbidden, new { error = $"You may not assess employee {probe.EmployeeId}." });
        }
        int saved = 0;
        foreach (var i in req.Items)
        {
            int rating = (int)Math.Clamp(Math.Round(i.RatingValue), 1, 5);
            _db.CompetencyAssessments.Add(new CompetencyAssessment
            {
                EmployeeId = i.EmployeeId, PeriodId = i.PeriodId, ItemId = i.ItemId, AssessorEmployeeId = i.AssessorEmployeeId,
                RaterType = i.RaterType, RatingValue = (byte)rating, MappedPct = Rubric[rating], Comment = i.Comment
            });
            saved++;
        }
        await _db.SaveChangesAsync();
        return Ok(new { saved });
    }

    [HttpGet("people/{employeeId:guid}/dual-track")]
    public async Task<IActionResult> DualTrack(Guid employeeId, Guid periodId)
    {
        if (!await CanAccessEmployeeAsync(employeeId)) return ScopeForbidden();
        var resultsSnap = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectId == employeeId && s.PeriodId == periodId).OrderByDescending(s => s.SnapshotVersion).FirstOrDefaultAsync();
        var assessments = await _db.CompetencyAssessments.AsNoTracking().Where(a => a.EmployeeId == employeeId && a.PeriodId == periodId).ToListAsync();
        decimal? comp = assessments.Where(a => a.RaterType == "SUPERVISOR").Select(a => (decimal?)a.MappedPct).Average();
        decimal? s360 = assessments.Where(a => a.RaterType is "PEER" or "SUBORDINATE" or "EXTERNAL").Select(a => (decimal?)a.MappedPct).Average();
        var assignment = await _db.EmployeeAssignments.AsNoTracking().FirstOrDefaultAsync(a => a.EmployeeId == employeeId && a.IsPrimaryScorecard);
        var jobPositionId = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == employeeId).Select(e => e.JobPositionId).FirstOrDefaultAsync();
        var family = assignment is null || jobPositionId is null ? null : await _db.JobPositions.AsNoTracking()
            .Where(p => p.JobPositionId == jobPositionId.Value)
            .Join(_db.JobFamilies, p => p.JobFamilyId ?? Guid.Empty, f => f.JobFamilyId, (p, f) => f).FirstOrDefaultAsync();
        decimal bR = family?.BetaResultsPct ?? 80m, bC = family?.BetaCompetencyPct ?? 20m, b36 = family?.BetaMultiRaterPct ?? 0m;
        decimal? final = _engine.DualTrack(resultsSnap?.ResultsScore, comp, s360, bR, bC, b36);
        return Ok(new { employeeId, periodId, results = resultsSnap?.ResultsScore, competency = comp, multiRater360 = s360, betas = new { results = bR, competency = bC, multiRater360 = b36 }, final, rating = final is decimal f ? _engine.Rating(f) : (int?)null });
    }

    public sealed class CalibrationSessionRequest { public Guid CycleId { get; set; } public Guid PeriodId { get; set; } public Guid? ScopeUnitId { get; set; } public string Title { get; set; } = ""; }

    [HttpPost("calibration/sessions")]
    [Authorize(Policy = EpmsPolicies.CalibrationModerate)]
    public async Task<IActionResult> CreateCalibration(CalibrationSessionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Title))
            return BadRequest(new { error = "ERR_VALIDATION", details = "Calibration session title is required." });

        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == req.PeriodId);
        if (period is null) return NotFound(new { error = "Fiscal period not found." });

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == req.CycleId);
        if (cycle is null) return NotFound(new { error = "Planning cycle not found." });

        var align = ScoringGovernanceValidator.ValidateCyclePeriodAlignment(req.CycleId, period.CycleId, cycle.Status);
        if (!align.IsValid) return BadRequest(new { error = align.ErrorCode, details = align.ErrorMessage });

        if (req.ScopeUnitId is Guid su && !await _db.OrganizationalUnits.AsNoTracking().AnyAsync(u => u.UnitId == su))
            return NotFound(new { error = "Scope organizational unit not found." });

        var s = new CalibrationSession
        {
            CycleId = req.CycleId, PeriodId = req.PeriodId, ScopeUnitId = req.ScopeUnitId, Title = req.Title.Trim(),
            Status = ScoringCodes.CalibrationOpen, ModeratorUserId = _user.UserId ?? "system"
        };
        _db.CalibrationSessions.Add(s);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("CalibrationSession", s.SessionId, "CREATED", _user.UserId, null, s.Title, null);
        return Created($"/api/v1/calibration/sessions/{s.SessionId}", s);
    }

    public sealed class CalibrationAdjustmentRequest { public string SubjectType { get; set; } = "EMPLOYEE"; public Guid SubjectId { get; set; } public decimal PreCalibrationScore { get; set; } public decimal AdjustmentDeltaPct { get; set; } public string? Justification { get; set; } }

    [HttpPost("calibration/sessions/{sessionId:guid}/adjustments")]
    [Authorize(Policy = EpmsPolicies.CalibrationModerate)]
    public async Task<IActionResult> AddAdjustment(Guid sessionId, CalibrationAdjustmentRequest req)
    {
        var s = await _db.CalibrationSessions.FirstOrDefaultAsync(x => x.SessionId == sessionId);
        if (s is null) return NotFound();

        var normalizedType = (req.SubjectType ?? string.Empty).Trim().ToUpperInvariant();
        bool duplicate = await _db.CalibrationAdjustments.AsNoTracking()
            .AnyAsync(a => a.SessionId == sessionId && a.SubjectType == normalizedType && a.SubjectId == req.SubjectId);

        var check = ScoringGovernanceValidator.ValidateCalibrationAdjustment(
            s.Status, normalizedType, req.PreCalibrationScore, req.AdjustmentDeltaPct, req.Justification, duplicate);
        if (!check.IsValid)
            return BadRequest(new { error = check.ErrorCode, details = check.ErrorMessage });

        var adj = new CalibrationAdjustment
        {
            SessionId = sessionId, SubjectType = normalizedType, SubjectId = req.SubjectId,
            PreCalibrationScore = req.PreCalibrationScore, AdjustmentDeltaPct = req.AdjustmentDeltaPct,
            PostCalibrationScore = req.PreCalibrationScore + req.AdjustmentDeltaPct, Justification = req.Justification!.Trim(),
            AdjustedBy = _user.UserId ?? "system", CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.CalibrationAdjustments.Add(adj);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("CalibrationAdjustment", adj.AdjustmentId, "RECORDED", _user.UserId, null,
            $"{{\"sessionId\":\"{sessionId}\",\"subject\":\"{normalizedType}:{req.SubjectId}\",\"delta\":{adj.AdjustmentDeltaPct:0.##}}}", adj.PostCalibrationScore);
        return Created($"/api/v1/calibration/sessions/{sessionId}/adjustments/{adj.AdjustmentId}", adj);
    }

    public sealed class CalibrationLockRequest { public string? Reason { get; set; } }

    [HttpPost("calibration/sessions/{sessionId:guid}/lock")]
    [Authorize(Policy = EpmsPolicies.CalibrationModerate)]
    public async Task<IActionResult> LockCalibration(Guid sessionId, [FromBody] CalibrationLockRequest? req = null)
    {
        try
        {
            var s = await _governance.TransitionCalibrationSessionAsync(
                sessionId, ScoringCodes.CalibrationLocked, req?.Reason, _user.UserId ?? "system");
            return Ok(s);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_INVALID_TRANSITION", details = ex.Message }); }
    }

    [HttpGet("pips")]
    public async Task<IActionResult> ListPips(Guid? employeeId, string? status, Guid? unitId, int page = 1, int pageSize = 100)
    {
        var q = _db.ImprovementPlans.AsNoTracking().AsQueryable();
        if (!Exempt)
        {
            Guid? self = _user.EmployeeId;
            string? prefix = await CallerPrefixAsync();
            var subtreeUnits = string.IsNullOrWhiteSpace(prefix) ? new List<Guid>()
                : await _db.OrganizationalUnits.AsNoTracking().Where(u => u.HierarchyPathText.StartsWith(prefix!)).Select(u => u.UnitId).ToListAsync();
            var subtreeEmployees = subtreeUnits.Count == 0 ? new List<Guid>()
                : await _db.Employees.AsNoTracking().Where(e => e.PrimaryUnitId != null && subtreeUnits.Contains(e.PrimaryUnitId.Value)).Select(e => e.EmployeeId).ToListAsync();
            q = q.Where(p => p.EmployeeId == self || p.ManagerEmployeeId == self || subtreeEmployees.Contains(p.EmployeeId));
        }
        if (employeeId is Guid e) q = q.Where(p => p.EmployeeId == e);
        if (!string.IsNullOrEmpty(status)) q = q.Where(p => p.Status == status);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(p => p.OpenedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total, page, pageSize });
    }

    public sealed class PipRequest { public Guid EmployeeId { get; set; } public Guid? SnapshotId { get; set; } public Guid? KpiId { get; set; } public decimal? TriggerScore { get; set; } public Guid? ManagerEmployeeId { get; set; } public DateTimeOffset? DueDateUtc { get; set; } public string? TriggerType { get; set; } public string? Notes { get; set; } }

    [HttpPost("pips")]
    public async Task<IActionResult> CreatePip(PipRequest req)
    {
        if (!await IsManagerOfAsync(req.EmployeeId)) return ScopeForbidden();
        try
        {
            var pip = await _ops.CreatePipAsync(
                req.EmployeeId, req.ManagerEmployeeId, req.KpiId, req.SnapshotId,
                req.TriggerType ?? "MANUAL", req.TriggerScore ?? 0m, req.DueDateUtc, req.Notes, _user.UserId ?? "system");
            return Created($"/api/v1/pips/{pip.PipId}", pip);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_PIP_CREATE", details = ex.Message }); }
    }

    public sealed class PipActionRequest { public string Title { get; set; } = ""; public string? Description { get; set; } public Guid? OwnerEmployeeId { get; set; } public DateTimeOffset? DueDateUtc { get; set; } }

    [HttpPost("pips/{pipId:guid}/actions")]
    public async Task<IActionResult> AddPipAction(Guid pipId, PipActionRequest req)
    {
        var pip = await _db.ImprovementPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PipId == pipId);
        if (pip is null) return NotFound();
        if (!await IsManagerOfAsync(pip.EmployeeId)) return ScopeForbidden();
        try
        {
            var action = await _ops.AddPipActionAsync(pipId, req.Title, req.Description, req.OwnerEmployeeId, req.DueDateUtc, _user.UserId ?? "system");
            return Created($"/api/v1/pips/{pipId}/actions/{action.ActionId}", action);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_PIP_ACTION", details = ex.Message }); }
    }

    public sealed class PipCloseRequest { public string? Reason { get; set; } public string? ClosureOutcome { get; set; } public bool OverrideIncompleteActions { get; set; } }

    [HttpPost("pips/{pipId:guid}/close")]
    public async Task<IActionResult> ClosePip(Guid pipId, [FromBody] PipCloseRequest? req = null)
    {
        var pip = await _db.ImprovementPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PipId == pipId);
        if (pip is null) return NotFound();
        if (!await IsManagerOfAsync(pip.EmployeeId)) return ScopeForbidden();
        try
        {
            var updated = await _ops.TransitionPipAsync(
                pipId, ScoringCodes.PipClosed,
                req?.Reason ?? "Remediated and closed via PIP board.",
                req?.ClosureOutcome ?? ScoringCodes.PipOutcomeRemediated,
                req?.OverrideIncompleteActions ?? false,
                _user.UserId ?? "system");
            return Ok(updated);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = "ERR_PIP_CLOSE", details = ex.Message }); }
    }
}
