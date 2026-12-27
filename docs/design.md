# UI Design Rules

Guidelines for Collection Sync's Dalamud ImGui interface (`CollectionSync/MainWindow.cs` and `CollectionSync/Ui/`). Read this before making UI changes.

## Window & Tabs

- **Tab order:** `Collection Sync`, `Auto-Switcher`, `Activity Log`. The plugin's namesake feature opens first, and tab titles stay concise without parenthetical subtitles when the tab contents make the scope clear.
- **Responsive width:** The window supports resizing down to `600x400`. Avoid packing unrelated controls onto a single fixed-width horizontal line that overflows near minimum width; prefer multi-band cards or stretched columns that scale cleanly with `ImGuiHelpers.GlobalScale`. When a button shares a row with text of any length (such as the `Auto-Switcher` status), align the button to the right edge and wrap the text before it, so the button is never pushed out of view.

## Button Sizing

- **Default to full-height buttons (`ImGui.GetFrameHeight()`):** Use `ImGui.Button`, `ImGuiComponents.IconButtonWithText`, and `UiIcons.IconButton` / `UiIcons.TrashButton` for every standalone action, toolbar button, and any button that sits next to full-height UI controls (combos, inputs, checkboxes, or icon buttons). Mismatched button heights on the same row look uneven and break visual alignment.
- **Consistent icon-button height:** `UiIcons.IconButton` and `UiIcons.TrashButton` lock their height to the default UI font's `ImGui.GetFrameHeight()`, so icon-only buttons match `ImGui.Button` and `ImGuiComponents.IconButtonWithText` even when the icon font size differs from the default font.
- **When to use `ImGui.SmallButton`:** Reserve `SmallButton` strictly for dense inline per-row actions placed beside unpadded text lines (such as the per-mod `Ignore` button inside the scrollable Sync Report box), where full frame padding would inflate every row of a long list.
- **Vertical text alignment:** Whenever plain text shares a row with a full-height button, combo, or icon (`SameLine`), call `ImGui.AlignTextToFramePadding()` before the text so baselines center cleanly.

## Icons & Tooltips

- Use Dalamud's built-in Font Awesome icons via `UiIcons` (`CollectionSync/Ui/UiIcons.cs`) and `ImGuiComponents` rather than ASCII stand-ins (`^`, `v`, `X`, `+`, `->`).
- Keep self-explanatory text buttons (`Evaluate Now`, `Dry Run Preview`, `Customize`, `Clear Log`, `Ignore`) as plain text; use icons where they replace a symbol or add clear visual cue (`Plus`, `Sync`, `Redo`, `Trash`, `Times`, `ArrowUp`, `ArrowDown`, `ArrowRight`).
- Every icon-only button must have a hover tooltip describing its action.
- Warnings about one row's setting use `UiIcons.WarningIcon` beside that setting's control, which gives up the icon's width so both fit the column. The tooltip says what's wrong and how to fix it.
- Destructive delete buttons (`UiIcons.TrashButton`) keep default ImGui button colors at rest and use the red hover/active tint from `UiPalette` (`DangerHover`, `DangerActive`). Non-destructive removals (such as un-ignoring a mod with `FontAwesomeIcon.Times`) keep default colors.

## Layout & Visual Grouping

- **Align multi-row option grids:** When checkboxes or short controls span multiple rows in columns (such as the top options on `Auto-Switcher`), lay them out in a borderless `ImGuiTableFlags.SizingFixedFit` table rather than raw `ImGui.SameLine()` calls. `SizingFixedFit` aligns subsequent columns tightly against the widest label in the first column without pushing them halfway across wide windows.
- **Separate multi-part items into framed cards:** Composite entries with distinct groups of controls (such as Collection Sync pairs) belong in a bordered auto-resizing 1-column ImGui table (`BordersOuter | BordersInnerH | PadOuterX`) with horizontal bands separated by inner dividers—keeping source/target selection, rule configuration, and actions visually distinct and keeping destructive delete buttons away from primary run buttons.
- **Keep primary actions stable when details expand:** Place collapsible detail sections (such as `Scope & Ignored Mods`) below primary action buttons so expanding a long list does not push those actions out of view.
- **Respect the active Dalamud theme:** Use standard ImGui borders and surfaces rather than hardcoded card backgrounds so the window stays readable across light, dark, and custom themes. Use `UiPalette` for semantic text accents (`Green`, `Yellow`, `Red`, `Muted`) and destructive button states.

## Searchable Dropdowns

- Use `ExternalListsPanel` (`CollectionSync/Ui/SearchableCombo.cs`) for Penumbra collections, Glamourer designs, and mods.
- Size popups explicitly between the combo trigger width and the DPI-scaled maximum width with a pinned filter input and scrollable child list so popups never overshoot-and-shrink on open or resize while typing, and show a hover tooltip whenever an item label clips past the popup width.

## Visual Verification (UI Preview)

`CollectionSync.UiPreview` renders the real `MainWindow.cs` and `CollectionSync/Ui/` source files headlessly on Linux via [`lavaskin/dalamud-ui-preview`](https://github.com/lavaskin/dalamud-ui-preview) (cloned as a sibling directory by default, or pointed to via `DALAMUD_UI_PREVIEW_DIR` / `-p:DalamudUiPreviewDir=...`).

- Run `dotnet run --project CollectionSync.UiPreview -- --out /tmp/csync-preview` after UI edits and verify exit code `0` (zero ImGui assertions).
- Visually inspect the rendered PNGs across default width (`promo-sync`, `promo-switcher`), minimum `600x400` width (`sync-narrow`, `switcher-narrow`), empty/error states (`sync-empty`, `ipc-unavailable`), expanded custom rules (`sync-custom-rules`), warned design rules (`switcher-lookalikes`, `switcher-lookalikes-caught`, `switcher-lookalikes-narrow`), designs that share a name (`switcher-duplicate-names`, `switcher-duplicate-names-narrow`), and `activity-log`.
- Regenerate `docs/images/collection-sync.png` and `docs/images/auto-switcher.png` from `promo-sync` and `promo-switcher` when visible UI changes affect the README screenshots.
