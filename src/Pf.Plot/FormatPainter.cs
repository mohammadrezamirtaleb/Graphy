using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Pf.Core;
using SkiaSharp;

namespace Pf.Plot;

public sealed class FormatSnapshot
{
    public Type TargetType { get; }
    public Dictionary<string, object?> Properties { get; } = new(StringComparer.Ordinal);

    public FormatSnapshot(Type targetType)
    {
        TargetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
    }
}

public sealed class ApplyFormatCommand : IRepeatableCommand
{
    private readonly object _target;
    private readonly FormatSnapshot _snapshot;
    private readonly Dictionary<string, object?> _previousValues = new(StringComparer.Ordinal);

    public string Description => $"Apply format to {_target.GetType().Name}";

    public ApplyFormatCommand(object target, FormatSnapshot snapshot)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));

        var targetType = target.GetType();
        foreach (var (propName, _) in snapshot.Properties)
        {
            var prop = targetType.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanRead && prop.CanWrite)
            {
                _previousValues[propName] = prop.GetValue(target);
            }
        }
    }

    public void Do()
    {
        ApplyDictionary(_snapshot.Properties);
    }

    public void Undo()
    {
        ApplyDictionary(_previousValues);
    }

    private void ApplyDictionary(Dictionary<string, object?> values)
    {
        var targetType = _target.GetType();
        foreach (var (propName, val) in values)
        {
            var prop = targetType.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(_target, val);
            }
        }

        if (_target is ProjectObject po)
        {
            po.Touch();
        }
        else if (_target is IPlotSeries ps)
        {
            var method = ps.GetType().GetMethod("NotifySeriesChanged", BindingFlags.NonPublic | BindingFlags.Instance);
            method?.Invoke(ps, null);
        }
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        var target = currentTarget ?? _target;
        if (target != null && _snapshot.TargetType.IsAssignableFrom(target.GetType()))
        {
            return new ApplyFormatCommand(target, _snapshot);
        }
        return null;
    }

    public string ToScript()
    {
        string targetName = _target is ProjectObject po ? po.Name : _target.GetType().Name;
        return $"target(\"{targetName}\").ApplyFormat();";
    }
}

public class FormatPainter
{
    public FormatSnapshot? CurrentSnapshot { get; private set; }

    public bool HasFormat => CurrentSnapshot != null;

    public void CopyFormat(object source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var snapshot = new FormatSnapshot(source.GetType());
        var props = source.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);

        // Properties eligible for visual formatting transfer
        var stylePropertyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Color", "LineColor", "StrokeWidth", "StrokeColor", "FillColor",
            "SymbolFillColor", "SymbolStrokeColor", "SymbolSize", "SymbolShape",
            "BarColor", "BarWidthRatio",
            "BackgroundColor", "PlotAreaColor", "PlotBorderColor", "PlotBorderWidth",
            "TitleFontFamily", "TitleFontSize", "TitleColor",
            "TickLabelFontFamily", "TickLabelFontSize", "TickLabelColor",
            "ShowLine", "LineWidth", "TickDirection", "MajorTickLength", "MinorTickLength",
            "ShowMajorGrid", "ShowMinorGrid", "MajorGridColor", "MinorGridColor",
            "FontFamily", "FontSize", "TextColor", "BorderColor", "BorderWidth", "CornerRadius"
        };

        foreach (var prop in props)
        {
            if (prop.CanRead && prop.CanWrite && stylePropertyNames.Contains(prop.Name))
            {
                snapshot.Properties[prop.Name] = prop.GetValue(source);
            }
        }

        CurrentSnapshot = snapshot;
    }

    public bool CanApplyTo(object target)
    {
        if (target == null || CurrentSnapshot == null) return false;

        // Can apply between series (even Line to Scatter) or between axes or between graphs
        if (typeof(IPlotSeries).IsAssignableFrom(CurrentSnapshot.TargetType) && target is IPlotSeries) return true;
        if (typeof(Axis).IsAssignableFrom(CurrentSnapshot.TargetType) && target is Axis) return true;
        if (typeof(GraphModel).IsAssignableFrom(CurrentSnapshot.TargetType) && target is GraphModel) return true;
        if (typeof(Legend).IsAssignableFrom(CurrentSnapshot.TargetType) && target is Legend) return true;

        return CurrentSnapshot.TargetType.IsAssignableFrom(target.GetType());
    }

    public ICommand CreateApplyCommand(object target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (CurrentSnapshot == null)
        {
            throw new InvalidOperationException("No format has been copied yet.");
        }

        return new ApplyFormatCommand(target, CurrentSnapshot);
    }
}
