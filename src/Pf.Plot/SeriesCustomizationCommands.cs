using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Core;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public class ConfigureErrorBarsCommand : IRepeatableCommand
{
    private readonly PlotSeriesBase _series;
    private readonly ErrorBarConfig _newConfig;
    private readonly ErrorBarConfig _oldConfig;

    public string Description => $"Configure error bars on {_series.Name}";

    public ConfigureErrorBarsCommand(PlotSeriesBase series, ErrorBarConfig newConfig)
    {
        _series = series ?? throw new ArgumentNullException(nameof(series));
        ArgumentNullException.ThrowIfNull(newConfig);

        _newConfig = new ErrorBarConfig
        {
            Direction = newConfig.Direction,
            Type = newConfig.Type,
            UpperYErrorColumn = newConfig.UpperYErrorColumn,
            LowerYErrorColumn = newConfig.LowerYErrorColumn,
            UpperXErrorColumn = newConfig.UpperXErrorColumn,
            LowerXErrorColumn = newConfig.LowerXErrorColumn,
            Value = newConfig.Value,
            IsSymmetric = newConfig.IsSymmetric,
            Color = newConfig.Color,
            StrokeWidth = newConfig.StrokeWidth,
            CapSize = newConfig.CapSize,
            ShowCaps = newConfig.ShowCaps
        };

        _oldConfig = new ErrorBarConfig
        {
            Direction = series.ErrorBars.Direction,
            Type = series.ErrorBars.Type,
            UpperYErrorColumn = series.ErrorBars.UpperYErrorColumn,
            LowerYErrorColumn = series.ErrorBars.LowerYErrorColumn,
            UpperXErrorColumn = series.ErrorBars.UpperXErrorColumn,
            LowerXErrorColumn = series.ErrorBars.LowerXErrorColumn,
            Value = series.ErrorBars.Value,
            IsSymmetric = series.ErrorBars.IsSymmetric,
            Color = series.ErrorBars.Color,
            StrokeWidth = series.ErrorBars.StrokeWidth,
            CapSize = series.ErrorBars.CapSize,
            ShowCaps = series.ErrorBars.ShowCaps
        };
    }

    public void Do() => Apply(_newConfig);
    public void Undo() => Apply(_oldConfig);
    public void Redo() => Apply(_newConfig);

    private void Apply(ErrorBarConfig src)
    {
        _series.ErrorBars.Direction = src.Direction;
        _series.ErrorBars.Type = src.Type;
        _series.ErrorBars.UpperYErrorColumn = src.UpperYErrorColumn;
        _series.ErrorBars.LowerYErrorColumn = src.LowerYErrorColumn;
        _series.ErrorBars.UpperXErrorColumn = src.UpperXErrorColumn;
        _series.ErrorBars.LowerXErrorColumn = src.LowerXErrorColumn;
        _series.ErrorBars.Value = src.Value;
        _series.ErrorBars.IsSymmetric = src.IsSymmetric;
        _series.ErrorBars.Color = src.Color;
        _series.ErrorBars.StrokeWidth = src.StrokeWidth;
        _series.ErrorBars.CapSize = src.CapSize;
        _series.ErrorBars.ShowCaps = src.ShowCaps;
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is PlotSeriesBase targetSeries)
        {
            return new ConfigureErrorBarsCommand(targetSeries, _newConfig);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.errorbars(series='{0}', direction='{1}', type='{2}', val={3:G}, sym={4})",
            _series.Name,
            _newConfig.Direction,
            _newConfig.Type,
            _newConfig.Value,
            _newConfig.IsSymmetric ? "true" : "false");
    }
}

public class ConfigureAreaFillCommand : IRepeatableCommand
{
    private readonly LineSeries _series;
    private readonly AreaFillConfig _newConfig;
    private readonly AreaFillConfig _oldConfig;

    public string Description => $"Configure area fill on {_series.Name}";

    public ConfigureAreaFillCommand(LineSeries series, AreaFillConfig newConfig)
    {
        _series = series ?? throw new ArgumentNullException(nameof(series));
        ArgumentNullException.ThrowIfNull(newConfig);

        _newConfig = new AreaFillConfig
        {
            Mode = newConfig.Mode,
            BaselineValue = newConfig.BaselineValue,
            BetweenWithSeries = newConfig.BetweenWithSeries,
            FillColor = newConfig.FillColor
        };

        _oldConfig = new AreaFillConfig
        {
            Mode = series.AreaFill.Mode,
            BaselineValue = series.AreaFill.BaselineValue,
            BetweenWithSeries = series.AreaFill.BetweenWithSeries,
            FillColor = series.AreaFill.FillColor
        };
    }

    public void Do() => Apply(_newConfig);
    public void Undo() => Apply(_oldConfig);
    public void Redo() => Apply(_newConfig);

    private void Apply(AreaFillConfig src)
    {
        _series.AreaFill.Mode = src.Mode;
        _series.AreaFill.BaselineValue = src.BaselineValue;
        _series.AreaFill.BetweenWithSeries = src.BetweenWithSeries;
        _series.AreaFill.FillColor = src.FillColor;
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is LineSeries targetSeries)
        {
            return new ConfigureAreaFillCommand(targetSeries, _newConfig);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.fill(series='{0}', mode='{1}', base={2:G})",
            _series.Name,
            _newConfig.Mode,
            _newConfig.BaselineValue);
    }
}

public class ConfigureColormapCommand : IRepeatableCommand
{
    private readonly ScatterSeries _series;
    private readonly Colormap? _newColormap;
    private readonly IColumn? _newColorColumn;
    private readonly Colormap? _oldColormap;
    private readonly IColumn? _oldColorColumn;

    public string Description => $"Configure colormap on {_series.Name}";

    public ConfigureColormapCommand(ScatterSeries series, Colormap? colormap, IColumn? colorColumn)
    {
        _series = series ?? throw new ArgumentNullException(nameof(series));
        _newColormap = colormap;
        _newColorColumn = colorColumn;

        _oldColormap = series.Colormap;
        _oldColorColumn = series.ColorColumn;
    }

    public void Do()
    {
        _series.Colormap = _newColormap;
        _series.ColorColumn = _newColorColumn;
    }

    public void Undo()
    {
        _series.Colormap = _oldColormap;
        _series.ColorColumn = _oldColorColumn;
    }

    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is ScatterSeries targetSeries)
        {
            return new ConfigureColormapCommand(targetSeries, _newColormap, _newColorColumn);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.colormap(series='{0}', map='{1}', col='{2}')",
            _series.Name,
            _newColormap?.Name ?? "none",
            _newColorColumn?.Name ?? "");
    }
}

public class ConfigureCategoricalMappingCommand : IRepeatableCommand
{
    private readonly ScatterSeries _series;
    private readonly CategoricalMapping? _newMapping;
    private readonly CategoricalMapping? _oldMapping;

    public string Description => $"Configure category mapping on {_series.Name}";

    public ConfigureCategoricalMappingCommand(ScatterSeries series, CategoricalMapping? mapping)
    {
        _series = series ?? throw new ArgumentNullException(nameof(series));
        _newMapping = mapping;
        _oldMapping = series.CategoricalMapping;
    }

    public void Do() => _series.CategoricalMapping = _newMapping;
    public void Undo() => _series.CategoricalMapping = _oldMapping;
    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is ScatterSeries targetSeries)
        {
            return new ConfigureCategoricalMappingCommand(targetSeries, _newMapping);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.category_mapping(series='{0}', col='{1}')",
            _series.Name,
            _newMapping?.CategoryColumn?.Name ?? "");
    }
}
