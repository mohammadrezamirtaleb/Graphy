using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class CurveFittingTests
{
    [Fact]
    public void LinearFit_RecoversSlopeAtLargeXOffsets()
    {
        double[] x = [1e9, 1e9 + 1, 1e9 + 2, 1e9 + 3];
        var result = CurveFitting.Linear(x, x.Select(value => 2 + 3 * value).ToArray());
        Assert.Equal(2, result.Parameters.Span[0], 5);
        Assert.Equal(3, result.Parameters.Span[1], 12);
        Assert.Equal(1, result.RSquared);
        Assert.Equal(0, result.SumSquaredError);
    }

    [Theory]
    [InlineData(500, 0.0001)]
    [InlineData(250, 0.0005)]
    public void NistMisra1a_RecoversCertifiedParametersFromBothStarts(double capacity, double rate)
    {
        // Official certified values: https://www.itl.nist.gov/div898/strd/nls/data/LINKS/DATA/Misra1a.dat
        double[] x = [77.6, 114.9, 141.1, 190.8, 239.9, 289, 332.8, 378.4, 434.8, 477.3, 536.8, 593.1, 689.1, 760];
        double[] y = [10.07, 14.73, 17.94, 23.93, 29.61, 35.18, 40.02, 44.82, 50.76, 55.05, 61.01, 66.4, 75.47, 81.78];
        var result = CurveFitting.Nonlinear(x, y, FitModels.Adsorption, [capacity, rate]);
        Assert.True(result.Converged);
        Assert.True(Math.Abs(result.Parameters.Span[0] / 238.94212918 - 1) < 1e-7);
        Assert.True(Math.Abs(result.Parameters.Span[1] / 0.00055015643181 - 1) < 1e-7);
        Assert.Equal(0.12455138894, result.SumSquaredError, 9);
        Assert.True(Math.Abs(result.StandardErrors.Span[0] / 2.7070075241 - 1) < 1e-5);
        Assert.True(Math.Abs(result.StandardErrors.Span[1] / 0.0000072668688436 - 1) < 1e-5);
    }

    [Fact]
    public void GaussianFit_RecoversParametersForOneHundredSeeds()
    {
        double[] x = Enumerable.Range(0, 101).Select(i => -5 + i * 0.1).ToArray();
        for (int seed = 0; seed < 100; seed++)
        {
            var random = new Random(seed);
            double[] expected = [random.NextDouble(), 1 + random.NextDouble() * 4, random.NextDouble() - 0.5, 0.5 + random.NextDouble()];
            var y = x.Select(value => FitModels.Gaussian(value, expected)).ToArray();
            var result = CurveFitting.Nonlinear(x, y, FitModels.Gaussian,
                [expected[0] + 0.1, expected[1] * 0.8, expected[2] + 0.2, expected[3] * 1.2],
                [double.NegativeInfinity, 0, -4, 0.01], [double.PositiveInfinity, 100, 4, 10]);
            Assert.True(result.Converged);
            for (int j = 0; j < expected.Length; j++) Assert.Equal(expected[j], result.Parameters.Span[j], 6);
        }
    }

    [Fact]
    public void InvalidInputsAndCancellation_AreReported()
    {
        Assert.Throws<ArgumentException>(() => CurveFitting.Linear([1, 1, 1], [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => CurveFitting.Nonlinear([1, 2, 3], [2, 4, 6], FitModels.Adsorption, [1, 1], [2, 0], [3, 2]));
        Assert.Throws<OperationCanceledException>(() => CurveFitting.Nonlinear([1, 2, 3], [2, 4, 6], FitModels.Adsorption,
            [1, 1], cancellationToken: new CancellationToken(true)));
    }
}
