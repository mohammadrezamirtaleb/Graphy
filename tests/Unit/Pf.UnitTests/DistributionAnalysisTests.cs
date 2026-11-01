using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class DistributionAnalysisTests
{
    [Fact]
    public void NormalMle_UsesPopulationVariance()
    {
        var fit = DistributionAnalysis.Normal([1, 2, 3, 4, 5]);
        Assert.Equal(3, fit.Parameters[0].Value);
        Assert.Equal(Math.Sqrt(2), fit.Parameters[1].Value, 12);
        Assert.Equal(-2.5 * (Math.Log(4 * Math.PI) + 1), fit.LogLikelihood, 12);
    }

    [Fact]
    public void JarqueBera_MatchesAnalyticSymmetricMoments()
    {
        var result = DistributionAnalysis.JarqueBera([-3, -2, -1, 0, 0, 1, 2, 3]);
        Assert.Equal(1.0 / 3, result.Statistic, 12);
        Assert.Equal(Math.Exp(-1.0 / 6), result.PValue, 12);
    }

    [Fact]
    public void ExponentialMle_AndInvalidSupport()
    {
        Assert.Equal(0.5, DistributionAnalysis.Exponential([1, 2, 3]).Parameters[0].Value);
        Assert.Throws<ArgumentException>(() => DistributionAnalysis.Exponential([-1, 2, 3]));
        Assert.Throws<ArgumentException>(() => DistributionAnalysis.Normal([4, 4]));
    }
}
