using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class DescriptiveStatisticsTests
{
    [Fact]
    public void Summary_UsesSampleVarianceAndInterpolatedQuartiles()
    {
        var result = DescriptiveStatistics.Summarize([1, 2, 3, 4, 5, double.NaN]);
        Assert.Equal(5, result.Count);
        Assert.Equal(1, result.MissingCount);
        Assert.Equal(3, result.Mean);
        Assert.Equal(2.5, result.Variance, 12);
        Assert.Equal(2, result.FirstQuartile);
        Assert.Equal(3, result.Median);
        Assert.Equal(4, result.ThirdQuartile);
        Assert.Equal(15, result.Sum);
    }

    [Fact]
    public void Variance_IsStableForLargeOffsets()
    {
        var result = DescriptiveStatistics.Summarize([1e12 + 1, 1e12 + 2, 1e12 + 3]);
        Assert.Equal(1, result.Variance, 12);
    }

    [Fact]
    public void Histogram_IncludesBothEndpointsAndOmitsMissing()
    {
        var result = DescriptiveStatistics.CreateHistogram([0, 1, 2, 3, 4, double.NaN], 2);
        Assert.Equal([0.0, 2.0, 4.0], result.Edges);
        Assert.Equal([2, 3], result.Counts);
        Assert.Equal(4, DescriptiveStatistics.CreateHistogram([4, 4, 4, 4]).Counts.Sum());
    }

    [Fact]
    public void EmptyMissingAndInfiniteData_AreRejected()
    {
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Summarize([]));
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Summarize([double.NaN]));
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Summarize([double.PositiveInfinity]));
        Assert.True(double.IsNaN(DescriptiveStatistics.Summarize([3]).Variance));
    }
}
