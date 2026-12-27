using CollectionSync;
using CollectionSync.Core;
using DalamudUiPreview;
using DalamudUiPreview.Shims;

var colMain   = Guid.Parse("a1000000-0000-0000-0000-000000000001");
var colMed    = Guid.Parse("a1000000-0000-0000-0000-000000000002");
var colAuRa   = Guid.Parse("a1000000-0000-0000-0000-000000000003");
var colViera  = Guid.Parse("a1000000-0000-0000-0000-000000000004");
var colRaid   = Guid.Parse("a1000000-0000-0000-0000-000000000005");

var desRaid   = Guid.Parse("b2000000-0000-0000-0000-000000000001");
var desCasual = Guid.Parse("b2000000-0000-0000-0000-000000000002");
var desAuRa   = Guid.Parse("b2000000-0000-0000-0000-000000000003");
var desLight  = Guid.Parse("b2000000-0000-0000-0000-000000000004");
var desBird   = Guid.Parse("b2000000-0000-0000-0000-000000000005");
var desBeach  = Guid.Parse("b2000000-0000-0000-0000-000000000006");
var desDup1   = Guid.Parse("b2000000-0000-0000-0000-000000000007");
var desDup2   = Guid.Parse("b2000000-0000-0000-0000-000000000008");

Dictionary<Guid, string> SampleCollections() => new()
{
    [colMain]  = "Main (Miqo'te Large)",
    [colMed]   = "Casual (Miqo'te Medium)",
    [colAuRa]  = "Au Ra Variant",
    [colViera] = "Viera Variant",
    [colRaid]  = "Raid Minimal",
};

Dictionary<string, string> SampleMods() => new()
{
    ["moonlit-sweater"]     = "Moonlit Knit Sweater",
    ["starlight-tunic"]     = "Starlight Explorer Tunic",
    ["ishgard-coat"]        = "Ishgardian Winter Coat",
    ["sharlayan-academics"] = "Sharlayan Academic Set",
    ["tail-ribbon-pack"]    = "Tail Ribbon Pack",
};

List<GlamourerDesignEntry> SampleDesigns() =>
[
    new(desRaid,   "Sage Raid",     "Raiding / Sage Raid"),
    new(desCasual, "Limsa Hoodie",  "Casual / Limsa Hoodie"),
    new(desAuRa,   "Kugane Autumn", "Alts / Kugane Autumn"),
    new(desLight,  "Au Ra - Light", "R/Au Ra - Light"),
    new(desBird,   "Bird - Light",  "R/Bird - Light"),
    new(desBeach,  "Beach - Light", "R/Beach - Light"),
];

SyncReport SampleSyncReport() => new(
    colMain,
    colMed,
    "Main (Miqo'te Large)",
    "Casual (Miqo'te Medium)",
    UpdatedMods: 4,
    SkippedMods: 142,
    Details:
    [
        new("moonlit-sweater",     "[Dry Run] Moonlit Knit Sweater: Top Size 'Large' -> 'Medium'"),
        new("starlight-tunic",     "[Dry Run] Starlight Explorer Tunic: Chest 'Bibo+ Large' -> 'Bibo+ Medium'"),
        new("ishgard-coat",        "[Dry Run] Ishgardian Winter Coat: Enabled=true, Priority=5, Chest 'Large' -> 'Medium'"),
        new("sharlayan-academics", "[Dry Run] Sharlayan Academic Set: Priority=0 -> 2"),
    ],
    Warnings:
    [
        new("velvet-dress", "Chest", "Velvet Evening Dress: group 'Chest' has 'Large' selected, but no matching 'Medium' option was found"),
    ]);

