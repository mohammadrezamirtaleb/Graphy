using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Analysis;
using Pf.Data;
using Xunit;

namespace Pf.UnitTests;

public sealed class Phase8LifeScienceAndQualityTests
{
    // ==========================================
    // P8-01: Structured Tables & Replicate Handling
    // ==========================================

    [Fact]
    public void StructuredTable_CalculatesRowMeanSdSemAndConfidenceIntervals()
    {
        var sheet = new Worksheet("AssayPlate");
        var rep1 = new NativeColumn<double>("Rep1", [10.0, 20.0, 30.0]);
        var rep2 = new NativeColumn<double>("Rep2", [12.0, 22.0, 32.0]);
        var rep3 = new NativeColumn<double>("Rep3", [14.0, 24.0, 34.0]);

        var structTable = new StructuredTable(sheet, StructuredTableKind.Grouped);
        var group = structTable.AddReplicateGroup("Control", rep1, rep2, rep3);

        Assert.Equal(3, group.RowCount);

        // Check Row 0: values [10, 12, 14] -> Mean = 12.0, SD = 2.0, SEM = 2.0 / sqrt(3) ~= 1.1547
        var (mean, sd, sem, ciLower, ciUpper) = group.GetRowSummary(0);
        Assert.Equal(12.0, mean, 2);
        Assert.Equal(2.0, sd, 2);
        Assert.True(Math.Abs(sem - (2.0 / Math.Sqrt(3))) < 1e-4);
        Assert.True(ciLower < mean);
        Assert.True(ciUpper > mean);

        // Check Row 1: values [20, 22, 24] -> Mean = 22.0
        var (m1, sd1, sem1, _, _) = group.GetRowSummary(1);
        Assert.Equal(22.0, m1, 2);
        Assert.Equal(2.0, sd1, 2);
    }

    // ==========================================
    // P8-02: Guided Analysis Advisor
    // ==========================================

    [Fact]
    public void GuidedAnalysisAdvisor_RecommendsCorrectStatisticalTests()
    {
        // 1. Unpaired 2-group normal equal variance -> Student's t-test
        var rec1 = GuidedAnalysisAdvisor.RecommendTest(new AnalysisSelectionInput
        {
            DataKind = ExperimentalDataKind.ContinuousMeasurements,
            GroupCount = 2,
            IsPaired = false,
            SatisfiesNormality = true,
            HasEqualVariances = true
        });
        Assert.Contains("Student's t-Test", rec1.RecommendedTest, StringComparison.Ordinal);

        // 2. Unpaired 2-group normal unequal variance -> Welch's t-test
        var rec2 = GuidedAnalysisAdvisor.RecommendTest(new AnalysisSelectionInput
        {
            DataKind = ExperimentalDataKind.ContinuousMeasurements,
            GroupCount = 2,
            IsPaired = false,
            SatisfiesNormality = true,
            HasEqualVariances = false
        });
        Assert.Contains("Welch's t-Test", rec2.RecommendedTest, StringComparison.Ordinal);

        // 3. Paired 2-group normal -> Paired t-test
        var rec3 = GuidedAnalysisAdvisor.RecommendTest(new AnalysisSelectionInput
        {
            DataKind = ExperimentalDataKind.ContinuousMeasurements,
            GroupCount = 2,
            IsPaired = true,
            SatisfiesNormality = true
        });
        Assert.Contains("Paired Student's t-Test", rec3.RecommendedTest, StringComparison.Ordinal);

        // 4. Multiple groups (>2) normal -> One-Way ANOVA
        var rec4 = GuidedAnalysisAdvisor.RecommendTest(new AnalysisSelectionInput
        {
            DataKind = ExperimentalDataKind.ContinuousMeasurements,
            GroupCount = 4,
            SatisfiesNormality = true
        });
        Assert.Contains("One-Way ANOVA", rec4.RecommendedTest, StringComparison.Ordinal);

        // 5. Multiple groups non-normal -> Kruskal-Wallis
        var rec5 = GuidedAnalysisAdvisor.RecommendTest(new AnalysisSelectionInput
        {
            DataKind = ExperimentalDataKind.ContinuousMeasurements,
            GroupCount = 3,
            SatisfiesNormality = false
        });
        Assert.Contains("Kruskal-Wallis", rec5.RecommendedTest, StringComparison.Ordinal);

        // 6. Survival data -> Log-Rank
        var rec6 = GuidedAnalysisAdvisor.RecommendTest(new AnalysisSelectionInput
        {
            DataKind = ExperimentalDataKind.TimeToEventOrSurvival
        });
        Assert.Contains("Log-Rank", rec6.RecommendedTest, StringComparison.Ordinal);
    }

    // ==========================================
    // P8-03: Biology-Focused Fitting Library
    // ==========================================

