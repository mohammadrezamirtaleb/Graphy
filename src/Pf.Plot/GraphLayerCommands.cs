using System;
using System.Globalization;
using Pf.Core;

namespace Pf.Plot;

public sealed class AddLayerCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly GraphLayer _layer;

    public string Description => $"Add Layer '{_layer.Name}'";

    public AddLayerCommand(GraphModel graph, GraphLayer layer)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _layer = layer ?? throw new ArgumentNullException(nameof(layer));
    }

    public void Do()
    {
        _graph.AddLayer(_layer);
    }

    public void Undo()
    {
        _graph.RemoveLayer(_layer);
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => string.Format(CultureInfo.InvariantCulture, "graph.AddLayer(new GraphLayer(\"{0}\"));", _layer.Name);

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetGraph = currentTarget as GraphModel ?? _graph;
        var newLayer = new GraphLayer($"Layer {targetGraph.Layers.Count + 1}");
        return new AddLayerCommand(targetGraph, newLayer);
    }
}

public sealed class RemoveLayerCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly GraphLayer _layer;
    private int _removedIndex = -1;

    public string Description => $"Remove Layer '{_layer.Name}'";

    public RemoveLayerCommand(GraphModel graph, GraphLayer layer)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _layer = layer ?? throw new ArgumentNullException(nameof(layer));
    }

    public void Do()
    {
        _removedIndex = _graph.Layers.IndexOf(_layer);
        _graph.RemoveLayer(_layer);
    }

    public void Undo()
    {
        if (_removedIndex >= 0 && _removedIndex <= _graph.Layers.Count)
        {
            _layer.ParentGraph = _graph;
            _graph.Layers.Insert(_removedIndex, _layer);
            _graph.Touch();
        }
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => string.Format(CultureInfo.InvariantCulture, "graph.RemoveLayer(\"{0}\");", _layer.Name);

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetGraph = currentTarget as GraphModel ?? _graph;
        var layerToRemove = currentTarget as GraphLayer ?? (targetGraph.Layers.Count > 1 ? targetGraph.Layers[^1] : _layer);
        return new RemoveLayerCommand(targetGraph, layerToRemove);
    }
}

public sealed class LinkAxesCommand : IRepeatableCommand
{
    private readonly Axis _slaveAxis;
    private readonly AxisLinkage? _newLinkage;
    private readonly AxisLinkage? _previousLinkage;
    private readonly double _previousMin;
    private readonly double _previousMax;

    public string Description => $"Link Axis to '{_newLinkage?.MasterAxis.Title ?? "Master"}'";

    public LinkAxesCommand(Axis slaveAxis, AxisLinkage? linkage)
    {
        _slaveAxis = slaveAxis ?? throw new ArgumentNullException(nameof(slaveAxis));
        _newLinkage = linkage;
        _previousLinkage = slaveAxis.Linkage;
        _previousMin = slaveAxis.Scale.Min;
        _previousMax = slaveAxis.Scale.Max;
    }

    public void Do()
    {
        _slaveAxis.Linkage = _newLinkage;
        _slaveAxis.Linkage?.ApplyToSlave(_slaveAxis);
    }

    public void Undo()
    {
        _slaveAxis.Linkage = _previousLinkage;
        _slaveAxis.Scale.Min = _previousMin;
        _slaveAxis.Scale.Max = _previousMax;
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => _newLinkage is ExpressionAxisLinkage expression
        ? string.Create(CultureInfo.InvariantCulture, $"LinkAxesByExpression(slave: {_slaveAxis.Position}, forward: {System.Text.Json.JsonSerializer.Serialize(expression.ForwardExpression)}, inverse: {System.Text.Json.JsonSerializer.Serialize(expression.InverseExpression)});")
        : string.Format(
        CultureInfo.InvariantCulture,
        "LinkAxes(slave: {0}, mode: {1});",
        _slaveAxis.Position,
        _newLinkage?.Mode.ToString() ?? "None");

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetAxis = currentTarget as Axis ?? _slaveAxis;
        return new LinkAxesCommand(targetAxis, _newLinkage);
    }
}
