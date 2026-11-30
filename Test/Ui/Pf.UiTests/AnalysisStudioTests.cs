using System;
using System.Threading;
using System.Windows.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Pf.Api;
using Pf.Analysis;
using Pf.App.Views;
using Pf.Data;

namespace Pf.UiTests;

public sealed class AnalysisStudioTests
{
    [Theory]
    [InlineData(AnalysisOperation.Summary)]
    [InlineData(AnalysisOperation.OneSampleT)]
    [InlineData(AnalysisOperation.WelchT)]
    [InlineData(AnalysisOperation.PairedT)]
    [InlineData(AnalysisOperation.Pearson)]
    [InlineData(AnalysisOperation.Normality)]
    [InlineData(AnalysisOperation.MannWhitney)]
    [InlineData(AnalysisOperation.Wilcoxon)]
    public void StatisticalEntryPoint_SelectsRequestedOperation(AnalysisOperation operation)
    {
        RunOnSta(() =>
        {
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            session.AddNativeColumn<double>(sheet, "Y", [1, 2, 3]);
            using var dialog = new AnalysisDialog(session, sheet, operation);
            var picker = Assert.IsType<ComboBox>(dialog.FindName("OperationPicker"));
            Assert.Equal(Array.IndexOf(Enum.GetValues<AnalysisOperation>(), operation), picker.SelectedIndex);
            Assert.True(Assert.IsType<Button>(dialog.FindName("PreviewButton")).IsEnabled);
        });
    }

    [Fact]
    public void SummaryPreview_IgnoresHiddenParameterAndEnablesSavedResultHistory()
    {
        RunOnSta(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            session.AddNativeColumn<double>(sheet, "Y", [1, 2, 3]);
            using var dialog = new AnalysisDialog(session, sheet);
            var history = Assert.IsType<ComboBox>(dialog.FindName("HistoryPicker"));
            var apply = Assert.IsType<Button>(dialog.FindName("ApplyButton"));
            Assert.False(history.IsEnabled);
            var operations = Assert.IsType<ComboBox>(dialog.FindName("OperationPicker"));
            operations.SelectedIndex = (int)AnalysisOperation.OneSampleT;
            Assert.IsType<TextBox>(dialog.FindName("ParameterBox")).Text = "invalid";
            operations.SelectedIndex = (int)AnalysisOperation.Summary;
            Assert.IsType<Button>(dialog.FindName("PreviewButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var frame = new DispatcherFrame(); var elapsed = Stopwatch.StartNew();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += (_, _) => { if (apply.IsEnabled || elapsed.Elapsed > TimeSpan.FromSeconds(10)) frame.Continue = false; };
            timer.Start(); Dispatcher.PushFrame(frame); timer.Stop();
            Assert.True(apply.IsEnabled, Assert.IsType<TextBlock>(dialog.FindName("StatusLabel")).Text);
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Single(session.Analyses);
            Assert.True(history.IsEnabled);
            Assert.NotNull(history.SelectedItem);
        });
    }

    [Fact]
    public void Recalculate_PreservesSavedRecipeWhenCurrentControlsDiffer()
    {
        RunOnSta(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var session = PlotforgeSession.Create();
            var sheet = session.CreateWorksheet();
            var y = session.AddNativeColumn<double>(sheet, "Y", [1, 2, 3]);
            var entry = session.AddAnalysis(PlotforgeSession.PrepareAnalysis(sheet, y, AnalysisOperation.Summary));
            session.SetCellValue(y, 0, 10);
            Assert.True(entry.IsStale);
            using var dialog = new AnalysisDialog(session, sheet, AnalysisOperation.MovingAverage);
            Assert.IsType<ComboBox>(dialog.FindName("HistoryPicker")).SelectedItem = entry;
            var button = Assert.IsType<Button>(dialog.FindName("RecalculateButton"));
            Assert.True(button.IsEnabled);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var frame = new DispatcherFrame();
            var elapsed = Stopwatch.StartNew();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += (_, _) => { if (button.IsEnabled || elapsed.Elapsed > TimeSpan.FromSeconds(10)) frame.Continue = false; };
            timer.Start(); Dispatcher.PushFrame(frame); timer.Stop();
            Assert.False(entry.IsStale, Assert.IsType<TextBlock>(dialog.FindName("StatusLabel")).Text);
            Assert.Null(entry.Snapshot.XColumn);
            Assert.Equal(AnalysisOperation.Summary, entry.Snapshot.Provenance.Operation);
        });
    }

    [Fact]
    public void AnalysisConfiguration_ShowsRelevantFieldsAndPreservesParameterOnSourceChange()
    {
        RunOnSta(() =>
        {
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            session.AddNativeColumn(sheet, "X", new[] { 1.0, 2, 3 });
            var y = session.AddNativeColumn(sheet, "Y", new[] { 4.0, 5, 6 });
            using var dialog = new AnalysisDialog(session, sheet);
            var operations = Assert.IsType<ComboBox>(dialog.FindName("OperationPicker"));
            var parameterPanel = Assert.IsType<StackPanel>(dialog.FindName("ParameterPanel"));
            Assert.Equal(Visibility.Collapsed, parameterPanel.Visibility);
            Assert.Equal(Visibility.Collapsed, Assert.IsType<ComboBox>(dialog.FindName("XPicker")).Visibility);
            Assert.Equal(Visibility.Visible, Assert.IsType<Border>(dialog.FindName("ResultEmptyState")).Visibility);
            Assert.Equal(Visibility.Collapsed, Assert.IsType<DataGrid>(dialog.FindName("MetricGrid")).Visibility);
            operations.SelectedIndex = (int)AnalysisOperation.MovingAverage;
            Assert.Equal(Visibility.Visible, parameterPanel.Visibility);
            var parameter = Assert.IsType<TextBox>(dialog.FindName("ParameterBox"));
            parameter.Text = "7";
            Assert.IsType<ComboBox>(dialog.FindName("YPicker")).SelectedItem = y;
            Assert.Equal("7", parameter.Text);
        });
    }

