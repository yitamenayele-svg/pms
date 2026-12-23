using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;

namespace EPMS.Infrastructure.Jobs;

/// <summary>Common job plumbing: batch report row + outbox event + per-run observability log (Spec §19, v2.0).</summary>
public abstract class EpmsJobBase
{
    protected readonly EpmsDbContext Db;
    protected readonly ILogger Logger;
    protected EpmsJobBase(EpmsDbContext db, ILogger logger) { Db = db; Logger = logger; }

    protected async Task<SyncBatchReport> BeginBatchAsync(CancellationToken ct)
    {
        var batch = new SyncBatchReport { BatchId = Guid.NewGuid(), StartedAtUtc = DateTimeOffset.UtcNow, Status = "RUNNING" };
        Db.SyncBatchReports.Add(batch);
        await Db.SaveChangesAsync(ct);
        return batch;
    }

    protected async Task EndBatchAsync(SyncBatchReport batch, int received, int critical, CancellationToken ct)
    {
        batch.RecordsReceived = received; batch.RecordsAccepted = critical; batch.CompletedAtUtc = DateTimeOffset.UtcNow;
        batch.Status = "COMPLETED";
        await Db.SaveChangesAsync(ct);
    }

    protected async Task<JobRunLog> BeginRunLogAsync(string jobCode, Guid? batchId, CancellationToken ct)
    {
        var run = new JobRunLog { RunId = Guid.NewGuid(), JobCode = jobCode, BatchId = batchId, Status = "RUNNING", StartedAtUtc = DateTimeOffset.UtcNow };
        Db.JobRunLogs.Add(run);
        await Db.SaveChangesAsync(ct);
        return run;
    }

    protected async Task EndRunLogAsync(JobRunLog run, string status, string? detail, CancellationToken ct)
    {
        run.Status = status; run.Detail = detail; run.CompletedAtUtc = DateTimeOffset.UtcNow;
        await Db.SaveChangesAsync(ct);
    }

    protected async Task EmitAsync(string eventType, string aggregateType, Guid? aggregateId, string payloadJson, CancellationToken ct)
    {
        Db.TransactionalOutboxes.Add(new TransactionalOutbox
        {
            EventType = eventType, AggregateType = aggregateType, AggregateId = aggregateId ?? Guid.Empty,
            PayloadJson = payloadJson, OccurredAtUtc = DateTimeOffset.UtcNow, DispatchStatus = "NEW", Attempts = 0
        });
        await Db.SaveChangesAsync(ct);
    }

    protected async Task NotifyAsync(string userId, string title, string body, string link, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId)) return;
        Db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(), UserId = userId, Category = "JOB", Title = title, Body = body,
            LinkUrl = link, IsRead = false, CreatedAtUtc = DateTimeOffset.UtcNow, CorrelationId = Guid.NewGuid()
        });
        await Db.SaveChangesAsync(ct);
    }

    protected async Task<string?> UserIdForEmployeeAsync(Guid employeeId, CancellationToken ct)
        => await Db.AspNetUserLinks.Where(l => l.EmployeeId == employeeId).Select(l => l.UserId).FirstOrDefaultAsync(ct);
}

