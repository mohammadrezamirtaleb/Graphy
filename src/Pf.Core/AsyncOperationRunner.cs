using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace Pf.Core;

/// <summary>
/// Worker dispatcher executing long-running (>100ms) scientific calculations on background threadpool workers
/// with progress reporting and cancellation support.
/// </summary>
public static class AsyncOperationRunner
{
    /// <summary>
    /// Executes a calculation function on a background worker with progress notifications.
    /// </summary>
    public static async Task<TResult> RunAsync<TResult>(
        Func<IProgress<double>, CancellationToken, TResult> work,
        IProgress<double> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(progress);

        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return work(progress, cancellationToken);
        }, cancellationToken).ConfigureAwait(false);
    }
}

public class UiLagEventArgs : EventArgs
{
    public TimeSpan Duration { get; }

    public UiLagEventArgs(TimeSpan duration)
    {
        Duration = duration;
    }
}

/// <summary>
/// UI-thread responsiveness watchdog timer detecting UI stalls and freezes exceeding 100 ms.
/// </summary>
public sealed class UiThreadWatchdog : IDisposable
{
    private readonly Timer _timer;
    private long _lastHeartbeatTicks;
    private readonly long _thresholdTicks;
    private bool _disposed;

    public event EventHandler<UiLagEventArgs>? LagDetected;

    public UiThreadWatchdog(int thresholdMilliseconds = 100)
    {
        _thresholdTicks = TimeSpan.FromMilliseconds(thresholdMilliseconds).Ticks;
        _lastHeartbeatTicks = DateTime.UtcNow.Ticks;

        // Check heartbeat every 50 ms
        _timer = new Timer(OnCheckHeartbeat, null, 50, 50);
    }

    /// <summary>
    /// Called periodically by the UI dispatcher or main loop to signal responsiveness.
    /// </summary>
    public void PingHeartbeat()
    {
        Interlocked.Exchange(ref _lastHeartbeatTicks, DateTime.UtcNow.Ticks);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Watchdog exception isolation.")]
    private void OnCheckHeartbeat(object? state)
    {
        if (_disposed) return;

        long now = DateTime.UtcNow.Ticks;
        long last = Interlocked.Read(ref _lastHeartbeatTicks);
        long elapsed = now - last;

        if (elapsed > _thresholdTicks)
        {
            LagDetected?.Invoke(this, new UiLagEventArgs(TimeSpan.FromTicks(elapsed)));
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _timer.Dispose();
        }
    }
}
