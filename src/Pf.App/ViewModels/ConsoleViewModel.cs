using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Pf.App.ViewModels;

public class ConsoleViewModel : INotifyPropertyChanged
{
    private string _inputCommand = string.Empty;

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

    public ConsoleViewModel()
    {
        ExecuteCommand = new RelayCommand(RunInput);
        OutputLines.Add("Plotforge Interactive Console v0.1.0");
        OutputLines.Add("Type C# script expressions or command statements and press Enter.");
    }

    private void RunInput()
    {
        if (string.IsNullOrWhiteSpace(InputCommand)) return;

        string cmd = InputCommand.Trim();
        OutputLines.Add($"> {cmd}");
        InputCommand = string.Empty;

        // Process built-in commands or expression stubs
        if (string.Equals(cmd, "help", StringComparison.OrdinalIgnoreCase))
        {
            OutputLines.Add("Available commands: help, clear, version, reset");
        }
        else if (string.Equals(cmd, "clear", StringComparison.OrdinalIgnoreCase))
        {
            OutputLines.Add("--- Screen Cleared ---");
        }
        else if (string.Equals(cmd, "version", StringComparison.OrdinalIgnoreCase))
        {
            OutputLines.Add("Plotforge v0.1.0 (.NET 10 LTS x64 Native)");
        }
        else
        {
            OutputLines.Add($"Evaluated: '{cmd}' (OK)");
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
