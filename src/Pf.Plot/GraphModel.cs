using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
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

    public ObservableCollection<GraphLayer> Layers { get; } = [];
    public ObservableCollection<AnnotationBase> Annotations { get; } = [];

    public GraphLayer PrimaryLayer => Layers.Count > 0 ? Layers[0] : throw new InvalidOperationException("Graph has no layers.");

    public Axis BottomAxis => PrimaryLayer.BottomAxis;
    public Axis LeftAxis => PrimaryLayer.LeftAxis;
    public Axis? TopAxis { get => PrimaryLayer.TopAxis; set => PrimaryLayer.TopAxis = value; }
    public Axis? RightAxis { get => PrimaryLayer.RightAxis; set => PrimaryLayer.RightAxis = value; }

    public Collection<IPlotSeries> Series => PrimaryLayer.Series;
    public Legend Legend => PrimaryLayer.Legend;

    public SKColor BackgroundColor { get; set; } = SKColors.White;
    public SKColor? PlotAreaColor { get; set; } = SKColors.White;
    public SKColor? PlotBorderColor { get; set; } = SKColors.Black;
    public float PlotBorderWidth { get; set; } = 1.2f;

    public SKRect LastDataArea { get; internal set; }
    public CoordinateTransform? LastTransform { get; internal set; }
    public SceneNode? OverlayNode { get; set; }
    public double DefaultPaddingPercent { get; set; } = 0.05;
    public double PhysicalWidthMm { get; set; } = 89.0;
    public double PhysicalHeightMm { get; set; } = 75.0;
    public ColorblindMode ColorblindMode { get; set; } = ColorblindMode.Normal;

    public GraphModel(string name) : base(name)
    {
        var primaryLayer = new GraphLayer("Layer 1")
        {
            ParentGraph = this
        };
        Layers.Add(primaryLayer);
    }

    public void AddLayer(GraphLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        layer.ParentGraph = this;
        Layers.Add(layer);
        Touch();
    }

    public bool RemoveLayer(GraphLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        if (layer == PrimaryLayer && Layers.Count == 1)
        {
            throw new InvalidOperationException("Cannot remove the primary layer of a graph.");
        }

        bool removed = Layers.Remove(layer);
        if (removed)
        {
            layer.ParentGraph = null;
            Touch();
        }
        return removed;
    }

    public GraphLayer CreateDualYLayer(string y2Title = "", IScale? y2Scale = null)
    {
        var y2Layer = new GraphLayer($"Layer {Layers.Count + 1}")
        {
            ParentGraph = this,
            NormalizedBounds = new SKRect(0f, 0f, 1f, 1f)
        };

        // Link X-axis to primary layer's BottomAxis
        y2Layer.BottomAxis.Linkage = AxisLinkage.CreateIdentical(BottomAxis);
        y2Layer.BottomAxis.ShowLine = false;
        y2Layer.BottomAxis.ShowTickLabels = false;

        // Hide left axis on dual Y layer
        y2Layer.LeftAxis.ShowLine = false;
        y2Layer.LeftAxis.ShowTickLabels = false;

        // Create right axis for Y2
        y2Layer.RightAxis = new Axis(AxisPosition.Right, y2Scale ?? new LinearScale(0.0, 10.0))
        {
            Title = y2Title,
            ShowLine = true,
            ShowTickLabels = true
        };

        Layers.Add(y2Layer);
        Touch();
        return y2Layer;
    }

    public GraphLayer CreateInsetLayer(SKRect normalizedBounds, string name = "Inset")
    {
        var insetLayer = new GraphLayer(name)
        {
            ParentGraph = this,
            NormalizedBounds = normalizedBounds,
            BackgroundColor = SKColors.White,
            BorderColor = SKColors.Black,
            BorderWidth = 1f
        };

        // Inset has independent axes with smaller fonts by default
        insetLayer.BottomAxis.TickLabelFontSize = 8f;
        insetLayer.BottomAxis.TitleFontSize = 9f;
        insetLayer.LeftAxis.TickLabelFontSize = 8f;
        insetLayer.LeftAxis.TitleFontSize = 9f;

        Layers.Add(insetLayer);
        Touch();
        return insetLayer;
    }

    public void AddSeries(IPlotSeries series)
    {
        PrimaryLayer.AddSeries(series);
    }

    public void RemoveSeries(IPlotSeries series)
    {
        PrimaryLayer.RemoveSeries(series);
    }

    public void AutoFitBounds(double? paddingPercent = null)
    {
        foreach (var layer in Layers)
        {
            layer.AutoFitBounds(paddingPercent ?? DefaultPaddingPercent);
        }
        SyncLinkedAxes();
    }

    public void SyncLinkedAxes()
    {
        foreach (var layer in Layers)
        {
            layer.SyncLinkedAxes();
        }
    }

    private void UpdateAutoAxisTitles()
    {
        if (!AutoAxisTitles) return;

        foreach (var layer in Layers)
        {
            if (layer.Series.Count == 0) continue;
            var firstSeries = layer.Series[0];
            if (string.IsNullOrEmpty(layer.BottomAxis.Title) && firstSeries.XColumn != null)
            {
                layer.BottomAxis.Title = FormatColumnTitle(firstSeries.XColumn);
            }

            if (layer.RightAxis != null && !layer.LeftAxis.ShowLine)
            {
                if (string.IsNullOrEmpty(layer.RightAxis.Title) && firstSeries.YColumn != null)
                {
                    layer.RightAxis.Title = FormatColumnTitle(firstSeries.YColumn);
                }
            }
            else if (string.IsNullOrEmpty(layer.LeftAxis.Title) && firstSeries.YColumn != null)
            {
                layer.LeftAxis.Title = FormatColumnTitle(firstSeries.YColumn);
            }
        }
    }

    private static string FormatColumnTitle(IColumn col)
    {
        string name = !string.IsNullOrEmpty(col.LongName) ? col.LongName : col.Name;
        return !string.IsNullOrEmpty(col.Units) ? $"{name} ({col.Units})" : name;
    }

    public Scene BuildScene(float width, float height) => BuildScene(width, height, null);

    /// <summary>Builds a figure and optionally reports rendered elements for canvas selection.</summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene and nodes are transferred to caller.")]
    public Scene BuildScene(float width, float height, Action<object, SceneNode>? registerElement)
    {
        SyncLinkedAxes();
        UpdateAutoAxisTitles();

        var scene = new Scene
        {
            Width = width,
            Height = height,
            BackgroundColor = BackgroundColor
        };

        // 1. Calculate primary layout data area (accounting for dual axes if any full-extent layer has a RightAxis)
        var secondaryRightAxis = Layers.FirstOrDefault(l => l != PrimaryLayer && l.IsVisible && l.NormalizedBounds == new SKRect(0f, 0f, 1f, 1f) && l.RightAxis != null && l.RightAxis.ShowLine)?.RightAxis;
        var secondaryTopAxis = Layers.FirstOrDefault(l => l != PrimaryLayer && l.IsVisible && l.NormalizedBounds == new SKRect(0f, 0f, 1f, 1f) && l.TopAxis != null && l.TopAxis.ShowLine)?.TopAxis;

        var effectiveRightAxis = PrimaryLayer.RightAxis ?? secondaryRightAxis;
        var effectiveTopAxis = PrimaryLayer.TopAxis ?? secondaryTopAxis;

        var primaryDataArea = TightLayout.ComputeDataArea(
            width, height, Title,
            PrimaryLayer.BottomAxis, PrimaryLayer.LeftAxis, effectiveTopAxis, effectiveRightAxis, PrimaryLayer.Legend);

        LastDataArea = primaryDataArea;
        LastTransform = PrimaryLayer.CreateTransform(primaryDataArea);
        PrimaryLayer.LastDataArea = primaryDataArea;
        PrimaryLayer.LastTransform = LastTransform;

        // 2. Plot area background and border
        if (PlotAreaColor.HasValue || (PlotBorderColor.HasValue && PlotBorderWidth > 0))
        {
            scene.Root.AddChild(new RectNode
            {
                Rect = primaryDataArea,
                FillColor = PlotAreaColor,
                StrokeColor = PlotBorderColor,
                StrokeWidth = PlotBorderWidth
            });
        }

        // 3. Render each layer
        foreach (var layer in Layers)
        {
            if (!layer.IsVisible) continue;

            var firstSeries = layer.Series.FirstOrDefault(s => s.IsVisible);
            if (layer.BottomAxis.Context == null && firstSeries?.XColumn != null)
            {
                layer.BottomAxis.Context = new LiveFieldContext { Column = firstSeries.XColumn, Graph = this, Worksheet = (firstSeries.XColumn as ColumnBase)?.Parent as Worksheet };
            }
            if (layer.LeftAxis.Context == null && firstSeries?.YColumn != null)
            {
                layer.LeftAxis.Context = new LiveFieldContext { Column = firstSeries.YColumn, Graph = this, Worksheet = (firstSeries.YColumn as ColumnBase)?.Parent as Worksheet };
            }
            if (layer.RightAxis != null && layer.RightAxis.Context == null && firstSeries?.YColumn != null)
            {
                layer.RightAxis.Context = new LiveFieldContext { Column = firstSeries.YColumn, Graph = this, Worksheet = (firstSeries.YColumn as ColumnBase)?.Parent as Worksheet };
            }

            SKRect layerDataArea;
            bool isInset = layer.NormalizedBounds != new SKRect(0f, 0f, 1f, 1f);

            if (isInset)
            {
                var norm = layer.NormalizedBounds;
                var insetCanvasRect = new SKRect(
                    width * norm.Left,
                    height * norm.Top,
                    width * norm.Right,
                    height * norm.Bottom);

                // Inset background and border
                if (layer.BackgroundColor.HasValue || (layer.BorderColor.HasValue && layer.BorderWidth > 0))
                {
                    scene.Root.AddChild(new RectNode
                    {
                        Rect = insetCanvasRect,
                        FillColor = layer.BackgroundColor,
                        StrokeColor = layer.BorderColor,
                        StrokeWidth = layer.BorderWidth
                    });
                }

                // Tight layout inside inset rect
                layerDataArea = TightLayout.ComputeDataArea(
                    insetCanvasRect.Width, insetCanvasRect.Height, "",
                    layer.BottomAxis, layer.LeftAxis, layer.TopAxis, layer.RightAxis, null);

                layerDataArea = new SKRect(
                    insetCanvasRect.Left + layerDataArea.Left,
                    insetCanvasRect.Top + layerDataArea.Top,
                    insetCanvasRect.Left + layerDataArea.Right,
                    insetCanvasRect.Top + layerDataArea.Bottom);
            }
            else
            {
                layerDataArea = primaryDataArea;
            }

            var transform = layer.CreateTransform(layerDataArea);
            layer.LastDataArea = layerDataArea;
            layer.LastTransform = transform;

            // Axes
            if (layer.BottomAxis.ShowLine) scene.Root.AddChild(layer.BottomAxis.GenerateSceneNodes(transform));
            if (layer.LeftAxis.ShowLine) scene.Root.AddChild(layer.LeftAxis.GenerateSceneNodes(transform));
            if (layer.TopAxis != null && layer.TopAxis.ShowLine) scene.Root.AddChild(layer.TopAxis.GenerateSceneNodes(transform));
            if (layer.RightAxis != null && layer.RightAxis.ShowLine) scene.Root.AddChild(layer.RightAxis.GenerateSceneNodes(transform));

            // Data series (clipped to layer's data area)
            var dataGroup = new GroupNode
            {
                ClipBounds = layerDataArea
            };
            foreach (var s in layer.Series)
            {
                if (s.IsVisible)
                {
                    var node = s.GenerateSceneNodes(transform);
                    dataGroup.AddChild(node);
                    registerElement?.Invoke(s, node);
                }
            }
            scene.Root.AddChild(dataGroup);

            // Inset legend if visible
            if (isInset && layer.Legend.IsVisible && layer.Series.Count > 0)
            {
                var legend = layer.Legend.GenerateSceneNode([.. layer.Series], layerDataArea);
                scene.Root.AddChild(legend);
                registerElement?.Invoke(layer.Legend, legend);
            }

            // Panel Label (e.g. "(a)", "(b)", "A")
            if (!string.IsNullOrEmpty(layer.PanelLabel))
            {
                SKPoint labelPos = layer.PanelLabelPlacement switch
                {
                    PanelLabelPlacement.InsideTopLeft => new SKPoint(layerDataArea.Left + layer.PanelLabelOffset.X, layerDataArea.Top + layer.PanelLabelOffset.Y),
                    PanelLabelPlacement.OutsideTopLeft => new SKPoint(layerDataArea.Left - layer.PanelLabelOffset.X, layerDataArea.Top - layer.PanelLabelOffset.Y),
                    PanelLabelPlacement.InsideTopRight => new SKPoint(layerDataArea.Right - layer.PanelLabelOffset.X, layerDataArea.Top + layer.PanelLabelOffset.Y),
                    _ => new SKPoint(layerDataArea.Left + layer.PanelLabelOffset.X, layerDataArea.Top + layer.PanelLabelOffset.Y)
                };

                scene.Root.AddChild(new TextNode
                {
                    Text = layer.PanelLabel,
                    Position = labelPos,
                    FontFamily = layer.PanelLabelFontFamily,
                    TextSize = layer.PanelLabelFontSize,
                    Color = layer.PanelLabelColor,
                    Alignment = layer.PanelLabelPlacement == PanelLabelPlacement.InsideTopRight ? SKTextAlign.Right : SKTextAlign.Left
                });
            }
        }

        // 4. Title
        if (!string.IsNullOrEmpty(Title))
        {
            var title = new TextNode
            {
                Text = Title,
                Position = new SKPoint(primaryDataArea.MidX, 16f),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center
            };
            scene.Root.AddChild(title);
            registerElement?.Invoke(this, title);
        }

        // 5. Global / Primary Legend (collects series from all full-extent layers)
        if (PrimaryLayer.Legend.IsVisible)
        {
            var fullSeries = Layers
                .Where(l => l.IsVisible && l.NormalizedBounds == new SKRect(0f, 0f, 1f, 1f))
                .SelectMany(l => l.Series)
                .ToList();

            if (fullSeries.Count > 0)
            {
                var legend = PrimaryLayer.Legend.GenerateSceneNode(fullSeries, primaryDataArea);
                scene.Root.AddChild(legend);
                registerElement?.Invoke(PrimaryLayer.Legend, legend);
            }
        }

        // 6. Annotations
        var canvasRect = new SKRect(0f, 0f, width, height);
        foreach (var ann in Annotations)
        {
            if (!ann.IsVisible) continue;
            var targetLayer = (ann.TargetLayerIndex >= 0 && ann.TargetLayerIndex < Layers.Count)
                ? Layers[ann.TargetLayerIndex]
                : PrimaryLayer;
            var trans = targetLayer.LastTransform ?? LastTransform ?? targetLayer.CreateTransform(primaryDataArea);
            scene.Root.AddChild(ann.GenerateSceneNodes(trans, canvasRect));
        }

        // 7. Overlay
        if (OverlayNode != null)
        {
            scene.Root.AddChild(OverlayNode);
        }

        // 8. Colorblind Simulation Filter
        if (ColorblindMode != ColorblindMode.Normal)
        {
            scene.ColorFilter = SKColorFilter.CreateColorMatrix(ColorblindSimulator.GetColorMatrix(ColorblindMode));
        }

        return scene;
    }
}
