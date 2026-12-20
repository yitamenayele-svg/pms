namespace EPMS.Domain;

/// <summary>
/// Framework-neutral performance-management vocabulary (Master Instruction §3).
/// The calculation engine (EPMS.Application) works in these neutral terms; BSC labels
/// (Perspective, Strategic Objective, KPI, Scorecard) are presentation-layer terminology
/// mapped here — never hardcoded into the universal engine. This allows OKR / departmental /
/// hybrid methodologies to reuse the same scoring + aggregation without duplication.
/// </summary>
public static class MeasurementFrequencies
{
    public const string Daily = "DAILY";
    public const string Weekly = "WEEKLY";
    public const string Monthly = "MONTHLY";
    public const string Quarterly = "QUARTERLY";
    public const string Semiannual = "SEMIANNUAL";
    public const string Annual = "ANNUAL";
    public const string MilestoneBased = "MILESTONE_BASED";
    public const string CustomRange = "CUSTOM_RANGE";
    public const string EventBased = "EVENT_BASED";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Daily, Weekly, Monthly, Quarterly, Semiannual, Annual, MilestoneBased, CustomRange, EventBased
    };

    public static bool IsKnown(string? frequency)
        => string.IsNullOrWhiteSpace(frequency) || All.Contains(frequency);
}

/// <summary>
/// Neutral period hierarchy (Master Instruction §4): four quarters roll up to two semesters
/// (S1 = avg(Q1,Q2), S2 = avg(Q3,Q4)) and an annual score (ANN = avg(S1,S2)).
/// Mathematically equal to the 4-quarter mean when all quarters are present with equal weight;
/// missing quarters are handled explicitly by the rollup engine — never silently treated as 0 or 100.
/// N1 (nine-month) is retained as a legacy reporting period and is not part of the Q→S→ANN chain.
/// </summary>
public static class PeriodHierarchy
{
    public const string Q1 = "Q1", Q2 = "Q2", Q3 = "Q3", Q4 = "Q4";
    public const string S1 = "S1", S2 = "S2";
    public const string Annual = "ANN";

    public static readonly string[] Quarters = { Q1, Q2, Q3, Q4 };
    public static readonly string[] Semesters = { S1, S2 };
    public static readonly string[] AllCodes = { Q1, Q2, Q3, Q4, S1, S2, Annual };

    /// <summary>Direct children that feed <paramref name="code"/> in the rollup chain (empty for quarters).</summary>
    public static IReadOnlyList<string> ChildrenOf(string code) => code switch
    {
        S1 => new[] { Q1, Q2 },
        S2 => new[] { Q3, Q4 },
        Annual => new[] { S1, S2 },
        _ => Array.Empty<string>()
    };

    /// <summary>Parent code in the chain (null for ANN and unknown codes).</summary>
    public static string? ParentOf(string code) => code switch
    {
        Q1 or Q2 => S1,
        Q3 or Q4 => S2,
        S1 or S2 => Annual,
        _ => null
    };

    public static bool IsQuarter(string? code) => code is not null && Quarters.Contains(code);
    public static bool IsSemester(string? code) => code is not null && Semesters.Contains(code);
    public static bool IsAnnual(string? code) => string.Equals(code, Annual, StringComparison.OrdinalIgnoreCase);
}

/// <summary>BSC presentation term → framework-neutral domain term (Master Instruction §3 mapping).</summary>
public static class PerformanceConceptMap
{
    public static readonly IReadOnlyDictionary<string, string> BscToNeutral = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["BSC Perspective"] = "Performance Element Category",
        ["Strategic Objective"] = "Performance Objective",
        ["KPI"] = "Performance Measure",
        ["KPI Target"] = "Performance Target",
        ["Strategic Initiative"] = "Strategic Initiative",
        ["Strategic Map"] = "Performance Relationship Map",
        ["Scorecard"] = "Performance Review (scorecard view)",
        ["Planning Cycle"] = "Performance Plan",
        ["Fiscal Period"] = "Measurement / Evaluation Period",
        ["Performance Actual"] = "Actual Result",
        ["KPI Weight"] = "Performance Weight",
        ["Achievement %"] = "Achievement Rate",
        ["Cascading Link"] = "Performance Relationship",
        ["Consolidation"] = "Performance Aggregation"
    };

    /// <summary>Neutral term shown in API payloads alongside BSC labels so integrations stay methodology-agnostic.</summary>
    public static string NeutralFor(string bscTerm)
        => BscToNeutral.TryGetValue(bscTerm, out var neutral) ? neutral : bscTerm;
}
