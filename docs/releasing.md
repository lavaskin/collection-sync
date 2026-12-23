# Releasing

The version is `<Version>` in `CollectionSync/CollectionSync.csproj`. It's bumped by hand, following [semver](https://semver.org), as part of releasing (below).

What changed in each version is in `CHANGELOG.md` ([Keep a Changelog](https://keepachangelog.com/en/1.1.0/)), where changes are added under `[Unreleased]`. To release:

1. On `dev`, in one commit: bump the version, rename `[Unreleased]` to `[X.Y.Z] - YYYY-MM-DD`, add a new empty `[Unreleased]` above it, and update the compare links at the bottom (`[Unreleased]` from the new tag to `HEAD`, and the new version from the tag before it to its own; the first release has none before it, so link it to its tag).
2. Open a pull request from `dev` into `main` titled `vX.Y.Z`, labelled `release`, and merge it.

That's all: there's no tag to push. Every push to `main` runs the Release workflow (`.github/workflows/release.yml`), which reads `<Version>`. Whether it's tagged yet, and its changelog section, come from `release-plan` in [workflows](https://github.com/lavaskin/workflows#release-plan):
- **Not released yet:** it checks the changelog has the version's section, builds in Release, and makes a GitHub release with `CollectionSync.zip` and the version's changelog, which tags the commit `vX.Y.Z`. Then it updates `repo.json` on `main`.
- **Already released** (a merge that didn't bump the version, or the workflow's own `repo.json` commit): nothing.
- **Released, but `repo.json` doesn't point at it** (the last release's `repo.json` push failed): it writes `repo.json` from that release, without building.

Pushing a tag by hand doesn't release anything.

If the workflow fails before making the release (a missing changelog section, a build error), nothing is released: fix it on `dev` and merge again. If it made the release but failed to update `repo.json`, re-run the workflow (or push to `main` again), and it finishes the release.

## Deploy key for `repo.json`

The `main` branch ruleset blocks direct pushes from `GITHUB_TOKEN`, so the Release workflow checks out with `secrets.RELEASE_DEPLOY_KEY` (a repository deploy key with write access, allowed to bypass the `main` ruleset) to push the `repo.json` commit back to `main`.

If the key ever needs to be rotated:

1. Make a key with no passphrase: `ssh-keygen -t ed25519 -N '' -C collection-sync-release -f release_key`.
2. **Settings → Deploy keys → Add deploy key:** paste `release_key.pub`, tick **Allow write access**, and remove the old key.
3. **Settings → Secrets and variables → Actions:** update `RELEASE_DEPLOY_KEY` with all of `release_key` (the private key), then delete both files.

## Multi-plugin repository dispatch

If the `DALAMUD_REPO_DISPATCH_TOKEN` secret is set (a Fine-Grained PAT with **Contents: Read and write** on `lavaskin/dalamud-plugins`), the Release workflow triggers a `plugin-released` dispatch right after updating `repo.json` so `lavaskin/dalamud-plugins` refreshes immediately. Without the secret, the step is skipped and `dalamud-plugins` picks up the release on its scheduled sync.
