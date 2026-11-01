using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pf.Core;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public class AddAnnotationCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly AnnotationBase _annotation;

    public string Description => $"Add {_annotation.Name} annotation";

    public AddAnnotationCommand(GraphModel graph, AnnotationBase annotation)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _annotation = annotation ?? throw new ArgumentNullException(nameof(annotation));
    }

    public void Do() => _graph.Annotations.Add(_annotation);
    public void Undo() => _graph.Annotations.Remove(_annotation);
    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is GraphModel targetGraph)
        {
            return new AddAnnotationCommand(targetGraph, _annotation);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.add_annotation(graph='{0}', type='{1}', name='{2}')",
            _graph.Name,
            _annotation.GetType().Name,
            _annotation.Name);
    }
}

public class RemoveAnnotationCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly AnnotationBase _annotation;
    private int _removedIndex = -1;

    public string Description => $"Remove {_annotation.Name} annotation";

    public RemoveAnnotationCommand(GraphModel graph, AnnotationBase annotation)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _annotation = annotation ?? throw new ArgumentNullException(nameof(annotation));
    }

    public void Do()
    {
        _removedIndex = _graph.Annotations.IndexOf(_annotation);
        if (_removedIndex >= 0)
        {
            _graph.Annotations.RemoveAt(_removedIndex);
        }
    }

    public void Undo()
    {
        if (_removedIndex >= 0 && _removedIndex <= _graph.Annotations.Count)
        {
            _graph.Annotations.Insert(_removedIndex, _annotation);
        }
        else
        {
            _graph.Annotations.Add(_annotation);
        }
    }

    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget) => null;

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.remove_annotation(graph='{0}', name='{1}')",
            _graph.Name,
            _annotation.Name);
    }
}

public class GroupAnnotationsCommand : IRepeatableCommand
{
    private readonly List<AnnotationBase> _annotations;
    private readonly string _newGroupId;
    private readonly List<string?> _oldGroupIds = [];

    public string Description => $"Group {_annotations.Count} annotations";

    public GroupAnnotationsCommand(IEnumerable<AnnotationBase> annotations, string groupId)
    {
        _annotations = (annotations ?? throw new ArgumentNullException(nameof(annotations))).ToList();
        _newGroupId = groupId ?? Guid.NewGuid().ToString("N");
        _oldGroupIds.AddRange(_annotations.Select(a => a.GroupId));
    }

    public void Do()
    {
        foreach (var ann in _annotations)
        {
            ann.GroupId = _newGroupId;
        }
    }

    public void Undo()
    {
        for (int i = 0; i < _annotations.Count; i++)
        {
            _annotations[i].GroupId = _oldGroupIds[i];
        }
    }

    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget) => null;

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.group_annotations(group='{0}', count={1})",
            _newGroupId,
            _annotations.Count);
    }
}
