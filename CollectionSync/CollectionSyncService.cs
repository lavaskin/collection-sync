using CollectionSync.Core;
using Dalamud.Plugin.Services;
using Penumbra.Api.Enums;

namespace CollectionSync;

public sealed record SyncModDetail(string ModDir, string Summary);

public sealed record SyncReport(
    Guid SourceCollectionId,
    Guid TargetCollectionId,
    string SourceCollectionName,
    string TargetCollectionName,
    int UpdatedMods,
    int SkippedMods,
    List<SyncModDetail> Details,
    List<RemapWarning> Warnings);

public sealed class CollectionSyncService : IDisposable
{
    private readonly Configuration  _config;
    private readonly PenumbraBridge _penumbra;
    private readonly IFramework     _framework;
    private readonly IPluginLog     _log;
    private readonly ActivityLog    _activity;

    private readonly object _queueLock = new();
    private readonly Dictionary<Guid, HashSet<string>?> _pendingBySource = []; // null set => full sync from source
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
        _config    = config;
        _penumbra  = penumbra;
        _framework = framework;
        _log       = log;
        _activity  = activity;

        _penumbra.OnModSettingChanged += OnPenumbraModSettingChanged;
        _framework.Update             += OnFrameworkUpdate;
    }

    private void OnPenumbraModSettingChanged(ModSettingChange type, Guid collectionId, string modDir, bool inherited)
    {
        if (_isApplying)
            return;

        if (type is ModSettingChange.TemporaryMod or ModSettingChange.TemporarySetting or ModSettingChange.Edited)
            return;

        var hasMatchingSource = _config.SyncPairs.Any(p =>
            p.Enabled
            && p.AutoSyncOnChange
            && p.SourceCollectionId == collectionId
            && p.TargetCollectionId != Guid.Empty
            && p.TargetCollectionId != p.SourceCollectionId);

        if (!hasMatchingSource)
            return;

        var needsFull = type is ModSettingChange.MultiEnableState or ModSettingChange.MultiInheritance || string.IsNullOrEmpty(modDir);

        lock (_queueLock)
        {
            if (needsFull)
            {
                _pendingBySource[collectionId] = null;
            }
            else if (!_pendingBySource.TryGetValue(collectionId, out var set))
            {
                _pendingBySource[collectionId] = new HashSet<string>(StringComparer.Ordinal) { modDir };
            }
            else if (set is not null)
            {
                set.Add(modDir);
            }

            _pendingUntilUtc = DateTime.UtcNow.AddMilliseconds(250);
        }
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        Dictionary<Guid, HashSet<string>?>? batch = null;
        lock (_queueLock)
        {
            if (_pendingBySource.Count == 0 || DateTime.UtcNow < _pendingUntilUtc)
                return;

            batch = new Dictionary<Guid, HashSet<string>?>(_pendingBySource);
            _pendingBySource.Clear();
        }

        var enabledEdges = new List<SyncEdge>();
        for (var i = 0; i < _config.SyncPairs.Count; i++)
        {
            var p = _config.SyncPairs[i];
            if (p.Enabled && p.AutoSyncOnChange && p.SourceCollectionId != Guid.Empty && p.TargetCollectionId != Guid.Empty)
                enabledEdges.Add(new SyncEdge(i, p.SourceCollectionId, p.TargetCollectionId));
        }

        foreach (var (sourceId, modSet) in batch)
        {
            var downstreamIndices = SyncGraph.ResolveDownstreamPairs(sourceId, enabledEdges);
            foreach (var pairIdx in downstreamIndices)
            {
                if (pairIdx < 0 || pairIdx >= _config.SyncPairs.Count)
                    continue;

                var pair = _config.SyncPairs[pairIdx];
                if (modSet is null)
                    SyncPair(pair, dryRun: false);
                else
                    SyncMods(pair, modSet, dryRun: false);
            }
        }
    }

    public SyncReport SyncPair(SyncPairConfig pair, bool dryRun)
    {
        if (pair.SourceCollectionId == Guid.Empty || pair.TargetCollectionId == Guid.Empty)
        {
            return new SyncReport(
                pair.SourceCollectionId,
                pair.TargetCollectionId,
                pair.SourceCollectionName,
                pair.TargetCollectionName,
                0,
                0,
                [],
                [new RemapWarning(string.Empty, string.Empty, "Select both a Source and Target collection first.")]);
        }

        if (pair.SourceCollectionId == pair.TargetCollectionId)
        {
            return new SyncReport(
                pair.SourceCollectionId,
                pair.TargetCollectionId,
                pair.SourceCollectionName,
                pair.TargetCollectionName,
                0,
                0,
                [],
                [new RemapWarning(string.Empty, string.Empty, "Source and Target collections must be different.")]);
        }

        var srcAll = _penumbra.GetAllModSettings(pair.SourceCollectionId, ignoreInheritance: false);
        var tgtOwn = _penumbra.GetAllModSettings(pair.TargetCollectionId, ignoreInheritance: true);
        if (srcAll is null || tgtOwn is null)
        {
            return new SyncReport(
                pair.SourceCollectionId,
                pair.TargetCollectionId,
                pair.SourceCollectionName,
                pair.TargetCollectionName,
                0,
                0,
                [],
                [new RemapWarning(string.Empty, string.Empty, "Could not query Penumbra collections. Make sure Penumbra is loaded.")]);
        }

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
        var details = new List<SyncModDetail>();
        var warnings = new List<RemapWarning>();
        var updated = 0;
        var skipped = 0;

        var ignored = new HashSet<string>(pair.IgnoredMods, StringComparer.OrdinalIgnoreCase);
        var rules = pair.GetEffectiveRules();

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

                var modChanged = SyncSingleMod(pair, rules, modDir, dryRun, details, warnings);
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
                _activity.Add(tag, w.Message, isWarning: true);
        }

        return new SyncReport(
            pair.SourceCollectionId,
            pair.TargetCollectionId,
            pair.SourceCollectionName,
            pair.TargetCollectionName,
            updated,
            skipped,
            details,
            warnings);
    }

    private bool SyncSingleMod(
        SyncPairConfig pair,
        IReadOnlyList<RemapRule> rules,
        string modDir,
        bool dryRun,
        List<SyncModDetail> details,
        List<RemapWarning> warnings)
    {
        var srcEffective = _penumbra.GetCurrentModSettings(pair.SourceCollectionId, modDir, ignoreInheritance: false);
        var srcOwn       = _penumbra.GetCurrentModSettings(pair.SourceCollectionId, modDir, ignoreInheritance: true);
        var tgtOwn       = _penumbra.GetCurrentModSettings(pair.TargetCollectionId, modDir, ignoreInheritance: true);
        var tgtEffective = _penumbra.GetCurrentModSettings(pair.TargetCollectionId, modDir, ignoreInheritance: false);

        if (srcOwn is null && tgtOwn is null)
            return false;

        if (srcEffective is null)
        {
            if (pair.SyncEnabled && tgtOwn is { Enabled: true })
            {
                details.Add(new SyncModDetail(modDir, $"{modDir}: Enabled True -> False (unset in source)"));
                if (!dryRun)
                    _penumbra.TrySetMod(pair.TargetCollectionId, modDir, false);
                return true;
            }

            return false;
        }

        var src = srcEffective.Value;
        var rawAvailable = _penumbra.GetAvailableModSettings(modDir);
        if (rawAvailable is null)
            return false;

        var available = new Dictionary<string, ModGroupDefinition>(rawAvailable.Count, StringComparer.Ordinal);
        foreach (var (gName, (opts, gType)) in rawAvailable)
            available[gName] = new ModGroupDefinition(opts, gType is GroupType.Single);

        var computeRemap = pair.SyncOptions && (pair.AutoRemapNewMods || tgtOwn is not null);
        var remapResult = computeRemap
            ? OptionRemapper.ComputeOverrides(modDir, available, src.Settings, rules, src.Enabled)
            : new RemapResult(new Dictionary<string, List<string>>(), []);

        var remapOverrides = remapResult.Overrides;
        warnings.AddRange(remapResult.Warnings);

        var targetInheritsSourceValue = tgtOwn is null && tgtEffective is { Inherited: true }
            && tgtEffective.Value.Enabled == src.Enabled
            && tgtEffective.Value.Priority == src.Priority
            && SettingsDictEqual(tgtEffective.Value.Settings, src.Settings);

        if (tgtOwn is null)
        {
            if (remapOverrides.Count == 0 && targetInheritsSourceValue)
                return false;

            if (!src.Enabled)
                return false;

            var modChanges = new List<string>();
            if (!targetInheritsSourceValue)
            {
                if (pair.SyncEnabled)
                {
                    modChanges.Add($"Enabled -> {src.Enabled}");
                    if (!dryRun)
                        _penumbra.TrySetMod(pair.TargetCollectionId, modDir, src.Enabled);
                }

                if (pair.SyncPriority)
                {
                    if (src.Priority != 0)
                        modChanges.Add($"Priority -> {src.Priority}");
                    if (!dryRun)
                        _penumbra.TrySetModPriority(pair.TargetCollectionId, modDir, src.Priority);
                }

                if (pair.SyncOptions)
                {
                    foreach (var (groupName, _) in available)
                    {
                        var desired = remapOverrides.TryGetValue(groupName, out var remapped)
                            ? remapped
                            : src.Settings.TryGetValue(groupName, out var sOpt) ? sOpt : [];
                        if (remapOverrides.ContainsKey(groupName))
                        {
                            var srcOpts = src.Settings.TryGetValue(groupName, out var so) ? so : [];
                            modChanges.Add($"{groupName}: {FormatList(srcOpts)} -> {FormatList(desired)}");
                        }

                        if (!dryRun)
                            _penumbra.TrySetModSettings(pair.TargetCollectionId, modDir, groupName, desired);
                    }
                }
            }
            else if (pair.SyncOptions)
            {
                foreach (var (groupName, desired) in remapOverrides)
                {
                    var srcOpts = src.Settings.TryGetValue(groupName, out var so) ? so : [];
                    modChanges.Add($"{groupName}: {FormatList(srcOpts)} -> {FormatList(desired)}");
                    if (!dryRun)
                        _penumbra.TrySetModSettings(pair.TargetCollectionId, modDir, groupName, desired);
                }
            }

            if (modChanges.Count > 0)
            {
                details.Add(new SyncModDetail(modDir, $"[NEW] {modDir}: {string.Join("; ", modChanges)}"));
                return true;
            }

            return false;
        }

        var tgt = tgtOwn.Value;
        var changes = new List<string>();

        if (pair.SyncEnabled && tgt.Enabled != src.Enabled)
        {
            changes.Add($"Enabled: {tgt.Enabled} -> {src.Enabled}");
            if (!dryRun)
                _penumbra.TrySetMod(pair.TargetCollectionId, modDir, src.Enabled);
        }

        if (pair.SyncPriority && tgt.Priority != src.Priority)
        {
            changes.Add($"Priority: {tgt.Priority} -> {src.Priority}");
            if (!dryRun)
                _penumbra.TrySetModPriority(pair.TargetCollectionId, modDir, src.Priority);
        }

        if (pair.SyncOptions)
        {
            foreach (var (groupName, _) in available)
            {
                var srcOpts = src.Settings.TryGetValue(groupName, out var s) ? s : [];
                var tgtOpts = tgt.Settings.TryGetValue(groupName, out var t) ? t : [];

                if (remapOverrides.TryGetValue(groupName, out var desiredRemap))
                {
                    var hasManualNonSourceChoice = !pair.ForceRemapOnSync
                        && !OptionListEqual(tgtOpts, srcOpts)
                        && !OptionRemapper.MatchesAnySourceRule(tgtOpts, groupName, rules);

                    if (hasManualNonSourceChoice)
                        continue;

                    if (!OptionListEqual(tgtOpts, desiredRemap))
                    {
                        changes.Add($"{groupName}: {FormatList(tgtOpts)} -> {FormatList(desiredRemap)}");
                        if (!dryRun)
                            _penumbra.TrySetModSettings(pair.TargetCollectionId, modDir, groupName, desiredRemap);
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
        }

        if (changes.Count > 0)
        {
            details.Add(new SyncModDetail(modDir, $"[SYNC] {modDir}: {string.Join("; ", changes)}"));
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
            return OptionRemapper.Clean(opts[0]);
        return "[" + string.Join(", ", opts.Select(OptionRemapper.Clean)) + "]";
    }

    public void Dispose()
    {
        _penumbra.OnModSettingChanged -= OnPenumbraModSettingChanged;
        _framework.Update             -= OnFrameworkUpdate;
    }
}
