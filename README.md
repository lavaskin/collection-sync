<p align="center">
  <img src="images/icon.png" alt="Collection Sync" width="128" height="128" />
</p>

<h1 align="center">Collection Sync</h1>

A [Dalamud](https://github.com/goatcorp/Dalamud) plugin for FINAL FANTASY XIV that does two things for [Penumbra](https://github.com/Ottermandias/Penumbra) and [Glamourer](https://github.com/Ottermandias/Glamourer) users:

- **Auto-Switcher:** automatically switches your Penumbra **Your Character** collection when your active Glamourer design, race/subrace, or gender changes.
- **Collection Sync:** keeps variant Penumbra collections in sync live, mirroring enabled mods, priorities, and options while automatically remapping option groups for different sizes, body types, or races.

## Requirements

- **Penumbra** (required for both features)
- **Glamourer** (required for Auto-Switcher; optional if you only use Collection Sync)

## Installing

1. Open `/xlsettings` in-game and go to the **Experimental** tab.
2. Under **Custom Plugin Repositories**, add:
   ```
   https://raw.githubusercontent.com/lavaskin/collection-sync/main/repo.json
   ```
   If you want all of my Dalamud plugins in one repository instead of just Collection Sync, add this address instead (avoid adding both, or the plugin will show up twice):
   ```
   https://raw.githubusercontent.com/lavaskin/dalamud-plugins/main/repo.json
   ```
3. Click **+** and **Save and Close**.
4. Open `/xlplugins`, search for **Collection Sync**, and install it.

## Commands

| Command | What it does |
| --- | --- |
| `/csync` (or `/collectionsync`) | Opens the Collection Sync window |
| `/csync sync` | Runs all enabled Collection Sync pairs immediately |
| `/csync check` | Re-evaluates Auto-Switcher rules immediately |

## How to best use it

### Collection Sync

![Collection Sync tab](docs/images/collection-sync.png)

1. **Use Penumbra inheritance (recommended):** in Penumbra (**Collections → Inheritance**), make your Target collection inherit from your Source collection. Mods that don't need remapping stay cleanly **Inherited**, and only mods with remapped options get overrides in Target.
2. **Add a Sync Pair:** open `/csync` → **Collection Sync**, pick your Source and Target collections, and choose a built-in preset:
   - **Mirror Only:** keeps Enabled, Priority, and Options identical without remapping.
   - **Chest Sizes:** e.g. `Large -> Medium`, `Large -> Small`, `Medium -> Large` (automatically skips legs/bottoms/shoes/accessories).
   - **Body Types:** e.g. `Bibo+ -> YAB`, `Bibo+ -> Rue+`, `Bibo+ -> TBSE`.
   - **Races / Subraces:** e.g. `Miqo'te -> Au Ra`, `Raen -> Xaela`.
   - **Custom Rules:** click **Customize** on any preset (or pick **Custom Rules...**) to edit token aliases, add group include/exclude filters, or stack multiple rules on the same pair (such as `Miqo'te -> Au Ra` + `Large -> Medium`).
3. **Preview first:** click **Dry Run Preview** to review every change and any unmatched-option warnings before applying. You can click **Ignore** right next to any mod in the preview to exclude it from that pair, or manage ignored mods and sync scope (**Sync Enabled / Priority / Options**) under **Scope & Ignored Mods**.
4. **Keep it live:** leave **Auto-Sync Live** on so changes you make in Source automatically propagate to Target (including multi-step chains like `A -> B -> C`). Manual non-source choices you make in Target are preserved unless you check **Overwrite Manual Choices**.

> **Tip if you use Glamourer Mod Associations:** if a Glamourer design pins an option group you're trying to remap (for example, a chest or body size), Glamourer's temporary mod setting will override your Penumbra collection whenever you apply that design. Remove that specific option group from the design's Mod Association in Glamourer so your active Penumbra collection controls it instead.

### Auto-Switcher

![Auto-Switcher tab](docs/images/auto-switcher.png)

Rules are checked in order whenever your Glamourer state changes, you log in, or you change zones:

1. **Design Rules** (top to bottom): assign a specific Glamourer design to a Penumbra collection.
2. **Race / Subrace Rules** (top to bottom): fallback by whole race or specific clan, with an optional gender filter.
3. **Fallback Collection:** optional collection to use when no rule matches (leave as `(Keep Current)` to do nothing).

Recommended settings:
- Keep **Ignore Hair/Makeup in Design Match** checked so changing hairstyle, hair color, face paint, or lipstick doesn't break a design rule match.
- Keep **Redraw Self on Switch** checked so collection changes show up immediately (redraws are automatically skipped while in GPose).

A yellow warning beside a Design Rule means another Glamourer design looks the same but should use a different collection, so the Auto-Switcher can't tell them apart. Hover it to see which design, then change something small in the rule's own design.

## Development

```sh
dotnet test -c Release
dotnet build -c Release
```

The build needs Dalamud's assemblies (found automatically from XIVLauncher / XIVLauncher.Core, or via `DALAMUD_HOME`). On Linux, you can also render the UI headlessly to PNG screenshots with [`lavaskin/dalamud-ui-preview`](https://github.com/lavaskin/dalamud-ui-preview) cloned beside this repository (or via `DALAMUD_UI_PREVIEW_DIR`):

```sh
dotnet run --project CollectionSync.UiPreview -- --out /tmp/csync-preview
```

See [docs/releasing.md](docs/releasing.md) for how releases work.

## License

MIT. See [LICENSE](LICENSE).
