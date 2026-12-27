using CollectionSync.Core;
using Dalamud.Plugin.Services;
using Penumbra.Api.Enums;

namespace CollectionSync;

public sealed record SwitcherStatus(
    int? CurrentClan,
    int? CurrentGender,
    string MatchedRuleDescription,
    string ActiveCollectionName);

public sealed class CollectionSwitcherService : IDisposable
{
    private readonly Configuration   _config;
    private readonly PenumbraBridge  _penumbra;
    private readonly GlamourerBridge _glamourer;
    private readonly IObjectTable    _objectTable;
    private readonly IClientState    _clientState;
    private readonly IFramework      _framework;
    private readonly IPluginLog      _log;
    private readonly ActivityLog     _activity;

    private readonly DesignLookalikeScanner _lookalikes;
    private readonly Dictionary<Guid, (DateTime FetchedUtc, DesignLook? Look)> _designCache = [];
    private DateTime? _evaluateAtUtc;
    private int _pendingRedrawFrames;

    public SwitcherStatus LastStatus { get; private set; } = new(null, null, "Not evaluated yet", "Unknown");

    public CollectionSwitcherService(
        Configuration config,
        PenumbraBridge penumbra,
        GlamourerBridge glamourer,
        IObjectTable objectTable,
        IClientState clientState,
        IFramework framework,
        IPluginLog log,
        ActivityLog activity)
    {
        _config      = config;
        _penumbra    = penumbra;
        _glamourer   = glamourer;
        _objectTable = objectTable;
        _clientState = clientState;
        _framework   = framework;
        _log         = log;
        _activity    = activity;
        _lookalikes  = new DesignLookalikeScanner(ReadDesign, TimeProvider.System);

        _glamourer.OnActorStateChanged += OnGlamourerStateChanged;
        _clientState.Login             += OnLogin;
        _clientState.TerritoryChanged  += OnTerritoryChanged;
        _framework.Update              += OnFrameworkUpdate;

        if (_clientState.IsLoggedIn)
            ScheduleEvaluation(500);
    }

    public void InvalidateDesignCache()
        => _designCache.Clear();

    /// <summary>
    /// The design rules' lookalikes by rule index. Call it each frame they're shown: checking every design
    /// is spread over the calls.
    /// </summary>
    public IReadOnlyDictionary<int, RuleLookalikes> UpdateLookalikes(IReadOnlyList<Guid> designIds)
        => _lookalikes.Update(CurrentRules(), designIds, LastStatus.CurrentClan, LastStatus.CurrentGender);

    /// <summary>Checks for lookalikes again now, rather than when the last check is too old.</summary>
    public void RecheckLookalikes()
        => _lookalikes.RequestReread();

    public void ScheduleEvaluation(int delayMs = 200)
    {
        var target = DateTime.UtcNow.AddMilliseconds(delayMs);
        if (_evaluateAtUtc is null || target > _evaluateAtUtc)
            _evaluateAtUtc = target;
    }

    private void OnGlamourerStateChanged(nint actorAddress)
    {
        if (!_config.EnableAutoSwitcher || !_clientState.IsLoggedIn)
            return;

        var localPlayer = _objectTable[0];
        if (localPlayer is null || localPlayer.Address != actorAddress)
            return;

        ScheduleEvaluation(200);
    }

    private void OnLogin()
    {
        _designCache.Clear();
        ScheduleEvaluation(1000);
    }

    private void OnTerritoryChanged(uint _)
    {
        if (_config.EnableAutoSwitcher)
            ScheduleEvaluation(600);
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        if (_pendingRedrawFrames > 0)
        {
            _pendingRedrawFrames--;
            if (_pendingRedrawFrames == 0 && !_clientState.IsGPosing)
                _penumbra.RedrawPlayer();
        }

        if (_evaluateAtUtc is not null && DateTime.UtcNow >= _evaluateAtUtc.Value)
        {
            _evaluateAtUtc = null;
            EvaluateAndSwitch(forceLog: false);
        }
    }

