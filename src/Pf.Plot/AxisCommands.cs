using System;
using System.Collections.Generic;
using System.Globalization;
using Pf.Core;

namespace Pf.Plot;

public sealed class AddAxisBreakCommand : IRepeatableCommand
{
    private readonly Axis _axis;
    private readonly double _start;
    private readonly double _end;
    private readonly float _breakPositionRatio;
    private readonly IScale _previousScale;
    private readonly AxisBreak? _previousBreak;

    public string Description => string.Format(CultureInfo.InvariantCulture, "Add Break to {0} Axis ({1}..{2})", _axis.Position, _start, _end);

    public AddAxisBreakCommand(Axis axis, double start, double end, float breakPositionRatio = 0.5f)
    {
        _axis = axis ?? throw new ArgumentNullException(nameof(axis));
        _start = start;
        _end = end;
        _breakPositionRatio = breakPositionRatio;
        _previousScale = axis.Scale;
        _previousBreak = axis.Break;
    }

    public void Do()
    {
        _axis.AddBreak(_start, _end, _breakPositionRatio);
    }

    public void Undo()
    {
        _axis.Scale = _previousScale;
        _axis.Break = _previousBreak;
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => string.Format(
        CultureInfo.InvariantCulture,
        "axis.AddBreak({0}, {1}, {2:F2}f);",
        _start, _end, _breakPositionRatio);

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetAxis = currentTarget as Axis ?? _axis;
        return new AddAxisBreakCommand(targetAxis, _start, _end, _breakPositionRatio);
    }
}

public sealed class RemoveAxisBreakCommand : IRepeatableCommand
{
    private readonly Axis _axis;
    private readonly IScale _previousScale;
    private readonly AxisBreak? _previousBreak;

    public string Description => string.Format(CultureInfo.InvariantCulture, "Remove Break from {0} Axis", _axis.Position);

    public RemoveAxisBreakCommand(Axis axis)
    {
        _axis = axis ?? throw new ArgumentNullException(nameof(axis));
        _previousScale = axis.Scale;
        _previousBreak = axis.Break;
    }

    public void Do()
    {
        _axis.RemoveBreak();
    }

    public void Undo()
    {
        _axis.Scale = _previousScale;
        _axis.Break = _previousBreak;
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => "axis.RemoveBreak();";

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetAxis = currentTarget as Axis ?? _axis;
        return new RemoveAxisBreakCommand(targetAxis);
    }
}

public sealed class ConfigureAxisCommand : IRepeatableCommand
{
    private readonly Axis _axis;
    private readonly float _newRotation;
    private readonly float _newOffset;
    private readonly bool _newShowOppositeLine;
    private readonly bool _newShowOppositeTicks;
    private readonly Dictionary<double, string>? _newCustomLabels;

    private readonly float _prevRotation;
    private readonly float _prevOffset;
    private readonly bool _prevShowOppositeLine;
    private readonly bool _prevShowOppositeTicks;
    private readonly Dictionary<double, string>? _prevCustomLabels;

    public string Description => string.Format(CultureInfo.InvariantCulture, "Configure {0} Axis", _axis.Position);

    public ConfigureAxisCommand(
        Axis axis,
        float rotation,
        float offset,
        bool showOppositeLine,
        bool showOppositeTicks,
        Dictionary<double, string>? customLabels = null)
    {
        _axis = axis ?? throw new ArgumentNullException(nameof(axis));
        _newRotation = rotation;
        _newOffset = offset;
        _newShowOppositeLine = showOppositeLine;
        _newShowOppositeTicks = showOppositeTicks;
        _newCustomLabels = customLabels;

        _prevRotation = axis.TickLabelRotation;
        _prevOffset = axis.AxisOffset;
        _prevShowOppositeLine = axis.ShowOppositeLine;
        _prevShowOppositeTicks = axis.ShowOppositeTicks;
        _prevCustomLabels = axis.CustomTickLabels != null ? new Dictionary<double, string>(axis.CustomTickLabels) : null;
    }

    public void Do()
    {
        _axis.TickLabelRotation = _newRotation;
        _axis.AxisOffset = _newOffset;
        _axis.ShowOppositeLine = _newShowOppositeLine;
        _axis.ShowOppositeTicks = _newShowOppositeTicks;
        _axis.CustomTickLabels = _newCustomLabels;
    }

    public void Undo()
    {
        _axis.TickLabelRotation = _prevRotation;
        _axis.AxisOffset = _prevOffset;
        _axis.ShowOppositeLine = _prevShowOppositeLine;
        _axis.ShowOppositeTicks = _prevShowOppositeTicks;
        _axis.CustomTickLabels = _prevCustomLabels;
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => string.Format(
        CultureInfo.InvariantCulture,
        "axis.Configure(rotation: {0}, offset: {1}, opposite: {2});",
        _newRotation, _newOffset, _newShowOppositeLine ? "true" : "false");

    public ICommand CreateRepeatCommand(object? currentTarget)
    {
        var targetAxis = currentTarget as Axis ?? _axis;
        return new ConfigureAxisCommand(targetAxis, _newRotation, _newOffset, _newShowOppositeLine, _newShowOppositeTicks, _newCustomLabels);
    }
}
