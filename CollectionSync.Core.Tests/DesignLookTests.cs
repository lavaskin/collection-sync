using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class DesignLookTests
{
    private static DesignLook Look(Dictionary<string, int>? customizations = null, Dictionary<string, ulong>? items = null)
        => new(customizations ?? [], items ?? []);

    [Theory]
    [InlineData(100, true)]
    [InlineData(200, false)]
    public void Matches_OutfitOnlyDesign_ComparesGear(ulong wornBody, bool expected)
    {
        var outfit = Look(new() { ["BodyType"] = 1 }, new() { ["Body"] = 100 });
        var state  = Look(
            new() { ["BodyType"] = 1, ["Clan"] = 7, ["Height"] = 50 },
            new() { ["Body"] = wornBody, ["Legs"] = 300 });

        Assert.Equal(expected, outfit.Matches(state, ignoreHairAndMakeup: true));
    }

    [Fact]
    public void Matches_CustomizationsAllEqual_IgnoresGear()
    {
        var design = Look(new() { ["Clan"] = 7, ["Height"] = 50 }, new() { ["Body"] = 100 });
        var state  = Look(new() { ["Clan"] = 7, ["Height"] = 50, ["Face"] = 2 }, new() { ["Body"] = 200 });

        Assert.True(design.Matches(state, ignoreHairAndMakeup: true));
    }

    [Fact]
    public void Matches_OneCustomizationDiffers_IsFalseEvenWithSameGear()
    {
        var design = Look(new() { ["Clan"] = 7, ["Height"] = 50 }, new() { ["Body"] = 100 });
        var state  = Look(new() { ["Clan"] = 7, ["Height"] = 51 }, new() { ["Body"] = 100 });

        Assert.False(design.Matches(state, ignoreHairAndMakeup: true));
    }

    [Theory]
    [InlineData("Hairstyle")]
    [InlineData("HairColor")]
    [InlineData("FacePaint")]
    [InlineData("LipColor")]
    public void Matches_HairAndMakeup_CountOnlyWhenNotIgnored(string field)
    {
        var design = Look(new() { ["Clan"] = 7, [field] = 1 });
        var state  = Look(new() { ["Clan"] = 7, [field] = 2 });

        Assert.True(design.Matches(state, ignoreHairAndMakeup: true));
        Assert.False(design.Matches(state, ignoreHairAndMakeup: false));
    }

    [Theory]
    [InlineData("BodyType")]
    [InlineData("Race")]
    [InlineData("Wetness")]
    public void Matches_FieldsThatNeverCount_AreIgnored(string field)
    {
        var design = Look(new() { ["Clan"] = 7, [field] = 1 });
        var state  = Look(new() { ["Clan"] = 7, [field] = 2 });

        Assert.True(design.Matches(state, ignoreHairAndMakeup: false));
    }

    [Fact]
    public void Matches_DesignThatAppliesNothing_IsFalse()
    {
        var empty = Look(new() { ["BodyType"] = 1 });
        var state = Look(new() { ["BodyType"] = 1 }, new() { ["Body"] = 100 });

        Assert.False(empty.Matches(state, ignoreHairAndMakeup: true));
    }

    [Fact]
    public void Matches_FieldTheOtherDoesNotHave_IsFalse()
    {
        var design = Look(new() { ["Clan"] = 7, ["Height"] = 50 });
        var other  = Look(new() { ["Clan"] = 7 });

        Assert.False(design.Matches(other, ignoreHairAndMakeup: true));
        Assert.True(other.Matches(design, ignoreHairAndMakeup: true));
    }
}
