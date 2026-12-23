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
        ActivityLog activity)
    {
        _config    = config;
        _penumbra  = penumbra;
        _framework = framework;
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
        Dictionary<Guid, HashSet<string>?> batch;
        lock (_queueLock)
        {
            if (_pendingBySource.Count == 0 || DateTime.UtcNow < _pendingUntilUtc)
                return;

            batch = new Dictionary<Guid, HashSet<string>?>(_pendingBySource);
            _pendingBySource.Clear();
        }

        var enabledEdges = new List<SyncEdge<SyncPairConfig>>();
        foreach (var pair in _config.SyncPairs)
        {
            if (pair.Enabled && pair.AutoSyncOnChange && pair.SourceCollectionId != Guid.Empty && pair.TargetCollectionId != Guid.Empty)
                enabledEdges.Add(new SyncEdge<SyncPairConfig>(pair, pair.SourceCollectionId, pair.TargetCollectionId));
        }

        foreach (var (sourceId, modSet) in batch)
        {
            var downstreamPairs = SyncGraph.ResolveDownstreamPairs(sourceId, enabledEdges);
            foreach (var pair in downstreamPairs)
            {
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
            return ErrorReport(pair, "Select both a Source and Target collection first.");

        if (pair.SourceCollectionId == pair.TargetCollectionId)
            return ErrorReport(pair, "Source and Target collections must be different.");

        var srcAll = _penumbra.GetAllModSettings(pair.SourceCollectionId, ignoreInheritance: false);
        var tgtOwn = _penumbra.GetAllModSettings(pair.TargetCollectionId, ignoreInheritance: true);
        if (srcAll is null || tgtOwn is null)
            return ErrorReport(pair, "Could not query Penumbra collections. Make sure Penumbra is loaded.");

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
        var compiledRules = OptionRemapper.CompileRules(pair.GetEffectiveRules());
        var scope = pair.ToScopeOptions();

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

                if (SyncSingleMod(pair, scope, compiledRules, modDir, dryRun, details, warnings))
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
        SyncScopeOptions scope,
        IReadOnlyList<CompiledRemapRule> compiledRules,
        string modDir,
        bool dryRun,
        List<SyncModDetail> details,
        List<RemapWarning> warnings)
    {
        var srcEffective = _penumbra.GetCurrentModSettings(pair.SourceCollectionId, modDir, ignoreInheritance: false);
        var srcOwn       = _penumbra.GetCurrentModSettings(pair.SourceCollectionId, modDir, ignoreInheritance: true);
        var tgtOwn       = _penumbra.GetCurrentModSettings(pair.TargetCollectionId, modDir, ignoreInheritance: true);
        var tgtEffective = _penumbra.GetCurrentModSettings(pair.TargetCollectionId, modDir, ignoreInheritance: false);

        var plan = SyncPlanner.PlanModSync(
            modDir,
            scope,
            compiledRules,
            srcEffective,
            srcOwn,
            tgtOwn,
            tgtEffective,
            () => QueryAvailableGroups(modDir));

        warnings.AddRange(plan.Warnings);

        if (!plan.HasChanges)
            return false;

        if (!dryRun)
            ApplyPlan(pair.TargetCollectionId, modDir, plan);

        if (plan.DetailSummary is not null)
            details.Add(new SyncModDetail(modDir, plan.DetailSummary));

        return true;
    }

    private Dictionary<string, ModGroupDefinition>? QueryAvailableGroups(string modDir)
    {
        var rawAvailable = _penumbra.GetAvailableModSettings(modDir);
        if (rawAvailable is null)
            return null;

        var available = new Dictionary<string, ModGroupDefinition>(rawAvailable.Count, StringComparer.Ordinal);
        foreach (var (gName, (opts, gType)) in rawAvailable)
            available[gName] = new ModGroupDefinition(opts, gType is GroupType.Single);

        return available;
    }

    private void ApplyPlan(Guid targetCollectionId, string modDir, ModSyncPlan plan)
    {
        if (plan.SetEnabled is { } enabled)
            _penumbra.TrySetMod(targetCollectionId, modDir, enabled);

        if (plan.SetPriority is { } priority)
            _penumbra.TrySetModPriority(targetCollectionId, modDir, priority);

        foreach (var update in plan.GroupUpdates)
            _penumbra.TrySetModSettings(targetCollectionId, modDir, update.GroupName, update.Options);
    }

    private static SyncReport ErrorReport(SyncPairConfig pair, string message)
        => new(
            pair.SourceCollectionId,
            pair.TargetCollectionId,
            pair.SourceCollectionName,
            pair.TargetCollectionName,
            0,
            0,
            [],
            [new RemapWarning(string.Empty, string.Empty, message)]);

    public void Dispose()
    {
        _penumbra.OnModSettingChanged -= OnPenumbraModSettingChanged;
        _framework.Update             -= OnFrameworkUpdate;
    }
}
