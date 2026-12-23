namespace CollectionSync.Core;

public readonly record struct SyncEdge<T>(T Pair, Guid SourceId, Guid TargetId);

public static class SyncGraph
{
    /// <summary>
    /// Resolves all downstream sync pairs reachable from a changed source collection in BFS order.
    /// Guards against cycles by skipping edges targeting any already-expanded source collection so
    /// chains like A -> B -> C propagate safely without writing back over upstream collections.
    /// </summary>
    public static List<T> ResolveDownstreamPairs<T>(Guid changedSourceId, IReadOnlyList<SyncEdge<T>> enabledEdges)
    {
        var orderedPairs = new List<T>();
        if (changedSourceId == Guid.Empty || enabledEdges.Count == 0)
            return orderedPairs;

        var queuedSources = new HashSet<Guid> { changedSourceId };
        var expandedSources = new HashSet<Guid>();
        var visitedEdgeIndices = new HashSet<int>();
        var queue = new Queue<Guid>();
        queue.Enqueue(changedSourceId);

        while (queue.Count > 0)
        {
            var currentSource = queue.Dequeue();
            expandedSources.Add(currentSource);

            for (var i = 0; i < enabledEdges.Count; i++)
            {
                var edge = enabledEdges[i];
                if (edge.SourceId != currentSource || edge.TargetId == Guid.Empty || edge.TargetId == edge.SourceId)
                    continue;
                if (expandedSources.Contains(edge.TargetId))
                    continue;
                if (!visitedEdgeIndices.Add(i))
                    continue;

                orderedPairs.Add(edge.Pair);
                if (queuedSources.Add(edge.TargetId))
                    queue.Enqueue(edge.TargetId);
            }
        }

        return orderedPairs;
    }

    /// <summary>
    /// Orders all enabled pairs so upstream pairs run before downstream ones (e.g. A -> B before B -> C),
    /// preserving original list order among independent pairs and falling back gracefully on cycles.
    /// </summary>
    public static List<T> ResolveExecutionOrder<T>(IReadOnlyList<SyncEdge<T>> enabledEdges)
    {
        var count = enabledEdges.Count;
        var ordered = new List<T>(count);
        if (count == 0)
            return ordered;

        var inDegree = new int[count];
        var dependents = new List<int>[count];
        for (var i = 0; i < count; i++)
            dependents[i] = [];

        for (var i = 0; i < count; i++)
        {
            var upstream = enabledEdges[i];
            if (upstream.SourceId == Guid.Empty || upstream.TargetId == Guid.Empty || upstream.SourceId == upstream.TargetId)
                continue;

            for (var j = 0; j < count; j++)
            {
                if (i == j)
                    continue;
                var downstream = enabledEdges[j];
                if (downstream.SourceId == upstream.TargetId)
                {
                    dependents[i].Add(j);
                    inDegree[j]++;
                }
            }
        }

        var emitted = new bool[count];
        var ready = new PriorityQueue<int, int>();
        for (var i = 0; i < count; i++)
        {
            if (inDegree[i] == 0)
                ready.Enqueue(i, i);
        }

        while (ready.Count > 0)
        {
            var idx = ready.Dequeue();
            if (emitted[idx])
                continue;

            emitted[idx] = true;
            ordered.Add(enabledEdges[idx].Pair);

            foreach (var next in dependents[idx])
            {
                inDegree[next]--;
                if (inDegree[next] == 0 && !emitted[next])
                    ready.Enqueue(next, next);
            }
        }

        // Append any remaining cycle members in original order.
        for (var i = 0; i < count; i++)
        {
            if (!emitted[i])
                ordered.Add(enabledEdges[i].Pair);
        }

        return ordered;
    }
}
