using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using WpfCommand = System.Windows.Input.ICommand;

namespace Pf.App.ViewModels;

public class PlotSetupViewModel : INotifyPropertyChanged
{
    private readonly Project _project;
    private readonly PlotforgeSession _session;
    private readonly Action<GraphModel> _onGraphCreated;
    private readonly Func<GraphModel?> _getActiveGraph;

    private Worksheet? _selectedWorksheet;
    private IColumn? _selectedXColumn;
    private IColumn? _selectedYErrorColumn;
    private SuggestedPlotType _selectedPlotType = SuggestedPlotType.Line;
    private PlotSuggestion? _selectedSuggestion;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<Worksheet> Worksheets { get; } = [];
    public ObservableCollection<IColumn> AvailableColumns { get; } = [];
    public ObservableCollection<IColumn> SelectedYColumns { get; } = [];
    public ObservableCollection<PlotSuggestion> Suggestions { get; } = [];

    public Worksheet? SelectedWorksheet
    {
        get => _selectedWorksheet;
        set
        {
            if (_selectedWorksheet != value)
            {
                _selectedWorksheet = value;
                OnPropertyChanged();
                RefreshColumns();
            }
        }
    }

    public IColumn? SelectedXColumn
    {
        get => _selectedXColumn;
        set
        {
            if (_selectedXColumn != value)
            {
                _selectedXColumn = value;
                OnPropertyChanged();
                UpdateSuggestions();
            }
        }
    }

    public IColumn? SelectedYErrorColumn
    {
        get => _selectedYErrorColumn;
        set
        {
            if (_selectedYErrorColumn != value)
            {
                _selectedYErrorColumn = value;
                OnPropertyChanged();
            }
        }
    }

    public SuggestedPlotType SelectedPlotType
    {
        get => _selectedPlotType;
        set
        {
            if (_selectedPlotType != value)
            {
                _selectedPlotType = value;
                OnPropertyChanged();
            }
        }
    }

    public PlotSuggestion? SelectedSuggestion
    {
        get => _selectedSuggestion;
        set
        {
            if (_selectedSuggestion != value)
            {
                _selectedSuggestion = value;
                OnPropertyChanged();
                if (_selectedSuggestion != null)
                {
                    ApplySuggestion(_selectedSuggestion);
                }
            }
        }
    }

    public WpfCommand CreatePlotCommand { get; }
    public WpfCommand AddToActiveGraphCommand { get; }
    public WpfCommand ToggleYColumnCommand { get; }

    public PlotSetupViewModel(
        PlotforgeSession session,
        Action<GraphModel> onGraphCreated,
        Func<GraphModel?> getActiveGraph)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _project = session.Project;
        _onGraphCreated = onGraphCreated ?? throw new ArgumentNullException(nameof(onGraphCreated));
        _getActiveGraph = getActiveGraph ?? throw new ArgumentNullException(nameof(getActiveGraph));

        CreatePlotCommand = new RelayCommand(CreatePlot, () => SelectedYColumns.Count > 0);
        AddToActiveGraphCommand = new RelayCommand(AddToActiveGraph, () => _getActiveGraph() != null && SelectedYColumns.Count > 0);
        ToggleYColumnCommand = new RelayCommand(p => ToggleYColumn(p as IColumn));

        RefreshWorksheets();
    }

    public void RefreshWorksheets()
    {
        Worksheets.Clear();
        FindWorksheetsRecursive(_project.RootFolder);
        if (Worksheets.Count > 0)
        {
            SelectedWorksheet = Worksheets[0];
        }
    }

    private void FindWorksheetsRecursive(Folder folder)
    {
        foreach (var item in folder.Items)
        {
            if (item is Workbook wb)
            {
                foreach (var sheet in wb.Sheets)
                {
                    Worksheets.Add(sheet);
                }
            }
            else if (item is Worksheet ws)
            {
                Worksheets.Add(ws);
            }
        }
        foreach (var sub in folder.Subfolders)
        {
            FindWorksheetsRecursive(sub);
        }
    }

    private void RefreshColumns()
    {
        AvailableColumns.Clear();
        SelectedYColumns.Clear();
        SelectedXColumn = null;
        SelectedYErrorColumn = null;

        if (SelectedWorksheet != null)
        {
            for (int i = 0; i < SelectedWorksheet.ColumnCount; i++)
            {
                var col = SelectedWorksheet.Columns[i];
                if (col is not NativeColumn<double> { RowCount: > 0 }) continue;
                AvailableColumns.Add(col);

                if (col.Designation == ColumnDesignation.X && SelectedXColumn == null)
                {
                    SelectedXColumn = col;
                }
                else if (col.Designation == ColumnDesignation.Y)
                {
                    SelectedYColumns.Add(col);
                }
                else if (col.Designation == ColumnDesignation.YError && SelectedYErrorColumn == null)
                {
                    SelectedYErrorColumn = col;
                }
            }

            // Fallback if no explicit designations
            if (SelectedXColumn == null && AvailableColumns.Count > 0)
            {
                SelectedXColumn = AvailableColumns[0];
            }
            if (SelectedYColumns.Count == 0 && AvailableColumns.Count > 0)
            {
                SelectedYColumns.Add(AvailableColumns.FirstOrDefault(column => column != SelectedXColumn) ?? AvailableColumns[0]);
            }
            if (SelectedXColumn != null && SelectedYColumns.Contains(SelectedXColumn)) SelectedXColumn = null;
        }

        UpdateSuggestions();
    }

    public void ToggleYColumn(IColumn? column)
    {
        if (column == null) return;
        if (!SelectedYColumns.Remove(column))
        {
            SelectedYColumns.Add(column);
        }
        UpdateSuggestions();
    }

    private void UpdateSuggestions()
    {
        Suggestions.Clear();
        var cols = new List<IColumn>();
        if (SelectedXColumn != null) cols.Add(SelectedXColumn);
        cols.AddRange(SelectedYColumns);

        var ranked = SmartPlotEngine.Suggest(cols);
        foreach (var s in ranked)
        {
            if (s.PlotType != SuggestedPlotType.BarStacked) Suggestions.Add(s);
        }

        if (Suggestions.Count > 0 && SelectedSuggestion == null)
        {
            _selectedSuggestion = Suggestions[0];
            OnPropertyChanged(nameof(SelectedSuggestion));
        }
    }

    public void ApplySuggestion(PlotSuggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        SelectedPlotType = suggestion.PlotType;
        if (suggestion.XColumn != null)
        {
            _selectedXColumn = suggestion.XColumn;
            OnPropertyChanged(nameof(SelectedXColumn));
        }
    }

    public void CreatePlot()
    {
        if (SelectedYColumns.Count == 0) return;

        _onGraphCreated(_session.CreateConfiguredPlot(BuildSuggestion()));
    }

    public void AddToActiveGraph()
    {
        var graph = _getActiveGraph();
        if (graph == null || SelectedYColumns.Count == 0) return;
        _session.AppendConfiguredPlot(graph, BuildSuggestion());
    }

    private PlotSuggestion BuildSuggestion()
    {
        var suggestion = new PlotSuggestion
        {
            PlotType = SelectedPlotType,
            XColumn = SelectedXColumn,
            YErrorColumn = SelectedYErrorColumn
        };
        foreach (var y in SelectedYColumns) suggestion.YColumns.Add(y);
        return suggestion;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
