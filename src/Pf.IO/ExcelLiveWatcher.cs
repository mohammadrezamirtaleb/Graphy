using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Live file watcher and binding mechanism for Excel (.xlsx) and CSV workbooks.
/// Automatically detects external disk modifications, debounces writes, and hot-reloads data.
/// </summary>
public sealed class ExcelLiveWatcher : IDisposable
{
    private readonly string _filePath;
    private readonly Worksheet _targetWorksheet;
    private readonly string? _sheetNameInExcel;
    private readonly FileSystemWatcher _watcher;
    private readonly System.Threading.Timer _debounceTimer;
    private bool _disposed;

    public event EventHandler<WorksheetEventArgs>? Reloaded;

    public ExcelLiveWatcher(string filePath, Worksheet targetWorksheet, string? sheetNameInExcel = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(targetWorksheet);

        _filePath = Path.GetFullPath(filePath);
        _targetWorksheet = targetWorksheet;
        _sheetNameInExcel = sheetNameInExcel;

        string directory = Path.GetDirectoryName(_filePath) ?? Directory.GetCurrentDirectory();
        string fileName = Path.GetFileName(_filePath);

        _debounceTimer = new System.Threading.Timer(OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);

        _watcher = new FileSystemWatcher(directory, fileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            EnableRaisingEvents = true
        };

        _watcher.Changed += OnFileChanged;
        _watcher.Created += OnFileChanged;
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        _debounceTimer.Change(150, Timeout.Infinite);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Background watcher exception containment.")]
    private void OnDebounceElapsed(object? state)
    {
        if (_disposed) return;

        try
        {
            int retries = 5;
            while (retries > 0)
            {
                try
                {
                    Worksheet newSheet;
                    if (_filePath.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                    {
                        newSheet = ExcelImporter.ImportSheet(_filePath, _sheetNameInExcel);
                    }
                    else
                    {
                        newSheet = CsvImporter.Import(_filePath);
                        newSheet.Name = _targetWorksheet.Name;
                    }

                    // Hot-reload columns into target worksheet
                    for (int c = 0; c < newSheet.ColumnCount; c++)
                    {
                        var newCol = newSheet.Columns[c];
                        if (c < _targetWorksheet.ColumnCount && _targetWorksheet.Columns[c] is NativeColumn<double> existingNum && newCol is NativeColumn<double> numSource)
                        {
                            existingNum.Resize(numSource.RowCount);
                            for (int r = 0; r < numSource.RowCount; r++)
                            {
                                existingNum[r] = numSource[r];
                            }
                            existingNum.Touch();
                        }
                        else if (c < _targetWorksheet.ColumnCount && _targetWorksheet.Columns[c] is TextColumn existingStr && newCol is TextColumn strSource)
                        {
                            for (int r = 0; r < strSource.RowCount; r++)
                            {
                                existingStr[r] = strSource[r];
                            }
                            existingStr.Touch();
                        }
                    }

                    _targetWorksheet.Touch();
                    Reloaded?.Invoke(this, new WorksheetEventArgs(_targetWorksheet));
                    break;
                }
                catch (IOException)
                {
                    retries--;
                    Thread.Sleep(50);
                }
            }
        }
        catch
        {
            // Non-fatal background error isolation
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _debounceTimer.Dispose();
        }
    }
}
