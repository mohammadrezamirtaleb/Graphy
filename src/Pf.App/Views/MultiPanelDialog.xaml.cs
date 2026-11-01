using System;
using System.Globalization;
using System.Windows;
using Pf.Core;
using Pf.Plot;

namespace Pf.App.Views;

public partial class MultiPanelDialog : Window
{
    private readonly GraphModel _graph;
    private readonly CommandManager? _commandManager;

    public MultiPanelDialog(GraphModel graph, CommandManager? commandManager = null)
    {
        InitializeComponent();
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _commandManager = commandManager;

        if (_graph.Layers.Count > 1)
        {
            TxtRows.Text = _graph.Layers.Count.ToString(CultureInfo.InvariantCulture);
            TxtCols.Text = "1";
        }
    }

    private MultiPanelGridConfig BuildConfig()
    {
        int rows = int.TryParse(TxtRows.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) && r > 0 ? r : 1;
        int cols = int.TryParse(TxtCols.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c) && c > 0 ? c : 1;

        float hGap = float.TryParse(TxtHGap.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float hg) ? Math.Max(0f, hg / 100f) : 0.06f;
        float vGap = float.TryParse(TxtVGap.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float vg) ? Math.Max(0f, vg / 100f) : 0.06f;

        bool sharedX = ChkSharedX.IsChecked == true;

        var lettering = CmbLettering.SelectedIndex switch
        {
            0 => PanelLetteringFormat.None,
            1 => PanelLetteringFormat.LowerParens,
            2 => PanelLetteringFormat.UpperParens,
            3 => PanelLetteringFormat.UpperBold,
            4 => PanelLetteringFormat.LowerBold,
            _ => PanelLetteringFormat.LowerParens
        };

        var placement = CmbPlacement.SelectedIndex switch
        {
            0 => PanelLabelPlacement.InsideTopLeft,
            1 => PanelLabelPlacement.OutsideTopLeft,
            2 => PanelLabelPlacement.InsideTopRight,
            _ => PanelLabelPlacement.InsideTopLeft
        };

        return new MultiPanelGridConfig
        {
            Rows = rows,
            Columns = sharedX ? 1 : cols,
            HorizontalGap = hGap,
            VerticalGap = vGap,
            StackedSharedX = sharedX,
            LetteringFormat = lettering,
            LabelPlacement = placement
        };
    }

    private void ApplyLayout()
    {
        var config = BuildConfig();
        if (_commandManager != null)
        {
            var cmd = new ArrangeMultiPanelCommand(_graph, config);
            _commandManager.Execute(cmd);
        }
        else
        {
            MultiPanelLayout.ApplyGridLayout(_graph, config);
        }
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        ApplyLayout();
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        ApplyLayout();
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