    [Fact]
    public void SourcePickers_KeepIndependentSelections()
    {
        RunOnSta(() =>
        {
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            var x = session.AddNativeColumn(sheet, "X", new[] { 1.0, 2, 3 });
            var y = session.AddNativeColumn(sheet, "Y", new[] { 4.0, 5, 6 });
            x.Designation = ColumnDesignation.X; y.Designation = ColumnDesignation.Y;
            using var dialog = new AnalysisDialog(session, sheet);
            var primary = Assert.IsType<ComboBox>(dialog.FindName("YPicker"));
            var comparison = Assert.IsType<ComboBox>(dialog.FindName("XPicker"));
            Assert.Same(y, primary.SelectedItem);
            Assert.Same(x, comparison.SelectedItem);
            comparison.SelectedItem = y;
            comparison.SelectedItem = x;
            Assert.Same(y, primary.SelectedItem);
        });
    }

    [Fact]
    public void DropdownTemplate_PresentsSelectionAndEditableTextOnDarkSurfaces()
    {
        RunOnSta(() =>
        {
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3 });
            using var dialog = new AnalysisDialog(session, sheet);
            var picker = Assert.IsType<ComboBox>(dialog.FindName("YPicker"));
            picker.ApplyTemplate();
            var chrome = Assert.IsType<Border>(picker.Template.FindName("ComboChrome", picker));
            Assert.Same(picker.Background, chrome.Background);
            Assert.NotEqual(picker.Background, picker.Foreground);
            var selection = Assert.IsType<ContentPresenter>(picker.Template.FindName("SelectionContent", picker));
            Assert.NotNull(selection.Content);
            picker.IsEditable = true;
            picker.ApplyTemplate();
            var editor = Assert.IsType<TextBox>(picker.Template.FindName("PART_EditableTextBox", picker));
            Assert.Equal(Visibility.Visible, editor.Visibility);
            picker.Text = "new expression";
            Assert.Equal("new expression", editor.Text);
        });
    }

    [Fact]
    public void OperationSwitches_ResetSmoothingDefaultsAndDisableUnusedParameters()
    {
        RunOnSta(() =>
        {
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3, 4, 5 });
            using var dialog = new AnalysisDialog(session, sheet);
            var operations = Assert.IsType<ComboBox>(dialog.FindName("OperationPicker"));
            var parameter = Assert.IsType<TextBox>(dialog.FindName("ParameterBox"));
            operations.SelectedIndex = (int)AnalysisOperation.Histogram;
            Assert.Equal("0", parameter.Text);
            operations.SelectedIndex = (int)AnalysisOperation.MovingAverage;
            Assert.Equal("5", parameter.Text);
            Assert.True(parameter.IsEnabled);
            operations.SelectedIndex = (int)AnalysisOperation.OneSampleT;
            operations.SelectedIndex = (int)AnalysisOperation.MedianFilter;
            Assert.Equal("5", parameter.Text);
            operations.SelectedIndex = (int)AnalysisOperation.Summary;
            Assert.False(parameter.IsEnabled);
        });
    }

    [Fact]
    public void ParameterEdit_DetachesSavedResultActions()
    {
        RunOnSta(() =>
        {
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            var y = session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3, 4, 5 });
            var entry = session.AddAnalysis(PlotforgeSession.PrepareAnalysis(sheet, y, AnalysisOperation.Histogram));
            using var dialog = new AnalysisDialog(session, sheet, AnalysisOperation.Histogram);
            Assert.IsType<ComboBox>(dialog.FindName("HistoryPicker")).SelectedItem = entry;
            var export = Assert.IsType<Button>(dialog.FindName("ExportButton"));
            Assert.True(export.IsEnabled);
            Assert.IsType<TextBox>(dialog.FindName("ParameterBox")).Text = "2";
            Assert.False(export.IsEnabled);
            Assert.False(Assert.IsType<Button>(dialog.FindName("RecalculateButton")).IsEnabled);
            Assert.False(Assert.IsType<Button>(dialog.FindName("PublishButton")).IsEnabled);
            Assert.Single(session.Analyses);
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }

    [Fact]
    public void Dialogs_LoadAndPresentApiBackedOperations()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
                session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3 });
                using var dialog = new AnalysisDialog(session, sheet);
                dialog.Measure(new Size(1040, 720)); dialog.Arrange(new Rect(0, 0, 1040, 720));
                var operations = Assert.IsType<ComboBox>(dialog.FindName("OperationPicker"));
                Assert.True(operations.Items.Count >= 16);
                Assert.NotNull(operations.SelectedItem);
                sheet.AddColumn(new TextColumn("Input", ["sample-1", "control-2"]));
                sheet.AddColumn(new TextColumn("Output", ["", ""]));
                var smart = new SmartFormulaDialog(session, sheet);
                Assert.Equal("trim()", Assert.IsType<TextBox>(smart.FindName("RuleBox")).Text);
                var source = Assert.IsType<ComboBox>(smart.FindName("SourcePicker"));
                var target = Assert.IsType<ComboBox>(smart.FindName("TargetPicker"));
                Assert.Equal(2, source.Items.Count);
                Assert.NotSame(source.SelectedItem, target.SelectedItem);
                target.SelectedIndex = 0;
                target.SelectedIndex = 1;
                Assert.Equal(0, source.SelectedIndex);
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }
}
