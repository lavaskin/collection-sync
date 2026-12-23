using Dalamud.Plugin.Services;
using Newtonsoft.Json.Linq;
using Penumbra.Api.Enums;

namespace CollectionSync;

public sealed record SwitcherStatus(
    int? CurrentClan,
    int? CurrentGender,
    string MatchedRuleDescription,
    string ActiveCollectionName);

public sealed class CollectionSwitcherService : IDisposable
{
    private static readonly HashSet<string> AlwaysIgnoredCustomizeKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Wetness",
        "Race", // Implied by Clan; Glamourer stores Apply=true on Clan, not Race.
    };

    private static readonly HashSet<string> HairAndMakeupKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hairstyle",
        "Highlights",
        "HairColor",
        "HighlightsColor",
        "FacePaint",
        "FacePaintReversed",
        "FacePaintColor",
        "Lipstick",
        "LipColor",
    };

    private readonly Configuration   _config;
    private readonly PenumbraBridge  _penumbra;
    private readonly GlamourerBridge _glamourer;
    private readonly IObjectTable    _objectTable;
    private readonly IClientState    _clientState;
    private readonly IFramework      _framework;
    private readonly IPluginLog      _log;
    private readonly ActivityLog     _activity;

    private readonly Dictionary<Guid, (DateTime FetchedUtc, JObject? Data)> _designCache = [];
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

        _glamourer.OnActorStateChanged += OnGlamourerStateChanged;
        _clientState.Login             += OnLogin;
        _clientState.TerritoryChanged  += OnTerritoryChanged;
        _framework.Update              += OnFrameworkUpdate;

        if (_clientState.IsLoggedIn)
            ScheduleEvaluation(500);
    }

    public void InvalidateDesignCache()
        => _designCache.Clear();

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

        var customize = state["Customize"] as JObject;
        int? clan   = customize?["Clan"]?["Value"]?.Value<int>();
        int? gender = customize?["Gender"]?["Value"]?.Value<int>();

        var currentAssigned = _penumbra.GetAssignedCollection(ApiCollectionType.Yourself);
        var currentName     = currentAssigned?.Name ?? "(None)";

        Guid targetCollectionId   = Guid.Empty;
        string targetCollectionName = string.Empty;
        string matchedDescription = "No matching rule";

        // 1. Check Design Rules first (highest priority, top-to-bottom).
        foreach (var rule in _config.DesignRules)
        {
            if (!rule.Enabled || rule.DesignId == Guid.Empty || rule.CollectionId == Guid.Empty)
                continue;

            var designObj = GetCachedDesign(rule.DesignId);
            if (designObj is null)
                continue;

            if (DesignMatchesState(designObj, state, _config.IgnoreHairAndMakeupInMatch))
            {
                targetCollectionId   = rule.CollectionId;
                targetCollectionName = rule.CollectionName;
                matchedDescription   = $"Design: {rule.DesignName}";
                break;
            }
        }

        // 2. Check Race / Subrace Rules if no Design Rule matched.
        if (targetCollectionId == Guid.Empty && clan.HasValue)
        {
            foreach (var rule in _config.RaceRules)
            {
                if (!rule.Enabled || rule.CollectionId == Guid.Empty)
                    continue;

                if (!rule.RaceTarget.MatchesClan(clan.Value))
                    continue;

                if (!GenderMatches(rule.Gender, gender))
                    continue;

                targetCollectionId   = rule.CollectionId;
                targetCollectionName = rule.CollectionName;
                matchedDescription   = $"Race: {rule.RaceTarget.DisplayName().Trim()}" +
                    (rule.Gender is GenderFilter.Any ? string.Empty : $" ({rule.Gender})");
                break;
            }
        }

        // 3. Optional Fallback Collection.
        if (targetCollectionId == Guid.Empty && _config.FallbackCollectionId != Guid.Empty)
        {
            targetCollectionId   = _config.FallbackCollectionId;
            targetCollectionName = _config.FallbackCollectionName;
            matchedDescription   = "Fallback collection";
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

    private JObject? GetCachedDesign(Guid designId)
    {
        var now = DateTime.UtcNow;
        if (_designCache.TryGetValue(designId, out var cached) && (now - cached.FetchedUtc).TotalSeconds < 30)
            return cached.Data;

        var data = _glamourer.GetDesignJObject(designId);
        _designCache[designId] = (now, data);
        return data;
    }

    private static bool GenderMatches(GenderFilter filter, int? genderVal)
        => filter switch
        {
            GenderFilter.Any    => true,
            GenderFilter.Male   => genderVal == 0,
            GenderFilter.Female => genderVal == 1,
            _                   => true,
        };

    private static bool DesignMatchesState(JObject design, JObject state, bool ignoreHairAndMakeup)
    {
        var designCustomize = design["Customize"] as JObject;
        var stateCustomize  = state["Customize"] as JObject;

        var checkedCustomize = 0;
        if (designCustomize is not null && stateCustomize is not null)
        {
            foreach (var prop in designCustomize.Properties())
            {
                if (AlwaysIgnoredCustomizeKeys.Contains(prop.Name))
                    continue;
                if (ignoreHairAndMakeup && HairAndMakeupKeys.Contains(prop.Name))
                    continue;

                if (prop.Value is not JObject fieldObj)
                    continue;

                if (fieldObj["Apply"]?.Value<bool>() != true)
                    continue;

                var expected = fieldObj["Value"];
                var actual   = (stateCustomize[prop.Name] as JObject)?["Value"];
                if (expected is null || actual is null)
                    return false;

                checkedCustomize++;
                if (!JToken.DeepEquals(expected, actual))
                    return false;
            }
        }

        if (checkedCustomize > 0)
            return true;

        // If the design had no applied Customize fields at all (e.g. an outfit-only design),
        // fall back to checking applied Equipment item IDs.
        var designEquip = design["Equipment"] as JObject;
        var stateEquip  = state["Equipment"] as JObject;
        var checkedEquip = 0;
        if (designEquip is not null && stateEquip is not null)
        {
            foreach (var prop in designEquip.Properties())
            {
                if (prop.Value is not JObject slotObj)
                    continue;
                if (slotObj["Apply"]?.Value<bool>() != true)
                    continue;

                var expectedId = slotObj["ItemId"];
                var actualId   = (stateEquip[prop.Name] as JObject)?["ItemId"];
                if (expectedId is null || actualId is null)
                    return false;

                checkedEquip++;
                if (!JToken.DeepEquals(expectedId, actualId))
                    return false;
            }
        }

        return checkedEquip > 0;
    }

    public void Dispose()
    {
        _glamourer.OnActorStateChanged -= OnGlamourerStateChanged;
        _clientState.Login             -= OnLogin;
        _clientState.TerritoryChanged  -= OnTerritoryChanged;
        _framework.Update              -= OnFrameworkUpdate;
    }
}
