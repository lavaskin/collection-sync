using System.Numerics;
using CollectionSync.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace CollectionSync;

public sealed class MainWindow : Window
{
    private static readonly Vector4 GreenColor  = new(0.45f, 0.90f, 0.50f, 1.0f);
    private static readonly Vector4 YellowColor = new(0.95f, 0.80f, 0.35f, 1.0f);
    private static readonly Vector4 RedColor    = new(0.95f, 0.40f, 0.40f, 1.0f);
    private static readonly Vector4 MutedColor  = new(0.68f, 0.68f, 0.72f, 1.0f);

    private readonly Configuration             _config;
    private readonly Action                    _saveConfig;
    private readonly PenumbraBridge            _penumbra;
    private readonly GlamourerBridge           _glamourer;
    private readonly CollectionSyncService     _syncService;
    private readonly CollectionSwitcherService _switcherService;
    private readonly ActivityLog               _activity;

    private List<(Guid Id, string Name)>     _collections      = [];
    private List<GlamourerDesignEntry>       _designs          = [];
    private List<(string Dir, string Name)>  _mods             = [];
    private DateTime                         _lastRefreshUtc   = DateTime.MinValue;
    private string                           _designSearch     = string.Empty;
    private string                           _collectionSearch = string.Empty;
    private string                           _modSearch        = string.Empty;

