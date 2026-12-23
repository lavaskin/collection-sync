using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class OptionRemapperTests
{
    [Theory]
    [InlineData("Rue Large / WC", "Rue Med / WC", new[] { "Rue Med / WC", "Rue Large / WC" })]
    [InlineData("Rue Lorge / WC", "Rue Med / WC", new[] { "Rue Med / WC", "Rue Lorge / WC" })]
    [InlineData("Yiggle - Large", "Yiggle - Medium", new[] { "Yiggle - Small", "Yiggle - Medium", "Yiggle - Large" })]
    [InlineData("Rue L\0\0", "Rue M", new[] { "Rue S", "Rue M", "Rue L\0\0" })]
    [InlineData("Large & Omoi", "Medium & Sayonara", new[] { "Large & Omoi", "Medium & Sayonara", "Small & Teacup" })]
    public void ChestLargeToMedium_RemapsExpectedVariants(string selected, string expected, string[] allOpts)
    {
        var rules = RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium);
        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Chest sizes"] = new(allOpts, IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Chest sizes"] = [selected],
        };

        var result = OptionRemapper.ComputeOverrides("TestMod", groups, src, rules, sourceEnabled: true);

        Assert.True(result.Overrides.TryGetValue("Chest sizes", out var mapped));
        Assert.Equal([expected], mapped);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void ChestLargeToMedium_SkipsNonChestGroups_ButAllowsExplicitChestOverride()
    {
        var rules = RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium);
        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Legs sizes"]   = new(["Neolithe L", "Neolithe M"], IsSingle: true),
            ["Bottom & Top"] = new(["Rue Large", "Rue Medium"], IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Legs sizes"]   = ["Neolithe L"],
            ["Bottom & Top"] = ["Rue Large"],
        };

        var result = OptionRemapper.ComputeOverrides("TestMod", groups, src, rules, sourceEnabled: true);

        Assert.False(result.Overrides.ContainsKey("Legs sizes"));
        Assert.Equal(["Rue Medium"], result.Overrides["Bottom & Top"]);
    }

    [Fact]
    public void ChestLargeToMedium_SkipsCombinedSizeOptions()
    {
        var rules = RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium);
        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Chest"] = new(["S/M/L", "M/L", "Medium"], IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Chest"] = ["M/L"],
        };

        var result = OptionRemapper.ComputeOverrides("TestMod", groups, src, rules, sourceEnabled: true);

        Assert.Empty(result.Overrides);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void SiblingGroups_SwapsActiveOptionToTargetGroup()
    {
        var rules = RemapPresets.CreateRules(RemapPreset.BodyBiboToTbse);
        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Bibo+"] = new(["None", "Jacket", "Shirt"], IsSingle: true),
            ["TBSE"]  = new(["None", "Jacket", "Shirt"], IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Bibo+"] = ["Jacket"],
            ["TBSE"]  = ["None"],
        };

        var result = OptionRemapper.ComputeOverrides("OutfitMod", groups, src, rules, sourceEnabled: true);

        Assert.Equal(["None"], result.Overrides["Bibo+"]);
        Assert.Equal(["Jacket"], result.Overrides["TBSE"]);
    }

    [Theory]
    [InlineData(RemapPreset.BodyBiboToYab, "Bibo+ Medium", "YAB Medium", new[] { "Bibo+ Medium", "YAB Medium" })]
    [InlineData(RemapPreset.BodyBiboToRue, "Bibo+ WC", "Rue+ WC", new[] { "Bibo+ WC", "Rue+ WC" })]
    [InlineData(RemapPreset.BodyBiboToTbse, "Bibo+ Top", "TBSE Top", new[] { "Bibo+ Top", "TBSE Top" })]
    [InlineData(RemapPreset.RaceMiqoteToAuRa, "Miqo'te Ears", "Au Ra Ears", new[] { "Miqo'te Ears", "Au Ra Ears" })]
    [InlineData(RemapPreset.RaceRaenToXaela, "Raen Scales", "Xaela Scales", new[] { "Raen Scales", "Xaela Scales" })]
    public void GenericPresets_RemapBodyAndRaceTokens(RemapPreset preset, string selected, string expected, string[] allOpts)
    {
        var rules = RemapPresets.CreateRules(preset);
        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Options"] = new(allOpts, IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Options"] = [selected],
        };

        var result = OptionRemapper.ComputeOverrides("TestMod", groups, src, rules, sourceEnabled: true);

        Assert.Equal([expected], result.Overrides["Options"]);
    }

    [Fact]
    public void StackedCustomRules_ComposesMultipleSubstitutionsSimultaneously()
    {
        var rules = new List<RemapRule>();
        rules.AddRange(RemapPresets.CreateRules(RemapPreset.RaceMiqoteToAuRa));
        rules.AddRange(RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium));

        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Top"] = new(["Miqo'te Large", "Au Ra Medium"], IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Top"] = ["Miqo'te Large"],
        };

        var result = OptionRemapper.ComputeOverrides("ComboMod", groups, src, rules, sourceEnabled: true);

        Assert.Equal(["Au Ra Medium"], result.Overrides["Top"]);
    }

    [Fact]
    public void GroupIncludeKeywords_LimitsRuleToMatchingGroups()
    {
        var rule = new RemapRule
        {
            Name = "Color swap on trim only",
            SourceTokens = ["Gold"],
            TargetTokens = ["Silver"],
            GroupIncludeKeywords = ["trim", "metal"],
        };

        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Metal Trim"]  = new(["Gold", "Silver"], IsSingle: true),
            ["Base Fabric"] = new(["Gold", "Silver"], IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Metal Trim"]  = ["Gold"],
            ["Base Fabric"] = ["Gold"],
        };

        var result = OptionRemapper.ComputeOverrides("DressMod", groups, src, [rule], sourceEnabled: true);

        Assert.Equal(["Silver"], result.Overrides["Metal Trim"]);
        Assert.False(result.Overrides.ContainsKey("Base Fabric"));
    }

    [Fact]
    public void MatchesAnySourceRule_DetectsSourceTokensAndIgnoresManualTargetChoice()
    {
        var rules = RemapPresets.CreateRules(RemapPreset.BodyBiboToYab);

        Assert.True(OptionRemapper.MatchesAnySourceRule(["Bibo+ Medium"], "Body", rules));
        Assert.False(OptionRemapper.MatchesAnySourceRule(["Rue+ Medium"], "Body", rules));
    }

    [Fact]
    public void UnmatchedSourceOption_EmitsWarningWhenEnabled()
    {
        var rules = RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium);
        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Chest"] = new(["Rue Large", "Rue Small"], IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Chest"] = ["Rue Large"],
        };

        var result = OptionRemapper.ComputeOverrides("OnlySmallMod", groups, src, rules, sourceEnabled: true);

        Assert.Empty(result.Overrides);
        Assert.Single(result.Warnings);
        Assert.Equal("OnlySmallMod", result.Warnings[0].ModDir);
    }

    [Fact]
    public void RemapPresets_AllChoicesHaveDisplayNamesAndValidRules()
    {
        foreach (var preset in RemapPresets.AllChoices)
        {
            Assert.False(string.IsNullOrWhiteSpace(RemapPresets.DisplayName(preset)));
            var compiled = OptionRemapper.CompileRules(RemapPresets.CreateRules(preset));
            if (preset is RemapPreset.MirrorOnly or RemapPreset.Custom)
                Assert.Empty(compiled);
            else
                Assert.NotEmpty(compiled);
        }
    }

    [Fact]
    public void TargetTokenContainingDollarSign_IsReplacedLiterally()
    {
        var rule = new RemapRule
        {
            Name = "Dollar literal",
            SourceTokens = ["Alpha"],
            TargetTokens = ["$&/$1"],
        };
        var groups = new Dictionary<string, ModGroupDefinition>
        {
            ["Variant"] = new(["Alpha Style", "$&/$1 Style"], IsSingle: true),
        };
        var src = new Dictionary<string, List<string>>
        {
            ["Variant"] = ["Alpha Style"],
        };

        var result = OptionRemapper.ComputeOverrides("TestMod", groups, src, [rule], sourceEnabled: true);

        Assert.Equal(["$&/$1 Style"], result.Overrides["Variant"]);
    }
}
