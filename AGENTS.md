# AGENTS.md - collection-sync

A Dalamud plugin (FINAL FANTASY XIV) for Penumbra and Glamourer users that keeps variant Penumbra collections in sync with option remapping and automatically switches your Penumbra **Your Character** collection when your active Glamourer design, race/subrace, or gender changes.

## Layout

| Project | What |
| --- | --- |
| `CollectionSync` | The plugin, on `Dalamud.NET.Sdk` (Dalamud API 15). Bridges Dalamud, Penumbra, and Glamourer IPC (`PenumbraBridge`, `GlamourerBridge`), runs the live services (`CollectionSyncService`, `CollectionSwitcherService`), stores settings (`Configuration`), and draws the ImGui UI (`MainWindow`, `Ui/`). |
| `CollectionSync.Core` | Everything that doesn't need the game (`net10.0`). **No Dalamud, Lumina, or FFXIVClientStructs references**, so it can be unit tested. Logic goes here whenever it can (`RemapRule`, `CompiledRemapRule`, `OptionRemapper`, `SyncGraph`, `SyncPlanner`, `SwitcherRules`, `DesignList`, `DesignLook`, `DesignLookalikes`, `DesignLookalikeScanner`). |
| `CollectionSync.Core.Tests` | xUnit tests for `Core`. |
| `CollectionSync.UiPreview` | Standalone headless UI preview runner on [`dalamud-ui-preview`](https://github.com/lavaskin/dalamud-ui-preview) (Linux only, excluded from `CollectionSync.slnx` so regular builds and CI don't require it). Compiles `MainWindow.cs`, `Ui/`, `Configuration.cs`, and `ActivityLog.cs` unmodified against in-memory fakes. |

- **Windows** use Dalamud's `Window` and `WindowSystem` (`MainWindow` with tabs under `Ui/`). Read [docs/design.md](docs/design.md) before any UI change.
- **Commands:** `/csync` (alias `/collectionsync`) opens the window, `/csync sync` runs all enabled sync pairs, and `/csync check` (alias `eval`) re-evaluates Auto-Switcher rules.

## Commands

| Task | Command |
| --- | --- |
| Build | `dotnet build` (`-c Release` for what releases ship) |
| Tests | `dotnet test` |
| UI preview (Linux) | `dotnet run --project CollectionSync.UiPreview -- --out /tmp/csync-preview` |

The build needs Dalamud's assemblies. `Dalamud.NET.Sdk` finds the ones XIVLauncher installs (`%AppData%\XIVLauncher\addon\Hooks\dev` on Windows, `~/.xlcore/dalamud/Hooks/dev` with XIVLauncher.Core on Linux), or set `DALAMUD_HOME` to use others.

After any change, build in Release and run the tests. **Never run `git clean -x`** (or `-d` without `-n` first): it deletes untracked files, including new work that isn't committed yet. To get a clean build, delete `bin/` and `obj/` instead.

## CI

`.github/workflows/ci.yml` runs on every pull request into `main` or `dev`, and every push to `main`. It downloads Dalamud's latest release into `DALAMUD_HOME`, restores with `--locked-mode`, runs the tests, builds in Release, and attaches the plugin's zip as an artifact.

- **Lock files (`packages.lock.json`)** are enabled across all three projects and must match their packages, or restore fails. Commit them when packages change.
- **When Dalamud moves to a new API level,** the build breaks until the plugin moves to it (`Dalamud.NET.Sdk`'s version in `CollectionSync/CollectionSync.csproj`, plus whatever API changes it brings). Dalamud won't load a plugin built for an old API level anyway, so fix it by updating rather than pinning Dalamud.

`.github/workflows/link-ticket.yml` links each pull request to its ticket from the branch name. It calls the Link ticket workflow in `lavaskin/workflows`, which every FFXIV repo shares, at `@main`: change it there, not here.

## Releasing

In `docs/releasing.md`. Releasing is merging: the Release workflow runs on every push to `main`, and releases `<Version>` (tagging it `vX.Y.Z`, updating `repo.json` on `main`, and dispatching `plugin-released` to `lavaskin/dalamud-plugins`) if it isn't released yet. Whether a version is tagged yet, and its notes from the changelog, come from `release-plan` in `lavaskin/workflows`, which every FFXIV repo's Release workflow shares. The rest is this repo's own: the build, and `.github/scripts/repo-json.sh`, which writes `repo.json` and can be run locally.

## Changelog

**Players read this changelog.** A release's section is its notes on GitHub and its changelog in Dalamud's plugin installer, so every entry is written for someone who installed the plugin and has never seen its code.

`CHANGELOG.md` follows [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/). Each ticket's PR adds its entries under `[Unreleased]`, in the same PR. Tickets live in `lavaskin/ffxiv-hub`, which is private, so an entry cites none of them: a player can't open the link. Only an issue a player opened in this repo gets its number (`(#2)`). Each entry:

- **Is what a player would see or notice in the game,** from the outside looking in: a new tab, preset, option, command, or chat line, something that works differently, or something that was broken and isn't.
- **Has no technical details at all:** no files, folders, classes, IPC names, builds, workflows, or implementation details.
- **Is one short sentence in plain words.** The ticket and the PR have the details.

A change no player would notice (tech debt, dev builds, CI, the release process, docs for contributors) adds nothing. If a release has nothing a player would notice, its section says so in one line rather than listing what changed underneath.

## Rules

- **The changelog is for players, never technical** (see Changelog): Dalamud's installer shows it to everyone who installs the plugin.
- **Visually verify UI changes with `CollectionSync.UiPreview`:** Whenever changing `MainWindow.cs` or anything under `CollectionSync/Ui/`, render the affected scenes with `CollectionSync.UiPreview` (exit code `0`, zero ImGui assertions), inspect the rendered PNGs (including `600x400` narrow scenes), and fix any layout issues before handing off. Update `docs/images/*.png` from the `promo-*` scenes whenever a visible change affects the README screenshots.
- **Never change `<Version>`** in `CollectionSync/CollectionSync.csproj` in a ticket PR: it's bumped by hand on `dev` when releasing (`docs/releasing.md`).
- **Custom repository only.** The plugin is distributed through its custom repository (and the combined `lavaskin/dalamud-plugins` repository), not Dalamud's official repository (DalamudPluginsD17). Dalamud's plugin restrictions still apply (<https://dalamud.dev/plugin-publishing/restrictions>).
- **Tickets and branches:** every ticket is an issue in `lavaskin/ffxiv-hub` (labelled `collection-sync`), on the FFXIV project board, and branches are `feature/<n>-<short-desc>` off `dev`, where `<n>` is the ticket's number there. Its `CONTRIBUTING.md` has the rules every FFXIV repo shares (tickets, branches, pull requests, changelogs, releases); this file has what's particular to this plugin. A player's issue opened here stays open here, and the hub's ticket for the work links to it.
