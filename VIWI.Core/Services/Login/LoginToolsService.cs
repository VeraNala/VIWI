using System.Xml.Linq;
using VIWI.Modules.AutoLogin;
using static VIWI.Core.GlobalServices;

namespace VIWI.Services.Login;

internal sealed class LoginToolsService : IDisposable
{
    private const string Name = "LoginToolsService";
    private readonly LoginToolsConfig _config;
    public LoginService Login { get; }
    public LoginSnapshotService Snapshots { get; }
    public ClientRestartService Restart { get; }
    public LobbyErrorService LobbyErrors { get; }
    public ClientLaunchService Launch { get; }
    public bool WasMultiLaunched { get; private set; }

    public event Action? LoggedIn;
    public event Action<int, int>? LoggedOut;

    public LoginToolsService(LoginToolsConfig config, Action save)
    {
        _config = config;

        Log.Info(Name, "Initializing.");
        Login = new LoginService();
        Snapshots = new LoginSnapshotService(_config, save);
        Restart = new ClientRestartService(_config, save, Login, Snapshots);
        LobbyErrors = new LobbyErrorService(_config);
        Launch = new ClientLaunchService();

        var launchTestId = Environment.GetEnvironmentVariable("VIWI_LAUNCH_TEST");

        Log.Info(Name, $"Launch environment test: {launchTestId ?? "Not found"}");

        ClientState.Login += OnLogin;
        ClientState.Logout += OnLogout;
        ClientState.TerritoryChanged += TerritoryChange;
        if (ClientState.IsLoggedIn)
        {
            Log.Info(Name, "Already logged in during initialization; requesting snapshot.");

            Snapshots.UpdateSnapshot();
        }

        UpdateLobbyErrorHook();
        if (!CheckLaunchRequest())
            Restart.CheckRestartFlag();
    }
    public void Dispose()
    {
        ClientState.Login -= OnLogin;
        ClientState.Logout -= OnLogout;
        ClientState.TerritoryChanged -= TerritoryChange;

        LobbyErrors.Dispose();
        Restart.Dispose();
        Login.Dispose();
    }

    private void OnLogin()
    {
        Snapshots.OnLogin();
        Log.Info(Name, "ClientState.Login fired.");
        if (Login.IsRunning)
            Login.NotifyLoggedIn();

        LoggedIn?.Invoke();
    }

    private void OnLogout(int type, int code)
    {
        Log.Info(Name, $"ClientState.Logout fired: type={type}, code={code}");
        LoggedOut?.Invoke(type, code);
    }

    private void TerritoryChange(uint obj)
    {
        Log.Info(Name, $"TerritoryChanged fired: {obj}");
        Snapshots.UpdateSnapshot();
    }
    private bool CheckLaunchRequest()
    {
        var value = Environment.GetEnvironmentVariable(
            ClientLaunchService.EnvironmentVariable);

        if (string.IsNullOrWhiteSpace(value))
            return false;

        WasMultiLaunched = true;

        var request = Launch.ConsumeRequest();

        if (request == null)
        {
            Log.Warn(Name, "Incoming MultiLaunch request was invalid or expired.");
            return true;
        }

        if (ClientState.IsLoggedIn || Login.IsBusy)
        {
            Log.Warn(Name, "Cannot process MultiLaunch request: client is busy.");
            return true;
        }

        _config.Current = request.Snapshot.Copy();
        _config.CurrentRegion = request.Region;

        Log.Info(Name, $"MultiLaunch login requested for {request.Region}: " + $"{request.Snapshot}");

        Login.Start(request.Snapshot, request.ServiceAccountIndex);
        return true;
    }

    public void UpdateLobbyErrorHook()
    {
        bool required = _config.ReconnectEnabled || _config.AuthErrorEnabled;

        if (required)
            LobbyErrors.Enable();
        else
            LobbyErrors.Disable();
    }
}