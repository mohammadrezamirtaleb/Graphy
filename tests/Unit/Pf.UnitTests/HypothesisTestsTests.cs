using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class HypothesisTestsTests
{
    [Fact]
    public void ZeroMeanDifference_HasUnitPValue()
    {
        var result = HypothesisTests.IndependentT([1, 2, 3, 4], [1, 2, 3, 4]);
        Assert.Equal(0, result.Statistic);
        Assert.Equal(1, result.PValue, 12);
        Assert.Equal(0, result.EffectSize);
        Assert.Equal(6, result.DegreesOfFreedom, 12);
    }

    [Fact]
    public void StudentTail_MatchesExactTwoDegreeOfFreedomFormula()
    {
        var result = HypothesisTests.OneSampleT([1, 2, 3]);
        double t = Math.Sqrt(12);
        Assert.Equal(t, result.Statistic, 12);
        Assert.Equal(1 - t / Math.Sqrt(t * t + 2), result.PValue, 12);
        Assert.Equal(2, result.EffectSize, 12);
    }

    [Fact]
    public void PairedTest_OmitsPairsTogether()
    {
        var result = HypothesisTests.PairedT([2, 4, double.NaN, 6], [1, 2, 100, 3]);
        Assert.Equal(HypothesisTests.OneSampleT([1, 2, 3]).PValue, result.PValue, 12);
    }

    [Fact]
    public void Anova_EqualGroupMeans_HasZeroEffect()
    {
        var result = HypothesisTests.OneWayAnova([new[] { 1.0, 2, 3 }, new[] { 0.0, 2, 4 }]);
        Assert.Equal(0, result.Statistic);
        Assert.Equal(1, result.PValue, 12);
        Assert.Equal(0, result.EffectSize);
    }

    [Fact]
    public void Pearson_PreservesPairingAndSign()
    {
        var result = HypothesisTests.Pearson([1, 2, double.NaN, 3], [9, 7, 100, 5]);
        Assert.Equal(-1, result.EffectSize, 12);
        Assert.Equal(0, result.PValue, 12);
    }

    [Fact]
    public void InvalidOrConstantSamples_AreRejected()
    {
        Assert.Throws<ArgumentException>(() => HypothesisTests.OneSampleT([1, 1]));
        Assert.Throws<ArgumentException>(() => HypothesisTests.PairedT([1, 2], [1]));
        Assert.Throws<ArgumentException>(() => HypothesisTests.Pearson([1, 1, 1], [2, 3, 4]));
    }
}
