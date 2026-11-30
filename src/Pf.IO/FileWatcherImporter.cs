using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using Pf.Data;

namespace Pf.IO;

public sealed class WorksheetEventArgs(Worksheet worksheet) : EventArgs
{
    public Worksheet Worksheet { get; } = worksheet ?? throw new ArgumentNullException(nameof(worksheet));
}

/// <summary>
/// Monitors a CSV file on disk and automatically reloads data into a Worksheet when the file changes.
/// Debounces rapid writes and updates data without blocking the UI.
/// </summary>
public sealed class FileWatcherImporter : IDisposable
{
    private readonly string _filePath;
    private readonly Worksheet _worksheet;
    private readonly ImportProfile? _profile;
    private readonly FileSystemWatcher _watcher;
    private readonly System.Threading.Timer _debounceTimer;
    private bool _disposed;

    public event EventHandler<WorksheetEventArgs>? Reloaded;

    public FileWatcherImporter(string filePath, Worksheet worksheet, ImportProfile? profile = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(worksheet);

        _filePath = Path.GetFullPath(filePath);
        _worksheet = worksheet;
        _profile = profile;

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
        // Debounce for 150 ms to ensure file write has finished
        _debounceTimer.Change(150, Timeout.Infinite);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Background watcher exception containment.")]
    private void OnDebounceElapsed(object? state)
    {
        if (_disposed) return;

        try
        {
            // Retry a few times if the file is locked by the writing process
            int retries = 5;
            while (retries > 0)
            {
                try
                {
                    Worksheet newSheet;
                    using (var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        newSheet = CsvImporter.ImportFromStream(stream, _worksheet.Name, _profile);
                    }

                    // Update existing worksheet columns
                    for (int c = 0; c < newSheet.ColumnCount; c++)
                    {
                        var newCol = (NativeColumn<double>)newSheet.Columns[c];
                        if (c < _worksheet.ColumnCount && _worksheet.Columns[c] is NativeColumn<double> existingCol)
                        {
                            existingCol.Resize(newCol.RowCount);
                            for (int r = 0; r < newCol.RowCount; r++)
                            {
                                existingCol[r] = newCol[r];
                            }
                            existingCol.Touch();
                        }
                        else
                        {
                            _worksheet.AddColumn(new NativeColumn<double>(newCol.Name, newCol.AsReadOnlySpan().ToArray())
                            {
                                Units = newCol.Units,
                                Designation = newCol.Designation
                            });
                        }
                    }

                    _worksheet.Touch();
                    Reloaded?.Invoke(this, new WorksheetEventArgs(_worksheet));
                    break;
                }
                catch (IOException)
                {
                    retries--;
                    Thread.Sleep(50);
                }
            }
        }
        catch (Exception)
        {
            // Non-fatal background refresh exception containment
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
