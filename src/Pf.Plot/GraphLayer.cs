using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Core;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum AxisLinkMode
{
    None,
    Identical,
    Offset,
    Formula
}

public enum PanelLabelPlacement
{
    InsideTopLeft,
    OutsideTopLeft,
    InsideTopRight,
    Custom
}

public class AxisLinkage
{
    public Axis MasterAxis { get; set; }
    public AxisLinkMode Mode { get; set; } = AxisLinkMode.Identical;
    public double Offset { get; set; }
    public Func<double, double>? ForwardTransform { get; set; }
    public Func<double, double>? InverseTransform { get; set; }

    public AxisLinkage(Axis masterAxis, AxisLinkMode mode = AxisLinkMode.Identical)
    {
        MasterAxis = masterAxis ?? throw new ArgumentNullException(nameof(masterAxis));
        Mode = mode;
    }

    public static AxisLinkage CreateIdentical(Axis masterAxis)
        => new(masterAxis, AxisLinkMode.Identical);

    public static AxisLinkage CreateOffset(Axis masterAxis, double offset)
        => new(masterAxis, AxisLinkMode.Offset) { Offset = offset };

    public static AxisLinkage CreateFormula(Axis masterAxis, Func<double, double> forward, Func<double, double>? inverse = null)
        => new(masterAxis, AxisLinkMode.Formula) { ForwardTransform = forward, InverseTransform = inverse };

    public void ApplyToSlave(Axis slaveAxis)
    {
        ArgumentNullException.ThrowIfNull(slaveAxis);
        switch (Mode)
        {
            case AxisLinkMode.Identical:
                slaveAxis.Scale.Min = MasterAxis.Scale.Min;
                slaveAxis.Scale.Max = MasterAxis.Scale.Max;
                break;

            case AxisLinkMode.Offset:
                slaveAxis.Scale.Min = MasterAxis.Scale.Min + Offset;
                slaveAxis.Scale.Max = MasterAxis.Scale.Max + Offset;
                break;

            case AxisLinkMode.Formula:
                if (ForwardTransform != null)
                {
                    double v1 = ForwardTransform(MasterAxis.Scale.Min);
                    double v2 = ForwardTransform(MasterAxis.Scale.Max);
                    slaveAxis.Scale.Min = Math.Min(v1, v2);
                    slaveAxis.Scale.Max = Math.Max(v1, v2);
                }
                break;
        }
    }
}

public class GraphLayer
{
    public string Name { get; set; } = "Layer 1";
    public bool IsVisible { get; set; } = true;
    public GraphModel? ParentGraph { get; internal set; }

    public SKRect NormalizedBounds { get; set; } = new SKRect(0f, 0f, 1f, 1f);

    public Axis BottomAxis { get; set; }
    public Axis LeftAxis { get; set; }
    public Axis? TopAxis { get; set; }
    public Axis? RightAxis { get; set; }

    public Collection<IPlotSeries> Series { get; } = [];
    public Legend Legend { get; } = new();

    public SKColor? BackgroundColor { get; set; }
    public SKColor? BorderColor { get; set; }
    public float BorderWidth { get; set; } = 1f;

    public string? PanelLabel { get; set; }
    public PanelLabelPlacement PanelLabelPlacement { get; set; } = PanelLabelPlacement.InsideTopLeft;
    public float PanelLabelFontSize { get; set; } = 14f;
    public string PanelLabelFontFamily { get; set; } = "Arial";
    public bool PanelLabelBold { get; set; } = true;
    public SKColor PanelLabelColor { get; set; } = SKColors.Black;
    public SKPoint PanelLabelOffset { get; set; } = new SKPoint(10f, 20f);

    public CoordinateTransform? LastTransform { get; internal set; }
    public SKRect LastDataArea { get; internal set; }
    public double DefaultPaddingPercent { get; set; } = 0.05;

    public Axis ActiveXAxis => BottomAxis;
    public Axis ActiveYAxis => (RightAxis != null && !LeftAxis.ShowLine) ? RightAxis : LeftAxis;

    public GraphLayer(string name = "Layer 1")
    {
        Name = name;
        BottomAxis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 10.0));
        LeftAxis = new Axis(AxisPosition.Left, new LinearScale(0.0, 10.0));
    }

    public CoordinateTransform CreateTransform(SKRect dataArea)
    {
        return new CoordinateTransform(dataArea, ActiveXAxis.Scale, ActiveYAxis.Scale);
    }

    public void AddSeries(IPlotSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        Series.Add(series);
        series.SeriesChanged += OnSeriesChanged;
        ParentGraph?.Touch();
    }

    public void RemoveSeries(IPlotSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        Series.Remove(series);
        series.SeriesChanged -= OnSeriesChanged;
        ParentGraph?.Touch();
    }

    private void OnSeriesChanged(object? sender, EventArgs e)
    {
        ParentGraph?.Touch();
    }

    public void AutoFitBounds(double? paddingPercent = null)
    {
        if (Series.Count == 0) return;

        double overallMinX = double.MaxValue, overallMaxX = double.MinValue;
        double overallMinY = double.MaxValue, overallMaxY = double.MinValue;
        bool hasData = false;

        foreach (var s in Series)
        {
            if (!s.IsVisible) continue;
            var (minX, maxX, minY, maxY) = s.GetDataBounds();
            overallMinX = Math.Min(overallMinX, minX);
            overallMaxX = Math.Max(overallMaxX, maxX);
            overallMinY = Math.Min(overallMinY, minY);
            overallMaxY = Math.Max(overallMaxY, maxY);
            hasData = true;
        }

        if (!hasData) return;

        double padPercent = paddingPercent ?? DefaultPaddingPercent;
        double spanX = overallMaxX - overallMinX;
        double spanY = overallMaxY - overallMinY;

        double padX = spanX > 0 ? spanX * padPercent : (spanX == 0 ? 1.0 : 0.0);
        double padY = spanY > 0 ? spanY * padPercent : (spanY == 0 ? 1.0 : 0.0);

        if (BottomAxis.Linkage == null)
        {
            BottomAxis.Scale.Min = overallMinX - padX;
            BottomAxis.Scale.Max = overallMaxX + padX;
        }

        if (LeftAxis.Linkage == null)
        {
            LeftAxis.Scale.Min = overallMinY - padY;
            LeftAxis.Scale.Max = overallMaxY + padY;
        }

        if (RightAxis != null && RightAxis.Linkage == null)
        {
            RightAxis.Scale.Min = overallMinY - padY;
            RightAxis.Scale.Max = overallMaxY + padY;
        }

        ParentGraph?.Touch();
    }

    public void SyncLinkedAxes()
    {
        BottomAxis.Linkage?.ApplyToSlave(BottomAxis);
        LeftAxis.Linkage?.ApplyToSlave(LeftAxis);
        TopAxis?.Linkage?.ApplyToSlave(TopAxis);
        RightAxis?.Linkage?.ApplyToSlave(RightAxis);
    }
}
