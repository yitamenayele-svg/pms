using EPMS.Application.Scoring;
using Xunit;

namespace EPMS.Tests;

public class ScoringGovernanceTests
{
    [Fact]
    public void ValidateCyclePeriodAlignment_RejectsMismatchAndClosedCycle()
    {
        var cycleA = Guid.NewGuid();
        var cycleB = Guid.NewGuid();

        var mismatch = ScoringGovernanceValidator.ValidateCyclePeriodAlignment(cycleA, cycleB, "ACTIVE");
        Assert.False(mismatch.IsValid);
        Assert.Equal("ERR_CYCLE_PERIOD_MISMATCH", mismatch.ErrorCode);

        var closed = ScoringGovernanceValidator.ValidateCyclePeriodAlignment(cycleA, cycleA, "CLOSED");
        Assert.False(closed.IsValid);
        Assert.Equal("ERR_CYCLE_CLOSED", closed.ErrorCode);

        var allowedClosed = ScoringGovernanceValidator.ValidateCyclePeriodAlignment(cycleA, cycleA, "CLOSED", allowClosedCycle: true);
        Assert.True(allowedClosed.IsValid);
    }

    [Fact]
    public void ValidateFinalizationReadiness_EnforcesCompletenessGateAndWaiverReason()
    {
        var blocked = ScoringGovernanceValidator.ValidateFinalizationReadiness(
            "ACTIVE", false, false, 65m, "Below 80% gate", waiveCompleteness: false, reason: null, 78m, 3);
        Assert.False(blocked.IsValid);
        Assert.Equal("ERR_COMPLETENESS_GATE", blocked.ErrorCode);

        var waiveNoReason = ScoringGovernanceValidator.ValidateFinalizationReadiness(
            "ACTIVE", false, false, 65m, "Below 80% gate", waiveCompleteness: true, reason: "  ", 78m, 3);
        Assert.False(waiveNoReason.IsValid);
        Assert.Equal("ERR_WAIVER_REASON_REQUIRED", waiveNoReason.ErrorCode);

        var waiveOk = ScoringGovernanceValidator.ValidateFinalizationReadiness(
            "ACTIVE", false, false, 65m, "Below 80% gate", waiveCompleteness: true, reason: "Executive exception approved for Q3", 78m, 3);
        Assert.True(waiveOk.IsValid);

        var locked = ScoringGovernanceValidator.ValidateFinalizationReadiness(
            "ACTIVE", true, true, 100m, null, waiveCompleteness: false, reason: null, 90m, 4);
        Assert.False(locked.IsValid);
        Assert.Equal("ERR_PERIOD_LOCKED", locked.ErrorCode);
    }

    [Fact]
    public void ValidateRestatement_RequiresReasonAndProtectsLockedPeriods()
    {
        var shortReason = ScoringGovernanceValidator.ValidateRestatement("ACTIVE", false, "fix");
        Assert.False(shortReason.IsValid);
        Assert.Equal("ERR_RESTATEMENT_REASON_REQUIRED", shortReason.ErrorCode);

        var lockedNoOverride = ScoringGovernanceValidator.ValidateRestatement("ACTIVE", true, "Corrected audited actuals", false);
        Assert.False(lockedNoOverride.IsValid);
        Assert.Equal("ERR_PERIOD_LOCKED", lockedNoOverride.ErrorCode);

        var lockedOverride = ScoringGovernanceValidator.ValidateRestatement("ACTIVE", true, "Corrected audited actuals", true);
        Assert.True(lockedOverride.IsValid);
    }

