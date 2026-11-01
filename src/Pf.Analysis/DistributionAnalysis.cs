namespace Pf.Analysis;

/// <summary>Maximum-likelihood distribution estimates and information criteria.</summary>
public sealed record DistributionFit(string Name, IReadOnlyList<AnalysisMetric> Parameters, double LogLikelihood, double Aic, double Bic);

/// <summary>Initial distribution fitting and an explicitly asymptotic normality test.</summary>
public static class DistributionAnalysis
{
    /// <summary>Jarque–Bera normality test, using central-moment skewness/kurtosis and an asymptotic chi-squared(2) tail.</summary>
    public static HypothesisResult JarqueBera(ReadOnlySpan<double> values)
    {
        var summary = DescriptiveStatistics.Summarize(values);
        if (summary.Count < 8 || !(summary.Variance > 0)) throw new ArgumentException("Use at least eight nonconstant observations.", nameof(values));
        double m2 = 0, m3 = 0, m4 = 0;
        foreach (double value in values)
        {
            if (double.IsNaN(value)) continue;
            double difference = value - summary.Mean, square = difference * difference;
            m2 += square; m3 += square * difference; m4 += square * square;
        }
        m2 /= summary.Count; m3 /= summary.Count; m4 /= summary.Count;
        double skewness = m3 / Math.Pow(m2, 1.5), excess = m4 / (m2 * m2) - 3;
        double statistic = summary.Count / 6.0 * (skewness * skewness + excess * excess / 4);
        return new("Jarque–Bera (asymptotic)", statistic, Math.Exp(-statistic / 2), 2, excess, "Excess kurtosis");
    }

    /// <summary>Fits a normal distribution by maximum likelihood, using population rather than sample variance.</summary>
    public static DistributionFit Normal(ReadOnlySpan<double> values)
    {
        var summary = DescriptiveStatistics.Summarize(values);
        double variance = summary.Variance * (summary.Count - 1) / summary.Count;
        if (!(variance > 0)) throw new ArgumentException("A nonconstant sample is required.", nameof(values));
        double likelihood = -summary.Count / 2.0 * (Math.Log(2 * Math.PI * variance) + 1);
        return new("Normal maximum likelihood", [new("Mean", summary.Mean), new("Sigma (MLE)", Math.Sqrt(variance))],
            likelihood, 4 - 2 * likelihood, 2 * Math.Log(summary.Count) - 2 * likelihood);
    }

    /// <summary>Fits a zero-location exponential distribution to nonnegative finite observations.</summary>
    public static DistributionFit Exponential(ReadOnlySpan<double> values)
    {
        var summary = DescriptiveStatistics.Summarize(values);
        if (summary.Minimum < 0 || summary.Mean <= 0) throw new ArgumentException("An exponential sample must be nonnegative with positive mean.", nameof(values));
        double rate = 1 / summary.Mean, likelihood = summary.Count * (Math.Log(rate) - 1);
        return new("Exponential maximum likelihood", [new("Rate", rate), new("Scale", summary.Mean)],
            likelihood, 2 - 2 * likelihood, Math.Log(summary.Count) - 2 * likelihood);
    }
}
