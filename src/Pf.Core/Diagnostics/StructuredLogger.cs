using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pf.Core.Diagnostics;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error,
    Fatal
}

public sealed record StructuredLogEntry(
    DateTime TimestampUtc,
    LogLevel Level,
    string Component,
    string Message,
    string? ExceptionDetails = null);

public sealed class StructuredLogger : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = false };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private readonly string _logDirectory;
    private readonly object _lock = new();
    private StreamWriter? _writer;
    private string _currentDateString = string.Empty;
    private bool _disposed;

    public string LogDirectory => _logDirectory;

    public StructuredLogger(string? logDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(logDirectory))
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _logDirectory = Path.Combine(appData, "Plotforge", "logs");
        }
        else
        {
            _logDirectory = logDirectory;
        }

        Directory.CreateDirectory(_logDirectory);
    }

    public void Log(LogLevel level, string component, string message, Exception? exception = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(component);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var entry = new StructuredLogEntry(
            DateTime.UtcNow,
            level,
            component,
            message,
            exception?.ToString());

        string json = JsonSerializer.Serialize(entry, JsonOptions);

        lock (_lock)
        {
            EnsureWriter();
            _writer?.WriteLine(json);
            _writer?.Flush();
        }
    }

    public void Debug(string component, string message) => Log(LogLevel.Debug, component, message);
    public void Info(string component, string message) => Log(LogLevel.Info, component, message);
    public void Warning(string component, string message, Exception? ex = null) => Log(LogLevel.Warning, component, message, ex);
    public void Error(string component, string message, Exception? ex = null) => Log(LogLevel.Error, component, message, ex);
    public void Fatal(string component, string message, Exception? ex = null) => Log(LogLevel.Fatal, component, message, ex);

    private void EnsureWriter()
    {
        string today = DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (_writer == null || today != _currentDateString)
        {
            _writer?.Dispose();
            _currentDateString = today;
            string filePath = Path.Combine(_logDirectory, $"plotforge_{today}.log");
            var stream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            _writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            lock (_lock)
            {
                _writer?.Dispose();
                _writer = null;
                _disposed = true;
            }
            GC.SuppressFinalize(this);
        }
    }
}
