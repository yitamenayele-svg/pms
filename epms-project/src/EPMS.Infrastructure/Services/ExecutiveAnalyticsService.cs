using EPMS.Application.Analytics;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

public sealed record PerspectiveScorecardRow(
    Guid PerspectiveId,
    string PerspectiveCode,
    string PerspectiveName,
    decimal WeightPct,
    decimal? AvgAchievementPct,
    int KpiLineCount,
    string Band);

public sealed record ExecutiveScorecardOverview(
    Guid? CycleId,
    string CycleLabel,
    string CycleStatus,
    Guid? PeriodId,
    string PeriodLabel,
    decimal? OverallScorePct,
    decimal? PriorPeriodDelta,
    decimal? AvgCompletenessPct,
    int TotalActiveUnits,
    int FinalizedUnitsCount,
    int UnscoredUnitsCount,
    int FinalizedEmployeesCount,
    int WaivedSnapshotsCount,
    int RestatedSnapshotsCount,
    IReadOnlyList<PerspectiveScorecardRow> ByPerspective,
    IReadOnlyList<RagBandSummary> RagDistribution,
    IReadOnlyList<RankedUnitMetric> TopUnits,
    IReadOnlyList<RankedUnitMetric> WatchlistUnits,
    DateTimeOffset ComputedAtUtc);

public sealed record GovernanceHealthSnapshot(
    Guid? CycleId,
    Guid? PeriodId,
    int AuditEntriesCount,
    long LatestAuditSeq,
    int OpenPeriodsCount,
    int LockedPeriodsCount,
    int DraftActualsCount,
    int SubmittedUnverifiedActualsCount,
    int OpenCalibrationSessionsCount,
    int UnderReviewCalibrationSessionsCount,
    int LockedCalibrationSessionsCount,
    int TamperedEvidenceCount,
    int OverdueTasksCount,
    int ActivePipsCount,
    int OpenRisksCount,
    int CriticalRisksCount,
    DateTimeOffset ComputedAtUtc);

/// <summary>
/// Live, database-backed executive analytics and scorecard service.
/// Never substitutes fabricated fallback scores for missing data; unscored metrics return null.
/// </summary>
public sealed class ExecutiveAnalyticsService
{
    private readonly EpmsDbContext _db;

    public ExecutiveAnalyticsService(EpmsDbContext db) => _db = db;

    private async Task<(PlanningCycle? Cycle, FiscalPeriod? Period, FiscalPeriod? PriorPeriod)> ResolveCycleAndPeriodAsync(
        Guid? cycleId, Guid? periodId, CancellationToken ct)
    {
        FiscalPeriod? period = null;
        if (periodId is Guid pid)
            period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == pid, ct);

