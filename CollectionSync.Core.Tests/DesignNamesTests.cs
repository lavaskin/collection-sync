using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class DesignNamesTests
{
    private static readonly Guid IdA = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid IdB = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid IdC = Guid.Parse("33333333-0000-0000-0000-000000000003");

    [Fact]
    public void BuildLabels_UniqueDisplayNames_ShowOnlyDisplayName()
    {
        List<GlamourerDesignEntry> designs =
        [
            new(IdA, "Sage Raid", "Raiding / Old Sage Path"),
            new(IdB, "Limsa Hoodie", "Casual / Limsa Hoodie"),
        ];

        var labels = DesignNames.BuildLabels(designs);

        Assert.Equal("Sage Raid", labels[IdA]);
        Assert.Equal("Limsa Hoodie", labels[IdB]);
    }

    [Fact]
    public void BuildLabels_DuplicateDisplayNames_AppendFullPathCaseInsensitively()
    {
        List<GlamourerDesignEntry> designs =
        [
            new(IdA, "Casual", "Main / Casual"),
            new(IdB, "casual", "Alts / Casual"),
            new(IdC, "Raid", "Raiding / Raid"),
        ];

        var labels = DesignNames.BuildLabels(designs);

        Assert.Equal("Casual (Main / Casual)", labels[IdA]);
        Assert.Equal("casual (Alts / Casual)", labels[IdB]);
        Assert.Equal("Raid", labels[IdC]);
    }

    [Fact]
    public void BuildLabels_DuplicateWhereFullPathEqualsDisplayName_DoesNotRepeatName()
    {
        List<GlamourerDesignEntry> designs =
        [
            new(IdA, "Casual", "Casual"),
            new(IdB, "Casual", "Alts / Casual"),
        ];

        var labels = DesignNames.BuildLabels(designs);

        Assert.Equal("Casual", labels[IdA]);
        Assert.Equal("Casual (Alts / Casual)", labels[IdB]);
    }

    [Fact]
    public void BuildLabels_BlankDisplayName_FallsBackToFullPathOrShortId()
    {
        List<GlamourerDesignEntry> designs =
        [
            new(IdA, "", "Folder / Legacy"),
            new(IdB, "   ", ""),
        ];

        var labels = DesignNames.BuildLabels(designs);

        Assert.Equal("Folder / Legacy", labels[IdA]);
        Assert.Equal("22222222", labels[IdB]);
    }

    [Fact]
    public void Resolve_FromListAndMap_MatchesAndFallsBackWhenMissing()
    {
        List<GlamourerDesignEntry> designs =
        [
            new(IdA, "Casual", "Main / Casual"),
            new(IdB, "Casual", "Alts / Casual"),
        ];
        var labels = DesignNames.BuildLabels(designs);

        Assert.Equal("Casual (Main / Casual)", DesignNames.Resolve(designs, IdA, "Old Name"));
        Assert.Equal("Casual (Main / Casual)", DesignNames.Resolve(labels, IdA, "Old Name"));
        Assert.Equal("Saved Name", DesignNames.Resolve(designs, IdC, "Saved Name"));
        Assert.Equal("Saved Name", DesignNames.Resolve(labels, IdC, "Saved Name"));
        Assert.Equal("33333333", DesignNames.Resolve(designs, IdC));
        Assert.Equal("33333333", DesignNames.Resolve(labels, IdC));
    }

    [Fact]
    public void Sort_OrdersByDisplayNameThenFullPath()
    {
        List<GlamourerDesignEntry> designs =
        [
            new(IdA, "Zebra", "A / Zebra"),
            new(IdB, "Alpha", "Z / Alpha"),
            new(IdC, "Alpha", "B / Alpha"),
        ];

        var sorted = DesignNames.Sort(designs);

        Assert.Equal([IdC, IdB, IdA], sorted.Select(d => d.Id));
    }

    [Theory]
    [InlineData("Sage", true)]
    [InlineData("raiding", true)]
    [InlineData("old path", true)]
    [InlineData("unrelated", false)]
    public void MatchesFilter_MatchesDisplayNameOrFullPath(string query, bool expected)
    {
        var design = new GlamourerDesignEntry(IdA, "Sage Raid", "Raiding / Old Path");

        Assert.Equal(expected, DesignNames.MatchesFilter(design, "Sage Raid", query));
    }
}
