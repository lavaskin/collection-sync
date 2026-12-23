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

        var edges = new List<SyncEdge<string>>
        {
            new("A->B", a, b),
            new("B->C", b, c),
        };

        var order = SyncGraph.ResolveDownstreamPairs(a, edges);

        Assert.Equal(["A->B", "B->C"], order);
    }

    [Fact]
    public void ResolveDownstreamPairs_HandlesFanOutDiamondAndDownstream()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();
        var e = Guid.NewGuid();

        var edges = new List<SyncEdge<string>>
        {
            new("A->B", a, b),
            new("A->C", a, c),
            new("B->D", b, d),
            new("C->D", c, d),
            new("D->E", d, e),
        };

        var order = SyncGraph.ResolveDownstreamPairs(a, edges);

        Assert.Equal(["A->B", "A->C", "B->D", "C->D", "D->E"], order);
    }

    [Fact]
    public void ResolveDownstreamPairs_StopsCyclesWithoutOverwritingOrigin()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        var edges = new List<SyncEdge<string>>
        {
            new("A->B", a, b),
            new("B->C", b, c),
            new("C->A", c, a),
        };

        var order = SyncGraph.ResolveDownstreamPairs(a, edges);

        Assert.Equal(["A->B", "B->C"], order);
    }

    [Fact]
    public void ResolveDownstreamPairs_StopsTwoWayAndLollipopCycles()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        var twoWay = new List<SyncEdge<string>>
        {
            new("A->B", a, b),
            new("B->A", b, a),
        };

        Assert.Equal(["A->B"], SyncGraph.ResolveDownstreamPairs(a, twoWay));

        var lollipop = new List<SyncEdge<string>>
        {
            new("A->B", a, b),
            new("B->C", b, c),
            new("C->B", c, b),
        };

        Assert.Equal(["A->B", "B->C"], SyncGraph.ResolveDownstreamPairs(a, lollipop));
    }

    [Fact]
    public void ResolveExecutionOrder_OrdersUpstreamBeforeDownstreamRegardlessOfListOrder()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();

        var edges = new List<SyncEdge<string>>
        {
            new("B->C", b, c),
            new("A->B", a, b),
            new("C->D", c, d),
        };

        var order = SyncGraph.ResolveExecutionOrder(edges);

        Assert.Equal(["A->B", "B->C", "C->D"], order);
    }

    [Fact]
    public void ResolveExecutionOrder_HandlesCyclesGracefully()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var edges = new List<SyncEdge<string>>
        {
            new("A->B", a, b),
            new("B->A", b, a),
        };

        var order = SyncGraph.ResolveExecutionOrder(edges);

        Assert.Equal(["A->B", "B->A"], order);
    }
}
