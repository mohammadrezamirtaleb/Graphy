// <copyright file="PlotGalleryModels.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Collections.Generic;
using Pf.Api;

namespace Pf.App.Models;

/// <summary>
/// Represents a plot type entry in the Plot Gallery.
/// </summary>
public record PlotTypeEntry(
    string Id,
    string Name,
    string Category,
    string Description,
    string IconType)
{
    /// <summary>The implemented renderer for this tile, when available.</summary>
    public PlotKind? Kind => Id switch
    {
        "line" => PlotKind.Line, "scatter" => PlotKind.Scatter, "line_symbol" => PlotKind.LineAndSymbol,
        "column" => PlotKind.Column, "bar" => PlotKind.Bar, "histogram" => PlotKind.Histogram,
        "box_plot" => PlotKind.Box, "violin" => PlotKind.Violin, _ => null
    };

    /// <summary>Indicates that the tile has a matching renderer.</summary>
    public bool IsAvailable => Kind.HasValue;

    /// <summary>Explains the tile and its availability.</summary>
    public string AvailabilityDescription => IsAvailable ? Description : "This plot type is not available yet.";
}

/// <summary>
/// Represents a category tab in the Plot Gallery matching OriginPro's plot tabs.
/// </summary>
public record PlotTabCategory(
    string Name,
    string IconKey,
    IReadOnlyList<PlotTypeEntry> Plots);

