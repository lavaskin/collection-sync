using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Glamourer.Api.Enums;
using Glamourer.Api.IpcSubscribers;
using Newtonsoft.Json.Linq;

namespace CollectionSync;

public readonly record struct GlamourerDesignEntry(Guid Id, string DisplayName, string FullPath);

public sealed class GlamourerBridge : IDisposable
{
    private readonly IPluginLog            _log;
    private readonly GetDesignListExtended _getDesignListExtended;
    private readonly GetDesignJObject      _getDesignJObject;
    private readonly GetState              _getState;
    private readonly IDisposable           _stateChanged;
    private readonly IDisposable           _stateFinalized;

    public event Action<nint>? OnActorStateChanged;

    public GlamourerBridge(IDalamudPluginInterface pi, IPluginLog log)
    {
        _log                   = log;
        _getDesignListExtended = new GetDesignListExtended(pi);
        _getDesignJObject      = new GetDesignJObject(pi);
        _getState              = new GetState(pi);
        _stateChanged          = StateChanged.Subscriber(pi, HandleStateChanged);
        _stateFinalized        = StateFinalized.Subscriber(pi, HandleStateFinalized);
    }

    private void HandleStateChanged(nint actorAddress)
        => OnActorStateChanged?.Invoke(actorAddress);

    private void HandleStateFinalized(nint actorAddress, StateFinalizationType _)
        => OnActorStateChanged?.Invoke(actorAddress);

    public bool IsAvailable
    {
        get
        {
            try
            {
                _ = _getDesignListExtended.Invoke();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public List<GlamourerDesignEntry> GetDesigns()
    {
        try
        {
            var raw = _getDesignListExtended.Invoke();
            return raw
                .Select(kvp => new GlamourerDesignEntry(kvp.Key, kvp.Value.DisplayName, kvp.Value.FullPath))
                .OrderBy(d => d.FullPath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            _log.Debug($"Glamourer GetDesignListExtended failed: {ex.Message}");
            return [];
        }
    }

    public JObject? GetDesignJObject(Guid designId)
    {
        try
        {
            return _getDesignJObject.Invoke(designId);
        }
        catch (Exception ex)
        {
            _log.Debug($"Glamourer GetDesignJObject({designId}) failed: {ex.Message}");
            return null;
        }
    }

    public JObject? GetPlayerState()
    {
        try
        {
            var (ec, state) = _getState.Invoke(0);
            return ec is GlamourerApiEc.Success ? state : null;
        }
        catch (Exception ex)
        {
            _log.Debug($"Glamourer GetState(0) failed: {ex.Message}");
            return null;
        }
    }

    public void Dispose()
    {
        _stateChanged.Dispose();
        _stateFinalized.Dispose();
    }
}
