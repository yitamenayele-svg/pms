using System.Text.RegularExpressions;

namespace EPMS.Application.Scoring;

/// <summary>
/// Canonical Balanced Scorecard perspective codes enforced across EPMS.
/// </summary>
public enum CanonicalBscPerspective
{
    Financial,
    Customer,
    InternalBusinessProcesses,
    LearningAndGrowth
}

/// <summary>
/// Structured outcome returned by <see cref="PerspectiveClassificationValidator"/>.
/// </summary>
public sealed record PerspectiveValidationResult(
    bool IsValid,
    string ErrorCode,
    string? Message,
    CanonicalBscPerspective? CanonicalPerspective = null,
    string? CanonicalCategory = null,
    string? CanonicalLabel = null)
{
    public static PerspectiveValidationResult Success(CanonicalBscPerspective perspective)
        => new(
            true,
            string.Empty,
            null,
            perspective,
            PerspectiveClassificationValidator.ToCanonicalCategory(perspective),
            PerspectiveClassificationValidator.ToCanonicalLabel(perspective));

    public static PerspectiveValidationResult Fail(string errorCode, string message)
        => new(false, errorCode, message);
}

/// <summary>
/// Dedicated Balanced Scorecard Perspective Classification &amp; Duplicate Prevention Validator.
/// Enforces mandatory association of every Strategic Objective, KPI, and cascading link
/// to one of the four canonical perspectives: Financial, Customer, Internal Business Processes,
/// and Learning and Growth.
/// </summary>
public static partial class PerspectiveClassificationValidator
{
    public static readonly IReadOnlyList<string> CanonicalLabels = new[]
    {
        "Financial",
        "Customer",
        "Internal Business Processes",
        "Learning and Growth"
    };

