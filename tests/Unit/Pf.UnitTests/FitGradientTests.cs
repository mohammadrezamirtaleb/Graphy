using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class FitGradientTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AnalyticGradientsAndFits_AgreeForOneHundredSeeds(int kind)
    {
        FitFunction[] models = [FitModels.Gaussian, FitModels.Lorentzian, FitModels.Exponential, FitModels.Hill, FitModels.Adsorption];
        FitGradient[] gradients = [FitModels.GaussianGradient, FitModels.LorentzianGradient, FitModels.ExponentialGradient, FitModels.HillGradient, FitModels.AdsorptionGradient];
        var x = Enumerable.Range(0, 61).Select(i => 0.1 + i * 0.1).ToArray();
        for (int seed = 0; seed < 100; seed++)
        {
            var random = new Random(seed);
            double[] p = kind switch
            {
                0 or 1 => [0.1 + random.NextDouble(), 1 + random.NextDouble(), 2 + random.NextDouble(), 0.5 + random.NextDouble()],
                2 => [0.2 + random.NextDouble(), 1 + random.NextDouble(), -0.2 - random.NextDouble() * 0.2],
                3 => [0.1, 2 + random.NextDouble(), 1 + random.NextDouble(), 1 + random.NextDouble()],
                _ => [2 + random.NextDouble(), 0.2 + random.NextDouble() * 0.2]
            };
            var derivative = new double[p.Length]; gradients[kind](1.3, p, derivative);
            for (int j = 0; j < p.Length; j++)
            {
                double value = p[j], step = 1e-6;
                p[j] = value + step; double plus = models[kind](1.3, p);
                p[j] = value - step; double minus = models[kind](1.3, p); p[j] = value;
                Assert.True(Math.Abs(derivative[j] - (plus - minus) / (2 * step)) < 1e-6);
            }
            var y = x.Select(value => models[kind](value, p)).ToArray();
            var initial = p.Select(value => value * 1.02 + 0.001).ToArray();
            var fit = CurveFitting.Nonlinear(x, y, models[kind], initial, gradientFunction: gradients[kind]);
            Assert.True(fit.Converged);
            for (int j = 0; j < p.Length; j++) Assert.Equal(p[j], fit.Parameters.Span[j], 5);
        }
    }
}
