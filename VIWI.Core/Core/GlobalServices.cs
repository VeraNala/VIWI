namespace VIWI.Core;

public static class GlobalServices
{
    public static VIWIPlugin CorePlugin { get; private set; } = null!;
    public static VIWIConfig CoreConfig { get; internal set; } = null!;

    public static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    public static IPluginLog PluginLog { get; private set; } = null!;
    public static IClientState ClientState { get; private set; } = null!;
    public static ITargetManager TargetManager { get; private set; } = null!;
    public static IPlayerState PlayerState { get; private set; } = null!;
    public static IObjectTable ObjectTable { get; private set; } = null!;
    public static IDataManager DataManager { get; private set; } = null!;
    public static ITextureProvider TextureProvider { get; private set; } = null!;
    public static ISeStringEvaluator SeStringEvaluator { get; private set; } = null!;
    public static IGameGui GameGui { get; private set; } = null!;
    public static IFramework Framework { get; private set; } = null!;
    public static ICommandManager CommandManager { get; private set; } = null!;
    public static ISigScanner SigScanner { get; private set; } = null!;
    public static IGameInteropProvider HookProvider { get; private set; } = null!;
    public static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    public static IChatGui ChatGui { get; private set; } = null!;
    public static ICondition Condition { get; private set; } = null!;
    public static INotificationManager NotificationManager { get; private set; } = null!;
    public static IDtrBar DtrBar { get; private set; } = null!;
    public static IKeyState KeyState { get; private set; } = null!;

    public static MainDashboardWindow DashboardWindow { get; internal set; } = null!;

    public static bool IsInitialized { get; private set; }

    internal static void Initialize(
        VIWIPlugin corePlugin,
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
        if (IsInitialized)
            PluginLog.Error("Services", null!, "Services already initialized.");

        CorePlugin = corePlugin;
        PluginInterface = pluginInterface;
        ClientState = clientState;
        TargetManager = targetManager;
        PlayerState = playerState;
        ObjectTable = objectTable;
        DataManager = dataManager;
        PluginLog = pluginLog;
        TextureProvider = textureProvider;
        GameGui = gameGui;
        Framework = framework;
        CommandManager = commandManager;
        SigScanner = sigScanner;
        HookProvider = hookProvider;
        AddonLifecycle = addonLifecycle;
        ChatGui = chatGui;
        Condition = condition;
        NotificationManager = notificationManager;
        DtrBar = dtrBar;
        KeyState = keyState;

        IsInitialized = true;
    }
}