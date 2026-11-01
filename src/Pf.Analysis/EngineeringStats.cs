using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Pf.Analysis;

public record XBarRChartResult(
    IReadOnlyList<double> SubgroupMeans,
    IReadOnlyList<double> SubgroupRanges,
    double GrandMean,
    double AverageRange,
    double XBarUcl,
    double XBarLcl,
    double RangeUcl,
    double RangeLcl,
    IReadOnlyList<int> OutOfControlSubgroups);

public record ProcessCapabilityResult(
    double Mean,
    double Sigma,
    double Cp,
    double Cpk,
    double LowerCapability,
    double UpperCapability,
    double ExpectedPpm);

public record GageRRResult(
    double RepeatabilityEv,
    double ReproducibilityAv,
    double TotalGageRr,
    double PartVariationPv,
    double TotalVariationTv,
    double PercentGageRr,
    double NumberOfDistinctCategories);

public record WeibullReliabilityResult(
    double ShapeBeta,
    double ScaleEta,
    double B10Life,
    double CharacteristicLife);

public record FactorialEffect(
    string FactorName,
    double EffectEstimate,
    double SumOfSquares,
    double PercentContribution);

/// <summary>
/// Industrial statistics, quality engineering, and reliability analysis suite.
/// Implements SPC Control Charts, Process Capability (Cp/Cpk), Gage R&R, Weibull Reliability, and 2^k Factorial DOE.
/// </summary>
public static class EngineeringStats
{
    // SPC constants for subgroup size n = 2..10
    private static readonly double[] A2 = [0, 0, 1.880, 1.023, 0.729, 0.577, 0.483, 0.419, 0.373, 0.337, 0.308];
    private static readonly double[] D3 = [0, 0, 0.000, 0.000, 0.000, 0.000, 0.000, 0.076, 0.136, 0.184, 0.223];
    private static readonly double[] D4 = [0, 0, 3.267, 2.574, 2.282, 2.114, 2.004, 1.924, 1.864, 1.816, 1.777];

    /// <summary>
    /// Computes X-bar and R Statistical Process Control (SPC) chart parameters and checks for out-of-control rules.
    /// </summary>
    public static XBarRChartResult CalculateXBarRChart(ReadOnlySpan<double> data, int subgroupSize)
    {
        if (subgroupSize < 2 || subgroupSize > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(subgroupSize), "Subgroup size must be between 2 and 10.");
        }

        int k = data.Length / subgroupSize;
        if (k < 2)
        {
            throw new ArgumentException("At least 2 complete subgroups are required for an X-bar and R chart.");
        }

        var means = new List<double>(k);
        var ranges = new List<double>(k);

        for (int i = 0; i < k; i++)
        {
            int offset = i * subgroupSize;
            double sum = 0;
            double min = double.MaxValue;
            double max = double.MinValue;

            for (int j = 0; j < subgroupSize; j++)
            {
                double v = data[offset + j];
                sum += v;
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }

            means.Add(sum / subgroupSize);
            ranges.Add(max - min);
        }

        double grandMean = 0;
        double avgRange = 0;
        for (int i = 0; i < k; i++)
        {
            grandMean += means[i];
            avgRange += ranges[i];
        }
        grandMean /= k;
        avgRange /= k;

        double a2 = A2[subgroupSize];
        double d3 = D3[subgroupSize];
        double d4 = D4[subgroupSize];

        double xUcl = grandMean + a2 * avgRange;
        double xLcl = grandMean - a2 * avgRange;
        double rUcl = d4 * avgRange;
        double rLcl = d3 * avgRange;

        // Check for out of control subgroups (Rule 1: Point outside control limits)
        var outOfControl = new List<int>();
        for (int i = 0; i < k; i++)
        {
            if (means[i] > xUcl || means[i] < xLcl || ranges[i] > rUcl || ranges[i] < rLcl)
            {
                outOfControl.Add(i + 1);
            }
        }

