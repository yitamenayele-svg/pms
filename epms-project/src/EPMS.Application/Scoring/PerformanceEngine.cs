using EPMS.Domain;

namespace EPMS.Application.Scoring;

/// <summary>Result of the neutral Q→S→ANN period rollup (Master Instruction §4/§6).</summary>
public sealed record PeriodRollupResult(
    IReadOnlyDictionary<string, decimal?> Scores,          // Q1..Q4, S1, S2, ANN (null = not computable / missing)
    IReadOnlyList<string> MissingQuarters,                  // quarters with no finalized score
    IReadOnlyList<string> IncompleteSemesters,              // semesters missing a child quarter (strict mode)
    bool IsComplete,                                        // all four quarters present
    decimal QuarterCompletenessPct);                        // present quarters / 4 × 100

/// <summary>
/// Framework-neutral performance calculations (Master Instruction §3/§4/§6/§7/§8).
/// BSC-specific persisted scoring (§11 ScoringEngine) is untouched; this layer adds the
/// period hierarchy, early-completion policy and cascade-graph safety that the BSC engine
/// deliberately did not own. All functions are pure and unit-testable.
/// </summary>
public static class PerformanceEngine
{
    /// <summary>
    /// S1=(Q1+Q2)/2, S2=(Q3+Q4)/2, ANN=(S1+S2)/2. Strict mode (default): a semester/year is null
    /// when any child is missing — missing is NEVER treated as 0 or 100 (§7). Partial mode averages
    /// the present children only and flags the semester as incomplete.
    /// </summary>
    public static PeriodRollupResult RollupQuarters(IReadOnlyDictionary<string, decimal?> quarterScores, bool allowPartial = false)
    {
        decimal? Get(string code) => quarterScores.TryGetValue(code, out var v) ? v : null;
        var missing = PeriodHierarchy.Quarters.Where(q => Get(q) is null).ToList();

        decimal? Average(string a, string b, out bool incomplete)
        {
            var va = Get(a); var vb = Get(b);
            incomplete = va is null || vb is null;
            if (va is not null && vb is not null) return (va.Value + vb.Value) / 2m;
            if (allowPartial)
            {
                if (va is not null) return va.Value;
                if (vb is not null) return vb.Value;
            }
            return null;
        }

        var s1 = Average(PeriodHierarchy.Q1, PeriodHierarchy.Q2, out var s1Incomplete);
        var s2 = Average(PeriodHierarchy.Q3, PeriodHierarchy.Q4, out var s2Incomplete);
        decimal? annual = null;
        var annualIncomplete = false;
        if (s1 is not null && s2 is not null) annual = (s1.Value + s2.Value) / 2m;
        else if (allowPartial)
        {
            annualIncomplete = true;
            if (s1 is not null) annual = s1.Value;
            else if (s2 is not null) annual = s2.Value;
        }

        var incompleteSems = new List<string>();
        if (s1Incomplete) incompleteSems.Add(PeriodHierarchy.S1);
        if (s2Incomplete) incompleteSems.Add(PeriodHierarchy.S2);
        if (annualIncomplete) incompleteSems.Add(PeriodHierarchy.Annual);

        var scores = new Dictionary<string, decimal?>
        {
            [PeriodHierarchy.Q1] = Get(PeriodHierarchy.Q1),
            [PeriodHierarchy.Q2] = Get(PeriodHierarchy.Q2),
            [PeriodHierarchy.Q3] = Get(PeriodHierarchy.Q3),
            [PeriodHierarchy.Q4] = Get(PeriodHierarchy.Q4),
            [PeriodHierarchy.S1] = s1,
            [PeriodHierarchy.S2] = s2,
            [PeriodHierarchy.Annual] = annual
        };

        return new PeriodRollupResult(
            scores,
            missing,
            incompleteSems,
            missing.Count == 0,
            (4 - missing.Count) * 100m / 4m);
    }