ActivityLog SampleActivityLog()
{
    var log = new ActivityLog();
    log.Add("Switcher", "Switched Your Character collection 'Main (Miqo'te Large)' -> 'Raid Minimal' (Design: Sage Raid).");
    log.Add("Sync", "Live sync (Main (Miqo'te Large) -> Casual (Miqo'te Medium)): updated Moonlit Knit Sweater (Top Size 'Large' -> 'Medium').");
    log.Add("Sync", "Live sync (Main (Miqo'te Large) -> Au Ra Variant): updated Starlight Explorer Tunic (Race 'Miqo'te' -> 'Au Ra').");
    log.Add("Sync", "Velvet Evening Dress: no 'Medium' option matched 'Large' in group 'Chest'.", isWarning: true);
    log.Add("Switcher", "Switched Your Character collection 'Raid Minimal' -> 'Main (Miqo'te Large)' (Race: Miqo'te - Seeker of the Sun (Female)).");
    return log;
}

Configuration PopulatedConfig() => new()
{
    SyncPairs =
    [
        new SyncPairConfig
        {
            Enabled              = true,
            SourceCollectionId   = colMain,
            SourceCollectionName = "Main (Miqo'te Large)",
            TargetCollectionId   = colMed,
            TargetCollectionName = "Casual (Miqo'te Medium)",
            Preset               = RemapPreset.ChestLargeToMedium,
            AutoSyncOnChange     = true,
            AutoRemapNewMods     = true,
            ForceRemapOnSync     = false,
            IgnoredMods          = ["tail-ribbon-pack"],
        },
        new SyncPairConfig
        {
            Enabled              = true,
            SourceCollectionId   = colMain,
            SourceCollectionName = "Main (Miqo'te Large)",
            TargetCollectionId   = colAuRa,
            TargetCollectionName = "Au Ra Variant",
            Preset               = RemapPreset.RaceMiqoteToAuRa,
            AutoSyncOnChange     = true,
            AutoRemapNewMods     = true,
            ForceRemapOnSync     = false,
        },
    ],
    EnableAutoSwitcher         = true,
    IgnoreHairAndMakeupInMatch = true,
    RedrawOnCollectionSwitch   = true,
    AlsoSwitchSelectedUi       = false,
    FallbackCollectionId       = colMain,
    FallbackCollectionName     = "Main (Miqo'te Large)",
    DesignRules =
    [
        new DesignCollectionRule
        {
            Enabled        = true,
            DesignId       = desRaid,
            DesignName     = "Sage Raid",
            CollectionId   = colRaid,
            CollectionName = "Raid Minimal",
        },
        new DesignCollectionRule
        {
            Enabled        = true,
            DesignId       = desCasual,
            DesignName     = "Limsa Hoodie",
            CollectionId   = colMed,
            CollectionName = "Casual (Miqo'te Medium)",
        },
    ],
    RaceRules =
    [
        new RaceCollectionRule
        {
            Enabled        = true,
            RaceTarget     = RaceMatchTarget.AllAuRa,
            Gender         = GenderFilter.Female,
            CollectionId   = colAuRa,
            CollectionName = "Au Ra Variant",
        },
        new RaceCollectionRule
        {
            Enabled        = true,
            RaceTarget     = RaceMatchTarget.AllViera,
            Gender         = GenderFilter.Any,
            CollectionId   = colViera,
            CollectionName = "Viera Variant",
        },
        new RaceCollectionRule
        {
            Enabled        = true,
            RaceTarget     = RaceMatchTarget.AllMiqote,
            Gender         = GenderFilter.Female,
            CollectionId   = colMain,
            CollectionName = "Main (Miqo'te Large)",
        },
    ],
};

Configuration LookalikeConfig()
{
    var config = PopulatedConfig();
    config.DesignRules.Insert(0, new DesignCollectionRule
    {
        Enabled        = true,
        DesignId       = desBird,
        DesignName     = "Bird - Light",
        CollectionId   = colViera,
        CollectionName = "Viera Variant",
    });
    return config;
}

Dictionary<int, RuleLookalikes> SampleLookalikes() => new()
{
    [0] = new([desLight], EarlierRuleWins: false, CaughtDesignIds: [], MatchedByGear: false),
    [1] = new([desLight], EarlierRuleWins: true, CaughtDesignIds: [desBeach], MatchedByGear: false),
    [2] = new([desLight, desBird, desBeach, desAuRa, desRaid], EarlierRuleWins: true, CaughtDesignIds: [], MatchedByGear: true),
};

