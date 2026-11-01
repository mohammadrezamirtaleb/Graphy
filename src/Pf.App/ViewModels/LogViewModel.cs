using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Pf.Core;

namespace Pf.App.ViewModels;

public class LogEntryViewModel
{
    public string Timestamp { get; }
    public string Level { get; }
    public string Message { get; }

    public LogEntryViewModel(string level, string message)
    {
        Timestamp = DateTime.UtcNow.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture);
        Level = level;
        Message = message;
    }
}

public class LogViewModel : INotifyPropertyChanged
{
    public ObservableCollection<LogEntryViewModel> Entries { get; } = [];

    public void AddInfo(string message)
    {
        Entries.Add(new LogEntryViewModel("INFO", message));
    }

    public void AddWarning(string message)
    {
        Entries.Add(new LogEntryViewModel("WARN", message));
    }

    public void AddError(string message)
    {
        Entries.Add(new LogEntryViewModel("ERROR", message));
    }

    public void AddAudit(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entries.Add(new LogEntryViewModel("AUDIT", $"#{entry.SequenceNumber} [{entry.UserName}] {entry.ActionDescription} (Hash: {entry.EntryHash[..8]}...)"));
    }

    public void Clear()
    {
        Entries.Clear();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
