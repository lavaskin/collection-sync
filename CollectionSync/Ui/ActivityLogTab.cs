using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace CollectionSync.Ui;

internal sealed class ActivityLogTab
{
    private readonly ActivityLog _activity;

    public ActivityLogTab(ActivityLog activity)
        => _activity = activity;

    public void Draw()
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
                    ImGui.TextColored(UiPalette.Yellow, line);
                else
                    ImGui.TextUnformatted(line);
            }
        }
        ImGui.EndChild();
    }
}
