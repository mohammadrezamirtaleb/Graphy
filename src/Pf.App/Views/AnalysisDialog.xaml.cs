using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Pf.Analysis;
using Pf.Api;
using Pf.Data;

namespace Pf.App.Views;

/// <summary>Desktop client for worker-prepared analyses and the session command stream.</summary>
public sealed partial class AnalysisDialog : Window, IDisposable
{
    private readonly PlotforgeSession _session;
    private readonly Worksheet _worksheet;
    private PreparedAnalysis? _prepared;
    private AnalysisEntry? _applied;
    private CancellationTokenSource? _cancellation;
    private bool _ready;
    private bool _busy;

    /// <summary>The optional newly published result worksheet.</summary>
    public Worksheet? PublishedWorksheet { get; private set; }

    /// <summary>Creates a modal analysis client for the specified worksheet.</summary>
    public AnalysisDialog(PlotforgeSession session, Worksheet worksheet, AnalysisOperation initial = AnalysisOperation.Summary)
    {
        ArgumentNullException.ThrowIfNull(session); ArgumentNullException.ThrowIfNull(worksheet);
        InitializeComponent();
        _session = session; _worksheet = worksheet;
        OperationPicker.ItemsSource = Enum.GetValues<AnalysisOperation>().Select(operation => new OperationChoice(Label(operation), operation)).ToArray();
        OperationPicker.SelectedItem = OperationPicker.Items.Cast<OperationChoice>().First(choice => choice.Operation == initial);
        var numeric = worksheet.Columns.Where(column => column.DataType is ColumnDataType.Numeric or ColumnDataType.Integer).ToArray();
        YPicker.ItemsSource = numeric; XPicker.ItemsSource = numeric;
        YPicker.SelectedItem = numeric.FirstOrDefault(column => column.Designation == ColumnDesignation.Y) ?? numeric.LastOrDefault();
        XPicker.SelectedItem = numeric.FirstOrDefault(column => column.Designation == ColumnDesignation.X) ?? numeric.FirstOrDefault();
        HistoryPicker.ItemsSource = session.Analyses.ToArray();
        _ready = true;
        UpdateParameterLabel();
        PreviewButton.IsEnabled = YPicker.SelectedItem != null;
        if (!PreviewButton.IsEnabled) StatusLabel.Text = "Add a numeric column to your worksheet to begin.";
        HistoryPicker.IsEnabled = session.Analyses.Count > 0;
        HistoryArea.Visibility = session.Analyses.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string Label(AnalysisOperation operation) => operation switch
    {
        AnalysisOperation.Summary => "Descriptive statistics", AnalysisOperation.LinearFit => "Linear regression",
        AnalysisOperation.GaussianFit => "Gaussian peak fit", AnalysisOperation.OneSampleT => "One-sample t-test",
        AnalysisOperation.WelchT => "Welch independent t-test", AnalysisOperation.PairedT => "Paired t-test",
        AnalysisOperation.Pearson => "Pearson correlation", AnalysisOperation.MovingAverage => "Moving average",
        AnalysisOperation.MedianFilter => "Median filter", AnalysisOperation.FillMissing => "Fill missing (mean)",
        AnalysisOperation.Fourier => "Fourier amplitude spectrum", AnalysisOperation.Normality => "Normality: Jarque–Bera",
        AnalysisOperation.NormalDistributionFit => "Fit normal distribution", AnalysisOperation.ExponentialDistributionFit => "Fit exponential distribution",
        AnalysisOperation.MannWhitney => "Mann–Whitney (asymptotic)", AnalysisOperation.Wilcoxon => "Wilcoxon paired (asymptotic)",
        _ => operation.ToString()
    };

    private void OnConfigurationChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        _prepared = null; _applied = null; ApplyButton.IsEnabled = false;
        if (ReferenceEquals(sender, OperationPicker)) UpdateParameterLabel();
        ClearPreview();
        StatusLabel.Text = "Configuration changed. Calculate a new preview.";
        EnableResultActions();
    }

