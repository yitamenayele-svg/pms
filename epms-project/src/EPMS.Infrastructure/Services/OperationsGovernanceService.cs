using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Alerts;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

public sealed record AlertScanResult(
    TolerancePolicy Policy,
    Guid? CycleId,
    Guid? PeriodId,
    string? PeriodCode,
    int EvaluatedKpiCount,
    int CriticalCount,
    int WarningCount,
    int DispatchedNotifications,
    int QueuedOutboxEvents,
    DateTimeOffset ScannedAtUtc,
    IReadOnlyList<KpiBreachEvaluation> Breaches);

public sealed record PipSummaryMetrics(
    int Total,
    int Open,
    int InProgress,
    int UnderReview,
    int Closed,
    int Cancelled,
    int Overdue);

public sealed class OperationsGovernanceService
{
    private const string PolicyKeyAlertTolerance = "Alerts.KpiTolerancePolicy";
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;

    public OperationsGovernanceService(EpmsDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    // ---- KPI Tolerance Policy & Alert Rules ----
    public async Task<TolerancePolicy> GetTolerancePolicyAsync(CancellationToken ct = default)
    {
        var row = await _db.SystemPolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PolicyKey == PolicyKeyAlertTolerance, ct);
        if (row is null || string.IsNullOrWhiteSpace(row.PolicyValueJson))
            return new TolerancePolicy();
        try
        {
            var parsed = JsonSerializer.Deserialize<TolerancePolicy>(
                row.PolicyValueJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (parsed is null) return new TolerancePolicy();
            return KpiAlertEvaluator.ValidateTolerancePolicy(parsed).IsValid ? parsed : new TolerancePolicy();
        }
        catch
        {
            return new TolerancePolicy();
        }
    }

    public async Task<TolerancePolicy> SaveTolerancePolicyAsync(TolerancePolicy policy, string actorUserId, CancellationToken ct = default)
    {
        var valid = KpiAlertEvaluator.ValidateTolerancePolicy(policy);
        if (!valid.IsValid) throw new InvalidOperationException(valid.Message);

        var row = await _db.SystemPolicies.FirstOrDefaultAsync(p => p.PolicyKey == PolicyKeyAlertTolerance, ct);
        string json = JsonSerializer.Serialize(policy);
        string? before = row?.PolicyValueJson;
        if (row is null)
        {
            row = new SystemPolicy
            {
                PolicyKey = PolicyKeyAlertTolerance,
                PolicyValueJson = json,
                ValueType = "JSON",
                Description = "Phase 6 KPI variance tolerance thresholds & escalation policy",
                VersionNo = 1,
                ModifiedBy = actorUserId,
                ModifiedAtUtc = DateTimeOffset.UtcNow
            };
            _db.SystemPolicies.Add(row);
        }
        else
        {
            row.PolicyValueJson = json;
            row.VersionNo += 1;
            row.ModifiedBy = actorUserId;
            row.ModifiedAtUtc = DateTimeOffset.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("SystemPolicy", Guid.Empty, "ALERT_POLICY_UPDATED", actorUserId, before, json, null);
        return policy;
    }

    public async Task<AlertScanResult> ScanKpiBreachesAsync(
        Guid? cycleId, Guid? periodId, bool persistNotifications, string actorUserId, CancellationToken ct = default)
    {
        var policy = await GetTolerancePolicyAsync(ct);
        var now = DateTimeOffset.UtcNow;

        if (!cycleId.HasValue)
        {
            var activeCycle = await _db.PlanningCycles.AsNoTracking()
                .Where(c => c.Status == ScoringCodes.CycleActive)
                .OrderByDescending(c => c.EndDateUtc)
                .FirstOrDefaultAsync(ct)
                ?? await _db.PlanningCycles.AsNoTracking().OrderByDescending(c => c.EndDateUtc).FirstOrDefaultAsync(ct);
            cycleId = activeCycle?.CycleId;
        }

        List<FiscalPeriod> periods = cycleId.HasValue
            ? await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycleId.Value).OrderBy(p => p.SequenceNo).ToListAsync(ct)
            : new List<FiscalPeriod>();

        FiscalPeriod? targetPeriod = periodId.HasValue
            ? periods.FirstOrDefault(p => p.PeriodId == periodId.Value)
                ?? await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == periodId.Value, ct)
            : periods.OrderByDescending(p => p.SequenceNo).FirstOrDefault();

        FiscalPeriod? prevPeriod = targetPeriod is null
            ? null
            : periods.Where(p => p.PeriodType == targetPeriod.PeriodType && p.SequenceNo < targetPeriod.SequenceNo)
                     .OrderByDescending(p => p.SequenceNo).FirstOrDefault();

        var persps = await _db.Perspectives.AsNoTracking().ToDictionaryAsync(p => p.PerspectiveId, ct);
        var objs = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => !cycleId.HasValue || o.CycleId == cycleId.Value)
            .ToDictionaryAsync(o => o.ObjectiveId, ct);
        var objIds = objs.Keys.ToHashSet();

