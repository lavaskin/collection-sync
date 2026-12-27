using CollectionSync.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace CollectionSync.Ui;

internal sealed class AutoSwitcherTab
{
    private readonly Configuration             _config;
    private readonly Action                    _saveConfig;
    private readonly CollectionSwitcherService _switcherService;
    private readonly ExternalListsPanel        _lists;

    public AutoSwitcherTab(
        Configuration config,
        Action saveConfig,
        CollectionSwitcherService switcherService,
        ExternalListsPanel lists)
    {
        _config          = config;
        _saveConfig      = saveConfig;
        _switcherService = switcherService;
        _lists           = lists;
    }

    public void Draw()
    {
        ImGui.Spacing();
        DrawStatusRow();
        ImGui.Spacing();

        var dirty = false;
        if (ImGui.BeginTable("##AutoSwitcherOptions", 2, ImGuiTableFlags.SizingFixedFit))
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            var enabled = _config.EnableAutoSwitcher;
            if (ImGui.Checkbox("Enable Auto-Switcher", ref enabled))
            {
                _config.EnableAutoSwitcher = enabled;
                dirty = true;
                if (enabled)
                    _switcherService.ScheduleEvaluation(50);
            }

            ImGui.TableNextColumn();
            var ignoreHair = _config.IgnoreHairAndMakeupInMatch;
            if (ImGui.Checkbox("Ignore Hair/Makeup in Design Match", ref ignoreHair))
            {
                _config.IgnoreHairAndMakeupInMatch = ignoreHair;
                dirty = true;
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Ignore Hairstyle, Hair Color, Highlights, Face Paint, and Lipstick when matching a Glamourer Design rule.\nRecommended so changing your hair does not break your design match.");

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            var redraw = _config.RedrawOnCollectionSwitch;
            if (ImGui.Checkbox("Redraw Self on Switch", ref redraw))
            {
                _config.RedrawOnCollectionSwitch = redraw;
                dirty = true;
            }

            ImGui.TableNextColumn();
            var switchUi = _config.AlsoSwitchSelectedUi;
            if (ImGui.Checkbox("Also Switch Penumbra Selected (UI) Collection", ref switchUi))
            {
                _config.AlsoSwitchSelectedUi = switchUi;
                dirty = true;
            }

            ImGui.EndTable();
        }

        ImGui.SetNextItemWidth(260);
        var fbId = _config.FallbackCollectionId;
        var fbName = _config.FallbackCollectionName;
        if (_lists.DrawCollectionCombo("Fallback Collection (when no rule matches)", ref fbId, ref fbName, allowNone: true))
        {
            _config.FallbackCollectionId = fbId;
            _config.FallbackCollectionName = fbName;
            dirty = true;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Design Rules (checked first, top to bottom)");
        ImGui.SameLine();
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Plus, "Add Design Rule"))
        {
            _config.DesignRules.Add(new DesignCollectionRule());
            dirty = true;
        }

