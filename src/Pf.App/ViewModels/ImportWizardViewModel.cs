using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Pf.Data;
using Pf.IO;

namespace Pf.App.ViewModels;

public sealed class ImportWizardViewModel : INotifyPropertyChanged
{
    private string _filePath = string.Empty;
    private string _delimiterText = "Auto";
    private string _decimalSeparatorText = "Auto";
    private bool _enableWatchFolder;
    private string _previewSummary = "No file selected.";

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (_filePath != value)
            {
                _filePath = value;
                OnPropertyChanged();
                UpdatePreview();
            }
        }
    }

    public string DelimiterText
    {
        get => _delimiterText;
        set
        {
            if (_delimiterText != value)
            {
                _delimiterText = value;
                OnPropertyChanged();
                UpdatePreview();
            }
        }
    }

    public string DecimalSeparatorText
    {
        get => _decimalSeparatorText;
        set
        {
            if (_decimalSeparatorText != value)
            {
                _decimalSeparatorText = value;
                OnPropertyChanged();
                UpdatePreview();
            }
        }
    }

    public bool EnableWatchFolder
    {
        get => _enableWatchFolder;
        set
        {
            if (_enableWatchFolder != value)
            {
                _enableWatchFolder = value;
                OnPropertyChanged();
            }
        }
    }

    public string PreviewSummary
    {
        get => _previewSummary;
        set
        {
            if (_previewSummary != value)
            {
                _previewSummary = value;
                OnPropertyChanged();
            }
        }
    }

    public ObservableCollection<string> PreviewLines { get; } = [];

    public ImportProfile BuildProfile()
    {
        var profile = new ImportProfile();
        if (_delimiterText == "Comma (,)") profile.Delimiter = ',';
        else if (_delimiterText == "Semicolon (;)") profile.Delimiter = ';';
        else if (_delimiterText == "Tab (\\t)") profile.Delimiter = '\t';
        else if (_delimiterText == "Space ( )") profile.Delimiter = ' ';

        if (_decimalSeparatorText == "Period (.)") profile.DecimalSeparator = '.';
        else if (_decimalSeparatorText == "Comma (,)") profile.DecimalSeparator = ',';

        profile.EnableFileWatcher = EnableWatchFolder;
        return profile;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Preview generation containment.")]
    public void UpdatePreview()
    {
        if (string.IsNullOrWhiteSpace(_filePath) || !File.Exists(_filePath))
        {
            PreviewSummary = "No file selected.";
            PreviewLines.Clear();
            return;
        }

        try
        {
            string sample = File.ReadAllText(_filePath);
            var profile = BuildProfile();
            var detected = CsvDetector.AutoDetect(sample);

            char del = profile.Delimiter ?? detected.Delimiter ?? ',';
            char dec = profile.DecimalSeparator ?? detected.DecimalSeparator ?? '.';

            var lines = CsvImporter.GeneratePreview(sample, 10, profile);
            PreviewLines.Clear();
            foreach (var row in lines)
            {
                PreviewLines.Add(string.Join("  |  ", row));
            }

            PreviewSummary = $"Detected delimiter: '{del}' | Decimal: '{dec}' | Header row: {detected.HeaderRowIndex}";
        }
        catch (Exception ex)
        {
            PreviewSummary = $"Preview error: {ex.Message}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? propName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}
