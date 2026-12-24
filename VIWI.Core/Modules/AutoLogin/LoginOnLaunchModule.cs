using Dalamud.Bindings.ImGui;
using VIWI.Services.Login;
using static VIWI.Core.GlobalServices;

namespace VIWI.Modules.AutoLogin;

internal sealed class LoginOnLaunchModule : VIWIModuleBase<LoginToolsConfig>
{
    public const string ModuleName = "LoginOnLaunch";
    public override string Name => ModuleName;
    public LoginToolsConfig _configuration => ModuleConfig;
    internal static LoginOnLaunchModule? Instance { get; private set; }
    public static bool Enabled => Instance?._configuration.LoginOnLaunchEnabled ?? false;
    protected override LoginToolsConfig CreateConfig() => new();
    protected override LoginToolsConfig GetConfigBranch(VIWIConfig core) => core.LoginTools;
    protected override void SetConfigBranch(VIWIConfig core, LoginToolsConfig configuration) => core.LoginTools = configuration;
    protected override bool GetEnabled(LoginToolsConfig configuration) => configuration.LoginOnLaunchEnabled;
    protected override void SetEnabledValue(LoginToolsConfig configuration, bool enabled) => configuration.LoginOnLaunchEnabled = enabled;

    public void SaveConfig() => CoreConfig.Save();

    private LoginToolsService LoginTools => CorePlugin.LoginTools;
    private LoginService Login => LoginTools.Login;
    private LoginSnapshotService Snapshots => LoginTools.Snapshots;

    private bool _initialized;
    public override void Initialize(VIWIConfig config)
    {
        Instance = this;

        base.Initialize(config);

        if (_initialized)
            return;

        _initialized = true;

        if (_configuration.LoginOnLaunchEnabled)
        {
            Enable();
            TryLoginOnLaunch();
        }
    }

    public override void Enable()
    {
        Log.Info(Name, "LoginOnLaunch enabled.");
    }

    public override void Disable()
    {
        Log.Info(Name, "LoginOnLaunch disabled.");
    }

    public override void Dispose()
    {
        Disable();

        if (Instance == this)
            Instance = null;
    }

    private void TryLoginOnLaunch()
    {
        if (!_configuration.LoginOnLaunchEnabled)
            return;

        if (ClientState.IsLoggedIn || Login.IsBusy)
            return;

        if (LoginTools.WasMultiLaunched)
        {
            Log.Info(Name, "Skipping startup login: MultiLaunch detected.");
            return;
        }

        if (_configuration.RestartingClient || LoginTools.Restart.WasRestarted)
        {
            Log.Info(Name, "Skipping startup login: pending client restart.");
            return;
        }

        if (ImGui.GetIO().KeyShift)
        {
            Log.Info(Name, "Skipping startup login: Shift held.");
            return;
        }

        var snapshot = Snapshots.Current;

        if (!snapshot.HasMinimumIdentity)
        {
            Log.Warn(Name, "Cannot login on launch: no valid snapshot.");
            return;
        }

        Log.Info(Name, $"Login on launch -> {snapshot}");

        Login.Start(snapshot.Copy(), _configuration.ServiceAccountIndex);
    }
}