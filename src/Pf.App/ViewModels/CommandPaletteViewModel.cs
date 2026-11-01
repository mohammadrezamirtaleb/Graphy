using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Pf.Core;
using WpfCommand = System.Windows.Input.ICommand;

namespace Pf.App.ViewModels;

public class CommandPaletteViewModel : INotifyPropertyChanged
{
    private readonly ActionRegistry _registry;
    private bool _isOpen;
    private string _searchText = string.Empty;
    private PaletteAction? _selectedAction;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (_isOpen != value)
            {
                _isOpen = value;
                OnPropertyChanged();
                if (value)
                {
                    SearchText = string.Empty;
                    RefreshResults();
                }
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value;
                OnPropertyChanged();
                RefreshResults();
            }
        }
    }

    public ObservableCollection<PaletteAction> FilteredActions { get; } = [];

    public PaletteAction? SelectedAction
    {
        get => _selectedAction;
        set
        {
            if (_selectedAction != value)
            {
                _selectedAction = value;
                OnPropertyChanged();
            }
        }
    }

    public WpfCommand OpenCommand { get; }
    public WpfCommand CloseCommand { get; }
    public WpfCommand ExecuteSelectedCommand { get; }

    public CommandPaletteViewModel(ActionRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;

        OpenCommand = new RelayCommand(() => IsOpen = true);
        CloseCommand = new RelayCommand(() => IsOpen = false);
        ExecuteSelectedCommand = new RelayCommand(ExecuteSelected);
    }

    public void RefreshResults()
    {
        FilteredActions.Clear();
        var results = _registry.Search(SearchText);
        foreach (var action in results)
        {
            FilteredActions.Add(action);
        }
        SelectedAction = FilteredActions.Count > 0 ? FilteredActions[0] : null;
    }

    public void MoveNext()
    {
        if (FilteredActions.Count == 0) return;
        int currentIndex = SelectedAction != null ? FilteredActions.IndexOf(SelectedAction) : -1;
        int nextIndex = (currentIndex + 1) % FilteredActions.Count;
        SelectedAction = FilteredActions[nextIndex];
    }

    public void MovePrevious()
    {
        if (FilteredActions.Count == 0) return;
        int currentIndex = SelectedAction != null ? FilteredActions.IndexOf(SelectedAction) : 0;
        int prevIndex = (currentIndex - 1 + FilteredActions.Count) % FilteredActions.Count;
        SelectedAction = FilteredActions[prevIndex];
    }

    public void ExecuteSelected()
    {
        if (SelectedAction != null && SelectedAction.CanExecute && FilteredActions.Contains(SelectedAction))
        {
            var action = SelectedAction;
            IsOpen = false;
            action.Execute();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
