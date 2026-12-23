namespace CollectionSync.Core;

public enum RemapPreset
{
    MirrorOnly          = 0,
    ChestLargeToMedium  = 1,
    ChestMediumToLarge  = 2,
    ChestLargeToSmall   = 3,
    ChestSmallToLarge   = 4,
    ChestMediumToSmall  = 5,
    ChestSmallToMedium  = 6,
    BodyBiboToYab       = 10,
    BodyBiboToRue       = 11,
    BodyBiboToTbse      = 12,
    BodyYabToRue        = 13,
    BodyRueToYab        = 14,
    RaceMiqoteToAuRa    = 20,
    RaceAuRaToMiqote    = 21,
    RaceRaenToXaela     = 22,
    RaceXaelaToRaen     = 23,
    Custom              = 100,
}

public sealed class RemapRule
{
    public bool         Enabled                      { get; set; } = true;
    public string       Name                         { get; set; } = string.Empty;
    public List<string> SourceTokens                 { get; set; } = [];
    public List<string> TargetTokens                 { get; set; } = [];
    public List<string> GroupIncludeKeywords         { get; set; } = [];
    public List<string> GroupExcludeKeywords         { get; set; } = [];
    public List<string> GroupExcludeOverrideKeywords { get; set; } = [];
    public List<string> PreservedQualifiers          { get; set; } = [];
    public List<string> ExclusiveQualifiers          { get; set; } = [];
    public bool         MatchSiblingGroups           { get; set; } = true;
    public bool         AllowCompoundFallback        { get; set; } = true;
    public bool         SkipCombinedSizeTokens       { get; set; } = false;
    public bool         WarnOnUnmatchedSource        { get; set; } = true;

    public RemapRule Clone()
        => new()
        {
            Enabled                      = Enabled,
            Name                         = Name,
            SourceTokens                 = [.. SourceTokens],
            TargetTokens                 = [.. TargetTokens],
            GroupIncludeKeywords         = [.. GroupIncludeKeywords],
            GroupExcludeKeywords         = [.. GroupExcludeKeywords],
            GroupExcludeOverrideKeywords = [.. GroupExcludeOverrideKeywords],
            PreservedQualifiers          = [.. PreservedQualifiers],
            ExclusiveQualifiers          = [.. ExclusiveQualifiers],
            MatchSiblingGroups           = MatchSiblingGroups,
            AllowCompoundFallback        = AllowCompoundFallback,
            SkipCombinedSizeTokens       = SkipCombinedSizeTokens,
            WarnOnUnmatchedSource        = WarnOnUnmatchedSource,
        };
}

public static class RemapPresets
{
    private static readonly string[] NonChestGroupKeywords =
    [
        "bottom", "bot", "butt", "bumbum", "cheek", "leg", "legs", "pant", "pants", "trouser",
        "short", "shorts", "skirt", "panty", "panties", "thong", "underwear", "hip", "hips",
        "thigh", "shoe", "shoes", "boot", "boots", "heel", "heels", "feet", "foot",
        "glove", "gloves", "hand", "hands", "nail", "nails", "sock", "socks", "stocking",
        "tights", "pantyhose", "sleeve", "sleeves", "armlet", "choker", "collar", "earring",
        "hat", "hair", "tail", "pube", "penis", "bulge", "waist",
    ];

    private static readonly string[] ExplicitChestKeywords =
    [
        "chest", "boob", "bober", "bust", "breast", "top", "dress", "bodysuit", "bra",
        "shirt", "sweater", "hoodie", "jacket", "coat", "shawl", "cloak", "casaque",
        "corset", "bikini",
    ];

    private static readonly string[] ChestPreservedQualifiers =
    [
        "rue", "yab", "bibo", "yiggle", "buff", "lava", "lavabod", "neolithe",
    ];

    private static readonly string[] ChestExclusiveQualifiers =
    [
        "buff", "yiggle",
    ];

    private static readonly string[] LargeTokens  = ["large", "lorge", "lrg", "lg", "l"];
    private static readonly string[] MediumTokens = ["medium", "med", "md", "m"];
    private static readonly string[] SmallTokens  = ["small", "smol", "sm", "s"];

    public static readonly RemapPreset[] AllChoices =
    [
        RemapPreset.MirrorOnly,
        RemapPreset.ChestLargeToMedium,
        RemapPreset.ChestMediumToLarge,
        RemapPreset.ChestLargeToSmall,
        RemapPreset.ChestSmallToLarge,
        RemapPreset.ChestMediumToSmall,
        RemapPreset.ChestSmallToMedium,
        RemapPreset.BodyBiboToYab,
        RemapPreset.BodyBiboToRue,
        RemapPreset.BodyBiboToTbse,
        RemapPreset.BodyYabToRue,
        RemapPreset.BodyRueToYab,
        RemapPreset.RaceMiqoteToAuRa,
        RemapPreset.RaceAuRaToMiqote,
        RemapPreset.RaceRaenToXaela,
        RemapPreset.RaceXaelaToRaen,
        RemapPreset.Custom,
    ];

