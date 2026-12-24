using Dalamud.Hooking;
using ECommons.Automation.NeoTaskManager;
using ECommons.Automation.UIInput;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System.Runtime.InteropServices;
using VIWI.Services.Login;
using static VIWI.Core.GlobalServices;

namespace VIWI.Modules.AutoLogin;

internal unsafe class ReconnectModule : VIWIModuleBase<LoginToolsConfig>
{
    public const string ModuleName = "Reconnect";
    public override string Name => ModuleName;

    public LoginToolsConfig _configuration => ModuleConfig;
    private VIWIConfig Core => CoreConfig;

    internal static ReconnectModule? Instance { get; private set; }
    public static bool Enabled => Instance?._configuration.ReconnectEnabled ?? false;
    protected override LoginToolsConfig CreateConfig() => new();
    protected override LoginToolsConfig GetConfigBranch(VIWIConfig core) =>  core.LoginTools;
    protected override void SetConfigBranch(VIWIConfig core, LoginToolsConfig configuration) => core.LoginTools = configuration;
    protected override bool GetEnabled(LoginToolsConfig configuration) => configuration.ReconnectEnabled;
    protected override void SetEnabledValue(LoginToolsConfig configuration, bool enabled) => configuration.ReconnectEnabled = enabled;
    public void SaveConfig() => Core.Save();

    private readonly TaskManager _taskManager = new();
    private LoginToolsService LoginTools => CorePlugin.LoginTools;
    private LoginService _loginService => LoginTools.Login;
    private ClientRestartService Restart => LoginTools.Restart;

    private bool _reconnectRunning;
    private bool _inErrorRecovery;

    private DateTime _lastErrorEpisode = DateTime.MinValue;

    public override void Initialize(VIWIConfig config)
    {
        Instance = this;

        base.Initialize(config);

        if (_configuration.ReconnectEnabled)
            Enable();
    }

    public override void Enable()
    {
        LoginTools.UpdateLobbyErrorHook();

        Framework.Update += OnFrameworkUpdate;
        LoginTools.LoggedIn += OnLogin;
        LoginTools.LoggedOut += OnLogout;
    }

    public override void Disable()
    {
        Framework.Update -= OnFrameworkUpdate;
        LoginTools.LoggedIn -= OnLogin;
        LoginTools.LoggedOut -= OnLogout;

        _taskManager.Abort();
        if (_reconnectRunning)
            LoginTools.Login.Stop();

        _reconnectRunning = false;
        _inErrorRecovery = false;

        LoginTools.UpdateLobbyErrorHook();
    }

    public override void Dispose()
    {
        Disable();

        _taskManager.Dispose();

        if (Instance == this)
            Instance = null;

        PluginLog.Information("Disposed.");
    }

    private void OnLogout(int type, int code)
    {
        if (!_configuration.ReconnectEnabled)
            return;

        if (Restart.IsBusy || _configuration.RestartingClient)
            return;

        if (!IsReconnectError(code))
            return;

        PluginLog.Information($"Disconnect detected! Type={type}, ErrorCode={code}");

        if (_inErrorRecovery)
            return;

        _inErrorRecovery = true;
        _lastErrorEpisode = DateTime.UtcNow;

        _taskManager.Abort();
        _taskManager.Enqueue(ClearDisconnectErrors, "Reconnect.ClearDisconnectError1");
        _taskManager.Enqueue(ClearDisconnectErrors, "Reconnect.ClearDisconnectError2");
        _taskManager.Enqueue(() => 
        {
            if (IsLobbyErrorVisible())
                return false;
            StartReconnect();
            _inErrorRecovery = false;
            return true;
        }, "Reconnect.Start");
    }

    private static bool IsReconnectError(int code)
    {
        return code is 90001 or 90002 or 90006 or 90007;
    }

    private void StartReconnect()
    {
        if (Restart.IsBusy || _configuration.RestartingClient)
            return;

        var snapshot = _configuration.Current;

        if (!snapshot.HasMinimumIdentity)
        {
            PluginLog.Warning("Cannot reconnect: no valid login snapshot is available.");

            _reconnectRunning = false;
            return;
        }

        PluginLog.Information($"Starting reconnect: {snapshot.CharacterName}@{snapshot.HomeWorldName}");

        _reconnectRunning = true;

        _loginService.Start(
            snapshot.Copy(),
            _configuration.ServiceAccountIndex);
    }

    private void OnLogin()
    {
        if (!_configuration.ReconnectEnabled)
            return;

        if (!_reconnectRunning)
            return;

        PluginLog.Information("Reconnect successful.");

        _loginService.NotifyLoggedIn();

        _configuration.DCsRecovered++;
        SaveConfig();

        _reconnectRunning = false;
        _inErrorRecovery = false;
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        if (!_configuration.ReconnectEnabled)
            return;

        if (Restart.IsBusy || _configuration.RestartingClient)
        {
            _taskManager.Abort();

            _reconnectRunning = false;
            _inErrorRecovery = false;

            return;
        }

        if (!_reconnectRunning)
            return;

        var errorVisible = IsLobbyErrorVisible();

        if (errorVisible && !_inErrorRecovery)
        {
            _inErrorRecovery = true;
            _lastErrorEpisode = DateTime.UtcNow;

            PluginLog.Warning("Lobby error detected during reconnect. Clearing error and retrying.");

            _loginService.Stop();
            _taskManager.Abort();
            _taskManager.Enqueue(ClearDisconnectErrors, "Reconnect.ClearLobbyError");

            _taskManager.Enqueue(() =>
            {
                if (IsLobbyErrorVisible())
                    return false;
                StartReconnect();
                _inErrorRecovery = false;
                return true;
            }, "Reconnect.Resume");

            return;
        }

        if (!errorVisible && _inErrorRecovery)
        {
            if ((DateTime.UtcNow - _lastErrorEpisode).TotalMilliseconds > 1000)
                _inErrorRecovery = false;
        }
    }

    private bool IsLobbyErrorVisible()
    {
        if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "Dialogue", out var dialogue) && GenericHelpers.IsAddonReady(dialogue) && dialogue->IsVisible)
        {
            return true;
        }

        foreach (var name in new[]
                 {
                     "_TitleError",
                     "TitleError",
                     "TitleServerError",
                     "TitleNetworkError",
                 })
        {
            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, name, out var errorAddon) && GenericHelpers.IsAddonReady(errorAddon) && errorAddon->IsVisible)
            {
                return true;
            }
        }

        return false;
    }

    private bool ClearDisconnectErrors()
    {
        if (!AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "Dialogue", out var dialogue) || !GenericHelpers.IsAddonReady(dialogue) || !dialogue->IsVisible)
        {
            return false;
        }

        if (!EzThrottler.Throttle("Reconnect.Clear.DialogueOk", 500))
        {
            return false;
        }

        var button = dialogue->GetComponentButtonById(4);

        if (button == null)
            return false;

        button->ClickAddonButton(dialogue);

        PluginLog.Warning("Clicking Dialogue OK.");

        return true;
    }
}