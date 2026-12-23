using EPMS.Domain;

namespace EPMS.Application.Alerts;

public sealed record TolerancePolicy(
    decimal WatchFloorPct = 80m,
    decimal CriticalFloorPct = 70m,
    decimal MaxPeriodDropPts = -2.0m,
    bool AutoEmailEnabled = true,
    string CcExecutiveEmail = "yitamen.ayele@epss.gov.et",
    bool LiveMonitorEnabled = true);

public sealed record KpiAlertEvaluationInput(
    Guid KpiId,
    string KpiCode,
    string KpiName,
    string PerspectiveCode,
    string PerspectiveName,
    decimal? CurrentScorePct,
    decimal? PreviousScorePct,
    decimal? TargetValue,
    decimal? ActualValue,
    string UnitOfMeasure,
    Guid? OwnerEmployeeId,
    string? OwnerName,
    string? OwnerEmail,
    Guid? OwnerUnitId,
    string? OwnerUnitName,
    Guid? PeriodId,
    string? PeriodCode);

public sealed record KpiBreachEvaluation(
    Guid KpiId,
    string KpiCode,
    string KpiName,
    string PerspectiveCode,
    string PerspectiveName,
    string Severity,
    string RuleCode,
    decimal ScorePct,
    decimal? PreviousScorePct,
    decimal? PeriodDeltaPts,
    decimal ToleranceThreshold,
    decimal DeviationPts,
    decimal? TargetValue,
    decimal? ActualValue,
    string UnitOfMeasure,
    Guid? OwnerEmployeeId,
    string? OwnerName,
    string? OwnerEmail,
    Guid? OwnerUnitId,
    string? OwnerUnitName,
    Guid? PeriodId,
    string? PeriodCode,
    string Summary);

public sealed record ReadinessCheckItem(
    string Category,
    string CheckCode,
    string Title,
    string Status, // PASS | WARN | FAIL
    string Detail,
    string? Remediation);

public sealed record ProductionReadinessSummary(
    decimal ReadinessScorePct,
    string OverallStatus, // READY | READY_WITH_WARNINGS | NOT_READY
    int PassedCount,
    int WarningCount,
    int FailedCount,
    IReadOnlyList<ReadinessCheckItem> Checks);

public sealed record ValidationOutcome(bool IsValid, string? ErrorCode = null, string? Message = null)
{
    public static ValidationOutcome Ok() => new(true);
    public static ValidationOutcome Fail(string code, string message) => new(false, code, message);
}

/// <summary>
/// Pure, unit-testable Phase 6 evaluator porting KPI tolerance alert rules from
/// kpiAlertEngine.ts alongside governed PIP lifecycle &amp; production readiness checks.
/// </summary>
public static class KpiAlertEvaluator
{
    public const string RuleCriticalFloor = "CRITICAL_FLOOR";
    public const string RuleWatchFloor = "WATCH_FLOOR";
    public const string RulePeriodRegression = "PERIOD_REGRESSION";

