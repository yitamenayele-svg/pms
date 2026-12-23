namespace EPMS.Application.Security;

/// <summary>
/// Pure, unit-testable Phase 1 validators for configurable 7-tier organizational setup,
/// circular hierarchy/reporting/position prevention, assignment history/acting rules,
/// performance cycle configuration, and setup readiness evaluation.
/// </summary>
public static class OrgHierarchyValidator
{
    public sealed record TierDefinition(
        string TierCode,
        string DisplayName,
        byte DefaultRank,
        string SuggestedRole,
        bool IsManagerialDefault,
        string Description);

    /// <summary>
    /// Configurable reference catalog for the 7-tier PMS hierarchy.
    /// Individual branches or directorates may omit intermediate tiers without breaking validation.
    /// </summary>
    public static readonly IReadOnlyList<TierDefinition> StandardTiers = new[]
    {
        new TierDefinition("COMPANY", "Company / Enterprise", 1, "DirectorGeneral", true, "Root organization owning the enterprise strategic plan."),
        new TierDefinition("DG_OFFICE", "Director General (DG) Office", 2, "DirectorGeneral", true, "Executive leadership translating company strategy across sectors."),
        new TierDefinition("DDG_SECTOR", "Deputy Director General (DDG) / Sector", 3, "DeputyDG", true, "Sector/cluster executive overseeing regional branches and HQ directorates."),
        new TierDefinition("BRANCH", "Regional Branch / Hub", 4, "BranchManager", true, "Multi-branch operational hub reporting to a DDG or DG."),
        new TierDefinition("DIRECTORATE", "HQ Directorate / Division", 4, "Director", true, "Headquarters functional directorate reporting to a DDG or DG."),
        new TierDefinition("DEPARTMENT", "Department / Section", 5, "DepartmentHead", true, "Mid-tier unit inside a branch or directorate."),
        new TierDefinition("TEAM", "Team / Operational Unit", 6, "TeamLeader", true, "Frontline team coordinating individual employee delivery."),
        new TierDefinition("INDIVIDUAL", "Individual Employee", 7, "Employee", false, "Individual contributor executing assigned KPIs and tasks.")
    };

    private static readonly HashSet<string> ValidTierCodes = new(
        StandardTiers.Select(t => t.TierCode),
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> ValidAssignmentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PRIMARY", "SECONDARY", "ACTING", "TEMPORARY"
    };

