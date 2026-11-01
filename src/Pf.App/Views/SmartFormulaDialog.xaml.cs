using System.Windows;
using System.Windows.Controls;
using Pf.Api;
using Pf.Data;
using Pf.Expr;

namespace Pf.App.Views;

/// <summary>Example-driven, editable text extraction through the public API.</summary>
public partial class SmartFormulaDialog : Window
{
    private readonly PlotforgeSession _session;
    private readonly Worksheet _sheet;
    private bool _ready;

    /// <summary>Creates the Smart Formula editor for the selected worksheet.</summary>
    public SmartFormulaDialog(PlotforgeSession session, Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(session); ArgumentNullException.ThrowIfNull(sheet);
        InitializeComponent(); _session = session; _sheet = sheet;
        var columns = sheet.Columns.OfType<TextColumn>().ToArray();
        SourcePicker.ItemsSource = columns; TargetPicker.ItemsSource = columns;
        SourcePicker.SelectedIndex = 0; TargetPicker.SelectedIndex = columns.Length > 1 ? 1 : -1;
        _ready = true; UpdateExamples(); UpdatePreview();
    }

    private void OnSourceChanged(object sender, SelectionChangedEventArgs e) { if (_ready) { UpdateExamples(); UpdatePreview(); } }
    private void OnRuleChanged(object sender, TextChangedEventArgs e) { if (_ready) UpdatePreview(); }
    private void UpdateExamples()
    {
        if (SourcePicker.SelectedItem is not TextColumn source) return;
        SourceExample1.Text = "Row 1: " + source[0]; SourceExample2.Text = "Row 2: " + source[1];
    }
    private void UpdatePreview()
    {
        if (SourcePicker.SelectedItem is not TextColumn source) { PreviewBox.Text = "This tool needs a source and a destination text column."; return; }
        try
        {
            var rule = SmartTextRule.Parse(RuleBox.Text);
            PreviewBox.Text = string.Join(Environment.NewLine, Enumerable.Range(0, Math.Min(5, source.RowCount)).Select(i => rule.Apply(source[i])));
        }
        catch (Exception error) when (error is ExpressionParseException or ExpressionEvaluationException or InvalidOperationException)
        { PreviewBox.Text = error.Message; }
    }
    private void OnInfer(object sender, RoutedEventArgs e)
    {
        if (SourcePicker.SelectedItem is not TextColumn source || source.RowCount < 2) { PreviewBox.Text = "Select a text column with at least two rows."; return; }
        try { RuleBox.Text = SmartTextRule.Infer([new(source[0], Example1.Text), new(source[1], Example2.Text)]).ToExpression(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException) { PreviewBox.Text = error.Message; }
    }
    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (SourcePicker.SelectedItem is not TextColumn source || TargetPicker.SelectedItem is not TextColumn target)
        { PreviewBox.Text = "Select both source and destination text columns."; return; }
        try { _session.SetSmartFormula(_sheet, source, target, RuleBox.Text); DialogResult = true; }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or ExpressionParseException or ExpressionEvaluationException)
        { PreviewBox.Text = error.Message; }
    }
}
