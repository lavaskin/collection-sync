namespace CollectionSync.Core;

public readonly record struct SyncEdge(int PairIndex, Guid SourceId, Guid TargetId);

public static class SyncGraph
{
    /// <summary>
    /// Resolves all downstream sync pairs reachable from a changed source collection in BFS order,
    /// guarding against cycles so chains like A -> B -> C propagate safely without looping.
    /// </summary>
    public static List<int> ResolveDownstreamPairs(Guid changedSourceId, IReadOnlyList<SyncEdge> enabledEdges)
    {
        var orderedPairs = new List<int>();
        if (changedSourceId == Guid.Empty || enabledEdges.Count == 0)
            return orderedPairs;

        var visitedSources = new HashSet<Guid> { changedSourceId };
        var visitedEdges = new HashSet<int>();
        var queue = new Queue<Guid>();
        queue.Enqueue(changedSourceId);

        while (queue.Count > 0)
        {
            var currentSource = queue.Dequeue();
            foreach (var edge in enabledEdges)
            {
                if (edge.SourceId != currentSource || edge.TargetId == Guid.Empty || edge.TargetId == edge.SourceId)
                    continue;
                if (!visitedEdges.Add(edge.PairIndex))
                    continue;

                orderedPairs.Add(edge.PairIndex);
                if (visitedSources.Add(edge.TargetId))
                    queue.Enqueue(edge.TargetId);
            }
        }

        return orderedPairs;
    }
}