Configuration CustomRulesConfig() => new()
{
    SyncPairs =
    [
        new SyncPairConfig
        {
            Enabled              = true,
            SourceCollectionId   = colMain,
            SourceCollectionName = "Main (Miqo'te Large)",
            TargetCollectionId   = colAuRa,
            TargetCollectionName = "Au Ra Variant",
            Preset               = RemapPreset.Custom,
            CustomRules          = RemapPresets.CreateRules(RemapPreset.BodyBiboToYab),
            AutoSyncOnChange     = true,
            AutoRemapNewMods     = true,
            IgnoredMods          = ["tail-ribbon-pack"],
        },
    ],
};

MainWindow CreateMainWindow(
    Configuration config,
    bool penumbraAvailable = true,
    bool glamourerAvailable = true,
    SyncReport? report = null,
    SwitcherStatus? switcherStatus = null,
    ActivityLog? log = null,
    Dictionary<int, RuleLookalikes>? lookalikes = null,
    List<GlamourerDesignEntry>? designs = null)
{
    var penumbra = new PenumbraBridge(
        penumbraAvailable,
        penumbraAvailable ? SampleCollections() : [],
        penumbraAvailable ? SampleMods() : []);
    var glamourer = new GlamourerBridge(
        glamourerAvailable,
        glamourerAvailable ? (designs ?? SampleDesigns()) : []);
    var syncService = new CollectionSyncService(report);
    var switcherService = new CollectionSwitcherService(
        switcherStatus ?? new SwitcherStatus(7, 1, "Design: Sage Raid", "Raid Minimal"),
        lookalikes);
    var window = new MainWindow(
        config,
        static () => { },
        penumbra,
        glamourer,
        syncService,
        switcherService,
        log ?? SampleActivityLog());
    window.OnOpen();
    return window;
}

MainWindow CreateDuplicateNamesWindow()
{
    var config = PopulatedConfig();
    config.DesignRules.Add(new DesignCollectionRule
    {
        Enabled        = true,
        DesignId       = desDup1,
        DesignName     = "Casual",
        CollectionId   = colMed,
        CollectionName = "Casual (Miqo'te Medium)",
    });
    config.DesignRules.Add(new DesignCollectionRule
    {
        Enabled        = true,
        DesignId       = desDup2,
        DesignName     = "Casual",
        CollectionId   = colAuRa,
        CollectionName = "Au Ra Variant",
    });
    List<GlamourerDesignEntry> designs =
    [
        .. SampleDesigns(),
        new(desDup1, "Casual", "Main / Casual"),
        new(desDup2, "Casual", "Alts / Casual"),
    ];
    return CreateMainWindow(
        config,
        switcherStatus: new SwitcherStatus(7, 1, "Design: Casual (Main / Casual)", "Casual (Miqo'te Medium)"),
        designs: designs);
}

