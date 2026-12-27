# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.4.0] - 2026-12-27

### Added

- A warning on a design rule when another Glamourer design looks the same but should use a different collection.

### Changed

- Glamourer designs now show their display name instead of their folder path, with the path added only when two designs share the same name.

### Fixed

- Fixed design rules for outfit-only designs matching almost any character instead of only when that outfit is worn.
- Fixed the "Evaluate Now" button going off the edge of a narrow window.

## [0.3.1] - 2026-12-23

### Changed

- Replaced plain-text button symbols with icons and hover tooltips across the window.
- Various visual upgrades.

### Fixed

- Fixed searchable dropdowns widening and visibly shrinking back down when opened with long collection, design, or mod names.

## [0.3.0] - 2026-12-23

### Added

- Plugin icon for Dalamud's installer.

## [0.2.0] - 2026-12-23

### Added

- Built-in remapping presets for body types (Bibo+, YAB, Rue+, TBSE), races, subraces, chest sizes (including `lorge` and `smol`), and mirror-only syncing.
- Custom stackable remap rules per sync pair, with editable name aliases, option-group include/exclude filters, and preserved style keywords.
- Per-pair toggles for what gets synced (Enabled, Priority, Options), an Ignored Mods list, and one-click Ignore buttons in the sync preview.
- Live syncing across chained collections (for example, A -> B -> C) without looping back on itself.

### Changed

- Expanded Collection Sync beyond chest-size matching to support body types, races, and custom option rules while keeping your existing settings intact.

## [0.1.0] - 2026-12-23

### Added

- Syncs Penumbra body-size variant collections automatically.
- Auto-switches Penumbra collections based on your active Glamourer design or character race.
- Adds `/csync` (and `/collectionsync`) to open the window, `/csync sync` to sync enabled pairs, and `/csync check` to evaluate switching rules.

[Unreleased]: https://github.com/lavaskin/collection-sync/compare/v0.4.0...HEAD
[0.4.0]: https://github.com/lavaskin/collection-sync/compare/v0.3.1...v0.4.0
[0.3.1]: https://github.com/lavaskin/collection-sync/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/lavaskin/collection-sync/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/lavaskin/collection-sync/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/lavaskin/collection-sync/releases/tag/v0.1.0
