using System.Security.Cryptography;
using System.Text;

namespace EPMS.Application.Scoring;

public sealed record GovernanceValidationResult(bool IsValid, string ErrorCode, string? ErrorMessage)
{
    public static GovernanceValidationResult Ok() => new(true, string.Empty, null);
    public static GovernanceValidationResult Fail(string code, string message) => new(false, code, message);
}

public sealed record PeriodCloseReadinessSnapshot(
    Guid CycleId,
    Guid PeriodId,
    string CycleStatus,
    bool IsPeriodLocked,
    int TotalActiveUnits,
    int FinalizedUnits,
    int UnverifiedActualsCount,
    int DraftActualsCount,
    int OpenCalibrationSessionsCount,
    int UnderReviewCalibrationSessionsCount,
    int LockedCalibrationSessionsCount,
    bool CanLockCleanly,
    IReadOnlyList<string> Blockers);

/// <summary>
/// Pure, unit-testable Phase 5 governance rules for scorecard finalization, restatement lineage,
/// calibration workflow moderation, period-close locking, and SHA-256 snapshot integrity checks.
/// </summary>
public static class ScoringGovernanceValidator
{
    public const decimal MaxCalibrationDeltaPct = 30m;
    public const decimal DefaultMaxPostCalibrationScore = 150m;

