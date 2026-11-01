using System.Numerics;

namespace Pf.Analysis;

/// <summary>Operations currently supported by the parameterized analysis runner.</summary>
public enum AnalysisOperation
{
    Summary, Histogram, LinearFit, GaussianFit, OneSampleT, WelchT, PairedT, Pearson,
    MovingAverage, MedianFilter, Differentiate, Integrate, Normalize, Standardize, FillMissing, Fourier,
    Normality, NormalDistributionFit, ExponentialDistributionFit, MannWhitney, Wilcoxon
}

/// <summary>Pure analysis dispatch shared by the API, desktop preview, and scripts.</summary>
public static class AnalysisRunner
{
    /// <summary>Runs an analysis. Parameter is window width for smoothing, null mean for t-test, or bin count for histogram.</summary>
    public static AnalysisReport Run(AnalysisOperation operation, ReadOnlySpan<double> x, ReadOnlySpan<double> y,
        double parameter = 5, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        switch (operation)
        {
            case AnalysisOperation.Summary:
            {
                var s = DescriptiveStatistics.Summarize(y);
                return new("Descriptive statistics",
                    [new("Count", s.Count), new("Missing", s.MissingCount), new("Mean", s.Mean),
                     new("SD", s.StandardDeviation), new("SE", s.StandardError), new("Minimum", s.Minimum),
                     new("Q1", s.FirstQuartile), new("Median", s.Median), new("Q3", s.ThirdQuartile), new("Maximum", s.Maximum)],
                    ["Sample SD uses N−1. Quartiles use type-7 interpolation. Missing values are omitted."]);
            }
            case AnalysisOperation.Histogram:
            {
                int bins = IntegerParameter(parameter, 0);
                var histogram = DescriptiveStatistics.CreateHistogram(y, bins);
                var centers = new double[histogram.Counts.Count]; var counts = new double[centers.Length];
                for (int i = 0; i < centers.Length; i++) { centers[i] = (histogram.Edges[i] + histogram.Edges[i + 1]) / 2; counts[i] = histogram.Counts[i]; }
                return new("Histogram", [new("Bins", centers.Length), new("Count", counts.Sum())],
                    ["Equal-width bins; the final bin includes its right endpoint."], centers, counts);
            }
            case AnalysisOperation.LinearFit:
                return FitReport("Linear regression", CurveFitting.Linear(x, y), x);
            case AnalysisOperation.GaussianFit:
            {
                var s = DescriptiveStatistics.Summarize(y);
                if (x.Length != y.Length || x.IsEmpty) throw new ArgumentException("Supply paired X and Y columns.", nameof(x));
                int peak = 0;
                for (int i = 1; i < y.Length; i++) if (y[i] > y[peak]) peak = i;
                double width = (x[^1] - x[0]) / 6;
                if (width <= 0) throw new ArgumentException("Gaussian fit requires increasing X and a positive span.", nameof(x));
                var fit = CurveFitting.Nonlinear(x, y, FitModels.Gaussian, [s.Minimum, s.Maximum - s.Minimum, x[peak], width],
                    [double.NegativeInfinity, 0, x[0], width * 1e-6], [double.PositiveInfinity, double.PositiveInfinity, x[^1], width * 100],
                    cancellationToken: cancellationToken, gradientFunction: FitModels.GaussianGradient);
                return FitReport("Gaussian fit", fit, x);
            }
            case AnalysisOperation.OneSampleT: return TestReport(HypothesisTests.OneSampleT(y, parameter));
            case AnalysisOperation.Normality: return TestReport(DistributionAnalysis.JarqueBera(y), false) with
                { Notes = ["Jarque–Bera uses an asymptotic chi-squared(2) approximation; small-sample p-values may be inaccurate."] };
            case AnalysisOperation.NormalDistributionFit: return DistributionReport(DistributionAnalysis.Normal(y));
            case AnalysisOperation.ExponentialDistributionFit: return DistributionReport(DistributionAnalysis.Exponential(y));
            case AnalysisOperation.WelchT: return TestReport(HypothesisTests.IndependentT(x, y));
            case AnalysisOperation.MannWhitney: return TestReport(RankTests.MannWhitney(x, y)) with
                { Notes = ["Normal approximation with tied-rank and continuity corrections; exact small-sample inference is not implemented."] };
            case AnalysisOperation.Wilcoxon: return TestReport(RankTests.Wilcoxon(x, y)) with
                { Notes = ["Normal approximation; zero differences and missing pairs are omitted. Exact small-sample inference is not implemented."] };
            case AnalysisOperation.PairedT: return TestReport(HypothesisTests.PairedT(x, y));
            case AnalysisOperation.Pearson: return TestReport(HypothesisTests.Pearson(x, y));
            case AnalysisOperation.MovingAverage: return Vector("Moving average", x, SignalProcessing.MovingAverage(y, IntegerParameter(parameter, 1)));
            case AnalysisOperation.MedianFilter: return Vector("Median filter", x, SignalProcessing.MedianFilter(y, IntegerParameter(parameter, 1)));
            case AnalysisOperation.Differentiate: return Vector("Derivative", x, SignalProcessing.Differentiate(x, y));
            case AnalysisOperation.Integrate: return Vector("Cumulative integral", x, SignalProcessing.Integrate(x, y));
            case AnalysisOperation.Normalize: return Vector("Min–max normalization", x, DataTools.Normalize(y));
            case AnalysisOperation.Standardize: return Vector("Standard scores", x, DataTools.Standardize(y));
            case AnalysisOperation.FillMissing: return Vector("Fill missing values", x, DataTools.FillMissing(y));
            case AnalysisOperation.Fourier: return FourierReport(x, y);
            default: throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private static int IntegerParameter(double value, int minimum)
    {
        if (!double.IsFinite(value) || value != Math.Truncate(value) || value < minimum || value > 10000)
            throw new ArgumentOutOfRangeException(nameof(value), "Use an integer within the supported range.");
        return (int)value;
    }

    private static AnalysisReport Vector(string title, ReadOnlySpan<double> x, double[] y)
    {
        if (x.Length != y.Length) throw new ArgumentException("X and Y lengths must match.", nameof(x));
        return new(title, [new("Output rows", y.Length)], ["Source data is unchanged."], x.ToArray(), y);
    }

    private static AnalysisReport TestReport(HypothesisResult result, bool twoSided = true) => new(result.Name,
        [new("Statistic", result.Statistic), new(twoSided ? "p-value (two-sided)" : "p-value (upper tail)", result.PValue), new("Degrees of freedom", result.DegreesOfFreedom),
         new(result.EffectSizeName, result.EffectSize)], ["Check distribution, independence, and pairing assumptions before interpreting this test."]);

    private static AnalysisReport DistributionReport(DistributionFit fit) => new(fit.Name,
        fit.Parameters.Concat([new AnalysisMetric("Log likelihood", fit.LogLikelihood), new("AIC", fit.Aic), new("BIC", fit.Bic)]).ToArray(),
        ["Maximum-likelihood parameter estimates. A fitted distribution alone does not establish goodness of fit."]);

    private static AnalysisReport FitReport(string name, FitResult fit, ReadOnlySpan<double> x)
    {
        var metrics = new List<AnalysisMetric>();
        for (int i = 0; i < fit.Parameters.Length; i++)
        {
            metrics.Add(new(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Parameter {i + 1}"), fit.Parameters.Span[i]));
            metrics.Add(new(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"SE {i + 1}"), fit.StandardErrors.Span[i]));
        }
        metrics.AddRange([new("R²", fit.RSquared), new("Adjusted R²", fit.AdjustedRSquared), new("SSE", fit.SumSquaredError),
            new("AIC", fit.Aic), new("BIC", fit.Bic), new("Iterations", fit.Iterations)]);
        return new(name, metrics.AsReadOnly(), [fit.Converged ? "Converged." : "NOT CONVERGED: estimates are provisional.",
            "Gaussian parameters: baseline, amplitude, center, sigma. Linear parameters: intercept, slope."], x.ToArray(), fit.Predicted);
    }

    private static AnalysisReport FourierReport(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        if (x.Length != y.Length || x.Length < 2) throw new ArgumentException("Supply at least two paired samples.", nameof(x));
        double dt = x[1] - x[0];
        if (!double.IsFinite(dt) || dt <= 0) throw new ArgumentException("Sample spacing must be positive.", nameof(x));
        var data = new Complex[y.Length];
        for (int i = 0; i < y.Length; i++)
        {
            if (!double.IsFinite(y[i]) || !double.IsFinite(x[i]) || Math.Abs((x[i] - x[0]) - i * dt) > dt * 1e-6)
                throw new ArgumentException("FFT requires finite, uniformly spaced samples.", nameof(x));
            data[i] = new Complex(y[i], 0);
        }
        SignalProcessing.FourierTransform(data);
        var frequency = new double[y.Length / 2 + 1]; var amplitude = new double[frequency.Length];
        for (int i = 0; i < frequency.Length; i++)
        {
            frequency[i] = i / (dt * y.Length);
            amplitude[i] = data[i].Magnitude / y.Length * (i == 0 || i == y.Length / 2 ? 1 : 2);
        }
        return new("Fourier amplitude spectrum", [new("Samples", y.Length), new("Sample interval", dt)],
            ["One-sided amplitude; rectangular window, no zero padding. Length must be a power of two."], frequency, amplitude);
    }
}
