using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class DesignLookalikesTests
{
    private const int Raen   = 11;
    private const int Female = 1;

    private static readonly Guid DesignA = Guid.NewGuid();
    private static readonly Guid DesignB = Guid.NewGuid();
    private static readonly Guid Col1    = Guid.NewGuid();
    private static readonly Guid Col2    = Guid.NewGuid();

    private static DesignLook Character(int height = 50, int hair = 1, ulong body = 100)
        => new(
            new Dictionary<string, int>
            {
                ["BodyType"] = 1, ["Clan"] = Raen, ["Gender"] = Female, ["Height"] = height, ["Hairstyle"] = hair,
            },
            new Dictionary<string, ulong> { ["Body"] = body });

    private static DesignLook Outfit(ulong body = 100)
        => new(new Dictionary<string, int> { ["BodyType"] = 1 }, new Dictionary<string, ulong> { ["Body"] = body });

    private static SwitcherRules Rules(
        DesignRule[] designRules,
        RaceRule[]? raceRules = null,
        Guid fallback = default,
        bool ignoreHair = true)
        => new(designRules, raceRules ?? [], fallback, ignoreHair);

    private static Dictionary<int, RuleLookalikes> Find(
        SwitcherRules rules,
        DesignLook a,
        DesignLook b,
        int? clan = null,
        int? gender = null)
        => DesignLookalikes.Find(
            rules,
            [DesignA, DesignB],
            new Dictionary<Guid, DesignLook> { [DesignA] = a, [DesignB] = b },
            clan,
            gender);

    [Fact]
    public void Find_ExactCopyWithNoCollectionOfItsOwn_IsReported()
    {
        var found = Find(Rules([new(true, DesignA, Col1)]), Character(), Character());

        var lookalikes = Assert.Single(found);
        Assert.Equal(0, lookalikes.Key);
        Assert.Equal([DesignB], lookalikes.Value.DesignIds);
        Assert.False(lookalikes.Value.EarlierRuleWins);
        Assert.False(lookalikes.Value.MatchedByGear);
    }

    [Fact]
    public void Find_DifferentHeight_IsNotReported()
        => Assert.Empty(Find(Rules([new(true, DesignA, Col1)]), Character(height: 50), Character(height: 51)));

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Find_DifferentHair_IsReportedOnlyWhenIgnored(bool ignoreHair, int expected)
        => Assert.Equal(
            expected,
            Find(Rules([new(true, DesignA, Col1)], ignoreHair: ignoreHair), Character(hair: 1), Character(hair: 2)).Count);

    [Fact]
    public void Find_CopiesWithRulesForDifferentCollections_WarnsBothAndSaysWhichRuleWins()
    {
        var found = Find(Rules([new(true, DesignA, Col1), new(true, DesignB, Col2)]), Character(), Character());

        Assert.Equal([DesignB], found[0].DesignIds);
        Assert.False(found[0].EarlierRuleWins);
        Assert.Equal([DesignA], found[1].DesignIds);
        Assert.True(found[1].EarlierRuleWins);
    }

    [Fact]
    public void Find_CopyWithRuleForSameCollection_IsNotReported()
        => Assert.Empty(Find(Rules([new(true, DesignA, Col1), new(true, DesignB, Col1)]), Character(), Character()));

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void Find_DisabledOrIncompleteRule_GetsNoWarning(bool enabled, bool hasDesign, bool hasCollection)
    {
        var rule = new DesignRule(enabled, hasDesign ? DesignA : Guid.Empty, hasCollection ? Col1 : Guid.Empty);

        Assert.Empty(Find(Rules([rule]), Character(), Character()));
    }

    [Fact]
    public void Find_LookalikesOwnDisabledRule_DoesNotDecideItsCollection()
    {
        var found = Find(Rules([new(true, DesignA, Col1), new(false, DesignB, Col1)]), Character(), Character());

        Assert.Equal([0], found.Keys);
    }

    [Fact]
    public void Find_LookalikeLedByRaceRule_ComparesThatCollectionBeforeTheFallback()
    {
        DesignRule[] rule = [new(true, DesignA, Col1)];

        Assert.Empty(Find(
            Rules(rule, [new(true, RaceMatchTarget.AllAuRa, GenderFilter.Female, Col1)], fallback: Col2),
            Character(), Character()));
        Assert.Single(Find(
            Rules(rule, [new(true, RaceMatchTarget.AllAuRa, GenderFilter.Female, Col2)], fallback: Col1),
            Character(), Character()));
    }

    [Fact]
    public void Find_RaceRulesThatDoNotApply_FallThroughToTheFallback()
    {
        RaceRule[] raceRules =
        [
            new(false, RaceMatchTarget.AllAuRa,  GenderFilter.Any,  Col2),
            new(true,  RaceMatchTarget.AllAuRa,  GenderFilter.Male, Col2),
            new(true,  RaceMatchTarget.AllViera, GenderFilter.Any,  Col2),
            new(true,  RaceMatchTarget.AllAuRa,  GenderFilter.Any,  Guid.Empty),
        ];

        Assert.Empty(Find(Rules([new(true, DesignA, Col1)], raceRules, fallback: Col1), Character(), Character()));
    }

    [Theory]
    [InlineData(Raen, 0)]
    [InlineData(7, 1)]
    [InlineData(null, 1)]
    public void Find_OutfitLookalike_UsesTheCharactersOwnRace(int? currentClan, int expected)
    {
        var rules = Rules(
            [new(true, DesignA, Col1)],
            [new(true, RaceMatchTarget.AllAuRa, GenderFilter.Female, Col1)]);

        var found = Find(rules, Outfit(), Outfit(), currentClan, Female);

        Assert.Equal(expected, found.Count);
        Assert.All(found.Values, l => Assert.True(l.MatchedByGear));
    }

    [Fact]
    public void Find_OutfitWithDifferentGear_IsNotReported()
        => Assert.Empty(Find(Rules([new(true, DesignA, Col1)]), Outfit(body: 100), Outfit(body: 200)));

    [Fact]
    public void Find_OutfitWornByACharacterDesign_IsReportedUnlessAnEarlierRuleTellsThemApart()
    {
        var outfitFirst    = Rules([new(true, DesignA, Col1), new(true, DesignB, Col2)]);
        var characterFirst = Rules([new(true, DesignB, Col2), new(true, DesignA, Col1)]);

        Assert.Equal([0], Find(outfitFirst, Outfit(), Character()).Keys);
        Assert.Empty(Find(characterFirst, Outfit(), Character()));
    }

    [Fact]
    public void Find_EarlierRuleCatchesOnlyTheRulesOwnDesign_ReportsTheCopyLeftOnThisRule()
    {
        var outfit = Guid.NewGuid();
        var rules  = Rules([new(true, outfit, Col1), new(true, DesignA, Col2)]);
        var looks  = new Dictionary<Guid, DesignLook>
        {
            [outfit]  = Outfit(body: 100),
            [DesignA] = Character(body: 100),
            [DesignB] = Character(body: 200),
        };

        var found = DesignLookalikes.Find(rules, [outfit, DesignA, DesignB], looks, null, null);

        Assert.Empty(found[1].DesignIds);
        Assert.Equal([DesignB], found[1].CaughtDesignIds);
        Assert.True(found[1].EarlierRuleWins);
    }

    [Fact]
    public void Find_CopyLeftOnThisRuleThatShouldUseItsCollection_IsNotReported()
    {
        var outfit = Guid.NewGuid();
        var rules  = Rules([new(true, outfit, Col1), new(true, DesignA, Col2)], fallback: Col2);
        var looks  = new Dictionary<Guid, DesignLook>
        {
            [outfit]  = Outfit(body: 100),
            [DesignA] = Character(body: 100),
            [DesignB] = Character(body: 200),
        };

        Assert.DoesNotContain(1, DesignLookalikes.Find(rules, [outfit, DesignA, DesignB], looks, null, null).Keys);
    }

    [Fact]
    public void Find_DesignThatCouldNotBeRead_IsSkipped()
    {
        var rules = Rules([new(true, DesignA, Col1), new(true, DesignB, Col2)]);
        var looks = new Dictionary<Guid, DesignLook> { [DesignA] = Character() };

        Assert.Empty(DesignLookalikes.Find(rules, [DesignA, DesignB], looks, null, null));
    }

    [Fact]
    public void Find_SeveralLookalikes_KeepsTheGivenOrder()
    {
        var copies = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
        var looks  = copies.Append(DesignA).ToDictionary(id => id, _ => Character());

        var found = DesignLookalikes.Find(Rules([new(true, DesignA, Col1)]), [.. copies, DesignA], looks, null, null);

        Assert.Equal(copies, found[0].DesignIds);
    }

    [Theory]
    [InlineData("A", "A")]
    [InlineData("A and B", "A", "B")]
    [InlineData("A, B and C", "A", "B", "C")]
    [InlineData("A, B, C and 2 more", "A", "B", "C", "D", "E")]
    public void JoinNames_CutsToThreeAndACount(string expected, params string[] names)
        => Assert.Equal(expected, DesignLookalikes.JoinNames(names));
}
