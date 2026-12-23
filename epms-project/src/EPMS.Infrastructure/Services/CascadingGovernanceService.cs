using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>
/// Transactional Phase 3 Target Cascading &amp; Multi-Branch Allocation Governance Service.
/// Enforces cycle lock checks, cross-cycle integrity, perspective preservation, SoD,
/// atomic multi-row draft saves, and accurate parent-(objective/KPI) reconciliation.
/// </summary>
public sealed class CascadingGovernanceService
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;

    public CascadingGovernanceService(EpmsDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public sealed record BatchDraftRow(
        Guid? ChildObjectiveId,
        Guid? ChildKpiId,
        decimal? ContributionWeightPct,
        decimal? AllocatedTargetValue,
        decimal? AllocationSharePct);

    public sealed record BatchDraftCommand(
        Guid CycleId,
        Guid? PerspectiveId,
        Guid? ParentObjectiveId,
        Guid? ParentKpiId,
        string? CascadeMode,
        IReadOnlyList<BatchDraftRow> Rows);

    public sealed record ServiceResult<T>(bool Ok, int StatusCode, string? ErrorCode, string? Message, T? Data, IReadOnlyList<string>? Details = null);

    public async Task<ServiceResult<IReadOnlyList<ObjectiveCascadingLink>>> SaveBatchDraftsAsync(
        BatchDraftCommand cmd,
        string? actorUserId,
        CancellationToken ct = default)
    {
        if (cmd.CycleId == Guid.Empty)
            return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_CYCLE_REQUIRED", "Select a Planning Cycle before saving drafts.");

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cmd.CycleId, ct);
        if (cycle is null)
            return Fail<IReadOnlyList<ObjectiveCascadingLink>>(404, "ERR_CYCLE_NOT_FOUND", "Selected Planning Cycle does not exist.");
        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            return Fail<IReadOnlyList<ObjectiveCascadingLink>>(409, "ERR_CYCLE_CLOSED", "Cannot save cascading drafts inside a CLOSED planning cycle.");

        if (cmd.ParentObjectiveId is not Guid parentObjId || parentObjId == Guid.Empty)
            return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_PARENT_REQUIRED", "Select a Parent Objective to save cascading draft rows (required by database integrity).");

        var parentObj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == parentObjId, ct);
        if (parentObj is null)
            return Fail<IReadOnlyList<ObjectiveCascadingLink>>(404, "ERR_OBJECTIVE_NOT_FOUND", "Selected Parent Objective does not exist.");
        if (parentObj.CycleId != cmd.CycleId)
            return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_CROSS_CYCLE_LINK", "Parent Objective does not belong to the selected Planning Cycle.");

        var rows = (cmd.Rows ?? Array.Empty<BatchDraftRow>())
            .Where(r => r.ChildObjectiveId is Guid cid && cid != Guid.Empty)
            .ToList();
        if (rows.Count == 0)
            return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_CHILD_REQUIRED", "Select at least one Child Objective row to save as draft.");

        var childIds = rows.Select(r => r.ChildObjectiveId!.Value).Distinct().ToList();
        var childObjs = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => childIds.Contains(o.ObjectiveId))
            .ToDictionaryAsync(o => o.ObjectiveId, ct);

        foreach (var r in rows)
        {
            var cid = r.ChildObjectiveId!.Value;
            if (cid == parentObjId)
                return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_CASCADE_SELF_LINK", "An objective cannot cascade to itself.");
            if (!childObjs.TryGetValue(cid, out var co))
                return Fail<IReadOnlyList<ObjectiveCascadingLink>>(404, "ERR_OBJECTIVE_NOT_FOUND", "One or more selected Child Objectives do not exist.");
            if (co.CycleId != cmd.CycleId)
                return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_CROSS_CYCLE_LINK", $"Child Objective '{co.ObjectiveCode}' belongs to a different Planning Cycle.");
            if (co.PerspectiveId != parentObj.PerspectiveId)
                return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_PERSPECTIVE_MISMATCH", $"Child Objective '{co.ObjectiveCode}' must share the same BSC Perspective as Parent '{parentObj.ObjectiveCode}'.");
            if (r.ContributionWeightPct is < 0m or > 100m)
                return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_WEIGHT_RANGE", "Contribution Weight % must be between 0 and 100.");
            if (r.AllocationSharePct is < 0m or > 100m)
                return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_SHARE_RANGE", "Allocation Share % must be between 0 and 100.");
            if (r.AllocatedTargetValue is < 0m)
                return Fail<IReadOnlyList<ObjectiveCascadingLink>>(400, "ERR_TARGET_NEGATIVE", "Allocated Target Value cannot be negative.");
        }

        string mode = string.IsNullOrWhiteSpace(cmd.CascadeMode) ? ScoringCodes.CascadeAllocatedVolume : cmd.CascadeMode.Trim().ToUpperInvariant();
        if (!CascadeGovernanceValidator.ValidCascadeModes.Contains(mode))
            mode = ScoringCodes.CascadeAllocatedVolume;

        var now = DateTimeOffset.UtcNow;
        var created = new List<ObjectiveCascadingLink>(rows.Count);
        foreach (var r in rows)
        {
            var draft = new ObjectiveCascadingLink
            {
                LinkId = Guid.NewGuid(),
                CycleId = cmd.CycleId,
                PerspectiveId = parentObj.PerspectiveId,
                ParentObjectiveId = parentObjId,
                ChildObjectiveId = r.ChildObjectiveId!.Value,
                ParentKpiId = cmd.ParentKpiId,
                ChildKpiId = r.ChildKpiId,
                CascadeMode = mode,
                ContributionWeightPct = r.ContributionWeightPct ?? 0m,
                AllocatedTargetValue = r.AllocatedTargetValue,
                AllocationSharePct = r.AllocationSharePct,
                ApprovalStatus = "DRAFT",
                EffectiveFrom = DateTime.Today,
                ModifiedAtUtc = now
            };
            _db.ObjectiveCascadingLinks.Add(draft);
            created.Add(draft);
        }

        await _db.SaveChangesAsync(ct);

        // Intentionally NO notifications or approval workflow triggers on Save as Draft.
        foreach (var draft in created)
        {
            await _audit.AppendAsync("ObjectiveCascadingLink", draft.LinkId, "DRAFT_SAVED", actorUserId, null, "DRAFT", null, ct: ct);
        }

        return new ServiceResult<IReadOnlyList<ObjectiveCascadingLink>>(true, 201, null, null, created);
    }

    public async Task<ServiceResult<ObjectiveCascadingLink>> TransitionLinkAsync(
        Guid linkId,
        string action,
        string? comment,
        string? actorUserId,
        bool isApprover,
        bool isDraftAuthor,
        bool isSystemAdmin,
        CancellationToken ct = default)
    {
        var link = await _db.ObjectiveCascadingLinks.FirstOrDefaultAsync(l => l.LinkId == linkId, ct);
        if (link is null)
            return Fail<ObjectiveCascadingLink>(404, "ERR_LINK_NOT_FOUND", "Cascading link was not found.");

        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == link.CycleId, ct);
        if (cycle != null && string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            return Fail<ObjectiveCascadingLink>(409, "ERR_CYCLE_CLOSED", "Cannot transition cascading links in a CLOSED planning cycle.");

        string act = (action ?? "").Trim().ToUpperInvariant();
        if (act is "REVIEW" or "APPROVE" or "REJECT" or "RETURN" && !isApprover)
            return Fail<ObjectiveCascadingLink>(403, "ERR_FORBIDDEN", "Reviewing or approving cascading links requires SystemAdmin, PlanningDirector, DirectorGeneral, DeputyDG, Director, or BranchManager.");
        if (act == "SUBMIT" && !isDraftAuthor)
            return Fail<ObjectiveCascadingLink>(403, "ERR_FORBIDDEN", "Your role cannot submit cascading targets.");

        var (ok, nextStatus, err) = CascadeGovernanceValidator.ValidateLinkTransition(link.ApprovalStatus, act, comment);
        if (!ok)
            return Fail<ObjectiveCascadingLink>(400, "ERR_INVALID_TRANSITION", err ?? "Invalid transition.");

        if (act == "APPROVE" && !PlanningValidators.CanApproveWithSoD(link.SubmittedBy, actorUserId, allowAdminOverride: isSystemAdmin))
        {
            return Fail<ObjectiveCascadingLink>(409, "ERR_SOD_VIOLATION",
                "Segregation of Duties: You cannot approve a cascading link that you personally submitted. Assign another reviewer or SystemAdmin.");
        }

        if (act == "SUBMIT")
        {
            var errors = CascadeGovernanceValidator.ValidateLinkForSubmit(
                link.ParentObjectiveId,
                link.ChildObjectiveId,
                link.PerspectiveId,
                link.CascadeMode,
                link.ContributionWeightPct,
                link.AllocatedTargetValue,
                link.AllocationSharePct).ToList();

            var po = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == link.ParentObjectiveId, ct);
            var co = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == link.ChildObjectiveId, ct);
            if (po is null || co is null)
                errors.Add("Selected Parent or Child objective does not exist.");
            else
            {
                if (po.CycleId != link.CycleId || co.CycleId != link.CycleId)
                    errors.Add("Cross-cycle cascade blocked: Parent and Child objectives must belong to the same Planning Cycle.");
                if (po.PerspectiveId != co.PerspectiveId)
                    errors.Add("Cross-perspective cascade blocked: Parent and Child objectives must share the same BSC Perspective.");
            }

            if (errors.Count > 0)
                return Fail<ObjectiveCascadingLink>(400, "ERR_SUBMIT_VALIDATION", string.Join(" ", errors), errors);
        }

        string prevStatus = link.ApprovalStatus;
        var now = DateTimeOffset.UtcNow;
        link.ApprovalStatus = nextStatus;
        link.ModifiedAtUtc = now;

        if (act == "SUBMIT")
        {
            link.SubmittedBy = actorUserId;
            link.SubmittedAtUtc = now;
            link.ReturnedReason = null;

            // Emit notifications ONLY upon formal SUBMIT (never on Save as Draft)
            _db.Notifications.Add(new Notification
            {
                UserId = "planning-reviewers",
                Category = "CASCADING",
                Title = "Cascading target submitted for review",
                Body = $"Cascade link {link.LinkId} was submitted from {prevStatus} for review and approval. {comment}".Trim(),
                LinkUrl = "/Cascading/Workbench",
                IsRead = false,
                CreatedAtUtc = now,
                Channel = "INAPP",
                Priority = 2
            });
        }
        else if (act == "APPROVE")
        {
            link.ApprovedBy = actorUserId;
            link.ApprovedAtUtc = now;
            link.ReturnedReason = null;
        }
        else if (act is "RETURN" or "REJECT")
        {
            link.ReturnedReason = comment!.Trim();
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("ObjectiveCascadingLink", link.LinkId, $"TRANSITION_{act}", actorUserId, prevStatus, link.ApprovalStatus, comment, ct: ct);

        return new ServiceResult<ObjectiveCascadingLink>(true, 200, null, null, link);
    }

    public async Task<object> EvaluateReconciliationDetailAsync(Guid cycleId, CancellationToken ct = default)
    {
        var links = await _db.ObjectiveCascadingLinks.AsNoTracking()
            .Where(l => l.CycleId == cycleId)
            .ToListAsync(ct);

        var objIds = links.Select(l => l.ParentObjectiveId).Concat(links.Select(l => l.ChildObjectiveId)).Distinct().ToList();
        var objMap = objIds.Count == 0
            ? new Dictionary<Guid, StrategicObjective>()
            : await _db.StrategicObjectives.AsNoTracking()
                .Where(o => objIds.Contains(o.ObjectiveId))
                .ToDictionaryAsync(o => o.ObjectiveId, ct);

        var kpiIds = links.Where(l => l.ParentKpiId.HasValue).Select(l => l.ParentKpiId!.Value).Distinct().ToList();
        var kpiMap = kpiIds.Count == 0
            ? new Dictionary<Guid, KPI>()
            : await _db.KPIs.AsNoTracking()
                .Where(k => kpiIds.Contains(k.KpiId))
                .ToDictionaryAsync(k => k.KpiId, ct);

        var parentTargets = kpiMap.ToDictionary(kv => kv.Key, kv => kv.Value.AnnualTargetValue);
        var snapshots = links.Select(l => new CascadeGovernanceValidator.LinkSnapshot(
            l.LinkId, l.CycleId, l.ParentObjectiveId, l.ChildObjectiveId,
            l.ParentKpiId, l.ChildKpiId, l.CascadeMode,
            l.ContributionWeightPct, l.AllocatedTargetValue, l.AllocationSharePct,
            l.ApprovalStatus)).ToList();

        var groups = CascadeGovernanceValidator.EvaluateReconciliation(snapshots, parentTargets);
        var enriched = groups.Select(g =>
        {
            objMap.TryGetValue(g.ParentObjectiveId, out var po);
            KPI? pk = null;
            if (g.ParentKpiId is Guid pkid) kpiMap.TryGetValue(pkid, out pk);
            return new
            {
                groupKey = $"{g.ParentObjectiveId}:{(g.ParentKpiId?.ToString() ?? "OBJ")}",
                parentObjectiveId = g.ParentObjectiveId,
                parentObjectiveCode = po?.ObjectiveCode ?? "—",
                parentObjectiveTitle = po?.TitleEn ?? "Unknown Objective",
                parentKpiId = g.ParentKpiId,
                parentKpiCode = pk?.KpiCode,
                parentKpiName = pk is not null ? $"{pk.KpiCode} — {pk.NameEn}" : "Objective-Level Cascade",
                unitOfMeasure = pk?.UnitOfMeasure,
                groupLevel = g.GroupLevel,
                cascadeMode = g.CascadeMode,
                parentAnnualTargetValue = g.ParentAnnualTargetValue,
                children = g.CommittedChildrenCount,
                draftCount = g.DraftChildrenCount,
                rejectedCount = g.RejectedChildrenCount,
                shareSum = g.CommittedShareSumPct,
                shareVariance = g.ShareVariancePct,
                targetSum = g.CommittedTargetSum,
                targetVariance = g.TargetVariance,
                weightSum = g.CommittedWeightSumPct,
                shareReconciled = g.ShareReconciled,
                targetReconciled = g.TargetReconciled,
                status = g.Status
            };
        }).ToList();

        return new
        {
            cycleId,
            totalGroups = enriched.Count,
            reconciledCount = enriched.Count(x => x.status == "RECONCILED"),
            varianceCount = enriched.Count(x => x.status.Contains("VARIANCE", StringComparison.OrdinalIgnoreCase)),
            draftOnlyCount = enriched.Count(x => x.status == "DRAFT_ONLY"),
            groups = enriched
        };
    }

    public async Task<object> EvaluateCoverageAsync(Guid cycleId, CancellationToken ct = default)
    {
        var objs = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.CycleId == cycleId)
            .Select(o => new { o.ObjectiveId, o.ObjectiveCode, o.TitleEn, o.OwnerUnitId })
            .ToListAsync(ct);
        var objIds = objs.Select(o => o.ObjectiveId).ToHashSet();

        var kpis = objIds.Count == 0
            ? new List<(Guid KpiId, Guid ObjectiveId)>()
            : (await _db.KPIs.AsNoTracking()
                .Where(k => objIds.Contains(k.ObjectiveId))
                .Select(k => new { k.KpiId, k.ObjectiveId })
                .ToListAsync(ct))
                .Select(k => (k.KpiId, k.ObjectiveId)).ToList();

        var units = await _db.OrganizationalUnits.AsNoTracking()
            .Select(u => new { u.UnitId, u.UnitCode, u.NameEn, u.LevelCode, u.IsActive })
            .ToListAsync(ct);

        var links = await _db.ObjectiveCascadingLinks.AsNoTracking()
            .Where(l => l.CycleId == cycleId)
            .ToListAsync(ct);

        var report = CascadeGovernanceValidator.EvaluateCoverage(
            objs.Select(o => (o.ObjectiveId, o.ObjectiveCode, o.TitleEn, o.OwnerUnitId)).ToList(),
            kpis,
            units.Select(u => (u.UnitId, u.UnitCode, u.NameEn, u.LevelCode ?? "UNIT", u.IsActive)).ToList(),
            links.Select(l => new CascadeGovernanceValidator.LinkSnapshot(
                l.LinkId, l.CycleId, l.ParentObjectiveId, l.ChildObjectiveId,
                l.ParentKpiId, l.ChildKpiId, l.CascadeMode,
                l.ContributionWeightPct, l.AllocatedTargetValue, l.AllocationSharePct,
                l.ApprovalStatus)).ToList());

        return new
        {
            cycleId,
            report.TotalObjectives,
            report.TotalKpis,
            report.TotalUnits,
            report.CoveredUnitsCount,
            report.UncoveredUnitsCount,
            report.ObjectivesWithoutKpiCount,
            report.ObjectivesWithoutDownstreamLinkCount,
            report.TotalLinksCount,
            report.DraftLinksCount,
            report.CommittedLinksCount,
            report.ApprovedLinksCount,
            report.UnitCoveragePct,
            objectiveGaps = report.ObjectiveGaps,
            unitGaps = report.UnitGaps
        };
    }

    public async Task<ServiceResult<object>> AutoBalanceSharesAsync(
        Guid cycleId,
        Guid parentObjectiveId,
        Guid? parentKpiId,
        string? actorUserId,
        CancellationToken ct = default)
    {
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId, ct);
        if (cycle is null)
            return Fail<object>(404, "ERR_CYCLE_NOT_FOUND", "Planning Cycle not found.");
        if (string.Equals(cycle.Status, ScoringCodes.CycleClosed, StringComparison.OrdinalIgnoreCase))
            return Fail<object>(409, "ERR_CYCLE_CLOSED", "Cannot rebalance cascading shares in a CLOSED cycle.");

        var q = _db.ObjectiveCascadingLinks
            .Where(l => l.CycleId == cycleId && l.ParentObjectiveId == parentObjectiveId && l.ApprovalStatus != "REJECTED");
        if (parentKpiId.HasValue)
            q = q.Where(l => l.ParentKpiId == parentKpiId);
        else
            q = q.Where(l => l.ParentKpiId == null);

        var links = await q.OrderBy(l => l.LinkId).ToListAsync(ct);
        if (links.Count == 0)
            return Fail<object>(404, "ERR_NO_LINKS", "No active or draft cascading links found for that parent group.");

        var shares = CascadeGovernanceValidator.ComputeEqualShares(links.Count);
        var now = DateTimeOffset.UtcNow;
        for (int i = 0; i < links.Count; i++)
        {
            links[i].AllocationSharePct = shares[i];
            links[i].ModifiedAtUtc = now;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("ObjectiveCascadingLink", parentObjectiveId, "AUTO_BALANCE_SHARES", actorUserId, null, $"Balanced {links.Count} child links to 100%", null, ct: ct);

        return new ServiceResult<object>(true, 200, null, null, new
        {
            cycleId,
            parentObjectiveId,
            parentKpiId,
            updatedCount = links.Count,
            shareSum = shares.Sum()
        });
    }

    private static ServiceResult<T> Fail<T>(int status, string code, string message, IReadOnlyList<string>? details = null)
        => new(false, status, code, message, default, details);
}
