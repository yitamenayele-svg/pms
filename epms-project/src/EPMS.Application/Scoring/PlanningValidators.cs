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

    public sealed record DefaultPerspectiveDef(string Code, string NameEn, decimal WeightPct, byte DisplayOrder);

    public sealed record GeneratedPeriodDef(
        string PeriodCode,
        string PeriodType,
        int SequenceNo,
        string LabelEn,
        DateTimeOffset StartDateUtc,
        DateTimeOffset EndDateUtc,
        byte MonthsFrom,
        byte MonthsTo);

    public sealed record WeightBalanceIssue(string Level, Guid? ParentId, string ParentLabel, decimal SumPct, decimal ExpectedPct, string Message);

    public sealed record PlanWeightBalanceResult(
        bool IsBalanced,
        decimal PerspectiveWeightSumPct,
        int PerspectivesCount,
        int ObjectivesChecked,
        int KpisChecked,
        IReadOnlyList<WeightBalanceIssue> Issues);

    public static readonly IReadOnlyList<DefaultPerspectiveDef> DefaultBscPerspectives = new[]
    {
        new DefaultPerspectiveDef("FIN", "Financial", 25m, 1),
        new DefaultPerspectiveDef("CUS", "Customer", 30m, 2),
        new DefaultPerspectiveDef("INT", "Internal Business Processes", 30m, 3),
        new DefaultPerspectiveDef("LRN", "Learning and Growth", 15m, 4)
    };

    /// <summary>
    /// Strict Phase 2 governance state machine:
    /// DRAFT -> SUBMITTED -> (UNDER_REVIEW ->) APPROVED -> ACTIVE -> CLOSED.
    /// Illegal direct jumps (DRAFT -> APPROVE, DRAFT -> ACTIVATE) are blocked.
    /// </summary>
    public static (bool Ok, string NextStatus, string? Error) ValidateCycleTransition(string currentStatus, string action)
    {
        string cur = (currentStatus ?? "DRAFT").Trim().ToUpperInvariant();
        string act = (action ?? "").Trim().ToUpperInvariant();
        return (cur, act) switch
        {
            ("DRAFT", "SUBMIT") => (true, "SUBMITTED", null),
            ("RETURNED", "SUBMIT") => (true, "SUBMITTED", null),
            ("SUBMITTED", "REVIEW") => (true, "UNDER_REVIEW", null),
            ("SUBMITTED", "APPROVE") => (true, "APPROVED", null),
            ("UNDER_REVIEW", "APPROVE") => (true, "APPROVED", null),
            ("SUBMITTED", "RETURN") => (true, "RETURNED", null),
            ("UNDER_REVIEW", "RETURN") => (true, "RETURNED", null),
            ("APPROVED", "ACTIVATE") => (true, "ACTIVE", null),
            ("ACTIVE", "CLOSE") => (true, "CLOSED", null),
            ("CLOSED", "REOPEN") => (true, "ACTIVE", null),
            _ => (false, cur, $"Cannot perform '{act}' on a plan in status '{cur}'. Follow the workflow: DRAFT → SUBMITTED → APPROVED → ACTIVE → CLOSED.")
        };
    }

    public static bool CanApproveWithSoD(string? submittedByUserId, string? approverUserId, bool allowAdminOverride = false)
    {
        if (string.IsNullOrWhiteSpace(submittedByUserId) || string.IsNullOrWhiteSpace(approverUserId))
            return true;
        if (!string.Equals(submittedByUserId.Trim(), approverUserId.Trim(), StringComparison.OrdinalIgnoreCase))
            return true;
        return allowAdminOverride;
    }

    public static bool WouldCreatePlanCycle(
        IEnumerable<(Guid CycleId, Guid? ParentCycleId)> existingEdges,
        Guid cycleId,
        Guid? newParentCycleId)
    {
        if (!newParentCycleId.HasValue || newParentCycleId.Value == Guid.Empty)
            return false;
        if (newParentCycleId.Value == cycleId)
            return true;

        var parentMap = existingEdges
            .Where(e => e.CycleId != Guid.Empty)
            .GroupBy(e => e.CycleId)
            .ToDictionary(g => g.Key, g => g.First().ParentCycleId);

        var visited = new HashSet<Guid> { cycleId };
        Guid? cursor = newParentCycleId;
        while (cursor.HasValue && cursor.Value != Guid.Empty)
        {
            if (!visited.Add(cursor.Value))
                return true;
            parentMap.TryGetValue(cursor.Value, out cursor);
        }
        return false;
    }

    public static IReadOnlyList<GeneratedPeriodDef> BuildFiscalPeriods(
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        string frequency)
    {
        if (endUtc <= startUtc)
            throw new InvalidOperationException("ERR_PERIOD_DATES: End date must be strictly after start date.");

        string freq = (frequency ?? ScoringCodes.FreqQuarterly).Trim().ToUpperInvariant();
        int count = freq switch
        {
            ScoringCodes.FreqMonthly => 12,
            ScoringCodes.FreqQuarterly => 4,
            ScoringCodes.FreqSemiAnnual => 2,
            ScoringCodes.FreqAnnual => 1,
            _ => throw new InvalidOperationException($"ERR_PERIOD_FREQ: Unsupported period frequency '{frequency}'. Use MONTHLY, QUARTERLY, SEMI_ANNUAL, or ANNUAL.")
        };

        string prefix = freq switch
        {
            ScoringCodes.FreqMonthly => "M",
            ScoringCodes.FreqQuarterly => "Q",
            ScoringCodes.FreqSemiAnnual => "H",
            _ => "FY"
        };

        int monthsPerPeriod = 12 / count;
        var results = new List<GeneratedPeriodDef>(count);
        var startDate = startUtc.UtcDateTime.Date;
        var finalDate = endUtc.UtcDateTime.Date;

        for (int i = 0; i < count; i++)
        {
            var pStart = i == 0
                ? new DateTimeOffset(startDate, TimeSpan.Zero)
                : results[i - 1].EndDateUtc.AddDays(1);

            DateTimeOffset pEnd;
            if (i == count - 1)
            {
                pEnd = new DateTimeOffset(finalDate, TimeSpan.Zero);
            }
            else
            {
                var candidate = startDate.AddMonths((i + 1) * monthsPerPeriod).AddDays(-1);
                if (candidate > finalDate) candidate = finalDate;
                if (candidate < pStart.UtcDateTime.Date) candidate = pStart.UtcDateTime.Date;
                pEnd = new DateTimeOffset(candidate, TimeSpan.Zero);
            }

            byte mFrom = (byte)(i * monthsPerPeriod + 1);
            byte mTo = (byte)((i + 1) * monthsPerPeriod);
            string code = count == 1 ? "ANNUAL" : $"{prefix}{i + 1:00}";
            string label = freq switch
            {
                ScoringCodes.FreqMonthly => $"Month {i + 1} ({pStart:MMM yyyy})",
                ScoringCodes.FreqQuarterly => $"Quarter {i + 1} ({pStart:MMM}–{pEnd:MMM yyyy})",
                ScoringCodes.FreqSemiAnnual => $"Half {i + 1} ({pStart:MMM}–{pEnd:MMM yyyy})",
                _ => $"Full Cycle ({pStart:MMM yyyy}–{pEnd:MMM yyyy})"
            };

            results.Add(new GeneratedPeriodDef(code, freq, i + 1, label, pStart, pEnd, mFrom, mTo));
        }

        return results;
    }

    public static PlanWeightBalanceResult EvaluatePlanWeightBalance(
        IEnumerable<(Guid PerspectiveId, string Code, string Name, decimal WeightPct, bool IsActive)> perspectives,
        IEnumerable<(Guid ObjectiveId, Guid PerspectiveId, string Code, string Title, decimal WeightPct)> objectives,
        IEnumerable<(Guid KpiId, Guid ObjectiveId, string Code, decimal WeightPct)> kpis,
        decimal tolerancePct = 0.01m)
    {
        var tol = Math.Max(0m, tolerancePct);
        var activePersps = perspectives.Where(p => p.IsActive).ToList();
        var objList = objectives.ToList();
        var kpiList = kpis.ToList();
        var issues = new List<WeightBalanceIssue>();

        decimal pSum = activePersps.Sum(p => p.WeightPct);
        if (activePersps.Count == 0)
        {
            issues.Add(new WeightBalanceIssue("PERSPECTIVE", null, "Plan", 0m, 100m,
                "No active BSC Perspectives are configured for this plan."));
        }
        else if (Math.Abs(pSum - 100m) > tol)
        {
            issues.Add(new WeightBalanceIssue("PERSPECTIVE", null, "Plan", pSum, 100m,
                $"Active BSC Perspective weights sum to {pSum:0.##}% (must equal 100% ± {tol:0.##}%)."));
        }

        int objChecked = 0;
        foreach (var p in activePersps)
        {
            var pObjs = objList.Where(o => o.PerspectiveId == p.PerspectiveId).ToList();
            if (pObjs.Count == 0) continue;
            objChecked += pObjs.Count;
            decimal oSum = pObjs.Sum(o => o.WeightPct);
            if (Math.Abs(oSum - 100m) > tol && Math.Abs(oSum - p.WeightPct) > tol)
            {
                issues.Add(new WeightBalanceIssue("OBJECTIVE", p.PerspectiveId, $"{p.Code} — {p.Name}", oSum, 100m,
                    $"Objectives under perspective '{p.Code} — {p.Name}' sum to {oSum:0.##}% (must equal 100% or perspective weight {p.WeightPct:0.##}%)."));
            }
        }

        int kpiChecked = 0;
        foreach (var o in objList)
        {
            var oKpis = kpiList.Where(k => k.ObjectiveId == o.ObjectiveId).ToList();
            if (oKpis.Count == 0) continue;
            kpiChecked += oKpis.Count;
            decimal kSum = oKpis.Sum(k => k.WeightPct);
            if (Math.Abs(kSum - 100m) > tol)
            {
                issues.Add(new WeightBalanceIssue("KPI", o.ObjectiveId, $"{o.Code} — {o.Title}", kSum, 100m,
                    $"KPIs under objective '{o.Code}' sum to {kSum:0.##}% (must equal 100% ± {tol:0.##}%)."));
            }
        }

        return new PlanWeightBalanceResult(
            issues.Count == 0,
            pSum,
            activePersps.Count,
            objChecked,
            kpiChecked,
            issues);
    }

    public static IReadOnlyList<string> ValidateObjectiveForSubmit(
        string? objectiveCode,
        string? titleEn,
        Guid perspectiveId,
        Guid ownerUnitId,
        decimal weightPct)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(objectiveCode)) errors.Add("Objective Code is required.");
        if (string.IsNullOrWhiteSpace(titleEn)) errors.Add("Objective Title (EN) is required.");
        if (perspectiveId == Guid.Empty) errors.Add("Balanced Scorecard Perspective is required.");
        if (ownerUnitId == Guid.Empty) errors.Add("Owner Organizational Unit is required.");
        if (weightPct <= 0m || weightPct > 100m) errors.Add("Weight % must be between 0.01 and 100.");
        return errors;
    }

    public static IReadOnlyList<string> ValidateKpiForSubmit(
        string? kpiCode,
        string? nameEn,
        Guid? perspectiveId,
        KpiValidator.KpiConfig config)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(kpiCode)) errors.Add("KPI Code is required.");
        if (string.IsNullOrWhiteSpace(nameEn)) errors.Add("KPI Name (EN) is required.");
        if (!perspectiveId.HasValue || perspectiveId.Value == Guid.Empty) errors.Add("BSC Perspective is required.");
        errors.AddRange(KpiValidator.Validate(config));
        return errors;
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
