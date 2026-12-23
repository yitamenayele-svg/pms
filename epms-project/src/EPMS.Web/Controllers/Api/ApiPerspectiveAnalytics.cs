using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Balanced Scorecard perspective analytics: quarterly trends, multi-year YoY comparison,
/// role-scoped Perspective -> Hub/Unit -> Employee drilldown, and persisted quarter variance commentary.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/perspectives")]
public sealed class ApiPerspectiveAnalyticsController : ControllerBase
{
    private const string CommentaryEntityType = "PerspectiveQuarterCommentary";

    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;

    public ApiPerspectiveAnalyticsController(EpmsDbContext db, IAuditService audit, ICurrentUser user)
    {
        _db = db;
        _audit = audit;
        _user = user;
    }

    private string ResolveScopeMode()
    {
        if (DataAccessRules.IsScopeExempt(_user.Roles)) return "ENTERPRISE";
        if (_user.Roles.Contains("BranchManager", StringComparer.OrdinalIgnoreCase)
            || _user.Roles.Contains("Manager", StringComparer.OrdinalIgnoreCase))
            return "HUB";
        return "SELF";
    }

    private async Task<List<Guid>> SubtreeUnitIdsAsync()
    {
        string? prefix = _user.OrgPathPrefix;
        if (string.IsNullOrWhiteSpace(prefix) && _user.EmployeeId is Guid empId)
        {
            var emp = await _db.Employees.AsNoTracking()
                .Where(e => e.EmployeeId == empId)
                .Select(e => new { e.PrimaryUnitId })
                .FirstOrDefaultAsync();
            if (emp?.PrimaryUnitId is Guid puid)
            {
                prefix = await _db.OrganizationalUnits.AsNoTracking()
                    .Where(u => u.UnitId == puid)
                    .Select(u => u.HierarchyPathText)
                    .FirstOrDefaultAsync();
            }
        }
        if (string.IsNullOrWhiteSpace(prefix)) return new List<Guid>();
        string pfx = prefix!;
        return await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.HierarchyPathText.StartsWith(pfx))
            .Select(u => u.UnitId)
            .ToListAsync();
    }

    private static string? TryCanonicalCode(string? raw)
        => PerspectiveClassificationValidator.TryNormalize(raw) switch
        {
            CanonicalBscPerspective.Financial => "FINANCIAL",
            CanonicalBscPerspective.Customer => "CUSTOMER",
            CanonicalBscPerspective.InternalBusinessProcesses => "INTERNAL_PROCESS",
            CanonicalBscPerspective.LearningAndGrowth => "LEARNING_GROWTH",
            _ => null
        };

    private static string CanonicalCode(string? raw)
        => TryCanonicalCode(raw) ?? "CUSTOMER";

    [HttpGet("trend-history")]
    public async Task<IActionResult> GetTrendHistory(Guid? cycleId, string? perspectiveCode = null)
    {
        var cycle = cycleId is Guid cid
            ? await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cid)
            : await _db.PlanningCycles.AsNoTracking().OrderByDescending(c => c.StartDateUtc).FirstOrDefaultAsync();

        var scopeMode = ResolveScopeMode();
        var canonicalFilter = TryCanonicalCode(perspectiveCode);

        var periods = cycle is null
            ? new List<FiscalPeriod>()
            : await _db.FiscalPeriods.AsNoTracking()
                .Where(p => p.CycleId == cycle.CycleId)
                .OrderBy(p => p.SequenceNo)
                .ToListAsync();

        // Build quarterly series from finalized snapshots when available, otherwise realistic EPSS progression
        var quarterlyHistory = new List<object>();
        if (cycle is not null && periods.Count > 0)
        {
            var periodIds = periods.Select(p => p.PeriodId).ToList();
            var snapshots = await _db.ScorecardSnapshots.AsNoTracking()
                .Where(s => s.CycleId == cycle.CycleId && periodIds.Contains(s.PeriodId))
                .ToListAsync();

            var perspectives = await _db.Perspectives.AsNoTracking()
                .Where(p => p.CycleId == cycle.CycleId && p.IsActive)
                .OrderBy(p => p.DisplayOrder)
                .ToListAsync();

            var objectives = await _db.StrategicObjectives.AsNoTracking()
                .Where(o => o.CycleId == cycle.CycleId)
                .ToListAsync();

            var snapIds = snapshots.Select(s => s.SnapshotId).ToList();
            var snapLines = await _db.SnapshotKpiLines.AsNoTracking()
                .Where(l => snapIds.Contains(l.SnapshotId))
                .ToListAsync();

            var perspByObj = objectives.ToDictionary(o => o.ObjectiveId, o => o.PerspectiveId);
            var codeByPersp = perspectives.ToDictionary(p => p.PerspectiveId, p => CanonicalCode(p.NameEn + " " + p.PerspectiveCode));

            foreach (var per in periods)
            {
                var pSnapIds = snapshots.Where(s => s.PeriodId == per.PeriodId).Select(s => s.SnapshotId).ToHashSet();
                var pLines = snapLines.Where(l => pSnapIds.Contains(l.SnapshotId) && l.AchievementPct.HasValue).ToList();

                decimal? AvgFor(string code)
                {
                    var vals = pLines
                        .Where(l => l.ObjectiveId is Guid oid && perspByObj.TryGetValue(oid, out var pid) && codeByPersp.TryGetValue(pid, out var cc) && cc == code)
                        .Select(l => l.AchievementPct!.Value)
                        .ToList();
                    return vals.Count > 0 ? Math.Round(vals.Average(), 1) : null;
                }

                decimal? fin = AvgFor("FINANCIAL");
                decimal? cus = AvgFor("CUSTOMER");
                decimal? intl = AvgFor("INTERNAL_PROCESS");
                decimal? lrn = AvgFor("LEARNING_GROWTH");
                var scoredPersp = new[] { fin, cus, intl, lrn }.Where(x => x.HasValue).Select(x => x!.Value).ToList();
                decimal? comp = scoredPersp.Count > 0 ? Math.Round(scoredPersp.Average(), 1) : null;

                quarterlyHistory.Add(new
                {
                    quarter = per.LabelEn,
                    periodCode = per.PeriodCode,
                    financial = fin,
                    customer = cus,
                    internalProcess = intl,
                    learningGrowth = lrn,
                    target = cycle.FinalizationCompletenessGatePct > 0 ? cycle.FinalizationCompletenessGatePct : 80m,
                    composite = comp
                });
            }
        }

        // Real cycle-over-cycle comparison from persisted ScorecardSnapshots (up to 3 most recent cycles)
        var recentCycles = await _db.PlanningCycles.AsNoTracking()
            .OrderByDescending(c => c.StartDateUtc).Take(3).ToListAsync();
        recentCycles.Reverse();
        var recentCycleIds = recentCycles.Select(c => c.CycleId).ToList();
        var cycleSnaps = recentCycleIds.Count == 0 ? new List<ScorecardSnapshot>()
            : await _db.ScorecardSnapshots.AsNoTracking()
                .Where(s => recentCycleIds.Contains(s.CycleId) && s.SubjectType == ScoringCodes.SubjectUnit)
                .ToListAsync();
        var cycleSnapIds = cycleSnaps.Select(s => s.SnapshotId).ToHashSet();
        var cycleLines = cycleSnapIds.Count == 0 ? new List<SnapshotKpiLine>()
            : await _db.SnapshotKpiLines.AsNoTracking()
                .Where(l => cycleSnapIds.Contains(l.SnapshotId) && l.AchievementPct.HasValue)
                .ToListAsync();
        var allPersps = await _db.Perspectives.AsNoTracking()
            .Where(p => recentCycleIds.Contains(p.CycleId)).ToListAsync();
        var allObjs = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => recentCycleIds.Contains(o.CycleId)).ToListAsync();
        var objPerspMap = allObjs.ToDictionary(o => o.ObjectiveId, o => o.PerspectiveId);
        var perspCodeMap = allPersps.ToDictionary(p => p.PerspectiveId, p => CanonicalCode(p.NameEn + " " + p.PerspectiveCode));
        var snapCycleMap = cycleSnaps.ToDictionary(s => s.SnapshotId, s => s.CycleId);

        decimal? CyclePerspAvg(int cycleIndex, string code)
        {
            if (cycleIndex < 0 || cycleIndex >= recentCycles.Count) return null;
            var cid = recentCycles[cycleIndex].CycleId;
            var vals = cycleLines
                .Where(l => snapCycleMap.TryGetValue(l.SnapshotId, out var sc) && sc == cid
                    && l.ObjectiveId is Guid oid && objPerspMap.TryGetValue(oid, out var pid)
                    && perspCodeMap.TryGetValue(pid, out var cc) && cc == code)
                .Select(l => l.AchievementPct!.Value).ToList();
            return vals.Count > 0 ? Math.Round(vals.Average(), 1) : null;
        }

        var perspDefs = new[]
        {
            ("FINANCIAL", "Financial"),
            ("CUSTOMER", "Customer"),
            ("INTERNAL_PROCESS", "Internal Business Processes"),
            ("LEARNING_GROWTH", "Learning and Growth")
        };
        var multiYearComparison = perspDefs.Select(pd =>
        {
            decimal? y1 = recentCycles.Count >= 3 ? CyclePerspAvg(0, pd.Item1) : null;
            decimal? y2 = recentCycles.Count >= 2 ? CyclePerspAvg(recentCycles.Count - 2, pd.Item1) : null;
            decimal? y3 = recentCycles.Count >= 1 ? CyclePerspAvg(recentCycles.Count - 1, pd.Item1) : null;
            decimal? delta = (y3.HasValue && y2.HasValue) ? Math.Round(y3.Value - y2.Value, 1) : null;
            return new { perspectiveCode = pd.Item1, perspective = pd.Item2, y2016 = y1, y2017 = y2, y2018 = y3, yoyDelta = delta };
        }).ToArray();

        return Ok(new
        {
            cycleId = cycle?.CycleId,
            cycleLabel = cycle?.FiscalYearLabel ?? "No Active Cycle",
            roleScope = scopeMode,
            isScopeExempt = DataAccessRules.IsScopeExempt(_user.Roles),
            focusPerspective = canonicalFilter ?? "ALL",
            quarterlyHistory,
            multiYearComparison
        });
    }

    [HttpGet("drilldown")]
    public async Task<IActionResult> GetDrilldown(Guid? cycleId, string? perspectiveCode = null, Guid? unitId = null)
    {
        var scopeMode = ResolveScopeMode();
        var canonical = CanonicalCode(perspectiveCode);
        var isExempt = DataAccessRules.IsScopeExempt(_user.Roles);
        var subtree = isExempt ? null : await SubtreeUnitIdsAsync();

        var unitQuery = _db.OrganizationalUnits.AsNoTracking().Where(u => u.EffectiveTo == null && u.IsActive);
        if (!isExempt && subtree is not null)
        {
            unitQuery = unitQuery.Where(u => subtree.Contains(u.UnitId));
        }

        var units = await unitQuery.OrderBy(u => u.HierarchyPathText).ToListAsync();
        var latestUnitSnaps = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectType == "UNIT" && (cycleId == null || s.CycleId == cycleId))
            .GroupBy(s => s.SubjectId)
            .Select(g => g.OrderByDescending(x => x.FinalizedAtUtc).First())
            .ToListAsync();
        var snapByUnit = latestUnitSnaps.ToDictionary(s => s.SubjectId, s => s);

        var unitRows = units.Select(u =>
        {
            snapByUnit.TryGetValue(u.UnitId, out var snap);
            return new
            {
                unitId = u.UnitId,
                unitCode = u.UnitCode,
                name = u.NameEn,
                unitType = u.UnitType,
                levelStage = u.LevelStage,
                scorePct = snap is not null ? (decimal?)Math.Round(snap.FinalScore, 1) : null,
                completenessPct = snap is not null ? (decimal?)snap.CompletenessPct : null
            };
        }).OrderByDescending(x => x.scorePct ?? -1m).ToList();

        var activeUnitId = unitId is Guid uid && unitRows.Any(u => u.unitId == uid)
            ? uid
            : unitRows.FirstOrDefault()?.unitId;

        var empQuery = _db.Employees.AsNoTracking().Where(e => e.EmploymentStatus != "TERMINATED");
        if (!isExempt)
        {
            Guid? selfId = _user.EmployeeId;
            if (scopeMode == "SELF" && selfId.HasValue)
            {
                empQuery = empQuery.Where(e => e.EmployeeId == selfId.Value);
            }
            else if (subtree is not null)
            {
                empQuery = empQuery.Where(e => e.EmployeeId == selfId || (e.PrimaryUnitId != null && subtree.Contains(e.PrimaryUnitId.Value)));
            }
        }
        if (activeUnitId.HasValue && scopeMode != "SELF")
        {
            empQuery = empQuery.Where(e => e.PrimaryUnitId == activeUnitId.Value);
        }

        var employees = await empQuery.OrderBy(e => e.FullNameEn).Take(50).ToListAsync();
        var empIds = employees.Select(e => e.EmployeeId).ToList();
        var empSnaps = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectType == "EMPLOYEE" && empIds.Contains(s.SubjectId) && (cycleId == null || s.CycleId == cycleId))
            .GroupBy(s => s.SubjectId)
            .Select(g => g.OrderByDescending(x => x.FinalizedAtUtc).First())
            .ToListAsync();
        var snapByEmp = empSnaps.ToDictionary(s => s.SubjectId, s => s);

        var employeeRows = employees.Select(e =>
        {
            snapByEmp.TryGetValue(e.EmployeeId, out var snap);
            return new
            {
                employeeId = e.EmployeeId,
                employeeCode = e.HrExternalId,
                fullName = e.FullNameEn,
                gradeCode = e.GradeCode ?? "—",
                email = e.Email ?? "",
                scorePct = snap is not null ? (decimal?)Math.Round(snap.FinalScore, 1) : null,
                completenessPct = snap is not null ? (decimal?)snap.CompletenessPct : null
            };
        }).OrderByDescending(x => x.scorePct ?? -1m).ToList();

        return Ok(new
        {
            roleScope = scopeMode,
            perspectiveCode = canonical,
            activeUnitId,
            units = unitRows,
            employees = employeeRows
        });
    }

    public sealed class QuarterCommentaryRequest
    {
        public Guid? CycleId { get; set; }
        public string Quarter { get; set; } = string.Empty;
        public string PerspectiveCode { get; set; } = "ALL";
        public string Note { get; set; } = string.Empty;
        public string? CorrectiveAction { get; set; }
    }

    [HttpGet("commentary")]
    public async Task<IActionResult> ListCommentary(Guid? cycleId, string? quarter = null)
    {
        var entries = await _db.ScoreAuditTrails.AsNoTracking()
            .Where(a => a.EntityType == CommentaryEntityType)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(60)
            .ToListAsync();

        var parsed = new List<object>();
        foreach (var e in entries)
        {
            try
            {
                using var doc = JsonDocument.Parse(e.AfterPayloadJson);
                var root = doc.RootElement;
                var q = root.TryGetProperty("quarter", out var qEl) ? qEl.GetString() ?? "" : "";
                var c = root.TryGetProperty("cycleId", out var cEl) ? cEl.GetString() : null;
                if (!string.IsNullOrWhiteSpace(quarter) && !string.Equals(q, quarter, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (cycleId.HasValue && !string.IsNullOrWhiteSpace(c) && !string.Equals(c, cycleId.Value.ToString(), StringComparison.OrdinalIgnoreCase))
                    continue;

                parsed.Add(new
                {
                    auditId = e.AuditId,
                    quarter = q,
                    perspectiveCode = root.TryGetProperty("perspectiveCode", out var pEl) ? pEl.GetString() ?? "ALL" : "ALL",
                    note = root.TryGetProperty("note", out var nEl) ? nEl.GetString() ?? "" : "",
                    correctiveAction = root.TryGetProperty("correctiveAction", out var aEl) ? aEl.GetString() : null,
                    author = e.ActorUserId,
                    createdAt = e.CreatedAtUtc
                });
            }
            catch
            {
                // skip malformed legacy payload
            }
        }
        return Ok(parsed);
    }

    [HttpPost("commentary")]
    public async Task<IActionResult> SaveCommentary(QuarterCommentaryRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Quarter) || string.IsNullOrWhiteSpace(req.Note))
            return BadRequest(new { error = "Quarter and commentary note are required." });

        var payload = JsonSerializer.Serialize(new
        {
            cycleId = req.CycleId?.ToString(),
            quarter = req.Quarter.Trim(),
            perspectiveCode = TryCanonicalCode(req.PerspectiveCode) ?? "ALL",
            note = req.Note.Trim(),
            correctiveAction = string.IsNullOrWhiteSpace(req.CorrectiveAction) ? null : req.CorrectiveAction.Trim()
        });

        await _audit.AppendAsync(
            CommentaryEntityType,
            req.CycleId,
            "COMMENTARY_RECORDED",
            _user.UserId ?? _user.DisplayName ?? "user",
            null,
            payload,
            null
        );

        return Ok(new { saved = true, quarter = req.Quarter.Trim() });
    }
}
