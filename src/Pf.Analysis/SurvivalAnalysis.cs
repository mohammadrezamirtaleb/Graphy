using System;
using System.Collections.Generic;

namespace Pf.Analysis;

public record LogRankResult(
    double ChiSquare,
    double PValue,
    double HazardRatio,
    double HrCiLower,
    double HrCiUpper,
    int Observed1,
    double Expected1,
    int Observed2,
    double Expected2);

public record RiskTableMilestone(
    double Time,
    int Group1AtRisk,
    int Group2AtRisk);

/// <summary>
/// Clinical and life science survival analysis suite (Kaplan-Meier, Log-Rank test, Hazard Ratio, and At-Risk tables).
/// </summary>
public static class SurvivalAnalysis
{
    /// <summary>
    /// Computes the Log-Rank (Mantel-Cox) test and Mantel-Haenszel Hazard Ratio comparing two cohorts.
    /// status is 1 for event/death, 0 for censored.
    /// </summary>
    public static LogRankResult CompareSurvivalLogRank(
        ReadOnlySpan<double> time1,
        ReadOnlySpan<int> status1,
        ReadOnlySpan<double> time2,
        ReadOnlySpan<int> status2)
    {
        if (time1.Length != status1.Length || time2.Length != status2.Length)
        {
            throw new ArgumentException("Time and status arrays must match in length.");
        }

        // Collect all distinct event times across both cohorts
        var eventTimes = new SortedSet<double>();
        for (int i = 0; i < time1.Length; i++)
        {
            if (status1[i] == 1) eventTimes.Add(time1[i]);
        }
        for (int i = 0; i < time2.Length; i++)
        {
            if (status2[i] == 1) eventTimes.Add(time2[i]);
        }

        int totalO1 = 0;
        int totalO2 = 0;
        double totalE1 = 0.0;
        double totalE2 = 0.0;
        double totalV = 0.0;

        foreach (double t in eventTimes)
        {
            int n1 = 0, n2 = 0;
            int d1 = 0, d2 = 0;

            for (int i = 0; i < time1.Length; i++)
            {
                if (time1[i] >= t) n1++;
                if (Math.Abs(time1[i] - t) < 1e-9 && status1[i] == 1) d1++;
            }

            for (int i = 0; i < time2.Length; i++)
            {
                if (time2[i] >= t) n2++;
                if (Math.Abs(time2[i] - t) < 1e-9 && status2[i] == 1) d2++;
            }

            int N = n1 + n2;
            int D = d1 + d2;

            if (N > 1 && D > 0)
            {
                double e1 = (double)n1 * D / N;
                double e2 = (double)n2 * D / N;
                double v = ((double)n1 * n2 * D * (N - D)) / ((double)N * N * (N - 1));

                totalO1 += d1;
                totalO2 += d2;
                totalE1 += e1;
                totalE2 += e2;
                totalV += v;
            }
        }

        double chiSq = totalV > 0 ? ((totalO1 - totalE1) * (totalO1 - totalE1)) / totalV : 0.0;
        double pValue = ChiSquarePValue1Df(chiSq);

        double hr = (totalE1 > 0 && totalE2 > 0 && totalO2 > 0)
            ? (totalO1 / totalE1) / (totalO2 / totalE2)
            : 1.0;

        double seLn = totalV > 0 ? 1.0 / Math.Sqrt(totalV) : 0.0;
        double hrLower = hr * Math.Exp(-1.96 * seLn);
        double hrUpper = hr * Math.Exp(1.96 * seLn);

        return new LogRankResult(chiSq, pValue, hr, hrLower, hrUpper, totalO1, totalE1, totalO2, totalE2);
    }

    /// <summary>
    /// Generates Number At Risk table at specified milestone timepoints.
    /// </summary>
    public static IReadOnlyList<RiskTableMilestone> GenerateRiskTable(
        ReadOnlySpan<double> milestones,
        ReadOnlySpan<double> time1,
        ReadOnlySpan<double> time2)
    {
        var result = new List<RiskTableMilestone>(milestones.Length);

        for (int m = 0; m < milestones.Length; m++)
        {
            double t = milestones[m];
            int r1 = 0, r2 = 0;

            for (int i = 0; i < time1.Length; i++)
            {
                if (time1[i] >= t) r1++;
            }
            for (int i = 0; i < time2.Length; i++)
            {
                if (time2[i] >= t) r2++;
            }

            result.Add(new RiskTableMilestone(t, r1, r2));
        }

        return result;
    }

    private static double ChiSquarePValue1Df(double chiSq)
    {
        if (chiSq <= 0.0) return 1.0;
        // For 1 df, chi-square p-value = erfc(sqrt(chiSq / 2))
        double z = Math.Sqrt(chiSq);
        return 2.0 * (1.0 - NormalCdf(z));
    }

    private static double NormalCdf(double x)
    {
        // Abramowitz and Stegun 7.1.26 approximation
        double t = 1.0 / (1.0 + 0.2316419 * Math.Abs(x));
        double d = 0.3989422804014337 * Math.Exp(-x * x / 2.0);
        double prob = d * t * (0.319381530 + t * (-0.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
        return x > 0 ? 1.0 - prob : prob;
    }
}
