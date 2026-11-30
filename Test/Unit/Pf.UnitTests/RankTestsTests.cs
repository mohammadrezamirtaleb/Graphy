using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class RankTestsTests
{
    [Fact]
    public void MannWhitney_IsSymmetricWithSignedEffect()
    {
        var first = RankTests.MannWhitney([1, 2, 3, 4], [5, 6, 7, 8]);
        var swapped = RankTests.MannWhitney([5, 6, 7, 8], [1, 2, 3, 4]);
        Assert.Equal(0, first.Statistic);
        Assert.Equal(-1, first.EffectSize);
        Assert.Equal(first.PValue, swapped.PValue, 12);
        Assert.Equal(1, swapped.EffectSize);
        Assert.InRange(first.PValue, 0.02, 0.05);
    }

    [Fact]
    public void Wilcoxon_HandlesZeroDifferencesAndTies()
    {
        Assert.Equal(1, RankTests.Wilcoxon([1, 2, 3], [1, 2, 3]).PValue);
        var result = RankTests.Wilcoxon([2, 4, 6, 8], [1, 2, 3, 4]);
        Assert.Equal(0, result.Statistic); Assert.Equal(1, result.EffectSize);
        Assert.InRange(result.PValue, 0, 1);
    }

    [Fact]
    public void ChiSquare_IndependentTable_HasZeroStatistic()
    {
        var result = RankTests.ChiSquare([new[] { 10.0, 20, 30 }, new[] { 20.0, 40, 60 }]);
        Assert.Equal(0, result.Statistic); Assert.Equal(1, result.PValue); Assert.Equal(0, result.EffectSize);
        var shifted = RankTests.ChiSquare([new[] { 30.0, 10, 10 }, new[] { 10.0, 30, 10 }]);
        // df=2 has the exact survival exp(-chi²/2).
        Assert.Equal(Math.Exp(-shifted.Statistic / 2), shifted.PValue, 12);
    }

    [Fact]
    public void KruskalWallis_TieCorrectsAndRejectsConstantRanks()
    {
        var result = RankTests.KruskalWallis([new[] { 1.0, 2, 2 }, new[] { 7.0, 8, 9 }]);
        Assert.InRange(result.PValue, 0, 1); Assert.InRange(result.EffectSize, 0, 1);
        Assert.Throws<ArgumentException>(() => RankTests.KruskalWallis([new[] { 1.0, 1 }, new[] { 1.0, 1 }]));
    }
}