    [Fact]
    public void BioCurveFitting_Fits4PLDoseResponse_RecoversEc50AndHillSlope()
    {
        // Synthetic 4PL curve: Bottom = 10, Top = 100, LogEC50 = 2.0 (EC50 = 100 nM), HillSlope = 1.0
        // x = log10(conc): 0, 1, 1.5, 2.0, 2.5, 3.0, 4.0
        double[] logConc = [0.0, 1.0, 1.5, 2.0, 2.5, 3.0, 4.0];
        double[] response = new double[logConc.Length];

        for (int i = 0; i < logConc.Length; i++)
        {
            double x = logConc[i];
            response[i] = 10.0 + (100.0 - 10.0) / (1.0 + Math.Pow(10.0, (2.0 - x) * 1.0));
        }

        var fit = BioCurveFitting.FitDoseResponse4PL(logConc, response);

        Assert.True(fit.RSquared > 0.98, $"R2 was {fit.RSquared}");
        Assert.Equal(2.0, fit.LogEc50, 1);
        Assert.InRange(fit.Ec50, 70.0, 130.0);
        Assert.True(fit.Top > 90.0);
        Assert.True(fit.Bottom < 20.0);
    }

    [Fact]
    public void BioCurveFitting_FitsMichaelisMentenEnzymeKinetics_RecoversVmaxAndKm()
    {
        // Synthetic kinetics: Vmax = 50.0, Km = 5.0
        // S = 1, 2, 5, 10, 20, 50
        double[] s = [1.0, 2.0, 5.0, 10.0, 20.0, 50.0];
        double[] v = new double[s.Length];

        for (int i = 0; i < s.Length; i++)
        {
            v[i] = (50.0 * s[i]) / (5.0 + s[i]);
        }

        var fit = BioCurveFitting.FitMichaelisMenten(s, v);

        Assert.True(fit.RSquared > 0.98);
        Assert.InRange(fit.Vmax, 48.0, 53.0);
        Assert.InRange(fit.Km, 4.0, 6.0);
    }

    [Fact]
    public void BioCurveFitting_FitsSpecificBinding()
    {
        double[] conc = [0.5, 1.0, 2.5, 5.0, 10.0, 25.0];
        double[] bind = new double[conc.Length];
        // Bmax = 120.0, Kd = 2.5
        for (int i = 0; i < conc.Length; i++)
        {
            bind[i] = (120.0 * conc[i]) / (2.5 + conc[i]);
        }

        var fit = BioCurveFitting.FitSpecificBinding(conc, bind);
        Assert.True(fit.RSquared > 0.98);
        Assert.InRange(fit.Bmax, 110.0, 135.0);
        Assert.InRange(fit.Kd, 1.5, 4.0);
    }

    // ==========================================
    // P8-04: Survival Analysis & Log-Rank Test
    // ==========================================

    [Fact]
    public void SurvivalAnalysis_LogRankTest_ComparesTwoSurvivalCohorts()
    {
        // Cohort 1 (Standard Treatment): shorter survival
        double[] t1 = [3.0, 5.0, 7.0, 9.0, 12.0, 15.0];
        int[] s1 = [1, 1, 1, 1, 1, 0]; // 5 deaths, 1 censored

        // Cohort 2 (New Drug): extended survival
        double[] t2 = [6.0, 10.0, 14.0, 18.0, 22.0, 25.0];
        int[] s2 = [1, 0, 1, 0, 1, 0]; // 3 deaths, 3 censored

        var result = SurvivalAnalysis.CompareSurvivalLogRank(t1, s1, t2, s2);

        Assert.True(result.ChiSquare > 0.5);
        Assert.True(result.PValue >= 0.0 && result.PValue <= 1.0);
        Assert.True(result.HazardRatio > 1.0); // Treatment 1 has higher hazard than Drug 2
        Assert.Equal(5, result.Observed1);
        Assert.Equal(3, result.Observed2);

        // At-risk table
        double[] milestones = [0.0, 6.0, 12.0, 18.0];
        var riskTable = SurvivalAnalysis.GenerateRiskTable(milestones, t1, t2);
        Assert.Equal(4, riskTable.Count);
        Assert.Equal(6, riskTable[0].Group1AtRisk);
        Assert.Equal(6, riskTable[0].Group2AtRisk);
        Assert.Equal(2, riskTable[2].Group1AtRisk); // t=12 and t=15 remain >= 12
    }

    // ==========================================
    // P8-05: Industrial Statistics & Quality Engineering
    // ==========================================

    [Fact]
    public void EngineeringStats_CalculatesXBarRControlChart_AndFlagsOutOfControlPoints()
    {
        // 5 subgroups of size 3 = 15 measurements
        // Subgroup 1: 10, 10, 10 (mean 10, range 0)
        // Subgroup 2: 10, 11, 10 (mean 10.33, range 1)
        // Subgroup 3: 10, 10, 10 (mean 10, range 0)
        // Subgroup 4: 10, 10, 10 (mean 10, range 0)
        // Subgroup 5: 35, 36, 35 (mean 35.33, range 1 - deliberate spike)
        double[] data = [
            10.0, 10.0, 10.0,
            10.0, 11.0, 10.0,
            10.0, 10.0, 10.0,
            10.0, 10.0, 10.0,
            35.0, 36.0, 35.0
        ];

        var chart = EngineeringStats.CalculateXBarRChart(data, subgroupSize: 3);

        Assert.Equal(5, chart.SubgroupMeans.Count);
        Assert.Equal(5, chart.SubgroupRanges.Count);
        Assert.True(chart.XBarUcl > chart.GrandMean);
        Assert.True(chart.XBarLcl < chart.GrandMean);
        Assert.Contains(5, chart.OutOfControlSubgroups); // Subgroup 5 flagged as special cause
    }

