namespace EPMS.Application.Analytics;

public sealed record AnalyticsValidationResult(bool IsValid, string ErrorCode, string? ErrorMessage)
{
    public static AnalyticsValidationResult Ok() => new(true, string.Empty, null);
    public static AnalyticsValidationResult Fail(string code, string message) => new(false, code, message);
}

public sealed record RankedUnitMetric(
    int Rank,
    Guid UnitId,
    string UnitCode,
    string UnitName,
    decimal FinalScore,
    int FinalRating,
    decimal CompletenessPct,
    decimal VarianceVsMean,
    decimal? PriorPeriodDelta,
    string Band,
    int SnapshotVersion,
    bool IsWaivedCompleteness);

public sealed record RagBandSummary(
    string Band,
    string Label,
    int Count,
    decimal SharePct);

public sealed record PeriodTrendPoint(
    Guid PeriodId,
    string PeriodCode,
    string Label,
    int SequenceNo,
    decimal? AvgScore,
    decimal? CompletenessPct,
    decimal? DeltaVsPrior,
    int FinalizedCount);

/// <summary>
/// Pure, unit-testable Phase 5 analytics calculation and report governance helper.
/// Guarantees null-safe aggregation (never fabricates fake scores for unscored entities),
/// deterministic tie-aware ranking, RAG bucketing, and report parameter validation.
/// </summary>
public static class ExecutiveAnalyticsCalculator
{
    public const decimal ExceedingThreshold = 90m;
    public const decimal OnTrackThreshold = 80m;
    public const decimal WatchThreshold = 70m;

