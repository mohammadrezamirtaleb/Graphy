using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Pf.Api;

namespace Pf.App.ViewModels;

public class ConsoleViewModel : INotifyPropertyChanged
{
    private string _inputCommand = string.Empty;
    private readonly Func<string, ConsoleExecutionResult> _execute;

    public string InputCommand
    {
        get => _inputCommand;
        set
        {
            if (_inputCommand != value)
            {
                _inputCommand = value;
                OnPropertyChanged();
            }
        }
    }

    public ObservableCollection<string> OutputLines { get; } = [];

    public ICommand ExecuteCommand { get; }

    public ConsoleViewModel() : this(CreateDefaultExecutor()) { }

    private static Func<string, ConsoleExecutionResult> CreateDefaultExecutor()
    {
        var session = new PlotforgeSession();
        return input => session.ExecuteConsoleCommand(input);
    }

    /// <summary>Creates a console connected to the active project's API session.</summary>
    public ConsoleViewModel(Func<string, ConsoleExecutionResult> execute)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        ExecuteCommand = new RelayCommand(RunInput);
        OutputLines.Add("Graphy Interactive Console");
        OutputLines.Add("Enter a formula or type help. Use clear to clear the output.");
    }

    private void RunInput()
    {
        if (string.IsNullOrWhiteSpace(InputCommand)) return;

        string cmd = InputCommand.Trim();
        OutputLines.Add($"> {cmd}");
        InputCommand = string.Empty;

        if (string.Equals(cmd, "clear", StringComparison.OrdinalIgnoreCase))
        {
            OutputLines.Clear();
            return;
        }
        var result = _execute(cmd);
        OutputLines.Add(result.Success ? result.Output : "Error: " + result.Output);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