        PlanningCycle? cycle = null;
        if (cycleId is Guid cid)
            cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cid, ct);
        else if (period is not null)
            cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == period.CycleId, ct);
        else
            cycle = await _db.PlanningCycles.AsNoTracking()
                .OrderByDescending(c => c.Status == "ACTIVE")
                .ThenByDescending(c => c.StartDateUtc)
                .FirstOrDefaultAsync(ct);

        if (cycle is not null && period is null)
        {
            var latestSnapPeriodId = await _db.ScorecardSnapshots.AsNoTracking()
                .Where(s => s.CycleId == cycle.CycleId)
                .OrderByDescending(s => s.FinalizedAtUtc)
                .Select(s => (Guid?)s.PeriodId)
                .FirstOrDefaultAsync(ct);

            period = latestSnapPeriodId is Guid spid
                ? await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == spid, ct)
                : await _db.FiscalPeriods.AsNoTracking()
                    .Where(p => p.CycleId == cycle.CycleId)
                    .OrderByDescending(p => p.SequenceNo)
                    .FirstOrDefaultAsync(ct);
        }

        FiscalPeriod? prior = null;
        if (cycle is not null && period is not null)
        {
            prior = await _db.FiscalPeriods.AsNoTracking()
                .Where(p => p.CycleId == cycle.CycleId && p.PeriodType == period.PeriodType && p.SequenceNo < period.SequenceNo)
                .OrderByDescending(p => p.SequenceNo)
                .FirstOrDefaultAsync(ct);
        }

        return (cycle, period, prior);
    }

    public async Task<ExecutiveScorecardOverview> GetScorecardOverviewAsync(
        Guid? cycleId, Guid? periodId, CancellationToken ct = default)
    {
        var (cycle, period, prior) = await ResolveCycleAndPeriodAsync(cycleId, periodId, ct);
        if (cycle is null)
        {
            return new ExecutiveScorecardOverview(
                null, "No Active Cycle", "DRAFT", null, "All Periods",
                null, null, null, 0, 0, 0, 0, 0, 0,
                Array.Empty<PerspectiveScorecardRow>(),
                ExecutiveAnalyticsCalculator.BuildRagDistribution(Array.Empty<decimal?>()),
                Array.Empty<RankedUnitMetric>(),
                Array.Empty<RankedUnitMetric>(),
                DateTimeOffset.UtcNow);
        }

        var activeUnits = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.EffectiveTo == null && u.IsActive)
            .Select(u => new { u.UnitId, u.UnitCode, u.NameEn })
            .ToListAsync(ct);
        var unitMap = activeUnits.ToDictionary(u => u.UnitId);

        var snapQuery = _db.ScorecardSnapshots.AsNoTracking().Where(s => s.CycleId == cycle.CycleId);
        if (period is not null) snapQuery = snapQuery.Where(s => s.PeriodId == period.PeriodId);
        var allCurrentSnaps = await snapQuery.ToListAsync(ct);

        var latestSnaps = allCurrentSnaps
            .GroupBy(s => new { s.SubjectType, s.SubjectId, s.PeriodId })
            .Select(g => g.OrderByDescending(s => s.SnapshotVersion).First())
            .ToList();

        var latestUnitSnaps = latestSnaps
            .Where(s => s.SubjectType == ScoringCodes.SubjectUnit)
            .GroupBy(s => s.SubjectId)
            .Select(g => g.OrderByDescending(s => s.FinalizedAtUtc).ThenByDescending(s => s.SnapshotVersion).First())
            .ToList();

        var priorUnitScores = new Dictionary<Guid, decimal>();
        if (prior is not null)
        {
            var priorSnaps = await _db.ScorecardSnapshots.AsNoTracking()
                .Where(s => s.CycleId == cycle.CycleId && s.PeriodId == prior.PeriodId && s.SubjectType == ScoringCodes.SubjectUnit)
                .ToListAsync(ct);
            priorUnitScores = priorSnaps
                .GroupBy(s => s.SubjectId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.SnapshotVersion).First().FinalScore);
        }

        var rankedUnits = ExecutiveAnalyticsCalculator.RankUnits(latestUnitSnaps.Select(s =>
        {
            unitMap.TryGetValue(s.SubjectId, out var u);
            decimal? priorScore = priorUnitScores.TryGetValue(s.SubjectId, out var ps) ? ps : null;
            return (s.SubjectId, u?.UnitCode ?? "UNIT", u?.NameEn ?? "Unit", s.FinalScore, (int)s.FinalRating, s.CompletenessPct, priorScore, s.SnapshotVersion, s.IsWaivedCompleteness);
        }));

        var scoredList = new List<decimal?>(activeUnits.Count);
        var finalizedIds = latestUnitSnaps.Select(s => s.SubjectId).ToHashSet();
        foreach (var s in latestUnitSnaps) scoredList.Add(s.FinalScore);
        for (int i = 0; i < Math.Max(0, activeUnits.Count - finalizedIds.Count); i++) scoredList.Add(null);

        decimal? overall = latestUnitSnaps.Count == 0 ? null : Math.Round(latestUnitSnaps.Average(s => s.FinalScore), 2);
        decimal? priorOverall = priorUnitScores.Count == 0 ? null : Math.Round(priorUnitScores.Values.Average(), 2);
        decimal? avgComp = latestUnitSnaps.Count == 0 ? null : Math.Round(latestUnitSnaps.Average(s => s.CompletenessPct), 1);

        // Perspective attainment via ObjectiveId or KpiId->ObjectiveId
        var perspectives = await _db.Perspectives.AsNoTracking()
            .Where(p => p.CycleId == cycle.CycleId && p.IsActive)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);

        var objToPersp = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.CycleId == cycle.CycleId)
            .Select(o => new { o.ObjectiveId, o.PerspectiveId })
            .ToDictionaryAsync(o => o.ObjectiveId, o => o.PerspectiveId, ct);

        var kpiToObj = await _db.KPIs.AsNoTracking()
            .Select(k => new { k.KpiId, k.ObjectiveId })
            .ToDictionaryAsync(k => k.KpiId, k => k.ObjectiveId, ct);

        var latestIds = latestSnaps.Select(s => s.SnapshotId).ToHashSet();
        var kpiLines = latestIds.Count == 0
            ? new List<SnapshotKpiLine>()
            : await _db.SnapshotKpiLines.AsNoTracking()
                .Where(l => l.LineType == "KPI" && latestIds.Contains(l.SnapshotId))
                .ToListAsync(ct);

        var byPerspective = perspectives.Select(p =>
        {
            var matching = kpiLines.Where(l =>
            {
                Guid? objId = l.ObjectiveId;
                if (objId is null && l.KpiId is Guid kid && kpiToObj.TryGetValue(kid, out var ko)) objId = ko;
                return objId is Guid oid && objToPersp.TryGetValue(oid, out var pid) && pid == p.PerspectiveId;
            }).ToList();

            var vals = matching.Where(m => m.AchievementPct.HasValue).Select(m => m.AchievementPct!.Value).ToList();
            decimal? avg = vals.Count == 0 ? null : Math.Round(vals.Average(), 2);
            return new PerspectiveScorecardRow(
                p.PerspectiveId, p.PerspectiveCode, p.NameEn, p.WeightPct, avg, matching.Count,
                ExecutiveAnalyticsCalculator.ClassifyRagBand(avg));
        }).ToList();

        int empFinalized = latestSnaps
            .Where(s => s.SubjectType == ScoringCodes.SubjectEmployee)
            .Select(s => s.SubjectId).Distinct().Count();

        return new ExecutiveScorecardOverview(
            CycleId: cycle.CycleId,
            CycleLabel: cycle.FiscalYearLabel,
            CycleStatus: cycle.Status,
            PeriodId: period?.PeriodId,
            PeriodLabel: period?.LabelEn ?? "All Periods",
            OverallScorePct: overall,
            PriorPeriodDelta: ExecutiveAnalyticsCalculator.ComputeDelta(overall, priorOverall),
            AvgCompletenessPct: avgComp,
            TotalActiveUnits: activeUnits.Count,
            FinalizedUnitsCount: latestUnitSnaps.Count,
            UnscoredUnitsCount: Math.Max(0, activeUnits.Count - finalizedIds.Count),
            FinalizedEmployeesCount: empFinalized,
            WaivedSnapshotsCount: latestSnaps.Count(s => s.IsWaivedCompleteness),
            RestatedSnapshotsCount: latestSnaps.Count(s => s.SnapshotVersion > 1),
            ByPerspective: byPerspective,
            RagDistribution: ExecutiveAnalyticsCalculator.BuildRagDistribution(scoredList),
            TopUnits: rankedUnits.Take(10).ToList(),
            WatchlistUnits: rankedUnits.Where(u => u.FinalScore < ExecutiveAnalyticsCalculator.OnTrackThreshold).OrderBy(u => u.FinalScore).Take(10).ToList(),
            ComputedAtUtc: DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<RankedUnitMetric>> GetBranchRankingAsync(
        Guid? cycleId, Guid? periodId, CancellationToken ct = default)
    {
        var (cycle, period, prior) = await ResolveCycleAndPeriodAsync(cycleId, periodId, ct);
        if (cycle is null) return Array.Empty<RankedUnitMetric>();

        var units = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.EffectiveTo == null && u.IsActive)
            .ToDictionaryAsync(u => u.UnitId, ct);

        var snapQuery = _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.CycleId == cycle.CycleId && s.SubjectType == ScoringCodes.SubjectUnit);
        if (period is not null) snapQuery = snapQuery.Where(s => s.PeriodId == period.PeriodId);
        var snaps = await snapQuery.ToListAsync(ct);

        var latest = snaps
            .GroupBy(s => s.SubjectId)
            .Select(g => g.OrderByDescending(s => s.FinalizedAtUtc).ThenByDescending(s => s.SnapshotVersion).First())
            .ToList();

        var priorMap = new Dictionary<Guid, decimal>();
        if (prior is not null)
        {
            var priorSnaps = await _db.ScorecardSnapshots.AsNoTracking()
                .Where(s => s.CycleId == cycle.CycleId && s.PeriodId == prior.PeriodId && s.SubjectType == ScoringCodes.SubjectUnit)
                .ToListAsync(ct);
            priorMap = priorSnaps
                .GroupBy(s => s.SubjectId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.SnapshotVersion).First().FinalScore);
        }

        return ExecutiveAnalyticsCalculator.RankUnits(latest.Select(s =>
        {
            units.TryGetValue(s.SubjectId, out var u);
            decimal? ps = priorMap.TryGetValue(s.SubjectId, out var pv) ? pv : null;
            return (s.SubjectId, u?.UnitCode ?? "UNIT", u?.NameEn ?? "Unit", s.FinalScore, (int)s.FinalRating, s.CompletenessPct, ps, s.SnapshotVersion, s.IsWaivedCompleteness);
        }));
    }

    public async Task<IReadOnlyList<PeriodTrendPoint>> GetTrendSeriesAsync(
        Guid? cycleId, string? periodType = null, CancellationToken ct = default)
    {
        var (cycle, _, _) = await ResolveCycleAndPeriodAsync(cycleId, null, ct);
        if (cycle is null) return Array.Empty<PeriodTrendPoint>();

        var pQuery = _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycle.CycleId);
        if (!string.IsNullOrWhiteSpace(periodType))
            pQuery = pQuery.Where(p => p.PeriodType == periodType.Trim().ToUpperInvariant());
        var periods = await pQuery.OrderBy(p => p.SequenceNo).ToListAsync(ct);

        var snaps = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.CycleId == cycle.CycleId && s.SubjectType == ScoringCodes.SubjectUnit)
            .ToListAsync(ct);

        var latestByPeriod = snaps
            .GroupBy(s => new { s.PeriodId, s.SubjectId })
            .Select(g => g.OrderByDescending(s => s.SnapshotVersion).First())
            .GroupBy(s => s.PeriodId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return ExecutiveAnalyticsCalculator.BuildTrendSeries(periods.Select(p =>
        {
            latestByPeriod.TryGetValue(p.PeriodId, out var list);
            decimal? avg = list is { Count: > 0 } ? list.Average(s => s.FinalScore) : null;
            decimal? comp = list is { Count: > 0 } ? list.Average(s => s.CompletenessPct) : null;
            return (p.PeriodId, p.PeriodCode, p.LabelEn, p.SequenceNo, avg, comp, list?.Count ?? 0);
        }));
    }

    public async Task<GovernanceHealthSnapshot> GetGovernanceHealthAsync(
        Guid? cycleId, Guid? periodId, CancellationToken ct = default)
    {
        var (cycle, period, _) = await ResolveCycleAndPeriodAsync(cycleId, periodId, ct);
        var now = DateTimeOffset.UtcNow;

        int auditCount = await _db.ScoreAuditTrails.AsNoTracking().CountAsync(ct);
        long latestSeq = await _db.ScoreAuditTrails.AsNoTracking()
            .OrderByDescending(a => a.EventSeq).Select(a => (long?)a.EventSeq).FirstOrDefaultAsync(ct) ?? 0L;

        var periodQuery = _db.FiscalPeriods.AsNoTracking().AsQueryable();
        if (cycle is not null) periodQuery = periodQuery.Where(p => p.CycleId == cycle.CycleId);
        var periodLocks = await periodQuery.Select(p => p.IsLocked).ToListAsync(ct);

        var actualQuery = _db.PerformanceActuals.AsNoTracking().AsQueryable();
        if (period is not null) actualQuery = actualQuery.Where(a => a.PeriodId == period.PeriodId);
        var actualStatuses = await actualQuery.Select(a => a.Status).ToListAsync(ct);

        var calQuery = _db.CalibrationSessions.AsNoTracking().AsQueryable();
        if (period is not null) calQuery = calQuery.Where(s => s.PeriodId == period.PeriodId);
        else if (cycle is not null) calQuery = calQuery.Where(s => s.CycleId == cycle.CycleId);
        var calStatuses = await calQuery.Select(s => s.Status).ToListAsync(ct);

        int tamperCount = await _db.EvidenceDocuments.AsNoTracking()
            .CountAsync(e => e.TamperStatus == "HASH_MISMATCH" || e.TamperStatus == "UNREADABLE", ct);

        int overdueTasks = await _db.OperationalTasks.AsNoTracking()
            .CountAsync(t => t.Status != "COMPLETED" && t.Status != "CANCELLED" && t.DueDateUtc < now, ct);

        int activePips = await _db.ImprovementPlans.AsNoTracking()
            .CountAsync(p => p.Status != "CLOSED" && p.Status != "COMPLETED", ct);

        var riskQuery = _db.StrategicRisks.AsNoTracking().Where(r => r.Status != "CLOSED");
        var exposures = await riskQuery.Select(r => r.ExposureScore).ToListAsync(ct);

        return new GovernanceHealthSnapshot(
            CycleId: cycle?.CycleId,
            PeriodId: period?.PeriodId,
            AuditEntriesCount: auditCount,
            LatestAuditSeq: latestSeq,
            OpenPeriodsCount: periodLocks.Count(l => !l),
            LockedPeriodsCount: periodLocks.Count(l => l),
            DraftActualsCount: actualStatuses.Count(s => s is "DRAFT" or "REPORTED" or "RETURNED"),
            SubmittedUnverifiedActualsCount: actualStatuses.Count(s => s == "SUBMITTED"),
            OpenCalibrationSessionsCount: calStatuses.Count(s => s == ScoringCodes.CalibrationOpen),
            UnderReviewCalibrationSessionsCount: calStatuses.Count(s => s == ScoringCodes.CalibrationUnderReview),
            LockedCalibrationSessionsCount: calStatuses.Count(s => s == ScoringCodes.CalibrationLocked),
            TamperedEvidenceCount: tamperCount,
            OverdueTasksCount: overdueTasks,
            ActivePipsCount: activePips,
            OpenRisksCount: exposures.Count,
            CriticalRisksCount: exposures.Count(e => e >= 15),
            ComputedAtUtc: now);
    }
}
