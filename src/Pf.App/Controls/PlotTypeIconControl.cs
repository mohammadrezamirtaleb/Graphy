// <copyright file="PlotTypeIconControl.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Pf.App.Controls;

/// <summary>
/// Renders vector chart thumbnail icons matching OriginPro's exact plot gallery design.
/// </summary>
public sealed class PlotTypeIconControl : FrameworkElement
{
    public static readonly DependencyProperty IconTypeProperty =
        DependencyProperty.Register(
            nameof(IconType),
            typeof(string),
            typeof(PlotTypeIconControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public string IconType
    {
        get => (string)GetValue(IconTypeProperty);
        set => SetValue(IconTypeProperty, value);
    }

    private static readonly SolidColorBrush BlueDot = new(Color.FromRgb(0x19, 0x76, 0xD2));
    private static readonly SolidColorBrush RedDot = new(Color.FromRgb(0xD3, 0x2F, 0x2F));
    private static readonly SolidColorBrush GreenLine = new(Color.FromRgb(0x38, 0x8E, 0x3C));
    private static readonly SolidColorBrush AmberColor = new(Color.FromRgb(0xFB, 0x85, 0x00));
    private static readonly SolidColorBrush CyanColor = new(Color.FromRgb(0x00, 0xBC, 0xD4));
    private static readonly SolidColorBrush LightBlueBand = new(Color.FromArgb(0x55, 0x21, 0x96, 0xF3));
    private static readonly Pen BluePen = new(BlueDot, 1.6);
    private static readonly Pen GreenPen = new(GreenLine, 1.4);
    private static readonly Pen RedPen = new(RedDot, 1.4);
    private static readonly Pen AxisPen = new(new SolidColorBrush(Color.FromRgb(0x75, 0x75, 0x75)), 1.0);
    private static readonly Pen BoxPen = new(Brushes.Black, 1.0);

    static PlotTypeIconControl()
    {
        BlueDot.Freeze();
        RedDot.Freeze();
        GreenLine.Freeze();
        AmberColor.Freeze();
        CyanColor.Freeze();
        LightBlueBand.Freeze();
        BluePen.Freeze();
        GreenPen.Freeze();
        RedPen.Freeze();
        AxisPen.Freeze();
        BoxPen.Freeze();
    }

    public PlotTypeIconControl()
    {
        Width = 56;
        Height = 44;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        base.OnRender(drawingContext);
        var dc = drawingContext;

        double w = ActualWidth > 0 ? ActualWidth : 56;
        double h = ActualHeight > 0 ? ActualHeight : 44;

        // White thumbnail canvas with crisp 1px black border
        var bounds = new Rect(1, 1, w - 2, h - 2);
        dc.DrawRectangle(Brushes.White, BoxPen, bounds);

        switch (IconType)
        {
            case "Scatter":
                DrawScatter(dc, w, h);
                break;
            case "ScatterCentral":
                DrawScatterCentral(dc, w, h);
                break;
            case "ScatterRug":
                DrawScatterRug(dc, w, h);
                break;
            case "BubbleColorMapped":
                DrawBubbleColorMapped(dc, w, h);
                break;
            case "Ternary":
                DrawTernary(dc, w, h);
                break;
            case "Line":
                DrawLinePlot(dc, w, h);
                break;
            case "Spline":
                DrawSpline(dc, w, h);
                break;
            case "SplineConnected":
                DrawSplineConnected(dc, w, h);
                break;
            case "LineSymbol":
                DrawLineSymbol(dc, w, h);
                break;
            case "YError":
                DrawYError(dc, w, h);
                break;
            case "ErrorBand":
                DrawErrorBand(dc, w, h);
                break;
            case "Lollipop":
                DrawLollipop(dc, w, h);
                break;
            case "RowWise":
                DrawRowWise(dc, w, h);
                break;
            case "LineSeries":
                DrawLineSeries(dc, w, h);
                break;
            case "BeforeAfter":
                DrawBeforeAfter(dc, w, h);
                break;
            case "DoubleY":
                DrawDoubleY(dc, w, h);
                break;
            case "DoubleYColLine":
                DrawDoubleYColLine(dc, w, h);
                break;
            case "Column":
            case "StackedColumn":
            case "StackedCol100":
                DrawColumns(dc, w, h);
                break;
            case "Bar":
            case "StackedBar":
                DrawBars(dc, w, h);
                break;
            case "Pie":
            case "Donut":
                DrawPie(dc, w, h);
                break;
            case "Area":
            case "StackedArea":
                DrawArea(dc, w, h);
                break;
            case "BoxPlot":
            case "GroupedBox":
            case "BoxDot":
                DrawBoxPlot(dc, w, h);
                break;
            case "Histogram":
            case "StackedHistogram":
                DrawHistogram(dc, w, h);
                break;
            case "Violin":
            case "HalfViolin":
                DrawViolin(dc, w, h);
                break;
            case "Heatmap":
                DrawHeatmap(dc, w, h);
                break;
            case "ContourFill":
            case "ContourLine":
                DrawContour(dc, w, h);
                break;
            case "Surface3D":
            case "Scatter3D":
            case "Bars3D":
                DrawSurface3D(dc, w, h);
                break;
            case "Pareto":
            case "ProbPlot":
            case "GageRR":
            case "CapSixpack":
                DrawPareto(dc, w, h);
                break;
            case "XbarR":
            case "XbarS":
            case "IMR":
            case "PChart":
                DrawControlChart(dc, w, h);
                break;
            default:
                DrawGenericPlot(dc, w, h);
                break;
        }
    }

    private static void DrawScatter(DrawingContext dc, double w, double h)
    {
        Point[] points =
        [
            new(w * 0.20, h * 0.35), new(w * 0.32, h * 0.22),
            new(w * 0.45, h * 0.65), new(w * 0.58, h * 0.30),
            new(w * 0.70, h * 0.45), new(w * 0.82, h * 0.75),
            new(w * 0.30, h * 0.80), new(w * 0.75, h * 0.20)
        ];
        foreach (var p in points)
        {
            dc.DrawEllipse(BlueDot, null, p, 2.2, 2.2);
        }
    }

    private static void DrawScatterCentral(DrawingContext dc, double w, double h)
    {
        // Central cross axes
        dc.DrawLine(AxisPen, new Point(w * 0.5, 4), new Point(w * 0.5, h - 4));
        dc.DrawLine(AxisPen, new Point(4, h * 0.5), new Point(w - 4, h * 0.5));

        Point[] points =
        [
            new(w * 0.25, h * 0.25), new(w * 0.75, h * 0.25),
            new(w * 0.30, h * 0.75), new(w * 0.70, h * 0.70),
            new(w * 0.60, h * 0.40), new(w * 0.40, h * 0.60)
        ];
        foreach (var p in points)
        {
            dc.DrawEllipse(BlueDot, null, p, 2.0, 2.0);
        }
    }

    private static void DrawScatterRug(DrawingContext dc, double w, double h)
    {
        // Axes with rug ticks
        dc.DrawLine(AxisPen, new Point(8, 4), new Point(8, h - 8));
        dc.DrawLine(AxisPen, new Point(8, h - 8), new Point(w - 4, h - 8));

        // Rug ticks on left
        for (double y = 10; y < h - 10; y += 7)
        {
            dc.DrawLine(AxisPen, new Point(4, y), new Point(8, y));
        }

        // Rug ticks on bottom
        for (double x = 12; x < w - 6; x += 8)
        {
            dc.DrawLine(AxisPen, new Point(x, h - 8), new Point(x, h - 4));
        }

        DrawScatter(dc, w, h);
    }

    private static void DrawBubbleColorMapped(DrawingContext dc, double w, double h)
    {
        (Point pt, double r, Brush b)[] bubbles =
        [
            (new Point(w * 0.20, h * 0.70), 3.0, BlueDot),
            (new Point(w * 0.35, h * 0.40), 4.5, CyanColor),
            (new Point(w * 0.50, h * 0.25), 6.0, GreenLine),
            (new Point(w * 0.65, h * 0.40), 4.5, AmberColor),
            (new Point(w * 0.80, h * 0.70), 3.0, RedDot)
        ];
        foreach (var (pt, r, b) in bubbles)
        {
            dc.DrawEllipse(b, null, pt, r, r);
        }
    }

    private static void DrawTernary(DrawingContext dc, double w, double h)
    {
        // Equilateral triangle
        var pTop = new Point(w * 0.5, 6);
        var pLeft = new Point(w * 0.15, h - 8);
        var pRight = new Point(w * 0.85, h - 8);

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(pTop, false, true);
            ctx.LineTo(pLeft, true, false);
            ctx.LineTo(pRight, true, false);
        }
        geom.Freeze();
        dc.DrawGeometry(null, AxisPen, geom);

        Point[] points =
        [
            new(w * 0.5, h * 0.45), new(w * 0.4, h * 0.65),
            new(w * 0.6, h * 0.65), new(w * 0.48, h * 0.32)
        ];
        foreach (var p in points)
        {
            dc.DrawEllipse(BlueDot, null, p, 2.0, 2.0);
        }
    }

    private static void DrawLinePlot(DrawingContext dc, double w, double h)
    {
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(6, h * 0.70), false, false);
            ctx.LineTo(new Point(w * 0.25, h * 0.30), true, false);
            ctx.LineTo(new Point(w * 0.50, h * 0.65), true, false);
            ctx.LineTo(new Point(w * 0.75, h * 0.25), true, false);
            ctx.LineTo(new Point(w - 6, h * 0.50), true, false);
        }
        geom.Freeze();
        dc.DrawGeometry(null, BluePen, geom);
    }

    private static void DrawSpline(DrawingContext dc, double w, double h)
    {
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(6, h * 0.75), false, false);
            ctx.BezierTo(new Point(w * 0.3, h * 0.1), new Point(w * 0.7, h * 0.9), new Point(w - 6, h * 0.25), true, false);
        }
        geom.Freeze();
        dc.DrawGeometry(null, BluePen, geom);
    }

    private static void DrawSplineConnected(DrawingContext dc, double w, double h)
    {
        DrawSpline(dc, w, h);
        Point[] pts = [new(6, h * 0.75), new(w * 0.35, h * 0.42), new(w * 0.65, h * 0.58), new(w - 6, h * 0.25)];
        foreach (var p in pts)
        {
            dc.DrawEllipse(BlueDot, null, p, 2.2, 2.2);
        }
    }

    private static void DrawLineSymbol(DrawingContext dc, double w, double h)
    {
        DrawLinePlot(dc, w, h);
        Point[] pts = [new(6, h * 0.70), new(w * 0.25, h * 0.30), new(w * 0.50, h * 0.65), new(w * 0.75, h * 0.25), new(w - 6, h * 0.50)];
        foreach (var p in pts)
        {
            dc.DrawEllipse(BlueDot, null, p, 2.2, 2.2);
        }
    }

    private static void DrawYError(DrawingContext dc, double w, double h)
    {
        double[] xs = [w * 0.25, w * 0.50, w * 0.75];
        double[] ys = [h * 0.60, h * 0.35, h * 0.50];
        for (int i = 0; i < 3; i++)
        {
            double x = xs[i];
            double y = ys[i];
            // Point
            dc.DrawEllipse(RedDot, null, new Point(x, y), 2.5, 2.5);
            // Whisker
            dc.DrawLine(BluePen, new Point(x, y - 10), new Point(x, y + 10));
            // Caps
            dc.DrawLine(BluePen, new Point(x - 3, y - 10), new Point(x + 3, y - 10));
            dc.DrawLine(BluePen, new Point(x - 3, y + 10), new Point(x + 3, y + 10));
        }
    }

    private static void DrawErrorBand(DrawingContext dc, double w, double h)
    {
        var band = new StreamGeometry();
        using (var ctx = band.Open())
        {
            ctx.BeginFigure(new Point(6, h * 0.8), true, true);
            ctx.LineTo(new Point(w - 6, h * 0.3), true, false);
            ctx.LineTo(new Point(w - 6, h * 0.1), true, false);
            ctx.LineTo(new Point(6, h * 0.6), true, false);
        }
        band.Freeze();
        dc.DrawGeometry(LightBlueBand, null, band);
        dc.DrawLine(BluePen, new Point(6, h * 0.7), new Point(w - 6, h * 0.2));
    }

    private static void DrawLollipop(DrawingContext dc, double w, double h)
    {
        double[] ys = [h * 0.25, h * 0.50, h * 0.75];
        double[] lens = [w * 0.65, w * 0.85, w * 0.45];
        for (int i = 0; i < 3; i++)
        {
            dc.DrawLine(AxisPen, new Point(6, ys[i]), new Point(lens[i], ys[i]));
            dc.DrawEllipse(i % 2 == 0 ? BlueDot : RedDot, null, new Point(lens[i], ys[i]), 3.0, 3.0);
        }
    }

    private static void DrawRowWise(DrawingContext dc, double w, double h)
    {
        // Red curve
        var g1 = new StreamGeometry();
        using (var c = g1.Open())
        {
            c.BeginFigure(new Point(6, h * 0.8), false, false);
            c.BezierTo(new Point(w * 0.3, h * 0.1), new Point(w * 0.5, h * 0.9), new Point(w - 6, h * 0.3), true, false);
        }
        g1.Freeze();
        dc.DrawGeometry(null, RedPen, g1);

        // Blue curve
        var g2 = new StreamGeometry();
        using (var c = g2.Open())
        {
            c.BeginFigure(new Point(6, h * 0.4), false, false);
            c.BezierTo(new Point(w * 0.5, h * 0.9), new Point(w * 0.7, h * 0.1), new Point(w - 6, h * 0.8), true, false);
        }
        g2.Freeze();
        dc.DrawGeometry(null, BluePen, g2);
    }

    private static void DrawLineSeries(DrawingContext dc, double w, double h)
    {
        dc.DrawLine(BluePen, new Point(8, h * 0.3), new Point(w * 0.5, h * 0.7));
        dc.DrawLine(BluePen, new Point(w * 0.5, h * 0.7), new Point(w - 8, h * 0.4));
        dc.DrawLine(RedPen, new Point(8, h * 0.7), new Point(w * 0.5, h * 0.2));
        dc.DrawLine(RedPen, new Point(w * 0.5, h * 0.2), new Point(w - 8, h * 0.6));
    }

    private static void DrawBeforeAfter(DrawingContext dc, double w, double h)
    {
        double x1 = w * 0.3;
        double x2 = w * 0.7;
        (double Y1, double Y2)[] pairs = [(h * 0.3, h * 0.6), (h * 0.5, h * 0.3), (h * 0.7, h * 0.8)];

        foreach (var (y1, y2) in pairs)
        {
            var p1 = new Point(x1, y1);
            var p2 = new Point(x2, y2);
            dc.DrawLine(AxisPen, p1, p2);
            dc.DrawEllipse(BlueDot, null, p1, 2.2, 2.2);
            dc.DrawEllipse(RedDot, null, p2, 2.2, 2.2);
        }
    }

    private static void DrawDoubleY(DrawingContext dc, double w, double h)
    {
        // Axes indicators
        dc.DrawLine(GreenPen, new Point(4, 4), new Point(4, h - 4));
        dc.DrawLine(RedPen, new Point(w - 4, 4), new Point(w - 4, h - 4));

        // Green curve
        dc.DrawLine(GreenPen, new Point(8, h * 0.7), new Point(w * 0.5, h * 0.3));
        dc.DrawLine(GreenPen, new Point(w * 0.5, h * 0.3), new Point(w - 8, h * 0.5));

        // Red curve
        dc.DrawLine(RedPen, new Point(8, h * 0.4), new Point(w * 0.5, h * 0.8));
        dc.DrawLine(RedPen, new Point(w * 0.5, h * 0.8), new Point(w - 8, h * 0.2));
    }

    private static void DrawDoubleYColLine(DrawingContext dc, double w, double h)
    {
        // Red columns
        dc.DrawRectangle(RedDot, null, new Rect(w * 0.15, h * 0.35, w * 0.18, h * 0.55));
        dc.DrawRectangle(RedDot, null, new Rect(w * 0.45, h * 0.55, w * 0.18, h * 0.35));
        dc.DrawRectangle(RedDot, null, new Rect(w * 0.72, h * 0.25, w * 0.18, h * 0.65));

        // Green overlay line
        dc.DrawLine(GreenPen, new Point(w * 0.24, h * 0.6), new Point(w * 0.54, h * 0.4));
        dc.DrawLine(GreenPen, new Point(w * 0.54, h * 0.4), new Point(w * 0.81, h * 0.7));
    }

    private static void DrawColumns(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(BlueDot, null, new Rect(w * 0.15, h * 0.4, w * 0.18, h * 0.5));
        dc.DrawRectangle(BlueDot, null, new Rect(w * 0.42, h * 0.2, w * 0.18, h * 0.7));
        dc.DrawRectangle(BlueDot, null, new Rect(w * 0.69, h * 0.5, w * 0.18, h * 0.4));
    }

    private static void DrawBars(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(BlueDot, null, new Rect(6, h * 0.15, w * 0.6, h * 0.18));
        dc.DrawRectangle(BlueDot, null, new Rect(6, h * 0.42, w * 0.8, h * 0.18));
        dc.DrawRectangle(BlueDot, null, new Rect(6, h * 0.69, w * 0.45, h * 0.18));
    }

    private static void DrawPie(DrawingContext dc, double w, double h)
    {
        dc.DrawEllipse(BlueDot, null, new Point(w * 0.5, h * 0.5), w * 0.32, h * 0.32);
        dc.DrawLine(BoxPen, new Point(w * 0.5, h * 0.5), new Point(w * 0.5, h * 0.18));
        dc.DrawLine(BoxPen, new Point(w * 0.5, h * 0.5), new Point(w * 0.78, h * 0.6));
    }

    private static void DrawArea(DrawingContext dc, double w, double h)
    {
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(6, h - 6), true, true);
            ctx.LineTo(new Point(6, h * 0.5), true, false);
            ctx.LineTo(new Point(w * 0.5, h * 0.25), true, false);
            ctx.LineTo(new Point(w - 6, h * 0.6), true, false);
            ctx.LineTo(new Point(w - 6, h - 6), true, false);
        }
        geom.Freeze();
        dc.DrawGeometry(LightBlueBand, BluePen, geom);
    }

    private static void DrawBoxPlot(DrawingContext dc, double w, double h)
    {
        double x = w * 0.5;
        // Box
        dc.DrawRectangle(Brushes.White, BluePen, new Rect(x - 8, h * 0.35, 16, h * 0.35));
        // Median line
        dc.DrawLine(RedPen, new Point(x - 8, h * 0.52), new Point(x + 8, h * 0.52));
        // Whiskers
        dc.DrawLine(BluePen, new Point(x, h * 0.35), new Point(x, h * 0.15));
        dc.DrawLine(BluePen, new Point(x, h * 0.70), new Point(x, h * 0.85));
        // Caps
        dc.DrawLine(BluePen, new Point(x - 4, h * 0.15), new Point(x + 4, h * 0.15));
        dc.DrawLine(BluePen, new Point(x - 4, h * 0.85), new Point(x + 4, h * 0.85));
    }

    private static void DrawHistogram(DrawingContext dc, double w, double h)
    {
        double bw = (w - 12) / 6.0;
        double[] heights = [0.2, 0.5, 0.85, 0.9, 0.45, 0.2];
        for (int i = 0; i < 6; i++)
        {
            double barH = heights[i] * (h - 10);
            dc.DrawRectangle(BlueDot, BoxPen, new Rect(6 + (i * bw), h - 6 - barH, bw, barH));
        }
    }

    private static void DrawViolin(DrawingContext dc, double w, double h)
    {
        double cx = w * 0.5;
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(cx, 6), true, true);
            ctx.BezierTo(new Point(cx + 12, h * 0.3), new Point(cx + 8, h * 0.7), new Point(cx, h - 6), true, false);
            ctx.BezierTo(new Point(cx - 8, h * 0.7), new Point(cx - 12, h * 0.3), new Point(cx, 6), true, false);
        }
        geom.Freeze();
        dc.DrawGeometry(LightBlueBand, BluePen, geom);
    }

    private static void DrawHeatmap(DrawingContext dc, double w, double h)
    {
        int cols = 4;
        int rows = 3;
        double cw = (w - 8) / cols;
        double ch = (h - 8) / rows;
        Brush[] brushes = [BlueDot, CyanColor, GreenLine, AmberColor, RedDot];

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                var brush = brushes[(r + c * 2) % brushes.Length];
                dc.DrawRectangle(brush, null, new Rect(4 + (c * cw), 4 + (r * ch), cw - 1, ch - 1));
            }
        }
    }

    private static void DrawContour(DrawingContext dc, double w, double h)
    {
        DrawHeatmap(dc, w, h);
        dc.DrawEllipse(null, BoxPen, new Point(w * 0.5, h * 0.5), w * 0.3, h * 0.25);
        dc.DrawEllipse(null, BoxPen, new Point(w * 0.5, h * 0.5), w * 0.15, h * 0.12);
    }

    private static void DrawSurface3D(DrawingContext dc, double w, double h)
    {
        // 3D wireframe mesh
        dc.DrawLine(AxisPen, new Point(6, h * 0.7), new Point(w * 0.4, h - 4));
        dc.DrawLine(AxisPen, new Point(w * 0.4, h - 4), new Point(w - 6, h * 0.6));
        dc.DrawLine(AxisPen, new Point(w * 0.4, h - 4), new Point(w * 0.4, 6));

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(w * 0.2, h * 0.6), false, false);
            ctx.BezierTo(new Point(w * 0.4, h * 0.2), new Point(w * 0.6, h * 0.3), new Point(w * 0.8, h * 0.5), true, false);
        }
        geom.Freeze();
        dc.DrawGeometry(null, BluePen, geom);
    }

    private static void DrawPareto(DrawingContext dc, double w, double h)
    {
        // Sorted bars
        dc.DrawRectangle(BlueDot, null, new Rect(6, h * 0.25, 10, h * 0.65));
        dc.DrawRectangle(BlueDot, null, new Rect(18, h * 0.45, 10, h * 0.45));
        dc.DrawRectangle(BlueDot, null, new Rect(30, h * 0.65, 10, h * 0.25));
        dc.DrawRectangle(BlueDot, null, new Rect(42, h * 0.80, 10, h * 0.10));

        // Cumulative line
        dc.DrawLine(RedPen, new Point(11, h * 0.6), new Point(23, h * 0.35));
        dc.DrawLine(RedPen, new Point(23, h * 0.35), new Point(35, h * 0.20));
        dc.DrawLine(RedPen, new Point(35, h * 0.20), new Point(47, h * 0.15));
    }

    private static void DrawControlChart(DrawingContext dc, double w, double h)
    {
        // UCL, Center, LCL dashed lines
        dc.DrawLine(RedPen, new Point(4, h * 0.2), new Point(w - 4, h * 0.2));
        dc.DrawLine(GreenPen, new Point(4, h * 0.5), new Point(w - 4, h * 0.5));
        dc.DrawLine(RedPen, new Point(4, h * 0.8), new Point(w - 4, h * 0.8));

        // Zigzag data series
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(6, h * 0.6), false, false);
            ctx.LineTo(new Point(w * 0.25, h * 0.35), true, false);
            ctx.LineTo(new Point(w * 0.50, h * 0.65), true, false);
            ctx.LineTo(new Point(w * 0.75, h * 0.15), true, false); // Out of control!
            ctx.LineTo(new Point(w - 6, h * 0.45), true, false);
        }
        geom.Freeze();
        dc.DrawGeometry(null, BluePen, geom);
        dc.DrawEllipse(RedDot, null, new Point(w * 0.75, h * 0.15), 2.5, 2.5);
    }

    private static void DrawGenericPlot(DrawingContext dc, double w, double h)
    {
        dc.DrawLine(AxisPen, new Point(6, 6), new Point(6, h - 6));
        dc.DrawLine(AxisPen, new Point(6, h - 6), new Point(w - 6, h - 6));
        dc.DrawLine(BluePen, new Point(10, h * 0.7), new Point(w - 10, h * 0.3));
    }
}
