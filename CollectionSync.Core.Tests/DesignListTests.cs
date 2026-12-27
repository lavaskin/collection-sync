using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class DesignListTests
{
    private static readonly Guid IdA = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid IdB = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid IdC = Guid.Parse("33333333-0000-0000-0000-000000000003");

    [Fact]
    public void Label_UniqueDisplayNames_ShowOnlyDisplayName()
    {
        var designs = new DesignList(
        [
            new(IdA, "Sage Raid", "Raiding / Old Sage Path"),
            new(IdB, "Limsa Hoodie", "Casual / Limsa Hoodie"),
        ]);

        Assert.Equal("Sage Raid", designs.Label(IdA));
        Assert.Equal("Limsa Hoodie", designs.Label(IdB));
    }

    [Fact]
    public void Label_DuplicateDisplayNames_AppendFullPathCaseInsensitively()
    {
        var designs = new DesignList(
        [
            new(IdA, "Casual", "Main / Casual"),
            new(IdB, "casual", "Alts / Casual"),
            new(IdC, "Raid", "Raiding / Raid"),
        ]);

        Assert.Equal("Casual (Main / Casual)", designs.Label(IdA));
        Assert.Equal("casual (Alts / Casual)", designs.Label(IdB));
        Assert.Equal("Raid", designs.Label(IdC));
    }

    [Fact]
    public void Label_DuplicateWhereFullPathIsBlankOrTheDisplayName_ShowsOnlyDisplayName()
    {
        var designs = new DesignList(
        [
            new(IdA, "Casual", "Casual"),
            new(IdB, "Casual", "Alts / Casual"),
            new(IdC, "Casual", ""),
        ]);

        Assert.Equal("Casual", designs.Label(IdA));
        Assert.Equal("Casual (Alts / Casual)", designs.Label(IdB));
        Assert.Equal("Casual", designs.Label(IdC));
    }

    [Fact]
    public void Label_BlankDisplayName_FallsBackToFullPathOrShortId()
    {
        var designs = new DesignList(
        [
            new(IdA, "", "Folder / Legacy"),
            new(IdB, "   ", ""),
        ]);

        Assert.Equal("Folder / Legacy", designs.Label(IdA));
        Assert.Equal("22222222", designs.Label(IdB));
    }

    [Fact]
    public void Label_SavedName_IsUsedOnlyWhenTheDesignIsMissing()
    {
        var designs = new DesignList([new(IdA, "Casual", "Main / Casual")]);

        Assert.Equal("Casual", designs.Label(IdA, "Old Name"));
        Assert.Equal("Saved Name", designs.Label(IdC, "Saved Name"));
        Assert.Equal("33333333", designs.Label(IdC, " "));
        Assert.Equal("33333333", designs.Label(IdC));
    }

    [Fact]
    public void Designs_AreOrderedByDisplayNameThenFullPath()
    {
        var designs = new DesignList(
        [
            new(IdA, "Zebra", "A / Zebra"),
            new(IdB, "alpha", "Z / Alpha"),
            new(IdC, "Alpha", "B / Alpha"),
        ]);

        Assert.Equal([IdC, IdB, IdA], designs.Designs.Select(d => d.Id));
        Assert.Equal([IdC, IdB, IdA], designs.Ids);
    }

    [Theory]
    [InlineData("Sage", true)]
    [InlineData("raiding", true)]
    [InlineData("old path", true)]
    [InlineData("raid (raiding", true)]
    [InlineData("unrelated", false)]
    public void Matches_FindsDisplayNameFullPathOrLabel(string query, bool expected)
    {
        var design  = new GlamourerDesignEntry(IdA, "Sage Raid", "Raiding / Old Path");
        var designs = new DesignList([design, new(IdB, "Sage Raid", "Alts / Sage Raid")]);

        Assert.Equal(expected, designs.Matches(design, query));
    }
}
