using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using Pf.Api;
using Pf.Analysis;
using Pf.App.Models;
using Pf.App.Rendering;
using Pf.Core;
using Pf.Core.Diagnostics;
using Pf.Data;
using Pf.Expr;
using Pf.IO;
using Pf.Plot;
using Pf.Render;
using WpfCommand = System.Windows.Input.ICommand;
using PfCommandManager = Pf.Core.CommandManager;

namespace Pf.App.ViewModels;

internal enum UnsavedProjectDecision { Cancel, Save, Discard }

public class DocumentViewModel : INotifyPropertyChanged
{
    private string _title;
    private bool _isSelected;

    public string Title
    {
        get => _title;
        set
        {
            if (_title != value)
            {
                _title = value;
                OnPropertyChanged();
            }
        }
    }

    public ProjectObject Model { get; }
    public string ContentDescription { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public DocumentViewModel(ProjectObject model, string title, string contentDescription)
    {
        Model = model;
        _title = title;
        ContentDescription = contentDescription;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class MainViewModel : INotifyPropertyChanged
{
    private Project _currentProject;
    private string? _currentFilePath;
    private string _statusText = "Ready";
    private Worksheet? _activeWorksheet;

    public AppSettings Settings { get; }
    public PfCommandManager Commands { get; } = new();
    public AuditLog Audit { get; } = new();
    public ActionRegistry Registry { get; } = new();
    public FormatPainter FormatPainter { get; } = new();

    public ProjectExplorerViewModel Explorer { get; } = new();
    public PropertiesViewModel Properties { get; } = new();
    public LogViewModel Log { get; } = new();
    public ConsoleViewModel Console { get; }
    public CommandPaletteViewModel Palette { get; }

    public Worksheet? ActiveWorksheet
    {
        get => _activeWorksheet;
        set
        {
            if (_activeWorksheet != value)
            {
                if (_activeWorksheet != null) _activeWorksheet.Selection.SelectionChanged -= OnWorksheetSelectionChanged;
                _activeWorksheet = value;
                if (_activeWorksheet != null) _activeWorksheet.Selection.SelectionChanged += OnWorksheetSelectionChanged;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FormulaSuggestions));
                UpdateFormulaPreview();
                System.Windows.Input.CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    private GraphModel? _activeGraph;
    private DateTime _activeGraphModifiedUtc;
    private GraphInteractionController? _activeGraphInteraction;
    private string _statusCoordinatesText = string.Empty;

    public GraphModel? ActiveGraph
    {
        get => _activeGraph;
        set
        {
            if (_activeGraph != value)
            {
                _activeGraph = value;
                _activeGraphModifiedUtc = value?.ModifiedUtc ?? default;
                if (_activeGraph != null)
                {
                    ActiveGraphInteraction = new GraphInteractionController(_activeGraph, Commands);
                    Properties.InspectObject(_activeGraph);
                }
                else
                {
                    ActiveGraphInteraction = null;
                }
                OnPropertyChanged();
                OnPropertyChanged(nameof(ActiveGraphScene));
                OnPropertyChanged(nameof(HasActiveGraph));
            }
        }
    }

    public GraphInteractionController? ActiveGraphInteraction
    {
        get => _activeGraphInteraction;
        private set
        {
            if (_activeGraphInteraction != value)
            {
                if (_activeGraphInteraction != null)
                {
                    _activeGraphInteraction.CursorCoordinatesChanged -= OnCursorCoordinatesChanged;
                    _activeGraphInteraction.ActiveHitChanged -= OnActiveHitChanged;
                }
                _activeGraphInteraction = value;
                if (_activeGraphInteraction != null)
                {
                    _activeGraphInteraction.CursorCoordinatesChanged += OnCursorCoordinatesChanged;
                    _activeGraphInteraction.ActiveHitChanged += OnActiveHitChanged;
                }
                OnPropertyChanged();
            }
        }
    }

    public string StatusCoordinatesText
    {
        get => _statusCoordinatesText;
        set { _statusCoordinatesText = value; OnPropertyChanged(); }
    }

    private void OnCursorCoordinatesChanged(object? sender, CursorCoordinatesChangedEventArgs e)
    {
        StatusCoordinatesText = string.Format(CultureInfo.InvariantCulture, "X: {0:G6}  Y: {1:G6}", e.X, e.Y);
    }

    private void OnActiveHitChanged(object? sender, ActiveHitChangedEventArgs e)
    {
        if (e.Hit.HasValue)
        {
            var hit = e.Hit.Value;
            StatusCoordinatesText = string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] pt #{1}: X={2:G6}, Y={3:G6}",
                hit.Series.Name, hit.Index + 1, hit.DataX, hit.DataY);
        }
    }

    public bool HasActiveGraph => _activeGraph != null;

    public Scene? ActiveGraphScene => _activeGraph?.BuildScene(800, 600);

    public ObservableCollection<DocumentViewModel> Documents { get; } = [];
    public ObservableCollection<string> RecentFiles { get; } = [];
    public ObservableCollection<RecoveryCandidate> PendingRecoveries { get; } = [];

    public AutosaveManager Autosave { get; } = new();
    public StructuredLogger AppLogger { get; } = new();

    public Project CurrentProject
    {
        get => _currentProject;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_currentProject != value)
            {
                _currentProject = value;
                _currentFilePath = null;
                SetProjectDirty(false);
                _analysisSession = null;
                Commands.Clear();
                OnPropertyChanged(nameof(UndoMenuHeader));
                CurrentFormulaText = string.Empty;
                ActiveGraph = null;
                ActiveWorksheet = FindFirstWorksheet(value.RootFolder);
                Properties.InspectObject(null);
                OnPropertyChanged();
                OnPropertyChanged(nameof(WindowTitle));
                Explorer.LoadProject(value);
            }
        }
    }

    public string WindowTitle => $"Graphy — {CurrentProject.Name}{(_projectDirty ? " *" : "")}" +
        (string.IsNullOrWhiteSpace(_currentFilePath) ? "" : $" [{_currentFilePath}]");

    private bool _projectDirty;
    internal Func<UnsavedProjectDecision>? AskAboutUnsavedProject { get; set; }
    internal Func<string?>? PickSavePath { get; set; }