    public void EvaluateAndSwitch(bool forceLog)
    {
        if (!_clientState.IsLoggedIn)
            return;

        var state = _glamourer.GetPlayerState();
        if (state is null)
            return;

        var look   = DesignLookReader.FromState(state);
        var clan   = look.Clan;
        var gender = look.Gender;
        var rules  = CurrentRules();

        var currentAssigned = _penumbra.GetAssignedCollection(ApiCollectionType.Yourself);
        var currentName     = currentAssigned?.Name ?? "(None)";

        Guid targetCollectionId   = Guid.Empty;
        string targetCollectionName = string.Empty;
        string matchedDescription = "No matching rule";

        // 1. Check Design Rules first (highest priority, top-to-bottom).
        if (rules.FindDesignRule(look, GetCachedDesign) is { } designRuleIndex)
        {
            var rule = _config.DesignRules[designRuleIndex];
            targetCollectionId   = rule.CollectionId;
            targetCollectionName = rule.CollectionName;
            var designName       = DesignNames.Resolve(_glamourer.GetDesigns(), rule.DesignId, rule.DesignName);
            matchedDescription   = $"Design: {designName}";
        }
        // 2. Then Race / Subrace Rules, and last the optional Fallback Collection.
        else
        {
            (var raceRuleIndex, targetCollectionId) = rules.FindWithoutDesignRule(clan, gender);
            if (raceRuleIndex is { } index)
            {
                var rule = _config.RaceRules[index];
                targetCollectionName = rule.CollectionName;
                matchedDescription   = $"Race: {rule.RaceTarget.DisplayName().Trim()}" +
                    (rule.Gender is GenderFilter.Any ? string.Empty : $" ({rule.Gender})");
            }
            else if (targetCollectionId != Guid.Empty)
            {
                targetCollectionName = _config.FallbackCollectionName;
                matchedDescription   = "Fallback collection";
            }
        }

        if (targetCollectionId == Guid.Empty)
        {
            LastStatus = new SwitcherStatus(clan, gender, matchedDescription, currentName);
            if (forceLog)
                _activity.Add("Switcher", $"Evaluated ({(clan.HasValue ? RaceMatchExtensions.ClanDisplayName(clan.Value) : "Unknown")}): no rule matched; keeping '{currentName}'.");
            return;
        }

        var collections = _penumbra.GetCollections();
        if (collections.TryGetValue(targetCollectionId, out var liveName))
            targetCollectionName = liveName;

        if (!_config.EnableAutoSwitcher && !forceLog)
        {
            LastStatus = new SwitcherStatus(clan, gender, $"{matchedDescription} (auto-switch paused)", currentName);
            return;
        }

        if (currentAssigned?.Id == targetCollectionId)
        {
            LastStatus = new SwitcherStatus(clan, gender, matchedDescription, targetCollectionName);
            if (forceLog)
                _activity.Add("Switcher", $"Matched {matchedDescription} -> already using '{targetCollectionName}'.");
            return;
        }

        var ec = _penumbra.SetAssignedCollection(ApiCollectionType.Yourself, targetCollectionId);
        if (ec is PenumbraApiEc.Success or PenumbraApiEc.NothingChanged)
        {
            if (_config.AlsoSwitchSelectedUi)
                _penumbra.SetAssignedCollection(ApiCollectionType.Current, targetCollectionId);

            if (_config.RedrawOnCollectionSwitch && !_clientState.IsGPosing)
                _pendingRedrawFrames = 3; // Give Penumbra a few frames to build the collection cache if needed.

            LastStatus = new SwitcherStatus(clan, gender, matchedDescription, targetCollectionName);
            _activity.Add("Switcher", $"Switched Your Character collection '{currentName}' -> '{targetCollectionName}' ({matchedDescription}).");
            _log.Information($"Switched Penumbra Yourself collection to {targetCollectionName} ({matchedDescription}).");
        }
        else
        {
            LastStatus = new SwitcherStatus(clan, gender, $"{matchedDescription} (switch failed: {ec})", currentName);
            _activity.Add("Switcher", $"Failed to switch to '{targetCollectionName}': {ec}.", isWarning: true);
        }
    }

    private SwitcherRules CurrentRules()
        => new(
            _config.DesignRules.Select(r => new DesignRule(r.Enabled, r.DesignId, r.CollectionId)).ToList(),
            _config.RaceRules.Select(r => new RaceRule(r.Enabled, r.RaceTarget, r.Gender, r.CollectionId)).ToList(),
            _config.FallbackCollectionId,
            _config.IgnoreHairAndMakeupInMatch);

    private DesignLook? GetCachedDesign(Guid designId)
    {
        var now = DateTime.UtcNow;
        if (_designCache.TryGetValue(designId, out var cached) && (now - cached.FetchedUtc).TotalSeconds < 30)
            return cached.Look;

        var look = ReadDesign(designId);
        _designCache[designId] = (now, look);
        return look;
    }

    private DesignLook? ReadDesign(Guid designId)
        => _glamourer.GetDesignJObject(designId) is { } design ? DesignLookReader.FromDesign(design) : null;

    public void Dispose()
    {
        _glamourer.OnActorStateChanged -= OnGlamourerStateChanged;
        _clientState.Login             -= OnLogin;
        _clientState.TerritoryChanged  -= OnTerritoryChanged;
        _framework.Update              -= OnFrameworkUpdate;
    }
}
