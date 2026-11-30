using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FsCheck;
using FsCheck.Xunit;
using Pf.Core;
using Xunit;

namespace Pf.UnitTests;

public class DependencyGraphTests
{
    private sealed record TestEvent(string Payload) : IEvent
    {
        public DateTime Timestamp { get; } = DateTime.UtcNow;
    }

    [Fact]
    public void EventBus_PublishSubscribe_DeliversEventsAndUnsubscribesCleanly()
    {
        var bus = new EventBus();
        var received = new List<string>();

        var sub = bus.Subscribe<TestEvent>(e => received.Add(e.Payload));

        bus.Publish(new TestEvent("first"));
        bus.Publish(new TestEvent("second"));

        Assert.Equal(["first", "second"], received);

        sub.Dispose();
        bus.Publish(new TestEvent("third"));

        Assert.Equal(["first", "second"], received);
    }

    [Fact]
    public void DependencyGraph_CycleDetection_ThrowsCycleDetectedException_WithPath()
    {
        var graph = new DependencyGraph();
        graph.GetOrAddNode("A", "Node A");
        graph.GetOrAddNode("B", "Node B");
        graph.GetOrAddNode("C", "Node C");

        graph.AddEdge("B", "A"); // B depends on A
        graph.AddEdge("C", "B"); // C depends on B

        // Adding A depends on C completes the cycle A -> C -> B -> A
        var ex = Assert.Throws<CycleDetectedException>(() => graph.AddEdge("A", "C"));
        Assert.Contains("Circular dependency detected", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DependencyGraph_TopologicalSorting_EvaluatesDependenciesBeforeDependents()
    {
        var graph = new DependencyGraph();
        var n1 = graph.GetOrAddNode("RawData", "Raw Data");
        var n2 = graph.GetOrAddNode("FormulaCol", "Formula Column");
        var n3 = graph.GetOrAddNode("FitResult", "Nonlinear Fit");
        var n4 = graph.GetOrAddNode("PlotCurve", "Fitted Plot");

        // FormulaCol depends on RawData
        graph.AddEdge("FormulaCol", "RawData");
        // FitResult depends on FormulaCol
        graph.AddEdge("FitResult", "FormulaCol");
        // PlotCurve depends on FitResult
        graph.AddEdge("PlotCurve", "FitResult");

        var order = graph.GetTopologicalEvaluationOrder();
        var ids = order.Select(n => n.Id).ToList();

        int idxRaw = ids.IndexOf("RawData");
        int idxFormula = ids.IndexOf("FormulaCol");
        int idxFit = ids.IndexOf("FitResult");
        int idxPlot = ids.IndexOf("PlotCurve");

        Assert.True(idxRaw < idxFormula);
        Assert.True(idxFormula < idxFit);
        Assert.True(idxFit < idxPlot);
    }

    [Fact]
    public async Task Scheduler_Cancellation_LeavesNoPartialState()
    {
        var graph = new DependencyGraph();
        var n1 = graph.GetOrAddNode("N1", "N1");
        var n2 = graph.GetOrAddNode("N2", "N2");
        var n3 = graph.GetOrAddNode("N3", "N3");

        graph.AddEdge("N2", "N1");
        graph.AddEdge("N3", "N2");

        n1.Status = NodeStatus.Dirty;
        n2.Status = NodeStatus.Dirty;
        n3.Status = NodeStatus.Dirty;

        using var cts = new CancellationTokenSource();

        n1.RecomputeAsync = async ct =>
        {
            await Task.Yield();
        };

        n2.RecomputeAsync = async ct =>
        {
            // Cancel halfway through
            await cts.CancelAsync().ConfigureAwait(false);
            await Task.Delay(100, ct).ConfigureAwait(false);
        };

        using var scheduler = new DependencyScheduler(graph, coalesceMs: 10);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await scheduler.ExecuteTopologicalPassAsync(cts.Token);
        });

        // N2 was aborted, so it must reset to Dirty and not Error or Clean
        Assert.Equal(NodeStatus.Dirty, n2.Status);
        // N3 was never reached, stays Dirty
        Assert.Equal(NodeStatus.Dirty, n3.Status);
    }

    [Property(MaxTest = 50)]
    public bool FsCheck_RandomDAGs_AlwaysEvaluateDependenciesBeforeDependents(PositiveInt size)
    {
        int count = Math.Clamp(size.Item, 2, 20);
        var graph = new DependencyGraph();

        // Create nodes
        for (int i = 0; i < count; i++)
        {
            graph.GetOrAddNode($"N{i}", $"Node {i}");
        }

        // Add directed edges strictly from j -> i where j > i (guarantees DAG)
        var rnd = new System.Random(42 + count);
        for (int j = 1; j < count; j++)
        {
            for (int i = 0; i < j; i++)
            {
                if (rnd.Next(3) == 0) // ~33% edge probability
                {
                    graph.AddEdge($"N{j}", $"N{i}");
                }
            }
        }

        var order = graph.GetTopologicalEvaluationOrder();
        var position = new Dictionary<string, int>();
        for (int idx = 0; idx < order.Count; idx++)
        {
            position[order[idx].Id] = idx;
        }

        // Verify invariant: for every edge Dependent -> Dependency, Dependency comes BEFORE Dependent
        foreach (var node in graph.Nodes)
        {
            foreach (var dep in node.Dependencies)
            {
                if (position[dep.Id] >= position[node.Id])
                {
                    return false;
                }
            }
        }

        return true;
    }
}
