using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Pf.Core;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;

namespace Pf.App.Views;

public partial class ElementPropertiesDialog : Window
{
    private readonly GraphModel _graph;
    private readonly CommandManager? _commands;
    private readonly FormatPainter? _formatPainter;
    private IPlotSeries? _selectedSeries;

    public ElementPropertiesDialog(GraphModel graph, CommandManager? commands = null, FormatPainter? formatPainter = null)
    {
        InitializeComponent();
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _commands = commands;
        _formatPainter = formatPainter;

        TickDirectionComboBox.ItemsSource = Enum.GetValues<TickDirection>();
        LegendPlacementComboBox.ItemsSource = Enum.GetValues<LegendPlacement>();

        LoadFromGraph();
    }

    private void LoadFromGraph()
    {
        // 1. Graph / Canvas
        TitleTextBox.Text = _graph.Title;
        TitleFontSizeTextBox.Text = _graph.TitleFontSize.ToString(CultureInfo.InvariantCulture);
        TitleColorTextBox.Text = FormatColor(_graph.TitleColor);
        BackgroundColorTextBox.Text = FormatColor(_graph.BackgroundColor);
        BorderWidthTextBox.Text = _graph.PlotBorderWidth.ToString(CultureInfo.InvariantCulture);
        AutoAxisTitlesCheckBox.IsChecked = _graph.AutoAxisTitles;

        // 2. Axes
        BottomAxisTitleTextBox.Text = _graph.BottomAxis.Title;
        LeftAxisTitleTextBox.Text = _graph.LeftAxis.Title;
        ShowMajorGridCheckBox.IsChecked = _graph.BottomAxis.ShowMajorGrid || _graph.LeftAxis.ShowMajorGrid;
        ShowMinorGridCheckBox.IsChecked = _graph.BottomAxis.ShowMinorGrid || _graph.LeftAxis.ShowMinorGrid;
        TickDirectionComboBox.SelectedItem = _graph.BottomAxis.TickDirection;

        // 3. Series
        SeriesComboBox.ItemsSource = _graph.Series;
        SeriesComboBox.DisplayMemberPath = nameof(IPlotSeries.Name);
        if (_graph.Series.Count > 0)
        {
            SeriesComboBox.SelectedIndex = 0;
        }

        // 4. Legend
        LegendVisibleCheckBox.IsChecked = _graph.Legend.IsVisible;
        LegendPlacementComboBox.SelectedItem = _graph.Legend.Placement;
        LegendFontSizeTextBox.Text = _graph.Legend.FontSize.ToString(CultureInfo.InvariantCulture);
    }

    private void OnSeriesSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedSeries = SeriesComboBox.SelectedItem as IPlotSeries;
        if (_selectedSeries == null) return;