    [Fact]
    public void ValidateCalibrationAdjustment_EnforcesBoundsDuplicatesAndJustification()
    {
        var ok = ScoringGovernanceValidator.ValidateCalibrationAdjustment(
            "OPEN", "EMPLOYEE", 82m, 5m, "Aligned with peer branch benchmarks", alreadyAdjustedInSession: false);
        Assert.True(ok.IsValid);

        var dup = ScoringGovernanceValidator.ValidateCalibrationAdjustment(
            "OPEN", "EMPLOYEE", 82m, 5m, "Second adjustment attempt", alreadyAdjustedInSession: true);
        Assert.False(dup.IsValid);
        Assert.Equal("ERR_DUPLICATE_ADJUSTMENT", dup.ErrorCode);

        var deltaTooHigh = ScoringGovernanceValidator.ValidateCalibrationAdjustment(
            "OPEN", "EMPLOYEE", 80m, 35m, "Excessive manual uplift", alreadyAdjustedInSession: false);
        Assert.False(deltaTooHigh.IsValid);
        Assert.Equal("ERR_DELTA_OUT_OF_RANGE", deltaTooHigh.ErrorCode);

        var postNegative = ScoringGovernanceValidator.ValidateCalibrationAdjustment(
            "OPEN", "UNIT", 10m, -15m, "Drops score below zero", alreadyAdjustedInSession: false);
        Assert.False(postNegative.IsValid);
        Assert.Equal("ERR_POST_SCORE_OUT_OF_RANGE", postNegative.ErrorCode);

        var locked = ScoringGovernanceValidator.ValidateCalibrationAdjustment(
            "LOCKED", "EMPLOYEE", 80m, 2m, "Late edit attempt", alreadyAdjustedInSession: false);
        Assert.False(locked.IsValid);
        Assert.Equal("ERR_SESSION_LOCKED", locked.ErrorCode);
    }

    [Fact]
    public void ValidateCalibrationSessionTransition_EnforcesWorkflowAndReasons()
    {
        var toReview = ScoringGovernanceValidator.ValidateCalibrationSessionTransition("OPEN", "UNDER_REVIEW", null, 2, false);
        Assert.True(toReview.IsValid);

        var lockIncomplete = ScoringGovernanceValidator.ValidateCalibrationSessionTransition("UNDER_REVIEW", "LOCKED", null, 2, true);
        Assert.False(lockIncomplete.IsValid);
        Assert.Equal("ERR_MISSING_JUSTIFICATION", lockIncomplete.ErrorCode);

        var lockEmptyNoReason = ScoringGovernanceValidator.ValidateCalibrationSessionTransition("UNDER_REVIEW", "LOCKED", null, 0, false);
        Assert.False(lockEmptyNoReason.IsValid);
        Assert.Equal("ERR_EMPTY_SESSION_REASON_REQUIRED", lockEmptyNoReason.ErrorCode);

        var reopenNoReason = ScoringGovernanceValidator.ValidateCalibrationSessionTransition("LOCKED", "OPEN", "", 1, false);
        Assert.False(reopenNoReason.IsValid);
        Assert.Equal("ERR_REOPEN_REASON_REQUIRED", reopenNoReason.ErrorCode);

        var reopenOk = ScoringGovernanceValidator.ValidateCalibrationSessionTransition("LOCKED", "OPEN", "Reopening for DG appeal", 1, false);
        Assert.True(reopenOk.IsValid);
    }

    [Fact]
    public void ValidatePeriodCloseAndSnapshotIntegrity_WorkCorrectly()
    {
        var readinessWithBlockers = new PeriodCloseReadinessSnapshot(
            Guid.NewGuid(), Guid.NewGuid(), "ACTIVE", false, 10, 8, 3, 2, 1, 0, 1, false,
            new[] { "3 submitted actual(s) awaiting verification", "1 calibration session(s) still OPEN" });

        var blockedLock = ScoringGovernanceValidator.ValidatePeriodCloseLock(readinessWithBlockers, false, null);
        Assert.False(blockedLock.IsValid);
        Assert.Equal("ERR_PERIOD_NOT_READY", blockedLock.ErrorCode);

        var overrideNoReason = ScoringGovernanceValidator.ValidatePeriodCloseLock(readinessWithBlockers, true, "ok");
        Assert.False(overrideNoReason.IsValid);
        Assert.Equal("ERR_OVERRIDE_REASON_REQUIRED", overrideNoReason.ErrorCode);

        var overrideOk = ScoringGovernanceValidator.ValidatePeriodCloseLock(readinessWithBlockers, true, "Board approved early period close");
        Assert.True(overrideOk.IsValid);

        const string payload = "{\"finalPct\":88.5,\"completenessPct\":100}";
        var sha = ScoringGovernanceValidator.ComputePayloadSha256(payload);
        Assert.True(ScoringGovernanceValidator.VerifySnapshotPayloadHash(payload, sha));
        Assert.False(ScoringGovernanceValidator.VerifySnapshotPayloadHash("{\"finalPct\":99.0,\"completenessPct\":100}", sha));
    }
}
