using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Pf.Core;
using Pf.Data;
using SkiaSharp;

namespace Pf.Plot;

public enum SuggestedPlotType
{
    Line,
    Scatter,
    LineAndSymbol,
    BarGrouped,
    BarStacked,
    Histogram
}

public class PlotSuggestion
{
    public SuggestedPlotType PlotType { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string Reason { get; set; } = string.Empty;

    public IColumn? XColumn { get; set; }
    public Collection<IColumn> YColumns { get; } = [];
    public IColumn? YErrorColumn { get; set; }
    public IColumn? GroupColumn { get; set; }

    public GraphModel CreateGraph(string? graphName = null)
    {
        string name = graphName ?? (!string.IsNullOrEmpty(Name) ? Name : "Graph");
        var graph = new GraphModel(name);

        string titleY = YColumns.Count > 0 ? YColumns[0].Name : "Value";
        string titleX = XColumn != null ? XColumn.Name : "Index";
        graph.Title = $"{titleY} vs {titleX}";

        foreach (var series in CreateSeries())
            graph.AddSeries(series);

        graph.AutoFitBounds();
        return graph;
    }

    /// <summary>Creates new series for the selected plot and source columns.</summary>
    public IReadOnlyList<IPlotSeries> CreateSeries()
    {
        var result = new List<IPlotSeries>();
        SKColor[] defaultColors =
        [
            SKColors.SteelBlue,
            SKColors.OrangeRed,
            SKColors.SeaGreen,
            SKColors.MediumPurple,
            SKColors.DarkOrange,
            SKColors.DeepPink
        ];

        int colorIdx = 0;
        foreach (var yCol in YColumns)
        {
            var color = defaultColors[colorIdx % defaultColors.Length];
            colorIdx++;

            PlotSeriesBase series = PlotType switch
            {
                SuggestedPlotType.Scatter => new ScatterSeries
                {
                    Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
                    XColumn = XColumn,
                    YColumn = yCol,
                    FillColor = color,
                    Size = 5f
                },
                SuggestedPlotType.LineAndSymbol => new LineAndSymbolSeries
                {
                    Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
                    XColumn = XColumn,
                    YColumn = yCol,
                    LineColor = color,
                    SymbolFillColor = color,
                    SymbolStrokeColor = color
                },
                SuggestedPlotType.BarGrouped => new BarSeries
                {
                    Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
                    XColumn = XColumn,
                    YColumn = yCol,
                    FillColor = color,
                    SeriesIndex = colorIdx - 1,
                    TotalSeriesCount = YColumns.Count,
                    IsStacked = false
                },
                SuggestedPlotType.BarStacked => new BarSeries
                {
                    Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
                    XColumn = XColumn,
                    YColumn = yCol,
                    FillColor = color,
                    IsStacked = true
                },
                SuggestedPlotType.Histogram => new HistogramPlotSeries
                {
                    Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
                    YColumn = yCol,
                    FillColor = color
                },
                _ => new LineSeries
                {
                    Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
                    XColumn = XColumn,
                    YColumn = yCol,
                    Color = color
                }
            };

            if (PlotType != SuggestedPlotType.Histogram && YErrorColumn != null)
                series.ErrorBars = new ErrorBarConfig { Direction = ErrorBarDirection.Y, UpperYErrorColumn = YErrorColumn };
            result.Add(series);
        }

        return result;
    }
}

public static class SmartPlotEngine
{
    public static IReadOnlyList<PlotSuggestion> Suggest(IReadOnlyList<IColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var suggestions = new List<PlotSuggestion>();

        if (columns.Count == 0)
        {
            return suggestions;
        }

        // Identify roles
        IColumn? xCol = columns.FirstOrDefault(c => c.Designation == ColumnDesignation.X);
        var yCols = columns.Where(c => c.Designation == ColumnDesignation.Y).ToList();
        IColumn? yErrCol = columns.FirstOrDefault(c => c.Designation == ColumnDesignation.YError);
        IColumn? groupCol = columns.FirstOrDefault(c => c.Designation == ColumnDesignation.Group);

        // If no explicit designations, infer from types and positions
        if (xCol == null && yCols.Count == 0)
        {
            if (columns.Count == 1)
            {
                yCols.Add(columns[0]);
            }
            else
            {
                // First column is X, rest are Y
                xCol = columns[0];
                for (int i = 1; i < columns.Count; i++)
                {
                    yCols.Add(columns[i]);
                }
            }
        }
        else if (xCol == null && yCols.Count > 0 && columns.Count > yCols.Count)
        {
            // Pick first non-Y column as candidate X
            xCol = columns.FirstOrDefault(c => !yCols.Contains(c));
        }

        // Categorical Domain: Bar Chart is primary recommendation
        if (xCol != null && xCol.DataType is ColumnDataType.Text or ColumnDataType.Category)
        {
            var barSugg = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.BarGrouped,
                Name = $"Bar Chart ({string.Join(", ", yCols.Select(c => c.Name))} by {xCol.Name})",
                Description = "Discrete category comparison bars.",
                Confidence = 0.99,
                Reason = $"'{xCol.Name}' has discrete categories/text labels: optimal for bar comparisons.",
                XColumn = xCol
            };
            foreach (var y in yCols) barSugg.YColumns.Add(y);
            suggestions.Add(barSugg);

            var lineSugg = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.Line,
                Name = $"Profile Trend ({xCol.Name})",
                Description = "Profile trend across categories.",
                Confidence = 0.65,
                Reason = "Visualizes profile across ordered categories.",
                XColumn = xCol
            };
            foreach (var y in yCols) lineSugg.YColumns.Add(y);
            suggestions.Add(lineSugg);