/// <summary>
/// Catalog containing the 11 standard plot categories and their plot types.
/// </summary>
public static class PlotGalleryCatalog
{
    public static readonly IReadOnlyList<PlotTabCategory> Categories =
    [
        // 1. Scatter, Line
        new PlotTabCategory("Scatter, Line", "Icon_ScatterLine",
        [
            new("scatter", "Scatter", "Scatter, Line", "Standard Cartesian 2D scatter plot with circular markers.", "Scatter"),
            new("scatter_central", "Scatter Central", "Scatter, Line", "Scatter plot with coordinate axes crossing in the center.", "ScatterCentral"),
            new("scatter_rug", "Scatter + Rug", "Scatter, Line", "Scatter plot with marginal rug tick lines along axes.", "ScatterRug"),
            new("bubble_colormapped", "Bubble + Color Mapped", "Scatter, Line", "Bubble chart with size- and colormap-encoded values.", "BubbleColorMapped"),
            new("ternary", "Ternary", "Scatter, Line", "Ternary plot on triangular coordinate system for 3-component compositions.", "Ternary"),
            new("line", "Line", "Scatter, Line", "Continuous polyline connecting sequential data points.", "Line"),
            new("spline", "Spline", "Scatter, Line", "Smooth cubic spline interpolation across points.", "Spline"),
            new("spline_connected", "Spline Connected", "Scatter, Line", "Smooth spline connecting distinct point nodes.", "SplineConnected"),
            new("line_symbol", "Line + Symbol", "Scatter, Line", "Combined line with point markers at vertices.", "LineSymbol"),
            new("y_error", "Y Error", "Scatter, Line", "Scatter plot with vertical error bars and cap lines.", "YError"),
            new("error_band", "Error Band", "Scatter, Line", "Trend line bounded by a shaded confidence interval band.", "ErrorBand"),
            new("lollipop", "Lollipop Plot", "Scatter, Line", "Stem chart ending with circular markers.", "Lollipop"),
            new("row_wise", "Row-wise...", "Scatter, Line", "Series curves plotted across row observations.", "RowWise"),
            new("line_series", "Line Series", "Scatter, Line", "Multiple parallel line series across experimental groups.", "LineSeries"),
            new("before_after", "Before - After", "Scatter, Line", "Paired comparison chart connecting before and after values.", "BeforeAfter"),
            new("double_y", "Double-Y", "Scatter, Line", "Dual independent curves sharing X with Left and Right Y axes.", "DoubleY"),
            new("double_y_col_line", "Double-Y Column - Line", "Scatter, Line", "Combined vertical column bars and secondary line plot.", "DoubleYColLine")
        ]),

        // 2. Column, Bar, Pie, Area
        new PlotTabCategory("Column, Bar, Pie, Area", "Icon_ColumnBar",
        [
            new("column", "Column", "Column, Bar, Pie, Area", "Vertical column bar chart.", "Column"),
            new("bar", "Bar", "Column, Bar, Pie, Area", "Horizontal bar chart.", "Bar"),
            new("stacked_column", "Stacked Column", "Column, Bar, Pie, Area", "Vertical columns stacked cumulatively.", "StackedColumn"),
            new("stacked_bar", "Stacked Bar", "Column, Bar, Pie, Area", "Horizontal bars stacked cumulatively.", "StackedBar"),
            new("stacked_col_100", "100% Stacked Column", "Column, Bar, Pie, Area", "Normalized 100% percentage stacked column chart.", "StackedCol100"),
            new("floating_col", "Floating Column", "Column, Bar, Pie, Area", "Floating range columns with min and max bounds.", "FloatingCol"),
            new("pie", "Pie Chart", "Column, Bar, Pie, Area", "Circular proportional pie chart.", "Pie"),
            new("donut", "Doughnut", "Column, Bar, Pie, Area", "Circular ring chart with hollow center.", "Donut"),
            new("area", "Area", "Column, Bar, Pie, Area", "Filled area under curve.", "Area"),
            new("stacked_area", "Stacked Area", "Column, Bar, Pie, Area", "Multiple filled area series stacked vertically.", "StackedArea")
        ]),

        // 3. Box, Histogram, Violin
        new PlotTabCategory("Box, Histogram, Violin", "Icon_BoxHist",
        [
            new("box_plot", "Box Plot", "Box, Histogram, Violin", "Tukey box plot showing median, quartiles, and outliers.", "BoxPlot"),
            new("grouped_box", "Grouped Box Plot", "Box, Histogram, Violin", "Box plots grouped by categorical factor.", "GroupedBox"),
            new("histogram", "Histogram", "Box, Histogram, Violin", "Frequency distribution binned bar histogram.", "Histogram"),
            new("stacked_histogram", "Stacked Histogram", "Box, Histogram, Violin", "Histograms stacked across sub-populations.", "StackedHistogram"),
            new("violin", "Violin Plot", "Box, Histogram, Violin", "Kernel density distribution violin plot.", "Violin"),
            new("half_violin", "Half Violin + Data", "Box, Histogram, Violin", "Split half violin paired with raw jittered points.", "HalfViolin"),
            new("box_dot", "Box + Dot", "Box, Histogram, Violin", "Box plot overlaid with jittered individual data points.", "BoxDot")
        ]),

        // 4. Distribution, Correlation
        new PlotTabCategory("Distribution, Correlation", "Icon_DistCorr",
        [
            new("density_2d", "2D Kernel Density", "Distribution, Correlation", "Bivariate 2D kernel density estimation contour.", "Density2D"),
            new("scatter_matrix", "Scatter Matrix", "Distribution, Correlation", "Pairwise multi-variable scatter plot matrix (SPLOM).", "ScatterMatrix"),
            new("correlation_matrix", "Correlation Matrix", "Distribution, Correlation", "Heatmap of Pearson/Spearman correlation coefficients.", "CorrelationMatrix"),
            new("qq_plot", "Q-Q Plot", "Distribution, Correlation", "Quantile-Quantile plot comparing empirical against normal distribution.", "QQPlot"),
            new("bland_altman", "Bland-Altman", "Distribution, Correlation", "Method comparison difference plot versus average.", "BlandAltman")
        ]),

        // 5. Contour, Heatmap, 3D
        new PlotTabCategory("Contour, Heatmap, 3D", "Icon_Contour3D",
        [
            new("heatmap", "Heatmap", "Contour, Heatmap, 3D", "2D gridded matrix colored by value intensity.", "Heatmap"),
            new("contour_fill", "Contour - Color Fill", "Contour, Heatmap, 3D", "Iso-level contour map with smooth color fill gradients.", "ContourFill"),
            new("contour_line", "Contour - Lines", "Contour, Heatmap, 3D", "Iso-level contour line curves with altitude labels.", "ContourLine"),
            new("surface_3d", "3D Surface", "Contour, Heatmap, 3D", "Interactive 3D wireframe and shaded mesh surface.", "Surface3D"),
            new("scatter_3d", "3D Scatter", "Contour, Heatmap, 3D", "Points positioned in 3D Cartesian space (X, Y, Z).", "Scatter3D"),
            new("bars_3d", "3D Col / Bar", "Contour, Heatmap, 3D", "3D volumetric column bars on 2D base plane.", "Bars3D")
        ]),

        // 6. Quality Charts
        new PlotTabCategory("Quality Charts", "Icon_Quality",
        [
            new("pareto", "Pareto Chart", "Quality Charts", "Sorted frequency bars with cumulative percentage line.", "Pareto"),
            new("prob_plot", "Probability Plot", "Quality Charts", "Normal and Weibull cumulative probability diagnostic.", "ProbPlot"),
            new("gage_rr", "Gage R&R", "Quality Charts", "Measurement system repeatability and reproducibility chart.", "GageRR"),
            new("cap_sixpack", "Process Capability", "Quality Charts", "Process capability summary with Cp, Cpk, and histogram.", "CapSixpack")
        ]),

        // 7. Control Charts
        new PlotTabCategory("Control Charts", "Icon_Control",
        [
            new("xbar_r", "X-bar & R Chart", "Control Charts", "Subgroup mean and range control charts with ASTM UCL/LCL.", "XbarR"),
            new("xbar_s", "X-bar & S Chart", "Control Charts", "Subgroup mean and standard deviation control chart.", "XbarS"),
            new("imr_chart", "I-MR Chart", "Control Charts", "Individual observations and moving range control chart.", "IMR"),
            new("p_chart", "p-Chart", "Control Charts", "Proportion of defective units attribute control chart.", "PChart")
        ]),

        // 8. Time Series
        new PlotTabCategory("Time Series", "Icon_TimeSeries",
        [
            new("ts_line", "Time Series Line", "Time Series", "Date-time calibrated continuous line chart.", "TSLine"),
            new("stacked_ts", "Stacked Time Series", "Time Series", "Multi-channel time series stacked on shared time axis.", "StackedTS"),
            new("candlestick", "Candlestick", "Time Series", "Financial Open-High-Low-Close candlestick chart.", "Candlestick")
        ]),

        // 9. Hierarchical
        new PlotTabCategory("Hierarchical", "Icon_Hierarchical",
        [
            new("treemap", "Treemap", "Hierarchical", "Nested rectangular area proportional hierarchy chart.", "Treemap"),
            new("sunburst", "Sunburst", "Hierarchical", "Radial multi-level hierarchical breakdown chart.", "Sunburst"),
            new("dendrogram", "Dendrogram", "Hierarchical", "Hierarchical clustering tree diagram.", "Dendrogram")
        ]),

        // 10. Relational, Flow Diagram
        new PlotTabCategory("Relational, Flow Diagram", "Icon_Relational",
        [
            new("sankey", "Sankey Diagram", "Relational, Flow Diagram", "Flow diagram where width represents proportional flow quantity.", "Sankey"),
            new("alluvial", "Alluvial", "Relational, Flow Diagram", "Categorical transitions across sequential observation stages.", "Alluvial"),
            new("chord", "Chord Diagram", "Relational, Flow Diagram", "Circular matrix inter-relationship chord diagram.", "Chord")
        ]),

        // 11. Extended Templates
        new PlotTabCategory("Extended Templates", "Icon_Templates",
        [
            new("tmpl_nature", "Nature Preset", "Extended Templates", "Standard 89mm single-column Nature journal layout.", "TmplNature"),
            new("tmpl_science", "Science Preset", "Extended Templates", "Science magazine layout standard with Helvetica labels.", "TmplScience"),
            new("tmpl_ieee", "IEEE Preset", "Extended Templates", "Two-column IEEE Transactions publication figure layout.", "TmplIEEE"),
            new("tmpl_multipanel", "Multi-Panel 2x2", "Extended Templates", "Four-panel (a, b, c, d) synchronized figure layout.", "TmplMultiPanel")
        ])
    ];
}
