using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace CollectionSync.Ui;

internal static class UiIcons
{
    public static bool IconButton(string id, FontAwesomeIcon icon, string tooltip)
    {
        var clicked = ImGuiComponents.IconButton(id, icon, DefaultFrameHeightSize());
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
            hoveredColor: UiPalette.DangerHover,
            size: DefaultFrameHeightSize());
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

    /// <summary>
    /// A yellow warning icon for a row of full-height controls, explained by a wrapped tooltip that's only
    /// built while the icon is hovered.
    /// </summary>
    public static void WarningIcon(Func<string> tooltip)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, UiPalette.Yellow))
            InlineIcon(FontAwesomeIcon.ExclamationTriangle);
        if (!ImGui.IsItemHovered())
            return;

        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 25f);
        ImGui.TextUnformatted(tooltip());
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    public static float InlineIconWidth(FontAwesomeIcon icon)
    {
        using (ImRaii.PushFont(UiBuilder.IconFont))
            return ImGui.CalcTextSize(icon.ToIconString()).X;
    }

    public static float IconButtonWidth(FontAwesomeIcon icon)
    {
        Vector2 glyphSize;
        using (ImRaii.PushFont(UiBuilder.IconFont))
            glyphSize = ImGui.CalcTextSize(icon.ToIconString());
        return glyphSize.X + ImGui.GetStyle().FramePadding.X * 2f;
    }

    private static Vector2 DefaultFrameHeightSize()
    {
        var scale = ImGuiHelpers.GlobalScale > 0f ? ImGuiHelpers.GlobalScale : 1f;
        return new Vector2(0f, ImGui.GetFrameHeight() / scale);
    }
}
