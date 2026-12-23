using EPMS.Domain;

namespace EPMS.Application.Scoring;

/// <summary>
/// Pure, unit-testable Phase 3 cascading governance validator, reconciliation engine,
/// and multi-branch coverage evaluator. Keeps all rules deterministic and free of EF/IO.
/// </summary>
public static class CascadeGovernanceValidator
{
    public static readonly IReadOnlySet<string> ValidCascadeModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ScoringCodes.CascadeAllocatedVolume,
        ScoringCodes.CascadeScoreContribution,
        ScoringCodes.CascadeSharedJoint
    };

    public sealed record AllocationRowInput(
        Guid ChildObjectiveId,
        Guid? ChildKpiId,
        decimal ContributionWeightPct,
        decimal? AllocatedTargetValue,
        decimal? AllocationSharePct);

    public sealed record LinkSnapshot(
        Guid LinkId,
        Guid CycleId,
        Guid ParentObjectiveId,
        Guid ChildObjectiveId,
        Guid? ParentKpiId,
        Guid? ChildKpiId,
        string CascadeMode,
        decimal ContributionWeightPct,
        decimal? AllocatedTargetValue,
        decimal? AllocationSharePct,
        string ApprovalStatus);

    public sealed record ReconciliationGroupResult(
        Guid ParentObjectiveId,
        Guid? ParentKpiId,
        string GroupLevel,
        string CascadeMode,
        decimal? ParentAnnualTargetValue,
        int CommittedChildrenCount,
        int DraftChildrenCount,
        int RejectedChildrenCount,
        decimal CommittedShareSumPct,
        decimal ShareVariancePct,
        decimal CommittedTargetSum,
        decimal? TargetVariance,
        decimal CommittedWeightSumPct,
        bool ShareReconciled,
        bool TargetReconciled,
        string Status);

    public sealed record ObjectiveCoverageGap(
        Guid ObjectiveId,
        string ObjectiveCode,
        string Title,
        Guid OwnerUnitId,
        string OwnerUnitName,
        bool MissingKpi,
        bool MissingDownstreamLink);

    public sealed record UnitCoverageGap(
        Guid UnitId,
        string UnitCode,
        string UnitName,
        string LevelCode,
        int AssignedObjectivesCount,
        int IncomingCascadeLinksCount,
        bool IsCovered);

    public sealed record CoverageReportResult(
        int TotalObjectives,
        int TotalKpis,
        int TotalUnits,
        int CoveredUnitsCount,
        int UncoveredUnitsCount,
        int ObjectivesWithoutKpiCount,
        int ObjectivesWithoutDownstreamLinkCount,
        int TotalLinksCount,
        int DraftLinksCount,
        int CommittedLinksCount,
        int ApprovedLinksCount,
        decimal UnitCoveragePct,
        IReadOnlyList<ObjectiveCoverageGap> ObjectiveGaps,
        IReadOnlyList<UnitCoverageGap> UnitGaps);

    /// <summary>
    /// Strict Phase 3 cascading link lifecycle:
    /// DRAFT -> SUBMITTED -> UNDER_REVIEW -> APPROVED | RETURNED | REJECTED.
    /// RETURNED may be edited and resubmitted. Direct DRAFT -> APPROVE/REVIEW jumps are blocked.
    /// </summary>
    public static (bool Ok, string NextStatus, string? Error) ValidateLinkTransition(string currentStatus, string action, string? comment = null)
    {
        string cur = (currentStatus ?? "DRAFT").Trim().ToUpperInvariant();
        string act = (action ?? "").Trim().ToUpperInvariant();

        var result = (cur, act) switch
        {
            ("DRAFT", "SUBMIT") => (true, "SUBMITTED", (string?)null),
            ("RETURNED", "SUBMIT") => (true, "SUBMITTED", null),
            ("SUBMITTED", "REVIEW") => (true, "UNDER_REVIEW", null),
            ("SUBMITTED", "APPROVE") => (true, "APPROVED", null),
            ("UNDER_REVIEW", "APPROVE") => (true, "APPROVED", null),
            ("SUBMITTED", "RETURN") => (true, "RETURNED", null),
            ("UNDER_REVIEW", "RETURN") => (true, "RETURNED", null),
            ("SUBMITTED", "REJECT") => (true, "REJECTED", null),
            ("UNDER_REVIEW", "REJECT") => (true, "REJECTED", null),
            _ => (false, cur, $"Cannot perform '{act}' on a cascading link in status '{cur}'. Follow the workflow: DRAFT → SUBMITTED → UNDER_REVIEW → APPROVED.")
        };

        if (!result.Item1) return result;

        if ((act == "RETURN" || act == "REJECT") && string.IsNullOrWhiteSpace(comment))
        {
            return (false, cur, $"A review reason comment is required when performing '{act}' on a cascading link.");
        }

        return result;
    }

    /// <summary>
    /// Validates a single link before formal SUBMIT (never enforced on Save as Draft).
    /// </summary>
    public static IReadOnlyList<string> ValidateLinkForSubmit(
        Guid parentObjectiveId,
        Guid childObjectiveId,
        Guid? perspectiveId,
        string? cascadeMode,
        decimal contributionWeightPct,
        decimal? allocatedTargetValue,
        decimal? allocationSharePct)
    {
        var errors = new List<string>();
        if (parentObjectiveId == Guid.Empty)
            errors.Add("Parent Objective is required.");
        if (childObjectiveId == Guid.Empty)
            errors.Add("Child Objective is required.");
        if (parentObjectiveId != Guid.Empty && parentObjectiveId == childObjectiveId)
            errors.Add("Parent and Child objectives must differ.");
        if (perspectiveId is null || perspectiveId == Guid.Empty)
            errors.Add("BSC Perspective is required.");
        if (string.IsNullOrWhiteSpace(cascadeMode) || !ValidCascadeModes.Contains(cascadeMode))
            errors.Add($"Unsupported cascade mode '{cascadeMode}'. Use ALLOCATED_VOLUME, SCORE_CONTRIBUTION, or SHARED_JOINT.");
        if (contributionWeightPct <= 0m || contributionWeightPct > 100m)
            errors.Add("Contribution Weight % must be greater than 0 and at most 100.");
        if (allocationSharePct.HasValue && (allocationSharePct.Value < 0m || allocationSharePct.Value > 100m))
            errors.Add("Allocation Share % must be between 0 and 100.");
        if (string.Equals(cascadeMode, ScoringCodes.CascadeAllocatedVolume, StringComparison.OrdinalIgnoreCase)
            && (!allocatedTargetValue.HasValue || allocatedTargetValue.Value <= 0m))
        {
            errors.Add("Allocated Target Value (> 0) is required for ALLOCATED_VOLUME mode.");
        }
        if (allocatedTargetValue.HasValue && allocatedTargetValue.Value < 0m)
            errors.Add("Allocated Target Value cannot be negative.");

        return errors;
    }

    /// <summary>
    /// Validates a batch allocation request across multiple child objectives/branches:
    /// checks valid mode, non-negative bounds, no duplicate/self-links, cycle safety,
    /// allocation share bounds (<= 100% when specified), and ALLOCATED_VOLUME target reconciliation.
    /// </summary>
    public static IReadOnlyList<string> ValidateBatchAllocation(
        Guid parentObjectiveId,
        string cascadeMode,
        decimal? parentAnnualTargetValue,
        IReadOnlyList<AllocationRowInput> children,
        IReadOnlyList<(Guid Parent, Guid Child)> existingCycleEdges,
        decimal tolerancePct = 0.01m)
    {
        var errors = new List<string>();
        if (parentObjectiveId == Guid.Empty)
            errors.Add("Parent Objective is required.");
        if (string.IsNullOrWhiteSpace(cascadeMode) || !ValidCascadeModes.Contains(cascadeMode))
            errors.Add($"Unsupported cascade mode '{cascadeMode}'. Use ALLOCATED_VOLUME, SCORE_CONTRIBUTION, or SHARED_JOINT.");
        if (children is null || children.Count == 0)
        {
            errors.Add("At least one child allocation row is required.");
            return errors;
        }

        var workingEdges = existingCycleEdges.ToList();
        var seenInBatch = new HashSet<Guid>();
        decimal totalShare = 0m;
        bool anyShareSpecified = false;
        decimal totalTarget = 0m;

        foreach (var c in children)
        {
            if (c.ChildObjectiveId == Guid.Empty)
            {
                errors.Add("Every allocation row must specify a Child Objective.");
                continue;
            }
            if (c.ChildObjectiveId == parentObjectiveId)
                errors.Add("ERR_CASCADE_SELF_LINK: An objective cannot cascade to itself.");
            if (!seenInBatch.Add(c.ChildObjectiveId))
                errors.Add($"ERR_CASCADE_DUPLICATE: Duplicate child objective {c.ChildObjectiveId} in the same allocation batch.");
            if (c.ContributionWeightPct < 0m || c.ContributionWeightPct > 100m)
                errors.Add("Contribution Weight % must be between 0 and 100.");
            if (c.AllocationSharePct.HasValue)
            {
                anyShareSpecified = true;
                if (c.AllocationSharePct.Value < 0m || c.AllocationSharePct.Value > 100m)
                    errors.Add("Allocation Share % must be between 0 and 100.");
                totalShare += c.AllocationSharePct.Value;
            }
            if (c.AllocatedTargetValue.HasValue && c.AllocatedTargetValue.Value < 0m)
                errors.Add("Allocated Target Value cannot be negative.");
            totalTarget += c.AllocatedTargetValue ?? 0m;

            if (c.ChildObjectiveId != parentObjectiveId)
            {
                if (CascadeGraph.IsDuplicate(workingEdges, parentObjectiveId, c.ChildObjectiveId))
                    errors.Add($"ERR_CASCADE_DUPLICATE: Link already exists for {parentObjectiveId} -> {c.ChildObjectiveId}.");
                else if (CascadeGraph.WouldCreateCycle(workingEdges, parentObjectiveId, c.ChildObjectiveId))
                    errors.Add("ERR_CASCADE_CYCLE: Cascade allocation would create a circular relationship.");
                else
                    workingEdges.Add((parentObjectiveId, c.ChildObjectiveId));
            }
        }

        decimal tol = Math.Max(0m, tolerancePct);
        if (anyShareSpecified && totalShare > 100m + tol)
        {
            errors.Add($"ERR_SHARE_OVERFLOW: Allocation Share % across children sums to {totalShare:0.##}% (cannot exceed 100%).");
        }

        if (string.Equals(cascadeMode, ScoringCodes.CascadeAllocatedVolume, StringComparison.OrdinalIgnoreCase)
            && parentAnnualTargetValue is decimal pTarget
            && pTarget > 0m)
        {
            decimal eps = Math.Max(0.01m, Math.Abs(pTarget) * 0.0001m);
            if (Math.Abs(totalTarget - pTarget) > eps)
            {
                errors.Add($"ERR_ALLOCATION_RECONCILIATION: Allocated target sum ({totalTarget:0.##}) does not equal parent KPI target ({pTarget:0.##} ± {eps:0.##}).");
            }
        }

        return errors.Distinct().ToList();
    }

    /// <summary>
    /// Groups cascading links properly by (ParentObjectiveId, ParentKpiId) so Objective-level
    /// links (ParentKpiId == null) are never conflated into a single bogus group.
    /// Drafts and Rejected links are isolated from committed reconciliation totals.
    /// </summary>
    public static IReadOnlyList<ReconciliationGroupResult> EvaluateReconciliation(
        IEnumerable<LinkSnapshot> links,
        IReadOnlyDictionary<Guid, decimal?> parentKpiTargets,
        decimal tolerancePct = 0.01m)
    {
        decimal tol = Math.Max(0m, tolerancePct);
        return links
            .GroupBy(l => (l.ParentObjectiveId, l.ParentKpiId))
            .Select(g =>
            {
                var committed = g.Where(x => x.ApprovalStatus != "DRAFT" && x.ApprovalStatus != "REJECTED").ToList();
                var draftCount = g.Count(x => x.ApprovalStatus == "DRAFT");
                var rejectedCount = g.Count(x => x.ApprovalStatus == "REJECTED");
                decimal shareSum = committed.Sum(x => x.AllocationSharePct ?? 0m);
                decimal targetSum = committed.Sum(x => x.AllocatedTargetValue ?? 0m);
                decimal weightSum = committed.Sum(x => x.ContributionWeightPct);
                string primaryMode = committed.FirstOrDefault()?.CascadeMode ?? g.First().CascadeMode;

                decimal? parentTarget = null;
                if (g.Key.ParentKpiId is Guid pkid && parentKpiTargets.TryGetValue(pkid, out var pt))
                    parentTarget = pt;

                decimal shareVariance = Math.Round(shareSum - 100m, 4);
                bool shareOk = committed.Count == 0 || Math.Abs(shareVariance) <= tol;

                decimal? targetVariance = null;
                bool targetOk = true;
                if (string.Equals(primaryMode, ScoringCodes.CascadeAllocatedVolume, StringComparison.OrdinalIgnoreCase)
                    && parentTarget is decimal pVal && pVal > 0m)
                {
                    targetVariance = Math.Round(targetSum - pVal, 4);
                    decimal eps = Math.Max(0.01m, Math.Abs(pVal) * 0.0001m);
                    targetOk = committed.Count == 0 || Math.Abs(targetVariance.Value) <= eps;
                }

                string status = committed.Count == 0
                    ? (draftCount > 0 ? "DRAFT_ONLY" : "NO_ACTIVE_LINKS")
                    : (shareOk && targetOk ? "RECONCILED" : (!targetOk && !shareOk ? "TARGET_AND_SHARE_VARIANCE" : (!targetOk ? "TARGET_VARIANCE" : "SHARE_VARIANCE")));

                return new ReconciliationGroupResult(
                    g.Key.ParentObjectiveId,
                    g.Key.ParentKpiId,
                    g.Key.ParentKpiId.HasValue ? "KPI_LEVEL" : "OBJECTIVE_LEVEL",
                    primaryMode,
                    parentTarget,
                    committed.Count,
                    draftCount,
                    rejectedCount,
                    Math.Round(shareSum, 2),
                    Math.Round(shareVariance, 2),
                    Math.Round(targetSum, 2),
                    targetVariance.HasValue ? Math.Round(targetVariance.Value, 2) : null,
                    Math.Round(weightSum, 2),
                    shareOk,
                    targetOk,
                    status);
            })
            .OrderBy(r => r.GroupLevel)
            .ThenBy(r => r.Status == "RECONCILED" ? 1 : 0)
            .ToList();
    }

    /// <summary>
    /// Computes multi-branch / unit cascading coverage and flags objectives missing KPIs or downstream cascades.
    /// </summary>
    public static CoverageReportResult EvaluateCoverage(
        IReadOnlyList<(Guid ObjectiveId, string Code, string Title, Guid OwnerUnitId)> objectives,
        IReadOnlyList<(Guid KpiId, Guid ObjectiveId)> kpis,
        IReadOnlyList<(Guid UnitId, string Code, string Name, string LevelCode, bool IsActive)> units,
        IReadOnlyList<LinkSnapshot> links)
    {
        var activeUnits = units.Where(u => u.IsActive).ToList();
        var unitNameMap = units.GroupBy(u => u.UnitId).ToDictionary(g => g.Key, g => g.First().Name);
        var objOwnerMap = objectives.GroupBy(o => o.ObjectiveId).ToDictionary(g => g.Key, g => g.First().OwnerUnitId);
        var objsWithKpi = kpis.Select(k => k.ObjectiveId).ToHashSet();

        var activeLinks = links.Where(l => l.ApprovalStatus != "REJECTED").ToList();
        var parentsWithDownstream = activeLinks.Select(l => l.ParentObjectiveId).ToHashSet();

        var incomingByUnit = new Dictionary<Guid, int>();
        foreach (var l in activeLinks)
        {
            if (objOwnerMap.TryGetValue(l.ChildObjectiveId, out var childUnitId))
            {
                incomingByUnit[childUnitId] = incomingByUnit.GetValueOrDefault(childUnitId) + 1;
            }
        }

        var objCountByUnit = objectives
            .GroupBy(o => o.OwnerUnitId)
            .ToDictionary(g => g.Key, g => g.Count());

        var objGaps = objectives
            .Select(o => new ObjectiveCoverageGap(
                o.ObjectiveId,
                o.Code,
                o.Title,
                o.OwnerUnitId,
                unitNameMap.GetValueOrDefault(o.OwnerUnitId, "Unassigned"),
                !objsWithKpi.Contains(o.ObjectiveId),
                !parentsWithDownstream.Contains(o.ObjectiveId)))
            .Where(g => g.MissingKpi || g.MissingDownstreamLink)
            .ToList();

        var unitGaps = activeUnits
            .Select(u =>
            {
                int objCount = objCountByUnit.GetValueOrDefault(u.UnitId);
                int inCount = incomingByUnit.GetValueOrDefault(u.UnitId);
                return new UnitCoverageGap(u.UnitId, u.Code, u.Name, u.LevelCode, objCount, inCount, objCount > 0 || inCount > 0);
            })
            .ToList();

        int coveredUnits = unitGaps.Count(u => u.IsCovered);
        int uncoveredUnits = unitGaps.Count - coveredUnits;
        decimal covPct = activeUnits.Count == 0 ? 0m : Math.Round(coveredUnits * 100m / activeUnits.Count, 1);

        return new CoverageReportResult(
            objectives.Count,
            kpis.Count,
            activeUnits.Count,
            coveredUnits,
            uncoveredUnits,
            objectives.Count(o => !objsWithKpi.Contains(o.ObjectiveId)),
            objectives.Count(o => !parentsWithDownstream.Contains(o.ObjectiveId)),
            links.Count,
            links.Count(l => l.ApprovalStatus == "DRAFT"),
            links.Count(l => l.ApprovalStatus != "DRAFT" && l.ApprovalStatus != "REJECTED"),
            links.Count(l => l.ApprovalStatus == "APPROVED"),
            covPct,
            objGaps,
            unitGaps);
    }

    /// <summary>
    /// Computes equal 100%-summing shares across N children (last child absorbs rounding remainder).
    /// </summary>
    public static decimal[] ComputeEqualShares(int count)
    {
        if (count <= 0) return Array.Empty<decimal>();
        var result = new decimal[count];
        decimal baseShare = Math.Floor((100m / count) * 100m) / 100m;
        decimal running = 0m;
        for (int i = 0; i < count - 1; i++)
        {
            result[i] = baseShare;
            running += baseShare;
        }
        result[count - 1] = Math.Round(100m - running, 2);
        return result;
    }
}