    private static readonly HashSet<string> SupportedReportCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "RPT-01", "RPT-02", "RPT-03", "RPT-04", "RPT-05", "RPT-06",
        "RPT-07", "RPT-08", "RPT-09", "RPT-10", "RPT-11", "RPT-12"
    };

    private static readonly HashSet<string> SupportedExportFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        "CSV", "XLSX", "HTML", "PDF"
    };

    public static string ClassifyRagBand(decimal? scorePct)
    {
        if (!scorePct.HasValue) return "UNSCORED";
        var v = scorePct.Value;
        if (v >= ExceedingThreshold) return "EXCEEDING";
        if (v >= OnTrackThreshold) return "ON_TRACK";
        if (v >= WatchThreshold) return "WATCH";
        return "CRITICAL";
    }

    public static decimal? ComputeDelta(decimal? current, decimal? prior)
    {
        if (!current.HasValue || !prior.HasValue) return null;
        return Math.Round(current.Value - prior.Value, 2);
    }

    public static decimal? ComputeWeightedAverage(IEnumerable<(decimal? Score, decimal Weight)> items)
    {
        decimal weighted = 0m;
        decimal weightSum = 0m;
        foreach (var (score, weight) in items)
        {
            if (!score.HasValue || weight <= 0m) continue;
            weighted += score.Value * weight;
            weightSum += weight;
        }
        return weightSum <= 0m ? null : Math.Round(weighted / weightSum, 2);
    }

    public static IReadOnlyList<RagBandSummary> BuildRagDistribution(IEnumerable<decimal?> scores)
    {
        var list = scores.ToList();
        int total = list.Count;
        decimal Share(int c) => total == 0 ? 0m : Math.Round(c * 100m / total, 1);

        int exc = list.Count(s => ClassifyRagBand(s) == "EXCEEDING");
        int on = list.Count(s => ClassifyRagBand(s) == "ON_TRACK");
        int wat = list.Count(s => ClassifyRagBand(s) == "WATCH");
        int cri = list.Count(s => ClassifyRagBand(s) == "CRITICAL");
        int uns = list.Count(s => ClassifyRagBand(s) == "UNSCORED");

        return new[]
        {
            new RagBandSummary("EXCEEDING", "Exceeding (≥90%)", exc, Share(exc)),
            new RagBandSummary("ON_TRACK", "On Track (80–89.9%)", on, Share(on)),
            new RagBandSummary("WATCH", "Watch (70–79.9%)", wat, Share(wat)),
            new RagBandSummary("CRITICAL", "Critical (<70%)", cri, Share(cri)),
            new RagBandSummary("UNSCORED", "Unscored", uns, Share(uns))
        };
    }

    public static IReadOnlyList<RankedUnitMetric> RankUnits(
        IEnumerable<(Guid UnitId, string UnitCode, string UnitName, decimal FinalScore, int FinalRating, decimal CompletenessPct, decimal? PriorScore, int SnapshotVersion, bool IsWaived)> units)
    {
        var ordered = units
            .OrderByDescending(u => u.FinalScore)
            .ThenByDescending(u => u.CompletenessPct)
            .ThenBy(u => u.UnitCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ordered.Count == 0) return Array.Empty<RankedUnitMetric>();

        decimal mean = Math.Round(ordered.Average(u => u.FinalScore), 2);
        var result = new List<RankedUnitMetric>(ordered.Count);

        int rank = 0;
        decimal? prevScore = null;
        for (int i = 0; i < ordered.Count; i++)
        {
            var u = ordered[i];
            if (prevScore is null || u.FinalScore != prevScore.Value)
                rank = i + 1;
            prevScore = u.FinalScore;

            result.Add(new RankedUnitMetric(
                Rank: rank,
                UnitId: u.UnitId,
                UnitCode: u.UnitCode,
                UnitName: u.UnitName,
                FinalScore: Math.Round(u.FinalScore, 2),
                FinalRating: u.FinalRating,
                CompletenessPct: Math.Round(u.CompletenessPct, 1),
                VarianceVsMean: Math.Round(u.FinalScore - mean, 2),
                PriorPeriodDelta: ComputeDelta(u.FinalScore, u.PriorScore),
                Band: ClassifyRagBand(u.FinalScore),
                SnapshotVersion: u.SnapshotVersion,
                IsWaivedCompleteness: u.IsWaived));
        }

        return result;
    }

    public static IReadOnlyList<PeriodTrendPoint> BuildTrendSeries(
        IEnumerable<(Guid PeriodId, string PeriodCode, string Label, int SequenceNo, decimal? AvgScore, decimal? CompletenessPct, int FinalizedCount)> points)
    {
        var ordered = points.OrderBy(p => p.SequenceNo).ToList();
        var output = new List<PeriodTrendPoint>(ordered.Count);
        decimal? lastScored = null;

        foreach (var p in ordered)
        {
            var avg = p.AvgScore.HasValue ? Math.Round(p.AvgScore.Value, 2) : (decimal?)null;
            var comp = p.CompletenessPct.HasValue ? Math.Round(p.CompletenessPct.Value, 1) : (decimal?)null;
            var delta = ComputeDelta(avg, lastScored);
            if (avg.HasValue) lastScored = avg;

            output.Add(new PeriodTrendPoint(p.PeriodId, p.PeriodCode, p.Label, p.SequenceNo, avg, comp, delta, p.FinalizedCount));
        }

        return output;
    }

    public static AnalyticsValidationResult ValidateReportRequest(string? reportCode, string? format, int take)
    {
        if (string.IsNullOrWhiteSpace(reportCode) || !SupportedReportCodes.Contains(reportCode.Trim()))
            return AnalyticsValidationResult.Fail(
                "ERR_INVALID_REPORT_CODE",
                $"Unsupported report code '{reportCode}'. Expected RPT-01 through RPT-12.");

        if (!string.IsNullOrWhiteSpace(format) && !SupportedExportFormats.Contains(format.Trim()))
            return AnalyticsValidationResult.Fail(
                "ERR_INVALID_EXPORT_FORMAT",
                $"Unsupported export format '{format}'. Expected CSV, XLSX, HTML, or PDF.");

        if (take < 1 || take > 5000)
            return AnalyticsValidationResult.Fail(
                "ERR_INVALID_TAKE",
                "Report row limit must be between 1 and 5000.");

        return AnalyticsValidationResult.Ok();
    }
}