    private static readonly HashSet<string> ValidSubjectTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "UNIT", "EMPLOYEE"
    };

    private static readonly HashSet<string> ValidCalibrationStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "OPEN", "UNDER_REVIEW", "LOCKED"
    };

    public static GovernanceValidationResult ValidateCyclePeriodAlignment(
        Guid? requestedCycleId,
        Guid periodCycleId,
        string cycleStatus,
        bool allowClosedCycle = false)
    {
        if (requestedCycleId.HasValue && requestedCycleId.Value != periodCycleId)
            return GovernanceValidationResult.Fail(
                "ERR_CYCLE_PERIOD_MISMATCH",
                "The selected fiscal period does not belong to the specified planning cycle.");

        if (!allowClosedCycle && string.Equals(cycleStatus, "CLOSED", StringComparison.OrdinalIgnoreCase))
            return GovernanceValidationResult.Fail(
                "ERR_CYCLE_CLOSED",
                "Planning cycle is CLOSED and does not permit scoring modifications.");

        return GovernanceValidationResult.Ok();
    }

    public static GovernanceValidationResult ValidateFinalizationReadiness(
        string cycleStatus,
        bool periodIsLocked,
        bool canFinalizeByGate,
        decimal completenessPct,
        string? blockReason,
        bool waiveCompleteness,
        string? reason,
        decimal finalScore,
        int finalRating)
    {
        if (string.Equals(cycleStatus, "CLOSED", StringComparison.OrdinalIgnoreCase))
            return GovernanceValidationResult.Fail("ERR_CYCLE_CLOSED", "Cannot finalize scorecards in a CLOSED planning cycle.");

        if (periodIsLocked)
            return GovernanceValidationResult.Fail("ERR_PERIOD_LOCKED", "Fiscal period is locked. Reopen the period with justification before finalizing.");

        if (finalScore < 0m)
            return GovernanceValidationResult.Fail("ERR_INVALID_SCORE", "Final scorecard score cannot be negative.");

        if (finalRating < 1 || finalRating > 5)
            return GovernanceValidationResult.Fail("ERR_INVALID_RATING", "Final rating must be between 1 and 5.");

        if (!canFinalizeByGate)
        {
            if (!waiveCompleteness)
                return GovernanceValidationResult.Fail(
                    "ERR_COMPLETENESS_GATE",
                    $"Cannot finalize: completeness {completenessPct:0.##}% ({blockReason ?? "below gate"}). Provide a completeness waiver with justification to override.");

            if (string.IsNullOrWhiteSpace(reason))
                return GovernanceValidationResult.Fail(
                    "ERR_WAIVER_REASON_REQUIRED",
                    "A written justification is mandatory when waiving the completeness gate.");
        }

        return GovernanceValidationResult.Ok();
    }

    public static GovernanceValidationResult ValidateRestatement(
        string cycleStatus,
        bool periodIsLocked,
        string? reason,
        bool allowLockedOverride = false)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            return GovernanceValidationResult.Fail(
                "ERR_RESTATEMENT_REASON_REQUIRED",
                "A clear written restatement justification (at least 5 characters) is mandatory.");

        if (string.Equals(cycleStatus, "CLOSED", StringComparison.OrdinalIgnoreCase) && !allowLockedOverride)
            return GovernanceValidationResult.Fail(
                "ERR_CYCLE_CLOSED",
                "Cannot restate a snapshot in a CLOSED planning cycle without formal override.");

        if (periodIsLocked && !allowLockedOverride)
            return GovernanceValidationResult.Fail(
                "ERR_PERIOD_LOCKED",
                "Cannot restate a snapshot in a locked fiscal period without formal reopen or override.");

        return GovernanceValidationResult.Ok();
    }

    public static GovernanceValidationResult ValidateCalibrationSessionTransition(
        string currentStatus,
        string targetStatus,
        string? reason,
        int adjustmentCount,
        bool hasIncompleteJustifications)
    {
        var cur = (currentStatus ?? string.Empty).Trim().ToUpperInvariant();
        var tgt = (targetStatus ?? string.Empty).Trim().ToUpperInvariant();

        if (!ValidCalibrationStatuses.Contains(cur) || !ValidCalibrationStatuses.Contains(tgt))
            return GovernanceValidationResult.Fail("ERR_INVALID_STATUS", $"Unsupported calibration status transition: '{currentStatus}' -> '{targetStatus}'.");

        if (cur == tgt)
            return GovernanceValidationResult.Fail("ERR_NO_OP_TRANSITION", $"Calibration session is already {cur}.");

        if (cur == "LOCKED")
        {
            if (tgt == "OPEN" && string.IsNullOrWhiteSpace(reason))
                return GovernanceValidationResult.Fail("ERR_REOPEN_REASON_REQUIRED", "A written justification is mandatory to reopen a LOCKED calibration session.");
            if (tgt != "OPEN")
                return GovernanceValidationResult.Fail("ERR_INVALID_TRANSITION", $"A LOCKED calibration session cannot transition directly to {tgt}.");
            return GovernanceValidationResult.Ok();
        }

        if (cur == "OPEN" && tgt is not ("UNDER_REVIEW" or "LOCKED"))
            return GovernanceValidationResult.Fail("ERR_INVALID_TRANSITION", $"Cannot transition calibration session from OPEN to {tgt}.");

        if (cur == "UNDER_REVIEW" && tgt is not ("OPEN" or "LOCKED"))
            return GovernanceValidationResult.Fail("ERR_INVALID_TRANSITION", $"Cannot transition calibration session from UNDER_REVIEW to {tgt}.");

        if (tgt == "OPEN" && string.IsNullOrWhiteSpace(reason))
            return GovernanceValidationResult.Fail("ERR_RETURN_REASON_REQUIRED", "A reason is required when returning a calibration session to OPEN.");

        if (tgt == "LOCKED")
        {
            if (hasIncompleteJustifications)
                return GovernanceValidationResult.Fail("ERR_MISSING_JUSTIFICATION", "All calibration adjustments must carry a non-empty justification before locking.");

            if (adjustmentCount == 0 && string.IsNullOrWhiteSpace(reason))
                return GovernanceValidationResult.Fail("ERR_EMPTY_SESSION_REASON_REQUIRED", "Provide a confirmation note (e.g., 'No adjustments required') when locking a session with zero adjustments.");
        }

        return GovernanceValidationResult.Ok();
    }

    public static GovernanceValidationResult ValidateCalibrationAdjustment(
        string sessionStatus,
        string subjectType,
        decimal preCalibrationScore,
        decimal adjustmentDeltaPct,
        string? justification,
        bool alreadyAdjustedInSession,
        decimal maxPostScore = DefaultMaxPostCalibrationScore)
    {
        var st = (sessionStatus ?? string.Empty).Trim().ToUpperInvariant();
        if (st == "LOCKED")
            return GovernanceValidationResult.Fail("ERR_SESSION_LOCKED", "This calibration session is LOCKED and no longer accepts adjustments.");
        if (st != "OPEN" && st != "UNDER_REVIEW")
            return GovernanceValidationResult.Fail("ERR_INVALID_TRANSITION", $"Adjustments are only permitted when session is OPEN or UNDER_REVIEW (current: {sessionStatus}).");

        if (!ValidSubjectTypes.Contains((subjectType ?? string.Empty).Trim()))
            return GovernanceValidationResult.Fail("ERR_INVALID_SUBJECT_TYPE", "Calibration subjectType must be UNIT or EMPLOYEE.");

        if (alreadyAdjustedInSession)
            return GovernanceValidationResult.Fail("ERR_DUPLICATE_ADJUSTMENT", "This subject already has a calibration adjustment recorded in the selected session.");

        if (preCalibrationScore < 0m)
            return GovernanceValidationResult.Fail("ERR_INVALID_SCORE", "Pre-calibration score cannot be negative.");

        if (Math.Abs(adjustmentDeltaPct) > MaxCalibrationDeltaPct)
            return GovernanceValidationResult.Fail("ERR_DELTA_OUT_OF_RANGE", $"Calibration adjustment delta is bounded to ±{MaxCalibrationDeltaPct:0} percentage points.");

        decimal postScore = preCalibrationScore + adjustmentDeltaPct;
        if (postScore < 0m || postScore > maxPostScore)
            return GovernanceValidationResult.Fail(
                "ERR_POST_SCORE_OUT_OF_RANGE",
                $"Post-calibration score ({postScore:0.##}%) must remain between 0% and {maxPostScore:0.##}%.");

        if (string.IsNullOrWhiteSpace(justification) || justification.Trim().Length < 5)
            return GovernanceValidationResult.Fail("ERR_JUSTIFICATION_REQUIRED", "A written justification (at least 5 characters) is required for every calibration adjustment.");

        return GovernanceValidationResult.Ok();
    }

    public static GovernanceValidationResult ValidatePeriodCloseLock(
        PeriodCloseReadinessSnapshot readiness,
        bool forceOverride,
        string? reason)
    {
        if (string.Equals(readiness.CycleStatus, "CLOSED", StringComparison.OrdinalIgnoreCase))
            return GovernanceValidationResult.Fail("ERR_CYCLE_CLOSED", "Cannot modify period lock inside a CLOSED planning cycle.");

        if (readiness.IsPeriodLocked)
            return GovernanceValidationResult.Fail("ERR_ALREADY_LOCKED", "Fiscal period is already locked.");

        if (!readiness.CanLockCleanly)
        {
            if (!forceOverride)
                return GovernanceValidationResult.Fail(
                    "ERR_PERIOD_NOT_READY",
                    "Period close blockers remain: " + string.Join("; ", readiness.Blockers) + ". Resolve blockers or provide a documented override.");

            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
                return GovernanceValidationResult.Fail(
                    "ERR_OVERRIDE_REASON_REQUIRED",
                    "A written override justification (at least 5 characters) is required to lock a period with open blockers.");
        }

        return GovernanceValidationResult.Ok();
    }

    public static GovernanceValidationResult ValidatePeriodReopen(
        string cycleStatus,
        bool isPeriodLocked,
        string? reason)
    {
        if (string.Equals(cycleStatus, "CLOSED", StringComparison.OrdinalIgnoreCase))
            return GovernanceValidationResult.Fail("ERR_CYCLE_CLOSED", "Cannot reopen a period belonging to a CLOSED planning cycle.");

        if (!isPeriodLocked)
            return GovernanceValidationResult.Fail("ERR_NOT_LOCKED", "Fiscal period is not currently locked.");

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            return GovernanceValidationResult.Fail("ERR_REOPEN_REASON_REQUIRED", "A written justification (at least 5 characters) is required to reopen a locked period.");

        return GovernanceValidationResult.Ok();
    }

    public static string ComputePayloadSha256(string payloadJson)
    {
        var bytes = Encoding.UTF8.GetBytes(payloadJson ?? string.Empty);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    public static bool VerifySnapshotPayloadHash(string payloadJson, string expectedSha256)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256)) return false;
        var actual = ComputePayloadSha256(payloadJson);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(actual),
            Encoding.ASCII.GetBytes(expectedSha256.Trim().ToLowerInvariant()));
    }
}