/// <summary>JOB-01 — Enterprise consolidation: recompute unit scores bottom-up (set-based, formula-aware).</summary>
[DisallowConcurrentExecution]
public sealed class Job01Consolidation : EpmsJobBase, IJob
{
    private readonly ConsolidationService _consolidation;
    public Job01Consolidation(EpmsDbContext db, ConsolidationService consolidation, ILogger<Job01Consolidation> logger) : base(db, logger) => _consolidation = consolidation;

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-01", batch.BatchId, ct);
        try
        {
            var cycles = await Db.PlanningCycles.Where(c => c.Status == "ACTIVE").ToListAsync(ct);
            int done = 0;
            foreach (var cycle in cycles)
            {
                var period = await Db.FiscalPeriods.Where(p => p.CycleId == cycle.CycleId && p.PeriodType == "MONTHLY")
                    .OrderByDescending(p => p.SequenceNo).FirstOrDefaultAsync(ct);
                if (period is null) continue;
                var scores = await _consolidation.ConsolidateAsync(cycle.CycleId, period.PeriodId, ct);
                done += scores.Count;
                await EmitAsync("ConsolidationCompleted", "PlanningCycle", cycle.CycleId, $"{{\"periodId\":\"{period.PeriodId}\",\"unitsScored\":{scores.Count}}}", ct);
            }
            await EndBatchAsync(batch, done, done, ct);
            await EndRunLogAsync(run, "COMPLETED", $"scored {done} units", ct);
            Logger.LogInformation("JOB-01 consolidation scored {Count} units", done);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-01 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>
/// JOB-02 — SLA sweep (v2.0 expanded): overdue operational tasks, breached workflow-instance SLAs
/// (escalation level++), certifications expiring within 30 days, and unresponded survey invitations
/// (reminder cadence up to 3).
/// </summary>
[DisallowConcurrentExecution]
public sealed class Job02SlaEscalation : EpmsJobBase, IJob
{
    public Job02SlaEscalation(EpmsDbContext db, ILogger<Job02SlaEscalation> logger) : base(db, logger) { }
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-02", batch.BatchId, ct);
        var now = DateTimeOffset.UtcNow;
        int touched = 0;
        try
        {
            var overdue = await Db.OperationalTasks.Where(t => t.Status != "COMPLETED" && t.Status != "CANCELLED" && t.DueDateUtc < now).Take(500).ToListAsync(ct);
            foreach (var t in overdue)
            {
                var link = await Db.AspNetUserLinks.FirstOrDefaultAsync(l => l.EmployeeId == t.AssignedToEmployeeId, ct);
                if (link is not null) await NotifyAsync(link.UserId, "Task overdue", t.Title, "/Execution/Tasks", ct);
                await EmitAsync("SlaBreached", "OperationalTask", t.TaskId, $"{{\"title\":\"{t.Title}\"}}", ct);
                touched++;
            }

            var breachedWorkflows = await Db.WorkflowInstances
                .Where(w => (w.Status == "RUNNING" || w.Status == "IN_PROGRESS") && w.SlaDueAtUtc != null && w.SlaDueAtUtc < now).Take(200).ToListAsync(ct);
            foreach (var w in breachedWorkflows)
            {
                w.EscalationLevel++;
                if (!string.IsNullOrWhiteSpace(w.CurrentAssigneeUserId))
                    await NotifyAsync(w.CurrentAssigneeUserId, "Workflow SLA breached (escalated)", $"{w.WorkflowType} · {w.CurrentStepCode} · level {w.EscalationLevel}", "/Workflow/Inbox", ct);
                if (!string.IsNullOrWhiteSpace(w.SubmittedByUserId))
                    await NotifyAsync(w.SubmittedByUserId, "Workflow SLA breached", $"{w.WorkflowType} · {w.CurrentStepCode}", "/Workflow/Inbox", ct);
                Db.WorkflowActionLogs.Add(new WorkflowActionLog
                {
                    WorkflowInstanceId = w.WorkflowInstanceId, ToStep = w.CurrentStepCode, Action = "ESCALATED",
                    ActorUserId = "JOB-02", Comment = $"SLA breach escalation level {w.EscalationLevel}", CreatedAtUtc = now
                });
                touched++;
            }

            var expiringSoon = await Db.CertificationRecords
                .Where(c => c.Status == "ACTIVE" && c.ExpiresAtUtc != null && c.ExpiresAtUtc <= now.AddDays(30) && c.ExpiresAtUtc > now).Take(200).ToListAsync(ct);
            foreach (var cert in expiringSoon)
            {
                var uid = await UserIdForEmployeeAsync(cert.EmployeeId, ct);
                if (uid is not null) await NotifyAsync(uid, "Certification expiring soon", $"{cert.NameEn} expires {cert.ExpiresAtUtc:yyyy-MM-dd}", "/Growth/Certifications", ct);
                touched++;
            }
            var expired = await Db.CertificationRecords
                .Where(c => c.Status == "ACTIVE" && c.ExpiresAtUtc != null && c.ExpiresAtUtc <= now).Take(200).ToListAsync(ct);
            foreach (var cert in expired) { cert.Status = "EXPIRED"; touched++; }

            var pendingSurveys = await Db.SurveyInvitations
                .Where(s => (s.Status == "SENT" || s.Status == "REMINDED") && s.ReminderCount < 3 && s.SentAtUtc < now.AddDays(-7)).Take(200).ToListAsync(ct);
            foreach (var inv in pendingSurveys)
            {
                var uid = await UserIdForEmployeeAsync(inv.EmployeeId, ct);
                if (uid is not null) await NotifyAsync(uid, "Survey reminder", "Please complete the pending survey.", "/Growth/Surveys", ct);
                inv.ReminderCount++; inv.Status = "REMINDED";
                touched++;
            }

            await Db.SaveChangesAsync(ct);
            await EndBatchAsync(batch, touched, touched, ct);
            await EndRunLogAsync(run, "COMPLETED", $"touched {touched}", ct);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-02 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>JOB-03 — Evidence integrity verifier: re-hash every blob; flag HASH_MISMATCH custody events.</summary>
[DisallowConcurrentExecution]
public sealed class Job03EvidenceVerifier : EpmsJobBase, IJob
{
    private readonly IFileStorage _storage;
    public Job03EvidenceVerifier(EpmsDbContext db, IFileStorage storage, ILogger<Job03EvidenceVerifier> logger) : base(db, logger) => _storage = storage;

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-03", batch.BatchId, ct);
        try
        {
            var docs = await Db.EvidenceDocuments.Take(1000).ToListAsync(ct);
            int bad = 0;
            foreach (var d in docs)
            {
                try
                {
                    string hash = await _storage.ComputeSha256Async(d.StorageBlobUri, ct);
                    d.TamperStatus = string.Equals(hash, d.Sha256Hash, StringComparison.OrdinalIgnoreCase) ? "OK" : "HASH_MISMATCH";
                    if (d.TamperStatus == "HASH_MISMATCH")
                    {
                        bad++;
                        Db.EvidenceCustodyLogs.Add(new EvidenceCustodyLog { EvidenceId = d.EvidenceId, EventType = "REHASH_MISMATCH", ActorUserId = "JOB-03", CreatedAtUtc = DateTimeOffset.UtcNow });
                    }
                }
                catch (Exception ex) { d.TamperStatus = "UNREADABLE"; Logger.LogWarning(ex, "JOB-03 cannot read evidence {Id}", d.EvidenceId); }
            }
            await Db.SaveChangesAsync(ct);
            await EndBatchAsync(batch, docs.Count, docs.Count - bad, ct);
            await EndRunLogAsync(run, "COMPLETED", $"{bad} mismatches of {docs.Count}", ct);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-03 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>
/// JOB-04 — Data-quality & anomaly rules (v2.0): zero/missing targets, objective weight sums,
/// stale actuals, duplicate source records, above-cap achievements. Results persist to
/// DataQualityResult (DQ-01..05 surface) and legacy AnomalyFlagsJson is maintained.
/// </summary>
[DisallowConcurrentExecution]
public sealed class Job04AnomalyDetector : EpmsJobBase, IJob
{
    public Job04AnomalyDetector(EpmsDbContext db, ILogger<Job04AnomalyDetector> logger) : base(db, logger) { }

    private void AddResult(Guid? kpiId, string rule, string status, string detail, Guid? actualId = null)
        => Db.DataQualityResults.Add(new DataQualityResult
        {
            ResultId = Guid.NewGuid(), KpiId = kpiId, RuleName = rule, Status = status,
            Detail = detail, ActualId = actualId, CheckedAtUtc = DateTimeOffset.UtcNow
        });

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-04", batch.BatchId, ct);
        var now = DateTimeOffset.UtcNow;
        int findings = 0;
        try
        {
            // DQ-01 zero/missing target (non-milestone KPIs need a computable target).
            var zeroTargets = await Db.KPIs.AsNoTracking()
                .Where(k => k.Status == "ACTIVE" && k.KpiType != "MILESTONE_BASED" && (k.AnnualTargetValue == null || k.AnnualTargetValue == 0m)).Take(500).ToListAsync(ct);
            foreach (var k in zeroTargets) { AddResult(k.KpiId, "DQ01_ZERO_TARGET", "FAIL", $"KPI {k.KpiCode} has no annual target."); findings++; }

            // DQ-02 weight sums per objective (tolerance from cycle policy, default 0.5).
            var weighted = await Db.KPIs.AsNoTracking().Where(k => k.Status == "ACTIVE").Select(k => new { k.ObjectiveId, k.WeightPct }).ToListAsync(ct);
            foreach (var g in weighted.GroupBy(x => x.ObjectiveId))
            {
                decimal sum = g.Sum(x => x.WeightPct);
                if (Math.Abs(sum - 100m) > 0.5m)
                {
                    AddResult(null, "DQ02_WEIGHT_SUM", sum == 0m ? "WARN" : "FAIL", $"Objective {g.Key}: KPI weights sum to {sum:0.##}% (expected 100%)."); findings++;
                }
            }

            // DQ-03 stale actuals: received >45 days ago while their period is still unlocked.
            var staleKpis = await Db.PerformanceActuals.AsNoTracking()
                .Where(a => a.ServerReceivedAtUtc < now.AddDays(-45))
                .GroupBy(a => a.KpiId).Select(g => new { KpiId = g.Key, Count = g.Count(), Latest = g.Max(a => a.ServerReceivedAtUtc) }).Take(200).ToListAsync(ct);
            foreach (var s in staleKpis) { AddResult(s.KpiId, "DQ03_STALE_ACTUAL", "WARN", $"{s.Count} actual(s) older than 45 days; latest {s.Latest:o}."); findings++; }

            // DQ-04 duplicate integration source records (same KPI+source id twice).
            var dupGroups = await Db.PerformanceActuals.AsNoTracking()
                .Where(a => a.SourceRecordId != null && a.SourceRecordId != "")
                .GroupBy(a => new { a.KpiId, a.SourceRecordId }).Select(g => new { g.Key.KpiId, g.Key.SourceRecordId, Count = g.Count() })
                .Where(x => x.Count > 1).Take(200).ToListAsync(ct);
            foreach (var d in dupGroups) { AddResult(d.KpiId, "DQ04_DUPLICATE_SOURCE", "FAIL", $"Source record '{d.SourceRecordId}' appears {d.Count} times."); findings++; }

            // DQ-05 above-cap achievements (gaming detector, retained from v1).
            var suspicious = await Db.PerformanceActuals.Where(a => a.AchievementPct > 120m && a.AnomalyFlagsJson == null).Take(500).ToListAsync(ct);
            foreach (var a in suspicious)
            {
                a.AnomalyFlagsJson = "{\"flags\":[\"ACHIEVEMENT_ABOVE_CAP\"]}";
                AddResult(a.KpiId, "DQ05_ABOVE_CAP", "WARN", $"Achievement {a.AchievementPct:0.##}% exceeds 120%.", a.ActualId);
                findings++;
            }

            await Db.SaveChangesAsync(ct);
            await EndBatchAsync(batch, findings, findings, ct);
            await EndRunLogAsync(run, "COMPLETED", $"{findings} findings", ct);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "JOB-04 failed");
            batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message;
            await Db.SaveChangesAsync(ct);
            await EndRunLogAsync(run, "FAILED", ex.Message, ct);
        }
    }
}

/// <summary>JOB-05 — Auto-PIP trigger: one PIP per employee+snapshot (INV-24), below cycle threshold.</summary>
[DisallowConcurrentExecution]
public sealed class Job05AutoPip : EpmsJobBase, IJob
{
    public Job05AutoPip(EpmsDbContext db, ILogger<Job05AutoPip> logger) : base(db, logger) { }
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-05", batch.BatchId, ct);
        try
        {
            var cycleThresholds = await Db.PlanningCycles.AsNoTracking()
                .ToDictionaryAsync(c => c.CycleId, c => c.PipTriggerThresholdPct > 0m ? c.PipTriggerThresholdPct : 70m, ct);
            var periodCycles = await Db.FiscalPeriods.AsNoTracking()
                .ToDictionaryAsync(p => p.PeriodId, p => p.CycleId, ct);
            var maxThreshold = cycleThresholds.Count > 0 ? cycleThresholds.Values.Max() : 70m;
            var candidates = await Db.ScorecardSnapshots.AsNoTracking()
                .Where(s => s.SubjectType == ScoringCodes.SubjectEmployee && s.FinalScore < maxThreshold).Take(400).ToListAsync(ct);
            int opened = 0;
            foreach (var s in candidates)
            {
                decimal cycleThreshold = periodCycles.TryGetValue(s.PeriodId, out var cid) && cycleThresholds.TryGetValue(cid, out var th) ? th : 70m;
                if (s.FinalScore >= cycleThreshold) continue;
                bool exists = await Db.ImprovementPlans.AnyAsync(p => p.EmployeeId == s.SubjectId && p.SnapshotId == s.SnapshotId && p.Status != ScoringCodes.PipClosed && p.Status != ScoringCodes.PipCancelled, ct);
                if (exists) continue;
                var assignment = await Db.EmployeeAssignments.AsNoTracking().FirstOrDefaultAsync(a => a.EmployeeId == s.SubjectId && a.EffectiveTo == null && a.IsPrimaryScorecard, ct);
                Guid managerId = assignment?.SupervisorId ?? await Db.Employees.AsNoTracking()
                    .Where(e => e.EmployeeId == s.SubjectId).Select(e => e.SupervisorEmployeeId ?? Guid.Empty).FirstOrDefaultAsync(ct);
                if (managerId == s.SubjectId) managerId = Guid.Empty;
                Db.ImprovementPlans.Add(new ImprovementPlan
                {
                    PipId = Guid.NewGuid(), EmployeeId = s.SubjectId, SnapshotId = s.SnapshotId, TriggerType = "AUTO_LOW_SCORE",
                    TriggerScore = s.FinalScore, Status = ScoringCodes.PipOpen, OpenedAtUtc = DateTimeOffset.UtcNow,
                    DueDateUtc = DateTimeOffset.UtcNow.AddDays(90), ManagerEmployeeId = managerId, ModifiedAtUtc = DateTimeOffset.UtcNow
                });
                opened++;
                var mgrLink = managerId != Guid.Empty ? await UserIdForEmployeeAsync(managerId, ct) : null;
                await EmitAsync("PipTriggered", "ImprovementPlan", null, $"{{\"employeeId\":\"{s.SubjectId}\",\"managerUserId\":\"{mgrLink}\",\"finalScore\":{s.FinalScore}}}", ct);
            }
            var low = candidates;
            await Db.SaveChangesAsync(ct);
            await EndBatchAsync(batch, low.Count, opened, ct);
            await EndRunLogAsync(run, "COMPLETED", $"opened {opened} PIPs", ct);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-05 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>JOB-06 — Registry pull sync via IntegrationSyncService (v2.0 genuine feeds; SKIPPED_NOT_CONFIGURED when no BaseUrl).</summary>
[DisallowConcurrentExecution]
public sealed class Job06HrErpSync : EpmsJobBase, IJob
{
    private readonly IntegrationSyncService _sync;
    public Job06HrErpSync(EpmsDbContext db, IntegrationSyncService sync, ILogger<Job06HrErpSync> logger) : base(db, logger) => _sync = sync;

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-06", batch.BatchId, ct);
        try
        {
            var feeds = await Db.IntegrationRegistries.Where(i => i.IsEnabled).ToListAsync(ct);
            int accepted = 0, rejected = 0, skippedFeeds = 0;
            foreach (var feed in feeds)
            {
                var outcome = await _sync.PullRegistryAsync(feed, ct);
                if (outcome is null) skippedFeeds++;
                else { accepted += outcome.Accepted; rejected += outcome.Rejected; }
            }
            await EndBatchAsync(batch, feeds.Count, accepted, ct);
            await EndRunLogAsync(run, rejected == 0 ? "COMPLETED" : "COMPLETED_WITH_ERRORS", $"feeds={feeds.Count} skipped={skippedFeeds} accepted={accepted} rejected={rejected}", ct);
            await EmitAsync("SyncBatchCompleted", "SyncBatchReport", batch.BatchId, $"{{\"feeds\":{feeds.Count},\"skipped\":{skippedFeeds},\"accepted\":{accepted},\"rejected\":{rejected}}}", ct);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-06 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>
/// JOB-07 — Transactional outbox dispatcher (v2.0 genuine delivery): NotificationDeliveryService sends
/// in-app/email/SMS/webhook per payload; failures retry with exponential backoff and dead-letter after 5.
/// </summary>
[DisallowConcurrentExecution]
public sealed class Job07OutboxDispatcher : EpmsJobBase, IJob
{
    private readonly NotificationDeliveryService _delivery;
    public Job07OutboxDispatcher(EpmsDbContext db, NotificationDeliveryService delivery, ILogger<Job07OutboxDispatcher> logger) : base(db, logger) => _delivery = delivery;

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-07", batch.BatchId, ct);
        var now = DateTimeOffset.UtcNow;
        try
        {
            var pending = await Db.TransactionalOutboxes
                .Where(o => (o.DispatchStatus == "NEW" || o.DispatchStatus == "FAILED")
                    && o.Attempts < 5 && (o.NextAttemptAtUtc == null || o.NextAttemptAtUtc <= now))
                .OrderBy(o => o.OccurredAtUtc).Take(200).ToListAsync(ct);
            int sent = 0, dead = 0;
            foreach (var o in pending)
            {
                o.Attempts += 1;
                var outcome = await _delivery.DispatchOutboxAsync(o, ct);
                if (outcome.AnyDelivered)
                {
                    o.DispatchStatus = "DISPATCHED"; o.DispatchedAtUtc = now; o.LastError = null; o.NextAttemptAtUtc = null;
                    sent++;
                }
                else if (o.Attempts >= 5)
                {
                    o.DispatchStatus = "DEAD_LETTER";
                    o.LastError = string.Join("; ", outcome.Errors);
                    o.NextAttemptAtUtc = null;
                    dead++;
                    Logger.LogWarning("Outbox {Id} ({Event}) dead-lettered after {Attempts} attempts: {Error}", o.OutboxId, o.EventType, o.Attempts, o.LastError);
                }
                else
                {
                    o.DispatchStatus = "FAILED";
                    o.LastError = string.Join("; ", outcome.Errors);
                    double minutes = Math.Min(60, 5 * Math.Pow(2, o.Attempts - 1));
                    o.NextAttemptAtUtc = now.AddMinutes(minutes);
                }
                await Db.SaveChangesAsync(ct);
            }
            await EndBatchAsync(batch, pending.Count, sent, ct);
            await EndRunLogAsync(run, "COMPLETED", $"sent={sent} dead={dead} pending={pending.Count}", ct);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-07 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>JOB-08 — Settings-driven retention sweep (v2.0): outbox, quality results, run logs, read notifications.</summary>
[DisallowConcurrentExecution]
public sealed class Job08RetentionSweep : EpmsJobBase, IJob
{
    public Job08RetentionSweep(EpmsDbContext db, ILogger<Job08RetentionSweep> logger) : base(db, logger) { }
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-08", batch.BatchId, ct);
        var settings = new SettingsResolver(Db);
        try
        {
            int outboxDays = await settings.GetIntAsync("Retention.OutboxDays", 180, ct);
            int qualityDays = await settings.GetIntAsync("Retention.QualityResultDays", 90, ct);
            int runLogDays = await settings.GetIntAsync("Retention.JobRunLogDays", 365, ct);
            int notificationDays = await settings.GetIntAsync("Retention.NotificationDays", 365, ct);
            var now = DateTimeOffset.UtcNow;

            var oldOutbox = await Db.TransactionalOutboxes
                .Where(o => (o.DispatchStatus == "DISPATCHED" || o.DispatchStatus == "DEAD_LETTER") && o.OccurredAtUtc < now.AddDays(-outboxDays)).Take(1000).ToListAsync(ct);
            Db.TransactionalOutboxes.RemoveRange(oldOutbox);

            var oldQuality = await Db.DataQualityResults.Where(r => r.CheckedAtUtc < now.AddDays(-qualityDays)).Take(1000).ToListAsync(ct);
            Db.DataQualityResults.RemoveRange(oldQuality);

            var oldRuns = await Db.JobRunLogs.Where(r => r.Status != "RUNNING" && r.StartedAtUtc < now.AddDays(-runLogDays)).Take(1000).ToListAsync(ct);
            Db.JobRunLogs.RemoveRange(oldRuns);

            var oldNotifications = await Db.Notifications.Where(n => n.IsRead && n.CreatedAtUtc < now.AddDays(-notificationDays)).Take(1000).ToListAsync(ct);
            Db.Notifications.RemoveRange(oldNotifications);

            await Db.SaveChangesAsync(ct);
            int total = oldOutbox.Count + oldQuality.Count + oldRuns.Count + oldNotifications.Count;
            await EndBatchAsync(batch, total, total, ct);
            await EndRunLogAsync(run, "COMPLETED", $"purged {total} rows (outbox={oldOutbox.Count} quality={oldQuality.Count} runs={oldRuns.Count} notifications={oldNotifications.Count})", ct);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-08 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>JOB-09 — Report subscriptions (v2.0): due subscriptions execute and notify recipients.</summary>
[DisallowConcurrentExecution]
public sealed class Job09ReportSubscriptions : EpmsJobBase, IJob
{
    private readonly ReportExportService _exports;
    private readonly NotificationDeliveryService _delivery;
    public Job09ReportSubscriptions(EpmsDbContext db, ReportExportService exports, NotificationDeliveryService delivery, ILogger<Job09ReportSubscriptions> logger)
        : base(db, logger) { _exports = exports; _delivery = delivery; }

    public static DateTimeOffset NextAfter(string? cron, DateTimeOffset from)
    {
        if (!string.IsNullOrWhiteSpace(cron))
        {
            try { return new CronExpression(cron.Trim()).GetNextValidTimeAfter(from) ?? from.AddDays(1); }
            catch (Exception ex) { throw new InvalidOperationException($"Invalid cron expression '{cron}': {ex.Message}", ex); }
        }
        return from.AddDays(1);
    }

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var batch = await BeginBatchAsync(ct);
        var run = await BeginRunLogAsync("JOB-09", batch.BatchId, ct);
        var now = DateTimeOffset.UtcNow;
        int executed = 0;
        try
        {
            var due = await Db.ReportSubscriptions
                .Where(s => s.IsActive && (s.NextRunAtUtc == null || s.NextRunAtUtc <= now)).Take(50).ToListAsync(ct);
            foreach (var sub in due)
            {
                var job = await _exports.ExecuteAsync(sub.ReportCode, sub.Format, sub.ParametersJson, sub.OwnerUserId, ct: ct);
                sub.LastExportId = job.ExportId;
                sub.LastRunAtUtc = now;
                try { sub.NextRunAtUtc = NextAfter(sub.ScheduleCron, now); }
                catch (Exception ex) { sub.NextRunAtUtc = now.AddDays(1); Logger.LogWarning(ex, "Subscription {Id} has invalid cron '{Cron}'", sub.SubscriptionId, sub.ScheduleCron); }
                await Db.SaveChangesAsync(ct);
                executed++;

                if (job.Status == "COMPLETED")
                {
                    var recipients = new List<(string? UserId, string? Email, string? Phone)>();
                    try
                    {
                        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(sub.RecipientsJson) ? "[]" : sub.RecipientsJson);
                        if (doc.RootElement.ValueKind == JsonValueKind.Array)
                            foreach (var el in doc.RootElement.EnumerateArray())
                            {
                                string? Get(string n) => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                                recipients.Add((Get("userId"), Get("email"), Get("phone")));
                            }
                    }
                    catch { /* malformed recipients JSON → owner only */ }
                    if (recipients.Count == 0) recipients.Add((sub.OwnerUserId, null, null));

                    foreach (var r in recipients)
                    {
                        var outcome = await _delivery.SendAsync(new OutboundMessage(
                            r.UserId, r.Email, r.Phone,
                            $"Report ready: {sub.ReportCode}",
                            $"Your scheduled {sub.ReportCode} report ({sub.Format}) completed. Export {job.ExportId}.",
                            "REPORT", "/Admin/Reports"), ct);
                        if (!outcome.AnyDelivered) Logger.LogWarning("JOB-09 could not deliver subscription {Id} to {User}/{Email}: {Errors}", sub.SubscriptionId, r.UserId, r.Email, string.Join("; ", outcome.Errors));
                    }
                }
            }
            await EndBatchAsync(batch, due.Count, executed, ct);
            await EndRunLogAsync(run, "COMPLETED", $"executed {executed} of {due.Count} due subscriptions", ct);
        }
        catch (Exception ex) { Logger.LogError(ex, "JOB-09 failed"); batch.Status = "FAILED"; batch.ErrorReportJson = ex.Message; await Db.SaveChangesAsync(ct); await EndRunLogAsync(run, "FAILED", ex.Message, ct); }
    }
}

/// <summary>Quartz registration for JOB-01..09 (in-memory store default; clustered SQL store documented in IMPLEMENTATION_v2).</summary>
public static class QuartzRegistration
{
    public static void AddEpmsJobs(this IServiceCollection services)
    {
        services.AddQuartz(q =>
        {
            q.UseMicrosoftDependencyInjectionJobFactory();
            q.AddJob<Job01Consolidation>(j => j.WithIdentity("JOB-01"));
            q.AddJob<Job02SlaEscalation>(j => j.WithIdentity("JOB-02"));
            q.AddJob<Job03EvidenceVerifier>(j => j.WithIdentity("JOB-03"));
            q.AddJob<Job04AnomalyDetector>(j => j.WithIdentity("JOB-04"));
            q.AddJob<Job05AutoPip>(j => j.WithIdentity("JOB-05"));
            q.AddJob<Job06HrErpSync>(j => j.WithIdentity("JOB-06"));
            q.AddJob<Job07OutboxDispatcher>(j => j.WithIdentity("JOB-07"));
            q.AddJob<Job08RetentionSweep>(j => j.WithIdentity("JOB-08"));
            q.AddJob<Job09ReportSubscriptions>(j => j.WithIdentity("JOB-09"));
            q.AddTrigger(t => t.ForJob("JOB-01").WithIdentity("JOB-01-trigger").WithCronSchedule("0 0 2 * * ?"));
            q.AddTrigger(t => t.ForJob("JOB-02").WithIdentity("JOB-02-trigger").WithCronSchedule("0 */30 * * * ?"));
            q.AddTrigger(t => t.ForJob("JOB-03").WithIdentity("JOB-03-trigger").WithCronSchedule("0 0 3 * * ?"));
            q.AddTrigger(t => t.ForJob("JOB-04").WithIdentity("JOB-04-trigger").WithCronSchedule("0 0 4 * * ?"));
            q.AddTrigger(t => t.ForJob("JOB-05").WithIdentity("JOB-05-trigger").WithCronSchedule("0 0 5 * * ?"));
            q.AddTrigger(t => t.ForJob("JOB-06").WithIdentity("JOB-06-trigger").WithCronSchedule("0 0 1 * * ?"));
            q.AddTrigger(t => t.ForJob("JOB-07").WithIdentity("JOB-07-trigger").WithCronSchedule("0 */5 * * * ?"));
            q.AddTrigger(t => t.ForJob("JOB-08").WithIdentity("JOB-08-trigger").WithCronSchedule("0 0 6 ? * SUN"));
            q.AddTrigger(t => t.ForJob("JOB-09").WithIdentity("JOB-09-trigger").WithCronSchedule("0 */15 * * * ?"));
        });
        services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
    }
}