        dirty |= DrawDesignRulesTable();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Race / Subrace Rules (fallback if no Design Rule matches)");
        ImGui.SameLine();
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Plus, "Add Race Rule"))
        {
            _config.RaceRules.Add(new RaceCollectionRule());
            dirty = true;
        }

        dirty |= DrawRaceRulesTable();

        if (dirty)
            _saveConfig();
    }

    private void DrawStatusRow()
    {
        const string evaluateLabel = "Evaluate Now";

        var status = _switcherService.LastStatus;
        var raceText = status.CurrentClan.HasValue
            ? $"{RaceMatchExtensions.ClanDisplayName(status.CurrentClan.Value)} ({(status.CurrentGender == 0 ? "Male" : "Female")})"
            : "Unknown";

        var style = ImGui.GetStyle();
        var buttonWidth = ImGui.CalcTextSize(evaluateLabel).X + (style.FramePadding.X * 2f);
        var buttonX = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - buttonWidth;

        ImGui.AlignTextToFramePadding();
        ImGui.PushTextWrapPos(buttonX - style.ItemSpacing.X);
        ImGui.TextColored(UiPalette.Muted, $"Detected: {raceText}   |   Matched: {status.MatchedRuleDescription}   |   Your Character: {status.ActiveCollectionName}");
        ImGui.PopTextWrapPos();
        ImGui.SameLine(buttonX);
        if (ImGui.Button(evaluateLabel))
            _switcherService.EvaluateAndSwitch(forceLog: true);
    }

    private bool DrawDesignRulesTable()
    {
        var dirty = false;
        if (_config.DesignRules.Count == 0)
        {
            ImGui.TextColored(UiPalette.Muted, "  No design-specific rules yet. Add one to assign a specific Glamourer design to a Penumbra collection.");
            return false;
        }

        if (!ImGui.BeginTable("##DesignRulesTable", 5, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            return false;

        var lookalikesByRule = _switcherService.UpdateLookalikes(_lists.DesignIds);

        var orderColWidth = OrderColumnWidth();
        var delColWidth = UiIcons.IconButtonWidth(FontAwesomeIcon.Trash) + 4f;

        ImGui.TableSetupColumn("On",                  ImGuiTableColumnFlags.WidthFixed, 28);
        ImGui.TableSetupColumn("Order",               ImGuiTableColumnFlags.WidthFixed, orderColWidth);
        ImGui.TableSetupColumn("Glamourer Design",    ImGuiTableColumnFlags.WidthStretch, 1.3f);
        ImGui.TableSetupColumn("Penumbra Collection", ImGuiTableColumnFlags.WidthStretch, 1.0f);
        ImGui.TableSetupColumn("##Del",               ImGuiTableColumnFlags.WidthFixed, delColWidth);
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
            DrawOrderButtons(i, _config.DesignRules.Count, ref swap);

            ImGui.TableNextColumn();
            var lookalikes = lookalikesByRule.GetValueOrDefault(i);
            ImGui.SetNextItemWidth(lookalikes is null
                ? -1
                : -(UiIcons.InlineIconWidth(FontAwesomeIcon.ExclamationTriangle) + ImGui.GetStyle().ItemInnerSpacing.X));
            var dId = rule.DesignId;
            var dName = rule.DesignName;
            if (_lists.DrawDesignCombo("##design", ref dId, ref dName))
            {
                rule.DesignId = dId;
                rule.DesignName = dName;
                dirty = true;
            }
            if (lookalikes is not null)
            {
                ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
                UiIcons.WarningIcon(() => LookalikeTooltip(lookalikes));
            }

            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(-1);
            var cId = rule.CollectionId;
            var cName = rule.CollectionName;
            if (_lists.DrawCollectionCombo("##col", ref cId, ref cName, allowNone: false))
            {
                rule.CollectionId = cId;
                rule.CollectionName = cName;
                dirty = true;
            }

            ImGui.TableNextColumn();
            if (UiIcons.TrashButton("##del", "Delete rule"))
                removeIdx = i;

            ImGui.PopID();
        }

        ImGui.EndTable();
        dirty |= ApplyRowMutation(_config.DesignRules, swap, removeIdx);
        return dirty;
    }

    private string LookalikeTooltip(RuleLookalikes lookalikes)
    {
        var sentences = new List<string>();
        if (lookalikes.DesignIds.Count > 0)
        {
            var applied = lookalikes.DesignIds.Count == 1 ? "either one" : "any of them";
            var used    = lookalikes.EarlierRuleWins ? "a rule above this one" : "this rule";
            sentences.Add($"Looks the same as {JoinDesignNames(lookalikes.DesignIds)}, so applying {applied} uses {used}.");
        }
        if (lookalikes.CaughtDesignIds.Count > 0)
        {
            var looks   = sentences.Count == 0 ? "Looks" : "Also looks";
            var applied = lookalikes.CaughtDesignIds.Count == 1 ? "that one" : "any of those";
            sentences.Add($"{looks} the same as {JoinDesignNames(lookalikes.CaughtDesignIds)}, so applying {applied} uses this rule, while this rule's own design uses a rule above.");
        }

        // With several lookalikes, only changing the rule's own design tells it apart from all of them.
        var toChange = lookalikes.DesignIds.Count + lookalikes.CaughtDesignIds.Count == 1 ? "one of them" : "this rule's design";
        sentences.Add(lookalikes.MatchedByGear
            ? $"Change a piece of gear in {toChange}."
            : $"Change something small in {toChange}, like height or bust size.");

        var tooltip = string.Join(" ", sentences);
        return _config.IgnoreHairAndMakeupInMatch
            ? $"{tooltip}\n\nHair and makeup don't count, since they're ignored in design matches."
            : tooltip;
    }

    private string JoinDesignNames(IReadOnlyList<Guid> designIds)
        => DesignLookalikes.JoinNames(designIds.Select(id => _lists.DesignName(id)).ToList());

    private bool DrawRaceRulesTable()
    {
        var dirty = false;
        if (_config.RaceRules.Count == 0)
        {
            ImGui.TextColored(UiPalette.Muted, "  No race rules yet. Example: Au Ra (All) -> Au Ra Collection, Miqo'te (All) -> Main Collection.");
            return false;
        }

        if (!ImGui.BeginTable("##RaceRulesTable", 6, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            return false;

        var orderColWidth = OrderColumnWidth();
        var delColWidth = UiIcons.IconButtonWidth(FontAwesomeIcon.Trash) + 4f;

        ImGui.TableSetupColumn("On",                  ImGuiTableColumnFlags.WidthFixed, 28);
        ImGui.TableSetupColumn("Order",               ImGuiTableColumnFlags.WidthFixed, orderColWidth);
        ImGui.TableSetupColumn("Race / Subrace",      ImGuiTableColumnFlags.WidthStretch, 1.1f);
        ImGui.TableSetupColumn("Gender",              ImGuiTableColumnFlags.WidthFixed, 82);
        ImGui.TableSetupColumn("Penumbra Collection", ImGuiTableColumnFlags.WidthStretch, 1.0f);
        ImGui.TableSetupColumn("##Del",               ImGuiTableColumnFlags.WidthFixed, delColWidth);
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
            DrawOrderButtons(i, _config.RaceRules.Count, ref swap);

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
            if (_lists.DrawCollectionCombo("##col", ref cId, ref cName, allowNone: false))
            {
                rule.CollectionId = cId;
                rule.CollectionName = cName;
                dirty = true;
            }

            ImGui.TableNextColumn();
            if (UiIcons.TrashButton("##del", "Delete rule"))
                removeIdx = i;

            ImGui.PopID();
        }

        ImGui.EndTable();
        dirty |= ApplyRowMutation(_config.RaceRules, swap, removeIdx);
        return dirty;
    }

    private static float OrderColumnWidth()
        => UiIcons.IconButtonWidth(FontAwesomeIcon.ArrowUp)
            + UiIcons.IconButtonWidth(FontAwesomeIcon.ArrowDown)
            + ImGui.GetStyle().ItemInnerSpacing.X
            + 4f;

    private static void DrawOrderButtons(int index, int count, ref (int From, int To)? swap)
    {
        ImGui.BeginDisabled(index == 0);
        if (UiIcons.IconButton("##up", FontAwesomeIcon.ArrowUp, "Move up"))
            swap = (index, index - 1);
        ImGui.EndDisabled();
        ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
        ImGui.BeginDisabled(index == count - 1);
        if (UiIcons.IconButton("##down", FontAwesomeIcon.ArrowDown, "Move down"))
            swap = (index, index + 1);
        ImGui.EndDisabled();
    }

    private static bool ApplyRowMutation<T>(List<T> items, (int From, int To)? swap, int? removeIdx)
    {
        if (swap is { } s)
        {
            (items[s.From], items[s.To]) = (items[s.To], items[s.From]);
            return true;
        }

        if (removeIdx is { } r)
        {
            items.RemoveAt(r);
            return true;
        }

        return false;
    }
}
