using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class SyncGraphTests
{
    [Fact]
    public void ResolveDownstreamPairs_PropagatesThroughChainInOrder()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        var edges = new List<SyncEdge>
        {
            new(0, a, b),
            new(1, b, c),
        };

        var order = SyncGraph.ResolveDownstreamPairs(a, edges);

        Assert.Equal([0, 1], order);
    }

    [Fact]
    public void ResolveDownstreamPairs_HandlesFanOutAndDiamond()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();

        var edges = new List<SyncEdge>
        {
            new(0, a, b),
            new(1, a, c),
            new(2, b, d),
            new(3, c, d),
        };

        var order = SyncGraph.ResolveDownstreamPairs(a, edges);

        Assert.Equal([0, 1, 2, 3], order);
    }

    [Fact]
    public void ResolveDownstreamPairs_StopsCyclesWithoutLooping()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        var edges = new List<SyncEdge>
        {
            new(0, a, b),
            new(1, b, c),
            new(2, c, a),
        };

        var order = SyncGraph.ResolveDownstreamPairs(a, edges);

        Assert.Equal([0, 1, 2], order);
    }
}
