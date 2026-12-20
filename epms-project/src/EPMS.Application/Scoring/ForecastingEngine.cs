namespace EPMS.Application.Scoring;

/// <summary>
/// Deterministic KPI forecasting helpers (v2.0 Phase 1): ordinary-least-squares linear trend,
/// naive-last-value, and moving-average forecasts with backtest error — pure functions, no I/O.
/// Series entries are (periodIndex, value); gaps are tolerated (indices preserved).
/// </summary>
public static class ForecastingEngine
{
    public sealed record ForecastResult(decimal Value, string Method, decimal? BacktestErrorPct, decimal SlopePerPeriod, decimal Intercept);

    /// <summary>OLS trend forecast at <paramref name="futureIndex"/>.</summary>
    public static ForecastResult LinearTrend(IReadOnlyList<(int Index, decimal Value)> series, int futureIndex)
    {
        if (series.Count == 0) throw new ArgumentException("Series is empty.", nameof(series));
        if (series.Count == 1)
            return new ForecastResult(series[0].Value, "LINEAR_TREND", null, 0m, series[0].Value);
        // Backtest: fit on all but last point, predict last.
        decimal? backtest = null;
        if (series.Count >= 3)
        {
            var train = series.Take(series.Count - 1).ToList();
            var (ts, ti) = Fit(train);
            decimal pred = ts * series[^1].Index + ti;
            decimal actualLast = series[^1].Value;
            backtest = actualLast == 0m ? null : Math.Abs(pred - actualLast) / Math.Abs(actualLast) * 100m;
        }
        var (slope, intercept) = Fit(series);
        return new ForecastResult(slope * futureIndex + intercept, "LINEAR_TREND", backtest, slope, intercept);
    }

    public static ForecastResult NaiveLast(IReadOnlyList<(int Index, decimal Value)> series, int futureIndex)
    {
        if (series.Count == 0) throw new ArgumentException("Series is empty.", nameof(series));
        return new ForecastResult(series[^1].Value, "NAIVE_LAST", null, 0m, series[^1].Value);
    }

    public static ForecastResult MovingAverage(IReadOnlyList<(int Index, decimal Value)> series, int futureIndex, int window = 3)
    {
        if (series.Count == 0) throw new ArgumentException("Series is empty.", nameof(series));
        var tail = series.TakeLast(Math.Max(1, window)).ToList();
        decimal avg = tail.Sum(s => s.Value) / tail.Count;
        return new ForecastResult(avg, "MOVING_AVERAGE", null, 0m, avg);
    }

    private static (decimal Slope, decimal Intercept) Fit(IReadOnlyList<(int Index, decimal Value)> pts)
    {
        int n = pts.Count;
        decimal sx = pts.Sum(p => (decimal)p.Index);
        decimal sy = pts.Sum(p => p.Value);
        decimal sxy = pts.Sum(p => p.Index * p.Value);
        decimal sxx = pts.Sum(p => (decimal)p.Index * p.Index);
        decimal denom = n * sxx - sx * sx;
        if (denom == 0m) return (0m, sy / n);
        decimal slope = (n * sxy - sx * sy) / denom;
        decimal intercept = (sy - slope * sx) / n;
        return (slope, intercept);
    }
}

/// <summary>RAG/banding display helper shared by strategy map + dashboards (Phase 1/2).</summary>
public static class ScoreBanding
{
    /// <summary>GREEN at/above target band, AMBER within tolerance below, RED below, GREY when missing.</summary>
    public static string Rag(decimal? achievementPct, decimal greenAt = 100m, decimal amberAt = 80m)
        => achievementPct is null ? "GREY"
            : achievementPct.Value >= greenAt ? "GREEN"
            : achievementPct.Value >= amberAt ? "AMBER" : "RED";

    public static string RagColor(decimal? achievementPct, decimal greenAt = 100m, decimal amberAt = 80m) => Rag(achievementPct, greenAt, amberAt) switch
    {
        "GREEN" => "#1a9850", "AMBER" => "#e8a33d", "RED" => "#d73027", _ => "#9aa7b4"
    };
}
