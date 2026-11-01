using System.Diagnostics;
using Pf.Analysis;

namespace Pf.PerfSpikes;

public sealed class AnalysisPerformanceTests
{
    [Fact]
    public void LinearFit_OneMillionRows_UnderOneSecond()
    {
        var x = new double[1_000_000]; var y = new double[x.Length];
        for (int i = 0; i < x.Length; i++) { x[i] = i * 0.001; y[i] = 3 + 2 * x[i]; }
        CurveFitting.Linear(x.AsSpan(0, 20), y.AsSpan(0, 20));
        var timer = Stopwatch.StartNew();
        var result = CurveFitting.Linear(x, y); timer.Stop();
        Assert.True(timer.ElapsedMilliseconds < 1000, $"Linear fit took {timer.ElapsedMilliseconds} ms.");
        Assert.Equal(2, result.Parameters.Span[1], 8);
    }

    [Fact]
    public void GaussianFit_TenThousandRows_UnderTwoHundredMilliseconds()
    {
        var x = new double[10_000]; var y = new double[x.Length];
        double[] expected = [0.3, 2, 0.1, 1.1];
        for (int i = 0; i < x.Length; i++) { x[i] = -5 + i * 0.001; y[i] = FitModels.Gaussian(x[i], expected); }
        CurveFitting.Nonlinear(x.AsSpan(0, 100), y.AsSpan(0, 100), FitModels.Gaussian, expected,
            gradientFunction: FitModels.GaussianGradient);
        var timer = Stopwatch.StartNew();
        var result = CurveFitting.Nonlinear(x, y, FitModels.Gaussian, [0.2, 1.8, 0, 1], gradientFunction: FitModels.GaussianGradient);
        timer.Stop();
        Assert.True(timer.ElapsedMilliseconds < 200, $"Nonlinear fit took {timer.ElapsedMilliseconds} ms.");
        Assert.True(result.Converged); Assert.Equal(expected[2], result.Parameters.Span[2], 6);
    }
}
