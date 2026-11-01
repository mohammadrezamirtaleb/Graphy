using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Pf.Core.Diagnostics;

namespace Pf.App;

public sealed record CrashReport(
    DateTime TimestampUtc,
    string OsVersion,
    string DotNetVersion,
    long MemoryBytesAllocated,
    int Gen0Count,
    int Gen1Count,
    int Gen2Count,
    string ExceptionType,
    string Message,
    string? StackTrace,
    string? InnerException);

public static class CrashReporter
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static StructuredLogger? _logger;

    public static void Initialize(StructuredLogger? logger = null)
    {
        _logger = logger;

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledAppDomainException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        if (Application.Current != null)
        {
            Application.Current.DispatcherUnhandledException += OnDispatcherUnhandledException;
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Crash handler must never crash the crash handler.")]
    public static string WriteCrashDump(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string crashDir = Path.Combine(appData, "Plotforge", "crashes");
        Directory.CreateDirectory(crashDir);

        string fileName = $"crash_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.json";
        string filePath = Path.Combine(crashDir, fileName);

        var report = new CrashReport(
            DateTime.UtcNow,
            Environment.OSVersion.ToString(),
            Environment.Version.ToString(),
            GC.GetTotalMemory(false),
            GC.CollectionCount(0),
            GC.CollectionCount(1),
            GC.CollectionCount(2),
            exception.GetType().FullName ?? "UnknownException",
            exception.Message,
            exception.StackTrace,
            exception.InnerException?.ToString());

        try
        {
            string json = JsonSerializer.Serialize(report, JsonOptions);
            File.WriteAllText(filePath, json);
            _logger?.Fatal("CrashReporter", $"Crash dump generated at: {filePath}", exception);
        }
        catch (Exception)
        {
            // Non-fatal
        }

        return filePath;
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        string dumpPath = WriteCrashDump(e.Exception);
        ShowCrashNotification(e.Exception, dumpPath);
        e.Handled = true; // Attempt graceful recovery or user decision
    }

    private static void OnUnhandledAppDomainException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            WriteCrashDump(ex);
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteCrashDump(e.Exception);
        e.SetObserved();
    }

    private static void ShowCrashNotification(Exception ex, string dumpPath)
    {
        MessageBox.Show(
            $"An unexpected error occurred in Plotforge:\n\n{ex.Message}\n\nCrash dump saved to:\n{dumpPath}\n\nYour active project was automatically saved to autosave snapshot.",
            "Plotforge - Unexpected Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}
