// <copyright file="NaturalLanguageAssistant.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using Pf.Analysis;
using Pf.Data;
using Pf.Plot;

namespace Pf.Api;

/// <summary>
/// Intent category inferred by the natural language assistant.
/// </summary>
public enum AssistantIntent
{
    Unknown,
    ScatterPlot,
    LinePlot,
    LinearFit,
    DoseResponseFit,
    SummaryStatistics,
    FilterOrMask
}

/// <summary>
/// Represents a validated, previewable proposal generated from natural language before application.
/// </summary>
public sealed class AssistantProposal
{
    public required string UserQuery { get; init; }
    public required AssistantIntent Intent { get; init; }
    public required string Explanation { get; init; }
    public required IReadOnlyList<string> InferredColumnNames { get; init; }
    public static bool IsLocalFirst => true;

    public Func<PlotforgeSession, object?>? ExecuteAction { get; init; }

    /// <summary>
    /// Executes the proposed action against the session.
    /// </summary>
    public object? Apply(PlotforgeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return ExecuteAction?.Invoke(session);
    }
}

/// <summary>
/// Local-first natural language command translator for Plotforge (P9-08).
/// Translates natural requests into previewable Pf.Api operations without external network traffic.
/// </summary>
public static class NaturalLanguageAssistant
{
    /// <summary>
    /// Analyzes a natural language command against the given worksheet and session context.
    /// </summary>
    public static AssistantProposal Interpret(string query, Worksheet worksheet, PlotforgeSession? session = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentNullException.ThrowIfNull(worksheet);

        string q = query.Trim().ToUpperInvariant();
        var cols = worksheet.Columns.ToList();

        // Identify referenced columns
        var matchedCols = new List<ColumnBase>();
        foreach (var col in cols)
        {
            if (q.Contains(col.Name.ToUpperInvariant(), StringComparison.Ordinal) ||
                (col.Units.Length > 0 && q.Contains(col.Units.ToUpperInvariant(), StringComparison.Ordinal)))
            {
                matchedCols.Add(col);
            }
        }

        // Fallback: pick X and first Y if none specified
        if (matchedCols.Count == 0 && cols.Count > 0)
        {
            var xCol = cols.FirstOrDefault(c => c.Designation == ColumnDesignation.X) ?? cols[0];
            var yCol = cols.FirstOrDefault(c => c.Designation == ColumnDesignation.Y && c != xCol) ?? cols.Skip(1).FirstOrDefault() ?? cols[0];
            matchedCols.Add(xCol);
            if (yCol != xCol)
            {
                matchedCols.Add(yCol);
            }
        }

        var colNames = matchedCols.Select(c => c.Name).ToList();

        // Detect Intent: Plots take precedence if explicitly requested
        if (q.Contains("SCATTER", StringComparison.Ordinal) || q.Contains("POINTS", StringComparison.Ordinal))
        {
            return new AssistantProposal
            {
                UserQuery = query,
                Intent = AssistantIntent.ScatterPlot,
                Explanation = $"Create scatter plot with X = {matchedCols.FirstOrDefault()?.Name ?? "None"}, Y = {matchedCols.Skip(1).FirstOrDefault()?.Name ?? "None"}",
                InferredColumnNames = colNames,
                ExecuteAction = s =>
                {
                    var graph = s.CreateGraph("Assistant_Scatter", "Natural Language Scatter Plot");
                    var y = matchedCols.Skip(1).FirstOrDefault() ?? matchedCols.FirstOrDefault();
                    var x = matchedCols.Count > 1 ? matchedCols[0] : null;
                    if (y != null)
                    {
                        s.AddScatterPlot(graph, y, x, $"{y.Name} vs {x?.Name ?? "Index"}");
                    }
                    return graph;
                }
            };
        }

        if (q.Contains("LINE", StringComparison.Ordinal) || q.Contains("TREND", StringComparison.Ordinal))
        {
            return new AssistantProposal
            {
                UserQuery = query,
                Intent = AssistantIntent.LinePlot,
                Explanation = $"Create line plot with X = {matchedCols.FirstOrDefault()?.Name ?? "None"}, Y = {matchedCols.Skip(1).FirstOrDefault()?.Name ?? "None"}",
                InferredColumnNames = colNames,
                ExecuteAction = s =>
                {
                    var graph = s.CreateGraph("Assistant_Line", "Natural Language Line Plot");
                    var y = matchedCols.Skip(1).FirstOrDefault() ?? matchedCols.FirstOrDefault();
                    var x = matchedCols.Count > 1 ? matchedCols[0] : null;
                    if (y != null)
                    {
                        s.AddLinePlot(graph, y, x, $"{y.Name} vs {x?.Name ?? "Index"}");
                    }
                    return graph;
                }
            };
        }

        if (q.Contains("DOSE-RESPONSE", StringComparison.Ordinal) || q.Contains("DOSE RESPONSE", StringComparison.Ordinal) || q.Contains("4PL", StringComparison.Ordinal) || q.Contains("IC50", StringComparison.Ordinal) || q.Contains("EC50", StringComparison.Ordinal))
        {
            return new AssistantProposal
            {
                UserQuery = query,
                Intent = AssistantIntent.DoseResponseFit,
                Explanation = $"Fit 4-parameter logistic dose-response curve using columns: {string.Join(", ", colNames)}",
                InferredColumnNames = colNames,
                ExecuteAction = s =>
                {
                    if (matchedCols.Count >= 2 && matchedCols[0] is NativeColumn<double> x && matchedCols[1] is NativeColumn<double> y)
                    {
                        return BioCurveFitting.FitDoseResponse4PL(x.AsSpan(), y.AsSpan());
                    }
                    return null;
                }
            };
        }

        if (q.Contains("LINEAR", StringComparison.Ordinal) || q.Contains("REGRESSION", StringComparison.Ordinal) || q.Contains("FIT", StringComparison.Ordinal))
        {
            return new AssistantProposal
            {
                UserQuery = query,
                Intent = AssistantIntent.LinearFit,
                Explanation = $"Perform linear regression fit on {string.Join(" and ", colNames)}",
                InferredColumnNames = colNames,
                ExecuteAction = s =>
                {
                    if (matchedCols.Count >= 2 && matchedCols[0] is NativeColumn<double> x && matchedCols[1] is NativeColumn<double> y)
                    {
                        return CurveFitting.Linear(x.AsSpan(), y.AsSpan());
                    }
                    return null;
                }
            };
        }

        if (q.Contains("STAT", StringComparison.Ordinal) || q.Contains("MEAN", StringComparison.Ordinal) || q.Contains("SUMMARY", StringComparison.Ordinal))
        {
            return new AssistantProposal
            {
                UserQuery = query,
                Intent = AssistantIntent.SummaryStatistics,
                Explanation = $"Compute descriptive statistics for columns: {string.Join(", ", colNames)}",
                InferredColumnNames = colNames,
                ExecuteAction = s =>
                {
                    var results = new Dictionary<string, SummaryStatistics>(StringComparer.Ordinal);
                    foreach (var col in matchedCols.OfType<NativeColumn<double>>())
                    {
                        results[col.Name] = DescriptiveStatistics.Summarize(col.AsSpan());
                    }
                    return results;
                }
            };
        }

        return new AssistantProposal
        {
            UserQuery = query,
            Intent = AssistantIntent.Unknown,
            Explanation = "Query could not be mapped to a specific analysis or plot operation.",
            InferredColumnNames = colNames
        };
    }
}
