using Dalamud.Plugin.Services;
using ECommons.EzEventManager;
using System.Threading;
using VIWI.Services.Login;
using static VIWI.Core.GlobalServices;

namespace VIWI.Modules.AutoLogin;

internal sealed class AuthRecoveryModule : VIWIModuleBase<LoginToolsConfig>
{
    public const string ModuleName = "AuthRecovery";
    public override string Name => ModuleName;
    public LoginToolsConfig _configuration => ModuleConfig;
    internal static AuthRecoveryModule? Instance { get; private set; }
    public static bool Enabled => Instance?._configuration.AuthErrorEnabled ?? false;
    protected override LoginToolsConfig CreateConfig() => new();
    protected override LoginToolsConfig GetConfigBranch(VIWIConfig core) => core.LoginTools;
    protected override void SetConfigBranch(VIWIConfig core, LoginToolsConfig configuration) => core.LoginTools = configuration;
    protected override bool GetEnabled(LoginToolsConfig configuration) => configuration.AuthErrorEnabled;

    protected override void SetEnabledValue(LoginToolsConfig configuration, bool enabled) => configuration.AuthErrorEnabled = enabled;
    public void SaveConfig() => CoreConfig.Save();

    private LoginToolsService LoginTools => CorePlugin.LoginTools;
    private LoginService Login => LoginTools.Login;
    private ClientRestartService Restart => LoginTools.Restart;
    private LobbyErrorService LobbyErrors => LoginTools.LobbyErrors;
    public DateTime LastAuthRestartUtc { get; set; } = DateTime.MinValue;
    internal static readonly TimeSpan AuthRestartCooldown = TimeSpan.FromMinutes(1);
    private int _pendingAuthRecovery;

    private bool _active;

    public override void Initialize(VIWIConfig config)
    {
        Instance = this;

        base.Initialize(config);

        if (_configuration.AuthErrorEnabled)
            Enable();
    }

    public override void Enable()
    {
        if (_active)
            return;

        _active = true;
        LobbyErrors.ErrorDetected += OnLobbyError;
        Framework.Update += OnFrameworkUpdate;
        LoginTools.UpdateLobbyErrorHook();
        PluginLog.Information("AuthRecovery enabled.");
    }

    public override void Disable()
    {
        if (!_active)
            return;

        _active = false;
        LobbyErrors.ErrorDetected -= OnLobbyError;
        Framework.Update -= OnFrameworkUpdate;

        Interlocked.Exchange(ref _pendingAuthRecovery, 0);
        LoginTools.UpdateLobbyErrorHook();
        PluginLog.Information("AuthRecovery disabled.");
    }
    private void OnLobbyError(ushort errorCode)
    {
        if (!_configuration.AuthErrorEnabled)
            return;

        if (errorCode != LobbyErrorService.AuthErrorCode)
            return;

        if (Interlocked.Exchange(ref _pendingAuthRecovery, 1) == 0)
        {
            PluginLog.Warning($"Authentication error detected: 0x{errorCode:X4}");
        }
    }
    private void OnFrameworkUpdate(IFramework framework)
    {
        if (!_configuration.AuthErrorEnabled)
            return;

        if (Interlocked.Exchange(ref _pendingAuthRecovery, 0) == 0)
            return;

        if (Restart.IsBusy || _configuration.RestartingClient)
            return;

        if (string.IsNullOrWhiteSpace(_configuration.ClientLaunchPath))
        {
            PluginLog.Warning("Cannot recover authentication: no launch path configured.");
            return;
        }

        var now = DateTime.UtcNow;
        var elapsed = now - _configuration.LastAuthRestartUtc;

        if (elapsed < AuthRestartCooldown)
        {
            var remaining = AuthRestartCooldown - elapsed;

            PluginLog.Warning($"Authentication recovery blocked by cooldown. " +
                $"Remaining: {remaining.TotalSeconds:F0}s.");

            return;
        }

        var region = _configuration.CurrentRegion;

        PluginLog.Information($"Attempting authentication recovery. Region: {region}");

        var previousRestart = _configuration.LastAuthRestartUtc;

        _configuration.LastAuthRestartUtc = now;
        SaveConfig();

        if (!Restart.RequestClientRestart(region))
        {
            _configuration.LastAuthRestartUtc = previousRestart;
            SaveConfig();

            PluginLog.Warning("Authentication recovery request failed.");
            return;
        }

        PluginLog.Information("Authentication recovery restart initiated.");
    }

    public override void Dispose()
    {
        Disable();

        if (Instance == this)
            Instance = null;
    }
}