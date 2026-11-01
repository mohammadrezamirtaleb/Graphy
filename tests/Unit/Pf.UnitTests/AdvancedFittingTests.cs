using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class AdvancedFittingTests
{
    [Fact]
    public void TwentySpectra_ShareThreePeakCentersAndWidths()
    {
        double[] x = Enumerable.Range(0, 81).Select(index => -4 + index * 0.1).ToArray();
        double[] expected = new double[86];
        expected[0] = -2; expected[1] = 0.3; expected[2] = 0; expected[3] = 0.45; expected[4] = 2; expected[5] = 0.35;
        FitFunction model = static (value, p) => p[0] + p[1] * Math.Exp(-0.5 * Math.Pow((value - p[2]) / p[3], 2))
            + p[4] * Math.Exp(-0.5 * Math.Pow((value - p[5]) / p[6], 2))
            + p[7] * Math.Exp(-0.5 * Math.Pow((value - p[8]) / p[9], 2));
        var datasets = new List<GlobalFitDataset>();
        for (int group = 0; group < 20; group++)
        {
            int start = 6 + group * 4;
            expected[start] = 0.1 + group * 0.01; expected[start + 1] = 1 + group * 0.03;
            expected[start + 2] = 0.8 + group * 0.02; expected[start + 3] = 0.5 + group * 0.01;
            int[] map = [start, start + 1, 0, 1, start + 2, 2, 3, start + 3, 4, 5];
            var local = map.Select(index => expected[index]).ToArray();
            datasets.Add(new(x, x.Select(value => model(value, local)).ToArray(), model, map));
        }
        var initial = expected.Select(value => value * 0.95 + 0.01).ToArray();
        var fit = CurveFitting.Global(datasets, initial);
        Assert.True(fit.Converged);
        for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], fit.Parameters.Span[i], 5);
        Assert.Equal(1620, fit.Predicted.Length);
    }

    [Fact]
    public void GlobalFit_RecoversSharedSlopeWithSeparateIntercepts()
    {
        double[] x = [0, 1, 2, 3, 4];
        FitFunction model = static (value, p) => p[0] + p[1] * value;
        var result = CurveFitting.Global([
            new(x, new[] { 2.0, 5, 8, 11, 14 }, model, [0, 2]),
            new(x, new[] { 5.0, 8, 11, 14, 17 }, model, [1, 2])], [1, 1, 1]);
        Assert.True(result.Converged);
        Assert.Equal(2, result.Parameters.Span[0], 8);
        Assert.Equal(5, result.Parameters.Span[1], 8);
        Assert.Equal(3, result.Parameters.Span[2], 8);
        Assert.Equal(10, result.Predicted.Length);
    }

    [Fact]
    public void EqualWeightFit_AgreesWithOrdinaryRegression()
    {
        double[] x = [0, 1, 2, 3, 4], y = [1, 2.9, 5.2, 6.8, 9.1];
        var expected = CurveFitting.Linear(x, y);
        var result = CurveFitting.Weighted(x, y, [1, 1, 1, 1, 1], static (value, p) => p[0] + p[1] * value, [0, 1]);
        Assert.Equal(expected.Parameters.Span[0], result.Fit.Parameters.Span[0], 7);
        Assert.Equal(expected.Parameters.Span[1], result.Fit.Parameters.Span[1], 7);
        Assert.Equal(expected.SumSquaredError, result.ChiSquared, 9);
    }

    [Fact]
    public void DemingRegression_IsSymmetricUnderAxisExchange()
    {
        double[] x = [1, 2, 3, 4], y = [1, 2, 2, 4];
        var forward = CurveFitting.OrthogonalLine(x, y);
        var backward = CurveFitting.OrthogonalLine(y, x);
        Assert.Equal(1, forward.Slope * backward.Slope, 12);
        Assert.Equal((-0.25 + Math.Sqrt(81.0625)) / 9, forward.Slope, 12);
        for (int i = 0; i < x.Length; i++)
            Assert.Equal(forward.Intercept + forward.Slope * forward.AdjustedX.Span[i], forward.AdjustedY.Span[i], 12);
    }
}