        var kpis = await _db.KPIs.AsNoTracking()
            .Where(k => k.Status != ScoringCodes.Inactive && (objIds.Count == 0 || objIds.Contains(k.ObjectiveId)))
            .ToListAsync(ct);

        var emps = await _db.Employees.AsNoTracking().ToDictionaryAsync(e => e.EmployeeId, ct);
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, ct);

        var curActuals = targetPeriod is null
            ? new List<PerformanceActual>()
            : await _db.PerformanceActuals.AsNoTracking()
                .Where(a => a.PeriodId == targetPeriod.PeriodId && a.AchievementPct != null
                    && a.Status != ScoringCodes.Draft && a.Status != ScoringCodes.Rejected)
                .ToListAsync(ct);

        var prevActuals = prevPeriod is null
            ? new List<PerformanceActual>()
            : await _db.PerformanceActuals.AsNoTracking()
                .Where(a => a.PeriodId == prevPeriod.PeriodId && a.AchievementPct != null
                    && a.Status != ScoringCodes.Draft && a.Status != ScoringCodes.Rejected)
                .ToListAsync(ct);

        var curByKpi = curActuals.GroupBy(a => a.KpiId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ServerReceivedAtUtc).First());
        var prevByKpi = prevActuals.GroupBy(a => a.KpiId)
            .ToDictionary(g => g.Key, g => g.Average(x => x.AchievementPct!.Value));

        var breaches = new List<KpiBreachEvaluation>();
        int evaluated = 0;

        foreach (var kpi in kpis)
        {
            if (!curByKpi.TryGetValue(kpi.KpiId, out var actual)) continue;
            evaluated++;

            decimal? curScore = curActuals.Where(a => a.KpiId == kpi.KpiId).Average(a => a.AchievementPct!.Value);
            decimal? prevScore = prevByKpi.TryGetValue(kpi.KpiId, out var ps) ? ps : null;

            Guid? resolvedPerspId = kpi.PerspectiveId ?? (objs.TryGetValue(kpi.ObjectiveId, out var obj) ? obj.PerspectiveId : null);
            Perspective? persp = resolvedPerspId.HasValue && persps.TryGetValue(resolvedPerspId.Value, out var pr) ? pr : null;

            Employee? owner = kpi.OwnerEmployeeId.HasValue && emps.TryGetValue(kpi.OwnerEmployeeId.Value, out var em) ? em : null;
            OrganizationalUnit? ownerUnit = kpi.OwnerUnitId.HasValue && units.TryGetValue(kpi.OwnerUnitId.Value, out var un) ? un : null;

            var eval = KpiAlertEvaluator.EvaluateKpiTolerance(new KpiAlertEvaluationInput(
                kpi.KpiId,
                kpi.KpiCode,
                kpi.NameEn,
                persp?.PerspectiveCode ?? "GEN",
                persp?.NameEn ?? "General",
                curScore,
                prevScore,
                actual.TargetValue ?? kpi.AnnualTargetValue,
                actual.RawActualValue,
                kpi.UnitOfMeasure,
                owner?.EmployeeId,
                owner?.FullNameEn,
                owner?.Email,
                ownerUnit?.UnitId,
                ownerUnit?.NameEn,
                targetPeriod?.PeriodId,
                targetPeriod?.PeriodCode), policy);

            if (eval is not null) breaches.Add(eval);
        }

        var ordered = breaches
            .OrderBy(b => b.Severity == ScoringCodes.AlertSeverityCritical ? 0 : 1)
            .ThenBy(b => b.ScorePct)
            .ToList();

        int dispatched = 0, queued = 0;
        if (persistNotifications && ordered.Count > 0)
        {
            var ownerEmpIds = ordered.Where(b => b.OwnerEmployeeId.HasValue).Select(b => b.OwnerEmployeeId!.Value).Distinct().ToList();
            var userLinks = ownerEmpIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await _db.AspNetUserLinks.AsNoTracking()
                    .Where(l => l.EmployeeId != null && ownerEmpIds.Contains(l.EmployeeId.Value))
                    .GroupBy(l => l.EmployeeId!.Value)
                    .ToDictionaryAsync(g => g.Key, g => g.First().UserId, ct);

            var recentTitles = await _db.Notifications.AsNoTracking()
                .Where(n => n.Category == "KPI_ALERT" && n.CreatedAtUtc >= now.AddHours(-24))
                .Select(n => new { n.UserId, n.Title })
                .ToListAsync(ct);
            var existingSet = recentTitles.Select(x => $"{x.UserId}|{x.Title}").ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var b in ordered)
            {
                string targetUser = (b.OwnerEmployeeId.HasValue && userLinks.TryGetValue(b.OwnerEmployeeId.Value, out var uid))
                    ? uid
                    : actorUserId;
                string title = KpiAlertEvaluator.BuildAlertNotificationTitle(b);
                string body = KpiAlertEvaluator.BuildAlertNotificationBody(b, policy);
                string key = $"{targetUser}|{title}";
                if (existingSet.Contains(key)) continue;

                _db.Notifications.Add(new Notification
                {
                    NotificationId = Guid.NewGuid(),
                    UserId = targetUser,
                    Category = "KPI_ALERT",
                    Title = title,
                    Body = body,
                    LinkUrl = "/Workflow/Alerts",
                    Channel = "INAPP",
                    Priority = (byte)(b.Severity == ScoringCodes.AlertSeverityCritical ? 3 : 2),
                    IsRead = false,
                    CreatedAtUtc = now,
                    CorrelationId = Guid.NewGuid()
                });
                existingSet.Add(key);
                dispatched++;

                if (policy.AutoEmailEnabled && !string.IsNullOrWhiteSpace(b.OwnerEmail))
                {
                    _db.TransactionalOutboxes.Add(new TransactionalOutbox
                    {
                        OutboxId = Guid.NewGuid(),
                        EventType = "KpiToleranceBreach",
                        AggregateType = "KPI",
                        AggregateId = b.KpiId,
                        PayloadJson = JsonSerializer.Serialize(new
                        {
                            userId = targetUser,
                            email = b.OwnerEmail,
                            cc = policy.CcExecutiveEmail,
                            title = $"[EPMS {b.Severity} ALERT] {b.KpiCode}: {b.KpiName} ({b.ScorePct:0.0}%)",
                            body,
                            category = "KPI_ALERT",
                            linkUrl = "/Workflow/Alerts",
                            severity = b.Severity,
                            ruleCode = b.RuleCode,
                            scorePct = b.ScorePct
                        }),
                        OccurredAtUtc = now,
                        DispatchStatus = "NEW",
                        Attempts = 0
                    });
                    queued++;
                }
            }

            // Stamp evaluation timestamp on active AlertRules
            var activeRules = await _db.AlertRules.Where(r => r.IsActive).ToListAsync(ct);
            foreach (var r in activeRules) r.LastEvaluatedAtUtc = now;

            await _db.SaveChangesAsync(ct);
            await _audit.AppendAsync("AlertScan", cycleId ?? Guid.Empty, "KPI_ALERT_SCAN_DISPATCHED", actorUserId,
                null, JsonSerializer.Serialize(new { evaluated, breaches = ordered.Count, dispatched, queued }), null);
        }

        return new AlertScanResult(
            policy,
            cycleId,
            targetPeriod?.PeriodId,
            targetPeriod?.PeriodCode,
            evaluated,
            ordered.Count(b => b.Severity == ScoringCodes.AlertSeverityCritical),
            ordered.Count(b => b.Severity == ScoringCodes.AlertSeverityWarning),
            dispatched,
            queued,
            now,
            ordered);
    }

    // ---- Governed PIP Lifecycle ----
    public async Task<PipSummaryMetrics> GetPipSummaryAsync(Guid? scopedEmployeeId, IReadOnlyCollection<Guid>? subtreeEmployees, CancellationToken ct = default)
    {
        var q = _db.ImprovementPlans.AsNoTracking().AsQueryable();
        if (scopedEmployeeId.HasValue)
        {
            var ids = subtreeEmployees ?? Array.Empty<Guid>();
            q = q.Where(p => p.EmployeeId == scopedEmployeeId.Value || p.ManagerEmployeeId == scopedEmployeeId.Value || ids.Contains(p.EmployeeId));
        }

        var rows = await q.Select(p => new { p.Status, p.DueDateUtc }).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        return new PipSummaryMetrics(
            Total: rows.Count,
            Open: rows.Count(r => r.Status == ScoringCodes.PipOpen),
            InProgress: rows.Count(r => r.Status == ScoringCodes.PipInProgress),
            UnderReview: rows.Count(r => r.Status == ScoringCodes.PipUnderReview),
            Closed: rows.Count(r => r.Status == ScoringCodes.PipClosed),
            Cancelled: rows.Count(r => r.Status == ScoringCodes.PipCancelled),
            Overdue: rows.Count(r => r.Status != ScoringCodes.PipClosed && r.Status != ScoringCodes.PipCancelled && r.DueDateUtc < now));
    }

    public async Task<ImprovementPlan> CreatePipAsync(
        Guid employeeId,
        Guid? managerEmployeeId,
        Guid? kpiId,
        Guid? snapshotId,
        string triggerType,
        decimal triggerScore,
        DateTimeOffset? dueDateUtc,
        string? notes,
        string actorUserId,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var due = dueDateUtc ?? now.AddDays(90);

        var valid = KpiAlertEvaluator.ValidatePipCreate(employeeId, triggerScore, now, due);
        if (!valid.IsValid) throw new InvalidOperationException(valid.Message);

        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == employeeId, ct)
            ?? throw new KeyNotFoundException("Employee not found.");

        if (kpiId.HasValue && !await _db.KPIs.AsNoTracking().AnyAsync(k => k.KpiId == kpiId.Value, ct))
            throw new KeyNotFoundException("Selected KPI not found.");

        // Prevent duplicate open PIP for the same employee + KPI / snapshot
        bool dup = await _db.ImprovementPlans.AsNoTracking().AnyAsync(p =>
            p.EmployeeId == employeeId
            && p.Status != ScoringCodes.PipClosed && p.Status != ScoringCodes.PipCancelled
            && ((kpiId.HasValue && p.KpiId == kpiId.Value) || (snapshotId.HasValue && p.SnapshotId == snapshotId.Value)), ct);
        if (dup) throw new InvalidOperationException("An active PIP already exists for this employee and KPI/snapshot.");

        Guid resolvedManager = Guid.Empty;
        if (managerEmployeeId.HasValue && managerEmployeeId.Value != Guid.Empty)
        {
            bool mgrOk = await _db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeId == managerEmployeeId.Value, ct);
            if (!mgrOk) throw new KeyNotFoundException("Selected supervising manager not found.");
            resolvedManager = managerEmployeeId.Value;
        }
        else if (emp.SupervisorEmployeeId.HasValue)
        {
            resolvedManager = emp.SupervisorEmployeeId.Value;
        }
        else
        {
            var activeAsg = await _db.EmployeeAssignments.AsNoTracking()
                .Where(a => a.EmployeeId == employeeId && a.EffectiveTo == null && a.SupervisorId != null)
                .Select(a => a.SupervisorId)
                .FirstOrDefaultAsync(ct);
            if (activeAsg.HasValue) resolvedManager = activeAsg.Value;
        }

        if (resolvedManager == employeeId)
            throw new InvalidOperationException("An employee cannot be assigned as their own PIP supervisor.");

        var pip = new ImprovementPlan
        {
            PipId = Guid.NewGuid(),
            EmployeeId = employeeId,
            SnapshotId = snapshotId,
            KpiId = kpiId,
            TriggerType = string.IsNullOrWhiteSpace(triggerType) ? "MANUAL" : triggerType.Trim().ToUpperInvariant(),
            TriggerScore = Math.Round(triggerScore, 2, MidpointRounding.AwayFromZero),
            Status = ScoringCodes.PipOpen,
            OpenedAtUtc = now,
            DueDateUtc = due,
            ManagerEmployeeId = resolvedManager,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ModifiedAtUtc = now
        };
        _db.ImprovementPlans.Add(pip);

        // Notify linked employee user account
        var empUserId = await _db.AspNetUserLinks.AsNoTracking()
            .Where(l => l.EmployeeId == employeeId).Select(l => l.UserId).FirstOrDefaultAsync(ct);
        if (!string.IsNullOrWhiteSpace(empUserId))
        {
            _db.Notifications.Add(new Notification
            {
                NotificationId = Guid.NewGuid(),
                UserId = empUserId,
                Category = "PIP",
                Title = "Performance Improvement Plan Opened",
                Body = $"A structured coaching plan ({pip.TriggerType}) has been opened with target completion {pip.DueDateUtc:yyyy-MM-dd}.",
                LinkUrl = "/People/Pips",
                Channel = "INAPP",
                Priority = 2,
                IsRead = false,
                CreatedAtUtc = now,
                CorrelationId = Guid.NewGuid()
            });
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("ImprovementPlan", pip.PipId, "PIP_OPENED", actorUserId,
            null, JsonSerializer.Serialize(new { pip.EmployeeId, pip.ManagerEmployeeId, pip.KpiId, pip.TriggerType, pip.TriggerScore, pip.DueDateUtc }), null);
        return pip;
    }

    public async Task<ImprovementPlanAction> AddPipActionAsync(
        Guid pipId, string title, string? description, Guid? ownerEmployeeId, DateTimeOffset? dueDateUtc, string actorUserId, CancellationToken ct = default)
    {
        var pip = await _db.ImprovementPlans.FirstOrDefaultAsync(p => p.PipId == pipId, ct)
            ?? throw new KeyNotFoundException("PIP not found.");
        if (pip.Status is ScoringCodes.PipClosed or ScoringCodes.PipCancelled)
            throw new InvalidOperationException($"Cannot add actions to a {pip.Status} PIP.");

        var valid = KpiAlertEvaluator.ValidatePipAction(title, 0m, ScoringCodes.PipActionOpen);
        if (!valid.IsValid) throw new InvalidOperationException(valid.Message);

        var action = new ImprovementPlanAction
        {
            ActionId = Guid.NewGuid(),
            PipId = pipId,
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            OwnerEmployeeId = ownerEmployeeId ?? pip.EmployeeId,
            DueDateUtc = dueDateUtc ?? pip.DueDateUtc,
            CompletionPct = 0m,
            Status = ScoringCodes.PipActionOpen
        };
        _db.ImprovementPlanActions.Add(action);
        pip.ModifiedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("ImprovementPlan", pipId, "PIP_ACTION_ADDED", actorUserId,
            null, JsonSerializer.Serialize(new { action.ActionId, action.Title, action.DueDateUtc }), null);
        return action;
    }

    public async Task<ImprovementPlanAction> UpdatePipActionAsync(
        Guid pipId, Guid actionId, string? title, string? description, decimal completionPct, string status, DateTimeOffset? dueDateUtc, string? notes, string actorUserId, CancellationToken ct = default)
    {
        var pip = await _db.ImprovementPlans.FirstOrDefaultAsync(p => p.PipId == pipId, ct)
            ?? throw new KeyNotFoundException("PIP not found.");
        if (pip.Status is ScoringCodes.PipClosed or ScoringCodes.PipCancelled)
            throw new InvalidOperationException($"Cannot edit actions on a {pip.Status} PIP.");

        var action = await _db.ImprovementPlanActions.FirstOrDefaultAsync(a => a.ActionId == actionId && a.PipId == pipId, ct)
            ?? throw new KeyNotFoundException("PIP action not found.");

        string effectiveTitle = string.IsNullOrWhiteSpace(title) ? action.Title : title.Trim();
        string normStatus = string.IsNullOrWhiteSpace(status)
            ? (completionPct >= 100m ? ScoringCodes.PipActionCompleted : completionPct > 0m ? ScoringCodes.PipActionInProgress : ScoringCodes.PipActionOpen)
            : status.Trim().ToUpperInvariant();

        var valid = KpiAlertEvaluator.ValidatePipAction(effectiveTitle, completionPct, normStatus);
        if (!valid.IsValid) throw new InvalidOperationException(valid.Message);

        string before = JsonSerializer.Serialize(new { action.Status, action.CompletionPct });
        action.Title = effectiveTitle;
        if (description is not null) action.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        action.CompletionPct = normStatus == ScoringCodes.PipActionCompleted ? 100m : Math.Round(completionPct, 1, MidpointRounding.AwayFromZero);
        action.Status = normStatus;
        if (dueDateUtc.HasValue) action.DueDateUtc = dueDateUtc.Value;
        if (notes is not null) action.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        action.CompletedAtUtc = normStatus == ScoringCodes.PipActionCompleted ? DateTimeOffset.UtcNow : null;
        pip.ModifiedAtUtc = DateTimeOffset.UtcNow;

        if (pip.Status == ScoringCodes.PipOpen && (action.CompletionPct > 0m || normStatus == ScoringCodes.PipActionInProgress))
            pip.Status = ScoringCodes.PipInProgress;

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("ImprovementPlan", pipId, "PIP_ACTION_UPDATED", actorUserId,
            before, JsonSerializer.Serialize(new { action.ActionId, action.Status, action.CompletionPct }), null);
        return action;
    }

    public async Task<ImprovementPlan> TransitionPipAsync(
        Guid pipId,
        string targetStatus,
        string? reason,
        string? closureOutcome,
        bool overrideIncompleteActions,
        string actorUserId,
        CancellationToken ct = default)
    {
        var pip = await _db.ImprovementPlans.FirstOrDefaultAsync(p => p.PipId == pipId, ct)
            ?? throw new KeyNotFoundException("PIP not found.");

        var actions = await _db.ImprovementPlanActions.AsNoTracking().Where(a => a.PipId == pipId).ToListAsync(ct);
        int incompleteCount = actions.Count(a =>
            a.Status != ScoringCodes.PipActionCompleted && a.Status != ScoringCodes.PipActionCancelled);

        var check = KpiAlertEvaluator.ValidatePipTransition(
            pip.Status, targetStatus, reason, closureOutcome, incompleteCount, overrideIncompleteActions);
        if (!check.IsValid) throw new InvalidOperationException(check.Message);

        string prevStatus = pip.Status;
        string tgt = targetStatus.Trim().ToUpperInvariant();
        var now = DateTimeOffset.UtcNow;

        pip.Status = tgt;
        pip.ModifiedAtUtc = now;
        if (tgt is ScoringCodes.PipClosed or ScoringCodes.PipCancelled)
        {
            pip.ClosureReason = reason?.Trim();
            pip.ClosureOutcome = string.IsNullOrWhiteSpace(closureOutcome)
                ? (tgt == ScoringCodes.PipCancelled ? ScoringCodes.PipOutcomeWithdrawn : ScoringCodes.PipOutcomeRemediated)
                : closureOutcome.Trim().ToUpperInvariant();
            pip.ClosedBy = actorUserId;
            pip.ClosedAtUtc = now;
        }
        else if (prevStatus is ScoringCodes.PipClosed or ScoringCodes.PipCancelled)
        {
            pip.ClosedBy = null;
            pip.ClosedAtUtc = null;
        }

        var empUserId = await _db.AspNetUserLinks.AsNoTracking()
            .Where(l => l.EmployeeId == pip.EmployeeId).Select(l => l.UserId).FirstOrDefaultAsync(ct);
        if (!string.IsNullOrWhiteSpace(empUserId))
        {
            _db.Notifications.Add(new Notification
            {
                NotificationId = Guid.NewGuid(),
                UserId = empUserId,
                Category = "PIP",
                Title = $"PIP Status Updated: {tgt}",
                Body = string.IsNullOrWhiteSpace(reason) ? $"Your improvement plan moved from {prevStatus} to {tgt}." : $"Status {prevStatus} → {tgt}. Note: {reason.Trim()}",
                LinkUrl = "/People/Pips",
                Channel = "INAPP",
                Priority = 2,
                IsRead = false,
                CreatedAtUtc = now,
                CorrelationId = Guid.NewGuid()
            });
        }

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("ImprovementPlan", pipId, $"PIP_{tgt}", actorUserId,
            JsonSerializer.Serialize(new { status = prevStatus }),
            JsonSerializer.Serialize(new { status = tgt, reason, pip.ClosureOutcome, overrideIncompleteActions }), null);
        return pip;
    }

    public async Task<object> GetPipDetailAsync(Guid pipId, CancellationToken ct = default)
    {
        var pip = await _db.ImprovementPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PipId == pipId, ct)
            ?? throw new KeyNotFoundException("PIP not found.");
        var actions = await _db.ImprovementPlanActions.AsNoTracking()
            .Where(a => a.PipId == pipId).OrderBy(a => a.DueDateUtc).ToListAsync(ct);
        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == pip.EmployeeId, ct);
        var mgr = pip.ManagerEmployeeId != Guid.Empty
            ? await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == pip.ManagerEmployeeId, ct)
            : null;
        var kpi = pip.KpiId.HasValue
            ? await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == pip.KpiId.Value, ct)
            : null;
        var audit = await _db.ScoreAuditTrails.AsNoTracking()
            .Where(a => a.EntityType == "ImprovementPlan" && a.EntityId == pipId)
            .OrderByDescending(a => a.EventSeq).Take(25)
            .Select(a => new { a.EventSeq, a.EventType, a.ActorUserId, a.AfterPayloadJson, a.CreatedAtUtc })
            .ToListAsync(ct);

        return new
        {
            pip,
            employeeName = emp?.FullNameEn ?? pip.EmployeeId.ToString(),
            employeeCode = emp?.HrExternalId,
            managerName = mgr?.FullNameEn ?? "Unassigned",
            kpiCode = kpi?.KpiCode,
            kpiName = kpi?.NameEn,
            progressPct = KpiAlertEvaluator.ComputePipProgressPct(actions),
            actions,
            audit
        };
    }

    // ---- Production Readiness & Operational Health ----
    public async Task<object> GetProductionReadinessAsync(CancellationToken ct = default)
    {
        var checks = new List<ReadinessCheckItem>();
        var now = DateTimeOffset.UtcNow;

        bool dbOk = false;
        try { dbOk = await _db.Database.CanConnectAsync(ct); } catch { dbOk = false; }
        checks.Add(new ReadinessCheckItem("Database", "DB_CONNECT", "SQL Server Connectivity",
            dbOk ? "PASS" : "FAIL",
            dbOk ? "Primary EPMS database is reachable." : "Cannot connect to primary SQL database.",
            dbOk ? null : "Verify ConnectionStrings:Agelgil / EpmsDb and SQL Server firewall."));

        int companyCount = await _db.LegalEntitys.AsNoTracking().CountAsync(ct);
        int branchCount = await _db.Branchs.AsNoTracking().CountAsync(b => b.IsActive, ct);
        int unitCount = await _db.OrganizationalUnits.AsNoTracking().CountAsync(u => u.IsActive, ct);
        int activeEmpCount = await _db.Employees.AsNoTracking().CountAsync(e => e.EmploymentStatus == "ACTIVE" || e.EmploymentStatus == "Active", ct);
        int totalEmpCount = await _db.Employees.AsNoTracking().CountAsync(ct);
        int orphanEmp = await _db.Employees.AsNoTracking().CountAsync(e => e.PrimaryUnitId == null, ct);

        checks.Add(new ReadinessCheckItem("Organization", "ORG_SETUP", "Company & Hierarchy Seeded",
            (companyCount > 0 && branchCount > 0 && unitCount > 0) ? "PASS" : "FAIL",
            $"{companyCount} legal entity(ies), {branchCount} active branch(es), {unitCount} active unit(s), {totalEmpCount} employee(s) ({activeEmpCount} active).",
            (companyCount > 0 && branchCount > 0 && unitCount > 0) ? null : "Complete Steps 1–3 in /Org/Setup."));

        checks.Add(new ReadinessCheckItem("Organization", "ORG_ORPHANS", "Employee Primary Unit Integrity",
            orphanEmp == 0 ? "PASS" : "WARN",
            orphanEmp == 0 ? "Every employee belongs to an organizational unit." : $"{orphanEmp} employee(s) lack a PrimaryUnitId assignment.",
            orphanEmp == 0 ? null : "Inspect /Org/Setup → Integrity Report and assign missing units."));

        int activeCycles = await _db.PlanningCycles.AsNoTracking().CountAsync(c => c.Status == ScoringCodes.CycleActive, ct);
        int lockedPeriods = await _db.FiscalPeriods.AsNoTracking().CountAsync(p => p.IsLocked, ct);
        int activeKpis = await _db.KPIs.AsNoTracking().CountAsync(k => k.Status != ScoringCodes.Inactive, ct);
        checks.Add(new ReadinessCheckItem("Planning", "PLAN_ACTIVE_CYCLE", "Active Planning Cycle & KPIs",
            (activeCycles > 0 && activeKpis > 0) ? "PASS" : "WARN",
            $"{activeCycles} active cycle(s), {activeKpis} active KPI(s), {lockedPeriods} locked fiscal period(s).",
            (activeCycles > 0 && activeKpis > 0) ? null : "Activate a planning cycle and publish approved KPIs."));

        int tamperFlags = await _db.EvidenceDocuments.AsNoTracking()
            .CountAsync(d => d.TamperStatus == "HASH_MISMATCH" || d.TamperStatus == "UNREADABLE" || d.TamperStatus == "FLAGGED", ct);
        checks.Add(new ReadinessCheckItem("Integrity", "EVD_TAMPER", "Evidence Custody Integrity",
            tamperFlags == 0 ? "PASS" : "FAIL",
            tamperFlags == 0 ? "Zero evidence hash mismatches or flagged custody items." : $"{tamperFlags} evidence document(s) flagged for tamper/hash mismatch.",
            tamperFlags == 0 ? null : "Investigate flagged documents in /Execution/EvidenceQueue."));

        int pendingOutbox = await _db.TransactionalOutboxes.AsNoTracking()
            .CountAsync(o => o.DispatchStatus == "NEW" || o.DispatchStatus == "FAILED", ct);
        int deadOutbox = await _db.TransactionalOutboxes.AsNoTracking()
            .CountAsync(o => o.DispatchStatus == "DEAD_LETTER", ct);
        checks.Add(new ReadinessCheckItem("Messaging", "OUTBOX_HEALTH", "Transactional Outbox Queue",
            deadOutbox > 0 ? "FAIL" : pendingOutbox > 50 ? "WARN" : "PASS",
            $"{pendingOutbox} pending/retrying event(s), {deadOutbox} dead-letter event(s).",
            deadOutbox > 0 ? "Review channel settings and use Retry Failed Outbox below." : null));

        string? smtpHost = await _db.SystemPolicies.AsNoTracking()
            .Where(p => p.PolicyKey == "Notify.Email.SmtpHost").Select(p => p.PolicyValueJson).FirstOrDefaultAsync(ct);
        bool smtpSet = !string.IsNullOrWhiteSpace(smtpHost?.Trim('"'));
        checks.Add(new ReadinessCheckItem("Messaging", "SMTP_CONFIG", "SMTP Email Transport",
            smtpSet ? "PASS" : "WARN",
            smtpSet ? "SMTP host policy is configured." : "Notify.Email.SmtpHost is not configured (in-app notifications still operate).",
            smtpSet ? null : "Configure Notify.Email.SmtpHost in /Admin/Settings for outbound email escalation."));

        string[] expectedJobs = { "JOB-01", "JOB-02", "JOB-03", "JOB-04", "JOB-05", "JOB-06", "JOB-07", "JOB-08", "JOB-09" };
        var latestRuns = await _db.JobRunLogs.AsNoTracking()
            .Where(r => expectedJobs.Contains(r.JobCode))
            .OrderByDescending(r => r.StartedAtUtc)
            .Take(200)
            .ToListAsync(ct);
        var jobStatuses = expectedJobs.Select(code =>
        {
            var last = latestRuns.FirstOrDefault(r => r.JobCode == code);
            return new
            {
                jobCode = code,
                status = last?.Status ?? "NEVER_RUN",
                lastRunUtc = last?.StartedAtUtc,
                completedAtUtc = last?.CompletedAtUtc,
                detail = last?.Detail
            };
        }).ToList();

        int failedJobs = jobStatuses.Count(j => j.status == "FAILED");
        checks.Add(new ReadinessCheckItem("Automation", "JOBS_HEALTH", "Quartz Background Jobs (JOB-01..09)",
            failedJobs > 0 ? "FAIL" : jobStatuses.All(j => j.status == "NEVER_RUN") ? "WARN" : "PASS",
            $"{jobStatuses.Count(j => j.status.StartsWith("COMPLETED"))} completed, {failedJobs} failed, {jobStatuses.Count(j => j.status == "NEVER_RUN")} never run.",
            failedJobs > 0 ? "Inspect failed run logs in /Admin/Jobs." : null));

        var alertPolicy = await GetTolerancePolicyAsync(ct);
        int alertRulesCount = await _db.AlertRules.AsNoTracking().CountAsync(r => r.IsActive, ct);
        checks.Add(new ReadinessCheckItem("Governance", "ALERTS_POLICY", "KPI Alert Tolerance Policy",
            KpiAlertEvaluator.ValidateTolerancePolicy(alertPolicy).IsValid ? "PASS" : "WARN",
            $"Critical < {alertPolicy.CriticalFloorPct:0.##}%, Watch < {alertPolicy.WatchFloorPct:0.##}%, Max Drop {alertPolicy.MaxPeriodDropPts:0.0} pts, {alertRulesCount} active custom rule(s).",
            null));

        var summary = KpiAlertEvaluator.EvaluateProductionReadiness(checks);
        return new
        {
            evaluatedAtUtc = now,
            summary,
            jobStatuses,
            outbox = new { pending = pendingOutbox, deadLetter = deadOutbox },
            totals = new { companies = companyCount, branches = branchCount, units = unitCount, employees = totalEmpCount, activeKpis, tamperFlags }
        };
    }

    public async Task<int> RetryFailedOutboxAsync(string actorUserId, CancellationToken ct = default)
    {
        var stuck = await _db.TransactionalOutboxes
            .Where(o => o.DispatchStatus == "FAILED" || o.DispatchStatus == "DEAD_LETTER")
            .Take(200)
            .ToListAsync(ct);
        foreach (var o in stuck)
        {
            o.DispatchStatus = "NEW";
            o.Attempts = 0;
            o.NextAttemptAtUtc = DateTimeOffset.UtcNow;
        }
        if (stuck.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
            await _audit.AppendAsync("TransactionalOutbox", Guid.Empty, "OUTBOX_MANUAL_RETRY", actorUserId,
                null, JsonSerializer.Serialize(new { requeuedCount = stuck.Count }), null);
        }
        return stuck.Count;
    }

    public async Task<int> MarkAllNotificationsReadAsync(string userId, CancellationToken ct = default)
    {
        var unread = await _db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        foreach (var n in unread) { n.IsRead = true; n.ReadAtUtc = now; }
        if (unread.Count > 0) await _db.SaveChangesAsync(ct);
        return unread.Count;
    }
}
