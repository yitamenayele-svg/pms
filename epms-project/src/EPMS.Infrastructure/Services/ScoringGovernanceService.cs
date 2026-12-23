using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

public sealed record SnapshotIntegrityReport(
    Guid SnapshotId,
    int SnapshotVersion,
    Guid? ParentSnapshotId,
    bool PayloadHashValid,
    bool AuditChainValid,
    string StoredSha256,
    string RecomputedSha256,
    string Status);

/// <summary>
/// Authoritative transactional service for Phase 5 scoring governance:
/// completeness-gated/waived finalization, immutable v+1 restatements,
/// calibration session workflow (OPEN -> UNDER_REVIEW -> LOCKED),
/// period-close readiness & governed locking, and SHA-256 snapshot verification.
/// </summary>
public sealed class ScoringGovernanceService
{
    private readonly EpmsDbContext _db;
    private readonly ConsolidationService _consolidation;
    private readonly IScoringEngine _engine;
    private readonly IAuditService _audit;

    public ScoringGovernanceService(
        EpmsDbContext db,
        ConsolidationService consolidation,
        IScoringEngine engine,
        IAuditService audit)
    {
        _db = db;
        _consolidation = consolidation;
        _engine = engine;
        _audit = audit;
    }

    public async Task<PeriodCloseReadinessSnapshot> EvaluatePeriodCloseReadinessAsync(
        Guid? cycleId,
        Guid periodId,
        CancellationToken ct = default)
    {
        var period = await _db.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PeriodId == periodId, ct)
            ?? throw new KeyNotFoundException("Fiscal period not found.");

