using VIWI.Services.Login;

namespace VIWI.Modules.AutoLogin;

[Serializable]
public sealed class LoginToolsConfig
{
    public bool ReconnectEnabled { get; set; } = false;
    public bool LoginOnLaunchEnabled { get; set; } = false;
    public bool LoginOnRestartEnabled { get; set; } = false;
    public bool AuthErrorEnabled { get; set; } = false;
    public bool QuickLaunchEnabled { get; set; } = false;
    public bool PostLoginEnabled { get; set; } = false;

    public int ServiceAccountIndex { get; set; } = 0;

    public LoginSnapshot Current { get; set; } = new();

    public Dictionary<LoginRegion, LoginSnapshot> LastByRegion { get; set; } = new();

    public LoginRegion CurrentRegion { get; set; } = LoginRegion.Unknown;

    public bool RestartingClient { get; set; } = false;
    public LoginRegion PendingRestartRegion { get; set; } = LoginRegion.Unknown;

    public string ClientLaunchPath { get; set; } = string.Empty;
    public string ClientLaunchArgs { get; set; } = string.Empty;
    public DateTime LastAuthRestartUtc { get; set; } = DateTime.MinValue;

    public bool ARActiveSkipLoginCommands { get; set; } = true;
    public List<string> LoginCommands { get; set; } = [];

    public int DCsRecovered { get; set; } = 0;
    public int AuthsRecovered { get; set; } = 0;
}