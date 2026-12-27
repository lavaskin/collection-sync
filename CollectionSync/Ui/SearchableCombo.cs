using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CollectionSync.Ui;

internal static class UiPalette
{
    public static readonly Vector4 Green        = new(0.45f, 0.90f, 0.50f, 1.0f);
    public static readonly Vector4 Yellow       = new(0.95f, 0.80f, 0.35f, 1.0f);
    public static readonly Vector4 Red          = new(0.95f, 0.40f, 0.40f, 1.0f);
    public static readonly Vector4 Muted        = new(0.68f, 0.68f, 0.72f, 1.0f);
    public static readonly Vector4 DangerHover  = new(0.75f, 0.22f, 0.22f, 0.85f);
    public static readonly Vector4 DangerActive = new(0.88f, 0.25f, 0.25f, 1.00f);
}

internal sealed class ExternalListsPanel
{
    private const float MaxPopupWidth  = 450f;
    private const int   MaxVisibleRows = 10;

    private readonly PenumbraBridge            _penumbra;
    private readonly GlamourerBridge           _glamourer;
    private readonly CollectionSwitcherService _switcherService;

    private List<(Guid Id, string Name)>    _collections      = [];
    private List<GlamourerDesignEntry>      _designs          = [];
    private List<(string Dir, string Name)> _mods             = [];
    private DateTime                        _lastRefreshUtc   = DateTime.MinValue;
    private string                          _collectionSearch = string.Empty;
    private string                          _designSearch     = string.Empty;
    private string                          _modSearch        = string.Empty;

    public ExternalListsPanel(
        PenumbraBridge penumbra,
        GlamourerBridge glamourer,
        CollectionSwitcherService switcherService)
    {
        _penumbra        = penumbra;
        _glamourer       = glamourer;
        _switcherService = switcherService;
    }

    public bool IsPenumbraAvailable  => _collections.Count > 0 || _penumbra.IsAvailable;
    public bool IsGlamourerAvailable => _designs.Count > 0 || _glamourer.IsAvailable;

    public IReadOnlyList<Guid> DesignIds { get; private set; } = [];

