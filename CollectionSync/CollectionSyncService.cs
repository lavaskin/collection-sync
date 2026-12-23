using Dalamud.Plugin.Services;
using Penumbra.Api.Enums;

namespace CollectionSync;

public sealed record SyncReport(
    int UpdatedMods,
    int SkippedMods,
    List<string> Details,
    List<string> Warnings);

public sealed class CollectionSyncService : IDisposable
{
    private readonly Configuration  _config;
    private readonly PenumbraBridge _penumbra;
    private readonly IFramework     _framework;
    private readonly IPluginLog     _log;
    private readonly ActivityLog    _activity;

    private readonly object _queueLock = new();
    private readonly Dictionary<Guid, HashSet<string>?> _pendingByTarget = []; // null set => full sync for target
    private DateTime _pendingUntilUtc = DateTime.MinValue;
    private bool _isApplying;

    public SyncReport? LastReport { get; private set; }

    public CollectionSyncService(
        Configuration config,
        PenumbraBridge penumbra,
        IFramework framework,
        IPluginLog log,
        ActivityLog activity)
    {
        _config   = config;
        _penumbra = penumbra;
        _framework = framework;
        _log      = log;
        _activity = activity;

        _penumbra.OnModSettingChanged += OnPenumbraModSettingChanged;
        _framework.Update             += OnFrameworkUpdate;
    }

    private void OnPenumbraModSettingChanged(ModSettingChange type, Guid collectionId, string modDir, bool inherited)
    {
        if (_isApplying)
            return;

        if (type is ModSettingChange.TemporaryMod or ModSettingChange.TemporarySetting or ModSettingChange.Edited)
            return;

        var matchingPairs = _config.SyncPairs
            .Where(p => p.Enabled && p.AutoSyncOnChange && p.SourceCollectionId == collectionId && p.TargetCollectionId != Guid.Empty && p.TargetCollectionId != p.SourceCollectionId)
            .ToList();

        if (matchingPairs.Count == 0)
            return;

        var needsFull = type is ModSettingChange.MultiEnableState or ModSettingChange.MultiInheritance || string.IsNullOrEmpty(modDir);

        lock (_queueLock)
        {
            foreach (var pair in matchingPairs)
            {
                if (needsFull)
                {
                    _pendingByTarget[pair.TargetCollectionId] = null;
                }
                else if (!_pendingByTarget.TryGetValue(pair.TargetCollectionId, out var set))
                {
                    _pendingByTarget[pair.TargetCollectionId] = new HashSet<string>(StringComparer.Ordinal) { modDir };
                }
                else if (set is not null)
                {
                    set.Add(modDir);
                }
            }

            _pendingUntilUtc = DateTime.UtcNow.AddMilliseconds(250);
        }
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        Dictionary<Guid, HashSet<string>?>? batch = null;
        lock (_queueLock)
        {
            if (_pendingByTarget.Count == 0 || DateTime.UtcNow < _pendingUntilUtc)
                return;

            batch = new Dictionary<Guid, HashSet<string>?>(_pendingByTarget);
            _pendingByTarget.Clear();
        }

        foreach (var (targetId, modSet) in batch)
        {
            var pair = _config.SyncPairs.FirstOrDefault(p => p.Enabled && p.TargetCollectionId == targetId);
            if (pair is null)
                continue;

            if (modSet is null)
            {
                SyncPair(pair, dryRun: false);
            }
            else
            {
                SyncMods(pair, modSet, dryRun: false);
            }
        }
    }

    public SyncReport SyncPair(SyncPairConfig pair, bool dryRun)
    {
        if (pair.SourceCollectionId == Guid.Empty || pair.TargetCollectionId == Guid.Empty)
            return new SyncReport(0, 0, [], ["Select both a Source and Target collection first."]);

        if (pair.SourceCollectionId == pair.TargetCollectionId)
            return new SyncReport(0, 0, [], ["Source and Target collections must be different."]);

        var srcAll = _penumbra.GetAllModSettings(pair.SourceCollectionId, ignoreInheritance: false);
        var tgtOwn = _penumbra.GetAllModSettings(pair.TargetCollectionId, ignoreInheritance: true);
        if (srcAll is null || tgtOwn is null)
            return new SyncReport(0, 0, [], ["Could not query Penumbra collections. Make sure Penumbra is loaded."]);

        // Only inspect mods that are set directly in Source (!Inherited) OR already overridden in Target.
        var candidateMods = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (modDir, snap) in srcAll)
        {
            if (!snap.Inherited)
                candidateMods.Add(modDir);
        }

        foreach (var modDir in tgtOwn.Keys)
            candidateMods.Add(modDir);

