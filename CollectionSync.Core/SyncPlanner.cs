namespace CollectionSync.Core;

public readonly record struct ModSettingSnapshot(
    bool Enabled,
    int Priority,
    Dictionary<string, List<string>> Settings,
    bool Inherited);

public readonly record struct SyncScopeOptions(
    bool SyncEnabled,
    bool SyncPriority,
    bool SyncOptions,
    bool AutoRemapNewMods,
    bool ForceRemapOnSync);

public readonly record struct GroupSettingUpdate(string GroupName, List<string> Options);

public sealed record ModSyncPlan(
    bool? SetEnabled,
    int? SetPriority,
    List<GroupSettingUpdate> GroupUpdates,
    string? DetailSummary,
    List<RemapWarning> Warnings)
{
    public static readonly ModSyncPlan Empty = new(null, null, [], null, []);

    public bool HasChanges => SetEnabled.HasValue || SetPriority.HasValue || GroupUpdates.Count > 0;
}

public static class SyncPlanner
{
    public static ModSyncPlan PlanModSync(
        string modDir,
        SyncScopeOptions options,
        IReadOnlyList<CompiledRemapRule> compiledRules,
        ModSettingSnapshot? srcEffective,
        ModSettingSnapshot? srcOwn,
        ModSettingSnapshot? tgtOwn,
        ModSettingSnapshot? tgtEffective,
        IReadOnlyDictionary<string, ModGroupDefinition>? availableGroups)
        => PlanModSync(modDir, options, compiledRules, srcEffective, srcOwn, tgtOwn, tgtEffective, () => availableGroups);

    public static ModSyncPlan PlanModSync(
        string modDir,
        SyncScopeOptions options,
        IReadOnlyList<CompiledRemapRule> compiledRules,
        ModSettingSnapshot? srcEffective,
        ModSettingSnapshot? srcOwn,
        ModSettingSnapshot? tgtOwn,
        ModSettingSnapshot? tgtEffective,
        Func<IReadOnlyDictionary<string, ModGroupDefinition>?> getAvailableGroups)
    {
        if (srcOwn is null && tgtOwn is null)
            return ModSyncPlan.Empty;

        if (srcEffective is null)
        {
            if (options.SyncEnabled && tgtOwn is { Enabled: true })
            {
                return new ModSyncPlan(
                    SetEnabled: false,
                    SetPriority: null,
                    GroupUpdates: [],
                    DetailSummary: $"{modDir}: Enabled True -> False (unset in source)",
                    Warnings: []);
            }

            return ModSyncPlan.Empty;
        }

        var available = getAvailableGroups();
        if (available is null)
            return ModSyncPlan.Empty;

        var src = srcEffective.Value;
        var computeRemap = options.SyncOptions && (options.AutoRemapNewMods || tgtOwn is not null);
        var remapResult = computeRemap
            ? OptionRemapper.ComputeOverrides(modDir, available, src.Settings, compiledRules, src.Enabled)
            : new RemapResult(new Dictionary<string, List<string>>(), []);

        var remapOverrides = remapResult.Overrides;
        var warnings = remapResult.Warnings;

        var targetInheritsSourceValue = tgtOwn is null
            && tgtEffective is { Inherited: true }
            && tgtEffective.Value.Enabled == src.Enabled
            && tgtEffective.Value.Priority == src.Priority
            && SettingsDictEqual(tgtEffective.Value.Settings, src.Settings);

        if (tgtOwn is null)
            return PlanNewTargetMod(modDir, options, src, available, remapOverrides, targetInheritsSourceValue, warnings);

        return PlanExistingTargetMod(modDir, options, compiledRules, src, tgtOwn.Value, available, remapOverrides, warnings);
    }

