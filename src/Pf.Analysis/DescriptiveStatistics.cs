namespace Pf.Analysis;

/// <summary>Descriptive statistics of finite observations; missing NaNs are counted separately.</summary>
public sealed record SummaryStatistics(int Count, int MissingCount, double Mean, double Variance,
    double StandardDeviation, double StandardError, double Minimum, double FirstQuartile,
    double Median, double ThirdQuartile, double Maximum, double Sum);

/// <summary>A histogram with left-inclusive bins and a right-inclusive final bin.</summary>
public sealed record Histogram(IReadOnlyList<double> Edges, IReadOnlyList<int> Counts);

/// <summary>Stable sample statistics and type-7 interpolated quantiles over contiguous data.</summary>
public static class DescriptiveStatistics
{
    /// <summary>Summarizes data using Welford variance; ignores NaNs and rejects infinities.</summary>
    public static SummaryStatistics Summarize(ReadOnlySpan<double> data)
    {
        var values = FiniteValues(data);
        if (values.Length == 0) throw new ArgumentException("At least one finite observation is required.", nameof(data));
        double mean = 0, m2 = 0, sum = 0, correction = 0;
        for (int i = 0; i < values.Length; i++)
        {
            double delta = values[i] - mean;
            mean += delta / (i + 1);
            m2 += delta * (values[i] - mean);
            double adjusted = values[i] - correction;
            double next = sum + adjusted;
            correction = (next - sum) - adjusted;
            sum = next;
        }
        Array.Sort(values);
        double variance = values.Length > 1 ? m2 / (values.Length - 1) : double.NaN;
        return new(values.Length, data.Length - values.Length, mean, variance, Math.Sqrt(variance),
            Math.Sqrt(variance / values.Length), values[0], Quantile(values, 0.25), Quantile(values, 0.5),
            Quantile(values, 0.75), values[^1], sum);
    }

    /// <summary>Creates equal-width bins; zero selects the Freedman–Diaconis rule with a Sturges fallback.</summary>
    public static Histogram CreateHistogram(ReadOnlySpan<double> data, int bins = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bins);
        var summary = Summarize(data);
        if (bins == 0)
        {
            double width = 2 * (summary.ThirdQuartile - summary.FirstQuartile) / Math.Cbrt(summary.Count);
            bins = width > 0 ? (int)Math.Min(10000, Math.Ceiling((summary.Maximum - summary.Minimum) / width))
                : (int)Math.Ceiling(Math.Log2(summary.Count) + 1);
        }
        if (bins > 10000) throw new ArgumentOutOfRangeException(nameof(bins), "Use at most 10,000 bins.");
        bins = Math.Max(1, bins);
        double low = summary.Minimum, high = summary.Maximum;
        if (low == high) { low -= 0.5; high += 0.5; }
        var edges = new double[bins + 1];
        var counts = new int[bins];
        double step = (high - low) / bins;
        for (int i = 0; i <= bins; i++) edges[i] = low + i * step;
        edges[^1] = high;
        foreach (double value in data)
            if (!double.IsNaN(value)) counts[Math.Clamp((int)((value - low) / step), 0, bins - 1)]++;
        return new(Array.AsReadOnly(edges), Array.AsReadOnly(counts));
    }

    /// <summary>Copies finite data, omitting missing NaNs. Infinity is an invalid observation.</summary>
    public static double[] FiniteValues(ReadOnlySpan<double> data)
    {
        int count = 0;
        foreach (double value in data)
        {
            if (double.IsInfinity(value)) throw new ArgumentException("Infinite observations are not supported.", nameof(data));
            if (!double.IsNaN(value)) count++;
        }
        var result = new double[count];
        int index = 0;
        foreach (double value in data) if (!double.IsNaN(value)) result[index++] = value;
        return result;
    }

    private static double Quantile(double[] sorted, double probability)
    {
        double index = (sorted.Length - 1) * probability;
        int lower = (int)index;
        int upper = Math.Min(lower + 1, sorted.Length - 1);
        return sorted[lower] + (index - lower) * (sorted[upper] - sorted[lower]);
    }
}
