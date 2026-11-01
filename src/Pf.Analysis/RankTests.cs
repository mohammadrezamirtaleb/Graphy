namespace Pf.Analysis;

/// <summary>Rank and contingency tests with explicit asymptotic tail probabilities.</summary>
public static class RankTests
{
    /// <summary>Two-sided Mann–Whitney U with average ranks, tie correction, and 0.5 continuity correction.</summary>
    public static HypothesisResult MannWhitney(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        var a = DescriptiveStatistics.FiniteValues(first); var b = DescriptiveStatistics.FiniteValues(second);
        if (a.Length == 0 || b.Length == 0) throw new ArgumentException("Both samples must contain observations.", nameof(first));
        var pooled = a.Concat(b).ToArray();
        var (ranks, ties) = Rank(pooled);
        double sum = 0;
        for (int i = 0; i < a.Length; i++) sum += ranks[i];
        double product = (double)a.Length * b.Length, u = sum - a.Length * (a.Length + 1.0) / 2;
        double variance = product / 12 * (pooled.Length + 1 - ties / (pooled.Length * (pooled.Length - 1.0)));
        if (variance <= 0) throw new ArgumentException("Ranks must vary.", nameof(first));
        double z = Math.Max(0, Math.Abs(u - product / 2) - 0.5) / Math.Sqrt(variance);
        return new("Mann–Whitney U (normal approximation)", u, Probability.NormalTwoTail(z), double.NaN,
            2 * u / product - 1, "Rank-biserial correlation");
    }

    /// <summary>Two-sided Wilcoxon signed-rank; zero differences and incomplete pairs are omitted.</summary>
    public static HypothesisResult Wilcoxon(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        if (first.Length != second.Length) throw new ArgumentException("Paired samples must have equal lengths.", nameof(second));
        var differences = new List<double>();
        for (int i = 0; i < first.Length; i++)
        {
            if (double.IsInfinity(first[i]) || double.IsInfinity(second[i])) throw new ArgumentException("Infinite observations are invalid.", nameof(first));
            double delta = first[i] - second[i];
            if (!double.IsNaN(delta) && delta != 0) differences.Add(delta);
        }
        int n = differences.Count;
        if (n == 0) return new("Wilcoxon signed-rank (normal approximation)", 0, 1, double.NaN, 0, "Matched rank-biserial correlation");
        var (ranks, ties) = Rank(differences.Select(Math.Abs).ToArray());
        double positive = 0;
        for (int i = 0; i < n; i++) if (differences[i] > 0) positive += ranks[i];
        double total = n * (n + 1.0) / 2, variance = n * (n + 1.0) * (2 * n + 1.0) / 24 - ties / 48;
        double z = Math.Max(0, Math.Abs(positive - total / 2) - 0.5) / Math.Sqrt(variance);
        return new("Wilcoxon signed-rank (normal approximation)", Math.Min(positive, total - positive),
            Probability.NormalTwoTail(z), double.NaN, (2 * positive - total) / total, "Matched rank-biserial correlation");
    }

    /// <summary>Kruskal–Wallis test with tied-rank correction and asymptotic chi-squared tail.</summary>
    public static HypothesisResult KruskalWallis(IReadOnlyList<double[]> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        if (groups.Count < 2) throw new ArgumentException("At least two groups are required.", nameof(groups));
        var clean = groups.Select(group => DescriptiveStatistics.FiniteValues(group)).ToArray();
        if (clean.Any(group => group.Length == 0)) throw new ArgumentException("Each group needs observations.", nameof(groups));
        var pooled = clean.SelectMany(group => group).ToArray();
        if (pooled.Length <= groups.Count) throw new ArgumentException("More observations than groups are required.", nameof(groups));
        var (ranks, ties) = Rank(pooled);
        double sum = 0; int offset = 0;
        foreach (var group in clean)
        {
            double rankSum = 0;
            for (int i = 0; i < group.Length; i++) rankSum += ranks[offset++];
            sum += rankSum * rankSum / group.Length;
        }
        double n = pooled.Length, correction = 1 - ties / (n * n * n - n);
        if (correction <= 0) throw new ArgumentException("Ranks must vary.", nameof(groups));
        double h = Math.Max(0, (12 * sum / (n * (n + 1)) - 3 * (n + 1)) / correction);
        return new("Kruskal–Wallis (chi-squared approximation)", h, Probability.ChiSquaredSurvival(h, groups.Count - 1),
            groups.Count - 1, Math.Clamp((h - groups.Count + 1) / (n - groups.Count), 0, 1), "Epsilon squared");
    }

    /// <summary>Pearson chi-squared contingency test without Yates correction. Check expected-cell adequacy separately.</summary>
    public static HypothesisResult ChiSquare(IReadOnlyList<double[]> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count < 2 || rows[0].Length < 2) throw new ArgumentException("Use at least a 2×2 contingency table.", nameof(rows));
        int columns = rows[0].Length;
        var totals = new double[rows.Count]; var columnTotals = new double[columns];
        for (int r = 0; r < rows.Count; r++)
        {
            if (rows[r].Length != columns) throw new ArgumentException("The table must be rectangular.", nameof(rows));
            for (int c = 0; c < columns; c++)
            {
                double value = rows[r][c];
                if (!double.IsFinite(value) || value < 0 || value != Math.Truncate(value)) throw new ArgumentException("Counts must be finite nonnegative integers.", nameof(rows));
                totals[r] += value; columnTotals[c] += value;
            }
        }
        if (totals.Any(value => value <= 0) || columnTotals.Any(value => value <= 0)) throw new ArgumentException("Every marginal total must be positive.", nameof(rows));
        double n = totals.Sum(), statistic = 0;
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < columns; c++)
            {
                double expected = totals[r] * columnTotals[c] / n;
                statistic += Math.Pow(rows[r][c] - expected, 2) / expected;
            }
        int df = (rows.Count - 1) * (columns - 1);
        return new("Pearson chi-squared", statistic, Probability.ChiSquaredSurvival(statistic, df), df,
            Math.Sqrt(statistic / (n * Math.Min(rows.Count - 1, columns - 1))), "Cramér's V");
    }

    private static (double[] Ranks, double TieSum) Rank(double[] values)
    {
        var order = Enumerable.Range(0, values.Length).ToArray();
        Array.Sort(order, (a, b) => values[a].CompareTo(values[b]));
        var ranks = new double[values.Length];
        double tieSum = 0;
        for (int start = 0; start < order.Length;)
        {
            int end = start + 1;
            while (end < order.Length && values[order[start]] == values[order[end]]) end++;
            double rank = (start + 1.0 + end) / 2, size = end - start;
            for (int i = start; i < end; i++) ranks[order[i]] = rank;
            tieSum += size * size * size - size; start = end;
        }
        return (ranks, tieSum);
    }
}
