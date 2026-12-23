using CollectionSync.Core;
using Dalamud.Configuration;
using Newtonsoft.Json;

namespace CollectionSync;

public enum ChestSizeMode
{
    LargeToMedium = 0,
    MediumToLarge = 1,
    LargeToSmall  = 2,
    MirrorOnly    = 3,
}

public enum GenderFilter
{
    Any    = 0,
    Female = 1,
    Male   = 2,
}

/// <summary>
/// Matches either a whole race (negative values) or a specific subrace/clan ID (1..16, matching FFXIV Customize Clan values).
/// </summary>
public enum RaceMatchTarget
{
    AnyRace       = 0,

    // Whole races
    AllHyur       = -1,
    AllElezen     = -2,
    AllLalafell   = -3,
    AllMiqote     = -4,
    AllRoegadyn   = -5,
    AllAuRa       = -6,
    AllHrothgar   = -7,
    AllViera      = -8,

    // Subraces (matching FFXIV Customize Clan byte values)
    Midlander     = 1,
    Highlander    = 2,
    Wildwood      = 3,
    Duskwight     = 4,
    Plainsfolk    = 5,
    Dunesfolk     = 6,
    SeekerOfSun   = 7,
    KeeperOfMoon  = 8,
    SeaWolf       = 9,
    Hellsguard    = 10,
    Raen          = 11,
    Xaela         = 12,
    Helions       = 13,
    TheLost       = 14,
    Rava          = 15,
    Veena         = 16,
}

public static class RaceMatchExtensions
{
    public static readonly RaceMatchTarget[] AllChoices =
    [
        RaceMatchTarget.AllHyur,
        RaceMatchTarget.Midlander,
        RaceMatchTarget.Highlander,
        RaceMatchTarget.AllElezen,
        RaceMatchTarget.Wildwood,
        RaceMatchTarget.Duskwight,
        RaceMatchTarget.AllLalafell,
        RaceMatchTarget.Plainsfolk,
        RaceMatchTarget.Dunesfolk,
        RaceMatchTarget.AllMiqote,
        RaceMatchTarget.SeekerOfSun,
        RaceMatchTarget.KeeperOfMoon,
        RaceMatchTarget.AllRoegadyn,
        RaceMatchTarget.SeaWolf,
        RaceMatchTarget.Hellsguard,
        RaceMatchTarget.AllAuRa,
        RaceMatchTarget.Raen,
        RaceMatchTarget.Xaela,
        RaceMatchTarget.AllHrothgar,
        RaceMatchTarget.Helions,
        RaceMatchTarget.TheLost,
        RaceMatchTarget.AllViera,
        RaceMatchTarget.Rava,
        RaceMatchTarget.Veena,
    ];

    public static bool MatchesClan(this RaceMatchTarget target, int clanId)
        => target switch
        {
            RaceMatchTarget.AnyRace     => true,
            RaceMatchTarget.AllHyur     => clanId is 1 or 2,
            RaceMatchTarget.AllElezen   => clanId is 3 or 4,
            RaceMatchTarget.AllLalafell => clanId is 5 or 6,
            RaceMatchTarget.AllMiqote   => clanId is 7 or 8,
            RaceMatchTarget.AllRoegadyn => clanId is 9 or 10,
            RaceMatchTarget.AllAuRa     => clanId is 11 or 12,
            RaceMatchTarget.AllHrothgar => clanId is 13 or 14,
            RaceMatchTarget.AllViera    => clanId is 15 or 16,
            _                           => (int)target == clanId,
        };

    public static string DisplayName(this RaceMatchTarget target)
        => target switch
        {
            RaceMatchTarget.AnyRace      => "Any Race",
            RaceMatchTarget.AllHyur      => "Hyur (All)",
            RaceMatchTarget.Midlander    => "  Hyur - Midlander",
            RaceMatchTarget.Highlander   => "  Hyur - Highlander",
            RaceMatchTarget.AllElezen    => "Elezen (All)",
            RaceMatchTarget.Wildwood     => "  Elezen - Wildwood",
            RaceMatchTarget.Duskwight    => "  Elezen - Duskwight",
            RaceMatchTarget.AllLalafell  => "Lalafell (All)",
            RaceMatchTarget.Plainsfolk   => "  Lalafell - Plainsfolk",
            RaceMatchTarget.Dunesfolk    => "  Lalafell - Dunesfolk",
            RaceMatchTarget.AllMiqote    => "Miqo'te (All)",
            RaceMatchTarget.SeekerOfSun  => "  Miqo'te - Seeker of the Sun",
            RaceMatchTarget.KeeperOfMoon => "  Miqo'te - Keeper of the Moon",
            RaceMatchTarget.AllRoegadyn  => "Roegadyn (All)",
            RaceMatchTarget.SeaWolf      => "  Roegadyn - Sea Wolf",
            RaceMatchTarget.Hellsguard   => "  Roegadyn - Hellsguard",
            RaceMatchTarget.AllAuRa      => "Au Ra (All)",
            RaceMatchTarget.Raen         => "  Au Ra - Raen",
            RaceMatchTarget.Xaela        => "  Au Ra - Xaela",
            RaceMatchTarget.AllHrothgar  => "Hrothgar (All)",
            RaceMatchTarget.Helions      => "  Hrothgar - Helions",
            RaceMatchTarget.TheLost      => "  Hrothgar - The Lost",
            RaceMatchTarget.AllViera     => "Viera (All)",
            RaceMatchTarget.Rava         => "  Viera - Rava",
            RaceMatchTarget.Veena        => "  Viera - Veena",
            _                            => $"Clan {(int)target}",
        };

