using CollectionSync.Core;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace CollectionSync;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandMain  = "/csync";
    private const string CommandAlias = "/collectionsync";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager         CommandManager  { get; private set; } = null!;
    [PluginService] internal static IClientState            ClientState     { get; private set; } = null!;
    [PluginService] internal static IFramework              Framework       { get; private set; } = null!;
    [PluginService] internal static IObjectTable            ObjectTable     { get; private set; } = null!;
    [PluginService] internal static IChatGui                ChatGui         { get; private set; } = null!;
    [PluginService] internal static IPluginLog              Log             { get; private set; } = null!;

    private readonly Configuration             _config;
    private readonly ActivityLog               _activity = new();
    private readonly PenumbraBridge            _penumbra;
    private readonly GlamourerBridge           _glamourer;
    private readonly CollectionSyncService     _syncService;
    private readonly CollectionSwitcherService _switcherService;
    private readonly WindowSystem              _windowSystem = new("CollectionSync");
    private readonly MainWindow                _mainWindow;

    public Plugin()
    {
        _config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        if (_config.MigrateIfNeeded())
            SaveConfig();

        _penumbra        = new PenumbraBridge(PluginInterface, Log);
        _glamourer       = new GlamourerBridge(PluginInterface, Log);
        _syncService     = new CollectionSyncService(_config, _penumbra, Framework, _activity);
        _switcherService = new CollectionSwitcherService(_config, _penumbra, _glamourer, ObjectTable, ClientState, Framework, Log, _activity);
        _mainWindow      = new MainWindow(_config, SaveConfig, _penumbra, _glamourer, _syncService, _switcherService, _activity);

        _windowSystem.AddWindow(_mainWindow);

        var cmdInfo = new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Collection Sync. Use '/csync sync' to sync all pairs or '/csync check' to evaluate collection switching.",
        };
        CommandManager.AddHandler(CommandMain, cmdInfo);
        CommandManager.AddHandler(CommandAlias, new CommandInfo(OnCommand) { ShowInHelp = false });

        PluginInterface.UiBuilder.Draw         += _windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi   += _mainWindow.Toggle;
        PluginInterface.UiBuilder.OpenConfigUi += _mainWindow.Toggle;
    }

    private void SaveConfig()
        => PluginInterface.SavePluginConfig(_config);

    private void OnCommand(string command, string arguments)
    {
        var arg = arguments.Trim().ToLowerInvariant();
        switch (arg)
        {
            case "sync":
                var enabledEdges = _config.SyncPairs
                    .Where(p => p.Enabled)
                    .Select(p => new SyncEdge<SyncPairConfig>(p, p.SourceCollectionId, p.TargetCollectionId))
                    .ToList();
                var orderedPairs = SyncGraph.ResolveExecutionOrder(enabledEdges);
                var totalUpdated = 0;
                foreach (var pair in orderedPairs)
                    totalUpdated += _syncService.SyncPair(pair, dryRun: false).UpdatedMods;
                ChatGui.Print($"[CollectionSync] Synced {totalUpdated} mod(s).");
                break;

            case "check":
            case "eval":
                _switcherService.EvaluateAndSwitch(forceLog: true);
                ChatGui.Print($"[CollectionSync] {_switcherService.LastStatus.MatchedRuleDescription} -> {_switcherService.LastStatus.ActiveCollectionName}");
                break;

            default:
                _mainWindow.Toggle();
                break;
        }
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw         -= _windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi   -= _mainWindow.Toggle;
        PluginInterface.UiBuilder.OpenConfigUi -= _mainWindow.Toggle;

        CommandManager.RemoveHandler(CommandMain);
        CommandManager.RemoveHandler(CommandAlias);
        _windowSystem.RemoveAllWindows();

        _switcherService.Dispose();
        _syncService.Dispose();
        _glamourer.Dispose();
        _penumbra.Dispose();
    }
}
