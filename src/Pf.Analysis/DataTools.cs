namespace Pf.Analysis;

/// <summary>Explicit numeric cleaning operations; input buffers are never modified.</summary>
public static class DataTools
{
    /// <summary>Scales finite observations to [0,1], preserving missing NaNs. Constant data is rejected.</summary>
    public static double[] Normalize(ReadOnlySpan<double> values)
    {
        var summary = DescriptiveStatistics.Summarize(values);
        if (summary.Maximum == summary.Minimum) throw new ArgumentException("Cannot normalize a constant column.", nameof(values));
        return ConvertUnits(values, 1 / (summary.Maximum - summary.Minimum), -summary.Minimum / (summary.Maximum - summary.Minimum));
    }

    /// <summary>Centers and scales by sample standard deviation, preserving missing NaNs.</summary>
    public static double[] Standardize(ReadOnlySpan<double> values)
    {
        var summary = DescriptiveStatistics.Summarize(values);
        if (!(summary.StandardDeviation > 0)) throw new ArgumentException("Positive sample variance is required.", nameof(values));
        return ConvertUnits(values, 1 / summary.StandardDeviation, -summary.Mean / summary.StandardDeviation);
    }

    /// <summary>Applies output = input*scale + offset, for affine unit conversions.</summary>
    public static double[] ConvertUnits(ReadOnlySpan<double> values, double scale, double offset = 0)
    {
        if (!double.IsFinite(scale) || !double.IsFinite(offset) || scale == 0) throw new ArgumentException("Use a finite nonzero scale and finite offset.", nameof(scale));
        var result = new double[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            if (double.IsInfinity(values[i])) throw new ArgumentException("Infinite observations are invalid.", nameof(values));
            result[i] = values[i] * scale + offset;
        }
        return result;
    }

    /// <summary>Fills missing NaNs with a finite explicit value, or with the finite sample mean.</summary>
    public static double[] FillMissing(ReadOnlySpan<double> values, double? replacement = null)
    {
        double fill = replacement ?? DescriptiveStatistics.Summarize(values).Mean;
        if (!double.IsFinite(fill)) throw new ArgumentOutOfRangeException(nameof(replacement));
        var result = values.ToArray();
        for (int i = 0; i < result.Length; i++) if (double.IsNaN(result[i])) result[i] = fill;
        return result;
    }

    /// <summary>Flags values outside Tukey's IQR fences; missing values are not outliers.</summary>
    public static bool[] DetectOutliers(ReadOnlySpan<double> values, double multiplier = 1.5)
    {
        if (!double.IsFinite(multiplier) || multiplier <= 0) throw new ArgumentOutOfRangeException(nameof(multiplier));
        var summary = DescriptiveStatistics.Summarize(values);
        double width = (summary.ThirdQuartile - summary.FirstQuartile) * multiplier;
        var mask = new bool[values.Length];
        for (int i = 0; i < values.Length; i++) mask[i] = values[i] < summary.FirstQuartile - width || values[i] > summary.ThirdQuartile + width;
        return mask;
    }

    /// <summary>Copies selected rows across numeric columns, keeping row alignment.</summary>
    public static double[][] ExtractRows(IReadOnlyList<double[]> columns, ReadOnlySpan<bool> include)
    {
        ArgumentNullException.ThrowIfNull(columns);
        int count = 0;
        foreach (bool selected in include) if (selected) count++;
        var result = new double[columns.Count][];
        for (int c = 0; c < columns.Count; c++)
        {
            if (columns[c].Length != include.Length) throw new ArgumentException("Column and mask lengths must match.", nameof(columns));
            result[c] = new double[count];
            int target = 0;
            for (int r = 0; r < include.Length; r++) if (include[r]) result[c][target++] = columns[c][r];
        }
        return result;
    }

    /// <summary>Returns a stable first-occurrence mask for a numeric key, treating all NaNs as one key.</summary>
    public static bool[] UniqueRows(ReadOnlySpan<double> keys)
    {
        var seen = new HashSet<double>();
        var include = new bool[keys.Length];
        for (int i = 0; i < keys.Length; i++) include[i] = seen.Add(keys[i]);
        return include;
    }

    /// <summary>Computes grouped finite means by numeric key, omitting rows with missing key or value.</summary>
    public static IReadOnlyDictionary<double, double> GroupMeans(ReadOnlySpan<double> keys, ReadOnlySpan<double> values)
    {
        if (keys.Length != values.Length) throw new ArgumentException("Key and value lengths must match.", nameof(keys));
        var groups = new Dictionary<double, (int Count, double Mean)>();
        for (int i = 0; i < keys.Length; i++)
        {
            if (double.IsNaN(keys[i]) || double.IsNaN(values[i])) continue;
            if (!double.IsFinite(keys[i]) || !double.IsFinite(values[i])) throw new ArgumentException("Infinite observations are invalid.", nameof(values));
            groups.TryGetValue(keys[i], out var state);
            groups[keys[i]] = (state.Count + 1, state.Mean + (values[i] - state.Mean) / (state.Count + 1));
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<double, double>(groups.ToDictionary(group => group.Key, group => group.Value.Mean));
    }
}
