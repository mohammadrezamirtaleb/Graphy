namespace Pf.Analysis;

/// <summary>A two-sided hypothesis test, with explicitly named effect size.</summary>
public sealed record HypothesisResult(string Name, double Statistic, double PValue,
    double DegreesOfFreedom, double EffectSize, string EffectSizeName);

/// <summary>Parametric tests with sample variance, two-sided p-values, and effect sizes.</summary>
public static class HypothesisTests
{
    /// <summary>Tests a sample mean against a specified population mean; effect is Cohen's d.</summary>
    public static HypothesisResult OneSampleT(ReadOnlySpan<double> sample, double populationMean = 0)
    {
        if (!double.IsFinite(populationMean)) throw new ArgumentOutOfRangeException(nameof(populationMean));
        var summary = DescriptiveStatistics.Summarize(sample);
        RequireVariance(summary);
        double t = (summary.Mean - populationMean) / summary.StandardError;
        return new("One-sample t-test", t, Probability.StudentTwoTail(t, summary.Count - 1),
            summary.Count - 1, (summary.Mean - populationMean) / summary.StandardDeviation, "Cohen's d");
    }

    /// <summary>Tests matched observations; pairs containing NaN are excluded together.</summary>
    public static HypothesisResult PairedT(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        if (first.Length != second.Length) throw new ArgumentException("Paired samples must have equal lengths.", nameof(second));
        var differences = new double[first.Length];
        for (int i = 0; i < differences.Length; i++) differences[i] = first[i] - second[i];
        return OneSampleT(differences) with { Name = "Paired t-test", EffectSizeName = "Cohen's dz" };
    }

    /// <summary>Tests independent means; defaults to Welch's unequal-variance test.</summary>
    public static HypothesisResult IndependentT(ReadOnlySpan<double> first, ReadOnlySpan<double> second, bool equalVariance = false)
    {
        var a = DescriptiveStatistics.Summarize(first);
        var b = DescriptiveStatistics.Summarize(second);
        RequireVariance(a); RequireVariance(b);
        double pooled = ((a.Count - 1) * a.Variance + (b.Count - 1) * b.Variance) / (a.Count + b.Count - 2);
        double va = a.Variance / a.Count, vb = b.Variance / b.Count;
        double df = equalVariance ? a.Count + b.Count - 2 :
            (va + vb) * (va + vb) / (va * va / (a.Count - 1) + vb * vb / (b.Count - 1));
        double se = equalVariance ? Math.Sqrt(pooled * (1.0 / a.Count + 1.0 / b.Count)) : Math.Sqrt(va + vb);
        double t = (a.Mean - b.Mean) / se;
        return new(equalVariance ? "Pooled t-test" : "Welch t-test", t, Probability.StudentTwoTail(t, df),
            df, (a.Mean - b.Mean) / Math.Sqrt(pooled), "Cohen's d (pooled SD)");
    }

    /// <summary>Tests equality of group means; effect size is eta squared. Requires at least two groups.</summary>
    public static HypothesisResult OneWayAnova(IReadOnlyList<double[]> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        if (groups.Count < 2) throw new ArgumentException("At least two groups are required.", nameof(groups));
        var summaries = groups.Select(group => DescriptiveStatistics.Summarize(group)).ToArray();
        int n = summaries.Sum(summary => summary.Count);
        if (n <= groups.Count) throw new ArgumentException("Residual degrees of freedom must be positive.", nameof(groups));
        double grandMean = summaries.Sum(summary => summary.Mean * summary.Count) / n;
        double between = 0, within = 0;
        foreach (var summary in summaries)
        {
            between += summary.Count * Math.Pow(summary.Mean - grandMean, 2);
            if (summary.Count > 1) within += (summary.Count - 1) * summary.Variance;
        }
        if (within <= 0) throw new ArgumentException("Within-group variance must be positive.", nameof(groups));
        double f = between / (groups.Count - 1) / (within / (n - groups.Count));
        return new("One-way ANOVA", f, Probability.FSurvival(f, groups.Count - 1, n - groups.Count),
            n - groups.Count, between / (between + within), "Eta squared");
    }

    /// <summary>Tests Pearson correlation; pairwise missing values are omitted.</summary>
    public static HypothesisResult Pearson(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        if (x.Length != y.Length) throw new ArgumentException("Paired samples must have equal lengths.", nameof(y));
        int n = 0;
        double mx = 0, my = 0, xx = 0, yy = 0, xy = 0;
        for (int i = 0; i < x.Length; i++)
        {
            if (double.IsInfinity(x[i]) || double.IsInfinity(y[i])) throw new ArgumentException("Infinite observations are invalid.", nameof(x));
            if (double.IsNaN(x[i]) || double.IsNaN(y[i])) continue;
            n++;
            double dx = x[i] - mx, dy = y[i] - my;
            mx += dx / n; my += dy / n;
            xx += dx * (x[i] - mx); yy += dy * (y[i] - my); xy += dx * (y[i] - my);
        }
        if (n < 3 || xx <= 0 || yy <= 0) throw new ArgumentException("At least three variable paired observations are required.", nameof(x));
        double r = Math.Clamp(xy / Math.Sqrt(xx * yy), -1, 1);
        double t = r * Math.Sqrt((n - 2) / (1 - r * r));
        return new("Pearson correlation", r, Probability.StudentTwoTail(t, n - 2), n - 2, r, "Pearson r");
    }

    private static void RequireVariance(SummaryStatistics summary)
    {
        if (summary.Count < 2 || !(summary.Variance > 0))
            throw new ArgumentException("At least two observations with positive sample variance are required.", nameof(summary));
    }
}
