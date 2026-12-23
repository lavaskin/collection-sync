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
}

public static class RemapPresets
{
    private readonly record struct PresetDefinition(
        RemapPreset Preset,
        string DisplayName,
        Func<List<RemapRule>> CreateRules);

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

    private static readonly string[] BiboTokens   = ["bibo+", "bibo"];
    private static readonly string[] YabTokens    = ["yab", "yet another body"];
    private static readonly string[] RueTokens    = ["rue+", "rue"];
    private static readonly string[] TbseTokens   = ["tbse", "the body se"];
    private static readonly string[] MiqoteTokens = ["miqo'te", "miqote", "miqo"];
    private static readonly string[] AuRaTokens   = ["au ra", "aura"];
    private static readonly string[] RaenTokens   = ["raen"];
    private static readonly string[] XaelaTokens  = ["xaela"];

    private static readonly PresetDefinition[] Definitions =
    [
        new(RemapPreset.MirrorOnly,         "Mirror Only (No Remap)",  static () => []),
        new(RemapPreset.ChestLargeToMedium, "Chest: Large -> Medium",  static () => [MakeChestRule("Large -> Medium", LargeTokens, MediumTokens)]),
        new(RemapPreset.ChestMediumToLarge, "Chest: Medium -> Large",  static () => [MakeChestRule("Medium -> Large", MediumTokens, LargeTokens)]),
        new(RemapPreset.ChestLargeToSmall,  "Chest: Large -> Small",   static () => [MakeChestRule("Large -> Small", LargeTokens, SmallTokens)]),
        new(RemapPreset.ChestSmallToLarge,  "Chest: Small -> Large",   static () => [MakeChestRule("Small -> Large", SmallTokens, LargeTokens)]),
        new(RemapPreset.ChestMediumToSmall, "Chest: Medium -> Small",  static () => [MakeChestRule("Medium -> Small", MediumTokens, SmallTokens)]),
        new(RemapPreset.ChestSmallToMedium, "Chest: Small -> Medium",  static () => [MakeChestRule("Small -> Medium", SmallTokens, MediumTokens)]),
        new(RemapPreset.BodyBiboToYab,      "Body: Bibo+ -> YAB",      static () => [MakeGenericRule("Bibo+ -> YAB", BiboTokens, YabTokens)]),
        new(RemapPreset.BodyBiboToRue,      "Body: Bibo+ -> Rue+",     static () => [MakeGenericRule("Bibo+ -> Rue+", BiboTokens, RueTokens)]),
        new(RemapPreset.BodyBiboToTbse,     "Body: Bibo+ -> TBSE",     static () => [MakeGenericRule("Bibo+ -> TBSE", BiboTokens, TbseTokens)]),
        new(RemapPreset.BodyYabToRue,       "Body: YAB -> Rue+",       static () => [MakeGenericRule("YAB -> Rue+", YabTokens, RueTokens)]),
        new(RemapPreset.BodyRueToYab,       "Body: Rue+ -> YAB",       static () => [MakeGenericRule("Rue+ -> YAB", RueTokens, YabTokens)]),
        new(RemapPreset.RaceMiqoteToAuRa,   "Race: Miqo'te -> Au Ra",  static () => [MakeGenericRule("Miqo'te -> Au Ra", MiqoteTokens, AuRaTokens)]),
        new(RemapPreset.RaceAuRaToMiqote,   "Race: Au Ra -> Miqo'te",  static () => [MakeGenericRule("Au Ra -> Miqo'te", AuRaTokens, MiqoteTokens)]),
        new(RemapPreset.RaceRaenToXaela,    "Race: Raen -> Xaela",     static () => [MakeGenericRule("Raen -> Xaela", RaenTokens, XaelaTokens)]),
        new(RemapPreset.RaceXaelaToRaen,    "Race: Xaela -> Raen",     static () => [MakeGenericRule("Xaela -> Raen", XaelaTokens, RaenTokens)]),
        new(RemapPreset.Custom,             "Custom Rules...",         static () => []),
    ];

    private static readonly Dictionary<RemapPreset, PresetDefinition> ByPreset =
        Definitions.ToDictionary(d => d.Preset);

    public static readonly RemapPreset[] AllChoices =
        Definitions.Select(d => d.Preset).ToArray();

    public static string DisplayName(RemapPreset preset)
        => ByPreset.TryGetValue(preset, out var def) ? def.DisplayName : preset.ToString();

    public static List<RemapRule> CreateRules(RemapPreset preset)
        => ByPreset.TryGetValue(preset, out var def) ? def.CreateRules() : [];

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