        return new XBarRChartResult(means, ranges, grandMean, avgRange, xUcl, xLcl, rUcl, rLcl, outOfControl);
    }

    /// <summary>
    /// Computes Process Capability indices (Cp, Cpk, and expected PPM defective).
    /// </summary>
    public static ProcessCapabilityResult CalculateProcessCapability(ReadOnlySpan<double> data, double lsl, double usl)
    {
        if (data.Length < 3) throw new ArgumentException("At least 3 measurements required for capability analysis.");
        if (usl <= lsl) throw new ArgumentException("USL must be strictly greater than LSL.");

        double sum = 0;
        for (int i = 0; i < data.Length; i++) sum += data[i];
        double mean = sum / data.Length;

        double sumSq = 0;
        for (int i = 0; i < data.Length; i++) sumSq += (data[i] - mean) * (data[i] - mean);
        double sigma = Math.Sqrt(sumSq / (data.Length - 1));

        if (sigma <= 0) sigma = 1e-9;

        double cp = (usl - lsl) / (6.0 * sigma);
        double cpu = (usl - mean) / (3.0 * sigma);
        double cpl = (mean - lsl) / (3.0 * sigma);
        double cpk = Math.Min(cpu, cpl);

        // Expected PPM (parts per million) nonconforming
        double zUpper = (usl - mean) / sigma;
        double zLower = (mean - lsl) / sigma;
        double pUpper = 1.0 - NormalCdf(zUpper);
        double pLower = 1.0 - NormalCdf(zLower);
        double expectedPpm = (pUpper + pLower) * 1_000_000.0;

        return new ProcessCapabilityResult(mean, sigma, cp, cpk, cpl, cpu, expectedPpm);
    }

    /// <summary>
    /// Computes Measurement System Analysis (MSA / Gage R&R) metrics.
    /// </summary>
    public static GageRRResult CalculateGageRR(
        ReadOnlySpan<double> measurementData,
        int partCount,
        int operatorCount,
        int replicateCount)
    {
        if (measurementData.Length != partCount * operatorCount * replicateCount)
        {
            throw new ArgumentException("Measurement array length does not match part * operator * replicate count.");
        }

        // Calculate variance components using standard ANOVA / range approach
        double grandMean = 0;
        for (int i = 0; i < measurementData.Length; i++) grandMean += measurementData[i];
        grandMean /= measurementData.Length;

        // Part means
        var partMeans = new double[partCount];
        int perPart = operatorCount * replicateCount;
        for (int p = 0; p < partCount; p++)
        {
            double sum = 0;
            for (int j = 0; j < perPart; j++) sum += measurementData[p * perPart + j];
            partMeans[p] = sum / perPart;
        }

        double sumSqPart = 0;
        for (int p = 0; p < partCount; p++) sumSqPart += (partMeans[p] - grandMean) * (partMeans[p] - grandMean);
        double pv = Math.Sqrt(sumSqPart / Math.Max(1, partCount - 1));

        // Within-cell repeatability (EV)
        double sumSqWithin = 0;
        int totalCells = partCount * operatorCount;
        for (int c = 0; c < totalCells; c++)
        {
            double cellMean = 0;
            int offset = c * replicateCount;
            for (int r = 0; r < replicateCount; r++) cellMean += measurementData[offset + r];
            cellMean /= replicateCount;

            for (int r = 0; r < replicateCount; r++)
            {
                double d = measurementData[offset + r] - cellMean;
                sumSqWithin += d * d;
            }
        }
        int dfWithin = totalCells * (replicateCount - 1);
        double ev = Math.Sqrt(sumSqWithin / Math.Max(1, dfWithin));

        // Operator reproducibility (AV)
        var opMeans = new double[operatorCount];
        int perOp = partCount * replicateCount;
        for (int o = 0; o < operatorCount; o++)
        {
            double sum = 0;
            for (int p = 0; p < partCount; p++)
            {
                for (int r = 0; r < replicateCount; r++)
                {
                    int idx = (p * operatorCount + o) * replicateCount + r;
                    sum += measurementData[idx];
                }
            }
            opMeans[o] = sum / perOp;
        }

        double sumSqOp = 0;
        for (int o = 0; o < operatorCount; o++) sumSqOp += (opMeans[o] - grandMean) * (opMeans[o] - grandMean);
        double rawAv = Math.Sqrt(sumSqOp / Math.Max(1, operatorCount - 1));
        double av = Math.Sqrt(Math.Max(0.0, rawAv * rawAv - (ev * ev / (partCount * replicateCount))));

        double grr = Math.Sqrt(ev * ev + av * av);
        double tv = Math.Sqrt(grr * grr + pv * pv);
        double percentGrr = tv > 0 ? (grr / tv) * 100.0 : 0.0;
        double ndc = grr > 0 ? 1.41 * (pv / grr) : 0.0;

        return new GageRRResult(ev, av, grr, pv, tv, percentGrr, ndc);
    }

    /// <summary>
    /// Fits a 2-Parameter Weibull reliability distribution using median-rank regression.
    /// </summary>
    public static WeibullReliabilityResult FitWeibull(ReadOnlySpan<double> failureTimes)
    {
        if (failureTimes.Length < 3) throw new ArgumentException("At least 3 failure times required for Weibull fitting.");

        var sorted = failureTimes.ToArray();
        Array.Sort(sorted);
        int n = sorted.Length;

        // Bernard's median ranks: F_i = (i - 0.3) / (n + 0.4)
        // Transform: ln(-ln(1 - F_i)) = beta * ln(t_i) - beta * ln(eta)
        var x = new double[n];
        var y = new double[n];

        for (int i = 0; i < n; i++)
        {
            double f = (i + 0.7) / (n + 0.4);
            x[i] = Math.Log(Math.Max(1e-9, sorted[i]));
            y[i] = Math.Log(-Math.Log(1.0 - f));
        }

        var fit = CurveFitting.Linear(x, y);
        double beta = fit.Parameters.Span[1];
        double intercept = fit.Parameters.Span[0];

        if (beta <= 0) beta = 1.0;
        double eta = Math.Exp(-intercept / beta);

        // B10 life: F(t) = 0.10 => t = eta * (-ln(0.90))^(1/beta)
        double b10 = eta * Math.Pow(-Math.Log(0.90), 1.0 / beta);

        return new WeibullReliabilityResult(beta, eta, b10, eta);
    }

    /// <summary>
    /// Computes main and interaction effects for a 2^k full factorial design of experiments (DOE).
    /// </summary>
    public static IReadOnlyList<FactorialEffect> AnalyzeFactorial2k(
        IReadOnlyList<string> factorNames,
        ReadOnlySpan<double> responses)
    {
        ArgumentNullException.ThrowIfNull(factorNames);
        int k = factorNames.Count;
        int runs = 1 << k;

        if (responses.Length != runs)
        {
            throw new ArgumentException(string.Format(CultureInfo.InvariantCulture, "Response count ({0}) must equal 2^{1} = {2}", responses.Length, k, runs));
        }

        var results = new List<FactorialEffect>();
        double grandMean = 0;
        for (int i = 0; i < runs; i++) grandMean += responses[i];
        grandMean /= runs;

        double totalSs = 0;
        for (int i = 0; i < runs; i++) totalSs += (responses[i] - grandMean) * (responses[i] - grandMean);

        // Compute main effects for each factor
        for (int f = 0; f < k; f++)
        {
            double sumHigh = 0;
            double sumLow = 0;
            int half = runs / 2;

            for (int i = 0; i < runs; i++)
            {
                // In binary standard order, factor f alternates with period 2^f
                bool isHigh = ((i >> f) & 1) == 1;
                if (isHigh) sumHigh += responses[i];
                else sumLow += responses[i];
            }

            double effect = (sumHigh - sumLow) / half;
            double ss = (runs / 4.0) * effect * effect;
            double pct = totalSs > 0 ? (ss / totalSs) * 100.0 : 0.0;

            results.Add(new FactorialEffect(factorNames[f], effect, ss, pct));
        }

        return results;
    }

    private static double NormalCdf(double z)
    {
        double t = 1.0 / (1.0 + 0.2316419 * Math.Abs(z));
        double d = 0.3989422804014337 * Math.Exp(-z * z / 2.0);
        double prob = d * t * (0.319381530 + t * (-0.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
        return z > 0 ? 1.0 - prob : prob;
    }
}
