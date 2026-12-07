namespace DIY.NDepend.Core.Algorithms;

/// <summary>
/// Tarjan Strongly Connected Components + Kahn topological layering helper.
/// </summary>
public static class TarjanScc
{
    public static IReadOnlyList<IReadOnlyList<T>> FindStronglyConnectedComponents<T>(
        IEnumerable<T> nodes,
        Func<T, IEnumerable<T>> getOutgoing)
        where T : notnull
    {
        var nodeList = nodes.ToList();
        var nodeSet = new HashSet<T>(nodeList);
        var index = 0;
        var indices = new Dictionary<T, int>(nodeList.Count);
        var lowLink = new Dictionary<T, int>(nodeList.Count);
        var onStack = new HashSet<T>();
        var stack = new Stack<T>();
        var sccs = new List<IReadOnlyList<T>>();

        void StrongConnect(T v)
        {
            indices[v] = index;
            lowLink[v] = index;
            index++;
            stack.Push(v);
            onStack.Add(v);

            foreach (var w in getOutgoing(v))
            {
                if (!nodeSet.Contains(w)) continue;
                if (!indices.TryGetValue(w, out var wIdx))
                {
                    StrongConnect(w);
                    lowLink[v] = Math.Min(lowLink[v], lowLink[w]);
                }
                else if (onStack.Contains(w))
                {
                    lowLink[v] = Math.Min(lowLink[v], wIdx);
                }
            }

            if (lowLink[v] == indices[v])
            {
                var component = new List<T>();
                while (true)
                {
                    var w = stack.Pop();
                    onStack.Remove(w);
                    component.Add(w);
                    if (EqualityComparer<T>.Default.Equals(w, v)) break;
                }
                sccs.Add(component);
            }
        }

        foreach (var node in nodeList)
        {
            if (!indices.ContainsKey(node))
            {
                StrongConnect(node);
            }
        }

        return sccs;
    }

    public static IReadOnlyList<IReadOnlyList<T>> FindCycles<T>(
        IEnumerable<T> nodes,
        Func<T, IEnumerable<T>> getOutgoing)
        where T : notnull
    {
        var sccs = FindStronglyConnectedComponents(nodes, getOutgoing);
        var cycles = new List<IReadOnlyList<T>>();
        foreach (var scc in sccs)
        {
            if (scc.Count > 1)
            {
                cycles.Add(scc);
            }
            else if (scc.Count == 1)
            {
                var single = scc[0];
                if (getOutgoing(single).Any(x => EqualityComparer<T>.Default.Equals(x, single)))
                {
                    cycles.Add(scc);
                }
            }
        }
        return cycles;
    }

    /// <summary>
    /// Computes topological levels (0 = leaf with no outgoing dependencies within the node set)
    /// and optional topological build order (empty if cycle exists).
    /// </summary>
    public static (Dictionary<T, int?> Levels, List<T> TopologicalOrder, bool HasCycle) ComputeLevelsAndBuildOrder<T>(
        IReadOnlyList<T> nodes,
        Func<T, IEnumerable<T>> getOutgoing)
        where T : notnull
    {
        var nodeSet = new HashSet<T>(nodes);
        var outgoing = new Dictionary<T, HashSet<T>>(nodes.Count);
        var incoming = new Dictionary<T, HashSet<T>>(nodes.Count);

        foreach (var n in nodes)
        {
            outgoing[n] = [];
            incoming[n] = [];
        }

        foreach (var n in nodes)
        {
            foreach (var target in getOutgoing(n))
            {
                if (!nodeSet.Contains(target) || EqualityComparer<T>.Default.Equals(n, target)) continue;
                if (outgoing[n].Add(target))
                {
                    incoming[target].Add(n);
                }
            }
        }

        // Compute build order via Kahn's algorithm on dependency graph (leaves first)
        var outDegree = nodes.ToDictionary(n => n, n => outgoing[n].Count);
        var levels = nodes.ToDictionary(n => n, _ => (int?)null);
        var currentLayer = nodes.Where(n => outDegree[n] == 0).ToList();
        var order = new List<T>(nodes.Count);
        var level = 0;

        while (currentLayer.Count > 0)
        {
            var nextLayer = new List<T>();
            foreach (var n in currentLayer)
            {
                levels[n] = level;
                order.Add(n);
                foreach (var dependent in incoming[n])
                {
                    outDegree[dependent]--;
                    if (outDegree[dependent] == 0)
                    {
                        nextLayer.Add(dependent);
                    }
                }
            }
            currentLayer = nextLayer;
            level++;
        }

        var hasCycle = order.Count < nodes.Count;
        return (levels, hasCycle ? [] : order, hasCycle);
    }
}
