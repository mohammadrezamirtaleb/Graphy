using System;
using System.Collections.Generic;

namespace Pf.Analysis;

public enum ExperimentalDataKind
{
    ContinuousMeasurements,
    FrequenciesOrCategories,
    TimeToEventOrSurvival
}

public class AnalysisSelectionInput
{
    public ExperimentalDataKind DataKind { get; set; } = ExperimentalDataKind.ContinuousMeasurements;
    public int GroupCount { get; set; } = 2;
    public bool IsPaired { get; set; }
    public bool SatisfiesNormality { get; set; } = true;
    public bool HasEqualVariances { get; set; } = true;
}

public class TestRecommendation
{
    public string RecommendedTest { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;
    public IReadOnlyList<string> AssumptionsToCheck { get; set; } = [];
    public string AlternativeTest { get; set; } = string.Empty;
}

/// <summary>
/// Guided analysis advisory engine recommending appropriate hypothesis tests and models
/// based on experimental design and statistical assumption verification.
/// </summary>
public static class GuidedAnalysisAdvisor
{
    public static TestRecommendation RecommendTest(AnalysisSelectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (input.DataKind == ExperimentalDataKind.TimeToEventOrSurvival)
        {
            return new TestRecommendation
            {
                RecommendedTest = "Log-Rank (Mantel-Cox) Test",
                Rationale = "Compares survival distributions across two or more patient or animal cohorts accounting for right-censored observations.",
                AssumptionsToCheck = ["Proportional hazards across groups", "Independent censoring mechanism"],
                AlternativeTest = "Gehan-Breslow-Wilcoxon Test (weights earlier events more heavily)"
            };
        }

        if (input.DataKind == ExperimentalDataKind.FrequenciesOrCategories)
        {
            return new TestRecommendation
            {
                RecommendedTest = input.GroupCount == 2 ? "Fisher's Exact Test / 2x2 Chi-Square" : "Contingency Table Chi-Square Test",
                Rationale = "Analyzes associations between categorical treatment factors and discrete outcomes.",
                AssumptionsToCheck = ["Expected cell frequencies >= 5 for standard Chi-Square"],
                AlternativeTest = "Fisher's Exact Test"
            };
        }

        // Continuous Data
        if (input.GroupCount == 1)
        {
            if (input.SatisfiesNormality)
            {
                return new TestRecommendation
                {
                    RecommendedTest = "One-Sample Student's t-Test",
                    Rationale = "Tests whether the mean of a normally distributed sample differs from a known theoretical reference value.",
                    AssumptionsToCheck = ["Normality of sample residuals (Shapiro-Wilk / Jarque-Bera)"],
                    AlternativeTest = "Wilcoxon Signed-Rank Test (non-parametric)"
                };
            }
            return new TestRecommendation
            {
                RecommendedTest = "Wilcoxon Signed-Rank Test",
                Rationale = "Non-parametric test for one sample median when normality is violated.",
                AssumptionsToCheck = ["Symmetric distribution of sample differences around median"],
                AlternativeTest = "One-Sample Student's t-Test"
            };
        }

        if (input.GroupCount == 2)
        {
            if (input.IsPaired)
            {
                return input.SatisfiesNormality
                    ? new TestRecommendation
                    {
                        RecommendedTest = "Paired Student's t-Test",
                        Rationale = "Compares paired observations (before vs after in same subject) assuming normally distributed differences.",
                        AssumptionsToCheck = ["Normality of paired differences"],
                        AlternativeTest = "Wilcoxon Matched-Pairs Signed-Rank Test"
                    }
                    : new TestRecommendation
                    {
                        RecommendedTest = "Wilcoxon Matched-Pairs Signed-Rank Test",
                        Rationale = "Compares paired observations without assuming a normal distribution of differences.",
                        AssumptionsToCheck = ["Symmetry of difference scores"],
                        AlternativeTest = "Paired Student's t-Test"
                    };
            }

            // Unpaired 2-group
            if (input.SatisfiesNormality)
            {
                return input.HasEqualVariances
                    ? new TestRecommendation
                    {
                        RecommendedTest = "Unpaired Student's t-Test",
                        Rationale = "Compares means of two independent groups with normal distributions and equal variances.",
                        AssumptionsToCheck = ["Normality within each group", "Homoscedasticity (Levene or Bartlett test)"],
                        AlternativeTest = "Welch's t-Test (robust to unequal variances) or Mann-Whitney U Test"
                    }
                    : new TestRecommendation
                    {
                        RecommendedTest = "Welch's t-Test (Unequal Variances)",
                        Rationale = "Compares means of two independent groups without assuming equal variances.",
                        AssumptionsToCheck = ["Normality within each group"],
                        AlternativeTest = "Mann-Whitney U Test (non-parametric)"
                    };
            }

            return new TestRecommendation
            {
                RecommendedTest = "Mann-Whitney U Test (Wilcoxon Rank-Sum)",
                Rationale = "Compares medians / rank distributions of two independent groups when normality is violated.",
                AssumptionsToCheck = ["Independence of observations", "Similar distribution shapes across groups"],
                AlternativeTest = "Welch's t-Test"
            };
        }

        // More than 2 groups
        if (input.SatisfiesNormality)
        {
            return new TestRecommendation
            {
                RecommendedTest = "One-Way ANOVA (Analysis of Variance)",
                Rationale = "Compares means across three or more treatment groups, followed by post-hoc Tukey or Dunnett multiple comparisons.",
                AssumptionsToCheck = ["Normality of residuals", "Homogeneity of variance across all groups (Brown-Forsythe)"],
                AlternativeTest = "Kruskal-Wallis Test (non-parametric)"
            };
        }

        return new TestRecommendation
        {
            RecommendedTest = "Kruskal-Wallis Non-Parametric ANOVA",
            Rationale = "Compares distributions across three or more groups without assuming normality, followed by Dunn's post-hoc test.",
            AssumptionsToCheck = ["Independent samples", "Similar distributional shape across groups"],
            AlternativeTest = "One-Way ANOVA"
        };
    }
}
