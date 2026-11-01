using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class DataToolsTests
{
    [Fact]
    public void Cleaning_PreservesInputAndMissingness()
    {
        double[] data = [1, 2, double.NaN, 3];
        var scaled = DataTools.Normalize(data);
        Assert.Equal(0, scaled[0]); Assert.Equal(0.5, scaled[1]); Assert.True(double.IsNaN(scaled[2])); Assert.Equal(1, scaled[3]);
        Assert.Equal([1.0, 2, 2, 3], DataTools.FillMissing(data));
        Assert.Equal(0, DescriptiveStatistics.Summarize(DataTools.Standardize(data)).Mean, 12);
        Assert.True(double.IsNaN(data[2]));
        Assert.Equal([32.0, 212], DataTools.ConvertUnits([0, 100], 1.8, 32));
    }

    [Fact]
    public void ExtractionAndDedupe_KeepPairedRowsAligned()
    {
        double[] keys = [2, 1, 2, double.NaN, double.NaN];
        var result = DataTools.ExtractRows([keys, new[] { 20.0, 10, 99, 30, 40 }], DataTools.UniqueRows(keys));
        Assert.Equal([20.0, 10, 30], result[1]);
        Assert.Equal(2, result[0][0]); Assert.True(double.IsNaN(result[0][2]));
    }

    [Fact]
    public void GroupMeansAndOutliers_AreExplicit()
    {
        var groups = DataTools.GroupMeans([1, 1, 2, 2], [2, 4, 10, double.NaN]);
        Assert.Equal(3, groups[1]); Assert.Equal(10, groups[2]);
        Assert.Equal([false, false, false, false, true], DataTools.DetectOutliers([1, 2, 3, 4, 100]));
        Assert.Throws<ArgumentException>(() => DataTools.Normalize([3, 3]));
    }
}