    public static string DisplayName(RemapPreset preset)
        => preset switch
        {
            RemapPreset.MirrorOnly         => "Mirror Only (No Remap)",
            RemapPreset.ChestLargeToMedium => "Chest: Large -> Medium",
            RemapPreset.ChestMediumToLarge => "Chest: Medium -> Large",
            RemapPreset.ChestLargeToSmall  => "Chest: Large -> Small",
            RemapPreset.ChestSmallToLarge  => "Chest: Small -> Large",
            RemapPreset.ChestMediumToSmall => "Chest: Medium -> Small",
            RemapPreset.ChestSmallToMedium => "Chest: Small -> Medium",
            RemapPreset.BodyBiboToYab      => "Body: Bibo+ -> YAB",
            RemapPreset.BodyBiboToRue      => "Body: Bibo+ -> Rue+",
            RemapPreset.BodyBiboToTbse     => "Body: Bibo+ -> TBSE",
            RemapPreset.BodyYabToRue       => "Body: YAB -> Rue+",
            RemapPreset.BodyRueToYab       => "Body: Rue+ -> YAB",
            RemapPreset.RaceMiqoteToAuRa   => "Race: Miqo'te -> Au Ra",
            RemapPreset.RaceAuRaToMiqote   => "Race: Au Ra -> Miqo'te",
            RemapPreset.RaceRaenToXaela    => "Race: Raen -> Xaela",
            RemapPreset.RaceXaelaToRaen    => "Race: Xaela -> Raen",
            RemapPreset.Custom             => "Custom Rules...",
            _                              => preset.ToString(),
        };

    public static List<RemapRule> CreateRules(RemapPreset preset)
        => preset switch
        {
            RemapPreset.MirrorOnly         => [],
            RemapPreset.ChestLargeToMedium => [MakeChestRule("Large -> Medium", LargeTokens, MediumTokens)],
            RemapPreset.ChestMediumToLarge => [MakeChestRule("Medium -> Large", MediumTokens, LargeTokens)],
            RemapPreset.ChestLargeToSmall  => [MakeChestRule("Large -> Small", LargeTokens, SmallTokens)],
            RemapPreset.ChestSmallToLarge  => [MakeChestRule("Small -> Large", SmallTokens, LargeTokens)],
            RemapPreset.ChestMediumToSmall => [MakeChestRule("Medium -> Small", MediumTokens, SmallTokens)],
            RemapPreset.ChestSmallToMedium => [MakeChestRule("Small -> Medium", SmallTokens, MediumTokens)],
            RemapPreset.BodyBiboToYab      => [MakeGenericRule("Bibo+ -> YAB", ["bibo+", "bibo"], ["yab", "yet another body"])],
            RemapPreset.BodyBiboToRue      => [MakeGenericRule("Bibo+ -> Rue+", ["bibo+", "bibo"], ["rue+", "rue"])],
            RemapPreset.BodyBiboToTbse     => [MakeGenericRule("Bibo+ -> TBSE", ["bibo+", "bibo"], ["tbse", "the body se"])],
            RemapPreset.BodyYabToRue       => [MakeGenericRule("YAB -> Rue+", ["yab", "yet another body"], ["rue+", "rue"])],
            RemapPreset.BodyRueToYab       => [MakeGenericRule("Rue+ -> YAB", ["rue+", "rue"], ["yab", "yet another body"])],
            RemapPreset.RaceMiqoteToAuRa   => [MakeGenericRule("Miqo'te -> Au Ra", ["miqo'te", "miqote", "miqo"], ["au ra", "aura"])],
            RemapPreset.RaceAuRaToMiqote   => [MakeGenericRule("Au Ra -> Miqo'te", ["au ra", "aura"], ["miqo'te", "miqote", "miqo"])],
            RemapPreset.RaceRaenToXaela    => [MakeGenericRule("Raen -> Xaela", ["raen"], ["xaela"])],
            RemapPreset.RaceXaelaToRaen    => [MakeGenericRule("Xaela -> Raen", ["xaela"], ["raen"])],
            _                              => [],
        };

    private static RemapRule MakeChestRule(string name, string[] sourceTokens, string[] targetTokens)
        => new()
        {
            Enabled                      = true,
            Name                         = name,
            SourceTokens                 = [.. sourceTokens],
            TargetTokens                 = [.. targetTokens],
            GroupExcludeKeywords         = [.. NonChestGroupKeywords],
            GroupExcludeOverrideKeywords = [.. ExplicitChestKeywords],
            PreservedQualifiers          = [.. ChestPreservedQualifiers],
            ExclusiveQualifiers          = [.. ChestExclusiveQualifiers],
            MatchSiblingGroups           = true,
            AllowCompoundFallback        = true,
            SkipCombinedSizeTokens       = true,
            WarnOnUnmatchedSource        = true,
        };

    private static RemapRule MakeGenericRule(string name, string[] sourceTokens, string[] targetTokens)
        => new()
        {
            Enabled                = true,
            Name                   = name,
            SourceTokens           = [.. sourceTokens],
            TargetTokens           = [.. targetTokens],
            MatchSiblingGroups     = true,
            AllowCompoundFallback  = false,
            SkipCombinedSizeTokens = false,
            WarnOnUnmatchedSource  = false,
        };
}