    private void UpdateParameterLabel()
    {
        if (OperationPicker.SelectedItem is not OperationChoice choice) return;
        ParameterLabel.Text = choice.Operation switch
        {
            AnalysisOperation.OneSampleT => "Null population mean", AnalysisOperation.Histogram => "Bin count (0 = auto)",
            AnalysisOperation.MovingAverage or AnalysisOperation.MedianFilter => "Window width (positive odd integer)", _ => "Parameter (not used)"
        };
        ParameterBox.IsEnabled = choice.Operation is AnalysisOperation.OneSampleT or AnalysisOperation.Histogram or AnalysisOperation.MovingAverage or AnalysisOperation.MedianFilter;
        ParameterPanel.Visibility = ParameterBox.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        bool usesX = choice.Operation is not (AnalysisOperation.Summary or AnalysisOperation.Histogram or
            AnalysisOperation.OneSampleT or AnalysisOperation.Normality or AnalysisOperation.NormalDistributionFit or
            AnalysisOperation.ExponentialDistributionFit);
        XLabel.Visibility = XPicker.Visibility = usesX ? Visibility.Visible : Visibility.Collapsed;
        ParameterHelp.Text = choice.Operation switch
        {
            AnalysisOperation.Histogram => "Use 0 to choose the bin count automatically.",
            AnalysisOperation.OneSampleT => "Enter the population mean you want to test against.",
            _ => "Choose a positive odd number of rows, such as 5."
        };
        ParameterBox.Text = choice.Operation switch
        {
            AnalysisOperation.OneSampleT or AnalysisOperation.Histogram => "0",
            AnalysisOperation.MovingAverage or AnalysisOperation.MedianFilter => "5",
            _ => ParameterBox.Text
        };
    }

    private void OnParameterChanged(object sender, TextChangedEventArgs e)
    {
        if (!_ready) return;
        _prepared = null; _applied = null; ApplyButton.IsEnabled = false;
        ClearPreview();
        StatusLabel.Text = "Configuration changed. Calculate a new preview.";
        EnableResultActions();
    }

    private async void OnPreview(object sender, RoutedEventArgs e) => await CalculateAsync(false).ConfigureAwait(true);
    private async void OnRecalculate(object sender, RoutedEventArgs e) => await CalculateAsync(true).ConfigureAwait(true);

    private async Task CalculateAsync(bool recalculate)
    {
        if (_busy) return;
        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        var cancellation = _cancellation.Token;
        try
        {
            var entry = recalculate ? _applied ?? throw new InvalidOperationException("Select a saved result.") : null;
            var recipe = entry?.Snapshot;
            var worksheet = recipe?.Worksheet ?? _worksheet;
            ColumnBase y;
            ColumnBase? x;
            AnalysisOperation operation;
            double parameter = 0;
            if (recipe != null)
            {
                y = recipe.YColumn;
                x = recipe.XColumn;
                operation = recipe.Provenance.Operation;
                parameter = recipe.Provenance.Parameter;
            }
            else
            {
                if (YPicker.SelectedItem is not ColumnBase selectedY || OperationPicker.SelectedItem is not OperationChoice choice)
                    throw new InvalidOperationException("Select a numeric Y column.");
                y = selectedY;
                x = XPicker.Visibility == Visibility.Visible ? XPicker.SelectedItem as ColumnBase : null;
                operation = choice.Operation;
                if (ParameterPanel.Visibility == Visibility.Visible &&
                    (!double.TryParse(ParameterBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out parameter) ||
                     !double.IsFinite(parameter)))
                    throw new InvalidOperationException("Enter a finite number using a decimal point.");
            }
            SetBusy(true); StatusLabel.Text = "Calculating… You can cancel this operation.";
            var prepared = await Task.Run(() => PlotforgeSession.PrepareAnalysis(worksheet, y, operation, x,
                parameter, cancellation), cancellation).ConfigureAwait(true);
            cancellation.ThrowIfCancellationRequested();
            if (entry != null) { _session.ApplyRecalculation(entry, prepared); _applied = entry; _prepared = null; }
            else { _prepared = prepared; _applied = null; }
            ShowReport(prepared.Report);
            HistoryPicker.Items.Refresh();
            StatusLabel.Text = entry != null ? "Result recalculated. Undo restores the previous snapshot." : "Preview ready. Save result to record it in history.";
        }
        catch (OperationCanceledException) { StatusLabel.Text = "Calculation canceled. No result was applied."; }
        catch (Exception error) when (error is ArgumentException or ArithmeticException or InvalidOperationException)
        { _prepared = null; StatusLabel.Text = error.Message; }
        finally { SetBusy(false); }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        OperationPicker.IsEnabled = XPicker.IsEnabled = YPicker.IsEnabled = HistoryPicker.IsEnabled = PreviewButton.IsEnabled = !busy;
        ParameterBox.IsEnabled = !busy && OperationPicker.SelectedItem is OperationChoice
        {
            Operation: AnalysisOperation.OneSampleT or AnalysisOperation.Histogram or
                AnalysisOperation.MovingAverage or AnalysisOperation.MedianFilter
        };
        PreviewButton.IsEnabled = !busy && YPicker.SelectedItem != null;
        HistoryPicker.IsEnabled = !busy && _session.Analyses.Count > 0;
        CancelButton.IsEnabled = busy;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ApplyButton.IsEnabled = !busy && _prepared != null;
        EnableResultActions();
    }