    private static readonly HashSet<string> ValidEmploymentStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "ACTIVE", "ON_LEAVE", "SUSPENDED", "TRANSFERRED", "TERMINATED", "INACTIVE"
    };

    private static readonly HashSet<string> ValidBranchTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "HQ", "REGIONAL", "SATELLITE"
    };

    private static readonly HashSet<string> ValidCalendarTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "GC", "ET"
    };

    public static bool IsValidTierCode(string? tierCode)
        => !string.IsNullOrWhiteSpace(tierCode) && ValidTierCodes.Contains(tierCode.Trim());

    public static byte DefaultRankForTier(string? tierCode)
        => StandardTiers.FirstOrDefault(t => string.Equals(t.TierCode, tierCode?.Trim(), StringComparison.OrdinalIgnoreCase))?.DefaultRank ?? (byte)5;

    public static bool IsValidAssignmentType(string? assignmentType)
        => !string.IsNullOrWhiteSpace(assignmentType) && ValidAssignmentTypes.Contains(assignmentType.Trim());

    public static bool IsValidEmploymentStatus(string? status)
        => !string.IsNullOrWhiteSpace(status) && ValidEmploymentStatuses.Contains(status.Trim());

    public static bool IsValidBranchType(string? branchType)
        => string.IsNullOrWhiteSpace(branchType) || ValidBranchTypes.Contains(branchType.Trim());

    public static bool IsValidCalendarType(string? calendarType)
        => !string.IsNullOrWhiteSpace(calendarType) && ValidCalendarTypes.Contains(calendarType.Trim());

    /// <summary>Generic directed-graph cycle check: returns true if linking child -> parent introduces a loop.</summary>
    public static bool WouldCreateParentCycle(IEnumerable<(Guid NodeId, Guid? ParentId)> edges, Guid nodeId, Guid? newParentId)
    {
        if (newParentId is not Guid parentId || parentId == Guid.Empty) return false;
        if (nodeId != Guid.Empty && nodeId == parentId) return true;

        var parentMap = new Dictionary<Guid, Guid>();
        foreach (var (n, p) in edges)
        {
            if (n != Guid.Empty && p is Guid pid && pid != Guid.Empty)
                parentMap[n] = pid;
        }

        var visited = new HashSet<Guid>();
        if (nodeId != Guid.Empty) visited.Add(nodeId);

        var current = parentId;
        int guard = 0;
        while (guard++ < 512)
        {
            if (!visited.Add(current)) return true;
            if (!parentMap.TryGetValue(current, out var next)) return false;
            current = next;
        }
        return true; // treat abnormally deep/looped graph as cyclic
    }

    public static bool WouldCreateUnitCycle(IEnumerable<(Guid UnitId, Guid? ParentUnitId)> units, Guid unitId, Guid? newParentUnitId)
        => WouldCreateParentCycle(units, unitId, newParentUnitId);

    public static bool WouldCreateSupervisorCycle(IEnumerable<(Guid EmployeeId, Guid? SupervisorId)> reporting, Guid employeeId, Guid? newSupervisorId)
        => WouldCreateParentCycle(reporting, employeeId, newSupervisorId);

    public static bool WouldCreatePositionCycle(IEnumerable<(Guid PositionId, Guid? ReportsToPositionId)> positions, Guid positionId, Guid? newReportsToPositionId)
        => WouldCreateParentCycle(positions, positionId, newReportsToPositionId);

    /// <summary>Detects all existing nodes that belong to a cycle in a parent-pointer graph.</summary>
    public static List<Guid> FindCycles(IEnumerable<(Guid NodeId, Guid? ParentId)> edges)
    {
        var parentMap = new Dictionary<Guid, Guid>();
        foreach (var (n, p) in edges)
        {
            if (n != Guid.Empty && p is Guid pid && pid != Guid.Empty)
                parentMap[n] = pid;
        }

        var cyclicNodes = new HashSet<Guid>();
        foreach (var start in parentMap.Keys)
        {
            var path = new List<Guid>();
            var indexByNode = new Dictionary<Guid, int>();
            Guid cur = start;
            while (true)
            {
                if (indexByNode.TryGetValue(cur, out int cycleStart))
                {
                    for (int i = cycleStart; i < path.Count; i++) cyclicNodes.Add(path[i]);
                    break;
                }
                indexByNode[cur] = path.Count;
                path.Add(cur);
                if (!parentMap.TryGetValue(cur, out var next)) break;
                cur = next;
            }
        }
        return cyclicNodes.OrderBy(x => x).ToList();
    }

    public static List<string> ValidateAssignment(string assignmentType, DateTime effectiveFrom, DateTime? effectiveTo, decimal allocationPct, Guid employeeId, Guid unitId, Guid? supervisorId)
    {
        var errors = new List<string>();
        if (employeeId == Guid.Empty) errors.Add("EmployeeId is required.");
        if (unitId == Guid.Empty) errors.Add("UnitId is required.");
        if (!IsValidAssignmentType(assignmentType))
            errors.Add($"Unsupported AssignmentType '{assignmentType}'. Use PRIMARY, SECONDARY, ACTING, or TEMPORARY.");
        if (supervisorId is Guid sup && sup == employeeId)
            errors.Add("ERR_SELF_SUPERVISOR: An employee cannot be their own supervisor.");
        if (allocationPct <= 0m || allocationPct > 100m)
            errors.Add("AllocationPct must be between 0.01 and 100.");
        if (effectiveTo.HasValue && effectiveTo.Value.Date < effectiveFrom.Date)
            errors.Add("EffectiveTo must be on or after EffectiveFrom.");
        var normType = (assignmentType ?? "").Trim().ToUpperInvariant();
        if ((normType == "ACTING" || normType == "TEMPORARY") && !effectiveTo.HasValue)
            errors.Add($"{normType} assignments require an EffectiveTo end date.");
        return errors;
    }

    public static string NormalizeHierarchyPath(string? parentPath, string unitCode)
    {
        var cleanCode = (unitCode ?? "").Trim().ToUpperInvariant().Replace("/", "").Replace(".", "");
        if (string.IsNullOrWhiteSpace(parentPath)) return cleanCode + "/";
        var normalizedParent = parentPath.Trim();
        if (!normalizedParent.EndsWith("/")) normalizedParent += "/";
        return normalizedParent + cleanCode + "/";
    }

    public static List<string> ValidateCycleConfiguration(
        string? fiscalYearLabel,
        DateTimeOffset startDateUtc,
        DateTimeOffset endDateUtc,
        string? calendarType,
        decimal capPolicyDefaultPct,
        decimal pipTriggerThresholdPct,
        decimal advisoryWarningThresholdPct,
        decimal finalizationCompletenessGatePct,
        decimal weightTolerancePct)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(fiscalYearLabel)) errors.Add("FiscalYearLabel is required.");
        if (endDateUtc <= startDateUtc) errors.Add("EndDateUtc must be strictly after StartDateUtc.");
        if ((endDateUtc - startDateUtc).TotalDays < 28) errors.Add("A performance cycle must span at least 28 days.");
        if (!IsValidCalendarType(calendarType ?? "GC")) errors.Add($"Unsupported CalendarType '{calendarType}'. Use GC or ET.");
        if (capPolicyDefaultPct < 100m || capPolicyDefaultPct > 300m) errors.Add("CapPolicyDefaultPct must be between 100 and 300.");
        if (pipTriggerThresholdPct < 0m || pipTriggerThresholdPct > 100m) errors.Add("PipTriggerThresholdPct must be between 0 and 100.");
        if (advisoryWarningThresholdPct < 0m || advisoryWarningThresholdPct > 100m) errors.Add("AdvisoryWarningThresholdPct must be between 0 and 100.");
        if (advisoryWarningThresholdPct < pipTriggerThresholdPct)
            errors.Add("AdvisoryWarningThresholdPct must be >= PipTriggerThresholdPct.");
        if (finalizationCompletenessGatePct <= 0m || finalizationCompletenessGatePct > 100m)
            errors.Add("FinalizationCompletenessGatePct must be between 0.01 and 100.");
        if (weightTolerancePct < 0m || weightTolerancePct > 5m)
            errors.Add("WeightTolerancePct must be between 0 and 5.");
        return errors;
    }

    public sealed record SetupReadinessInput(
        bool HasCompanyProfile,
        int BranchCount,
        int ActiveUnitCount,
        int PositionCount,
        int ActiveEmployeeCount,
        int EmployeesWithPrimaryAssignment,
        int UnitCycleCount,
        int SupervisorCycleCount,
        int PositionCycleCount,
        bool HasActiveOrReadyCycle);

    public sealed record SetupReadinessStep(int Step, string Key, string Title, bool IsComplete, string Detail);

    public sealed record SetupReadinessSummary(
        bool IsReadyForPlanning,
        int CompletedSteps,
        int TotalSteps,
        int ReadinessPct,
        IReadOnlyList<SetupReadinessStep> Steps,
        IReadOnlyList<string> Blockers);

    public static SetupReadinessSummary EvaluateSetupReadiness(SetupReadinessInput input)
    {
        var steps = new List<SetupReadinessStep>
        {
            new(1, "company", "Company & Fiscal Setup", input.HasCompanyProfile,
                input.HasCompanyProfile ? "Company profile and fiscal defaults configured." : "Configure the legal entity/company profile, calendar, and HQ root unit."),
            new(2, "branches", "Headquarters & Branches", input.BranchCount > 0,
                input.BranchCount > 0 ? $"{input.BranchCount} branch record(s) configured." : "Create at least one branch (HQ and/or regional branch)."),
            new(3, "units", "Directorates, Departments & Teams", input.ActiveUnitCount >= 2 && input.UnitCycleCount == 0,
                input.UnitCycleCount > 0 ? $"{input.UnitCycleCount} circular org unit link(s) detected." : $"{input.ActiveUnitCount} active organizational unit(s) configured."),
            new(4, "positions", "Positions & Reporting Tiers", input.PositionCount > 0 && input.PositionCycleCount == 0,
                input.PositionCycleCount > 0 ? $"{input.PositionCycleCount} circular position reporting link(s) detected." : $"{input.PositionCount} job position(s) configured."),
            new(5, "employees", "Employees & Reporting Lines", input.ActiveEmployeeCount > 0 && input.EmployeesWithPrimaryAssignment == input.ActiveEmployeeCount && input.SupervisorCycleCount == 0,
                input.SupervisorCycleCount > 0
                    ? $"{input.SupervisorCycleCount} circular supervisor relationship(s) detected."
                    : input.ActiveEmployeeCount == 0
                        ? "Register at least one active employee."
                        : $"{input.EmployeesWithPrimaryAssignment}/{input.ActiveEmployeeCount} active employee(s) hold an active PRIMARY assignment.")
        };

        var blockers = steps.Where(s => !s.IsComplete).Select(s => $"Step {s.Step} ({s.Title}): {s.Detail}").ToList();
        int completed = steps.Count(s => s.IsComplete);
        int pct = (int)Math.Round(completed * 100m / steps.Count);
        return new SetupReadinessSummary(completed == steps.Count, completed, steps.Count, pct, steps, blockers);
    }
}
