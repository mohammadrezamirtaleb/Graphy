using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Pf.Core;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public class GraphModel : ProjectObject
{
    private string _title = string.Empty;
    private bool _autoAxisTitles = true;

    public string Title
    {
        get => _title;
        set { _title = value; Touch(); }
    }

    public float TitleFontSize { get; set; } = 14f;
    public string TitleFontFamily { get; set; } = "Arial";
    public SKColor TitleColor { get; set; } = SKColors.Black;

    public bool AutoAxisTitles
    {
        get => _autoAxisTitles;
        set { _autoAxisTitles = value; Touch(); }
    }

    public Axis BottomAxis { get; }
    public Axis LeftAxis { get; }
    public Axis? TopAxis { get; set; }
    public Axis? RightAxis { get; set; }

    public Collection<IPlotSeries> Series { get; } = [];
    public Legend Legend { get; } = new();

    public SKColor BackgroundColor { get; set; } = SKColors.White;
    public SKColor? PlotAreaColor { get; set; } = SKColors.White;
    public SKColor? PlotBorderColor { get; set; } = SKColors.Black;
    public float PlotBorderWidth { get; set; } = 1.2f;

    public SKRect LastDataArea { get; internal set; }
    public CoordinateTransform? LastTransform { get; internal set; }
    public SceneNode? OverlayNode { get; set; }
    public double DefaultPaddingPercent { get; set; } = 0.05;

    public GraphModel(string name) : base(name)
    {
        BottomAxis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 10.0));
        LeftAxis = new Axis(AxisPosition.Left, new LinearScale(0.0, 10.0));
    }

    public void AddSeries(IPlotSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        Series.Add(series);
        series.SeriesChanged += OnSeriesChanged;
        Touch();
    }

    public void RemoveSeries(IPlotSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        Series.Remove(series);
        series.SeriesChanged -= OnSeriesChanged;
        Touch();
    }

    private void OnSeriesChanged(object? sender, EventArgs e)
    {
        Touch();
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
        double padX = spanX > 0 ? spanX * padPercent : 1.0;
        double padY = spanY > 0 ? spanY * padPercent : 1.0;

        BottomAxis.Scale.Min = overallMinX - padX;
        BottomAxis.Scale.Max = overallMaxX + padX;
        LeftAxis.Scale.Min = overallMinY - padY;
        LeftAxis.Scale.Max = overallMaxY + padY;
    }

    private void UpdateAutoAxisTitles()
    {
        if (!AutoAxisTitles || Series.Count == 0) return;

        var firstSeries = Series[0];
        if (string.IsNullOrEmpty(BottomAxis.Title) && firstSeries.XColumn != null)
        {
            BottomAxis.Title = FormatColumnTitle(firstSeries.XColumn);
        }

        if (string.IsNullOrEmpty(LeftAxis.Title) && firstSeries.YColumn != null)
        {
            LeftAxis.Title = FormatColumnTitle(firstSeries.YColumn);
        }
    }

    private static string FormatColumnTitle(IColumn col)
    {
        string name = !string.IsNullOrEmpty(col.LongName) ? col.LongName : col.Name;
        return !string.IsNullOrEmpty(col.Units) ? $"{name} ({col.Units})" : name;
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene and nodes are transferred to caller.")]
    public Scene BuildScene(float width, float height)
    {
        UpdateAutoAxisTitles();

        var scene = new Scene
        {
            Width = width,
            Height = height,
            BackgroundColor = BackgroundColor
        };

        // 1. Calculate tight layout data area
        var dataArea = TightLayout.ComputeDataArea(
            width, height, Title,
            BottomAxis, LeftAxis, TopAxis, RightAxis, Legend);

        var transform = new CoordinateTransform(dataArea, BottomAxis.Scale, LeftAxis.Scale);
        LastDataArea = dataArea;
        LastTransform = transform;

        // 2. Plot area background and border
        if (PlotAreaColor.HasValue || (PlotBorderColor.HasValue && PlotBorderWidth > 0))
        {
            scene.Root.AddChild(new RectNode
            {
                Rect = dataArea,
                FillColor = PlotAreaColor,
                StrokeColor = PlotBorderColor,
                StrokeWidth = PlotBorderWidth
            });
        }

        // 3. Axes grids and lines
        scene.Root.AddChild(BottomAxis.GenerateSceneNodes(transform));
        scene.Root.AddChild(LeftAxis.GenerateSceneNodes(transform));
        if (TopAxis != null) scene.Root.AddChild(TopAxis.GenerateSceneNodes(transform));
        if (RightAxis != null) scene.Root.AddChild(RightAxis.GenerateSceneNodes(transform));

        // 4. Data series (clipped to plot data area)
        var dataGroup = new GroupNode
        {
            ClipBounds = dataArea
        };
        foreach (var s in Series)
        {
            if (s.IsVisible)
            {
                dataGroup.AddChild(s.GenerateSceneNodes(transform));
            }
        }
        scene.Root.AddChild(dataGroup);

        // 5. Title
        if (!string.IsNullOrEmpty(Title))
        {
            scene.Root.AddChild(new TextNode
            {
                Text = Title,
                Position = new SKPoint(dataArea.MidX, 16f),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center
            });
        }

        // 6. Legend
        if (Legend.IsVisible && Series.Count > 0)
        {
            scene.Root.AddChild(Legend.GenerateSceneNode([.. Series], dataArea));
        }

        // 7. Overlay
        if (OverlayNode != null)
        {
            scene.Root.AddChild(OverlayNode);
        }

        return scene;
    }
}