    private static readonly HashSet<string> ValidPipStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ScoringCodes.PipOpen, ScoringCodes.PipInProgress, ScoringCodes.PipUnderReview,
        ScoringCodes.PipClosed, ScoringCodes.PipCancelled
    };

    private static readonly HashSet<string> ValidPipActionStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ScoringCodes.PipActionOpen, ScoringCodes.PipActionInProgress,
        ScoringCodes.PipActionCompleted, ScoringCodes.PipActionCancelled
    };

    private static readonly HashSet<string> ValidClosureOutcomes = new(StringComparer.OrdinalIgnoreCase)
    {
        ScoringCodes.PipOutcomeRemediated, ScoringCodes.PipOutcomeExtended,
        ScoringCodes.PipOutcomeEscalated, ScoringCodes.PipOutcomeWithdrawn
    };

    public static ValidationOutcome ValidateTolerancePolicy(TolerancePolicy policy)
    {
        if (policy.CriticalFloorPct < 0m || policy.CriticalFloorPct > 100m)
            return ValidationOutcome.Fail("ERR_INVALID_POLICY", "Critical floor must be between 0% and 100%.");
        if (policy.WatchFloorPct < 0m || policy.WatchFloorPct > 100m)
            return ValidationOutcome.Fail("ERR_INVALID_POLICY", "Watch floor must be between 0% and 100%.");
        if (policy.CriticalFloorPct >= policy.WatchFloorPct)
            return ValidationOutcome.Fail("ERR_INVALID_POLICY", "Critical floor must be strictly lower than Watch floor.");
        if (policy.MaxPeriodDropPts > 0m || policy.MaxPeriodDropPts < -100m)
            return ValidationOutcome.Fail("ERR_INVALID_POLICY", "Max period regression drop must be between -100 and 0 points.");
        return ValidationOutcome.Ok();
    }

    public static decimal? ComputePeriodDelta(decimal? currentScorePct, decimal? previousScorePct)
    {
        if (!currentScorePct.HasValue || !previousScorePct.HasValue) return null;
        return Math.Round(currentScorePct.Value - previousScorePct.Value, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Evaluates one KPI against policy thresholds. Returns null if the KPI is unscored
    /// or within acceptable tolerance bands. Never fabricates missing scores.
    /// </summary>
    public static KpiBreachEvaluation? EvaluateKpiTolerance(KpiAlertEvaluationInput input, TolerancePolicy policy)
    {
        if (!input.CurrentScorePct.HasValue) return null;

        decimal score = Math.Round(input.CurrentScorePct.Value, 1, MidpointRounding.AwayFromZero);
        decimal? delta = ComputePeriodDelta(input.CurrentScorePct, input.PreviousScorePct);

        if (score < policy.CriticalFloorPct)
        {
            decimal dev = Math.Round(score - policy.CriticalFloorPct, 1, MidpointRounding.AwayFromZero);
            return new KpiBreachEvaluation(
                input.KpiId, input.KpiCode, input.KpiName, input.PerspectiveCode, input.PerspectiveName,
                ScoringCodes.AlertSeverityCritical, RuleCriticalFloor, score, input.PreviousScorePct, delta,
                policy.CriticalFloorPct, dev, input.TargetValue, input.ActualValue, input.UnitOfMeasure,
                input.OwnerEmployeeId, input.OwnerName, input.OwnerEmail, input.OwnerUnitId, input.OwnerUnitName,
                input.PeriodId, input.PeriodCode,
                $"{input.KpiCode} dropped to {score:0.0}% ({dev:0.0} pts below {policy.CriticalFloorPct:0.##}% critical floor).");
        }

        if (score < policy.WatchFloorPct)
        {
            decimal dev = Math.Round(score - policy.WatchFloorPct, 1, MidpointRounding.AwayFromZero);
            return new KpiBreachEvaluation(
                input.KpiId, input.KpiCode, input.KpiName, input.PerspectiveCode, input.PerspectiveName,
                ScoringCodes.AlertSeverityWarning, RuleWatchFloor, score, input.PreviousScorePct, delta,
                policy.WatchFloorPct, dev, input.TargetValue, input.ActualValue, input.UnitOfMeasure,
                input.OwnerEmployeeId, input.OwnerName, input.OwnerEmail, input.OwnerUnitId, input.OwnerUnitName,
                input.PeriodId, input.PeriodCode,
                $"{input.KpiCode} is at {score:0.0}% ({dev:0.0} pts below {policy.WatchFloorPct:0.##}% watch band).");
        }

        if (delta.HasValue && delta.Value <= policy.MaxPeriodDropPts)
        {
            return new KpiBreachEvaluation(
                input.KpiId, input.KpiCode, input.KpiName, input.PerspectiveCode, input.PerspectiveName,
                ScoringCodes.AlertSeverityWarning, RulePeriodRegression, score, input.PreviousScorePct, delta,
                policy.MaxPeriodDropPts, delta.Value, input.TargetValue, input.ActualValue, input.UnitOfMeasure,
                input.OwnerEmployeeId, input.OwnerName, input.OwnerEmail, input.OwnerUnitId, input.OwnerUnitName,
                input.PeriodId, input.PeriodCode,
                $"{input.KpiCode} declined by {delta.Value:0.0} pts period-over-period (max allowed {policy.MaxPeriodDropPts:0.0} pts).");
        }

        return null;
    }

    public static string BuildAlertNotificationTitle(KpiBreachEvaluation breach)
        => $"{(breach.Severity == ScoringCodes.AlertSeverityCritical ? "Critical" : "Tolerance")} Breach: {breach.KpiCode} ({breach.ScorePct:0.0}%)";

    public static string BuildAlertNotificationBody(KpiBreachEvaluation breach, TolerancePolicy policy)
    {
        string ruleText = breach.RuleCode switch
        {
            RuleCriticalFloor => $"Critical Floor (< {breach.ToleranceThreshold:0.##}%)",
            RuleWatchFloor => $"Watch Tolerance (< {breach.ToleranceThreshold:0.##}%)",
            _ => $"Period Regression (<= {breach.ToleranceThreshold:0.0} pts)"
        };
        string deltaText = breach.PeriodDeltaPts.HasValue
            ? $" | Period Delta: {(breach.PeriodDeltaPts.Value >= 0 ? "+" : "")}{breach.PeriodDeltaPts.Value:0.0} pts"
            : string.Empty;
        string actualText = breach.ActualValue.HasValue && breach.TargetValue.HasValue
            ? $" | Actual {breach.ActualValue.Value:0.##} vs Target {breach.TargetValue.Value:0.##} {breach.UnitOfMeasure}"
            : string.Empty;
        string dispatchNote = policy.AutoEmailEnabled && !string.IsNullOrWhiteSpace(breach.OwnerEmail)
            ? $" Escalation queued for {breach.OwnerEmail}."
            : " In-app alert logged.";
        return $"{ruleText}: {breach.Summary}{actualText}{deltaText}.{dispatchNote}";
    }

    public static ValidationOutcome ValidatePipCreate(Guid employeeId, decimal triggerScore, DateTimeOffset openedAtUtc, DateTimeOffset dueDateUtc)
    {
        if (employeeId == Guid.Empty)
            return ValidationOutcome.Fail("ERR_PIP_EMPLOYEE", "A valid employee must be selected for the PIP.");
        if (triggerScore < 0m || triggerScore > 200m)
            return ValidationOutcome.Fail("ERR_PIP_SCORE", "Trigger score must be between 0% and 200%.");
        if (dueDateUtc <= openedAtUtc)
            return ValidationOutcome.Fail("ERR_PIP_DUE_DATE", "Target closure date must be after the opening date.");
        return ValidationOutcome.Ok();
    }

    public static ValidationOutcome ValidatePipTransition(
        string currentStatus,
        string targetStatus,
        string? reason,
        string? closureOutcome,
        int incompleteActionCount,
        bool overrideIncompleteActions)
    {
        string cur = (currentStatus ?? string.Empty).Trim().ToUpperInvariant();
        string tgt = (targetStatus ?? string.Empty).Trim().ToUpperInvariant();

        if (!ValidPipStatuses.Contains(tgt))
            return ValidationOutcome.Fail("ERR_PIP_STATUS", $"Unsupported PIP status '{targetStatus}'.");

        if (cur == tgt)
            return ValidationOutcome.Fail("ERR_PIP_NOOP", $"PIP is already in status '{cur}'.");

        bool allowed = (cur, tgt) switch
        {
            (ScoringCodes.PipOpen, ScoringCodes.PipInProgress) => true,
            (ScoringCodes.PipOpen, ScoringCodes.PipUnderReview) => true,
            (ScoringCodes.PipOpen, ScoringCodes.PipCancelled) => true,
            (ScoringCodes.PipInProgress, ScoringCodes.PipUnderReview) => true,
            (ScoringCodes.PipInProgress, ScoringCodes.PipClosed) => true,
            (ScoringCodes.PipInProgress, ScoringCodes.PipCancelled) => true,
            (ScoringCodes.PipUnderReview, ScoringCodes.PipInProgress) => true,
            (ScoringCodes.PipUnderReview, ScoringCodes.PipClosed) => true,
            (ScoringCodes.PipUnderReview, ScoringCodes.PipCancelled) => true,
            (ScoringCodes.PipClosed, ScoringCodes.PipInProgress) => true, // justified reopen
            (ScoringCodes.PipCancelled, ScoringCodes.PipOpen) => true, // justified reopen
            _ => false
        };

        if (!allowed)
            return ValidationOutcome.Fail("ERR_PIP_TRANSITION", $"Transition from '{cur}' to '{tgt}' is not permitted.");

        bool needsReason = tgt is ScoringCodes.PipClosed or ScoringCodes.PipCancelled
            || (cur is ScoringCodes.PipClosed or ScoringCodes.PipCancelled)
            || (cur == ScoringCodes.PipUnderReview && tgt == ScoringCodes.PipInProgress);

        if (needsReason && string.IsNullOrWhiteSpace(reason))
            return ValidationOutcome.Fail("ERR_PIP_REASON_REQUIRED", $"A justification note is required when moving a PIP from '{cur}' to '{tgt}'.");
        if (needsReason && reason!.Trim().Length < 5)
            return ValidationOutcome.Fail("ERR_PIP_REASON_SHORT", "Justification note must be at least 5 characters.");

        if (tgt == ScoringCodes.PipClosed)
        {
            if (!string.IsNullOrWhiteSpace(closureOutcome) && !ValidClosureOutcomes.Contains(closureOutcome))
                return ValidationOutcome.Fail("ERR_PIP_OUTCOME", $"Invalid closure outcome '{closureOutcome}'.");
            if (incompleteActionCount > 0 && !overrideIncompleteActions)
                return ValidationOutcome.Fail("ERR_PIP_INCOMPLETE_ACTIONS",
                    $"{incompleteActionCount} remediation action(s) are still incomplete. Complete them or enable executive override with justification.");
        }

        return ValidationOutcome.Ok();
    }

    public static ValidationOutcome ValidatePipAction(string title, decimal completionPct, string status)
    {
        if (string.IsNullOrWhiteSpace(title))
            return ValidationOutcome.Fail("ERR_PIP_ACTION_TITLE", "Action milestone title is required.");
        if (completionPct < 0m || completionPct > 100m)
            return ValidationOutcome.Fail("ERR_PIP_ACTION_PCT", "Completion percentage must be between 0% and 100%.");
        if (!ValidPipActionStatuses.Contains(status))
            return ValidationOutcome.Fail("ERR_PIP_ACTION_STATUS", $"Unsupported action status '{status}'.");
        return ValidationOutcome.Ok();
    }

    public static decimal ComputePipProgressPct(IEnumerable<ImprovementPlanAction> actions)
    {
        var list = actions.Where(a => !string.Equals(a.Status, ScoringCodes.PipActionCancelled, StringComparison.OrdinalIgnoreCase)).ToList();
        if (list.Count == 0) return 0m;
        return Math.Round(list.Average(a => Math.Clamp(a.CompletionPct, 0m, 100m)), 1, MidpointRounding.AwayFromZero);
    }

    public static ProductionReadinessSummary EvaluateProductionReadiness(IEnumerable<ReadinessCheckItem> checks)
    {
        var list = checks.ToList();
        int passed = list.Count(c => c.Status == "PASS");
        int warns = list.Count(c => c.Status == "WARN");
        int failed = list.Count(c => c.Status == "FAIL");
        decimal score = list.Count == 0
            ? 0m
            : Math.Round(((passed * 1.0m) + (warns * 0.5m)) / list.Count * 100m, 1, MidpointRounding.AwayFromZero);
        string overall = failed > 0 ? "NOT_READY" : warns > 0 ? "READY_WITH_WARNINGS" : "READY";
        return new ProductionReadinessSummary(score, overall, passed, warns, failed, list);
    }
}