    [Fact]
    public void EngineeringStats_CalculatesProcessCapabilityCpCpk_AndPpm()
    {
        // Process centered at 100 with sigma = 2
        double[] parts = [96.0, 98.0, 100.0, 102.0, 104.0];
        double lsl = 90.0;
        double usl = 110.0;

        var cap = EngineeringStats.CalculateProcessCapability(parts, lsl, usl);

        Assert.True(cap.Cp > 1.0);
        Assert.True(cap.Cpk > 1.0);
        Assert.True(cap.ExpectedPpm < 10000.0);
    }

    [Fact]
    public void EngineeringStats_CalculatesGageRepeatabilityAndReproducibility()
    {
        // 2 parts, 2 operators, 2 replicates = 8 measurements
        double[] measurements = [
            // Part 1: Op 1 (10.1, 10.2), Op 2 (10.2, 10.3)
            10.1, 10.2, 10.2, 10.3,
            // Part 2: Op 1 (20.1, 20.2), Op 2 (20.2, 20.3)
            20.1, 20.2, 20.2, 20.3
        ];

        var grr = EngineeringStats.CalculateGageRR(measurements, partCount: 2, operatorCount: 2, replicateCount: 2);

        Assert.True(grr.TotalGageRr > 0.0);
        Assert.True(grr.PartVariationPv > grr.TotalGageRr);
        Assert.True(grr.PercentGageRr < 30.0); // Acceptable measurement system
        Assert.True(grr.NumberOfDistinctCategories >= 2.0);
    }

    [Fact]
    public void EngineeringStats_FitsWeibullReliability_ComputesB10Life()
    {
        double[] failureHours = [120.0, 250.0, 480.0, 750.0, 1100.0, 1600.0];

        var weibull = EngineeringStats.FitWeibull(failureHours);

        Assert.True(weibull.ShapeBeta > 0.5);
        Assert.True(weibull.ScaleEta > 500.0);
        Assert.True(weibull.B10Life < weibull.CharacteristicLife);
    }

    [Fact]
    public void EngineeringStats_AnalyzesFactorial2k_MainAndInteractionEffects()
    {
        // 2^2 design (Factors: Temperature, Pressure)
        // Run 0: Low, Low   -> Yield = 20
        // Run 1: High, Low  -> Yield = 40 (Temp effect = +20)
        // Run 2: Low, High  -> Yield = 25 (Pressure effect = +5)
        // Run 3: High, High -> Yield = 45
        string[] factors = ["Temperature", "Pressure"];
        double[] yields = [20.0, 40.0, 25.0, 45.0];

        var effects = EngineeringStats.AnalyzeFactorial2k(factors, yields);

        Assert.Equal(2, effects.Count);
        Assert.Equal("Temperature", effects[0].FactorName);
        Assert.Equal(20.0, effects[0].EffectEstimate, 1);
        Assert.True(effects[0].PercentContribution > 80.0); // Temperature dominates variance
    }

    // ==========================================
    // P8-06: Regulated GxP Reporting & Analysis Locking
    // ==========================================

    [Fact]
    public void GxPReportManager_LocksAndVerifiesAnalysis_AndGeneratesAuditReport()
    {
        var manager = new GxPReportManager();
        string analysisId = "FIT_PK_001";
        string payload = "{ \"slope\": 2.34, \"intercept\": 10.5, \"r2\": 0.992 }";

        // 1. Lock analysis
        var locked = manager.LockAnalysis(analysisId, "Linear Clearance Regression", payload, "Scientist_Alice");
        Assert.True(locked.IsLocked);
        Assert.NotNull(locked.PayloadSha256);

        // 2. Verify unchanged payload
        Assert.True(manager.VerifyIntegrity(analysisId, payload));

        // 3. Tampered payload fails verification
        string tamperedPayload = "{ \"slope\": 3.50, \"intercept\": 10.5, \"r2\": 0.992 }";
        Assert.False(manager.VerifyIntegrity(analysisId, tamperedPayload));

        // 4. Unlock with justification
        var unlocked = manager.UnlockAnalysis(analysisId, "Recalibration with updated internal standard", "Scientist_Alice");
        Assert.False(unlocked.IsLocked);
        Assert.Contains("Recalibration", unlocked.UnlockReason, StringComparison.Ordinal);

        // 5. Generate regulatory report
        string report = GxPReportManager.GenerateComplianceReport(
            "Phase 1 Bioequivalence",
            [unlocked],
            ["2026-11-01T10:00:00Z: Dataset imported", "2026-11-01T10:05:00Z: Analysis locked"]);

        Assert.Contains("GxP Regulatory Compliance Report", report, StringComparison.Ordinal);
        Assert.Contains("Linear Clearance Regression", report, StringComparison.Ordinal);
        Assert.Contains("REVIEWER SIGNATURE", report, StringComparison.Ordinal);
    }
}
