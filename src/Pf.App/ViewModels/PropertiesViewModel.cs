using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using WpfCommand = System.Windows.Input.ICommand;

namespace Pf.App.ViewModels;

public class PropertyItemViewModel : INotifyPropertyChanged
{
    private string _value;
    private readonly Action<string>? _onValueChanged;

    public string Category { get; }
    public string Name { get; }
    public string DisplayName { get; }
    public Type PropertyType { get; }
    public bool IsReadOnly { get; }

    public string Value
    {
        get => _value;
        set
        {
            if (_value == value) return;
            if (!IsReadOnly)
            {
                try
                {
                    _onValueChanged?.Invoke(value);
                    _value = value;
                }
                catch (Exception error) when (error is ArgumentException or FormatException or OverflowException or InvalidOperationException or TargetInvocationException)
                {
                    // The owning inspector supplies a visible message; retain the last accepted value.
                }
            }
            OnPropertyChanged();
        }
    }

    public PropertyItemViewModel(
        string category,
        string name,
        string displayName,
        string value,
        Type propertyType,
        bool isReadOnly = false,
        Action<string>? onValueChanged = null)
    {
        Category = category;
        Name = name;
        DisplayName = displayName;
        _value = value;
        PropertyType = propertyType;
        IsReadOnly = isReadOnly;
        _onValueChanged = onValueChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class PropertiesViewModel : INotifyPropertyChanged
{
    private CommandManager? _commands;
    private FormatPainter? _formatPainter;
    private object? _currentTarget;
    private string _targetObjectName = "None";
    private string _searchFilter = string.Empty;

    public string TargetObjectName
    {
        get => _targetObjectName;
        set
        {
            if (_targetObjectName != value)
            {
                _targetObjectName = value;
                OnPropertyChanged();
            }
        }
    }

    public string SearchFilter
    {
        get => _searchFilter;
        set
        {
            if (_searchFilter != value)
            {
                _searchFilter = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }
    }

    private string _validationMessage = string.Empty;
    /// <summary>Actionable feedback for the most recent rejected property edit.</summary>
    public string ValidationMessage
    {
        get => _validationMessage;
        private set { _validationMessage = value; OnPropertyChanged(); }
    }

    public object? CurrentTarget => _currentTarget;

    /// <summary>Whether the inspector has an object to edit.</summary>
    public bool HasSelection => _currentTarget != null;

    public ObservableCollection<PropertyItemViewModel> AllProperties { get; } = [];
    public ObservableCollection<PropertyItemViewModel> Properties { get; } = [];

    public WpfCommand CopyFormatCommand { get; }
    public WpfCommand PasteFormatCommand { get; }

    public PropertiesViewModel()
    {
        CopyFormatCommand = new RelayCommand(CopyFormat, () => _currentTarget != null);
        PasteFormatCommand = new RelayCommand(PasteFormat, () => _currentTarget != null && _formatPainter != null && _formatPainter.CanApplyTo(_currentTarget));
    }

    private Action<object, string, object?>? _setProperty;

    public void SetContext(CommandManager commands, FormatPainter formatPainter, Action<object, string, object?>? setProperty = null)
    {
        _commands = commands;
        _formatPainter = formatPainter;
        _setProperty = setProperty;
    }

    public void CopyFormat()
    {
        if (_currentTarget != null && _formatPainter != null)
        {
            _formatPainter.CopyFormat(_currentTarget);
        }
    }

    public void PasteFormat()
    {
        if (_currentTarget != null && _formatPainter != null && _formatPainter.CanApplyTo(_currentTarget) && _commands != null)
        {
            var cmd = _formatPainter.CreateApplyCommand(_currentTarget);
            _commands.Execute(cmd);
            InspectObject(_currentTarget); // refresh inspector values
        }
    }

    public void InspectObject(object? obj)
    {
        ValidationMessage = string.Empty;
        _currentTarget = obj;
        OnPropertyChanged(nameof(CurrentTarget));
        OnPropertyChanged(nameof(HasSelection));
        AllProperties.Clear();

        if (obj == null)
        {
            TargetObjectName = "None";
            ApplyFilter();
            return;
        }

        string typeName = obj.GetType().Name;
        string objName = obj is ProjectObject po ? po.Name : typeName;
        TargetObjectName = $"{typeName}: {objName}";

        if (obj is GraphModel graph)
        {
            AddGraphProperties(graph);
        }
        else if (obj is Axis axis)
        {
            AddAxisProperties(axis);
        }
        else if (obj is IPlotSeries series)
        {
            AddSeriesProperties(series);
        }
        else if (obj is Legend legend)
        {
            AddLegendProperties(legend);
        }
        else if (obj is ColumnBase col)
        {
            AddColumnProperties(col);
        }
        else if (obj is Worksheet sheet)
        {
            AddWorksheetProperties(sheet);
        }
        else if (obj is Workbook wb)
        {
            AddWorkbookProperties(wb);
        }
        else if (obj is ProjectObject generalPo)
        {
            AddGeneralProperties(generalPo);
        }

        ApplyFilter();
    }

    private void AddGraphProperties(GraphModel graph)
    {
        AddProperty("Title", nameof(GraphModel.Title), "Graph Title", graph.Title, typeof(string), graph);
        AddProperty("Title", nameof(GraphModel.TitleFontSize), "Font Size", graph.TitleFontSize.ToString(CultureInfo.InvariantCulture), typeof(float), graph);
        AddProperty("Title", nameof(GraphModel.TitleFontFamily), "Font Family", graph.TitleFontFamily, typeof(string), graph);
        AddProperty("Title", nameof(GraphModel.TitleColor), "Title Color", FormatColor(graph.TitleColor), typeof(SKColor), graph);
        AddProperty("Title", nameof(GraphModel.AutoAxisTitles), "Auto Axis Titles", graph.AutoAxisTitles.ToString(), typeof(bool), graph);

        AddProperty("Canvas", nameof(GraphModel.BackgroundColor), "Background Color", FormatColor(graph.BackgroundColor), typeof(SKColor), graph);
        AddProperty("Canvas", nameof(GraphModel.PlotAreaColor), "Plot Area Color", graph.PlotAreaColor.HasValue ? FormatColor(graph.PlotAreaColor.Value) : "#FFFFFF", typeof(SKColor), graph);
        AddProperty("Canvas", nameof(GraphModel.PlotBorderColor), "Border Color", graph.PlotBorderColor.HasValue ? FormatColor(graph.PlotBorderColor.Value) : "#000000", typeof(SKColor), graph);
        AddProperty("Canvas", nameof(GraphModel.PlotBorderWidth), "Border Width", graph.PlotBorderWidth.ToString(CultureInfo.InvariantCulture), typeof(float), graph);
        AddProperty("Canvas", nameof(GraphModel.DefaultPaddingPercent), "Padding %", (graph.DefaultPaddingPercent * 100.0).ToString(CultureInfo.InvariantCulture), typeof(double), graph);

        AddProperty("Legend", "LegendVisible", "Legend Visible", graph.Legend.IsVisible.ToString(), typeof(bool), graph.Legend, nameof(Legend.IsVisible));
        AddProperty("Legend", "LegendPlacement", "Legend Placement", graph.Legend.Placement.ToString(), typeof(LegendPlacement), graph.Legend, nameof(Legend.Placement));
    }

    private void AddAxisProperties(Axis axis)
    {
        AddProperty("Axis", nameof(Axis.Title), "Axis Title", axis.Title, typeof(string), axis);
        AddProperty("Axis", nameof(Axis.TitleFontSize), "Title Font Size", axis.TitleFontSize.ToString(CultureInfo.InvariantCulture), typeof(float), axis);
        AddProperty("Axis", nameof(Axis.TitleFontFamily), "Title Font Family", axis.TitleFontFamily, typeof(string), axis);
        AddProperty("Axis", nameof(Axis.TitleColor), "Title Color", FormatColor(axis.TitleColor), typeof(SKColor), axis);

        AddProperty("Range", nameof(IScale.Min), "Minimum", axis.Scale.Min.ToString(CultureInfo.InvariantCulture), typeof(double), axis.Scale);
        AddProperty("Range", nameof(IScale.Max), "Maximum", axis.Scale.Max.ToString(CultureInfo.InvariantCulture), typeof(double), axis.Scale);
        AddProperty("Range", nameof(IScale.IsInverted), "Reverse Axis", axis.Scale.IsInverted.ToString(), typeof(bool), axis.Scale);

        AddProperty("Line", nameof(Axis.ShowLine), "Show Line", axis.ShowLine.ToString(), typeof(bool), axis);
        AddProperty("Line", nameof(Axis.LineColor), "Line Color", FormatColor(axis.LineColor), typeof(SKColor), axis);
        AddProperty("Line", nameof(Axis.LineWidth), "Line Width", axis.LineWidth.ToString(CultureInfo.InvariantCulture), typeof(float), axis);

        AddProperty("Ticks", nameof(Axis.TickDirection), "Tick Direction", axis.TickDirection.ToString(), typeof(TickDirection), axis);
        AddProperty("Ticks", nameof(Axis.MajorTickLength), "Major Tick Length", axis.MajorTickLength.ToString(CultureInfo.InvariantCulture), typeof(float), axis);
        AddProperty("Ticks", nameof(Axis.MinorTickLength), "Minor Tick Length", axis.MinorTickLength.ToString(CultureInfo.InvariantCulture), typeof(float), axis);
        AddProperty("Ticks", nameof(Axis.ShowTickLabels), "Show Tick Labels", axis.ShowTickLabels.ToString(), typeof(bool), axis);
        AddProperty("Ticks", nameof(Axis.TickLabelFontSize), "Label Font Size", axis.TickLabelFontSize.ToString(CultureInfo.InvariantCulture), typeof(float), axis);
        AddProperty("Ticks", nameof(Axis.TickLabelColor), "Label Color", FormatColor(axis.TickLabelColor), typeof(SKColor), axis);

        AddProperty("Grid", nameof(Axis.ShowMajorGrid), "Show Major Grid", axis.ShowMajorGrid.ToString(), typeof(bool), axis);
        AddProperty("Grid", nameof(Axis.ShowMinorGrid), "Show Minor Grid", axis.ShowMinorGrid.ToString(), typeof(bool), axis);
        AddProperty("Grid", nameof(Axis.MajorGridColor), "Major Grid Color", FormatColor(axis.MajorGridColor), typeof(SKColor), axis);
        AddProperty("Grid", nameof(Axis.MinorGridColor), "Minor Grid Color", FormatColor(axis.MinorGridColor), typeof(SKColor), axis);
    }

    private void AddSeriesProperties(IPlotSeries series)
    {
        AddProperty("Series", nameof(IPlotSeries.Name), "Series Name", series.Name, typeof(string), series);
        AddProperty("Series", nameof(IPlotSeries.IsVisible), "Is Visible", series.IsVisible.ToString(), typeof(bool), series);

        if (series is LineSeries line)
        {
            AddProperty("Line", nameof(LineSeries.Color), "Line Color", FormatColor(line.Color), typeof(SKColor), line);
            AddProperty("Line", nameof(LineSeries.StrokeWidth), "Line Width", line.StrokeWidth.ToString(CultureInfo.InvariantCulture), typeof(float), line);
        }
        else if (series is ScatterSeries scatter)
        {
            AddProperty("Symbol", nameof(ScatterSeries.FillColor), "Symbol Fill", FormatColor(scatter.FillColor), typeof(SKColor), scatter);
            AddProperty("Symbol", nameof(ScatterSeries.StrokeColor), "Symbol Stroke", FormatColor(scatter.StrokeColor), typeof(SKColor), scatter);
            AddProperty("Symbol", nameof(ScatterSeries.Size), "Symbol Size", scatter.Size.ToString(CultureInfo.InvariantCulture), typeof(float), scatter);
            AddProperty("Symbol", nameof(ScatterSeries.Shape), "Symbol Shape", scatter.Shape.ToString(), typeof(MarkerShape), scatter);
        }
        else if (series is LineAndSymbolSeries ls)
        {
            AddProperty("Line", nameof(LineAndSymbolSeries.LineColor), "Line Color", FormatColor(ls.LineColor), typeof(SKColor), ls);
            AddProperty("Line", nameof(LineAndSymbolSeries.LineWidth), "Line Width", ls.LineWidth.ToString(CultureInfo.InvariantCulture), typeof(float), ls);
            AddProperty("Symbol", nameof(LineAndSymbolSeries.SymbolFillColor), "Symbol Fill", FormatColor(ls.SymbolFillColor), typeof(SKColor), ls);
            AddProperty("Symbol", nameof(LineAndSymbolSeries.SymbolSize), "Symbol Size", ls.SymbolSize.ToString(CultureInfo.InvariantCulture), typeof(float), ls);
            AddProperty("Symbol", nameof(LineAndSymbolSeries.SymbolShape), "Symbol Shape", ls.SymbolShape.ToString(), typeof(MarkerShape), ls);
        }
        else if (series is HistogramPlotSeries histogram)
        {
            AddProperty("Histogram", nameof(HistogramPlotSeries.BinCount), "Bin Count", histogram.BinCount.ToString(CultureInfo.InvariantCulture), typeof(int), histogram);
            AddProperty("Histogram", nameof(HistogramPlotSeries.FillColor), "Fill Color", FormatColor(histogram.FillColor), typeof(SKColor), histogram);
            AddProperty("Histogram", nameof(HistogramPlotSeries.IsCumulative), "Cumulative", histogram.IsCumulative.ToString(), typeof(bool), histogram);
        }
        else if (series is BoxPlotSeries box)
        {
            AddProperty("Box", nameof(BoxPlotSeries.BoxColor), "Box Color", FormatColor(box.BoxColor), typeof(SKColor), box);
            AddProperty("Box", nameof(BoxPlotSeries.ShowOutliers), "Show Outliers", box.ShowOutliers.ToString(), typeof(bool), box);
        }
        else if (series is ViolinPlotSeries violin)
        {
            AddProperty("Violin", nameof(ViolinPlotSeries.BodyColor), "Fill Color", FormatColor(violin.BodyColor), typeof(SKColor), violin);
            AddProperty("Violin", nameof(ViolinPlotSeries.OutlineColor), "Outline Color", FormatColor(violin.OutlineColor), typeof(SKColor), violin);
        }
        else if (series is BarSeries bar)
        {
            AddProperty("Bar", nameof(BarSeries.FillColor), "Bar Color", FormatColor(bar.FillColor), typeof(SKColor), bar);
            AddProperty("Bar", nameof(BarSeries.BarWidthRatio), "Width Ratio", bar.BarWidthRatio.ToString(CultureInfo.InvariantCulture), typeof(float), bar);
            AddProperty("Bar", nameof(BarSeries.IsStacked), "Is Stacked", bar.IsStacked.ToString(), typeof(bool), bar);
        }
    }

    private void AddLegendProperties(Legend legend)
    {
        AddProperty("Legend", nameof(Legend.IsVisible), "Is Visible", legend.IsVisible.ToString(), typeof(bool), legend);
        AddProperty("Legend", nameof(Legend.Placement), "Placement", legend.Placement.ToString(), typeof(LegendPlacement), legend);
        AddProperty("Legend", nameof(Legend.FontSize), "Font Size", legend.FontSize.ToString(CultureInfo.InvariantCulture), typeof(float), legend);
        AddProperty("Legend", nameof(Legend.TextColor), "Text Color", FormatColor(legend.TextColor), typeof(SKColor), legend);
        AddProperty("Legend", nameof(Legend.BackgroundColor), "Background Color", FormatColor(legend.BackgroundColor), typeof(SKColor), legend);
        AddProperty("Legend", nameof(Legend.BorderColor), "Border Color", FormatColor(legend.BorderColor), typeof(SKColor), legend);
        AddProperty("Legend", nameof(Legend.BorderWidth), "Border Width", legend.BorderWidth.ToString(CultureInfo.InvariantCulture), typeof(float), legend);
    }

    private void AddColumnProperties(ColumnBase col)
    {
        AddProperty("Column", "Name", "Short Name", col.Name, typeof(string), col, nameof(ColumnBase.Name));
        AddProperty("Column", "Long Name", "Long Name", col.LongName, typeof(string), col, nameof(ColumnBase.LongName));
        AddProperty("Column", "Units", "Units", col.Units, typeof(string), col, nameof(ColumnBase.Units));
        AddProperty("Column", "Comments", "Comments", col.Comments, typeof(string), col, nameof(ColumnBase.Comments));
        AddProperty("Column", "Designation", "Designation", col.Designation.ToString(), typeof(ColumnDesignation), col, nameof(ColumnBase.Designation));
        AllProperties.Add(new PropertyItemViewModel("Column", "Data Type", "Data Type", col.DataType.ToString(), typeof(ColumnDataType), isReadOnly: true));
        AllProperties.Add(new PropertyItemViewModel("Column", "Row Count", "Row Count", col.RowCount.ToString(CultureInfo.InvariantCulture), typeof(int), isReadOnly: true));
    }

    private void AddWorksheetProperties(Worksheet sheet)
    {
        AddProperty("Worksheet", "Name", "Sheet Name", sheet.Name, typeof(string), sheet, nameof(Worksheet.Name));
        AddProperty("Worksheet", "Comments", "Comments", sheet.Comments, typeof(string), sheet, nameof(Worksheet.Comments));
        AllProperties.Add(new PropertyItemViewModel("Worksheet", "Columns", "Columns", sheet.ColumnCount.ToString(CultureInfo.InvariantCulture), typeof(int), isReadOnly: true));
        AllProperties.Add(new PropertyItemViewModel("Worksheet", "Rows", "Rows", sheet.RowCount.ToString(CultureInfo.InvariantCulture), typeof(int), isReadOnly: true));
    }

    private void AddWorkbookProperties(Workbook wb)
    {
        AddProperty("Workbook", "Name", "Workbook Name", wb.Name, typeof(string), wb, nameof(Workbook.Name));
        AddProperty("Workbook", "Comments", "Comments", wb.Comments, typeof(string), wb, nameof(Workbook.Comments));
        AllProperties.Add(new PropertyItemViewModel("Workbook", "Sheets", "Sheets", wb.Sheets.Count.ToString(CultureInfo.InvariantCulture), typeof(int), isReadOnly: true));
    }

    private void AddGeneralProperties(ProjectObject po)
    {
        AddProperty("Identity", nameof(ProjectObject.Name), "Name", po.Name, typeof(string), po);
        AddProperty("Identity", nameof(ProjectObject.Comments), "Comments", po.Comments, typeof(string), po);
        AllProperties.Add(new PropertyItemViewModel("Identity", "Id", "Id", po.Id.ToString(), typeof(Guid), isReadOnly: true));
    }

    private void AddProperty(string category, string name, string displayName, string value, Type propType, object target, string? actualPropName = null)
    {
        string propToSet = actualPropName ?? name;
        AllProperties.Add(new PropertyItemViewModel(category, name, displayName, value, propType, isReadOnly: false, newValue =>
        {
            try
            {
                if (_commands == null) throw new InvalidOperationException("Editing is unavailable without a command context.");
                if (_setProperty != null) _setProperty(target, propToSet, newValue);
                else _commands.Execute(new SetObjectPropertyCommand(target, propToSet, newValue));
                ValidationMessage = string.Empty;
            }
            catch (Exception error) when (error is ArgumentException or FormatException or OverflowException or InvalidOperationException or TargetInvocationException)
            {
                ValidationMessage = $"{displayName}: enter a valid {propType.Name} value. The previous value was kept.";
                throw;
            }
        }));
    }

    private void ApplyFilter()
    {
        Properties.Clear();
        string filter = _searchFilter.Trim();
        foreach (var prop in AllProperties)
        {
            if (string.IsNullOrEmpty(filter) ||
                prop.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                prop.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                prop.Category.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                Properties.Add(prop);
            }
        }
    }

    private static string FormatColor(SKColor col) => $"#{col.Red:X2}{col.Green:X2}{col.Blue:X2}";

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
