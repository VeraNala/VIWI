using VIWI.Services.Login;
using static VIWI.Core.GlobalServices;

namespace VIWI.Core;

public sealed class VIWIPlugin : IDalamudPlugin
{
    public static string Name => "VIWI Core";
    public static VIWIPlugin Instance { get; private set; } = null!;

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    internal LoginToolsService LoginTools { get; private set; }

    internal readonly WindowSystem WindowSystem = new("VIWI");
    internal MainDashboardWindow? DashboardWindow;

    public VIWIPlugin(
    IDalamudPluginInterface pluginInterface,
    IClientState clientState,
    ITargetManager targetManager,
    IPlayerState playerState,
    IObjectTable objectTable,
    IDataManager dataManager,
    IPluginLog pluginLog,
    ITextureProvider textureProvider,
    IGameGui gameGui,
    IFramework framework,
    ICommandManager commandManager,
    ISigScanner sigScanner,
    IGameInteropProvider hookProvider,
    IAddonLifecycle addonLifecycle,
    IChatGui chatGui,
    ICondition condition,
    INotificationManager notificationManager,
    IDtrBar dtrBar,
    IKeyState keyState)
    {
        Instance = this;

        GlobalServices.Initialize(
            corePlugin: this,
            pluginInterface: pluginInterface,
            clientState: clientState,
            targetManager: targetManager,
            playerState: playerState,
            objectTable: objectTable,
            dataManager: dataManager,
            pluginLog: pluginLog,
            textureProvider: textureProvider,
            gameGui: gameGui,
            framework: framework,
            commandManager: commandManager,
            sigScanner: sigScanner,
            hookProvider: hookProvider,
            addonLifecycle: addonLifecycle,
            chatGui: chatGui,
            condition: condition,
            notificationManager: notificationManager,
            dtrBar: dtrBar,
            keyState: keyState);

        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;

        var raw = pluginInterface.GetPluginConfig();

        if (raw != null && raw is not VIWIConfig)
            PluginLog.Warning($"CONFIG mismatch: {raw.GetType().FullName} (expected {typeof(VIWIConfig).FullName}). Recreating defaults.");

        var config = raw as VIWIConfig ?? new VIWIConfig();
        config.Initialize(pluginInterface);

        GlobalServices.CoreConfig = config;

        ECommonsMain.Init(
            pluginInterface,
            this,
            [Module.DalamudReflector]);

        PluginLog.Information("ECommons loaded.");

        DashboardWindow = new MainDashboardWindow(config);
        GlobalServices.DashboardWindow = DashboardWindow;

        WindowSystem.AddWindow(DashboardWindow);

        pluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi += ToggleMainUI;
        pluginInterface.UiBuilder.OpenConfigUi += ToggleMainUI;

        commandManager.AddHandler("/viwi", new Dalamud.Game.Command.CommandInfo(OnCommand){HelpMessage = "Opens the VIWI dashboard.",});

        LoginTools = new LoginToolsService(config.LoginTools, config.Save);

        ModuleManager.Initialize(config);
    }

    public void Dispose()
    {
        commandManager.RemoveHandler("/viwi");
        pluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi -= ToggleMainUI;
        pluginInterface.UiBuilder.OpenConfigUi -= ToggleMainUI;

        if (DashboardWindow is not null)
        {
            WindowSystem.RemoveWindow(DashboardWindow);
            DashboardWindow.Dispose();
        }

        ModuleManager.Dispose();
        LoginTools.Dispose();
        ECommonsMain.Dispose();
        PluginLog.Information("ECommons unloaded.");
    }

    private void ToggleMainUI() => DashboardWindow?.Toggle();

    private void OnCommand(string command, string args) => ToggleMainUI();
}