using System;
using System.Globalization;
using System.Reflection;
using Pf.Core;
using SkiaSharp;

namespace Pf.Plot;

/// <summary>
/// Undoable command to modify a property on a graph, axis, series, or legend element.
/// Powered by the command stream with repeat and audit support.
/// </summary>
public sealed class SetObjectPropertyCommand : IRepeatableCommand
{
    private readonly object _target;
    private readonly string _propertyName;
    private readonly PropertyInfo _propInfo;
    private readonly object? _oldValue;
    private object? _newValue;

    public string Description => $"Set {_target.GetType().Name}.{_propertyName} = {FormatValue(_newValue)}";

    public SetObjectPropertyCommand(object target, string propertyName, object? newValue)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);

        _propertyName = propertyName;
        var prop = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new ArgumentException($"Property '{propertyName}' not found on type '{target.GetType().Name}'.", nameof(propertyName));

        if (!prop.CanWrite)
        {
            throw new InvalidOperationException($"Property '{propertyName}' on '{target.GetType().Name}' is read-only.");
        }

        _propInfo = prop;
        _oldValue = prop.GetValue(target);
        _newValue = ConvertToTargetType(newValue, prop.PropertyType);
        if (_newValue is double d && !double.IsFinite(d) || _newValue is float f && !float.IsFinite(f))
            throw new ArgumentOutOfRangeException(nameof(newValue), "Enter a finite value.");
        if (target is IScale scale && _newValue is double bound &&
            (propertyName == nameof(IScale.Min) && bound >= scale.Max || propertyName == nameof(IScale.Max) && bound <= scale.Min))
            throw new ArgumentOutOfRangeException(nameof(newValue), "The minimum must be below the maximum.");
        if (target is HistogramPlotSeries && propertyName == nameof(HistogramPlotSeries.BinCount) &&
            _newValue is int bins && (bins < 1 || bins > 10_000))
            throw new ArgumentOutOfRangeException(nameof(newValue), "Enter a bin count from 1 to 10,000.");
    }

    public void Do()
    {
        _propInfo.SetValue(_target, _newValue);
        TriggerTouch(_target);
    }

    public void Undo()
    {
        _propInfo.SetValue(_target, _oldValue);
        TriggerTouch(_target);
    }

    public bool TryMerge(ICommand nextCommand)
    {
        if (nextCommand is SetObjectPropertyCommand next &&
            next._target == _target &&
            string.Equals(next._propertyName, _propertyName, StringComparison.Ordinal))
        {
            _newValue = next._newValue;
            return true;
        }
        return false;
    }

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        var targetToUse = currentTarget ?? _target;
        var prop = targetToUse.GetType().GetProperty(_propertyName, BindingFlags.Public | BindingFlags.Instance);
        if (prop != null && prop.CanWrite && prop.PropertyType == _propInfo.PropertyType)
        {
            return new SetObjectPropertyCommand(targetToUse, _propertyName, _newValue);
        }
        return null;
    }

    public string ToScript()
    {
        string targetName = _target is ProjectObject po ? po.Name : _target.GetType().Name;
        return string.Format(
            CultureInfo.InvariantCulture,
            "target(\"{0}\").{1} = {2};",
            targetName, _propertyName, FormatValue(_newValue));
    }

    private static void TriggerTouch(object target)
    {
        if (target is ProjectObject po)
        {
            po.Touch();
        }
        else if (target is IPlotSeries ps)
        {
            // Series changes notify graph
            var method = ps.GetType().GetMethod("NotifySeriesChanged", BindingFlags.NonPublic | BindingFlags.Instance);
            method?.Invoke(ps, null);
        }
    }

    private static object? ConvertToTargetType(object? value, Type targetType)
    {
        if (value == null) return null;
        targetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (targetType.IsAssignableFrom(value.GetType())) return value;

        if (targetType == typeof(SKColor) && value is string hex)
        {
            return SKColor.Parse(hex);
        }

        if (targetType.IsEnum && value is string enumStr)
        {
            return Enum.Parse(targetType, enumStr, ignoreCase: true);
        }

        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    private static string FormatValue(object? val)
    {
        if (val == null) return "null";
        if (val is SKColor col) return $"\"#{col.Red:X2}{col.Green:X2}{col.Blue:X2}\"";
        if (val is string s) return $"\"{s}\"";
        if (val is IFormattable f) return f.ToString(null, CultureInfo.InvariantCulture);
        return val.ToString() ?? "";
    }
}
