using CollectionSync.Core;

namespace CollectionSync;

public readonly record struct GlamourerDesignEntry(Guid Id, string DisplayName, string FullPath);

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

public sealed record SwitcherStatus(
    int? CurrentClan,
    int? CurrentGender,
    string MatchedRuleDescription,
    string ActiveCollectionName);

public sealed class PenumbraBridge
{
    private readonly Dictionary<Guid, string> _collections;
    private readonly Dictionary<string, string> _mods;

    public PenumbraBridge(
        bool isAvailable,
        Dictionary<Guid, string>? collections = null,
        Dictionary<string, string>? mods = null)
    {
        IsAvailable = isAvailable;
        _collections = collections ?? [];
        _mods = mods ?? [];
    }

    public bool IsAvailable { get; }

    public Dictionary<Guid, string> GetCollections()
        => new(_collections);

    public Dictionary<string, string> GetModList()
        => new(_mods);
}

public sealed class GlamourerBridge
{
    private readonly List<GlamourerDesignEntry> _designs;

    public GlamourerBridge(bool isAvailable, List<GlamourerDesignEntry>? designs = null)
    {
        IsAvailable = isAvailable;
        _designs = designs ?? [];
    }

    public bool IsAvailable { get; }

    public List<GlamourerDesignEntry> GetDesigns()
        => [.. _designs];
}

public sealed class CollectionSyncService
{
    public CollectionSyncService(SyncReport? lastReport = null)
    {
        LastReport = lastReport;
    }

    public SyncReport? LastReport { get; private set; }

    public SyncReport SyncPair(SyncPairConfig pair, bool dryRun)
    {
        LastReport ??= new SyncReport(
            pair.SourceCollectionId,
            pair.TargetCollectionId,
            pair.SourceCollectionName,
            pair.TargetCollectionName,
            0,
            0,
            [],
            []);
        return LastReport;
    }
}

public sealed class CollectionSwitcherService
{
    private readonly Dictionary<int, RuleLookalikes> _lookalikes;

    public CollectionSwitcherService(SwitcherStatus? lastStatus = null, Dictionary<int, RuleLookalikes>? lookalikes = null)
    {
        _lookalikes = lookalikes ?? [];
        LastStatus = lastStatus ?? new SwitcherStatus(null, null, "Not evaluated yet", "Unknown");
    }

    public SwitcherStatus LastStatus { get; }

    public void UpdateLookalikes(IReadOnlyList<GlamourerDesignEntry> designs)
    {
    }

    public RuleLookalikes? GetLookalikes(int designRuleIndex)
        => _lookalikes.GetValueOrDefault(designRuleIndex);

    public void InvalidateDesignCache()
    {
    }

    public void EvaluateAndSwitch(bool forceLog = false)
    {
    }

    public void ScheduleEvaluation(int delayMs)
    {
    }
}