var runner = new SceneRunner()
    .AddWindow(
        "promo-sync",
        () => CreateMainWindow(PopulatedConfig(), report: SampleSyncReport()),
        new CaptureOptions { Width = 840, Height = 640 },
        group: "Promo",
        notes: "Collection Sync tab with two sync pairs and a dry-run preview report")
    .AddWindow(
        "promo-switcher",
        () => CreateMainWindow(PopulatedConfig()),
        new CaptureOptions
        {
            Width = 840,
            Height = 490,
            Frames = 8,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(185, 86);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "Promo",
        notes: "Auto-Switcher tab with detected status, design rules, and race rules")
    .AddWindow(
        "sync-narrow",
        () => CreateMainWindow(PopulatedConfig(), report: SampleSyncReport()),
        new CaptureOptions { Width = 600, Height = 440 },
        group: "Collection Sync",
        notes: "Minimum 600px width stress test on Collection Sync tab")
    .AddWindow(
        "sync-empty",
        () => CreateMainWindow(new Configuration()),
        new CaptureOptions { Width = 840, Height = 400 },
        group: "Collection Sync",
        notes: "Empty Collection Sync tab before any pairs are added")
    .AddWindow(
        "sync-custom-rules",
        () => CreateMainWindow(CustomRulesConfig()),
        new CaptureOptions
        {
            Width = 840,
            Height = 640,
            Frames = 8,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(110, 256);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "Collection Sync",
        notes: "Custom remap rules editor expanded")
    .AddWindow(
        "switcher-narrow",
        () => CreateMainWindow(PopulatedConfig()),
        new CaptureOptions
        {
            Width = 600,
            Height = 460,
            Frames = 8,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(185, 86);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "Auto-Switcher",
        notes: "Minimum 600px width stress test on Auto-Switcher tab")
    .AddWindow(
        "switcher-lookalikes",
        () => CreateMainWindow(LookalikeConfig(), lookalikes: SampleLookalikes()),
        new CaptureOptions
        {
            Width = 840,
            Height = 520,
            Frames = 12,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(185, 86);
                else if (frame == 4) input.MouseUp();
                else if (frame == 6) input.MoveMouse(503, 294);
            },
        },
        group: "Auto-Switcher",
        notes: "Warned design rules, with the tooltip for one lookalike")
    .AddWindow(
        "switcher-lookalikes-caught",
        () => CreateMainWindow(LookalikeConfig(), lookalikes: SampleLookalikes()),
        new CaptureOptions
        {
            Width = 840,
            Height = 520,
            Frames = 12,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(185, 86);
                else if (frame == 4) input.MouseUp();
                else if (frame == 6) input.MoveMouse(503, 321);
            },
        },
        group: "Auto-Switcher",
        notes: "Tooltip for a rule that a lookalike uses although the rule's own design uses one above")
    .AddWindow(
        "switcher-lookalikes-narrow",
        () => CreateMainWindow(LookalikeConfig(), lookalikes: SampleLookalikes()),
        new CaptureOptions
        {
            Width = 600,
            Height = 400,
            Frames = 12,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(185, 86);
                else if (frame == 4) input.MouseUp();
                else if (frame == 6) input.MoveMouse(360, 359);
            },
        },
        group: "Auto-Switcher",
        notes: "Warned design rules at the minimum 600x400, with the tooltip for more than three lookalikes")
    .AddWindow(
        "switcher-duplicate-names",
        CreateDuplicateNamesWindow,
        new CaptureOptions
        {
            Width = 840,
            Height = 520,
            Frames = 8,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(185, 86);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "Auto-Switcher",
        notes: "Unique display names alongside duplicate display names disambiguated with location")
    .AddWindow(
        "switcher-duplicate-names-narrow",
        CreateDuplicateNamesWindow,
        new CaptureOptions
        {
            Width = 600,
            Height = 400,
            Frames = 8,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(185, 86);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "Auto-Switcher",
        notes: "Duplicate display names and a wrapped status line at the minimum 600x400")
    .AddWindow(
        "activity-log",
        () => CreateMainWindow(PopulatedConfig()),
        new CaptureOptions
        {
            Width = 840,
            Height = 420,
            Frames = 8,
            OnFrame = static (frame, input) =>
            {
                if (frame == 2) input.MouseDown(280, 86);
                else if (frame == 4) input.MouseUp();
            },
        },
        group: "Activity Log",
        notes: "Activity Log tab with sync and switcher history")
    .AddWindow(
        "ipc-unavailable",
        () => CreateMainWindow(
            new Configuration(),
            penumbraAvailable: false,
            glamourerAvailable: false,
            switcherStatus: new SwitcherStatus(null, null, "Not evaluated yet", "Unknown")),
        new CaptureOptions { Width = 840, Height = 400 },
        group: "States",
        notes: "Header indicators when Penumbra and Glamourer IPC are unavailable");

return runner.Run(args);
