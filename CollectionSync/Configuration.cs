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
