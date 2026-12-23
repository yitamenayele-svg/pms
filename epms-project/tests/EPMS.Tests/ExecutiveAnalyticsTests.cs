using EPMS.Application.Analytics;
using Xunit;

namespace EPMS.Tests;

public class ExecutiveAnalyticsTests
{
    [Fact]
    public void ClassifyRagBand_HandlesThresholdsAndNull()
    {
        Assert.Equal("UNSCORED", ExecutiveAnalyticsCalculator.ClassifyRagBand(null));
        Assert.Equal("EXCEEDING", ExecutiveAnalyticsCalculator.ClassifyRagBand(90m));
        Assert.Equal("EXCEEDING", ExecutiveAnalyticsCalculator.ClassifyRagBand(108.4m));
        Assert.Equal("ON_TRACK", ExecutiveAnalyticsCalculator.ClassifyRagBand(80m));
        Assert.Equal("ON_TRACK", ExecutiveAnalyticsCalculator.ClassifyRagBand(89.99m));
        Assert.Equal("WATCH", ExecutiveAnalyticsCalculator.ClassifyRagBand(70m));
        Assert.Equal("CRITICAL", ExecutiveAnalyticsCalculator.ClassifyRagBand(69.5m));
    }

    [Fact]
    public void ComputeWeightedAverage_IgnoresNullScoresAndZeroWeights()
    {
        var items = new (decimal? Score, decimal Weight)[]
        {
            (80m, 20m),
            (null, 50m),
            (100m, 20m),
            (50m, 0m)
        };
        Assert.Equal(90m, ExecutiveAnalyticsCalculator.ComputeWeightedAverage(items));

        Assert.Null(ExecutiveAnalyticsCalculator.ComputeWeightedAverage(new (decimal?, decimal)[] { (null, 100m) }));
    }

    [Fact]
    public void BuildRagDistribution_ComputesCountsAndSharesIncludingUnscored()
    {
        var dist = ExecutiveAnalyticsCalculator.BuildRagDistribution(new decimal?[] { 95m, 85m, 75m, 60m, null });
        Assert.Equal(5, dist.Count);
        Assert.All(dist, band =>
        {
            Assert.Equal(1, band.Count);
            Assert.Equal(20.0m, band.SharePct);
        });
    }

    [Fact]
    public void RankUnits_HandlesTiesMeanVarianceAndPriorDelta()
    {
        var ranked = ExecutiveAnalyticsCalculator.RankUnits(new[]
        {
            (Guid.NewGuid(), "U1", "Alpha", 90m, 4, 100m, (decimal?)85m, 1, false),
            (Guid.NewGuid(), "U2", "Beta", 90m, 4, 95m, (decimal?)92m, 2, false),
            (Guid.NewGuid(), "U3", "Gamma", 60m, 2, 80m, (decimal?)null, 1, true)
        });

        Assert.Equal(3, ranked.Count);
        Assert.Equal(1, ranked[0].Rank);
        Assert.Equal(1, ranked[1].Rank); // Tie shares rank 1
        Assert.Equal(3, ranked[2].Rank); // Next rank skips to 3
        Assert.Equal(10m, ranked[0].VarianceVsMean); // mean = 80
        Assert.Equal(-20m, ranked[2].VarianceVsMean);
        Assert.Equal(5m, ranked[0].PriorPeriodDelta);
        Assert.Equal(-2m, ranked[1].PriorPeriodDelta);
        Assert.Null(ranked[2].PriorPeriodDelta);
        Assert.Equal("CRITICAL", ranked[2].Band);
    }

    [Fact]
    public void BuildTrendSeries_ComputesDeltaAgainstLastScoredPeriod()
    {
        var pts = ExecutiveAnalyticsCalculator.BuildTrendSeries(new[]
        {
            (Guid.NewGuid(), "P2", "Q2", 2, (decimal?)null, (decimal?)null, 0),
            (Guid.NewGuid(), "P1", "Q1", 1, (decimal?)78.5m, (decimal?)90m, 4),
            (Guid.NewGuid(), "P3", "Q3", 3, (decimal?)84.0m, (decimal?)95m, 5)
        });

        Assert.Equal("P1", pts[0].PeriodCode);
        Assert.Null(pts[0].DeltaVsPrior);
        Assert.Null(pts[1].AvgScore);
        Assert.Null(pts[1].DeltaVsPrior);
        Assert.Equal(5.5m, pts[2].DeltaVsPrior); // compared against Q1 since Q2 was null
    }

    [Fact]
    public void ValidateReportRequest_RejectsInvalidCodeFormatOrTake()
    {
        Assert.True(ExecutiveAnalyticsCalculator.ValidateReportRequest("RPT-03", "XLSX", 250).IsValid);
        Assert.False(ExecutiveAnalyticsCalculator.ValidateReportRequest("RPT-99", "CSV", 100).IsValid);
        Assert.False(ExecutiveAnalyticsCalculator.ValidateReportRequest("RPT-01", "EXE", 100).IsValid);
        Assert.False(ExecutiveAnalyticsCalculator.ValidateReportRequest("RPT-01", "CSV", 0).IsValid);
        Assert.False(ExecutiveAnalyticsCalculator.ValidateReportRequest("RPT-01", "CSV", 10000).IsValid);
    }
}
