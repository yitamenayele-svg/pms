using EPMS.Domain;

namespace EPMS.Application.Scoring;

/// <summary>
/// Pure, unit-testable Phase 4 validators for actual submission, multi-level verification,
/// variance/RAG calculation, evidence policy/custody review, and operational task transitions.
/// </summary>
public static class ExecutionGovernanceValidator
{
    public static readonly IReadOnlySet<string> ValidSubjectTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ScoringCodes.SubjectUnit,
        ScoringCodes.SubjectEmployee
    };

    /// <summary>
    /// Strict Phase 4 PerformanceActual verification state machine:
    /// DRAFT/REPORTED/RETURNED -> SUBMITTED -> (UNDER_REVIEW ->) VERIFIED -> FINALIZED.
    /// RETURN, REJECT, and REOPEN always require an explicit review reason comment.
    /// Direct DRAFT/REPORTED -> VERIFIED or LOCK bypasses are blocked.
    /// </summary>
    public static (bool Ok, string NextStatus, string NextVerificationLevel, string? Error) ValidateActualTransition(
        string currentStatus,
        bool isLocked,
        string action,
        string? comment = null)
    {
        string cur = (currentStatus ?? ScoringCodes.Draft).Trim().ToUpperInvariant();
        string act = (action ?? "").Trim().ToUpperInvariant();

        if (isLocked && act != "REOPEN")
        {
            return (false, cur, "FINAL", $"This actual is locked ({cur}). Use REOPEN with a mandatory justification to unlock.");
        }

        var res = (cur, act) switch
        {
            ("DRAFT", "SUBMIT") => (true, ScoringCodes.Submitted, "SUPERVISOR", (string?)null),
            ("REPORTED", "SUBMIT") => (true, ScoringCodes.Submitted, "SUPERVISOR", null),
            ("RETURNED", "SUBMIT") => (true, ScoringCodes.Submitted, "SUPERVISOR", null),
            ("REJECTED", "SUBMIT") => (true, ScoringCodes.Submitted, "SUPERVISOR", null),
            ("SUBMITTED", "SUPERVISOR_VERIFY") => (true, "UNDER_REVIEW", "DATA_QUALITY", null),
            ("SUBMITTED", "REVIEW") => (true, "UNDER_REVIEW", "DATA_QUALITY", null),
            ("SUBMITTED", "VERIFY") => (true, ScoringCodes.Verified, "FINAL", null),
            ("UNDER_REVIEW", "VERIFY") => (true, ScoringCodes.Verified, "FINAL", null),
            ("SUBMITTED", "RETURN") => (true, ScoringCodes.Returned, "SELF", null),
            ("UNDER_REVIEW", "RETURN") => (true, ScoringCodes.Returned, "SELF", null),
            ("SUBMITTED", "REJECT") => (true, ScoringCodes.Rejected, "SELF", null),
            ("UNDER_REVIEW", "REJECT") => (true, ScoringCodes.Rejected, "SELF", null),
            ("VERIFIED", "LOCK") => (true, ScoringCodes.Finalized, "FINAL", null),
            ("VERIFIED", "REOPEN") => (true, ScoringCodes.Returned, "SELF", null),
            ("FINALIZED", "REOPEN") => (true, ScoringCodes.Returned, "SELF", null),
            _ => (false, cur, "SELF", $"Cannot perform '{act}' on an actual in status '{cur}'. Follow the workflow: REPORTED/DRAFT → SUBMITTED → UNDER_REVIEW → VERIFIED → FINALIZED.")
        };

        if (!res.Item1) return res;

        if (act is "RETURN" or "REJECT" or "REOPEN" && string.IsNullOrWhiteSpace(comment))
        {
            return (false, cur, res.Item3, $"A reason comment is required when performing '{act}' on a performance actual.");
        }

        return res;
    }

    /// <summary>
    /// Validates an actual before formal submission (period open, cycle open, value present, mandatory evidence attached).
    /// </summary>
    public static IReadOnlyList<string> ValidateActualForSubmit(
        decimal? rawActualValue,
        bool isPeriodLocked,
        bool isCycleClosed,
        string? evidenceRequiredPolicy,
        int validEvidenceCount)
    {
        var errors = new List<string>();
        if (isCycleClosed)
            errors.Add("Cannot submit actuals inside a CLOSED planning cycle.");
        if (isPeriodLocked)
            errors.Add("Cannot submit actuals in a locked fiscal period.");
        if (!rawActualValue.HasValue)
            errors.Add("A numeric Actual Value is required before submitting for verification.");
        if (string.Equals(evidenceRequiredPolicy, "MANDATORY", StringComparison.OrdinalIgnoreCase) && validEvidenceCount <= 0)
            errors.Add("Supporting evidence attachment is MANDATORY for this KPI before submission.");
        return errors;
    }

    /// <summary>
    /// Computes sign-aware target variance and RAG classification band.
    /// For LOWER_IS_BETTER KPIs, positive variance means favorable (target - actual).
    /// </summary>
    public static (decimal? Variance, string RagStatus) ComputeVarianceAndRag(
        decimal? actualValue,
        decimal? targetValue,
        decimal? achievementPct,
        string? kpiType,
        string? direction)
    {
        decimal? variance = null;
        if (actualValue.HasValue && targetValue.HasValue)
        {
            bool lowerIsBetter = string.Equals(kpiType, ScoringCodes.LowerIsBetter, StringComparison.OrdinalIgnoreCase)
                || string.Equals(direction, "DOWN", StringComparison.OrdinalIgnoreCase);
            variance = lowerIsBetter
                ? Math.Round(targetValue.Value - actualValue.Value, 4)
                : Math.Round(actualValue.Value - targetValue.Value, 4);
        }

        string rag = !achievementPct.HasValue
            ? "UNKNOWN"
            : achievementPct.Value >= 90m
                ? "GREEN"
                : achievementPct.Value >= 70m
                    ? "AMBER"
                    : "RED";

        return (variance, rag);
    }

    /// <summary>
    /// Validates evidence file upload against global limits and optional KPI-specific AllowedFileTypes.
    /// </summary>
    public static (bool Ok, string? ErrorCode, string? Error) ValidateEvidenceUpload(
        string? fileName,
        long fileSizeBytes,
        long maxBytes,
        IReadOnlyCollection<string> globalAllowedExtensions,
        string? kpiAllowedFileTypesCsv)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileSizeBytes <= 0)
            return (false, "ERR_FILE_EMPTY", "Upload a non-empty evidence file.");
        if (fileSizeBytes > maxBytes)
            return (false, "ERR_FILE_TOO_LARGE", $"File exceeds the {maxBytes / 1048576} MB upload limit.");

        string ext = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        if (globalAllowedExtensions.Count > 0 && !globalAllowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
            return (false, "ERR_FILE_TYPE", $"File type '.{ext}' is not permitted by system policy. Allowed: {string.Join(", ", globalAllowedExtensions)}.");

        if (!string.IsNullOrWhiteSpace(kpiAllowedFileTypesCsv))
        {
            var kpiAllowed = kpiAllowedFileTypesCsv
                .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.TrimStart('.').ToLowerInvariant())
                .ToList();
            if (kpiAllowed.Count > 0 && !kpiAllowed.Contains(ext, StringComparer.OrdinalIgnoreCase))
                return (false, "ERR_KPI_FILE_TYPE", $"File type '.{ext}' is not allowed for this KPI. Permitted: {string.Join(", ", kpiAllowed)}.");
        }

        return (true, null, null);
    }

    /// <summary>
    /// Validates evidence custody actions (VERIFY, REJECT, FLAG_TAMPER) with mandatory reason on REJECT/FLAG_TAMPER.
    /// </summary>
    public static (bool Ok, string NextTamperStatus, string? Error) ValidateEvidenceAction(
        string action,
        bool? hashMatched,
        string? comment)
    {
        string act = (action ?? "").Trim().ToUpperInvariant();
        return act switch
        {
            "VERIFY" => hashMatched == true
                ? (true, "VERIFIED", null)
                : (true, "HASH_MISMATCH", null),
            "REJECT" => string.IsNullOrWhiteSpace(comment)
                ? (false, "REJECTED", "A rejection reason comment is required when rejecting evidence.")
                : (true, "REJECTED", null),
            "FLAG_TAMPER" => string.IsNullOrWhiteSpace(comment)
                ? (false, "TAMPER_SUSPECTED", "A reason comment is required when flagging potential tampering.")
                : (true, "TAMPER_SUSPECTED", null),
            _ => (false, "OK", $"Unknown evidence action '{action}'. Use VERIFY, REJECT, or FLAG_TAMPER.")
        };
    }

    /// <summary>
    /// Strict OperationalTask transition validation including RETURN with mandatory reason comment.
    /// </summary>
    public static (bool Ok, string NextStatus, string? Error) ValidateTaskTransition(
        string currentStatus,
        string action,
        string? comment = null)
    {
        string cur = (currentStatus ?? ScoringCodes.Draft).Trim().ToUpperInvariant();
        string act = (action ?? "").Trim().ToUpperInvariant();

        var res = (cur, act) switch
        {
            ("DRAFT", "START") => (true, "IN_PROGRESS", (string?)null),
            ("RETURNED", "START") => (true, "IN_PROGRESS", null),
            ("SUBMITTED", "START") => (true, "IN_PROGRESS", null),
            ("DRAFT", "SUBMIT") => (true, ScoringCodes.Submitted, null),
            ("IN_PROGRESS", "SUBMIT") => (true, ScoringCodes.Submitted, null),
            ("RETURNED", "SUBMIT") => (true, ScoringCodes.Submitted, null),
            ("SUBMITTED", "VERIFY") => (true, ScoringCodes.Verified, null),
            ("SUBMITTED", "RETURN") => (true, ScoringCodes.Returned, null),
            ("VERIFIED", "COMPLETE") => (true, "COMPLETED", null),
            ("IN_PROGRESS", "COMPLETE") => (true, "COMPLETED", null),
            ("DRAFT", "CANCEL") => (true, "CANCELLED", null),
            ("IN_PROGRESS", "CANCEL") => (true, "CANCELLED", null),
            ("SUBMITTED", "CANCEL") => (true, "CANCELLED", null),
            ("RETURNED", "CANCEL") => (true, "CANCELLED", null),
            _ => (false, cur, $"Cannot perform '{act}' on a task in status '{cur}'.")
        };

        if (!res.Item1) return res;
        if (act == "RETURN" && string.IsNullOrWhiteSpace(comment))
            return (false, cur, "A reason comment is required when returning a task for revision.");

        return res;
    }
}