    public MainWindow(
        Configuration config,
        Action saveConfig,
        PenumbraBridge penumbra,
        GlamourerBridge glamourer,
        CollectionSyncService syncService,
        CollectionSwitcherService switcherService,
        ActivityLog activity)
        : base("Collection Sync###CollectionSyncMain")
    {
        _config          = config;
        _saveConfig      = saveConfig;
        _penumbra        = penumbra;
        _glamourer       = glamourer;
        _syncService     = syncService;
        _switcherService = switcherService;
        _activity        = activity;

        Size = new Vector2(820, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(600, 400),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void OnOpen()
        => RefreshExternalLists(force: true);

    private void RefreshExternalLists(bool force)
    {
        if (!force && (DateTime.UtcNow - _lastRefreshUtc).TotalSeconds < 5)
            return;

        _lastRefreshUtc = DateTime.UtcNow;
        _collections = _penumbra.GetCollections()
            .Select(kvp => (kvp.Key, kvp.Value))
            .OrderBy(c => c.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _mods = _penumbra.GetModList()
            .Select(kvp => (kvp.Key, kvp.Value))
            .OrderBy(m => m.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _designs = _glamourer.GetDesigns();
        _switcherService.InvalidateDesignCache();
    }

    public override void Draw()
    {
        RefreshExternalLists(force: false);
        DrawHeaderBar();
        ImGui.Separator();

        if (ImGui.BeginTabBar("##MainTabs"))
        {
            if (ImGui.BeginTabItem("Auto-Switcher (Designs & Races)"))
            {
                DrawAutoSwitcherTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Collection Sync"))
            {
                DrawCollectionSyncTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Activity Log"))
            {
                DrawActivityLogTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }
    }

    private void DrawHeaderBar()
    {
        var penumbraOk  = _collections.Count > 0 || _penumbra.IsAvailable;
        var glamourerOk = _designs.Count > 0 || _glamourer.IsAvailable;

        ImGui.TextColored(penumbraOk ? GreenColor : RedColor, penumbraOk ? "Penumbra: OK" : "Penumbra: Unavailable");
        ImGui.SameLine();
        ImGui.TextDisabled("|");
        ImGui.SameLine();
        ImGui.TextColored(glamourerOk ? GreenColor : RedColor, glamourerOk ? "Glamourer: OK" : "Glamourer: Unavailable");
        ImGui.SameLine();

        var buttonWidth = 115f;
        var avail = ImGui.GetContentRegionAvail().X;
        if (avail > buttonWidth)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + avail - buttonWidth);
        if (ImGui.SmallButton("Refresh Lists"))
            RefreshExternalLists(force: true);
    }

    private void DrawAutoSwitcherTab()
    {
        ImGui.Spacing();
        var status = _switcherService.LastStatus;
        var raceText = status.CurrentClan.HasValue
            ? $"{RaceMatchExtensions.ClanDisplayName(status.CurrentClan.Value)} ({(status.CurrentGender == 0 ? "Male" : "Female")})"
            : "Unknown";

        ImGui.TextColored(MutedColor, $"Detected: {raceText}   |   Matched: {status.MatchedRuleDescription}   |   Your Character: {status.ActiveCollectionName}");
        ImGui.SameLine();
        if (ImGui.SmallButton("Evaluate Now"))
            _switcherService.EvaluateAndSwitch(forceLog: true);

        ImGui.Spacing();

        var dirty = false;
        var enabled = _config.EnableAutoSwitcher;
        if (ImGui.Checkbox("Enable Auto-Switcher", ref enabled))
        {
            _config.EnableAutoSwitcher = enabled;
            dirty = true;
            if (enabled)
                _switcherService.ScheduleEvaluation(50);
        }

        ImGui.SameLine();
        var ignoreHair = _config.IgnoreHairAndMakeupInMatch;
        if (ImGui.Checkbox("Ignore Hair/Makeup in Design Match", ref ignoreHair))
        {
            _config.IgnoreHairAndMakeupInMatch = ignoreHair;
            dirty = true;
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Ignore Hairstyle, Hair Color, Highlights, Face Paint, and Lipstick when matching a Glamourer Design rule.\nRecommended so changing your hair does not break your design match.");

        var redraw = _config.RedrawOnCollectionSwitch;
        if (ImGui.Checkbox("Redraw Self on Switch", ref redraw))
        {
            _config.RedrawOnCollectionSwitch = redraw;
            dirty = true;
        }

        ImGui.SameLine();
        var switchUi = _config.AlsoSwitchSelectedUi;
        if (ImGui.Checkbox("Also Switch Penumbra Selected (UI) Collection", ref switchUi))
        {
            _config.AlsoSwitchSelectedUi = switchUi;
            dirty = true;
        }

        ImGui.SetNextItemWidth(260);
        var fbId = _config.FallbackCollectionId;
        var fbName = _config.FallbackCollectionName;
        if (DrawCollectionCombo("Fallback Collection (when no rule matches)", ref fbId, ref fbName, allowNone: true))
        {
            _config.FallbackCollectionId = fbId;
            _config.FallbackCollectionName = fbName;
            dirty = true;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextUnformatted("Design Rules (checked first, top to bottom)");
        ImGui.SameLine();
        if (ImGui.SmallButton("+ Add Design Rule"))
        {
            _config.DesignRules.Add(new DesignCollectionRule());
            dirty = true;
        }

        dirty |= DrawDesignRulesTable();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextUnformatted("Race / Subrace Rules (fallback if no Design Rule matches)");
        ImGui.SameLine();
        if (ImGui.SmallButton("+ Add Race Rule"))
        {
            _config.RaceRules.Add(new RaceCollectionRule());
            dirty = true;
        }

        dirty |= DrawRaceRulesTable();

        if (dirty)
            _saveConfig();
    }

    private bool DrawDesignRulesTable()
    {
        var dirty = false;
        if (_config.DesignRules.Count == 0)
        {
            ImGui.TextColored(MutedColor, "  No design-specific rules yet. Add one to assign a specific Glamourer design to a Penumbra collection.");
            return false;
        }

        if (!ImGui.BeginTable("##DesignRulesTable", 5, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            return false;

        ImGui.TableSetupColumn("On",                  ImGuiTableColumnFlags.WidthFixed, 28);
        ImGui.TableSetupColumn("Order",               ImGuiTableColumnFlags.WidthFixed, 54);
        ImGui.TableSetupColumn("Glamourer Design",    ImGuiTableColumnFlags.WidthStretch, 1.3f);
        ImGui.TableSetupColumn("Penumbra Collection", ImGuiTableColumnFlags.WidthStretch, 1.0f);
        ImGui.TableSetupColumn("##Del",               ImGuiTableColumnFlags.WidthFixed, 28);
        ImGui.TableHeadersRow();

        int? removeIdx = null;
        (int From, int To)? swap = null;

        for (var i = 0; i < _config.DesignRules.Count; i++)
        {
            var rule = _config.DesignRules[i];
            ImGui.PushID($"drule_{i}");
            ImGui.TableNextRow();

            ImGui.TableNextColumn();
            var en = rule.Enabled;
            if (ImGui.Checkbox("##en", ref en))
            {
                rule.Enabled = en;
                dirty = true;
            }

            ImGui.TableNextColumn();
            ImGui.BeginDisabled(i == 0);
            if (ImGui.SmallButton("^"))
                swap = (i, i - 1);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(i == _config.DesignRules.Count - 1);
            if (ImGui.SmallButton("v"))
                swap = (i, i + 1);
            ImGui.EndDisabled();

            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(-1);
            var dId = rule.DesignId;
            var dName = rule.DesignName;
            if (DrawDesignCombo("##design", ref dId, ref dName))
            {
                rule.DesignId = dId;
                rule.DesignName = dName;
                dirty = true;
            }

            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(-1);
            var cId = rule.CollectionId;
            var cName = rule.CollectionName;
            if (DrawCollectionCombo("##col", ref cId, ref cName, allowNone: false))
            {
                rule.CollectionId = cId;
                rule.CollectionName = cName;
                dirty = true;
            }

            ImGui.TableNextColumn();
            if (ImGui.SmallButton("X"))
                removeIdx = i;

            ImGui.PopID();
        }

        ImGui.EndTable();

        if (swap is { } s)
        {
            (_config.DesignRules[s.From], _config.DesignRules[s.To]) = (_config.DesignRules[s.To], _config.DesignRules[s.From]);
            dirty = true;
        }
        else if (removeIdx is { } r)
        {
            _config.DesignRules.RemoveAt(r);
            dirty = true;
        }

        return dirty;
    }

    private bool DrawRaceRulesTable()
    {
        var dirty = false;
        if (_config.RaceRules.Count == 0)
        {
            ImGui.TextColored(MutedColor, "  No race rules yet. Example: Au Ra (All) -> Au Ra Collection, Miqo'te (All) -> Main Collection.");
            return false;
        }

        if (!ImGui.BeginTable("##RaceRulesTable", 6, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            return false;

        ImGui.TableSetupColumn("On",                  ImGuiTableColumnFlags.WidthFixed, 28);
        ImGui.TableSetupColumn("Order",               ImGuiTableColumnFlags.WidthFixed, 54);
        ImGui.TableSetupColumn("Race / Subrace",      ImGuiTableColumnFlags.WidthStretch, 1.1f);
        ImGui.TableSetupColumn("Gender",              ImGuiTableColumnFlags.WidthFixed, 82);
        ImGui.TableSetupColumn("Penumbra Collection", ImGuiTableColumnFlags.WidthStretch, 1.0f);
        ImGui.TableSetupColumn("##Del",               ImGuiTableColumnFlags.WidthFixed, 28);
        ImGui.TableHeadersRow();

        int? removeIdx = null;
        (int From, int To)? swap = null;

        for (var i = 0; i < _config.RaceRules.Count; i++)
        {
            var rule = _config.RaceRules[i];
            ImGui.PushID($"rrule_{i}");
            ImGui.TableNextRow();

            ImGui.TableNextColumn();
            var en = rule.Enabled;
            if (ImGui.Checkbox("##en", ref en))
            {
                rule.Enabled = en;
                dirty = true;
            }

            ImGui.TableNextColumn();
            ImGui.BeginDisabled(i == 0);
            if (ImGui.SmallButton("^"))
                swap = (i, i - 1);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(i == _config.RaceRules.Count - 1);
            if (ImGui.SmallButton("v"))
                swap = (i, i + 1);
            ImGui.EndDisabled();

            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(-1);
            if (ImGui.BeginCombo("##race", rule.RaceTarget.DisplayName().Trim()))
            {
                foreach (var choice in RaceMatchExtensions.AllChoices)
                {
                    var selected = choice == rule.RaceTarget;
                    if (ImGui.Selectable(choice.DisplayName(), selected))
                    {
                        rule.RaceTarget = choice;
                        dirty = true;
                    }
                    if (selected)
                        ImGui.SetItemDefaultFocus();
                }
                ImGui.EndCombo();
            }

            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(-1);
            var gInt = (int)rule.Gender;
            if (ImGui.Combo("##gender", ref gInt, "Any\0Female\0Male\0"))
            {
                rule.Gender = (GenderFilter)gInt;
                dirty = true;
            }

            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(-1);
            var cId = rule.CollectionId;
            var cName = rule.CollectionName;
            if (DrawCollectionCombo("##col", ref cId, ref cName, allowNone: false))
            {
                rule.CollectionId = cId;
                rule.CollectionName = cName;
                dirty = true;
            }

            ImGui.TableNextColumn();
            if (ImGui.SmallButton("X"))
                removeIdx = i;

            ImGui.PopID();
        }

        ImGui.EndTable();

        if (swap is { } s)
        {
            (_config.RaceRules[s.From], _config.RaceRules[s.To]) = (_config.RaceRules[s.To], _config.RaceRules[s.From]);
            dirty = true;
        }
        else if (removeIdx is { } r)
        {
            _config.RaceRules.RemoveAt(r);
            dirty = true;
        }

        return dirty;
    }

    private void DrawCollectionSyncTab()
    {
        ImGui.Spacing();
        ImGui.TextColored(MutedColor, "Tip: Make your Target collection inherit from Source in Penumbra so unmodified mods stay Inherited automatically.");
        ImGui.TextColored(MutedColor, "Pick a built-in remap preset (body type, size, race, or mirror) or customize stackable option-remapping rules.");
        ImGui.Spacing();

        var dirty = false;
        if (ImGui.Button("+ Add Sync Pair"))
        {
            _config.SyncPairs.Add(new SyncPairConfig());
            dirty = true;
        }

        ImGui.Spacing();

        int? removeIdx = null;
        for (var i = 0; i < _config.SyncPairs.Count; i++)
        {
            var pair = _config.SyncPairs[i];
            ImGui.PushID($"pair_{i}");
            ImGui.Separator();
            ImGui.Spacing();

            var en = pair.Enabled;
            if (ImGui.Checkbox("##pairEn", ref en))
            {
                pair.Enabled = en;
                dirty = true;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(170);
            var srcId = pair.SourceCollectionId;
            var srcName = pair.SourceCollectionName;
            if (DrawCollectionCombo("##src", ref srcId, ref srcName, allowNone: false, placeholder: "Source collection..."))
            {
                pair.SourceCollectionId = srcId;
                pair.SourceCollectionName = srcName;
                dirty = true;
            }

            ImGui.SameLine();
            ImGui.TextUnformatted("->");
            ImGui.SameLine();

            ImGui.SetNextItemWidth(170);
            var tgtId = pair.TargetCollectionId;
            var tgtName = pair.TargetCollectionName;
            if (DrawCollectionCombo("##tgt", ref tgtId, ref tgtName, allowNone: false, placeholder: "Target collection..."))
            {
                pair.TargetCollectionId = tgtId;
                pair.TargetCollectionName = tgtName;
                dirty = true;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(185);
            if (ImGui.BeginCombo("##preset", RemapPresets.DisplayName(pair.Preset)))
            {
                foreach (var choice in RemapPresets.AllChoices)
                {
                    var selected = choice == pair.Preset;
                    if (ImGui.Selectable(RemapPresets.DisplayName(choice), selected))
                    {
                        if (choice == RemapPreset.Custom && pair.CustomRules.Count == 0 && pair.Preset != RemapPreset.MirrorOnly)
                            pair.CustomRules = RemapPresets.CreateRules(pair.Preset);
                        pair.Preset = choice;
                        dirty = true;
                    }
                    if (selected)
                        ImGui.SetItemDefaultFocus();
                }
                ImGui.EndCombo();
            }

            if (pair.Preset is not RemapPreset.Custom and not RemapPreset.MirrorOnly)
            {
                ImGui.SameLine();
                if (ImGui.SmallButton("Customize"))
                {
                    pair.CustomRules = RemapPresets.CreateRules(pair.Preset);
                    pair.Preset = RemapPreset.Custom;
                    dirty = true;
                }
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("Copy this preset's rules into Custom Rules so you can edit aliases, add filters, or stack extra rules.");
            }

            ImGui.SameLine();
            if (ImGui.SmallButton("X"))
                removeIdx = i;

            var autoSync = pair.AutoSyncOnChange;
            if (ImGui.Checkbox("Auto-Sync Live", ref autoSync))
            {
                pair.AutoSyncOnChange = autoSync;
                dirty = true;
            }

            ImGui.SameLine();
            var autoRemap = pair.AutoRemapNewMods;
            if (ImGui.Checkbox("Auto-Remap New Mods", ref autoRemap))
            {
                pair.AutoRemapNewMods = autoRemap;
                dirty = true;
            }

            ImGui.SameLine();
            var forceRemap = pair.ForceRemapOnSync;
            if (ImGui.Checkbox("Overwrite Manual Choices", ref forceRemap))
            {
                pair.ForceRemapOnSync = forceRemap;
                dirty = true;
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("When unchecked, any manual non-source option you pick in Target is preserved during sync.");

            var canRun = pair.SourceCollectionId != Guid.Empty
                && pair.TargetCollectionId != Guid.Empty
                && pair.SourceCollectionId != pair.TargetCollectionId;

            ImGui.BeginDisabled(!canRun);
            if (ImGui.Button("Sync All Now"))
                _syncService.SyncPair(pair, dryRun: false);
            ImGui.SameLine();
            if (ImGui.Button("Dry Run Preview"))
                _syncService.SyncPair(pair, dryRun: true);
            ImGui.EndDisabled();

            if (pair.Preset == RemapPreset.Custom)
                dirty |= DrawCustomRulesEditor(pair);

            dirty |= DrawPairScopeAndIgnores(pair);

            ImGui.PopID();
        }

        if (removeIdx is { } idx)
        {
            _config.SyncPairs.RemoveAt(idx);
            dirty = true;
        }

        if (_syncService.LastReport is { } report)
            dirty |= DrawSyncReport(report);

        if (dirty)
            _saveConfig();
    }

    private bool DrawCustomRulesEditor(SyncPairConfig pair)
    {
        var dirty = false;
        if (!ImGui.TreeNode($"Custom Remap Rules ({pair.CustomRules.Count})###rules"))
            return false;

        if (ImGui.SmallButton("+ Add Rule"))
        {
            pair.CustomRules.Add(new RemapRule { Name = $"Rule {pair.CustomRules.Count + 1}" });
            dirty = true;
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(190);
        if (ImGui.BeginCombo("##appendPreset", "Append from preset..."))
        {
            foreach (var choice in RemapPresets.AllChoices)
            {
                if (choice is RemapPreset.MirrorOnly or RemapPreset.Custom)
                    continue;
                if (ImGui.Selectable(RemapPresets.DisplayName(choice)))
                {
                    pair.CustomRules.AddRange(RemapPresets.CreateRules(choice));
                    dirty = true;
                }
            }
            ImGui.EndCombo();
        }

        int? removeRuleIdx = null;
        for (var r = 0; r < pair.CustomRules.Count; r++)
        {
            var rule = pair.CustomRules[r];
            ImGui.PushID($"rule_{r}");
            ImGui.Separator();

            var rEn = rule.Enabled;
            if (ImGui.Checkbox("##ren", ref rEn))
            {
                rule.Enabled = rEn;
                dirty = true;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(180);
            var rName = rule.Name;
            if (ImGui.InputTextWithHint("##rname", "Rule name", ref rName, 128))
            {
                rule.Name = rName;
                dirty = true;
            }

            ImGui.SameLine();
            if (ImGui.SmallButton("Remove Rule"))
                removeRuleIdx = r;

            var srcCsv = JoinCsv(rule.SourceTokens);
            ImGui.SetNextItemWidth(260);
            if (ImGui.InputTextWithHint("Source tokens", "e.g. bibo+, bibo", ref srcCsv, 512))
            {
                rule.SourceTokens = SplitCsv(srcCsv);
                dirty = true;
            }
            ImGui.SameLine();
            var tgtCsv = JoinCsv(rule.TargetTokens);
            ImGui.SetNextItemWidth(260);
            if (ImGui.InputTextWithHint("Target tokens", "e.g. yab, yet another body", ref tgtCsv, 512))
            {
                rule.TargetTokens = SplitCsv(tgtCsv);
                dirty = true;
            }

            var incCsv = JoinCsv(rule.GroupIncludeKeywords);
            ImGui.SetNextItemWidth(260);
            if (ImGui.InputTextWithHint("Only groups containing", "optional, comma-separated", ref incCsv, 512))
            {
                rule.GroupIncludeKeywords = SplitCsv(incCsv);
                dirty = true;
            }
            ImGui.SameLine();
            var excCsv = JoinCsv(rule.GroupExcludeKeywords);
            ImGui.SetNextItemWidth(260);
            if (ImGui.InputTextWithHint("Skip groups containing", "optional, comma-separated", ref excCsv, 1024))
            {
                rule.GroupExcludeKeywords = SplitCsv(excCsv);
                dirty = true;
            }

            var qualCsv = JoinCsv(rule.PreservedQualifiers);
            ImGui.SetNextItemWidth(260);
            if (ImGui.InputTextWithHint("Preserved qualifiers", "optional, e.g. yiggle, buff", ref qualCsv, 512))
            {
                rule.PreservedQualifiers = SplitCsv(qualCsv);
                dirty = true;
            }

            var sib = rule.MatchSiblingGroups;
            if (ImGui.Checkbox("Match Sibling Groups", ref sib))
            {
                rule.MatchSiblingGroups = sib;
                dirty = true;
            }
            ImGui.SameLine();
            var comp = rule.AllowCompoundFallback;
            if (ImGui.Checkbox("Compound Fallback", ref comp))
            {
                rule.AllowCompoundFallback = comp;
                dirty = true;
            }
            ImGui.SameLine();
            var skipComb = rule.SkipCombinedSizeTokens;
            if (ImGui.Checkbox("Skip S/M/L Combined", ref skipComb))
            {
                rule.SkipCombinedSizeTokens = skipComb;
                dirty = true;
            }
            ImGui.SameLine();
            var warn = rule.WarnOnUnmatchedSource;
            if (ImGui.Checkbox("Warn Unmatched", ref warn))
            {
                rule.WarnOnUnmatchedSource = warn;
                dirty = true;
            }

            ImGui.PopID();
        }

        if (removeRuleIdx is { } ri)
        {
            pair.CustomRules.RemoveAt(ri);
            dirty = true;
        }

        ImGui.TreePop();
        return dirty;
    }

    private bool DrawPairScopeAndIgnores(SyncPairConfig pair)
    {
        var dirty = false;
        if (!ImGui.TreeNode($"Scope & Ignored Mods ({pair.IgnoredMods.Count} ignored)###scope"))
            return false;

        var syncEn = pair.SyncEnabled;
        if (ImGui.Checkbox("Sync Enabled", ref syncEn))
        {
            pair.SyncEnabled = syncEn;
            dirty = true;
        }
        ImGui.SameLine();
        var syncPrio = pair.SyncPriority;
        if (ImGui.Checkbox("Sync Priority", ref syncPrio))
        {
            pair.SyncPriority = syncPrio;
            dirty = true;
        }
        ImGui.SameLine();
        var syncOpts = pair.SyncOptions;
        if (ImGui.Checkbox("Sync Options", ref syncOpts))
        {
            pair.SyncOptions = syncOpts;
            dirty = true;
        }

        ImGui.SetNextItemWidth(320);
        if (DrawAddIgnoredModCombo("##addIgnore", pair))
            dirty = true;

        int? removeModIdx = null;
        for (var m = 0; m < pair.IgnoredMods.Count; m++)
        {
            ImGui.PushID($"ign_{m}");
            if (ImGui.SmallButton("X"))
                removeModIdx = m;
            ImGui.SameLine();
            ImGui.TextUnformatted(pair.IgnoredMods[m]);
            ImGui.PopID();
        }

        if (removeModIdx is { } mi)
        {
            pair.IgnoredMods.RemoveAt(mi);
            dirty = true;
        }

        ImGui.TreePop();
        return dirty;
    }

    private bool DrawAddIgnoredModCombo(string label, SyncPairConfig pair)
    {
        var changed = false;
        if (!ImGui.BeginCombo(label, "+ Add ignored mod..."))
            return false;

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##modFilter", "Filter mods...", ref _modSearch, 128);
        ImGui.Separator();

        var existing = new HashSet<string>(pair.IgnoredMods, StringComparer.OrdinalIgnoreCase);
        foreach (var (dir, name) in _mods)
        {
            if (existing.Contains(dir))
                continue;

            if (_modSearch.Length > 0
                && !name.Contains(_modSearch, StringComparison.OrdinalIgnoreCase)
                && !dir.Contains(_modSearch, StringComparison.OrdinalIgnoreCase))
                continue;

            var display = string.Equals(dir, name, StringComparison.Ordinal) ? name : $"{name} ({dir})";
            if (ImGui.Selectable($"{display}###{dir}"))
            {
                pair.IgnoredMods.Add(dir);
                changed = true;
                _modSearch = string.Empty;
            }
        }

        ImGui.EndCombo();
        return changed;
    }

    private bool DrawSyncReport(SyncReport report)
    {
        var dirty = false;
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted($"Last Sync / Preview ({report.SourceCollectionName} -> {report.TargetCollectionName}): {report.UpdatedMods} updated, {report.SkippedMods} unchanged, {report.Warnings.Count} warning(s)");

        var matchingPair = _config.SyncPairs.FirstOrDefault(p =>
            p.SourceCollectionId == report.SourceCollectionId
            && p.TargetCollectionId == report.TargetCollectionId);

        if (ImGui.BeginChild("##SyncReportBox", new Vector2(0, 0), true))
        {
            for (var i = 0; i < report.Warnings.Count; i++)
            {
                var w = report.Warnings[i];
                ImGui.PushID($"warn_{i}");
                if (matchingPair is not null && !string.IsNullOrEmpty(w.ModDir)
                    && !matchingPair.IgnoredMods.Contains(w.ModDir, StringComparer.OrdinalIgnoreCase))
                {
                    if (ImGui.SmallButton("Ignore"))
                    {
                        matchingPair.IgnoredMods.Add(w.ModDir);
                        dirty = true;
                    }
                    ImGui.SameLine();
                }

                ImGui.TextColored(YellowColor, $"[WARN] {w.Message}");
                ImGui.PopID();
            }

            for (var i = 0; i < report.Details.Count; i++)
            {
                var d = report.Details[i];
                ImGui.PushID($"det_{i}");
                if (matchingPair is not null && !string.IsNullOrEmpty(d.ModDir)
                    && !matchingPair.IgnoredMods.Contains(d.ModDir, StringComparer.OrdinalIgnoreCase))
                {
                    if (ImGui.SmallButton("Ignore"))
                    {
                        matchingPair.IgnoredMods.Add(d.ModDir);
                        dirty = true;
                    }
                    ImGui.SameLine();
                }

                ImGui.TextUnformatted(d.Summary);
                ImGui.PopID();
            }
        }
        ImGui.EndChild();
        return dirty;
    }

    private void DrawActivityLogTab()
    {
        ImGui.Spacing();
        if (ImGui.SmallButton("Clear Log"))
            _activity.Clear();

        ImGui.Spacing();
        if (ImGui.BeginChild("##ActivityLogChild", new Vector2(0, 0), true))
        {
            var entries = _activity.Snapshot();
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                var line = $"[{e.Timestamp:HH:mm:ss}] [{e.Category}] {e.Message}";
                if (e.IsWarning)
                    ImGui.TextColored(YellowColor, line);
                else
                    ImGui.TextUnformatted(line);
            }
        }
        ImGui.EndChild();
    }

    private bool DrawCollectionCombo(
        string label,
        ref Guid selectedId,
        ref string selectedName,
        bool allowNone,
        string placeholder = "Select collection...")
    {
        var changed = false;
        var currentId = selectedId;
        var preview = currentId == Guid.Empty
            ? (allowNone ? "(Keep Current)" : placeholder)
            : _collections.FirstOrDefault(c => c.Id == currentId).Name ?? (string.IsNullOrEmpty(selectedName) ? currentId.ToString()[..8] : selectedName);

        if (!ImGui.BeginCombo(label, preview))
            return false;

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##colFilter", "Filter collections...", ref _collectionSearch, 128);
        ImGui.Separator();

        if (allowNone)
        {
            var isNone = selectedId == Guid.Empty;
            if (ImGui.Selectable("(Keep Current)", isNone))
            {
                selectedId = Guid.Empty;
                selectedName = string.Empty;
                changed = true;
            }
        }

        foreach (var (id, name) in _collections)
        {
            if (_collectionSearch.Length > 0 && !name.Contains(_collectionSearch, StringComparison.OrdinalIgnoreCase))
                continue;

            var isSel = id == selectedId;
            if (ImGui.Selectable($"{name}###{id}", isSel))
            {
                selectedId = id;
                selectedName = name;
                changed = true;
                _collectionSearch = string.Empty;
            }
            if (isSel)
                ImGui.SetItemDefaultFocus();
        }

        ImGui.EndCombo();
        return changed;
    }

    private bool DrawDesignCombo(string label, ref Guid selectedId, ref string selectedName)
    {
        var changed = false;
        var currentId = selectedId;
        var found = _designs.FirstOrDefault(d => d.Id == currentId);
        var preview = currentId == Guid.Empty
            ? "Select Glamourer design..."
            : found.Id != Guid.Empty
                ? (string.IsNullOrEmpty(found.FullPath) ? found.DisplayName : found.FullPath)
                : (string.IsNullOrEmpty(selectedName) ? currentId.ToString()[..8] : selectedName);

        if (!ImGui.BeginCombo(label, preview))
            return false;

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##desFilter", "Filter designs...", ref _designSearch, 128);
        ImGui.Separator();

        foreach (var d in _designs)
        {
            var display = string.IsNullOrEmpty(d.FullPath) ? d.DisplayName : d.FullPath;
            if (_designSearch.Length > 0 && !display.Contains(_designSearch, StringComparison.OrdinalIgnoreCase))
                continue;

            var isSel = d.Id == selectedId;
            if (ImGui.Selectable($"{display}###{d.Id}", isSel))
            {
                selectedId = d.Id;
                selectedName = d.DisplayName;
                changed = true;
                _designSearch = string.Empty;
            }
            if (isSel)
                ImGui.SetItemDefaultFocus();
        }

        ImGui.EndCombo();
        return changed;
    }

    private static string JoinCsv(IReadOnlyList<string> values)
        => string.Join(", ", values);

    private static List<string> SplitCsv(string csv)
        => csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => s.Length > 0)
            .ToList();
}
