using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Penumbra.Api.Enums;
using Penumbra.Api.IpcSubscribers;

namespace CollectionSync;

public readonly record struct ModSettingSnapshot(
    bool Enabled,
    int Priority,
    Dictionary<string, List<string>> Settings,
    bool Inherited);

public sealed class PenumbraBridge : IDisposable
{
    private readonly IPluginLog              _log;
    private readonly GetCollections          _getCollections;
    private readonly GetCollection           _getCollection;
    private readonly SetCollection           _setCollection;
    private readonly GetModList              _getModList;
    private readonly GetAvailableModSettings _getAvailableModSettings;
    private readonly GetCurrentModSettings   _getCurrentModSettings;
    private readonly GetAllModSettings       _getAllModSettings;
    private readonly TrySetMod               _trySetMod;
    private readonly TrySetModPriority       _trySetModPriority;
    private readonly TrySetModSettings       _trySetModSettings;
    private readonly RedrawObject            _redrawObject;
    private readonly IDisposable             _modSettingChanged;

    public event Action<ModSettingChange, Guid, string, bool>? OnModSettingChanged;

    public PenumbraBridge(IDalamudPluginInterface pi, IPluginLog log)
    {
        _log                     = log;
        _getCollections          = new GetCollections(pi);
        _getCollection           = new GetCollection(pi);
        _setCollection           = new SetCollection(pi);
        _getModList              = new GetModList(pi);
        _getAvailableModSettings = new GetAvailableModSettings(pi);
        _getCurrentModSettings   = new GetCurrentModSettings(pi);
        _getAllModSettings       = new GetAllModSettings(pi);
        _trySetMod               = new TrySetMod(pi);
        _trySetModPriority       = new TrySetModPriority(pi);
        _trySetModSettings       = new TrySetModSettings(pi);
        _redrawObject            = new RedrawObject(pi);
        _modSettingChanged       = ModSettingChanged.Subscriber(pi, HandleModSettingChanged);
    }

    private void HandleModSettingChanged(ModSettingChange type, Guid collectionId, string modDir, bool inherited)
        => OnModSettingChanged?.Invoke(type, collectionId, modDir, inherited);

    public bool IsAvailable
    {
        get
        {
            try
            {
                _ = _getCollections.Invoke();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public Dictionary<Guid, string> GetCollections()
    {
        try
        {
            return _getCollections.Invoke();
        }
        catch (Exception ex)
        {
            _log.Debug($"Penumbra GetCollections failed: {ex.Message}");
            return [];
        }
    }

    public (Guid Id, string Name)? GetAssignedCollection(ApiCollectionType type)
    {
        try
        {
            return _getCollection.Invoke(type);
        }
        catch (Exception ex)
        {
            _log.Debug($"Penumbra GetCollection({type}) failed: {ex.Message}");
            return null;
        }
    }

    public PenumbraApiEc SetAssignedCollection(ApiCollectionType type, Guid collectionId)
    {
        try
        {
            var (ec, _) = _setCollection.Invoke(type, collectionId, allowCreateNew: true, allowDelete: false);
            return ec;
        }
        catch (Exception ex)
        {
            _log.Warning($"Penumbra SetCollection({type}, {collectionId}) failed: {ex.Message}");
            return PenumbraApiEc.UnknownError;
        }
    }

    public Dictionary<string, string> GetModList()
    {
        try
        {
            return _getModList.Invoke();
        }
        catch (Exception ex)
        {
            _log.Debug($"Penumbra GetModList failed: {ex.Message}");
            return [];
        }
    }

    public IReadOnlyDictionary<string, (string[] Options, GroupType Type)>? GetAvailableModSettings(string modDir, string modName = "")
    {
        try
        {
            return _getAvailableModSettings.Invoke(modDir, modName);
        }
        catch (Exception ex)
        {
            _log.Debug($"Penumbra GetAvailableModSettings({modDir}) failed: {ex.Message}");
            return null;
        }
    }

    public ModSettingSnapshot? GetCurrentModSettings(Guid collectionId, string modDir, bool ignoreInheritance = false, string modName = "")
    {
        try
        {
            var (ec, data) = _getCurrentModSettings.Invoke(collectionId, modDir, modName, ignoreInheritance);
            if (ec is not PenumbraApiEc.Success || data is null)
                return null;

            var (enabled, priority, settings, inherited) = data.Value;
            return new ModSettingSnapshot(enabled, priority, settings ?? [], inherited);
        }
        catch (Exception ex)
        {
            _log.Debug($"Penumbra GetCurrentModSettings({collectionId}, {modDir}) failed: {ex.Message}");
            return null;
        }
    }

    public Dictionary<string, ModSettingSnapshot>? GetAllModSettings(Guid collectionId, bool ignoreInheritance = false)
    {
        try
        {
            var (ec, data) = _getAllModSettings.Invoke(collectionId, ignoreInheritance, ignoreTemporary: true, key: 0);
            if (ec is not PenumbraApiEc.Success || data is null)
                return null;

            var result = new Dictionary<string, ModSettingSnapshot>(data.Count, StringComparer.Ordinal);
            foreach (var (modDir, tuple) in data)
            {
                var (enabled, priority, settings, inherited, _) = tuple;
                result[modDir] = new ModSettingSnapshot(enabled, priority, settings ?? [], inherited);
            }

            return result;
        }
        catch (Exception ex)
        {
            _log.Debug($"Penumbra GetAllModSettings({collectionId}) failed: {ex.Message}");
            return null;
        }
    }

    public PenumbraApiEc TrySetMod(Guid collectionId, string modDir, bool enabled, string modName = "")
    {
        try
        {
            return _trySetMod.Invoke(collectionId, modDir, enabled, modName);
        }
        catch (Exception ex)
        {
            _log.Warning($"Penumbra TrySetMod({modDir}) failed: {ex.Message}");
            return PenumbraApiEc.UnknownError;
        }
    }

    public PenumbraApiEc TrySetModPriority(Guid collectionId, string modDir, int priority, string modName = "")
    {
        try
        {
            return _trySetModPriority.Invoke(collectionId, modDir, priority, modName);
        }
        catch (Exception ex)
        {
            _log.Warning($"Penumbra TrySetModPriority({modDir}) failed: {ex.Message}");
            return PenumbraApiEc.UnknownError;
        }
    }

    public PenumbraApiEc TrySetModSettings(Guid collectionId, string modDir, string groupName, IReadOnlyList<string> options, string modName = "")
    {
        try
        {
            return _trySetModSettings.Invoke(collectionId, modDir, groupName, options, modName);
        }
        catch (Exception ex)
        {
            _log.Warning($"Penumbra TrySetModSettings({modDir}, {groupName}) failed: {ex.Message}");
            return PenumbraApiEc.UnknownError;
        }
    }

    public void RedrawPlayer()
    {
        try
        {
            _redrawObject.Invoke(0, RedrawType.Redraw);
        }
        catch (Exception ex)
        {
            _log.Debug($"Penumbra RedrawObject(0) failed: {ex.Message}");
        }
    }

    public void Dispose()
        => _modSettingChanged.Dispose();
}