    private void ClearPreview()
    {
        HistoryPicker.SelectedItem = null;
        MetricGrid.Visibility = NotesBox.Visibility = Visibility.Collapsed;
        ResultEmptyState.Visibility = Visibility.Visible;
        ResultTitle.Text = "Preview";
    }

    private void ShowReport(AnalysisReport report)
    {
        ResultEmptyState.Visibility = Visibility.Collapsed;
        MetricGrid.Visibility = NotesBox.Visibility = Visibility.Visible;
        ResultTitle.Text = report.Title; MetricGrid.ItemsSource = report.Metrics;
        NotesBox.Text = string.Join(Environment.NewLine + Environment.NewLine, report.Notes);
    }

    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (_prepared == null) return;
        try
        {
            _applied = _session.AddAnalysis(_prepared); _prepared = null;
            HistoryArea.Visibility = Visibility.Visible;
            HistoryPicker.IsEnabled = true;
            HistoryPicker.ItemsSource = _session.Analyses.ToArray(); HistoryPicker.SelectedItem = _applied;
            ApplyButton.IsEnabled = false; StatusLabel.Text = "Result recorded. Save your project to keep it, or export a standalone report.";
            EnableResultActions();
        }
        catch (InvalidOperationException error) { StatusLabel.Text = error.Message; }
    }

    private void OnHistoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || HistoryPicker.SelectedItem is not AnalysisEntry entry) return;
        _prepared = null; _applied = entry; ApplyButton.IsEnabled = false;
        ShowReport(entry.Snapshot.Report);
        StatusLabel.Text = entry.IsLocked ? "Frozen result." : entry.IsStale ? "Stale result: inputs changed. Recalculate to update." : "Result matches the recorded input versions.";
        EnableResultActions();
    }

    private void EnableResultActions()
    {
        ExportButton.IsEnabled = LockButton.IsEnabled = !_busy && _applied != null;
        PublishButton.IsEnabled = !_busy && _applied != null && !_applied.Snapshot.Report.Output.IsEmpty;
        RecalculateButton.IsEnabled = !_busy && _applied != null && !_applied.IsLocked;
        ResultActions.Visibility = _applied != null ? Visibility.Visible : Visibility.Collapsed;
        LockButton.Content = _applied?.IsLocked == true ? "Unlock result" : "Lock result";
    }

    private void OnLock(object sender, RoutedEventArgs e)
    {
        if (_applied == null) return;
        _session.SetAnalysisLocked(_applied, !_applied.IsLocked); EnableResultActions();
        HistoryPicker.Items.Refresh();
        StatusLabel.Text = _applied.IsLocked ? "Result frozen. Its input snapshot is retained." : "Result unlocked. Recalculate to update it.";
    }

    private void OnPublish(object sender, RoutedEventArgs e)
    {
        if (_applied == null) return;
        PublishedWorksheet = _session.PublishAnalysisData(_applied); DialogResult = true;
    }

    private void OnExport(object sender, RoutedEventArgs e)
    {
        if (_applied == null) return;
        var picker = new SaveFileDialog { Title = "Export analysis report", FileName = "analysis-report", Filter = "Markdown|*.md|HTML|*.html|PDF|*.pdf|Word document|*.docx" };
        if (picker.ShowDialog(this) != true) return;
        try { _session.ExportAnalysis(_applied, picker.FileName); StatusLabel.Text = "Report exported."; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { StatusLabel.Text = error.Message; }
    }

    private void OnCancelCalculation(object sender, RoutedEventArgs e) => _cancellation?.Cancel();
    /// <inheritdoc />
    protected override void OnClosed(EventArgs e) { Dispose(); base.OnClosed(e); }
    /// <summary>Cancels pending computation and releases cancellation resources.</summary>
    public void Dispose() { _cancellation?.Cancel(); _cancellation?.Dispose(); _cancellation = null; GC.SuppressFinalize(this); }
    private sealed record OperationChoice(string Name, AnalysisOperation Operation);
}
