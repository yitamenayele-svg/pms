using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>
/// Transactional Phase 4 Performance Execution, Actuals Entry, Evidence Custody &amp;
/// Multi-Level Verification Service. Persists ActualVerificationHistory &amp; EvidenceCustodyLog
/// on every governance transition and enforces period/cycle locks + SoD.
/// </summary>
public sealed class ExecutionGovernanceService
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly IScoringEngine _engine;
    private readonly IFileStorage _storage;

    public ExecutionGovernanceService(EpmsDbContext db, IAuditService audit, IScoringEngine engine, IFileStorage storage)
    {
        _db = db;
        _audit = audit;
        _engine = engine;
        _storage = storage;
    }

    public sealed record ServiceResult<T>(bool Ok, int StatusCode, string? ErrorCode, string? Message, T? Data, IReadOnlyList<string>? Details = null);

    public sealed record ActualSaveInput(
        Guid KpiId,
        Guid PeriodId,
        Guid SubjectId,
        string SubjectType,
        decimal? ActualValue,
        decimal? TargetValue,
        decimal? VolumeWeight,
        string? QualifierValue);

    public async Task<ServiceResult<PerformanceActual>> SaveActualAsync(
        ActualSaveInput req,
        string? actorUserId,
        CancellationToken ct = default)
    {
        string subjectType = (req.SubjectType ?? ScoringCodes.SubjectUnit).Trim().ToUpperInvariant();
        if (!ExecutionGovernanceValidator.ValidSubjectTypes.Contains(subjectType))
            return Fail<PerformanceActual>(400, "ERR_SUBJECT_TYPE", "SubjectType must be UNIT or EMPLOYEE.");
        if (req.SubjectId == Guid.Empty)
            return Fail<PerformanceActual>(400, "ERR_SUBJECT_REQUIRED", "A valid SubjectId is required.");
        if (req.VolumeWeight is < 0m)
            return Fail<PerformanceActual>(400, "ERR_VOLUME_NEGATIVE", "VolumeWeight cannot be negative.");

        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == req.PeriodId, ct);
        if (period is null)
            return Fail<PerformanceActual>(404, "ERR_PERIOD_NOT_FOUND", "Selected fiscal period does not exist.");
        if (period.IsLocked)
            return Fail<PerformanceActual>(409, "ERR_PERIOD_LOCKED", "The fiscal period is locked; actuals cannot be modified.");

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == period.CycleId, ct);
        if (cycle is not null && string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            return Fail<PerformanceActual>(409, "ERR_CYCLE_CLOSED", "Cannot record or update actuals inside a CLOSED planning cycle.");

        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == req.KpiId, ct);
        if (kpi is null)
            return Fail<PerformanceActual>(404, "ERR_KPI_NOT_FOUND", "Selected KPI does not exist.");

        var objCycleId = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.ObjectiveId == kpi.ObjectiveId)
            .Select(o => (Guid?)o.CycleId)
            .FirstOrDefaultAsync(ct);
        if (objCycleId.HasValue && objCycleId.Value != period.CycleId)
            return Fail<PerformanceActual>(400, "ERR_CROSS_CYCLE_ACTUAL", "KPI and Fiscal Period belong to different Planning Cycles.");

        var existing = await _db.PerformanceActuals
            .Where(x => x.KpiId == req.KpiId && x.PeriodId == req.PeriodId && x.SubjectId == req.SubjectId)
            .OrderByDescending(x => x.ServerReceivedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (existing is not null && existing.IsLocked)
            return Fail<PerformanceActual>(409, "ERR_ACTUAL_LOCKED", "This actual record is finalized and locked. Reopen it with a mandatory reason before editing.");

        var now = DateTimeOffset.UtcNow;
        string histAction;
        string? prevStatus = existing?.Status;
        PerformanceActual a;

        if (existing is not null && existing.Status is ScoringCodes.Verified or ScoringCodes.Finalized)
        {
            // Immutable audit-preserving restatement chain
            a = new PerformanceActual
            {
                ActualId = Guid.NewGuid(),
                KpiId = req.KpiId,
                PeriodId = req.PeriodId,
                SubjectType = subjectType,
                SubjectId = req.SubjectId,
                Status = req.ActualValue.HasValue ? ScoringCodes.Reported : ScoringCodes.NotReported,
                VerificationLevel = "SELF",
                VerificationStatus = "RESTATEMENT_DRAFT",
                SupersedesActualId = existing.ActualId,
                SourceSystem = "MANUAL",
                SubmittedBy = actorUserId
            };
            _db.PerformanceActuals.Add(a);
            histAction = "RESTATEMENT_CREATED";
        }
        else if (existing is not null)
        {
            a = existing;
            a.SubjectType = subjectType;
            // Preserve SUBMITTED status when adjusted prior to verification; otherwise REPORTED/NOT_REPORTED
            if (a.Status != ScoringCodes.Submitted)
                a.Status = req.ActualValue.HasValue ? ScoringCodes.Reported : ScoringCodes.NotReported;
            a.SubmittedBy = actorUserId;
            histAction = "UPDATED";
        }
        else
        {
            a = new PerformanceActual
            {
                ActualId = Guid.NewGuid(),
                KpiId = req.KpiId,
                PeriodId = req.PeriodId,
                SubjectType = subjectType,
                SubjectId = req.SubjectId,
                Status = req.ActualValue.HasValue ? ScoringCodes.Reported : ScoringCodes.NotReported,
                VerificationLevel = "SELF",
                VerificationStatus = "DRAFT",
                SourceSystem = "MANUAL",
                SubmittedBy = actorUserId
            };
            _db.PerformanceActuals.Add(a);
            histAction = "CREATED";
        }

        decimal? effectiveTarget = req.TargetValue ?? kpi.AnnualTargetValue;
        a.RawActualValue = req.ActualValue;
        a.TargetValue = req.TargetValue;
        a.TargetValueAtCalc = effectiveTarget;
        a.BaselineValue = kpi.BaselineValue;
        a.VolumeWeight = req.VolumeWeight;
        a.QualifierValue = req.QualifierValue;
        a.ServerReceivedAtUtc = now;
        a.FormulaVersionId = kpi.CurrentFormulaVersionId;

        if (a.RawActualValue.HasValue)
        {
            a.AchievementPct = _engine.ComputeKpiAchievement(new KpiScoreInput
            {
                Code = kpi.KpiCode,
                KpiType = kpi.KpiType,
                WeightPct = kpi.WeightPct,
                Actual = a.RawActualValue,
                Target = effectiveTarget,
                Baseline = kpi.BaselineValue,
                IsBaselineRelative = kpi.IsBaselineRelative,
                FloorPct = kpi.FloorPct,
                CapPct = kpi.CapPct <= 0 ? 100m : kpi.CapPct,
                PenaltyScale = kpi.ZeroTargetPenaltyScale,
                DeadbandInner = kpi.ToleranceInner,
                DeadbandOuter = kpi.ToleranceOuter,
                BinaryVerifiedComplete = a.Status == ScoringCodes.Verified
            });
        }
        else
        {
            a.AchievementPct = null;
        }

        var (variance, rag) = ExecutionGovernanceValidator.ComputeVarianceAndRag(
            a.RawActualValue, effectiveTarget, a.AchievementPct, kpi.KpiType, kpi.Direction);
        a.Variance = variance;
        a.RAGStatus = rag;

        _db.ActualVerificationHistorys.Add(new ActualVerificationHistory
        {
            VerificationHistoryId = Guid.NewGuid(),
            ActualId = a.ActualId,
            StepCode = a.VerificationLevel,
            Action = histAction,
            ActorUserId = actorUserId ?? "system",
            Comments = histAction == "RESTATEMENT_CREATED" ? $"Restatement superseding {existing!.ActualId}" : null,
            FromStatus = prevStatus,
            ToStatus = a.Status,
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("PerformanceActual", a.ActualId, histAction, actorUserId, prevStatus, a.Status, null, ct: ct);

        return new ServiceResult<PerformanceActual>(true, 200, null, null, a);
    }

    public async Task<ServiceResult<PerformanceActual>> TransitionActualAsync(
        Guid actualId,
        string action,
        string? comment,
        string? actorUserId,
        bool isApprover,
        bool isSystemAdmin,
        CancellationToken ct = default)
    {
        var a = await _db.PerformanceActuals.FirstOrDefaultAsync(x => x.ActualId == actualId, ct);
        if (a is null)
            return Fail<PerformanceActual>(404, "ERR_ACTUAL_NOT_FOUND", "Performance actual record not found.");

        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == a.PeriodId, ct);
        bool periodLocked = period?.IsLocked == true;
        bool cycleClosed = false;
        if (period is not null)
        {
            var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == period.CycleId, ct);
            cycleClosed = cycle is not null && string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase);
        }

        string act = (action ?? "").Trim().ToUpperInvariant();
        if (act != "SUBMIT" && !isApprover)
            return Fail<PerformanceActual>(403, "ERR_FORBIDDEN", "Reviewing, verifying, returning, locking, or reopening actuals requires an approver role.");

        if (cycleClosed && act != "REOPEN")
            return Fail<PerformanceActual>(409, "ERR_CYCLE_CLOSED", "Cannot transition actuals inside a CLOSED planning cycle.");

        var (ok, nextStatus, nextLevel, err) = ExecutionGovernanceValidator.ValidateActualTransition(a.Status, a.IsLocked, act, comment);
        if (!ok)
            return Fail<PerformanceActual>(400, "ERR_INVALID_TRANSITION", err ?? "Invalid transition.");

        if (act == "SUBMIT")
        {
            var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == a.KpiId, ct);
            int validEvCount = await _db.EvidenceDocuments.AsNoTracking()
                .CountAsync(d => d.ActualId == a.ActualId && d.TamperStatus != "REJECTED" && d.TamperStatus != "HASH_MISMATCH" && d.TamperStatus != "TAMPER_SUSPECTED", ct);
            var subErrs = ExecutionGovernanceValidator.ValidateActualForSubmit(
                a.RawActualValue, periodLocked, cycleClosed, kpi?.EvidenceRequired, validEvCount);
            if (subErrs.Count > 0)
                return Fail<PerformanceActual>(400, "ERR_SUBMIT_VALIDATION", string.Join(" ", subErrs), subErrs);
        }

        if (act is "VERIFY" or "LOCK" && !PlanningValidators.CanApproveWithSoD(a.SubmittedBy, actorUserId, allowAdminOverride: isSystemAdmin))
        {
            return Fail<PerformanceActual>(409, "ERR_SOD_VIOLATION",
                "Segregation of Duties: You cannot verify or lock an actual that you personally submitted.");
        }

        string prevStatus = a.Status;
        var now = DateTimeOffset.UtcNow;
        a.Status = nextStatus;
        a.VerificationLevel = nextLevel;
        a.VerificationStatus = act == "VERIFY" ? "APPROVED" : act == "LOCK" ? "LOCKED" : nextStatus;

        if (act == "SUBMIT")
        {
            a.SubmittedBy = actorUserId;
            a.SubmittedAtUtc = now;
            a.RejectionReason = null;
            a.SlaDueAtUtc = now.AddDays(3);
            _db.Notifications.Add(new Notification
            {
                UserId = "planning-reviewers",
                Category = "EXECUTION",
                Title = "Performance actual submitted for verification",
                Body = $"Actual {a.ActualId} was submitted for verification. {comment}".Trim(),
                LinkUrl = "/Execution/Actuals",
                IsRead = false,
                CreatedAtUtc = now,
                Channel = "INAPP",
                Priority = 2
            });
        }
        else if (act is "SUPERVISOR_VERIFY" or "REVIEW")
        {
            a.VerificationComment = comment;
        }
        else if (act == "VERIFY")
        {
            a.VerifiedBy = actorUserId;
            a.VerifiedAtUtc = now;
            a.VerificationComment = comment;
            a.RejectionReason = null;
            // Re-score binary KPIs once verified
            var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == a.KpiId, ct);
            if (kpi is not null && string.Equals(kpi.KpiType, ScoringCodes.BinaryCompletion, StringComparison.OrdinalIgnoreCase))
            {
                a.AchievementPct = _engine.ComputeKpiAchievement(new KpiScoreInput
                {
                    Code = kpi.KpiCode, KpiType = kpi.KpiType, WeightPct = kpi.WeightPct,
                    Actual = a.RawActualValue, Target = a.TargetValueAtCalc ?? kpi.AnnualTargetValue, Baseline = kpi.BaselineValue,
                    IsBaselineRelative = kpi.IsBaselineRelative, FloorPct = kpi.FloorPct, CapPct = kpi.CapPct <= 0 ? 100m : kpi.CapPct,
                    BinaryVerifiedComplete = true
                });
                var (v, r) = ExecutionGovernanceValidator.ComputeVarianceAndRag(a.RawActualValue, a.TargetValueAtCalc ?? kpi.AnnualTargetValue, a.AchievementPct, kpi.KpiType, kpi.Direction);
                a.Variance = v; a.RAGStatus = r;
            }
        }
        else if (act == "LOCK")
        {
            a.IsLocked = true;
            a.VerificationComment = comment;
        }
        else if (act is "RETURN" or "REJECT")
        {
            a.RejectionReason = comment!.Trim();
            a.VerificationComment = comment!.Trim();
            if (!string.IsNullOrWhiteSpace(a.SubmittedBy))
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = a.SubmittedBy,
                    Category = "EXECUTION",
                    Title = $"Performance actual {nextStatus.ToLowerInvariant()}",
                    Body = $"Reason: {a.RejectionReason}",
                    LinkUrl = "/Execution/Actuals",
                    IsRead = false,
                    CreatedAtUtc = now,
                    Channel = "INAPP",
                    Priority = 1
                });
            }
        }
        else if (act == "REOPEN")
        {
            a.IsLocked = false;
            a.ReopenedBy = actorUserId;
            a.ReopenedAtUtc = now;
            a.ReopenReason = comment!.Trim();
            a.RejectionReason = comment!.Trim();
        }

        _db.ActualVerificationHistorys.Add(new ActualVerificationHistory
        {
            VerificationHistoryId = Guid.NewGuid(),
            ActualId = a.ActualId,
            StepCode = nextLevel,
            Action = act,
            ActorUserId = actorUserId ?? "system",
            Comments = comment,
            FromStatus = prevStatus,
            ToStatus = a.Status,
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("PerformanceActual", a.ActualId, $"TRANSITION_{act}", actorUserId, prevStatus, a.Status, comment, ct: ct);

        return new ServiceResult<PerformanceActual>(true, 200, null, null, a);
    }

    public async Task<ServiceResult<object>> ReviewEvidenceAsync(
        Guid evidenceId,
        string action,
        string? comment,
        string? actorUserId,
        bool isSystemAdmin,
        CancellationToken ct = default)
    {
        var doc = await _db.EvidenceDocuments.FirstOrDefaultAsync(d => d.EvidenceId == evidenceId, ct);
        if (doc is null)
            return Fail<object>(404, "ERR_EVIDENCE_NOT_FOUND", "Evidence document not found.");

        string act = (action ?? "VERIFY").Trim().ToUpperInvariant();
        if (act == "VERIFY" && !PlanningValidators.CanApproveWithSoD(doc.UploadedBy, actorUserId, allowAdminOverride: isSystemAdmin))
            return Fail<object>(403, "ERR_SOD_VIOLATION", "Segregation of Duties: The uploader cannot verify their own evidence.");

        bool? hashOk = null;
        string? currentHash = null;
        if (act == "VERIFY")
        {
            currentHash = await _storage.ComputeSha256Async(doc.StorageBlobUri, ct);
            hashOk = string.Equals(currentHash, doc.Sha256Hash, StringComparison.OrdinalIgnoreCase);
        }

        var (ok, nextStatus, err) = ExecutionGovernanceValidator.ValidateEvidenceAction(act, hashOk, comment);
        if (!ok)
            return Fail<object>(400, "ERR_EVIDENCE_VALIDATION", err ?? "Invalid evidence action.");

        var now = DateTimeOffset.UtcNow;
        doc.TamperStatus = nextStatus;
        doc.ReviewedBy = actorUserId;
        doc.ReviewedAtUtc = now;
        if (act is "REJECT" or "FLAG_TAMPER")
            doc.RejectionReason = comment!.Trim();
        else if (nextStatus == "VERIFIED")
            doc.RejectionReason = null;

        _db.EvidenceCustodyLogs.Add(new EvidenceCustodyLog
        {
            EvidenceId = doc.EvidenceId,
            EventType = nextStatus,
            ActorUserId = actorUserId ?? "system",
            PrincipalUserId = actorUserId,
            CorrelationId = Guid.NewGuid(),
            CreatedAtUtc = now
        });

        // Promote linked actual ONLY if evidence hash verified AND actual is formally submitted/under review
        // AND verifier != actual submitter (never auto-verify DRAFT/REPORTED actuals!)
        bool actualVerified = false;
        if (nextStatus == "VERIFIED" && doc.ActualId is Guid aid)
        {
            var actual = await _db.PerformanceActuals.FirstOrDefaultAsync(a => a.ActualId == aid, ct);
            if (actual is not null
                && !actual.IsLocked
                && actual.Status is ScoringCodes.Submitted or "UNDER_REVIEW"
                && PlanningValidators.CanApproveWithSoD(actual.SubmittedBy, actorUserId, allowAdminOverride: isSystemAdmin))
            {
                string prev = actual.Status;
                actual.Status = ScoringCodes.Verified;
                actual.VerificationLevel = "FINAL";
                actual.VerificationStatus = "APPROVED";
                actual.VerifiedBy = actorUserId;
                actual.VerifiedAtUtc = now;
                actual.VerificationComment = comment ?? "Verified via evidence SHA-256 verification.";
                actualVerified = true;

                _db.ActualVerificationHistorys.Add(new ActualVerificationHistory
                {
                    VerificationHistoryId = Guid.NewGuid(),
                    ActualId = actual.ActualId,
                    StepCode = "FINAL",
                    Action = "VERIFY_VIA_EVIDENCE",
                    ActorUserId = actorUserId ?? "system",
                    Comments = $"Evidence {doc.OriginalFileName} SHA-256 verified.",
                    FromStatus = prev,
                    ToStatus = actual.Status,
                    CreatedAtUtc = now
                });
            }
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("EvidenceDocument", doc.EvidenceId, nextStatus, actorUserId, null, currentHash ?? comment, comment, ct: ct);

        return new ServiceResult<object>(true, 200, null, null, new
        {
            doc.EvidenceId,
            tamperStatus = doc.TamperStatus,
            hash = currentHash ?? doc.Sha256Hash,
            reviewedBy = doc.ReviewedBy,
            reviewedAtUtc = doc.ReviewedAtUtc,
            rejectionReason = doc.RejectionReason,
            linkedActualVerified = actualVerified
        });
    }

    public async Task<object> GetSummaryAsync(Guid? periodId, CancellationToken ct = default)
    {
        var aq = _db.PerformanceActuals.AsNoTracking().AsQueryable();
        if (periodId is Guid pid && pid != Guid.Empty) aq = aq.Where(a => a.PeriodId == pid);
        var actuals = await aq.Select(a => new { a.Status, a.IsLocked, a.RAGStatus }).ToListAsync(ct);

        var evs = await _db.EvidenceDocuments.AsNoTracking()
            .Select(d => new { d.TamperStatus })
            .ToListAsync(ct);

        return new
        {
            totalActuals = actuals.Count,
            draftOrReported = actuals.Count(a => a.Status is "DRAFT" or "REPORTED" or "NOT_REPORTED"),
            submitted = actuals.Count(a => a.Status == "SUBMITTED"),
            underReview = actuals.Count(a => a.Status == "UNDER_REVIEW"),
            verified = actuals.Count(a => a.Status == "VERIFIED"),
            finalized = actuals.Count(a => a.Status == "FINALIZED" || a.IsLocked),
            returnedOrRejected = actuals.Count(a => a.Status is "RETURNED" or "REJECTED"),
            redCount = actuals.Count(a => a.RAGStatus == "RED"),
            amberCount = actuals.Count(a => a.RAGStatus == "AMBER"),
            greenCount = actuals.Count(a => a.RAGStatus == "GREEN"),
            evidenceTotal = evs.Count,
            evidenceVerified = evs.Count(e => e.TamperStatus == "VERIFIED"),
            evidenceFlagged = evs.Count(e => e.TamperStatus is "HASH_MISMATCH" or "TAMPER_SUSPECTED" or "REJECTED")
        };
    }

    private static ServiceResult<T> Fail<T>(int status, string code, string message, IReadOnlyList<string>? details = null)
        => new(false, status, code, message, default, details);
}