    /// <summary>
    /// Expected time-progress (%) of a target window at <paramref name="asOf"/> — distinguishes
    /// "scheduled completion" from "actual achievement" (§6). A one-week KPI finished early shows
    /// 100% achievement against ITS OWN target; its weight in the period aggregate stays the KPI's
    /// configured weight — period fulfilment is never inferred from a single short-duration KPI.
    /// </summary>
    public static decimal ExpectedProgressPct(DateTimeOffset targetStart, DateTimeOffset targetCompletion, DateTimeOffset asOf)
    {
        if (targetCompletion <= targetStart) return asOf >= targetCompletion ? 100m : 0m;
        if (asOf <= targetStart) return 0m;
        if (asOf >= targetCompletion) return 100m;
        var total = (decimal)(targetCompletion - targetStart).TotalDays;
        var elapsed = (decimal)(asOf - targetStart).TotalDays;
        return Math.Round(elapsed / total * 100m, 2);
    }

    /// <summary>Overdue = due date passed and not completed (§6). Completed-late is reported separately by callers.</summary>
    public static bool IsOverdue(DateTimeOffset dueDateUtc, DateTimeOffset? completedAtUtc, DateTimeOffset asOf)
        => completedAtUtc is null && asOf > dueDateUtc;

    /// <summary>
    /// Configurable early-completion bonus (§6): bonus = daysEarly × pctPerDay, capped at maxBonusPct.
    /// Returns 0 when the policy is disabled — the underlying achievement % is NEVER modified by the bonus;
    /// callers add it to the performance SCORE only, still bounded by the measure's CapPct at aggregation time.
    /// </summary>
    public static decimal EarlyCompletionBonus(DateTimeOffset dueDateUtc, DateTimeOffset? completedAtUtc, bool enabled, decimal pctPerDay, decimal maxBonusPct)
    {
        if (!enabled || completedAtUtc is null || pctPerDay <= 0m || maxBonusPct <= 0m) return 0m;
        if (completedAtUtc.Value >= dueDateUtc) return 0m;
        var daysEarly = (decimal)Math.Ceiling((dueDateUtc - completedAtUtc.Value).TotalDays);
        return Math.Min(daysEarly * pctPerDay, maxBonusPct);
    }

    /// <summary>Days late (positive) when completed after due; negative when early; null when not completed.</summary>
    public static decimal? CompletionVarianceDays(DateTimeOffset dueDateUtc, DateTimeOffset? completedAtUtc)
        => completedAtUtc is null ? null : (decimal)(completedAtUtc.Value - dueDateUtc).TotalDays;
}

/// <summary>
/// Parent→child objective graph safety (Master Instruction §8): prevents circular cascading,
/// self-links and duplicate active links before they reach persistence.
/// </summary>
public static class CascadeGraph
{
    /// <summary>
    /// True when adding edge parent→child would create a cycle, i.e. child can already reach parent
    /// through existing edges (child is an ancestor of parent), or parent == child.
    /// </summary>
    public static bool WouldCreateCycle(IReadOnlyList<(Guid Parent, Guid Child)> edges, Guid parent, Guid child)
    {
        if (parent == child) return true;
        // BFS from child following parent→child edges; reaching parent means child is an ancestor of parent.
        var adjacency = edges.GroupBy(e => e.Parent).ToDictionary(g => g.Key, g => g.Select(x => x.Child).ToList());
        var visited = new HashSet<Guid> { child };
        var queue = new Queue<Guid>();
        queue.Enqueue(child);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!adjacency.TryGetValue(current, out var nexts)) continue;
            foreach (var next in nexts)
            {
                if (next == parent) return true;
                if (visited.Add(next)) queue.Enqueue(next);
            }
        }
        return false;
    }

    /// <summary>True when an identical active parent→child edge already exists.</summary>
    public static bool IsDuplicate(IReadOnlyList<(Guid Parent, Guid Child)> edges, Guid parent, Guid child)
        => parent != child && edges.Any(e => e.Parent == parent && e.Child == child);
}
