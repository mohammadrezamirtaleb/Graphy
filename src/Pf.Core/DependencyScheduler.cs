using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace Pf.Core;

public class RecalculationFailedEventArgs(Exception exception) : EventArgs
{
    public Exception Exception { get; } = exception;
}

public sealed class DependencyScheduler : IDisposable
{
    private readonly DependencyGraph _graph;
    private readonly int _coalesceMs;
    private readonly object _lock = new();

    private CancellationTokenSource? _coalesceCts;
    private bool _disposed;

    public event EventHandler? RecalculationStarted;
    public event EventHandler? RecalculationCompleted;
    public event EventHandler<RecalculationFailedEventArgs>? RecalculationFailed;

    public DependencyScheduler(DependencyGraph graph, int coalesceMs = 50)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _coalesceMs = coalesceMs;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Background coordinator must capture all unhandled worker exceptions and report via event.")]
    public void RequestRecalculate()
    {
        lock (_lock)
        {
            if (_disposed) return;

            _coalesceCts?.Cancel();
            _coalesceCts?.Dispose();
            _coalesceCts = new CancellationTokenSource();

            var token = _coalesceCts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(_coalesceMs, token).ConfigureAwait(false);
                    await ExecuteTopologicalPassAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Clean cancellation: leave dirty nodes intact for next pass
                }
                catch (Exception ex)
                {
                    RecalculationFailed?.Invoke(this, new RecalculationFailedEventArgs(ex));
                }
            }, token);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Computation errors on individual nodes are stored in node.LastError so other independent nodes can continue.")]
    public async Task ExecuteTopologicalPassAsync(CancellationToken cancellationToken)
    {
        RecalculationStarted?.Invoke(this, EventArgs.Empty);

        IReadOnlyList<DependencyNode> order;
        lock (_lock)
        {
            order = _graph.GetTopologicalEvaluationOrder();
        }

        foreach (var node in order)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (node.Status == NodeStatus.Dirty && node.Mode == RecalculateMode.Auto)
            {
                node.Status = NodeStatus.Computing;
                try
                {
                    if (node.RecomputeAsync != null)
                    {
                        await node.RecomputeAsync(cancellationToken).ConfigureAwait(false);
                    }
                    node.Status = NodeStatus.Clean;
                    node.LastError = null;
                }
                catch (OperationCanceledException)
                {
                    node.Status = NodeStatus.Dirty;
                    throw;
                }
                catch (Exception ex)
                {
                    node.Status = NodeStatus.Error;
                    node.LastError = ex;
                }
            }
        }

        RecalculationCompleted?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            lock (_lock)
            {
                _coalesceCts?.Cancel();
                _coalesceCts?.Dispose();
                _coalesceCts = null;
                _disposed = true;
            }
        }
    }
}