        var cycle = await _db.PlanningCycles.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == period.CycleId, ct)
            ?? throw new KeyNotFoundException("Planning cycle not found.");

        var align = ScoringGovernanceValidator.ValidateCyclePeriodAlignment(
            cycleId, period.CycleId, cycle.Status, allowClosedCycle: true);
        if (!align.IsValid)
            throw new InvalidOperationException(align.ErrorMessage);

        var coveredPeriodIds = await _db.FiscalPeriods.AsNoTracking()
            .Where(p => p.CycleId == period.CycleId && p.MonthsFrom >= period.MonthsFrom && p.MonthsTo <= period.MonthsTo)
            .Select(p => p.PeriodId)
            .ToListAsync(ct);
        if (!coveredPeriodIds.Contains(period.PeriodId))
            coveredPeriodIds.Add(period.PeriodId);

        var activeUnitIds = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.EffectiveTo == null)
            .Select(u => u.UnitId)
            .ToListAsync(ct);

        var finalizedUnitIds = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.PeriodId == period.PeriodId && s.SubjectType == ScoringCodes.SubjectUnit)
            .Select(s => s.SubjectId)
            .Distinct()
            .ToListAsync(ct);

        var actualStatuses = await _db.PerformanceActuals.AsNoTracking()
            .Where(a => coveredPeriodIds.Contains(a.PeriodId))
            .Select(a => a.Status)
            .ToListAsync(ct);

        int draftActuals = actualStatuses.Count(s =>
            string.Equals(s, ScoringCodes.Draft, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, ScoringCodes.Reported, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s, ScoringCodes.Returned, StringComparison.OrdinalIgnoreCase));
        int unverifiedActuals = actualStatuses.Count(s =>
            string.Equals(s, ScoringCodes.Submitted, StringComparison.OrdinalIgnoreCase));

        var sessionStatuses = await _db.CalibrationSessions.AsNoTracking()
            .Where(s => s.PeriodId == period.PeriodId)
            .Select(s => s.Status)
            .ToListAsync(ct);

        int openCal = sessionStatuses.Count(s => string.Equals(s, ScoringCodes.CalibrationOpen, StringComparison.OrdinalIgnoreCase));
        int reviewCal = sessionStatuses.Count(s => string.Equals(s, ScoringCodes.CalibrationUnderReview, StringComparison.OrdinalIgnoreCase));
        int lockedCal = sessionStatuses.Count(s => string.Equals(s, ScoringCodes.CalibrationLocked, StringComparison.OrdinalIgnoreCase));

        var blockers = new List<string>();
        if (unverifiedActuals > 0)
            blockers.Add($"{unverifiedActuals} submitted actual(s) awaiting verification");
        if (draftActuals > 0)
            blockers.Add($"{draftActuals} draft/reported/returned actual(s) not finalized");
        if (openCal > 0)
            blockers.Add($"{openCal} calibration session(s) still OPEN");
        if (reviewCal > 0)
            blockers.Add($"{reviewCal} calibration session(s) still UNDER_REVIEW");
        if (activeUnitIds.Count > 0 && finalizedUnitIds.Count == 0)
            blockers.Add("No unit scorecard snapshots have been finalized for this period");

        return new PeriodCloseReadinessSnapshot(
            CycleId: period.CycleId,
            PeriodId: period.PeriodId,
            CycleStatus: cycle.Status,
            IsPeriodLocked: period.IsLocked,
            TotalActiveUnits: activeUnitIds.Count,
            FinalizedUnits: finalizedUnitIds.Count,
            UnverifiedActualsCount: unverifiedActuals,
            DraftActualsCount: draftActuals,
            OpenCalibrationSessionsCount: openCal,
            UnderReviewCalibrationSessionsCount: reviewCal,
            LockedCalibrationSessionsCount: lockedCal,
            CanLockCleanly: blockers.Count == 0,
            Blockers: blockers);
    }

    public async Task<ScorecardSnapshot> FinalizeUnitWithGovernanceAsync(
        Guid unitId,
        Guid periodId,
        string finalizedBy,
        string? reason,
        bool waiveCompleteness,
        CancellationToken ct = default)
    {
        var period = await _db.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PeriodId == periodId, ct)
            ?? throw new KeyNotFoundException("Fiscal period not found.");

        var cycle = await _db.PlanningCycles.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == period.CycleId, ct)
            ?? throw new KeyNotFoundException("Planning cycle not found.");

        var eval = await _consolidation.EvaluateUnitAsync(unitId, periodId, ct);
        decimal scoreValue = eval.Result.FinalPct ?? (waiveCompleteness ? (eval.Result.ProvisionalPct ?? 0m) : 0m);
        int ratingValue = Math.Clamp(_engine.Rating(scoreValue), 1, 5);

        var check = ScoringGovernanceValidator.ValidateFinalizationReadiness(
            cycle.Status,
            period.IsLocked,
            eval.Result.CanFinalize,
            eval.Result.CompletenessPct,
            eval.Result.BlockReason,
            waiveCompleteness,
            reason,
            scoreValue,
            ratingValue);

        if (!check.IsValid)
            throw new InvalidOperationException($"{check.ErrorCode}: {check.ErrorMessage}");

        var existing = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectId == unitId && s.PeriodId == periodId && s.SubjectType == ScoringCodes.SubjectUnit)
            .OrderByDescending(s => s.SnapshotVersion)
            .FirstOrDefaultAsync(ct);

        string payload = JsonSerializer.Serialize(eval.Result);
        string sha256 = ScoringGovernanceValidator.ComputePayloadSha256(payload);
        bool waived = !eval.Result.CanFinalize && waiveCompleteness;
        string finalReason = !string.IsNullOrWhiteSpace(reason)
            ? reason.Trim()
            : (waived ? "Completeness gate waived" : "Standard period close finalization");

        var snapshot = new ScorecardSnapshot
        {
            CycleId = period.CycleId,
            PeriodId = periodId,
            SubjectType = ScoringCodes.SubjectUnit,
            SubjectId = unitId,
            SnapshotVersion = (existing?.SnapshotVersion ?? 0) + 1,
            ParentSnapshotId = existing?.SnapshotId,
            ResultsScore = eval.Result.FinalPct ?? (waived ? eval.Result.ProvisionalPct : null),
            ProvisionalScore = eval.Result.ProvisionalPct,
            ConservativeFloorScore = eval.Result.ConservativePct,
            CompletenessPct = Math.Clamp(eval.Result.CompletenessPct, 0m, 100m),
            PreCalibrationScore = eval.Result.FinalPct ?? (waived ? eval.Result.ProvisionalPct : null),
            FinalScore = scoreValue,
            FinalRating = (byte)ratingValue,
            PayloadJson = payload,
            PayloadSha256 = sha256,
            FinalizedBy = finalizedBy,
            FinalizedAtUtc = DateTimeOffset.UtcNow,
            FinalizationReason = finalReason,
            IsWaivedCompleteness = waived
        };

        _db.ScorecardSnapshots.Add(snapshot);
        foreach (var line in eval.Result.Lines)
        {
            var input = eval.Inputs.FirstOrDefault(i => i.Code == line.Code);
            _db.SnapshotKpiLines.Add(new SnapshotKpiLine
            {
                LineId = Guid.NewGuid(),
                SnapshotId = snapshot.SnapshotId,
                LineType = "KPI",
                TargetValue = input?.Target,
                ActualValue = input?.Actual,
                AchievementPct = line.AchievementPct,
                WeightPct = line.WeightPct,
                ContributionPoints = line.AchievementPct is null ? null : line.AchievementPct.Value * line.WeightPct / 100m
            });
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync(
            "ScorecardSnapshot",
            snapshot.SnapshotId,
            waived ? "FINALIZED_WAIVED" : "FINALIZED",
            finalizedBy,
            null,
            JsonSerializer.Serialize(new { snapshot.SnapshotVersion, snapshot.FinalScore, snapshot.CompletenessPct, waived, finalReason }),
            snapshot.FinalScore,
            ct: ct);

        return snapshot;
    }

    public async Task<ScorecardSnapshot> RestateSnapshotAsync(
        Guid sourceSnapshotId,
        string? reason,
        bool allowLockedOverride,
        string actorUserId,
        CancellationToken ct = default)
    {
        var source = await _db.ScorecardSnapshots.AsNoTracking()
            .FirstOrDefaultAsync(s => s.SnapshotId == sourceSnapshotId, ct)
            ?? throw new KeyNotFoundException("Source snapshot not found.");

        var period = await _db.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PeriodId == source.PeriodId, ct)
            ?? throw new KeyNotFoundException("Fiscal period not found.");

        var cycle = await _db.PlanningCycles.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == source.CycleId, ct)
            ?? throw new KeyNotFoundException("Planning cycle not found.");

        var check = ScoringGovernanceValidator.ValidateRestatement(cycle.Status, period.IsLocked, reason, allowLockedOverride);
        if (!check.IsValid)
            throw new InvalidOperationException($"{check.ErrorCode}: {check.ErrorMessage}");

        int maxVersion = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectId == source.SubjectId && s.PeriodId == source.PeriodId && s.SubjectType == source.SubjectType)
            .MaxAsync(s => (int?)s.SnapshotVersion, ct) ?? source.SnapshotVersion;

        string payload;
        decimal finalScore;
        byte finalRating;
        decimal completenessPct;
        decimal? provisional;
        decimal? floor;
        var kpiLines = new List<SnapshotKpiLine>();

        if (string.Equals(source.SubjectType, ScoringCodes.SubjectUnit, StringComparison.OrdinalIgnoreCase))
        {
            var eval = await _consolidation.EvaluateUnitAsync(source.SubjectId, source.PeriodId, ct);
            finalScore = eval.Result.FinalPct ?? eval.Result.ProvisionalPct ?? source.FinalScore;
            finalRating = (byte)Math.Clamp(_engine.Rating(finalScore), 1, 5);
            completenessPct = Math.Clamp(eval.Result.CompletenessPct, 0m, 100m);
            provisional = eval.Result.ProvisionalPct;
            floor = eval.Result.ConservativePct;
            payload = JsonSerializer.Serialize(eval.Result);
            foreach (var line in eval.Result.Lines)
            {
                var input = eval.Inputs.FirstOrDefault(i => i.Code == line.Code);
                kpiLines.Add(new SnapshotKpiLine
                {
                    LineId = Guid.NewGuid(),
                    LineType = "KPI",
                    TargetValue = input?.Target,
                    ActualValue = input?.Actual,
                    AchievementPct = line.AchievementPct,
                    WeightPct = line.WeightPct,
                    ContributionPoints = line.AchievementPct is null ? null : line.AchievementPct.Value * line.WeightPct / 100m
                });
            }
        }
        else
        {
            finalScore = source.FinalScore;
            finalRating = source.FinalRating;
            completenessPct = source.CompletenessPct;
            provisional = source.ProvisionalScore;
            floor = source.ConservativeFloorScore;
            payload = source.PayloadJson;
            var oldLines = await _db.SnapshotKpiLines.AsNoTracking()
                .Where(l => l.SnapshotId == source.SnapshotId)
                .ToListAsync(ct);
            foreach (var ol in oldLines)
            {
                kpiLines.Add(new SnapshotKpiLine
                {
                    LineId = Guid.NewGuid(),
                    ObjectiveId = ol.ObjectiveId,
                    KpiId = ol.KpiId,
                    LineType = ol.LineType,
                    TargetValue = ol.TargetValue,
                    ActualValue = ol.ActualValue,
                    AchievementPct = ol.AchievementPct,
                    WeightPct = ol.WeightPct,
                    ContributionPoints = ol.ContributionPoints
                });
            }
        }

        // Preserve source snapshot strictly immutable; chain the new version via ParentSnapshotId.
        var fresh = new ScorecardSnapshot
        {
            CycleId = source.CycleId,
            PeriodId = source.PeriodId,
            SubjectType = source.SubjectType,
            SubjectId = source.SubjectId,
            SnapshotVersion = maxVersion + 1,
            ParentSnapshotId = source.SnapshotId,
            ResultsScore = finalScore,
            CompetencyScore = source.CompetencyScore,
            MultiRaterScore = source.MultiRaterScore,
            PreCalibrationScore = finalScore,
            FinalScore = finalScore,
            FinalRating = finalRating,
            CompletenessPct = completenessPct,
            ProvisionalScore = provisional,
            ConservativeFloorScore = floor,
            PayloadJson = payload,
            PayloadSha256 = ScoringGovernanceValidator.ComputePayloadSha256(payload),
            FinalizedBy = actorUserId,
            FinalizedAtUtc = DateTimeOffset.UtcNow,
            FinalizationReason = reason!.Trim(),
            IsWaivedCompleteness = source.IsWaivedCompleteness
        };

        _db.ScorecardSnapshots.Add(fresh);
        foreach (var line in kpiLines)
        {
            line.SnapshotId = fresh.SnapshotId;
            _db.SnapshotKpiLines.Add(line);
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync(
            "ScorecardSnapshot",
            fresh.SnapshotId,
            "RESTATED",
            actorUserId,
            source.SnapshotId.ToString(),
            JsonSerializer.Serialize(new { parentSnapshotId = source.SnapshotId, fresh.SnapshotVersion, reason = reason!.Trim(), allowLockedOverride }),
            fresh.FinalScore,
            ct: ct);

        return fresh;
    }

    public async Task<SnapshotIntegrityReport> VerifySnapshotIntegrityAsync(Guid snapshotId, CancellationToken ct = default)
    {
        var snap = await _db.ScorecardSnapshots.AsNoTracking()
            .FirstOrDefaultAsync(s => s.SnapshotId == snapshotId, ct)
            ?? throw new KeyNotFoundException("Snapshot not found.");

        string recomputed = ScoringGovernanceValidator.ComputePayloadSha256(snap.PayloadJson);
        bool hashValid = ScoringGovernanceValidator.VerifySnapshotPayloadHash(snap.PayloadJson, snap.PayloadSha256);
        bool chainValid = await _audit.VerifyChainAsync(ct);

        string status = (hashValid, chainValid) switch
        {
            (true, true) => "VERIFIED",
            (false, true) => "PAYLOAD_HASH_MISMATCH",
            (true, false) => "AUDIT_CHAIN_BROKEN",
            _ => "INTEGRITY_COMPROMISED"
        };

        return new SnapshotIntegrityReport(
            snap.SnapshotId,
            snap.SnapshotVersion,
            snap.ParentSnapshotId,
            hashValid,
            chainValid,
            snap.PayloadSha256,
            recomputed,
            status);
    }

    public async Task<CalibrationSession> TransitionCalibrationSessionAsync(
        Guid sessionId,
        string targetStatus,
        string? reason,
        string actorUserId,
        CancellationToken ct = default)
    {
        var session = await _db.CalibrationSessions.FirstOrDefaultAsync(x => x.SessionId == sessionId, ct)
            ?? throw new KeyNotFoundException("Calibration session not found.");

        var adjustments = await _db.CalibrationAdjustments.AsNoTracking()
            .Where(a => a.SessionId == sessionId)
            .Select(a => a.Justification)
            .ToListAsync(ct);

        bool hasIncomplete = adjustments.Any(j => string.IsNullOrWhiteSpace(j) || j.Trim().Length < 5);

        var check = ScoringGovernanceValidator.ValidateCalibrationSessionTransition(
            session.Status, targetStatus, reason, adjustments.Count, hasIncomplete);
        if (!check.IsValid)
            throw new InvalidOperationException($"{check.ErrorCode}: {check.ErrorMessage}");

        string previousStatus = session.Status;
        string normalized = targetStatus.Trim().ToUpperInvariant();
        var now = DateTimeOffset.UtcNow;

        session.Status = normalized;
        if (normalized == ScoringCodes.CalibrationUnderReview)
        {
            session.ReviewedBy = actorUserId;
            session.ReviewedAtUtc = now;
        }
        else if (normalized == ScoringCodes.CalibrationLocked)
        {
            session.LockedBy = actorUserId;
            session.LockedAtUtc = now;
            session.LockReason = string.IsNullOrWhiteSpace(reason) ? "Locked after calibration review" : reason.Trim();
        }
        else if (normalized == ScoringCodes.CalibrationOpen)
        {
            session.LockedBy = null;
            session.LockedAtUtc = null;
            session.LockReason = reason?.Trim();
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync(
            "CalibrationSession",
            session.SessionId,
            "STATUS_" + normalized,
            actorUserId,
            previousStatus,
            JsonSerializer.Serialize(new { from = previousStatus, to = normalized, adjustmentsCount = adjustments.Count, reason = reason?.Trim() }),
            null,
            ct: ct);

        return session;
    }

    public async Task<FiscalPeriod> LockPeriodWithGovernanceAsync(
        Guid periodId,
        bool forceOverride,
        string? reason,
        string actorUserId,
        CancellationToken ct = default)
    {
        var readiness = await EvaluatePeriodCloseReadinessAsync(null, periodId, ct);
        var check = ScoringGovernanceValidator.ValidatePeriodCloseLock(readiness, forceOverride, reason);
        if (!check.IsValid)
            throw new InvalidOperationException($"{check.ErrorCode}: {check.ErrorMessage}");

        var period = await _db.FiscalPeriods.FirstOrDefaultAsync(p => p.PeriodId == periodId, ct)
            ?? throw new KeyNotFoundException("Fiscal period not found.");

        period.IsLocked = true;
        await _db.SaveChangesAsync(ct);

        await _audit.AppendAsync(
            "FiscalPeriod",
            period.PeriodId,
            forceOverride && !readiness.CanLockCleanly ? "LOCKED_WITH_OVERRIDE" : "LOCKED",
            actorUserId,
            "OPEN",
            JsonSerializer.Serialize(new
            {
                period.PeriodCode,
                forceOverride,
                reason = reason?.Trim(),
                readiness.FinalizedUnits,
                readiness.TotalActiveUnits,
                blockers = readiness.Blockers
            }),
            null,
            ct: ct);

        return period;
    }

    public async Task<FiscalPeriod> ReopenPeriodWithGovernanceAsync(
        Guid periodId,
        string? reason,
        string actorUserId,
        CancellationToken ct = default)
    {
        var period = await _db.FiscalPeriods.FirstOrDefaultAsync(p => p.PeriodId == periodId, ct)
            ?? throw new KeyNotFoundException("Fiscal period not found.");

        var cycle = await _db.PlanningCycles.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == period.CycleId, ct)
            ?? throw new KeyNotFoundException("Planning cycle not found.");

        var check = ScoringGovernanceValidator.ValidatePeriodReopen(cycle.Status, period.IsLocked, reason);
        if (!check.IsValid)
            throw new InvalidOperationException($"{check.ErrorCode}: {check.ErrorMessage}");

        period.IsLocked = false;
        await _db.SaveChangesAsync(ct);

        await _audit.AppendAsync(
            "FiscalPeriod",
            period.PeriodId,
            "REOPENED",
            actorUserId,
            "LOCKED",
            JsonSerializer.Serialize(new { period.PeriodCode, reason = reason!.Trim() }),
            null,
            ct: ct);

        return period;
    }
}