        if (_selectedSeries is LineSeries line)
        {
            SeriesColorTextBox.Text = FormatColor(line.Color);
            SeriesStrokeWidthTextBox.Text = line.StrokeWidth.ToString(CultureInfo.InvariantCulture);
            SymbolSizeTextBox.Text = "0";
        }
        else if (_selectedSeries is ScatterSeries scatter)
        {
            SeriesColorTextBox.Text = FormatColor(scatter.FillColor);
            SeriesStrokeWidthTextBox.Text = "1";
            SymbolSizeTextBox.Text = scatter.Size.ToString(CultureInfo.InvariantCulture);
        }
        else if (_selectedSeries is LineAndSymbolSeries ls)
        {
            SeriesColorTextBox.Text = FormatColor(ls.LineColor);
            SeriesStrokeWidthTextBox.Text = ls.LineWidth.ToString(CultureInfo.InvariantCulture);
            SymbolSizeTextBox.Text = ls.SymbolSize.ToString(CultureInfo.InvariantCulture);
        }
        else if (_selectedSeries is BarSeries bar)
        {
            SeriesColorTextBox.Text = FormatColor(bar.FillColor);
            SeriesStrokeWidthTextBox.Text = bar.BarWidthRatio.ToString(CultureInfo.InvariantCulture);
            SymbolSizeTextBox.Text = "0";
        }
    }

    private void OnApply_Click(object sender, RoutedEventArgs e)
    {
        ApplyChanges();
    }

    private void OnOk_Click(object sender, RoutedEventArgs e)
    {
        ApplyChanges();
        DialogResult = true;
        Close();
    }

    private void OnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void ApplyChanges()
    {
        // Title & Graph
        SetProperty(_graph, nameof(GraphModel.Title), TitleTextBox.Text);
        if (float.TryParse(TitleFontSizeTextBox.Text, CultureInfo.InvariantCulture, out float tSize))
        {
            SetProperty(_graph, nameof(GraphModel.TitleFontSize), tSize);
        }
        if (TryParseColor(TitleColorTextBox.Text, out var tColor))
        {
            SetProperty(_graph, nameof(GraphModel.TitleColor), tColor);
        }
        if (TryParseColor(BackgroundColorTextBox.Text, out var bgColor))
        {
            SetProperty(_graph, nameof(GraphModel.BackgroundColor), bgColor);
        }
        if (float.TryParse(BorderWidthTextBox.Text, CultureInfo.InvariantCulture, out float bWidth))
        {
            SetProperty(_graph, nameof(GraphModel.PlotBorderWidth), bWidth);
        }
        SetProperty(_graph, nameof(GraphModel.AutoAxisTitles), AutoAxisTitlesCheckBox.IsChecked ?? true);

        // Axes
        SetProperty(_graph.BottomAxis, nameof(Axis.Title), BottomAxisTitleTextBox.Text);
        SetProperty(_graph.LeftAxis, nameof(Axis.Title), LeftAxisTitleTextBox.Text);

        bool showMajGrid = ShowMajorGridCheckBox.IsChecked ?? false;
        bool showMinGrid = ShowMinorGridCheckBox.IsChecked ?? false;
        SetProperty(_graph.BottomAxis, nameof(Axis.ShowMajorGrid), showMajGrid);
        SetProperty(_graph.LeftAxis, nameof(Axis.ShowMajorGrid), showMajGrid);
        SetProperty(_graph.BottomAxis, nameof(Axis.ShowMinorGrid), showMinGrid);
        SetProperty(_graph.LeftAxis, nameof(Axis.ShowMinorGrid), showMinGrid);

        if (TickDirectionComboBox.SelectedItem is TickDirection td)
        {
            SetProperty(_graph.BottomAxis, nameof(Axis.TickDirection), td);
            SetProperty(_graph.LeftAxis, nameof(Axis.TickDirection), td);
        }

        // Series
        if (_selectedSeries != null)
        {
            if (TryParseColor(SeriesColorTextBox.Text, out var sColor))
            {
                if (_selectedSeries is LineSeries) SetProperty(_selectedSeries, nameof(LineSeries.Color), sColor);
                else if (_selectedSeries is ScatterSeries) SetProperty(_selectedSeries, nameof(ScatterSeries.FillColor), sColor);
                else if (_selectedSeries is LineAndSymbolSeries) SetProperty(_selectedSeries, nameof(LineAndSymbolSeries.LineColor), sColor);
                else if (_selectedSeries is BarSeries) SetProperty(_selectedSeries, nameof(BarSeries.FillColor), sColor);
            }

            if (float.TryParse(SeriesStrokeWidthTextBox.Text, CultureInfo.InvariantCulture, out float sw))
            {
                if (_selectedSeries is LineSeries) SetProperty(_selectedSeries, nameof(LineSeries.StrokeWidth), sw);
                else if (_selectedSeries is LineAndSymbolSeries) SetProperty(_selectedSeries, nameof(LineAndSymbolSeries.LineWidth), sw);
            }

            if (float.TryParse(SymbolSizeTextBox.Text, CultureInfo.InvariantCulture, out float ss))
            {
                if (_selectedSeries is ScatterSeries) SetProperty(_selectedSeries, nameof(ScatterSeries.Size), ss);
                else if (_selectedSeries is LineAndSymbolSeries) SetProperty(_selectedSeries, nameof(LineAndSymbolSeries.SymbolSize), ss);
            }
        }

        // Legend
        SetProperty(_graph.Legend, nameof(Legend.IsVisible), LegendVisibleCheckBox.IsChecked ?? true);
        if (LegendPlacementComboBox.SelectedItem is LegendPlacement lp)
        {
            SetProperty(_graph.Legend, nameof(Legend.Placement), lp);
        }
        if (float.TryParse(LegendFontSizeTextBox.Text, CultureInfo.InvariantCulture, out float lSize))
        {
            SetProperty(_graph.Legend, nameof(Legend.FontSize), lSize);
        }

        _graph.Touch();
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Tolerate invalid user inputs in element dialog.")]
    private void SetProperty(object target, string propertyName, object? value)
    {
        if (_commands != null)
        {
            try
            {
                var cmd = new SetObjectPropertyCommand(target, propertyName, value);
                _commands.Execute(cmd);
            }
            catch (Exception)
            {
                // Fallback to direct set if command fails
                SetDirect(target, propertyName, value);
            }
        }
        else
        {
            SetDirect(target, propertyName, value);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Tolerate reflection or casting failures.")]
    private static void SetDirect(object target, string propertyName, object? value)
    {
        var prop = target.GetType().GetProperty(propertyName);
        if (prop != null && prop.CanWrite && value != null)
        {
            try
            {
                prop.SetValue(target, Convert.ChangeType(value, prop.PropertyType, CultureInfo.InvariantCulture));
            }
            catch (Exception)
            {
            }
        }
    }

    private void OnCopyStyle_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSeries != null)
        {
            _formatPainter?.CopyFormat(_selectedSeries);
        }
        else
        {
            _formatPainter?.CopyFormat(_graph);
        }
    }

    private void OnPasteStyle_Click(object sender, RoutedEventArgs e)
    {
        if (_formatPainter != null && _formatPainter.HasFormat)
        {
            object target = (object?)_selectedSeries ?? _graph;
            if (_formatPainter.CanApplyTo(target))
            {
                var cmd = _formatPainter.CreateApplyCommand(target);
                _commands?.Execute(cmd);
                LoadFromGraph();
            }
        }
    }

    private static string FormatColor(SKColor col) => $"#{col.Red:X2}{col.Green:X2}{col.Blue:X2}";

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles malformed color hex inputs.")]
    private static bool TryParseColor(string hex, out SKColor color)
    {
        color = SKColors.Black;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        try
        {
            color = SKColor.Parse(hex);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