    public void Refresh(bool force)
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
        DesignIds = _designs.Select(d => d.Id).ToList();
        _switcherService.InvalidateDesignCache();
        if (force)
            _switcherService.RecheckLookalikes();
    }

    public bool DrawCollectionCombo(
        string label,
        ref Guid selectedId,
        ref string selectedName,
        bool allowNone,
        string placeholder = "Select collection...")
    {
        var currentId = selectedId;
        var preview = currentId == Guid.Empty
            ? (allowNone ? "(Keep Current)" : placeholder)
            : _collections.FirstOrDefault(c => c.Id == currentId).Name
                ?? (string.IsNullOrEmpty(selectedName) ? currentId.ToString()[..8] : selectedName);

        var nextId = selectedId;
        var nextName = selectedName;
        var changed = DrawSearchableCombo(
            label,
            preview,
            "##colFilter",
            "Filter collections...",
            ref _collectionSearch,
            _collections,
            static c => c.Name,
            static c => c.Id.ToString(),
            c => c.Id == currentId,
            static (c, q) => c.Name.Contains(q, StringComparison.OrdinalIgnoreCase),
            c =>
            {
                nextId = c.Id;
                nextName = c.Name;
            },
            leadingLabel: allowNone ? "(Keep Current)" : null,
            leadingSelected: currentId == Guid.Empty,
            onSelectLeading: allowNone
                ? () =>
                {
                    nextId = Guid.Empty;
                    nextName = string.Empty;
                }
                : null);

        if (changed)
        {
            selectedId = nextId;
            selectedName = nextName;
        }

        return changed;
    }

    public bool DrawDesignCombo(string label, ref Guid selectedId, ref string selectedName)
    {
        var currentId = selectedId;
        var preview = currentId == Guid.Empty
            ? "Select Glamourer design..."
            : DesignName(currentId, selectedName);

        var nextId = selectedId;
        var nextName = selectedName;
        var changed = DrawSearchableCombo(
            label,
            preview,
            "##desFilter",
            "Filter designs...",
            ref _designSearch,
            _designs,
            DesignDisplay,
            static d => d.Id.ToString(),
            d => d.Id == currentId,
            static (d, q) => DesignDisplay(d).Contains(q, StringComparison.OrdinalIgnoreCase),
            d =>
            {
                nextId = d.Id;
                nextName = d.DisplayName;
            });

        if (changed)
        {
            selectedId = nextId;
            selectedName = nextName;
        }

        return changed;
    }

    /// <summary>A design's name, or <paramref name="savedName"/> or its short ID when it's no longer in Glamourer.</summary>
    public string DesignName(Guid id, string savedName = "")
    {
        var found = _designs.FirstOrDefault(d => d.Id == id);
        if (found.Id != Guid.Empty)
            return DesignDisplay(found);

        return string.IsNullOrEmpty(savedName) ? id.ToString()[..8] : savedName;
    }

    public bool DrawAddIgnoredModCombo(string label, SyncPairConfig pair)
    {
        var existing = new HashSet<string>(pair.IgnoredMods, StringComparer.OrdinalIgnoreCase);
        var available = _mods.Where(m => !existing.Contains(m.Dir)).ToList();

        return DrawSearchableCombo(
            label,
            "Add ignored mod...",
            "##modFilter",
            "Filter mods...",
            ref _modSearch,
            available,
            static m => string.Equals(m.Dir, m.Name, StringComparison.Ordinal) ? m.Name : $"{m.Name} ({m.Dir})",
            static m => m.Dir,
            static _ => false,
            static (m, q) =>
                m.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || m.Dir.Contains(q, StringComparison.OrdinalIgnoreCase),
            m => pair.IgnoredMods.Add(m.Dir));
    }

    private static bool DrawSearchableCombo<T>(
        string label,
        string preview,
        string filterId,
        string filterHint,
        ref string searchText,
        IReadOnlyList<T> items,
        Func<T, string> getDisplay,
        Func<T, string> getItemId,
        Func<T, bool> isSelected,
        Func<T, string, bool> matchesFilter,
        Action<T> onSelect,
        string? leadingLabel = null,
        bool leadingSelected = false,
        Action? onSelectLeading = null)
    {
        var comboWidth = ImGui.CalcItemWidth();
        if (!ImGui.BeginCombo(label, preview, ImGuiComboFlags.HeightLargest))
            return false;

        var style = ImGui.GetStyle();
        var windowPaddingX = style.WindowPadding.X * 2f;
        var minContentWidth = MathF.Max(1f, comboWidth - windowPaddingX);
        var maxContentWidth = MathF.Max(minContentWidth, (MaxPopupWidth * ImGuiHelpers.GlobalScale) - windowPaddingX);

        var maxTextWidth = leadingLabel is not null ? ImGui.CalcTextSize(leadingLabel).X : 0f;
        for (var i = 0; i < items.Count; i++)
        {
            var textWidth = ImGui.CalcTextSize(getDisplay(items[i])).X;
            if (textWidth > maxTextWidth)
                maxTextWidth = textWidth;
        }

        var totalRows = items.Count + (leadingLabel is not null ? 1 : 0);
        var visibleRows = Math.Clamp(totalRows, 1, MaxVisibleRows);
        var scrollbarWidth = totalRows > MaxVisibleRows ? style.ScrollbarSize : 0f;
        var desiredContentWidth = maxTextWidth + (style.FramePadding.X * 2f) + scrollbarWidth;
        var contentWidth = Math.Clamp(desiredContentWidth, minContentWidth, maxContentWidth);
        var listHeight = visibleRows * ImGui.GetTextLineHeightWithSpacing();

        var changed = false;
        ImGui.SetNextItemWidth(contentWidth);
        ImGui.InputTextWithHint(filterId, filterHint, ref searchText, 128);
        ImGui.Separator();

        if (ImGui.BeginChild("##comboItems", new Vector2(contentWidth, listHeight)))
        {
            var availableItemWidth = ImGui.GetContentRegionAvail().X;

            if (leadingLabel is not null && onSelectLeading is not null)
            {
                if (DrawComboSelectable(leadingLabel, leadingLabel, leadingSelected, availableItemWidth))
                {
                    onSelectLeading();
                    changed = true;
                    searchText = string.Empty;
                }
            }

            foreach (var item in items)
            {
                if (searchText.Length > 0 && !matchesFilter(item, searchText))
                    continue;

                var display = getDisplay(item);
                var selected = isSelected(item);
                if (DrawComboSelectable(display, $"{display}###{getItemId(item)}", selected, availableItemWidth))
                {
                    onSelect(item);
                    changed = true;
                    searchText = string.Empty;
                }
            }
        }
        ImGui.EndChild();

        if (changed)
            ImGui.CloseCurrentPopup();

        ImGui.EndCombo();
        return changed;
    }

    private static bool DrawComboSelectable(string display, string selectableLabel, bool selected, float availableWidth)
    {
        var clicked = ImGui.Selectable(selectableLabel, selected);
        if (selected)
            ImGui.SetItemDefaultFocus();
        if (ImGui.IsItemHovered() && ImGui.CalcTextSize(display).X > availableWidth)
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(display);
            ImGui.EndTooltip();
        }
        return clicked;
    }

    private static string DesignDisplay(GlamourerDesignEntry d)
        => string.IsNullOrEmpty(d.FullPath) ? d.DisplayName : d.FullPath;
}
