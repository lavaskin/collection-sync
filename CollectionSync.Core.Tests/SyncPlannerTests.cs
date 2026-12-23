using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class SyncPlannerTests
{
    private static readonly SyncScopeOptions DefaultScope = new(
        SyncEnabled: true,
        SyncPriority: true,
        SyncOptions: true,
        AutoRemapNewMods: true,
        ForceRemapOnSync: false);

    private static IReadOnlyDictionary<string, ModGroupDefinition> ChestGroups()
        => new Dictionary<string, ModGroupDefinition>
        {
            ["Chest"] = new(["Rue Large", "Rue Medium", "Rue Small"], IsSingle: true),
            ["Color"] = new(["Black", "White"], IsSingle: true),
        };

    [Fact]
    public void UnsetInSourceAndTarget_DoesNotQueryGroupsOrEmitChanges()
    {
        var queried = false;
        var plan = SyncPlanner.PlanModSync(
            "SomeMod",
            DefaultScope,
            [],
            srcEffective: null,
            srcOwn: null,
            tgtOwn: null,
            tgtEffective: null,
            () =>
            {
                queried = true;
                return ChestGroups();
            });

        Assert.False(queried);
        Assert.False(plan.HasChanges);
        Assert.Null(plan.DetailSummary);
    }

    [Fact]
    public void UnsetInSource_DisablesEnabledTargetOnlyWhenSyncEnabledIsTrue()
    {
        var tgtOwn = new ModSettingSnapshot(Enabled: true, Priority: 0, Settings: [], Inherited: false);

        var disablePlan = SyncPlanner.PlanModSync(
            "SomeMod", DefaultScope, [], null, null, tgtOwn, tgtOwn, ChestGroups());

        Assert.True(disablePlan.HasChanges);
        Assert.Equal(false, disablePlan.SetEnabled);
        Assert.Contains("True -> False", disablePlan.DetailSummary);

        var skipScope = DefaultScope with { SyncEnabled = false };
        var skipPlan = SyncPlanner.PlanModSync(
            "SomeMod", skipScope, [], null, null, tgtOwn, tgtOwn, ChestGroups());

        Assert.False(skipPlan.HasChanges);
    }

    [Fact]
    public void InheritedTarget_WithNoRemap_StaysInherited()
    {
        var settings = new Dictionary<string, List<string>> { ["Color"] = ["Black"] };
        var src = new ModSettingSnapshot(true, 5, settings, Inherited: false);
        var tgtEff = new ModSettingSnapshot(true, 5, new Dictionary<string, List<string>> { ["Color"] = ["Black"] }, Inherited: true);
        var rules = OptionRemapper.CompileRules(RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium));

        var plan = SyncPlanner.PlanModSync("ColorMod", DefaultScope, rules, src, src, tgtOwn: null, tgtEff, ChestGroups());

        Assert.False(plan.HasChanges);
    }

    [Fact]
    public void InheritedTarget_WithRemap_WritesOnlyRemappedGroups()
    {
        var srcSettings = new Dictionary<string, List<string>>
        {
            ["Chest"] = ["Rue Large"],
            ["Color"] = ["Black"],
        };
        var src = new ModSettingSnapshot(true, 3, srcSettings, Inherited: false);
        var tgtEff = new ModSettingSnapshot(true, 3, new Dictionary<string, List<string>>(srcSettings), Inherited: true);
        var rules = OptionRemapper.CompileRules(RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium));

        var plan = SyncPlanner.PlanModSync("OutfitMod", DefaultScope, rules, src, src, tgtOwn: null, tgtEff, ChestGroups());

        Assert.True(plan.HasChanges);
        Assert.Null(plan.SetEnabled);
        Assert.Null(plan.SetPriority);
        var update = Assert.Single(plan.GroupUpdates);
        Assert.Equal("Chest", update.GroupName);
        Assert.Equal(["Rue Medium"], update.Options);
    }

    [Fact]
    public void NewTargetMod_WithoutInheritance_RespectsScopeTogglesAndAutoRemap()
    {
        var srcSettings = new Dictionary<string, List<string>>
        {
            ["Chest"] = ["Rue Large"],
            ["Color"] = ["White"],
        };
        var src = new ModSettingSnapshot(true, 10, srcSettings, Inherited: false);
        var rules = OptionRemapper.CompileRules(RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium));

        var noAutoRemap = DefaultScope with { AutoRemapNewMods = false, SyncPriority = false };
        var plan = SyncPlanner.PlanModSync("OutfitMod", noAutoRemap, rules, src, src, tgtOwn: null, tgtEffective: null, ChestGroups());

        Assert.Equal(true, plan.SetEnabled);
        Assert.Null(plan.SetPriority);
        Assert.Contains(plan.GroupUpdates, u => u.GroupName == "Chest" && u.Options.SequenceEqual(["Rue Large"]));
        Assert.Contains(plan.GroupUpdates, u => u.GroupName == "Color" && u.Options.SequenceEqual(["White"]));
    }

    [Fact]
    public void ExistingTargetMod_PreservesManualNonSourceChoiceUnlessForced()
    {
        var src = new ModSettingSnapshot(true, 0, new Dictionary<string, List<string>>
        {
            ["Chest"] = ["Rue Large"],
            ["Color"] = ["Black"],
        }, Inherited: false);
        var tgt = new ModSettingSnapshot(true, 0, new Dictionary<string, List<string>>
        {
            ["Chest"] = ["Rue Small"], // Manual non-source choice in Target
            ["Color"] = ["Black"],
        }, Inherited: false);
        var rules = OptionRemapper.CompileRules(RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium));

        var preservedPlan = SyncPlanner.PlanModSync("OutfitMod", DefaultScope, rules, src, src, tgt, tgt, ChestGroups());
        Assert.False(preservedPlan.HasChanges);

        var forcedScope = DefaultScope with { ForceRemapOnSync = true };
        var forcedPlan = SyncPlanner.PlanModSync("OutfitMod", forcedScope, rules, src, src, tgt, tgt, ChestGroups());
        Assert.True(forcedPlan.HasChanges);
        var update = Assert.Single(forcedPlan.GroupUpdates);
        Assert.Equal("Chest", update.GroupName);
        Assert.Equal(["Rue Medium"], update.Options);
    }

    [Fact]
    public void ExistingTargetMod_RemapsWhenTargetStillHasSourceOption()
    {
        var src = new ModSettingSnapshot(true, 2, new Dictionary<string, List<string>>
        {
            ["Chest"] = ["Rue Large"],
            ["Color"] = ["White"],
        }, Inherited: false);
        var tgt = new ModSettingSnapshot(false, 0, new Dictionary<string, List<string>>
        {
            ["Chest"] = ["Rue Large"],
            ["Color"] = ["Black"],
        }, Inherited: false);
        var rules = OptionRemapper.CompileRules(RemapPresets.CreateRules(RemapPreset.ChestLargeToMedium));

        var plan = SyncPlanner.PlanModSync("OutfitMod", DefaultScope, rules, src, src, tgt, tgt, ChestGroups());

        Assert.Equal(true, plan.SetEnabled);
        Assert.Equal(2, plan.SetPriority);
        Assert.Contains(plan.GroupUpdates, u => u.GroupName == "Chest" && u.Options.SequenceEqual(["Rue Medium"]));
        Assert.Contains(plan.GroupUpdates, u => u.GroupName == "Color" && u.Options.SequenceEqual(["White"]));
    }
}