    private void SetProjectDirty(bool value)
    {
        if (_projectDirty == value) return;
        _projectDirty = value;
        OnPropertyChanged(nameof(WindowTitle));
    }

    internal bool CanLeaveProject()
    {
        if (!_projectDirty || AskAboutUnsavedProject == null) return true;
        return AskAboutUnsavedProject() switch
        {
            UnsavedProjectDecision.Save => TrySaveProject(),
            UnsavedProjectDecision.Discard => true,
            _ => false
        };
    }

    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText != value)
            {
                _statusText = value;
                OnPropertyChanged();
            }
        }
    }

    public WpfCommand NewProjectCommand { get; }
    /// <summary>Reopens a recovery snapshot selected in the File menu.</summary>
    public WpfCommand RecoverProjectCommand { get; }
    public WpfCommand OpenProjectCommand { get; }
    /// <summary>Opens an existing project selected from file history.</summary>
    public WpfCommand OpenRecentProjectCommand { get; }
    /// <summary>Shows the current project's editable properties in the Inspector.</summary>
    public WpfCommand ShowProjectPropertiesCommand { get; }
    public WpfCommand ImportCsvCommand { get; }
    /// <summary>Opens a picker for both Excel workbooks and text data.</summary>
    public WpfCommand ImportDataCommand { get; }
    /// <summary>Opens the ODBC table import dialog.</summary>
    public WpfCommand ImportDatabaseCommand { get; }
    public WpfCommand ImportExcelCommand { get; }
    public WpfCommand SaveProjectCommand { get; }
    public WpfCommand SaveProjectAsCommand { get; }
    /// <summary>Contextual Edit-menu undo label.</summary>
    public string UndoMenuHeader => Commands.CanUndo ? "_Undo" : "Cannot undo";
    public WpfCommand UndoCommand { get; }
    public WpfCommand RedoCommand { get; }
    public WpfCommand RepeatLastActionCommand { get; }
    public WpfCommand ResetLayoutCommand { get; }
    public WpfCommand ToggleThemeCommand { get; }
    public WpfCommand OpenPaletteCommand { get; }
    public WpfCommand SelectToolCommand { get; }
    public WpfCommand ZoomToolCommand { get; }
    public WpfCommand ApplyFormulaCommand { get; }
    /// <summary>Available column and built-in names for the formula editor.</summary>
    public IReadOnlyList<string> FormulaSuggestions => (ActiveWorksheet?.Columns.Select(column => column.Name) ?? [])
        .Concat(PlotforgeSession.GetFormulaCompletions(string.Empty)).ToArray();
    public WpfCommand OpenAnalysisCommand { get; }
    public WpfCommand OpenSmartFormulaCommand { get; }
    /// <summary>Opens a specific analysis operation using the shared API session.</summary>
    public WpfCommand OpenAnalysisOperationCommand { get; }
    /// <summary>Navigates to an existing workspace, or focuses its formula editor.</summary>
    public WpfCommand NavigateWorkspaceCommand { get; }
    /// <summary>Requests shell navigation without changing project data.</summary>
    public event EventHandler<WorkspaceNavigationEventArgs>? RequestWorkspace;
    private PlotforgeSession? _analysisSession;
    private PlotforgeSession AnalysisSession => _analysisSession ??= new PlotforgeSession(CurrentProject, Commands, Audit);

    private string _currentFormulaText = string.Empty;
    private string _formulaStatusText = string.Empty;

    public string CurrentFormulaText
    {
        get => _currentFormulaText;
        set
        {
            if (_currentFormulaText != value)
            {
                _currentFormulaText = value;
                OnPropertyChanged();
                UpdateFormulaPreview();
                System.Windows.Input.CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string FormulaStatusText
    {
        get => _formulaStatusText;
        set
        {
            if (_formulaStatusText != value)
            {
                _formulaStatusText = value;
                OnPropertyChanged();
            }
        }
    }
    public WpfCommand PanToolCommand { get; }
    public WpfCommand DataReaderToolCommand { get; }
    public WpfCommand ScreenReaderToolCommand { get; }
    public WpfCommand DataSelectorToolCommand { get; }
    public WpfCommand ResetZoomCommand { get; }
    public WpfCommand OpenPlotSetupCommand { get; }
    public WpfCommand OpenPlotGalleryCommand { get; }
    /// <summary>Creates the selected plot from the active worksheet.</summary>
    public WpfCommand CreateWorksheetPlotCommand { get; }
    public WpfCommand CopyGraphCommand { get; }
    public WpfCommand ExportGraphCommand { get; }
    public WpfCommand OpenTourCommand { get; }
    public WpfCommand LoadSpectroscopySampleCommand { get; }
    public WpfCommand LoadSensorKineticsSampleCommand { get; }
    public WpfCommand LoadDoseResponseSampleCommand { get; }
    public WpfCommand OpenElementPropertiesCommand { get; }
    public WpfCommand OpenMultiPanelLayoutCommand { get; }

    public event EventHandler? RequestResetLayout;

    public MainViewModel()
    {
        Settings = AppSettings.Load();
        Commands.CommandExecuted += (_, _) =>
        {
            SetProjectDirty(true);
            OnPropertyChanged(nameof(UndoMenuHeader));
            if (ActiveGraph is { Parent: not null } graph && graph.ModifiedUtc != _activeGraphModifiedUtc)
            {
                _activeGraphModifiedUtc = graph.ModifiedUtc;
                OnPropertyChanged(nameof(ActiveGraphScene));
            }
        };
        foreach (var file in Settings.RecentFiles)
        {
            RecentFiles.Add(file);
        }

        Palette = new CommandPaletteViewModel(Registry);
        OpenPaletteCommand = Palette.OpenCommand;
        RegisterDefaultActions();

        _currentProject = CreateDefaultProject();
        Console = new ConsoleViewModel(input =>
        {
            var result = AnalysisSession.ExecuteConsoleCommand(input, ActiveWorksheet);
            if (result.StateChanged) RefreshProjectViews();
            return result;
        });
        Explorer.LoadProject(_currentProject);
        Properties.SetContext(Commands, FormatPainter, (target, property, value) => AnalysisSession.SetObjectProperty(target, property, value));

        var firstSheet = FindFirstWorksheet(_currentProject.RootFolder);
        if (firstSheet != null)
        {
            OpenDocument(firstSheet);
        }

        Explorer.NodeSelected += (s, e) =>
        {
            Properties.InspectObject(e.Node?.Model);
            if (e.Node?.Model is Worksheet sheet)
            {
                OpenDocument(sheet);
            }
            else if (e.Node?.Model is GraphModel graph) ActiveGraph = graph;
        };

        NewProjectCommand = new RelayCommand(NewProject);
        RecoverProjectCommand = new RelayCommand(candidate =>
        {
            if (candidate is RecoveryCandidate selected) RecoverFromCandidate(selected);
        });
        OpenProjectCommand = new RelayCommand(OpenProject);
        OpenRecentProjectCommand = new RelayCommand(path => { if (path is string file) OpenProjectFile(file); },
            path => path is string file && (File.Exists(file) || Directory.Exists(file)));
        ShowProjectPropertiesCommand = new RelayCommand(() => Properties.InspectObject(CurrentProject));
        ImportCsvCommand = new RelayCommand(ImportCsv);
        ImportDataCommand = new RelayCommand(ImportData);
        ImportDatabaseCommand = new RelayCommand(ImportDatabase);
        ImportExcelCommand = new RelayCommand(ImportExcel);
        SaveProjectCommand = new RelayCommand(SaveProject);
        SaveProjectAsCommand = new RelayCommand(SaveProjectAs);
        UndoCommand = new RelayCommand(Undo, () => Commands.CanUndo);
        RedoCommand = new RelayCommand(Redo, () => Commands.CanRedo);
        RepeatLastActionCommand = new RelayCommand(RepeatLastAction, () => Commands.CanRepeatLastAction);
        ResetLayoutCommand = new RelayCommand(ResetLayout);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        SelectToolCommand = new RelayCommand(() => SetPlotTool(GraphToolMode.Select));
        ZoomToolCommand = new RelayCommand(() => SetPlotTool(GraphToolMode.ZoomRect));
        PanToolCommand = new RelayCommand(() => SetPlotTool(GraphToolMode.Pan));
        DataReaderToolCommand = new RelayCommand(() => SetPlotTool(GraphToolMode.DataReader));
        ScreenReaderToolCommand = new RelayCommand(() => SetPlotTool(GraphToolMode.ScreenReader));
        DataSelectorToolCommand = new RelayCommand(() => SetPlotTool(GraphToolMode.DataSelector));
        ResetZoomCommand = new RelayCommand(ResetPlotZoom);
        OpenPlotSetupCommand = new RelayCommand(OpenPlotSetup);
        OpenPlotGalleryCommand = new RelayCommand(OpenPlotGallery);
        CreateWorksheetPlotCommand = new RelayCommand(kind =>
        {
            if (kind is PlotKind plotKind) CreatePlotFromActiveWorksheet(plotKind);
        }, kind => kind is PlotKind && ActiveWorksheet?.Columns.OfType<NativeColumn<double>>().Any(column => column.RowCount > 0) == true);
        CopyGraphCommand = new RelayCommand(CopyActiveGraphToClipboard, () => ActiveGraph != null);
        ExportGraphCommand = new RelayCommand(ExportActiveGraph, () => ActiveGraph != null);
        OpenTourCommand = new RelayCommand(OpenTour);
        LoadSpectroscopySampleCommand = new RelayCommand(() => LoadSampleProject(SampleProjectType.Spectroscopy));
        LoadSensorKineticsSampleCommand = new RelayCommand(() => LoadSampleProject(SampleProjectType.SensorKinetics));
        LoadDoseResponseSampleCommand = new RelayCommand(() => LoadSampleProject(SampleProjectType.DoseResponse));
        OpenElementPropertiesCommand = new RelayCommand(OpenElementProperties, () => ActiveGraph != null);
        OpenMultiPanelLayoutCommand = new RelayCommand(OpenMultiPanelLayout, () => ActiveGraph != null);
        NavigateWorkspaceCommand = new RelayCommand(target =>
        {
            if (target is string workspace && CanNavigateWorkspace(workspace)) RequestWorkspace?.Invoke(this, new WorkspaceNavigationEventArgs(workspace));
        }, target => target is string workspace && CanNavigateWorkspace(workspace));
        ApplyFormulaCommand = new RelayCommand(ApplyFormula,
            () => ActiveWorksheet?.ColumnCount > 0 && !string.IsNullOrWhiteSpace(CurrentFormulaText));
        OpenAnalysisCommand = new RelayCommand(() => OpenAnalysis(AnalysisOperation.Summary), HasNumericWorksheet);
        OpenAnalysisOperationCommand = new RelayCommand(operation =>
        {
            if (operation is AnalysisOperation selected && Enum.IsDefined(selected) && HasNumericWorksheet()) OpenAnalysis(selected);
        }, operation => operation is AnalysisOperation selected && Enum.IsDefined(selected) && HasNumericWorksheet());
        OpenSmartFormulaCommand = new RelayCommand(OpenSmartFormula, () => ActiveWorksheet?.ColumnCount > 0);

        CheckForRecoveries();
        Log.AddInfo("Graphy shell initialized.");
        var auditEntry = Audit.Append(Environment.UserName, "ProjectCreated", "new Project()", "GENESIS");
        Log.AddAudit(auditEntry);
    }

    public void NewProject()
    {
        if (!CanLeaveProject()) return;
        CurrentProject = CreateDefaultProject();
        _currentFilePath = null;
        Documents.Clear();
        OnPropertyChanged(nameof(WindowTitle));
        StatusText = "Created new project.";
        Log.AddInfo("New project created.");
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Top-level error containment in GUI.")]
    public void OpenProjectFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath) && !Directory.Exists(filePath))
        {
            Log.AddError($"File or folder not found: {filePath}");
            return;
        }

        try
        {
            if (!CanLeaveProject()) return;
            var loaded = ProjectStorage.Load(filePath);
            CurrentProject = loaded;
            _currentFilePath = filePath;
            Settings.AddRecentFile(filePath);

            RecentFiles.Clear();
            foreach (var f in Settings.RecentFiles) RecentFiles.Add(f);

            Documents.Clear();
            OnPropertyChanged(nameof(WindowTitle));
            StatusText = $"Loaded '{Path.GetFileName(filePath)}'.";
            Log.AddInfo($"Successfully loaded project from '{filePath}'.");
        }
        catch (Exception ex)
        {
            Log.AddError($"Failed to open project: {ex.Message}");
        }
    }

    public void LoadSampleProject(SampleProjectType type)
    {
        if (!CanLeaveProject()) return;
        var sampleProject = type switch
        {
            SampleProjectType.Spectroscopy => SampleProjects.CreateSpectroscopySample(),
            SampleProjectType.SensorKinetics => SampleProjects.CreateSensorKineticsSample(),
            SampleProjectType.DoseResponse => SampleProjects.CreateDoseResponseSample(),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        CurrentProject = sampleProject;
        _currentFilePath = null;
        Documents.Clear();

        if (sampleProject.RootFolder.Items.Count > 0 && sampleProject.RootFolder.Items[0] is Workbook wb && wb.Sheets.Count > 0)
        {
            OpenDocument(wb.Sheets[0]);
        }
        foreach (var item in sampleProject.RootFolder.Items)
        {
            if (item is GraphModel g)
            {
                ActiveGraph = g;
                break;
            }
        }

        StatusText = $"Loaded sample project: {type}";
        Log.AddInfo($"Loaded sample project: {type}");
        var auditEntry = Audit.Append(Environment.UserName, "LoadSampleProject", $"SampleProjects.Load({type});", "");
        Log.AddAudit(auditEntry);
    }

    public void OpenTour()
    {
        var dialog = new Views.TourDialog(Settings.ShowFirstRunTour);
        if (Application.Current?.MainWindow != null)
        {
            dialog.Owner = Application.Current.MainWindow;
        }

        bool? result = dialog.ShowDialog();
        Settings.ShowFirstRunTour = dialog.ShowOnStartup;
        Settings.Save();

        if (result == true && dialog.SelectedSample.HasValue)
        {
            LoadSampleProject(dialog.SelectedSample.Value);
        }
    }

    public void OpenElementProperties()
    {
        if (ActiveGraph == null) return;
        var dialog = new Views.ElementPropertiesDialog(ActiveGraph, Commands, FormatPainter);
        if (Application.Current?.MainWindow != null)
        {
            dialog.Owner = Application.Current.MainWindow;
        }

        if (dialog.ShowDialog() == true)
        {
            OnPropertyChanged(nameof(ActiveGraphScene));
            Properties.InspectObject(ActiveGraph);
        }
    }

    public void OpenMultiPanelLayout()
    {
        if (ActiveGraph == null) return;
        var dialog = new Views.MultiPanelDialog(ActiveGraph, Commands);
        if (Application.Current?.MainWindow != null)
        {
            dialog.Owner = Application.Current.MainWindow;
        }

        if (dialog.ShowDialog() == true)
        {
            ActiveGraph.Touch();
            OnPropertyChanged(nameof(ActiveGraphScene));
            Properties.InspectObject(ActiveGraph);
        }
    }

    private void OpenProject()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Graphy Project (*.pfp)|*.pfp|All Files (*.*)|*.*",
            Title = "Open Graphy Project"
        };
        if (dlg.ShowDialog() == true)
        {
            OpenProjectFile(dlg.FileName);
        }
    }

    /// <summary>Opens the combined data file picker.</summary>
    public void ImportData() => PickDataFiles(
        "Supported data files|*.xlsx;*.csv;*.txt;*.tsv;*.dat|Excel workbooks|*.xlsx|Text data|*.csv;*.txt;*.tsv;*.dat|All files|*.*");

    public void ImportCsv() => PickDataFiles("Text data files|*.csv;*.txt;*.tsv;*.dat|All files|*.*");

    public void ImportExcel() => PickDataFiles("Excel workbooks|*.xlsx|All files|*.*");

    private void ImportDatabase()
    {
        var dialog = new Views.DatabaseImportDialog { Owner = Application.Current?.MainWindow };
        Views.StudioTheme.Apply(dialog.Resources, IsDarkTheme);
        if (dialog.ShowDialog() != true || dialog.Snapshot is not { } snapshot) return;
        var sheet = AnalysisSession.AddDatabaseSnapshot(snapshot);
        Explorer.LoadProject(CurrentProject);
        OpenDocument(sheet);
        StatusText = snapshot.IsTruncated
            ? $"Imported the first {sheet.RowCount:N0} rows from {sheet.Name}"
            : $"Imported {sheet.RowCount:N0} rows from {sheet.Name}";
    }

    private void PickDataFiles(string filter)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = filter, Title = "Import data", Multiselect = true };
        if (dialog.ShowDialog() == true) ImportDataFiles(dialog.FileNames);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One failed file must not prevent importing the other selected files.")]
    internal void ImportDataFiles(IReadOnlyList<string> fileNames)
    {
        var root = CurrentProject.RootFolder;
        var folder = root.Subfolders.Count > 0 ? root.Subfolders[0] : root;
        int imported = 0;
        string? lastError = null;
        foreach (string file in fileNames)
        {
            try
            {
                var workbook = AnalysisSession.ImportDataFile(file, folder);
                var sheet = workbook.Sheets.FirstOrDefault(item => item.RowCount > 0) ?? workbook.Sheets[0];
                OpenDocument(sheet);
                imported++;
                Log.AddInfo($"Imported '{Path.GetFileName(file)}' with {workbook.Sheets.Count} worksheet(s).");
            }
            catch (Exception error)
            {
                lastError = error.Message;
                Log.AddError($"Could not import '{Path.GetFileName(file)}': {lastError}");
            }
        }

        if (imported > 0) Explorer.LoadProject(CurrentProject);
        StatusText = lastError == null ? $"Imported {imported} data file(s)." :
            imported == 0 ? $"Import failed: {lastError}" : $"Imported {imported} of {fileNames.Count} files. See Activity for errors.";
    }

    public void SaveProject() => TrySaveProject();

    public void SaveProjectAs() => TrySaveProject(saveAs: true);

    private bool TrySaveProject(bool saveAs = false)
    {
        bool choosePath = saveAs || string.IsNullOrWhiteSpace(_currentFilePath) || Directory.Exists(_currentFilePath);
        string? path = choosePath ? (PickSavePath == null ? ShowSavePicker() : PickSavePath()) : _currentFilePath;
        return path != null && SaveProjectFile(path);
    }

    private string? ShowSavePicker()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Graphy Project (*.pfp)|*.pfp",
            Title = "Save Graphy Project As",
            FileName = $"{CurrentProject.Name}.pfp"
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    internal bool SaveProjectFile(string path)
    {
        try
        {
            ProjectStorage.Save(CurrentProject, path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
        {
            StatusText = $"Project not saved: {error.Message}";
            Log.AddError(StatusText);
            return false;
        }

        _currentFilePath = path;
        SetProjectDirty(false);
        OnPropertyChanged(nameof(WindowTitle));
        StatusText = $"Saved to '{Path.GetFileName(path)}'.";
        Log.AddInfo($"Project saved to '{path}'.");
        Settings.AddRecentFile(path);
        RecentFiles.Clear();
        foreach (var recent in Settings.RecentFiles) RecentFiles.Add(recent);
        try { Autosave.ClearSnapshot(CurrentProject.Id); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.AddWarning($"Could not clear the recovery snapshot: {error.Message}");
        }
        return true;
    }

    internal void PasteWorksheetCells(Worksheet sheet, int row, int column, string text) => AnalysisSession.PasteData(sheet, row, column, text);

    internal void EditWorksheetCell(NativeColumn<double> column, int row, double value) => AnalysisSession.SetCellValue(column, row, value);

    public void Undo()
    {
        if (Commands.CanUndo)
        {
            Commands.Undo();
            RefreshProjectViews();
            StatusText = "Undo performed.";
            Log.AddInfo("Undo performed.");
        }
    }

    public void Redo()
    {
        if (Commands.CanRedo)
        {
            Commands.Redo();
            RefreshProjectViews();
            StatusText = "Redo performed.";
            Log.AddInfo("Redo performed.");
        }
    }

    private void RefreshProjectViews()
    {
        if (ActiveGraph is { Parent: null }) ActiveGraph = null;
        if (ActiveWorksheet?.Parent is Workbook { Parent: null })
            ActiveWorksheet = FindFirstWorksheet(CurrentProject.RootFolder);
        Explorer.LoadProject(CurrentProject);
        Properties.InspectObject(Properties.CurrentTarget);
    }

    public void RepeatLastAction()
    {
        if (Commands.CanRepeatLastAction)
        {
            object? target = GetCurrentContextTarget();
            var repeated = Commands.RepeatLastAction(target);
            if (repeated != null)
            {
                StatusText = $"Repeated: {repeated.Description}";
                Log.AddInfo($"Repeated last action: {repeated.Description}");
            }
            else
            {
                StatusText = "Could not repeat last action on current selection.";
            }
        }
    }

    private object? GetCurrentContextTarget()
    {
        if (ActiveWorksheet != null)
        {
            var sheet = ActiveWorksheet;
            var selectedCols = sheet.Selection.GetSelectedColumns().ToList();
            if (selectedCols.Count == 1 && selectedCols[0] < sheet.ColumnCount)
            {
                return sheet.Columns[selectedCols[0]];
            }
            if (selectedCols.Count > 1)
            {
                var list = new List<ColumnBase>();
                foreach (int colIdx in selectedCols)
                {
                    if (colIdx < sheet.ColumnCount)
                    {
                        list.Add(sheet.Columns[colIdx]);
                    }
                }
                if (list.Count > 0) return list;
            }
            return sheet;
        }
        if (ActiveGraph != null)
        {
            return ActiveGraph;
        }
        return null;
    }

    public void ResetLayout()
    {
        RequestResetLayout?.Invoke(this, EventArgs.Empty);
        StatusText = "Window layout reset to default.";
        Log.AddInfo("Window layout reset to default.");
    }

    public bool IsDarkTheme => Settings.Theme != "Light";

    public void ToggleTheme()
    {
        Settings.Theme = Settings.Theme == "Dark" ? "Light" : "Dark";
        Settings.Save();
        OnPropertyChanged(nameof(IsDarkTheme));
        StatusText = $"Theme switched to {Settings.Theme}.";
        Log.AddInfo($"Theme switched to {Settings.Theme}.");
    }

    private void OnWorksheetSelectionChanged(object? sender, EventArgs e)
    {
        if (_activeWorksheet == null) return;
        var stats = WorksheetStatistics.ComputeStats(_activeWorksheet, _activeWorksheet.Selection);
        StatusText = stats.ToStatusString();
    }

    public void OpenDocument(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ActiveWorksheet = sheet;

        foreach (var doc in Documents)
        {
            if (doc.Model == sheet)
            {
                doc.IsSelected = true;
                return;
            }
        }

        var newDoc = new DocumentViewModel(
            sheet,
            sheet.Name,
            $"Worksheet: {sheet.Name} ({sheet.ColumnCount} columns, {sheet.RowCount} rows)");
        Documents.Add(newDoc);
        newDoc.IsSelected = true;
    }

    public void CheckForRecoveries()
    {
        PendingRecoveries.Clear();
        var candidates = Autosave.FindPendingRecoveries();
        foreach (var c in candidates)
        {
            PendingRecoveries.Add(c);
            Log.AddWarning($"Unsaved work detected from previous session: '{c.ProjectName}' ({c.SnapshotTimeUtc.ToString("u", System.Globalization.CultureInfo.InvariantCulture)}).");
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Autosave recovery error containment.")]
    public void RecoverFromCandidate(RecoveryCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        try
        {
            var recovered = AutosaveManager.RecoverProject(candidate.SnapshotFilePath);
            if (!CanLeaveProject()) return;
            CurrentProject = recovered;
            Documents.Clear();
            SetProjectDirty(true);
            Log.AddInfo($"Successfully restored project from autosave snapshot '{candidate.SnapshotFilePath}'.");
            PendingRecoveries.Remove(candidate);
        }
        catch (Exception ex)
        {
            Log.AddError($"Failed to recover project from autosave: {ex.Message}");
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Autosave write error containment.")]
    public void TriggerAutosave()
    {
        if (!_projectDirty) return;
        try
        {
            string snapshot = Autosave.SaveSnapshot(CurrentProject);
            Log.AddInfo($"Autosave snapshot updated at '{Path.GetFileName(snapshot)}'.");
            AppLogger.Info("Autosave", $"Autosaved project {CurrentProject.Id} to {snapshot}");
        }
        catch (Exception ex)
        {
            Log.AddWarning($"Autosave failed: {ex.Message}");
        }
    }

    private void RegisterDefaultActions()
    {
        Registry.Register(new PaletteAction("file.new", "New Project", "File", NewProject, "Ctrl+N", ["create", "empty"]));
        Registry.Register(new PaletteAction("file.open", "Open Project...", "File", OpenProject, "Ctrl+O", ["load", "pfp"]));
        Registry.Register(new PaletteAction("file.import_csv", "Import Excel or text data", "File", ImportData, "Ctrl+I", ["excel", "xlsx", "csv", "txt", "tsv", "import", "data"]));
        Registry.Register(new PaletteAction("file.import_excel", "Import Excel Workbook (.xlsx)...", "File", ImportExcel, "", ["excel", "xlsx", "sheet", "workbook"]));
        Registry.Register(new PaletteAction("file.save", "Save Project", "File", SaveProject, "Ctrl+S", ["write"]));
        Registry.Register(new PaletteAction("file.saveas", "Save Project As...", "File", SaveProjectAs, "", ["export", "copy"]));
        Registry.Register(new PaletteAction("edit.undo", "Undo", "Edit", Undo, "Ctrl+Z", ["revert", "step back"], () => Commands.CanUndo));
        Registry.Register(new PaletteAction("edit.redo", "Redo", "Edit", Redo, "Ctrl+Y", ["repeat", "step forward"], () => Commands.CanRedo));
        Registry.Register(new PaletteAction("edit.repeat_last_action", "Repeat Last Action", "Edit", RepeatLastAction, "Ctrl+Backspace", ["repeat", "duplicate", "again"], () => Commands.CanRepeatLastAction));
        Registry.Register(new PaletteAction("view.reset_layout", "Reset Window Layout", "View", ResetLayout, "", ["docking", "panels", "restore"]));
        Registry.Register(new PaletteAction("view.toggle_theme", "Toggle Light/Dark Theme", "View", ToggleTheme, "", ["dark", "light", "color"]));
        Registry.Register(new PaletteAction("plot.line", "New 2D Line Plot", "Plot", () => CreatePlotFromActiveWorksheet(PlotKind.Line), "", ["graph", "curve", "series"]));
        Registry.Register(new PaletteAction("plot.scatter", "New 2D Scatter Plot", "Plot", () => CreatePlotFromActiveWorksheet(PlotKind.Scatter), "", ["points", "xy", "markers"]));
        Registry.Register(new PaletteAction("plot.bar", "New Column / Bar Chart", "Plot", () => CreatePlotFromActiveWorksheet(PlotKind.Bar), "", ["histogram", "bars"]));
        Registry.Register(new PaletteAction("plot.tool.select", "Plot Tool: Select", "Plot", () => SetPlotTool(GraphToolMode.Select), "Ctrl+1", ["pointer", "arrow"]));
        Registry.Register(new PaletteAction("plot.tool.zoom", "Plot Tool: Zoom Rectangle", "Plot", () => SetPlotTool(GraphToolMode.ZoomRect), "Ctrl+2", ["magnifier", "box"]));
        Registry.Register(new PaletteAction("plot.tool.pan", "Plot Tool: Pan", "Plot", () => SetPlotTool(GraphToolMode.Pan), "Ctrl+3", ["hand", "drag"]));
        Registry.Register(new PaletteAction("plot.tool.datareader", "Plot Tool: Data Reader", "Plot", () => SetPlotTool(GraphToolMode.DataReader), "Ctrl+4", ["point", "probe", "cursor"]));
        Registry.Register(new PaletteAction("plot.tool.screenreader", "Plot Tool: Screen Reader", "Plot", () => SetPlotTool(GraphToolMode.ScreenReader), "Ctrl+5", ["coordinate", "cursor"]));
        Registry.Register(new PaletteAction("plot.tool.dataselector", "Plot Tool: Data Selector", "Plot", () => SetPlotTool(GraphToolMode.DataSelector), "Ctrl+6", ["select", "points"]));
        Registry.Register(new PaletteAction("plot.tool.reset", "Plot: Reset View (Auto Fit)", "Plot", ResetPlotZoom, "Ctrl+0", ["home", "fit", "bounds"]));
        Registry.Register(new PaletteAction("plot.setup", "Plot Setup & Smart Plot...", "Plot", OpenPlotSetup, "Ctrl+Shift+P", ["wizard", "roles", "smart plot"]));
        Registry.Register(new PaletteAction("plot.copy_clipboard", "Copy Graph to Clipboard (EMF/SVG/PNG)", "Plot", CopyActiveGraphToClipboard, "Ctrl+Shift+C", ["copy", "clipboard", "vector", "word", "powerpoint"], () => ActiveGraph != null));
        Registry.Register(new PaletteAction("plot.export", "Export Graph Figure (PNG/SVG/PDF)...", "Plot", ExportActiveGraph, "Ctrl+E", ["export", "save", "pdf", "svg", "png", "dpi"], () => ActiveGraph != null));
        Registry.Register(new PaletteAction("plot.inspect", "Graph Customization & Element Dialog...", "Plot", OpenElementProperties, "Ctrl+G", ["format", "inspector", "dialog", "style", "painter"], () => ActiveGraph != null));
        Registry.Register(new PaletteAction("plot.multipanel", "Arrange Multi-Panel Figure Layout...", "Plot", OpenMultiPanelLayout, "Ctrl+Shift+M", ["grid", "panel", "lettering", "stacked", "shared x"], () => ActiveGraph != null));
        Registry.Register(new PaletteAction("analysis.linear_fit", "Linear Fit (y = A + B*x)", "Analysis", () => OpenAnalysis(AnalysisOperation.LinearFit), "", ["regression", "trendline"]));
        Registry.Register(new PaletteAction("analysis.nonlinear_fit", "Nonlinear Curve Fit (Auto-Fit Assistant)", "Analysis", () => OpenAnalysis(AnalysisOperation.GaussianFit), "", ["nlfit", "peak", "gaussian"]));
        Registry.Register(new PaletteAction("analysis.smart_formula", "Smart Formula from Examples…", "Analysis", OpenSmartFormula, "", ["text", "extract", "flash fill"]));
        Registry.Register(new PaletteAction("analysis.stats", "Descriptive Statistics", "Analysis", () => OpenAnalysis(AnalysisOperation.Summary), "", ["mean", "stddev", "median"]));
        Registry.Register(new PaletteAction("tools.verify_audit", "Verify Audit Log Integrity", "Tools", () =>
        {
            var res = Audit.Verify();
            Log.AddInfo(res.IsValid ? $"Audit integrity check passed ({Audit.Count} entries verified)." : $"Audit check failed: {res.Message}");
        }, "", ["cryptography", "hash", "tamper"]));
        Registry.Register(new PaletteAction("help.tour", "Quickstart Tour & Feature Guide...", "Help", OpenTour, "F1", ["tour", "onboarding", "quickstart", "help"]));
        Registry.Register(new PaletteAction("help.sample.spectroscopy", "Load Sample: Spectroscopy (Gaussian Peaks)", "Help", () => LoadSampleProject(SampleProjectType.Spectroscopy), "", ["sample", "spectroscopy", "peaks", "uv-vis"]));
        Registry.Register(new PaletteAction("help.sample.kinetics", "Load Sample: Sensor Kinetics (Multi-Channel)", "Help", () => LoadSampleProject(SampleProjectType.SensorKinetics), "", ["sample", "sensor", "kinetics", "transient"]));
        Registry.Register(new PaletteAction("help.sample.doseresponse", "Load Sample: Dose-Response Assay (Sigmoidal)", "Help", () => LoadSampleProject(SampleProjectType.DoseResponse), "", ["sample", "dose", "response", "assay", "biology"]));
    }

    /// <summary>Creates a plot using selected numeric columns or worksheet X/Y designations.</summary>
    public void CreatePlotFromActiveWorksheet(PlotKind plotKind) => TryCreateWorksheetPlot(plotKind);

    /// <summary>Creates a plot and reports whether a graph was added.</summary>
    public bool TryCreateWorksheetPlot(PlotKind plotKind)
    {
        var sheet = ActiveWorksheet;
        var columns = sheet?.Columns.OfType<NativeColumn<double>>().Where(column => column.RowCount > 0).ToArray() ?? [];
        if (sheet == null || columns.Length == 0)
        {
            StatusText = "Open a worksheet with numeric data before creating a plot.";
            return false;
        }

        var selected = sheet.Selection.GetSelectedColumns().Where(index => index >= 0 && index < sheet.ColumnCount)
            .Select(index => sheet.Columns[index]).OfType<NativeColumn<double>>().Where(column => column.RowCount > 0).ToArray();
        var x = selected.Length > 1 ? selected[0] : columns.FirstOrDefault(column => column.Designation == ColumnDesignation.X);
        var y = selected.LastOrDefault() ?? columns.FirstOrDefault(column => column.Designation == ColumnDesignation.Y)
            ?? columns.LastOrDefault(column => column != x) ?? columns[0];
        if (x == y) x = null;
        ActiveGraph = AnalysisSession.CreateWorksheetPlot(plotKind, y, x);
        Explorer.LoadProject(CurrentProject);
        StatusText = $"Created {plotKind} from '{sheet.Name}'.";
        return true;
    }

    public void SetPlotTool(GraphToolMode mode)
    {
        if (ActiveGraphInteraction != null)
        {
            ActiveGraphInteraction.ActiveTool = mode;
            StatusText = $"Active plot tool: {mode}";
            OnPropertyChanged(nameof(ActiveGraphInteraction));
        }
    }

    public void ResetPlotZoom()
    {
        if (ActiveGraphInteraction != null)
        {
            ActiveGraphInteraction.ResetZoom();
            StatusText = "Reset plot bounds to auto fit.";
        }
    }

    public void OpenPlotGallery()
    {
        var dlg = new Views.PlotGalleryDialog(this)
        {
            Owner = System.Windows.Application.Current?.MainWindow
        };
        dlg.ShowDialog();
    }

    public void OpenPlotSetup()
    {
        var vm = new PlotSetupViewModel(
            AnalysisSession,
            createdGraph =>
            {
                ActiveGraph = createdGraph;
                Explorer.LoadProject(CurrentProject);
                Log.AddInfo($"Created graph '{createdGraph.Name}' via Plot Setup.");
            },
            () => ActiveGraph);

        var dlg = new Views.PlotSetupDialog
        {
            DataContext = vm,
            Owner = System.Windows.Application.Current?.MainWindow
        };
        dlg.ShowDialog();
    }

    public void HandleColumnDropped(IColumn col)
    {
        ArgumentNullException.ThrowIfNull(col);

        if (col is not NativeColumn<double> { RowCount: > 0 } numeric) return;

        if (ActiveGraph != null)
        {
            var suggestion = new PlotSuggestion
            {
                PlotType = SuggestedPlotType.Line,
                XColumn = ActiveGraph.Series.FirstOrDefault()?.XColumn is NativeColumn<double> { RowCount: > 0 } x
                    ? x : null
            };
            suggestion.YColumns.Add(col);
            AnalysisSession.AppendConfiguredPlot(ActiveGraph, suggestion);
            Log.AddInfo($"Added dropped column '{col.Name}' to active graph '{ActiveGraph.Name}'.");
            StatusText = $"Added series '{ActiveGraph.Series[^1].Name}' to graph.";
        }
        else
        {
            var suggestion = SmartPlotEngine.Suggest([col]).FirstOrDefault(s => s.YColumns.Count > 0);
            var graph = suggestion == null
                ? AnalysisSession.CreateWorksheetPlot(PlotKind.Line, numeric)
                : AnalysisSession.CreateConfiguredPlot(suggestion);
            ActiveGraph = graph;
            Explorer.LoadProject(CurrentProject);
            Log.AddInfo($"Created new graph '{graph.Name}' from dropped column '{col.Name}'.");
            StatusText = $"Created new graph '{graph.Name}'.";
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Top-level error containment for clipboard copy.")]
    public void CopyActiveGraphToClipboard()
    {
        if (ActiveGraph == null)
        {
            Log.AddWarning("Cannot copy to clipboard: no active graph.");
            return;
        }

        try
        {
            GraphExportManager.CopyGraphToClipboard(ActiveGraph, 800f, 600f);
            Log.AddInfo($"Copied vector graph '{ActiveGraph.Name}' to clipboard (EMF, SVG, PNG).");
            StatusText = "Copied vector graph to clipboard.";
        }
        catch (Exception ex)
        {
            Log.AddError($"Failed to copy graph to clipboard: {ex.Message}");
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Top-level error containment for export dialog.")]
    public void ExportActiveGraph()
    {
        if (ActiveGraph == null)
        {
            Log.AddWarning("Cannot export: no active graph.");
            return;
        }

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Graph Figure",
            FileName = ActiveGraph.Name,
            Filter = "Portable Network Graphics (*.png)|*.png|Scalable Vector Graphics (*.svg)|*.svg|Portable Document Format (*.pdf)|*.pdf|All Files (*.*)|*.*",
            DefaultExt = ".png"
        };

        if (dlg.ShowDialog() == true)
        {
            try
            {
                GraphExportManager.ExportToFile(ActiveGraph, dlg.FileName);
                Log.AddInfo($"Exported graph '{ActiveGraph.Name}' to '{dlg.FileName}'.");
                StatusText = $"Exported graph to {Path.GetFileName(dlg.FileName)}.";
            }
            catch (Exception ex)
            {
                Log.AddError($"Failed to export graph: {ex.Message}");
            }
        }
    }

    private static Worksheet? FindFirstWorksheet(Folder folder)
    {
        foreach (var item in folder.Items)
        {
            if (item is Workbook wb && wb.Sheets.Count > 0)
            {
                return wb.Sheets[0];
            }
            if (item is Worksheet ws)
            {
                return ws;
            }
        }
        foreach (var sub in folder.Subfolders)
        {
            var ws = FindFirstWorksheet(sub);
            if (ws != null) return ws;
        }
        return null;
    }

    private static Project CreateDefaultProject()
    {
        var project = new Project("UntitledProject");
        var folder = project.RootFolder.AddFolder("Data");
        var wb = new Workbook("Book1");
        var sheet = wb["Sheet1"];

        var colA = new NativeColumn<double>("X", 10) { Units = "s", LongName = "Time", Designation = ColumnDesignation.X };
        var colB = new NativeColumn<double>("Y", 10) { Units = "V", LongName = "Signal", Designation = ColumnDesignation.Y };

        for (int i = 0; i < 10; i++)
        {
            colA[i] = i * 0.1;
            colB[i] = Math.Sin(i * 0.1 * Math.PI);
        }

        sheet.AddColumn(colA);
        sheet.AddColumn(colB);
        folder.AddItem(wb);

        return project;
    }

    private bool HasNumericWorksheet() => ActiveWorksheet?.Columns.Any(column =>
        column.DataType is ColumnDataType.Numeric or ColumnDataType.Integer) == true;

    private bool CanNavigateWorkspace(string workspace) => workspace switch
    {
        "Start" => true,
        "Data" or "Formula" => ActiveWorksheet != null,
        "Figure" => ActiveGraph != null,
        _ => false
    };

    private void OpenSmartFormula()
    {
        if (ActiveWorksheet == null) { StatusText = "Open a worksheet first."; return; }
        var dialog = new Views.SmartFormulaDialog(AnalysisSession, ActiveWorksheet);
        if (Application.Current?.MainWindow != null) dialog.Owner = Application.Current.MainWindow;
        dialog.ShowDialog();
    }

    private void OpenAnalysis(AnalysisOperation operation)
    {
        if (ActiveWorksheet == null)
        {
            StatusText = "Open a worksheet before starting an analysis.";
            return;
        }
        using var dialog = new Views.AnalysisDialog(AnalysisSession, ActiveWorksheet, operation);
        if (Application.Current?.MainWindow != null) dialog.Owner = Application.Current.MainWindow;
        dialog.ShowDialog();
        if (dialog.PublishedWorksheet != null)
        {
            Explorer.LoadProject(CurrentProject);
            OpenDocument(dialog.PublishedWorksheet);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Preview must not crash UI.")]
    private void UpdateFormulaPreview()
    {
        if (string.IsNullOrWhiteSpace(_currentFormulaText))
        {
            FormulaStatusText = string.Empty;
            return;
        }

        if (ActiveWorksheet == null)
        {
            FormulaStatusText = "(No active sheet)";
            return;
        }

        if (PlotforgeSession.ValidateFormula(_currentFormulaText, out var err, out _, out _))
        {
            try
            {
                var ctx = AnalysisSession.CreateExpressionContext(ActiveWorksheet);
                var preview = PlotforgeSession.PreviewFormula(_currentFormulaText, ctx, 3);
                FormulaStatusText = $"Preview: [{string.Join(", ", preview.Select(v => double.IsNaN(v) ? "NaN" : v.ToString("G4", CultureInfo.InvariantCulture)))}]";
            }
            catch (Exception ex)
            {
                FormulaStatusText = $"Error: {ex.Message}";
            }
        }
        else
        {
            FormulaStatusText = $"Syntax: {err}";
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Formula error displayed to user.")]
    private void ApplyFormula()
    {
        if (ActiveWorksheet == null || string.IsNullOrWhiteSpace(_currentFormulaText)) return;

        ColumnBase? targetCol = null;
        if (ActiveWorksheet.Selection.Ranges.Count > 0)
        {
            int colIdx = ActiveWorksheet.Selection.Ranges[0].StartColumn;
            if (colIdx >= 0 && colIdx < ActiveWorksheet.Columns.Count)
            {
                targetCol = ActiveWorksheet.Columns[colIdx];
            }
        }

        if (targetCol == null && ActiveWorksheet.Columns.Count > 0)
        {
            targetCol = ActiveWorksheet.Columns[^1];
        }

        if (targetCol == null)
        {
            FormulaStatusText = "Select a numeric column before applying a formula.";
            return;
        }

        try
        {
            AnalysisSession.SetColumnFormula(ActiveWorksheet, targetCol, _currentFormulaText);
            StatusText = $"Applied formula to '{targetCol.Name}': {_currentFormulaText}";
            FormulaStatusText = "Applied successfully";
        }
        catch (Exception ex)
        {
            FormulaStatusText = $"Apply failed: {ex.Message}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>Identifies the workspace requested by a navigation command.</summary>
public sealed class WorkspaceNavigationEventArgs(string workspace) : EventArgs
{
    /// <summary>Gets the destination workspace identifier.</summary>
    public string Workspace { get; } = workspace;
}
