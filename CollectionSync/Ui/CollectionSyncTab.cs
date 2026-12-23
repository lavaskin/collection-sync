using System.Numerics;
using CollectionSync.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace CollectionSync.Ui;

internal sealed class CollectionSyncTab
{
    private readonly Configuration         _config;
    private readonly Action                _saveConfig;
    private readonly CollectionSyncService _syncService;
    private readonly ExternalListsPanel    _lists;

    // Preserves in-progress comma/space edits while an InputText is focused, so typing
    // "bibo+, " or "au ra" isn't immediately normalized back on the next frame.
    private readonly Dictionary<(RemapRule Rule, string Field), string> _csvDrafts = [];

    public CollectionSyncTab(
        Configuration config,
        Action saveConfig,
        CollectionSyncService syncService,
        ExternalListsPanel lists)
    {
        _config      = config;
        _saveConfig  = saveConfig;
        _syncService = syncService;
        _lists       = lists;
    }

    public void Draw()
    {
        ImGui.Spacing();
        ImGui.TextColored(UiPalette.Muted, "Tip: Make your Target collection inherit from Source in Penumbra so unmodified mods stay Inherited automatically.");
        ImGui.TextColored(UiPalette.Muted, "Pick a built-in remap preset (body type, size, race, or mirror) or customize stackable option-remapping rules.");
        ImGui.Spacing();

        var dirty = false;
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Plus, "Add Sync Pair"))
        {
            _config.SyncPairs.Add(new SyncPairConfig());
            dirty = true;
        }

        ImGui.Spacing();

        int? removeIdx = null;
        for (var i = 0; i < _config.SyncPairs.Count; i++)
        {
            if (i > 0)
                ImGui.Spacing();

            var pair = _config.SyncPairs[i];
            ImGui.PushID($"pair_{i}");

            dirty |= DrawPairCard(pair, out var removeRequested);
            if (removeRequested)
                removeIdx = i;

            ImGui.PopID();
        }

        if (removeIdx is { } idx)
        {
            ClearDraftsForPair(_config.SyncPairs[idx]);
            _config.SyncPairs.RemoveAt(idx);
            dirty = true;
        }

        if (_syncService.LastReport is { } report)
            dirty |= DrawSyncReport(report);

        if (dirty)
            _saveConfig();
    }

    private bool DrawPairCard(SyncPairConfig pair, out bool removeRequested)
    {
        var dirty = false;
        removeRequested = false;

        var scale = ImGuiHelpers.GlobalScale > 0f ? ImGuiHelpers.GlobalScale : 1f;
        const ImGuiTableFlags cardFlags =
            ImGuiTableFlags.BordersOuter
            | ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.PadOuterX;

        using var cellPadding = ImRaii.PushStyle(ImGuiStyleVar.CellPadding, new Vector2(8f * scale, 6f * scale));
        if (!ImGui.BeginTable("##pairCard", 1, cardFlags))
            return false;

        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        dirty |= DrawPairCollectionsBand(pair, scale, out removeRequested);

        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        dirty |= DrawPairRuleBand(pair, scale);

        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        dirty |= DrawPairOptionsAndActionsBand(pair);

        ImGui.EndTable();
        return dirty;
    }

    private bool DrawPairCollectionsBand(SyncPairConfig pair, float scale, out bool removeRequested)
    {
        var dirty = false;
        removeRequested = false;

        var en = pair.Enabled;
        if (ImGui.Checkbox("##pairEn", ref en))
        {
            pair.Enabled = en;
            dirty = true;
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Enable or disable this sync pair");

        var itemSpacing = ImGui.GetStyle().ItemSpacing.X;
        var arrowWidth = UiIcons.InlineIconWidth(FontAwesomeIcon.ArrowRight);
        var trashWidth = UiIcons.IconButtonWidth(FontAwesomeIcon.Trash);

        ImGui.SameLine();
        var availAfterCheck = ImGui.GetContentRegionAvail().X;
        var totalFixed = arrowWidth + trashWidth + (itemSpacing * 3f);
        var comboWidth = MathF.Max(110f * scale, MathF.Floor((availAfterCheck - totalFixed) * 0.5f));

        ImGui.SetNextItemWidth(comboWidth);
        var srcId = pair.SourceCollectionId;
        var srcName = pair.SourceCollectionName;
        if (_lists.DrawCollectionCombo("##src", ref srcId, ref srcName, allowNone: false, placeholder: "Source collection..."))
        {
            pair.SourceCollectionId = srcId;
            pair.SourceCollectionName = srcName;
            dirty = true;
        }

        ImGui.SameLine();
        UiIcons.InlineIcon(FontAwesomeIcon.ArrowRight);
        ImGui.SameLine();

        ImGui.SetNextItemWidth(comboWidth);
        var tgtId = pair.TargetCollectionId;
        var tgtName = pair.TargetCollectionName;
        if (_lists.DrawCollectionCombo("##tgt", ref tgtId, ref tgtName, allowNone: false, placeholder: "Target collection..."))
        {
            pair.TargetCollectionId = tgtId;
            pair.TargetCollectionName = tgtName;
            dirty = true;
        }

        ImGui.SameLine();
        var remaining = ImGui.GetContentRegionAvail().X;
        if (remaining > trashWidth)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + remaining - trashWidth);
        if (UiIcons.TrashButton("##delPair", "Delete sync pair"))
            removeRequested = true;

        return dirty;
    }

    private bool DrawPairRuleBand(SyncPairConfig pair, float scale)
    {
        var dirty = false;

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Rule");
        ImGui.SameLine();

        ImGui.SetNextItemWidth(200f * scale);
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
            if (ImGui.Button("Customize"))
            {
                pair.CustomRules = RemapPresets.CreateRules(pair.Preset);
                pair.Preset = RemapPreset.Custom;
                dirty = true;
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Copy this preset's rules into Custom Rules so you can edit aliases, add filters, or stack extra rules.");
        }

        if (pair.Preset == RemapPreset.Custom)
            dirty |= DrawCustomRulesEditor(pair);

        return dirty;
    }

    private bool DrawPairOptionsAndActionsBand(SyncPairConfig pair)
    {
        var dirty = false;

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
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Sync, "Sync All Now"))
            _syncService.SyncPair(pair, dryRun: false);
        ImGui.SameLine();
        if (ImGui.Button("Dry Run Preview"))
            _syncService.SyncPair(pair, dryRun: true);
        ImGui.EndDisabled();

        dirty |= DrawPairScopeAndIgnores(pair);

        return dirty;
    }

    private bool DrawCustomRulesEditor(SyncPairConfig pair)
    {
        var dirty = false;
        if (!ImGui.TreeNode($"Custom Remap Rules ({pair.CustomRules.Count})###rules"))
            return false;

        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Plus, "Add Rule"))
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
            if (UiIcons.TrashButton("##delRule", "Remove rule"))
                removeRuleIdx = r;

            if (ImGui.BeginTable("##ruleFields", 2, ImGuiTableFlags.SizingStretchSame))
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                dirty |= DrawCsvInput(rule, "src", "Source tokens", "e.g. bibo+, bibo", rule.SourceTokens, v => rule.SourceTokens = v, 512);
                ImGui.TableNextColumn();
                dirty |= DrawCsvInput(rule, "tgt", "Target tokens", "e.g. yab, yet another body", rule.TargetTokens, v => rule.TargetTokens = v, 512);

                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                dirty |= DrawCsvInput(rule, "inc", "Only groups containing", "optional, comma-separated", rule.GroupIncludeKeywords, v => rule.GroupIncludeKeywords = v, 512);
                ImGui.TableNextColumn();
                dirty |= DrawCsvInput(rule, "exc", "Skip groups containing", "optional, comma-separated", rule.GroupExcludeKeywords, v => rule.GroupExcludeKeywords = v, 1024);

                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                dirty |= DrawCsvInput(rule, "qual", "Preserved qualifiers", "optional, e.g. yiggle, buff", rule.PreservedQualifiers, v => rule.PreservedQualifiers = v, 512);
                ImGui.TableNextColumn();

                ImGui.EndTable();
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
            ClearDraftsForRule(pair.CustomRules[ri]);
            pair.CustomRules.RemoveAt(ri);
            dirty = true;
        }

        ImGui.TreePop();
        return dirty;
    }

    private bool DrawCsvInput(
        RemapRule rule,
        string fieldKey,
        string label,
        string hint,
        IReadOnlyList<string> currentValues,
        Action<List<string>> setValues,
        int maxLength)
    {
        var key = (rule, fieldKey);
        var text = _csvDrafts.TryGetValue(key, out var draft) ? draft : JoinCsv(currentValues);

        ImGui.TextUnformatted(label);
        ImGui.SetNextItemWidth(-1);
        var edited = ImGui.InputTextWithHint($"##{fieldKey}", hint, ref text, maxLength);
        if (edited)
        {
            _csvDrafts[key] = text;
            setValues(SplitCsv(text));
        }

        if (!ImGui.IsItemActive())
            _csvDrafts.Remove(key);

        return edited;
    }

    private void ClearDraftsForPair(SyncPairConfig pair)
    {
        foreach (var rule in pair.CustomRules)
            ClearDraftsForRule(rule);
    }

    private void ClearDraftsForRule(RemapRule rule)
    {
        foreach (var key in _csvDrafts.Keys.Where(k => ReferenceEquals(k.Rule, rule)).ToList())
            _csvDrafts.Remove(key);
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
        if (_lists.DrawAddIgnoredModCombo("##addIgnore", pair))
            dirty = true;

        int? removeModIdx = null;
        for (var m = 0; m < pair.IgnoredMods.Count; m++)
        {
            ImGui.PushID($"ign_{m}");
            if (UiIcons.IconButton("##delIgn", FontAwesomeIcon.Times, "Remove from ignored"))
                removeModIdx = m;
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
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
                dirty |= DrawIgnoreButton(matchingPair, w.ModDir);
                ImGui.TextColored(UiPalette.Yellow, $"[WARN] {w.Message}");
                ImGui.PopID();
            }

            for (var i = 0; i < report.Details.Count; i++)
            {
                var d = report.Details[i];
                ImGui.PushID($"det_{i}");
                dirty |= DrawIgnoreButton(matchingPair, d.ModDir);
                ImGui.TextUnformatted(d.Summary);
                ImGui.PopID();
            }
        }
        ImGui.EndChild();
        return dirty;
    }

    private static bool DrawIgnoreButton(SyncPairConfig? pair, string modDir)
    {
        if (pair is null
            || string.IsNullOrEmpty(modDir)
            || pair.IgnoredMods.Contains(modDir, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        var ignored = false;
        if (ImGui.SmallButton("Ignore"))
        {
            pair.IgnoredMods.Add(modDir);
            ignored = true;
        }

        ImGui.SameLine();
        return ignored;
    }

    private static string JoinCsv(IReadOnlyList<string> values)
        => string.Join(", ", values);

    private static List<string> SplitCsv(string csv)
        => csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => s.Length > 0)
            .ToList();
}