    private static ModSyncPlan PlanNewTargetMod(
        string modDir,
        SyncScopeOptions options,
        ModSettingSnapshot src,
        IReadOnlyDictionary<string, ModGroupDefinition> available,
        Dictionary<string, List<string>> remapOverrides,
        bool targetInheritsSourceValue,
        List<RemapWarning> warnings)
    {
        if (remapOverrides.Count == 0 && targetInheritsSourceValue)
            return new ModSyncPlan(null, null, [], null, warnings);

        if (!src.Enabled)
            return new ModSyncPlan(null, null, [], null, warnings);

        bool? setEnabled = null;
        int? setPriority = null;
        var groupUpdates = new List<GroupSettingUpdate>();
        var modChanges = new List<string>();

        if (!targetInheritsSourceValue)
        {
            if (options.SyncEnabled)
            {
                setEnabled = src.Enabled;
                modChanges.Add($"Enabled -> {src.Enabled}");
            }

            if (options.SyncPriority && (src.Priority != 0 || setEnabled.HasValue))
            {
                setPriority = src.Priority;
                if (src.Priority != 0)
                    modChanges.Add($"Priority -> {src.Priority}");
            }

            if (options.SyncOptions)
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

                    groupUpdates.Add(new GroupSettingUpdate(groupName, desired));
                }

                if (modChanges.Count == 0 && groupUpdates.Count > 0)
                    modChanges.Add("Options synced");
            }
        }
        else if (options.SyncOptions)
        {
            foreach (var (groupName, desired) in remapOverrides)
            {
                var srcOpts = src.Settings.TryGetValue(groupName, out var so) ? so : [];
                modChanges.Add($"{groupName}: {FormatList(srcOpts)} -> {FormatList(desired)}");
                groupUpdates.Add(new GroupSettingUpdate(groupName, desired));
            }
        }

        var detailSummary = modChanges.Count > 0
            ? $"[NEW] {modDir}: {string.Join("; ", modChanges)}"
            : null;

        return new ModSyncPlan(setEnabled, setPriority, groupUpdates, detailSummary, warnings);
    }

    private static ModSyncPlan PlanExistingTargetMod(
        string modDir,
        SyncScopeOptions options,
        IReadOnlyList<CompiledRemapRule> compiledRules,
        ModSettingSnapshot src,
        ModSettingSnapshot tgt,
        IReadOnlyDictionary<string, ModGroupDefinition> available,
        Dictionary<string, List<string>> remapOverrides,
        List<RemapWarning> warnings)
    {
        bool? setEnabled = null;
        int? setPriority = null;
        var groupUpdates = new List<GroupSettingUpdate>();
        var changes = new List<string>();

        if (options.SyncEnabled && tgt.Enabled != src.Enabled)
        {
            setEnabled = src.Enabled;
            changes.Add($"Enabled: {tgt.Enabled} -> {src.Enabled}");
        }

        if (options.SyncPriority && tgt.Priority != src.Priority)
        {
            setPriority = src.Priority;
            changes.Add($"Priority: {tgt.Priority} -> {src.Priority}");
        }

        if (options.SyncOptions)
        {
            foreach (var (groupName, _) in available)
            {
                var srcOpts = src.Settings.TryGetValue(groupName, out var s) ? s : [];
                var tgtOpts = tgt.Settings.TryGetValue(groupName, out var t) ? t : [];

                if (remapOverrides.TryGetValue(groupName, out var desiredRemap))
                {
                    var hasManualNonSourceChoice = !options.ForceRemapOnSync
                        && !OptionListEqual(tgtOpts, srcOpts)
                        && !OptionRemapper.MatchesAnySourceRule(tgtOpts, groupName, compiledRules);

                    if (hasManualNonSourceChoice)
                        continue;

                    if (!OptionListEqual(tgtOpts, desiredRemap))
                    {
                        changes.Add($"{groupName}: {FormatList(tgtOpts)} -> {FormatList(desiredRemap)}");
                        groupUpdates.Add(new GroupSettingUpdate(groupName, desiredRemap));
                    }
                }
                else if (!OptionListEqual(tgtOpts, srcOpts))
                {
                    changes.Add($"{groupName}: {FormatList(tgtOpts)} -> {FormatList(srcOpts)}");
                    groupUpdates.Add(new GroupSettingUpdate(groupName, srcOpts));
                }
            }
        }

        var detailSummary = changes.Count > 0
            ? $"[SYNC] {modDir}: {string.Join("; ", changes)}"
            : null;

        return new ModSyncPlan(setEnabled, setPriority, groupUpdates, detailSummary, warnings);
    }

    private static bool OptionListEqual(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (a.Count != b.Count)
            return false;

        if (a.Count == 1)
            return string.Equals(a[0], b[0], StringComparison.Ordinal);

        return a.OrderBy(x => x, StringComparer.Ordinal)
            .SequenceEqual(b.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal);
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
}
