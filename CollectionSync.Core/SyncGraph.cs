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
}