    public static CanonicalBscPerspective? TryNormalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var raw = input.Trim().ToLowerInvariant();
        return raw switch
        {
            "fin" or "f" or "financial" or "finance" or "financial stewardship" or "financial sustainability" or "bsc-fin"
                => CanonicalBscPerspective.Financial,
            "cus" or "cust" or "c" or "customer" or "customer & health impact" or "customer and health impact" or "stakeholder" or "bsc-cus"
                => CanonicalBscPerspective.Customer,
            "int" or "proc" or "process" or "internal" or "internal process" or "internal processes"
                or "internal business process" or "internal business processes" or "internal supply process" or "bsc-int"
                => CanonicalBscPerspective.InternalBusinessProcesses,
            "lrn" or "learn" or "lg" or "l&g" or "learning" or "growth" or "learning & growth"
                or "learning and growth" or "learning, digital & growth" or "learning digital and growth" or "bsc-lrn"
                => CanonicalBscPerspective.LearningAndGrowth,
            _ when raw.Contains("financ") || raw.Contains("stewardship") || raw.Contains("budget")
                => CanonicalBscPerspective.Financial,
            _ when raw.Contains("customer") || raw.Contains("health impact") || raw.Contains("stakeholder")
                => CanonicalBscPerspective.Customer,
            _ when raw.Contains("internal") || raw.Contains("process") || raw.Contains("supply") || raw.Contains("cold-chain")
                => CanonicalBscPerspective.InternalBusinessProcesses,
            _ when raw.Contains("learning") || raw.Contains("growth") || raw.Contains("talent") || raw.Contains("digital")
                => CanonicalBscPerspective.LearningAndGrowth,
            _ => null
        };
    }

    public static string ToCanonicalCategory(CanonicalBscPerspective perspective) => perspective switch
    {
        CanonicalBscPerspective.Financial => "FINANCIAL",
        CanonicalBscPerspective.Customer => "CUSTOMER",
        CanonicalBscPerspective.InternalBusinessProcesses => "PROCESS",
        CanonicalBscPerspective.LearningAndGrowth => "LEARNING",
        _ => "PROCESS"
    };

    public static string ToCanonicalLabel(CanonicalBscPerspective perspective) => perspective switch
    {
        CanonicalBscPerspective.Financial => "Financial",
        CanonicalBscPerspective.Customer => "Customer",
        CanonicalBscPerspective.InternalBusinessProcesses => "Internal Business Processes",
        CanonicalBscPerspective.LearningAndGrowth => "Learning and Growth",
        _ => "Internal Business Processes"
    };

    public static string CanonicalCategoryForCode(string? perspectiveCodeOrName)
        => TryNormalize(perspectiveCodeOrName) is { } canonical
            ? ToCanonicalCategory(canonical)
            : "PROCESS";

    public static string CanonicalLabelForCode(string? perspectiveCodeOrName)
        => TryNormalize(perspectiveCodeOrName) is { } canonical
            ? ToCanonicalLabel(canonical)
            : "Unclassified";

    public static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var cleaned = NonAlphaNumericRegex().Replace(value.Trim().ToLowerInvariant(), " ");
        return MultiSpaceRegex().Replace(cleaned, " ").Trim();
    }

    public static string NormalizeCode(string? code)
        => string.IsNullOrWhiteSpace(code) ? string.Empty : code.Trim().ToUpperInvariant().Replace(" ", string.Empty);

    public static PerspectiveValidationResult ValidateObjectivePerspective(
        Guid perspectiveId,
        Guid objectiveCycleId,
        Guid? perspectiveCycleId,
        string? perspectiveCodeOrName)
    {
        if (perspectiveId == Guid.Empty)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_REQUIRED",
                "Every Strategic Objective must be assigned to a Balanced Scorecard Perspective (Financial, Customer, Internal Business Processes, or Learning and Growth).");

        if (perspectiveCycleId is null)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_NOT_FOUND",
                "Selected Balanced Scorecard Perspective does not exist.");

        if (perspectiveCycleId.Value != objectiveCycleId)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_CYCLE_MISMATCH",
                "Selected Perspective does not belong to the chosen Planning Cycle.");

        var canonical = TryNormalize(perspectiveCodeOrName);
        if (canonical is null)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_INVALID",
                $"Perspective '{perspectiveCodeOrName}' must map to Financial, Customer, Internal Business Processes, or Learning and Growth.");

        return PerspectiveValidationResult.Success(canonical.Value);
    }

    public static PerspectiveValidationResult ValidateKpiPerspective(
        Guid? requestedPerspectiveId,
        Guid parentObjectivePerspectiveId,
        string? parentPerspectiveCodeOrName)
    {
        if (parentObjectivePerspectiveId == Guid.Empty)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_REQUIRED",
                "Parent Strategic Objective must be classified under a valid Balanced Scorecard Perspective.");

        if (requestedPerspectiveId is Guid reqId && reqId != Guid.Empty && reqId != parentObjectivePerspectiveId)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_MISMATCH",
                "KPI perspective must match its parent Strategic Objective's Balanced Scorecard perspective.");

        var canonical = TryNormalize(parentPerspectiveCodeOrName);
        if (canonical is null)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_INVALID",
                $"Parent perspective '{parentPerspectiveCodeOrName}' must map to Financial, Customer, Internal Business Processes, or Learning and Growth.");

        return PerspectiveValidationResult.Success(canonical.Value);
    }

    public static PerspectiveValidationResult ValidateCascadePerspective(
        Guid parentObjectivePerspectiveId,
        Guid childObjectivePerspectiveId,
        Guid? parentKpiPerspectiveId = null,
        string? parentPerspectiveCodeOrName = null)
    {
        if (parentObjectivePerspectiveId == Guid.Empty || childObjectivePerspectiveId == Guid.Empty)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_REQUIRED",
                "Both Parent and Child Objectives must be assigned to a Balanced Scorecard Perspective before cascading.");

        if (parentObjectivePerspectiveId != childObjectivePerspectiveId)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_MISMATCH",
                "Cascading link rejected: Parent and Child Objectives must belong to the same Balanced Scorecard Perspective.");

        if (parentKpiPerspectiveId is Guid pkp && pkp != Guid.Empty && pkp != parentObjectivePerspectiveId)
            return PerspectiveValidationResult.Fail(
                "ERR_PERSPECTIVE_MISMATCH",
                "Parent KPI does not belong to the same Balanced Scorecard Perspective as the linked Objective.");

        var canonical = TryNormalize(parentPerspectiveCodeOrName) ?? CanonicalBscPerspective.InternalBusinessProcesses;
        return PerspectiveValidationResult.Success(canonical);
    }

    public static bool IsExactDuplicate(string? candidateCode, string? candidateTitle, string? existingCode, string? existingTitle)
    {
        var nc = NormalizeCode(candidateCode);
        var ec = NormalizeCode(existingCode);
        if (nc.Length >= 3 && ec.Length >= 3 && string.Equals(nc, ec, StringComparison.OrdinalIgnoreCase))
            return true;

        var nt = NormalizeText(candidateTitle);
        var et = NormalizeText(existingTitle);
        return nt.Length > 0 && et.Length > 0 && string.Equals(nt, et, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("[^a-z0-9\\s]")]
    private static partial Regex NonAlphaNumericRegex();

    [GeneratedRegex("\\s+")]
    private static partial Regex MultiSpaceRegex();
}