        var report = SyncMods(pair, candidateMods.OrderBy(m => m, StringComparer.OrdinalIgnoreCase), dryRun);
        LastReport = report;
        return report;
    }

    public SyncReport SyncMods(SyncPairConfig pair, IEnumerable<string> modDirs, bool dryRun)
    {
        var details = new List<string>();
        var warnings = new List<string>();
        var updated = 0;
        var skipped = 0;

        var ignored = new HashSet<string>(pair.IgnoredMods, StringComparer.OrdinalIgnoreCase);

        _isApplying = true;
        try
        {
            foreach (var modDir in modDirs)
            {
                if (ignored.Contains(modDir))
                {
                    skipped++;
                    continue;
                }

                var modChanged = SyncSingleMod(pair, modDir, dryRun, details, warnings);
                if (modChanged)
                    updated++;
                else
                    skipped++;
            }
        }
        finally
        {
            _isApplying = false;
        }

        if (updated > 0 || warnings.Count > 0)
        {
            var tag = dryRun ? "Sync Preview" : "Sync";
            _activity.Add(tag, $"{pair.SourceCollectionName} -> {pair.TargetCollectionName}: {updated} mod(s) {(dryRun ? "would update" : "updated")}, {warnings.Count} warning(s).");
            foreach (var w in warnings)
                _activity.Add(tag, w, isWarning: true);
        }

        return new SyncReport(updated, skipped, details, warnings);
    }

    private bool SyncSingleMod(
        SyncPairConfig pair,
        string modDir,
        bool dryRun,
        List<string> details,
        List<string> warnings)
    {
        var srcEffective = _penumbra.GetCurrentModSettings(pair.SourceCollectionId, modDir, ignoreInheritance: false);
        var srcOwn       = _penumbra.GetCurrentModSettings(pair.SourceCollectionId, modDir, ignoreInheritance: true);
        var tgtOwn       = _penumbra.GetCurrentModSettings(pair.TargetCollectionId, modDir, ignoreInheritance: true);
        var tgtEffective = _penumbra.GetCurrentModSettings(pair.TargetCollectionId, modDir, ignoreInheritance: false);

        // If mod is inherited from Base Mods (or unset) in Source AND not overridden in Target, nothing to do.
        if (srcOwn is null && tgtOwn is null)
            return false;

        // If mod is completely unset in Source, disable any lingering override in Target.
        if (srcEffective is null)
        {
            if (tgtOwn is { Enabled: true })
            {
                details.Add($"{modDir}: Enabled True -> False (unset in source)");
                if (!dryRun)
                    _penumbra.TrySetMod(pair.TargetCollectionId, modDir, false);
                return true;
            }

            return false;
        }

        var src = srcEffective.Value;
        var available = _penumbra.GetAvailableModSettings(modDir);
        if (available is null)
            return false;

        var computeSizes = pair.AutoSizeNewMods || tgtOwn is not null;
        var (sizeOverrides, modWarnings) = computeSizes
            ? SizeMatcher.ComputeSizeOverrides(modDir, available, src.Settings, pair.SizeMode, src.Enabled)
            : (new Dictionary<string, List<string>>(), new List<string>());

        warnings.AddRange(modWarnings);

        var targetInheritsSourceValue = tgtOwn is null && tgtEffective is { Inherited: true }
            && tgtEffective.Value.Enabled == src.Enabled
            && tgtEffective.Value.Priority == src.Priority
            && SettingsDictEqual(tgtEffective.Value.Settings, src.Settings);

        // If Target has no own override yet:
        if (tgtOwn is null)
        {
            // No size remap needed and Target already inherits Source's exact settings -> keep inherited!
            if (sizeOverrides.Count == 0 && targetInheritsSourceValue)
                return false;

            // Mod is disabled in Source and not overridden in Target -> no need to create an override.
            if (!src.Enabled)
                return false;

            var modChanges = new List<string>();
            if (!targetInheritsSourceValue)
            {
                modChanges.Add($"Enabled -> {src.Enabled}");
                if (src.Priority != 0)
                    modChanges.Add($"Priority -> {src.Priority}");
                if (!dryRun)
                {
                    _penumbra.TrySetMod(pair.TargetCollectionId, modDir, src.Enabled);
                    _penumbra.TrySetModPriority(pair.TargetCollectionId, modDir, src.Priority);
                }

                foreach (var (groupName, _) in available)
                {
                    var desired = sizeOverrides.TryGetValue(groupName, out var sz)
                        ? sz
                        : src.Settings.TryGetValue(groupName, out var sOpt) ? sOpt : [];
                    if (sizeOverrides.ContainsKey(groupName))
                    {
                        var srcOpts = src.Settings.TryGetValue(groupName, out var so) ? so : [];
                        modChanges.Add($"{groupName}: {FormatList(srcOpts)} -> {FormatList(desired)}");
                    }

                    if (!dryRun)
                        _penumbra.TrySetModSettings(pair.TargetCollectionId, modDir, groupName, desired);
                }
            }
            else
            {
                // Target inherits Source: Penumbra's FixInheritance automatically clones Enabled, Priority, and all other groups
                // when we call TrySetModSettings on just the chest-size group(s).
                foreach (var (groupName, desired) in sizeOverrides)
                {
                    var srcOpts = src.Settings.TryGetValue(groupName, out var so) ? so : [];
                    modChanges.Add($"{groupName}: {FormatList(srcOpts)} -> {FormatList(desired)}");
                    if (!dryRun)
                        _penumbra.TrySetModSettings(pair.TargetCollectionId, modDir, groupName, desired);
                }
            }

            if (modChanges.Count > 0)
            {
                details.Add($"[NEW] {modDir}: {string.Join("; ", modChanges)}");
                return true;
            }

            return false;
        }

        // Target ALREADY has its own override: sync Enabled, Priority, non-size groups, and size groups (respecting manual picks).
        var tgt = tgtOwn.Value;
        var changes = new List<string>();

        if (tgt.Enabled != src.Enabled)
        {
            changes.Add($"Enabled: {tgt.Enabled} -> {src.Enabled}");
            if (!dryRun)
                _penumbra.TrySetMod(pair.TargetCollectionId, modDir, src.Enabled);
        }

        if (tgt.Priority != src.Priority)
        {
            changes.Add($"Priority: {tgt.Priority} -> {src.Priority}");
            if (!dryRun)
                _penumbra.TrySetModPriority(pair.TargetCollectionId, modDir, src.Priority);
        }

        foreach (var (groupName, _) in available)
        {
            var srcOpts = src.Settings.TryGetValue(groupName, out var s) ? s : [];
            var tgtOpts = tgt.Settings.TryGetValue(groupName, out var t) ? t : [];

            if (sizeOverrides.TryGetValue(groupName, out var desiredSize))
            {
                // Preserve user's manual non-source-size choice in Target unless ForceSizeOnSync is enabled.
                var hasManualNonSourceChoice = !pair.ForceSizeOnSync
                    && !OptionListEqual(tgtOpts, srcOpts)
                    && !SizeMatcher.HasSourceSizeToken(tgtOpts, pair.SizeMode);

                if (hasManualNonSourceChoice)
                    continue;

                if (!OptionListEqual(tgtOpts, desiredSize))
                {
                    changes.Add($"{groupName}: {FormatList(tgtOpts)} -> {FormatList(desiredSize)}");
                    if (!dryRun)
                        _penumbra.TrySetModSettings(pair.TargetCollectionId, modDir, groupName, desiredSize);
                }
            }
            else
            {
                if (!OptionListEqual(tgtOpts, srcOpts))
                {
                    changes.Add($"{groupName}: {FormatList(tgtOpts)} -> {FormatList(srcOpts)}");
                    if (!dryRun)
                        _penumbra.TrySetModSettings(pair.TargetCollectionId, modDir, groupName, srcOpts);
                }
            }
        }

        if (changes.Count > 0)
        {
            details.Add($"[SYNC] {modDir}: {string.Join("; ", changes)}");
            return true;
        }

        return false;
    }

    private static bool OptionListEqual(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (a.Count != b.Count)
            return false;

        if (a.Count == 1)
            return string.Equals(a[0], b[0], StringComparison.Ordinal);

        return a.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(b.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal);
    }

    private static bool SettingsDictEqual(Dictionary<string, List<string>> a, Dictionary<string, List<string>> b)
    {
        if (a.Count != b.Count)
            return false;

        foreach (var (k, v) in a)
        {
            if (!b.TryGetValue(k, out var bv) || !OptionListEqual(v, bv))
                return false;
        }

        return true;
    }

    private static string FormatList(IReadOnlyList<string> opts)
    {
        if (opts.Count == 0)
            return "[]";
        if (opts.Count == 1)
            return SizeMatcher.Clean(opts[0]);
        return "[" + string.Join(", ", opts.Select(SizeMatcher.Clean)) + "]";
    }

    public void Dispose()
    {
        _penumbra.OnModSettingChanged -= OnPenumbraModSettingChanged;
        _framework.Update             -= OnFrameworkUpdate;
    }
}
