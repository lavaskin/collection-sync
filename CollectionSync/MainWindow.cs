using System.Numerics;
using CollectionSync.Ui;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Windowing;

namespace CollectionSync;

public sealed class MainWindow : Window
{
    private readonly ExternalListsPanel _lists;
    private readonly AutoSwitcherTab    _autoSwitcherTab;
    private readonly CollectionSyncTab  _collectionSyncTab;
    private readonly ActivityLogTab     _activityLogTab;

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
        _lists             = new ExternalListsPanel(penumbra, glamourer, switcherService);
        _autoSwitcherTab   = new AutoSwitcherTab(config, saveConfig, switcherService, _lists);
        _collectionSyncTab = new CollectionSyncTab(config, saveConfig, syncService, _lists);
        _activityLogTab    = new ActivityLogTab(activity);

        Size = new Vector2(820, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(600, 400),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void OnOpen()
        => _lists.Refresh(force: true);

    public override void Draw()
    {
        _lists.Refresh(force: false);
        DrawHeaderBar();
        ImGui.Separator();

        if (ImGui.BeginTabBar("##MainTabs"))
        {
            if (ImGui.BeginTabItem("Auto-Switcher (Designs & Races)"))
            {
                _autoSwitcherTab.Draw();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Collection Sync"))
            {
                _collectionSyncTab.Draw();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Activity Log"))
            {
                _activityLogTab.Draw();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }
    }

    private void DrawHeaderBar()
    {
        var penumbraOk  = _lists.IsPenumbraAvailable;
        var glamourerOk = _lists.IsGlamourerAvailable;

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(penumbraOk ? UiPalette.Green : UiPalette.Red, penumbraOk ? "Penumbra: OK" : "Penumbra: Unavailable");
        ImGui.SameLine();
        ImGui.TextDisabled("|");
        ImGui.SameLine();
        ImGui.TextColored(glamourerOk ? UiPalette.Green : UiPalette.Red, glamourerOk ? "Glamourer: OK" : "Glamourer: Unavailable");
        ImGui.SameLine();

        var buttonWidth = ImGuiComponents.GetIconButtonWithTextWidth(FontAwesomeIcon.Redo, "Refresh Lists");
        var avail = ImGui.GetContentRegionAvail().X;
        if (avail > buttonWidth)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + avail - buttonWidth);
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Redo, "Refresh Lists"))
            _lists.Refresh(force: true);
    }
}
