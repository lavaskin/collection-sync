# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Built-in option-remapping presets for body types (Bibo+, YAB, Rue+, TBSE), races, subraces, chest sizes (including `lorge` and `smol` aliases), and mirror-only syncing.
- Custom stackable remap rules per sync pair with editable source/target tokens, group include/exclude filters, and preserved qualifiers.
- Per-pair sync scope toggles (Enabled, Priority, Options) and an Ignored Mods editor, plus one-click Ignore buttons in the sync preview.
- Live multi-hop sync chain propagation (e.g. A -> B -> C) with cycle protection.

### Changed

- Generalized the Collection Sync tab and plugin descriptions beyond chest-size syncing; existing settings migrate automatically.

## [0.1.0] - 2026-12-23

### Added

- Syncs Penumbra body-size variant collections automatically.
- Auto-switches Penumbra collections based on your active Glamourer design or character race.
- Adds `/csync` (and `/collectionsync`) to open the window, `/csync sync` to sync enabled pairs, and `/csync check` to evaluate switching rules.

[Unreleased]: https://github.com/lavaskin/collection-sync/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/lavaskin/collection-sync/releases/tag/v0.1.0
