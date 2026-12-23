using EPMS.Application.Scoring;
using EPMS.Domain;
using Xunit;

namespace EPMS.Tests;

public sealed class ExecutionGovernanceTests
{
    [Fact]
    public void ActualTransition_FollowsStrictWorkflowAndLocks()
    {
        Assert.Equal(ScoringCodes.Submitted, ExecutionGovernanceValidator.ValidateActualTransition("REPORTED", false, "SUBMIT").NextStatus);
        Assert.Equal(ScoringCodes.Submitted, ExecutionGovernanceValidator.ValidateActualTransition("DRAFT", false, "SUBMIT").NextStatus);
        Assert.Equal("UNDER_REVIEW", ExecutionGovernanceValidator.ValidateActualTransition("SUBMITTED", false, "SUPERVISOR_VERIFY").NextStatus);
        Assert.Equal(ScoringCodes.Verified, ExecutionGovernanceValidator.ValidateActualTransition("UNDER_REVIEW", false, "VERIFY").NextStatus);
        Assert.Equal(ScoringCodes.Finalized, ExecutionGovernanceValidator.ValidateActualTransition("VERIFIED", false, "LOCK").NextStatus);

        // Illegal direct jumps
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("DRAFT", false, "VERIFY").Ok);
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("REPORTED", false, "VERIFY").Ok);
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("DRAFT", false, "LOCK").Ok);
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("SUBMITTED", false, "LOCK").Ok);

        // Locked records allow only justified REOPEN
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("FINALIZED", true, "SUBMIT").Ok);
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("FINALIZED", true, "REOPEN", "").Ok);
        var reopen = ExecutionGovernanceValidator.ValidateActualTransition("FINALIZED", true, "REOPEN", "Audited restatement approved");
        Assert.True(reopen.Ok);
        Assert.Equal(ScoringCodes.Returned, reopen.NextStatus);
    }

    [Fact]
    public void ActualTransition_ReturnAndRejectRequireComment()
    {
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("SUBMITTED", false, "RETURN", "").Ok);
        Assert.False(ExecutionGovernanceValidator.ValidateActualTransition("UNDER_REVIEW", false, "REJECT", "   ").Ok);
        Assert.True(ExecutionGovernanceValidator.ValidateActualTransition("SUBMITTED", false, "RETURN", "Missing annex 2").Ok);
        Assert.True(ExecutionGovernanceValidator.ValidateActualTransition("UNDER_REVIEW", false, "REJECT", "Duplicate submission").Ok);
    }

    [Fact]
    public void ValidateActualForSubmit_EnforcesLocksValueAndMandatoryEvidence()
    {
        var errs = ExecutionGovernanceValidator.ValidateActualForSubmit(null, true, true, "MANDATORY", 0);
        Assert.Equal(4, errs.Count);
        Assert.Contains(errs, e => e.Contains("CLOSED"));
        Assert.Contains(errs, e => e.Contains("locked"));
        Assert.Contains(errs, e => e.Contains("numeric Actual Value"));
        Assert.Contains(errs, e => e.Contains("MANDATORY"));

        var ok = ExecutionGovernanceValidator.ValidateActualForSubmit(85m, false, false, "MANDATORY", 1);
        Assert.Empty(ok);
    }

    [Fact]
    public void ComputeVarianceAndRag_RespectsDirectionAndThresholds()
    {
        var upGreen = ExecutionGovernanceValidator.ComputeVarianceAndRag(95m, 100m, 95m, ScoringCodes.HigherIsBetter, "UP");
        Assert.Equal(-5m, upGreen.Variance);
        Assert.Equal("GREEN", upGreen.RagStatus);

        // For LOWER_IS_BETTER, actual 20 vs target 30 => favorable variance +10
        var downAmber = ExecutionGovernanceValidator.ComputeVarianceAndRag(20m, 30m, 80m, ScoringCodes.LowerIsBetter, "DOWN");
        Assert.Equal(10m, downAmber.Variance);
        Assert.Equal("AMBER", downAmber.RagStatus);

        var red = ExecutionGovernanceValidator.ComputeVarianceAndRag(50m, 100m, 50m, ScoringCodes.HigherIsBetter, "UP");
        Assert.Equal("RED", red.RagStatus);
    }

    [Fact]
    public void ValidateEvidenceUploadAndAction_EnforcesPoliciesAndReasons()
    {
        var globalAllowed = new[] { "pdf", "xlsx", "png" };
        Assert.Equal("ERR_FILE_EMPTY", ExecutionGovernanceValidator.ValidateEvidenceUpload("a.pdf", 0, 10_000_000, globalAllowed, null).ErrorCode);
        Assert.Equal("ERR_FILE_TOO_LARGE", ExecutionGovernanceValidator.ValidateEvidenceUpload("a.pdf", 20_000_000, 10_000_000, globalAllowed, null).ErrorCode);
        Assert.Equal("ERR_FILE_TYPE", ExecutionGovernanceValidator.ValidateEvidenceUpload("script.exe", 500, 10_000_000, globalAllowed, null).ErrorCode);
        Assert.Equal("ERR_KPI_FILE_TYPE", ExecutionGovernanceValidator.ValidateEvidenceUpload("photo.png", 500, 10_000_000, globalAllowed, "pdf,xlsx").ErrorCode);
        Assert.True(ExecutionGovernanceValidator.ValidateEvidenceUpload("report.pdf", 1024, 10_000_000, globalAllowed, "pdf,xlsx").Ok);

        Assert.Equal("VERIFIED", ExecutionGovernanceValidator.ValidateEvidenceAction("VERIFY", true, null).NextTamperStatus);
        Assert.Equal("HASH_MISMATCH", ExecutionGovernanceValidator.ValidateEvidenceAction("VERIFY", false, null).NextTamperStatus);
        Assert.False(ExecutionGovernanceValidator.ValidateEvidenceAction("REJECT", null, "").Ok);
        Assert.False(ExecutionGovernanceValidator.ValidateEvidenceAction("FLAG_TAMPER", null, " ").Ok);
        Assert.True(ExecutionGovernanceValidator.ValidateEvidenceAction("REJECT", null, "Illegible scan").Ok);
        Assert.True(ExecutionGovernanceValidator.ValidateEvidenceAction("FLAG_TAMPER", null, "PDF metadata altered").Ok);
    }

    [Fact]
    public void ValidateTaskTransition_EnforcesReturnReasonAndResubmission()
    {
        Assert.Equal("IN_PROGRESS", ExecutionGovernanceValidator.ValidateTaskTransition("DRAFT", "START").NextStatus);
        Assert.Equal(ScoringCodes.Submitted, ExecutionGovernanceValidator.ValidateTaskTransition("IN_PROGRESS", "SUBMIT").NextStatus);
        Assert.False(ExecutionGovernanceValidator.ValidateTaskTransition("SUBMITTED", "RETURN", "").Ok);
        var ret = ExecutionGovernanceValidator.ValidateTaskTransition("SUBMITTED", "RETURN", "Attach signed minutes");
        Assert.True(ret.Ok);
        Assert.Equal(ScoringCodes.Returned, ret.NextStatus);
        Assert.Equal(ScoringCodes.Submitted, ExecutionGovernanceValidator.ValidateTaskTransition("RETURNED", "SUBMIT").NextStatus);
        Assert.Equal(ScoringCodes.Verified, ExecutionGovernanceValidator.ValidateTaskTransition("SUBMITTED", "VERIFY").NextStatus);
        Assert.Equal("COMPLETED", ExecutionGovernanceValidator.ValidateTaskTransition("VERIFIED", "COMPLETE").NextStatus);
    }
}