    public static string ClanDisplayName(int clanId)
        => clanId switch
        {
            1  => "Hyur - Midlander",
            2  => "Hyur - Highlander",
            3  => "Elezen - Wildwood",
            4  => "Elezen - Duskwight",
            5  => "Lalafell - Plainsfolk",
            6  => "Lalafell - Dunesfolk",
            7  => "Miqo'te - Seeker of the Sun",
            8  => "Miqo'te - Keeper of the Moon",
            9  => "Roegadyn - Sea Wolf",
            10 => "Roegadyn - Hellsguard",
            11 => "Au Ra - Raen",
            12 => "Au Ra - Xaela",
            13 => "Hrothgar - Helions",
            14 => "Hrothgar - The Lost",
            15 => "Viera - Rava",
            16 => "Viera - Veena",
            _  => $"Unknown ({clanId})",
        };
}

public sealed class SyncPairConfig
{
    public bool            Enabled              { get; set; } = true;
    public Guid            SourceCollectionId   { get; set; } = Guid.Empty;
    public string          SourceCollectionName { get; set; } = string.Empty;
    public Guid            TargetCollectionId   { get; set; } = Guid.Empty;
    public string          TargetCollectionName { get; set; } = string.Empty;
    public RemapPreset     Preset               { get; set; } = RemapPreset.MirrorOnly;
    public List<RemapRule> CustomRules          { get; set; } = [];
    public bool            AutoSyncOnChange     { get; set; } = true;
    public bool            AutoRemapNewMods     { get; set; } = true;
    public bool            ForceRemapOnSync     { get; set; } = false;
    public bool            SyncEnabled          { get; set; } = true;
    public bool            SyncPriority         { get; set; } = true;
    public bool            SyncOptions          { get; set; } = true;
    public List<string>    IgnoredMods          { get; set; } = [];

    // Legacy v1 properties retained for transparent config migration.
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public ChestSizeMode? SizeMode { get; set; }

    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? AutoSizeNewMods { get; set; }

    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public bool? ForceSizeOnSync { get; set; }

    public IReadOnlyList<RemapRule> GetEffectiveRules()
        => Preset is RemapPreset.Custom ? CustomRules : RemapPresets.CreateRules(Preset);

    public SyncScopeOptions ToScopeOptions()
        => new(SyncEnabled, SyncPriority, SyncOptions, AutoRemapNewMods, ForceRemapOnSync);
}

public sealed class DesignCollectionRule
{
    public bool   Enabled        { get; set; } = true;
    public Guid   DesignId       { get; set; } = Guid.Empty;
    public string DesignName     { get; set; } = string.Empty;
    public Guid   CollectionId   { get; set; } = Guid.Empty;
    public string CollectionName { get; set; } = string.Empty;
}

public sealed class RaceCollectionRule
{
    public bool            Enabled        { get; set; } = true;
    public RaceMatchTarget RaceTarget     { get; set; } = RaceMatchTarget.AllAuRa;
    public GenderFilter    Gender         { get; set; } = GenderFilter.Any;
    public Guid            CollectionId   { get; set; } = Guid.Empty;
    public string          CollectionName { get; set; } = string.Empty;
}

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 2;

    // Collection Auto-Sync
    public List<SyncPairConfig> SyncPairs { get; set; } = [];

    // Design & Race -> Collection Auto-Switcher
    public bool                       EnableAutoSwitcher         { get; set; } = true;
    public bool                       IgnoreHairAndMakeupInMatch { get; set; } = true;
    public bool                       RedrawOnCollectionSwitch   { get; set; } = true;
    public bool                       AlsoSwitchSelectedUi       { get; set; } = false;
    public Guid                       FallbackCollectionId       { get; set; } = Guid.Empty;
    public string                     FallbackCollectionName     { get; set; } = string.Empty;
    public List<DesignCollectionRule> DesignRules                { get; set; } = [];
    public List<RaceCollectionRule>   RaceRules                  { get; set; } = [];

    public bool MigrateIfNeeded()
    {
        if (Version >= 2)
            return false;

        foreach (var pair in SyncPairs)
        {
            if (pair.SizeMode is { } legacyMode)
            {
                pair.Preset = legacyMode switch
                {
                    ChestSizeMode.LargeToMedium => RemapPreset.ChestLargeToMedium,
                    ChestSizeMode.MediumToLarge => RemapPreset.ChestMediumToLarge,
                    ChestSizeMode.LargeToSmall  => RemapPreset.ChestLargeToSmall,
                    ChestSizeMode.MirrorOnly    => RemapPreset.MirrorOnly,
                    _                           => RemapPreset.MirrorOnly,
                };
                pair.SizeMode = null;
            }

            if (pair.AutoSizeNewMods is { } legacyAutoSize)
            {
                pair.AutoRemapNewMods = legacyAutoSize;
                pair.AutoSizeNewMods = null;
            }

            if (pair.ForceSizeOnSync is { } legacyForce)
            {
                pair.ForceRemapOnSync = legacyForce;
                pair.ForceSizeOnSync = null;
            }
        }

        Version = 2;
        return true;
    }
}
