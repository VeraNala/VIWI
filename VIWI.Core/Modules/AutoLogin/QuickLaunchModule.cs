using VIWI.Modules.AutoLogin.Windows;
using VIWI.Services.Login;
using static VIWI.Core.GlobalServices;

namespace VIWI.Modules.AutoLogin;

internal sealed class QuickLaunchModule : VIWIModuleBase<LoginToolsConfig>
{
    public const string ModuleName = "QuickLaunch";
    public override string Name => ModuleName;
    public LoginToolsConfig _configuration => ModuleConfig;
    private VIWIConfig Core => CoreConfig;
    internal static QuickLaunchModule? Instance { get; private set; }
    public static bool Enabled => Instance?._configuration.QuickLaunchEnabled ?? false;
    protected override LoginToolsConfig CreateConfig() => new();
    protected override LoginToolsConfig GetConfigBranch(VIWIConfig core) => core.LoginTools;
    protected override void SetConfigBranch(VIWIConfig core, LoginToolsConfig configuration)=> core.LoginTools = configuration;
    protected override bool GetEnabled(LoginToolsConfig configuration) => configuration.QuickLaunchEnabled;
    protected override void SetEnabledValue(LoginToolsConfig configuration, bool enabled)=> configuration.QuickLaunchEnabled = enabled;
    public void SaveConfig() => Core.Save();


    private LoginToolsService LoginTools => CorePlugin.LoginTools;
    private LoginService Login => LoginTools.Login;
    private LoginSnapshotService Snapshots => LoginTools.Snapshots;
    private ClientLaunchService Launch => LoginTools.Launch;
    private ClientRestartService Restart => LoginTools.Restart;

    public bool IsLoginRunning => Login.IsRunning;
    public bool IsBusy => Login.IsBusy;
    public LoginSnapshot? CurrentSnapshot => Login.CurrentSnapshot;

    private QuickLaunchOverlay? _overlay;

    public override void Initialize(VIWIConfig config)
    {
        Instance = this;

        base.Initialize(config);

        if (_configuration.QuickLaunchEnabled)
            Enable();
    }

    public override void Enable()
    {
        if (_overlay != null)
            return;

        _overlay = new QuickLaunchOverlay();

        CorePlugin.WindowSystem.AddWindow(_overlay);

        _overlay.IsOpen = true;

        PluginLog.Information("Enabled.");
    }

    public override void Disable()
    {
        if (_overlay == null)
            return;

        _overlay.IsOpen = false;

        CorePlugin.WindowSystem.RemoveWindow(_overlay);

        _overlay = null;

        PluginLog.Information("Disabled.");
    }

    public override void Dispose()
    {
        Disable();

        if (Instance == this)
            Instance = null;
    }

    public void QuickLaunchToRegion(LoginRegion region)
    {
        if (!_configuration.QuickLaunchEnabled)
            return;

        if (ClientState.IsLoggedIn || Login.IsBusy)
            return;

        if (!Snapshots.TryGetLast(region, out var snapshot) ||
            !snapshot.HasMinimumIdentity)
        {
            PluginLog.Warning($"No valid snapshot for {region}.");
            return;
        }
        _configuration.Current = snapshot.Copy();
        _configuration.CurrentRegion = region;
        SaveConfig();

        PluginLog.Information($"QuickLaunch -> {region}: {snapshot}");

        Login.Start(snapshot, _configuration.ServiceAccountIndex);
    }

    public bool LaunchNewClient(LoginRegion region)
    {
        if (!_configuration.QuickLaunchEnabled)
            return false;

        if (Restart.IsBusy || _configuration.RestartingClient)
            return false;

        if (string.IsNullOrWhiteSpace(_configuration.ClientLaunchPath))
        {
            PluginLog.Warning("Client launch path is not configured.");
            return false;
        }

        if (!Snapshots.TryGetLast(region, out var snapshot)
            || !snapshot.HasMinimumIdentity)
        {
            PluginLog.Warning($"MultiLaunch: no valid snapshot for {region}.");
            return false;
        }

        var request = Launch.CreateRequest(region, snapshot, _configuration.ServiceAccountIndex);

        if (request == null)
            return false;

        if (!Restart.TryLaunchClient(request.RequestId))
        {
            Launch.RemoveRequest(request.RequestId);
            PluginLog.Warning($"MultiLaunch failed for {region}.");
            return false;
        }

        PluginLog.Information($"MultiLaunch -> {region}: {snapshot} " + $"(Request: {request.RequestId})");
        return true;
    }

    public void StopLogin()
    {
        Login.Stop();
    }
}