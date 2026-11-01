// <copyright file="InAppHelpService.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pf.Api;

/// <summary>
/// Represents an interactive in-app help recipe or walkthrough guide.
/// </summary>
public record HelpRecipe(
    string Id,
    string Title,
    string Category,
    string Summary,
    IReadOnlyList<string> Steps,
    IReadOnlyList<string> Tags);

/// <summary>
/// Provides searchable in-app documentation, concept guides, and interactive walkthrough tutorials (P10-02).
/// </summary>
public static class InAppHelpService
{
    private static readonly List<HelpRecipe> RecipeCatalog =
    [
        new(
            Id: "dose_response",
            Title: "4-Parameter Logistic (4PL) Dose-Response Curve",
            Category: "Pharmacology & Life Science",
            Summary: "Fit sigmoidal agonist/antagonist dose-response curves to calculate EC50 or IC50 with 95% confidence intervals.",
            Steps:
            [
                "Select log-concentration column as X and percentage response as Y.",
                "Navigate to Analysis > Life Science > 4-Parameter Logistic (4PL).",
                "Inspect Top, Bottom, LogEC50, and HillSlope parameters.",
                "Click Apply to generate fitted curve overlay and residual analysis."
            ],
            Tags: ["ec50", "ic50", "4pl", "dose", "response", "pharmacology", "prism"]
        ),
        new(
            Id: "linear_regression",
            Title: "Linear Regression and Calibration Lines",
            Category: "Fitting & Modeling",
            Summary: "Compute slope, intercept, Pearson correlation r, R-squared, and standard errors for standard lines.",
            Steps:
            [
                "Select X and Y columns in the active worksheet.",
                "Open Analysis > Fit Linear Regression.",
                "Review slope, intercept, and 95% confidence bands.",
                "Add regression curve and residual scatter to your graph."
            ],
            Tags: ["linear", "regression", "fit", "slope", "intercept", "calibration"]
        ),
        new(
            Id: "survival_analysis",
            Title: "Kaplan-Meier Survival Analysis with Log-Rank Test",
            Category: "Clinical & Survival",
            Summary: "Compare survival distributions across clinical cohorts and generate Number-at-Risk tables.",
            Steps:
            [
                "Setup columns for Time, Censoring Status (0/1), and Treatment Group.",
                "Open Analysis > Survival > Kaplan-Meier Log-Rank.",
                "Evaluate Mantel-Cox Chi-Square and Hazard Ratio.",
                "Export survival step-curve with linked At-Risk milestone table."
            ],
            Tags: ["survival", "kaplan-meier", "log-rank", "hazard ratio", "at risk"]
        ),
        new(
            Id: "spc_control_charts",
            Title: "Statistical Process Control (SPC) X-bar & R Charts",
            Category: "Quality Engineering",
            Summary: "Monitor manufacturing process stability using ASTM standard control limits and Nelson rules.",
            Steps:
            [
                "Select subgroup measurement columns.",
                "Open Analysis > Engineering > SPC Control Charts.",
                "Inspect UCL, Centerline, and LCL bounds.",
                "Review flagged out-of-control rule violations."
            ],
            Tags: ["spc", "control chart", "xbar", "quality", "nelson rules", "cpk"]
        ),
        new(
            Id: "large_data_rendering",
            Title: "Visualizing 5M+ Point High-Speed Waveforms",
            Category: "Physics & Engineering",
            Summary: "Render massive multi-million-row sensor acquisitions without downsampling distortion.",
            Steps:
            [
                "Import massive CSV or binary acquisition stream.",
                "Plotforge activates zero-allocation M4 decimation automatically.",
                "Pan and zoom across peaks interactively at 60 FPS."
            ],
            Tags: ["large data", "5m points", "m4", "decimation", "oscilloscope", "waveform"]
        )
    ];

    /// <summary>
    /// Searches help recipes by keyword query across title, category, summary, and tags.
    /// </summary>
    public static IReadOnlyList<HelpRecipe> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return RecipeCatalog;
        }

        string q = query.Trim().ToUpperInvariant();

        return RecipeCatalog
            .Where(r => r.Title.ToUpperInvariant().Contains(q, StringComparison.Ordinal) ||
                        r.Category.ToUpperInvariant().Contains(q, StringComparison.Ordinal) ||
                        r.Summary.ToUpperInvariant().Contains(q, StringComparison.Ordinal) ||
                        r.Tags.Any(t => t.ToUpperInvariant().Contains(q, StringComparison.Ordinal)))
            .ToList();
    }

    /// <summary>
    /// Gets all available recipes in the in-app catalog.
    /// </summary>
    public static IReadOnlyList<HelpRecipe> AllRecipes => RecipeCatalog;
}
