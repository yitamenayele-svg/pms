using EPMS.Domain;

namespace EPMS.Application.Scoring;

public sealed class PlanCloneRequest
{
    public Guid SourceCycleId { get; set; }
    public string NewPlanLabel { get; set; } = string.Empty;
    public string? PlanCode { get; set; }
    public string PlanType { get; set; } = "SUBORDINATE_CHILD"; // FULL | SELECTIVE | SUBORDINATE_CHILD | ANNUAL_PLAN
    public string CloneMode { get; set; } = "SELECTIVE"; // FULL | SELECTIVE | SUBORDINATE_CHILD
    public Guid? ParentCycleId { get; set; }
    public Guid? TargetOwnerUnitId { get; set; }
    public Guid? TargetOwnerEmployeeId { get; set; }
    public DateTimeOffset? StartDateUtc { get; set; }
    public DateTimeOffset? EndDateUtc { get; set; }
    public string? Description { get; set; }
    public List<Guid> PerspectiveIds { get; set; } = new();
    public List<Guid> ObjectiveIds { get; set; } = new();
    public List<Guid> KpiIds { get; set; } = new();
    public bool CopyCascadingLinks { get; set; } = true;
    public bool CopyThemes { get; set; } = true;
    public bool PreserveWeights { get; set; } = true;
    public decimal TargetAdjustmentPct { get; set; }
    public Dictionary<Guid, decimal>? TargetOverrides { get; set; }
    public bool ResetApprovalsToDraft { get; set; } = true;
}

public sealed class PlanCloneSummary
{
    public Guid CloneId { get; set; }
    public Guid SourceCycleId { get; set; }
    public Guid TargetCycleId { get; set; }
    public Guid? ParentCycleId { get; set; }
    public string FiscalYearLabel { get; set; } = string.Empty;
    public string PlanType { get; set; } = string.Empty;
    public string CloneMode { get; set; } = string.Empty;
    public int PeriodsCloned { get; set; }
    public int ThemesCloned { get; set; }
    public int PerspectivesCloned { get; set; }
    public int ObjectivesCloned { get; set; }
    public int KpisCloned { get; set; }
    public int FormulasCloned { get; set; }
    public int MilestonesCloned { get; set; }
    public int LinksCloned { get; set; }
}

public static class PlanningValidators
{
    public static readonly IReadOnlySet<string> ValidPlanTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "STRATEGIC_PLAN", "ANNUAL_PLAN", "SUBORDINATE_CHILD", "DEPARTMENT_PLAN", "UNIT_PLAN"
    };

    public static readonly IReadOnlySet<string> ValidCloneModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "FULL", "SELECTIVE", "SUBORDINATE_CHILD"
    };

    public static List<string> ValidateCloneRequest(PlanCloneRequest req)
    {
        var errors = new List<string>();
        if (req.SourceCycleId == Guid.Empty) errors.Add("SourceCycleId is required.");
        if (string.IsNullOrWhiteSpace(req.NewPlanLabel)) errors.Add("NewPlanLabel is required.");
        if (!ValidPlanTypes.Contains(req.PlanType)) errors.Add($"Unsupported PlanType '{req.PlanType}'.");
        if (!ValidCloneModes.Contains(req.CloneMode)) errors.Add($"Unsupported CloneMode '{req.CloneMode}'.");
        if (req.TargetAdjustmentPct is < -99m or > 500m) errors.Add("TargetAdjustmentPct must be between -99% and +500%.");
        if (req.StartDateUtc.HasValue && req.EndDateUtc.HasValue && req.EndDateUtc <= req.StartDateUtc)
            errors.Add("EndDateUtc must be after StartDateUtc.");
        if (string.Equals(req.CloneMode, "SELECTIVE", StringComparison.OrdinalIgnoreCase)
            && req.PerspectiveIds.Count == 0 && req.ObjectiveIds.Count == 0 && req.KpiIds.Count == 0)
        {
            errors.Add("Selective clone requires at least one Perspective, Strategic Objective, or KPI selection.");
        }
        return errors;
    }

    public static (bool Ok, string NextStatus, string? Error) ValidateCycleTransition(string currentStatus, string action)
    {
        string cur = (currentStatus ?? "DRAFT").ToUpperInvariant();
        string act = (action ?? "").ToUpperInvariant();
        return (cur, act) switch
        {
            ("DRAFT", "SUBMIT") => (true, "SUBMITTED", null),
            ("RETURNED", "SUBMIT") => (true, "SUBMITTED", null),
            ("SUBMITTED", "APPROVE") => (true, "APPROVED", null),
            ("DRAFT", "APPROVE") => (true, "APPROVED", null),
            ("SUBMITTED", "RETURN") => (true, "RETURNED", null),
            ("APPROVED", "ACTIVATE") => (true, "ACTIVE", null),
            ("DRAFT", "ACTIVATE") => (true, "ACTIVE", null),
            ("ACTIVE", "CLOSE") => (true, "CLOSED", null),
            ("CLOSED", "REOPEN") => (true, "ACTIVE", null),
            _ => (false, cur, $"Cannot perform '{act}' on a plan in status '{cur}'.")
        };
    }

    public static string RiskSeverityBand(int likelihood, int impact)
    {
        int score = Math.Clamp(likelihood, 1, 5) * Math.Clamp(impact, 1, 5);
        return score switch
        {
            >= 15 => "CRITICAL",
            >= 10 => "HIGH",
            >= 5 => "MODERATE",
            _ => "LOW"
        };
    }
}