            return suggestions.OrderByDescending(s => s.Confidence).ToList();
        }

        // Case 1: Single Numeric Column (Distribution / Trend vs Index)
        if (xCol == null && yCols.Count == 1)
        {
            var single = yCols[0];
            var lineSugg = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.Line,
                Name = $"Line Trend ({single.Name})",
                Description = "Plots sequence values across sample/row indices.",
                Confidence = 0.88,
                Reason = "Single continuous column: displaying variation over row sequence."
            };
            lineSugg.YColumns.Add(single);
            suggestions.Add(lineSugg);

            var barSugg = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.BarGrouped,
                Name = $"Column Bars ({single.Name})",
                Description = "Displays vertical bars for discrete sample values.",
                Confidence = 0.75,
                Reason = "Single column with discrete row intervals."
            };
            barSugg.YColumns.Add(single);
            suggestions.Add(barSugg);

            return suggestions.OrderByDescending(s => s.Confidence).ToList();
        }

        // Case 2: One X, One Y
        if (xCol != null && yCols.Count == 1)
        {
            var y = yCols[0];
            bool isMonotonic = CheckMonotonic(xCol);

            // Monotonic X strongly suggests Line Plot
            if (isMonotonic)
            {
                var lineSugg = new PlotSuggestion
                {
                    PlotType = SuggestedPlotType.Line,
                    Name = $"Line Plot ({y.Name} vs {xCol.Name})",
                    Description = "Connected series indicating continuous functional relationship or time series.",
                    Confidence = 0.98,
                    Reason = $"Independent variable '{xCol.Name}' is strictly ordered/monotonic.",
                    XColumn = xCol
                };
                lineSugg.YColumns.Add(y);
                lineSugg.YErrorColumn = yErrCol;
                suggestions.Add(lineSugg);

                var lineSymSugg = new PlotSuggestion
                {
                    PlotType = SuggestedPlotType.LineAndSymbol,
                    Name = $"Line + Symbol ({y.Name} vs {xCol.Name})",
                    Description = "Displays both discrete observation points and trend curve.",
                    Confidence = 0.92,
                    Reason = "Highlights individual measurement points while showing the continuous trend.",
                    XColumn = xCol
                };
                lineSymSugg.YColumns.Add(y);
                lineSymSugg.YErrorColumn = yErrCol;
                suggestions.Add(lineSymSugg);

                var scatterSugg = new PlotSuggestion
                {
                    PlotType = SuggestedPlotType.Scatter,
                    Name = $"Scatter Plot ({y.Name} vs {xCol.Name})",
                    Description = "Plots distinct coordinates without connecting lines.",
                    Confidence = 0.85,
                    Reason = "Standard paired XY scatter visualization.",
                    XColumn = xCol
                };
                scatterSugg.YColumns.Add(y);
                scatterSugg.YErrorColumn = yErrCol;
                suggestions.Add(scatterSugg);
            }
            else
            {
                // Non-monotonic strongly suggests Scatter
                var scatterSugg = new PlotSuggestion
                {
                    PlotType = SuggestedPlotType.Scatter,
                    Name = $"Scatter Plot ({y.Name} vs {xCol.Name})",
                    Description = "Displays bivariate coordinate pairs to analyze correlation and distribution.",
                    Confidence = 0.98,
                    Reason = $"Values in '{xCol.Name}' are not ordered/monotonic; scatter avoids line crossings.",
                    XColumn = xCol
                };
                scatterSugg.YColumns.Add(y);
                scatterSugg.YErrorColumn = yErrCol;
                suggestions.Add(scatterSugg);

                var lineSugg = new PlotSuggestion
                {
                    PlotType = SuggestedPlotType.Line,
                    Name = $"Line Plot ({y.Name} vs {xCol.Name})",
                    Description = "Ordered line connecting data points.",
                    Confidence = 0.70,
                    Reason = "Line path may cross over itself if X is unordered.",
                    XColumn = xCol
                };
                lineSugg.YColumns.Add(y);
                suggestions.Add(lineSugg);
            }

            // Also check for Bar chart if X is low cardinality or category
            if (xCol.DataType is ColumnDataType.Text or ColumnDataType.Category || xCol.RowCount <= 30)
            {
                var barSugg = new PlotSuggestion
                {
                    PlotType = SuggestedPlotType.BarGrouped,
                    Name = $"Bar Chart ({y.Name} by {xCol.Name})",
                    Description = "Discrete category comparison bars.",
                    Confidence = xCol.DataType is ColumnDataType.Text or ColumnDataType.Category ? 0.95 : 0.80,
                    Reason = $"'{xCol.Name}' has discrete categories/low cardinality ({xCol.RowCount} items).",
                    XColumn = xCol
                };
                barSugg.YColumns.Add(y);
                suggestions.Add(barSugg);
            }

            return suggestions.OrderByDescending(s => s.Confidence).ToList();
        }

        // Case 3: One X, Multiple Ys
        if (yCols.Count > 1)
        {
            var multiLine = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.Line,
                Name = $"Multi-Curve Line Plot ({yCols.Count} Series)",
                Description = $"Simultaneous trend comparison of {yCols.Count} response variables.",
                Confidence = 0.96,
                Reason = $"Multiple continuous response channels sharing common domain '{xCol?.Name ?? "Index"}'.",
                XColumn = xCol
            };
            foreach (var y in yCols) multiLine.YColumns.Add(y);
            suggestions.Add(multiLine);

            var multiScatter = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.Scatter,
                Name = $"Multi-Series Scatter ({yCols.Count} Series)",
                Description = $"Independent scatter points for {yCols.Count} response variables.",
                Confidence = 0.88,
                Reason = "Compare multiple measurement distributions without line interpolation.",
                XColumn = xCol
            };
            foreach (var y in yCols) multiScatter.YColumns.Add(y);
            suggestions.Add(multiScatter);

            var groupedBar = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.BarGrouped,
                Name = $"Grouped Column Bars ({yCols.Count} Series)",
                Description = "Side-by-side bar comparison across series.",
                Confidence = 0.84,
                Reason = "Side-by-side grouped bars facilitate direct cross-category comparison.",
                XColumn = xCol
            };
            foreach (var y in yCols) groupedBar.YColumns.Add(y);
            suggestions.Add(groupedBar);

            var stackedBar = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.BarStacked,
                Name = $"Stacked Column Bars ({yCols.Count} Series)",
                Description = "Cumulative stacked bars showing part-to-whole contribution.",
                Confidence = 0.78,
                Reason = "Shows total cumulative sum and relative sub-series contributions.",
                XColumn = xCol
            };
            foreach (var y in yCols) stackedBar.YColumns.Add(y);
            suggestions.Add(stackedBar);
        }

        return suggestions.OrderByDescending(s => s.Confidence).ToList();
    }

    private static bool CheckMonotonic(IColumn col)
    {
        if (col.RowCount < 2) return true;
        if (col is not NativeColumn<double> nd) return false;

        var span = nd.AsReadOnlySpan();
        bool inc = true, dec = true;
        for (int i = 1; i < span.Length; i++)
        {
            if (span[i] < span[i - 1]) inc = false;
            if (span[i] > span[i - 1]) dec = false;
            if (!inc && !dec) return false;
        }
        return inc || dec;
    }
}
