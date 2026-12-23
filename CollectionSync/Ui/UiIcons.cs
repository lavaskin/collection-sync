using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;

namespace CollectionSync.Ui;

internal static class UiIcons
{
    public static bool IconButton(string id, FontAwesomeIcon icon, string tooltip)
    {
        var clicked = ImGuiComponents.IconButton(id, icon);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(tooltip);
        return clicked;
    }

    public static bool TrashButton(string id, string tooltip)
    {
        var clicked = ImGuiComponents.IconButton(
            id,
            FontAwesomeIcon.Trash,
            defaultColor: null,
            activeColor: UiPalette.DangerActive,
            hoveredColor: UiPalette.DangerHover);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(tooltip);
        return clicked;
    }

    public static void InlineIcon(FontAwesomeIcon icon)
    {
        ImGui.AlignTextToFramePadding();
        using (ImRaii.PushFont(UiBuilder.IconFont))
            ImGui.TextUnformatted(icon.ToIconString());
    }

    public static float IconButtonWidth(FontAwesomeIcon icon)
    {
        Vector2 glyphSize;
        using (ImRaii.PushFont(UiBuilder.IconFont))
            glyphSize = ImGui.CalcTextSize(icon.ToIconString());
        return glyphSize.X + ImGui.GetStyle().FramePadding.X * 2f;
    }
}
