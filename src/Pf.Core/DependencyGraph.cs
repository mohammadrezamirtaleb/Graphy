using System;
using System.Collections.Generic;
using System.Linq;

namespace Pf.Core;

public enum NodeStatus
{
    Clean,
    Dirty,
    Stale,
    Computing,
    Error
}

public enum RecalculateMode
{
    Auto,
    Manual,
    Locked
}

public class CycleDetectedException : InvalidOperationException
{
    public IReadOnlyList<string> CyclePath { get; }

    public CycleDetectedException(IReadOnlyList<string> cyclePath)
        : base($"Circular dependency detected: {string.Join(" -> ", cyclePath)}")
    {
        CyclePath = cyclePath;
    }

    public CycleDetectedException() : base()
    {
        CyclePath = [];
    }

    public CycleDetectedException(string? message) : base(message)
    {
        CyclePath = [];
    }

    public CycleDetectedException(string? message, Exception? innerException) : base(message, innerException)
    {
        CyclePath = [];
    }
}

public class DependencyNode(string id, string name)
{
    public string Id { get; } = id ?? throw new ArgumentNullException(nameof(id));
    public string Name { get; set; } = name ?? throw new ArgumentNullException(nameof(name));

    public NodeStatus Status { get; set; } = NodeStatus.Clean;
    public RecalculateMode Mode { get; set; } = RecalculateMode.Auto;
    public Exception? LastError { get; set; }

    public HashSet<DependencyNode> Dependencies { get; } = [];
    public HashSet<DependencyNode> Dependents { get; } = [];

    public Func<CancellationToken, Task>? RecomputeAsync { get; set; }

    public void AddDependency(DependencyNode dependency)
    {
        ArgumentNullException.ThrowIfNull(dependency);
        Dependencies.Add(dependency);
        dependency.Dependents.Add(this);
    }

    public void RemoveDependency(DependencyNode dependency)
    {
        ArgumentNullException.ThrowIfNull(dependency);
        Dependencies.Remove(dependency);
        dependency.Dependents.Remove(this);
    }
}

public class DependencyGraph
{
    private readonly Dictionary<string, DependencyNode> _nodes = new(StringComparer.Ordinal);

    public IReadOnlyCollection<DependencyNode> Nodes => _nodes.Values;

    public DependencyNode GetOrAddNode(string id, string name)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(name);

        if (!_nodes.TryGetValue(id, out var node))
        {
            node = new DependencyNode(id, name);
            _nodes[id] = node;
        }
        return node;
    }

    public void AddEdge(string dependentId, string dependencyId)
    {
        var dependent = _nodes[dependentId];
        var dependency = _nodes[dependencyId];

        dependent.AddDependency(dependency);

        // Check for cycles immediately
        ValidateAcyclic();
    }

    public void RemoveEdge(string dependentId, string dependencyId)
    {
        if (_nodes.TryGetValue(dependentId, out var dependent) &&
            _nodes.TryGetValue(dependencyId, out var dependency))
        {
            dependent.RemoveDependency(dependency);
        }
    }

    public void MarkDirty(string id)
    {
        if (!_nodes.TryGetValue(id, out var root)) return;

        var visited = new HashSet<DependencyNode>();
        var queue = new Queue<DependencyNode>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!visited.Add(current)) continue;

            if (current.Mode != RecalculateMode.Locked)
            {
                current.Status = current.Mode == RecalculateMode.Auto ? NodeStatus.Dirty : NodeStatus.Stale;
                foreach (var dependent in current.Dependents)
                {
                    queue.Enqueue(dependent);
                }
            }
        }
    }

    public void ValidateAcyclic()
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var inStack = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();

        foreach (var node in _nodes.Values)
        {
            if (CheckCycleDfs(node, visited, inStack, path))
            {
                throw new CycleDetectedException(path);
            }
        }
    }

    private static bool CheckCycleDfs(
        DependencyNode node,
        HashSet<string> visited,
        HashSet<string> inStack,
        List<string> path)
    {
        if (inStack.Contains(node.Id))
        {
            path.Add(node.Id);
            return true;
        }

        if (visited.Contains(node.Id)) return false;

        visited.Add(node.Id);
        inStack.Add(node.Id);
        path.Add(node.Id);

        foreach (var dependency in node.Dependencies)
        {
            if (CheckCycleDfs(dependency, visited, inStack, path))
            {
                return true;
            }
        }

        path.RemoveAt(path.Count - 1);
        inStack.Remove(node.Id);
        return false;
    }

    public IReadOnlyList<DependencyNode> GetTopologicalEvaluationOrder()
    {
        ValidateAcyclic();

        // Kahn's algorithm
        var inDegree = new Dictionary<DependencyNode, int>();
        foreach (var node in _nodes.Values)
        {
            inDegree[node] = node.Dependencies.Count;
        }

        var queue = new Queue<DependencyNode>(_nodes.Values.Where(n => inDegree[n] == 0));
        var result = new List<DependencyNode>();

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            result.Add(current);

            foreach (var dependent in current.Dependents)
            {
                inDegree[dependent]--;
                if (inDegree[dependent] == 0)
                {
                    queue.Enqueue(dependent);
                }
            }
        }

        if (result.Count != _nodes.Count)
        {
            throw new CycleDetectedException(["Cycle detected during topological sorting."]);
        }

        return result;
    }
}
