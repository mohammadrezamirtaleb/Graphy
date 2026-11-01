using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pf.Core;
using SkiaSharp;

namespace Pf.Plot;

public sealed class ArrangeMultiPanelCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly MultiPanelGridConfig _config;
    private readonly List<(GraphLayer Layer, SKRect Bounds, bool ShowTickLabels, string Title, AxisLinkage? Linkage, string? PanelLabel)> _previousState = [];

    public string Description => string.Format(CultureInfo.InvariantCulture, "Arrange Multi-Panel ({0}x{1})", _config.Rows, _config.Columns);

    public ArrangeMultiPanelCommand(GraphModel graph, MultiPanelGridConfig config)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _config = config ?? throw new ArgumentNullException(nameof(config));

        foreach (var l in _graph.Layers)
        {
            _previousState.Add((l, l.NormalizedBounds, l.BottomAxis.ShowTickLabels, l.BottomAxis.Title, l.BottomAxis.Linkage, l.PanelLabel));
        }
    }

    public void Do()
    {
        MultiPanelLayout.ApplyGridLayout(_graph, _config);
    }

    public void Undo()
    {
        foreach (var (layer, bounds, showTickLabels, title, linkage, panelLabel) in _previousState)
        {
            layer.NormalizedBounds = bounds;
            layer.BottomAxis.ShowTickLabels = showTickLabels;
            layer.BottomAxis.Title = title;
            layer.BottomAxis.Linkage = linkage;
            layer.PanelLabel = panelLabel;
        }
        _graph.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => string.Format(
        CultureInfo.InvariantCulture,
        "MultiPanelLayout.ApplyGridLayout(graph, new MultiPanelGridConfig {{ Rows = {0}, Columns = {1}, StackedSharedX = {2} }});",
        _config.Rows, _config.Columns, _config.StackedSharedX ? "true" : "false");

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetGraph = currentTarget as GraphModel ?? _graph;
        return new ArrangeMultiPanelCommand(targetGraph, _config);
    }
}

public sealed class SetAutoLetteringCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly PanelLetteringFormat _format;
    private readonly PanelLabelPlacement _placement;
    private readonly List<(GraphLayer Layer, string? Label, PanelLabelPlacement Placement)> _previousLabels = [];

    public string Description => string.Format(CultureInfo.InvariantCulture, "Set Auto-Lettering ({0})", _format);

    public SetAutoLetteringCommand(GraphModel graph, PanelLetteringFormat format, PanelLabelPlacement placement = PanelLabelPlacement.InsideTopLeft)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _format = format;
        _placement = placement;

        foreach (var l in _graph.Layers)
        {
            _previousLabels.Add((l, l.PanelLabel, l.PanelLabelPlacement));
        }
    }

    public void Do()
    {
        MultiPanelLayout.ApplyAutoLettering(_graph, _format, _placement);
    }

    public void Undo()
    {
        foreach (var (layer, label, placement) in _previousLabels)
        {
            layer.PanelLabel = label;
            layer.PanelLabelPlacement = placement;
        }
        _graph.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => string.Format(
        CultureInfo.InvariantCulture,
        "MultiPanelLayout.ApplyAutoLettering(graph, PanelLetteringFormat.{0}, PanelLabelPlacement.{1});",
        _format, _placement);

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetGraph = currentTarget as GraphModel ?? _graph;
        return new SetAutoLetteringCommand(targetGraph, _format, _placement);
    }
}
