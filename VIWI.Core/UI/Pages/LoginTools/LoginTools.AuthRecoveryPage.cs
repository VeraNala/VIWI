using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;
using ECommons.ImGuiMethods;
using System.IO;
using System.Numerics;
using VIWI.Modules.AutoLogin;
using VIWI.Services.Login;
using static VIWI.Core.GlobalServices;

namespace VIWI.UI.Pages;

public sealed class AuthRecoveryPage : IDashboardPage
{
    public string DisplayName => "Auth Recovery";
    public string Category => "Login Tools";

    public bool SupportsEnableToggle => true;
    public bool IsEnabled => AuthRecoveryModule.Enabled;
    public void SetEnabled(bool value) => AuthRecoveryModule.Instance?.SetEnabled(value);
    private ClientRestartService Restart => CorePlugin.LoginTools.Restart;
    private string _launchPathBuf = string.Empty;
    private string _launchArgsBuf = string.Empty;
    private bool _buffersInitialized;

    private static readonly Vector4 Green = new(0.3f, 1f, 0.3f, 1f);
    private static readonly Vector4 Red = new(1f, 0.3f, 0.3f, 1f);
    private static readonly Vector4 Yellow = new(1f, 0.85f, 0.25f, 1f);

    public void Draw()
    {
        var module = AuthRecoveryModule.Instance;
        var config = module?._configuration;

        if (config == null)
        {
            ImGui.TextDisabled("AuthRecovery is not initialized yet.");
            return;
        }

        if (!_buffersInitialized)
        {
            _launchPathBuf = config.ClientLaunchPath ?? string.Empty;
            _launchArgsBuf = config.ClientLaunchArgs ?? string.Empty;
            _buffersInitialized = true;
        }

        // ----------------------------
        // Header
        // ----------------------------

        ImGuiHelpers.ScaledDummy(4f);

        ImGui.TextUnformatted("Auth Recovery");
        ImGui.SameLine();

        ImGui.TextColored(GradientColor.Get(ImGuiHelper.RainbowColorStart, ImGuiHelper.RainbowColorEnd, 500), "A Fresh Start!");

        ImGui.TextUnformatted("Enabled:");
        ImGui.SameLine();

        ImGui.TextColored(
            config.AuthErrorEnabled ? Green : Red,
            config.AuthErrorEnabled ? "Yes" : "No - Click the OFF button to Enable Auth Recovery!"
        );

        ImGuiHelpers.ScaledDummy(8f);
        ImGui.Separator();
        ImGuiHelpers.ScaledDummy(8f);

        // ----------------------------
        // Description
        // ----------------------------
        // ----------------------------
        // Description
        // ----------------------------

        ImGui.TextUnformatted("Description:");
        ImGuiHelpers.ScaledDummy(4f);


        ImGui.TextWrapped(
            "Auth Recovery detects authentication errors and attempts " +
            "to recover by launching a replacement client and closing " +
            "the existing one."
        );

        ImGuiHelpers.ScaledDummy(8f);
        ImGui.Separator();
        ImGuiHelpers.ScaledDummy(8f);

        // ----------------------------
        // Client Launch Settings
        // ----------------------------

        ImGui.TextUnformatted("Client Launch Settings");
        ImGuiHelpers.ScaledDummy(4f);

        ImGui.Text("Launch Path:");
        ImGui.SetNextItemWidth(-1);

        bool pathSubmitted = ImGui.InputTextWithHint("##client_launch_path", @"C:\Program Files (x86)\XIVLauncher\XIVLauncher.exe", ref _launchPathBuf, 512, ImGuiInputTextFlags.EnterReturnsTrue
        );

        if (ImGui.IsItemDeactivatedAfterEdit() || pathSubmitted)
        {
            config.ClientLaunchPath = _launchPathBuf.Trim();
            module?.SaveConfig();
        }

        ImGui.Text("Launch Arguments:");
        ImGui.SetNextItemWidth(-1);

        bool argsSubmitted = ImGui.InputTextWithHint("##client_launch_args", "--account=...", ref _launchArgsBuf, 1024, ImGuiInputTextFlags.EnterReturnsTrue);

        if (ImGui.IsItemDeactivatedAfterEdit() || argsSubmitted)
        {
            config.ClientLaunchArgs = _launchArgsBuf;
            module?.SaveConfig();
        }

        ImGuiHelpers.ScaledDummy(4f);

        var (valid, status, color) =
            ValidateLaunchSettings(_launchPathBuf);

        ImGui.TextUnformatted("Launch Status:");
        ImGui.SameLine();
        ImGui.TextColored(color, status);

        ImGui.TextUnformatted("Recovery Status:");
        ImGui.SameLine();
        DrawRecoveryStatus(config, string.Equals(_launchPathBuf.Trim(), config.ClientLaunchPath, StringComparison.Ordinal) ? valid : ValidateLaunchSettings(config.ClientLaunchPath).Valid);

        ImGuiHelpers.ScaledDummy(4f);

        bool ctrlHeld = ImGui.GetIO().KeyCtrl;

        bool canRestart =
            valid &&
            !Restart.IsBusy &&
            !config.RestartingClient;

        using (ImRaii.Disabled(!canRestart || !ctrlHeld))
        {
            if (ImGui.Button("Restart Client"))
            {
                config.ClientLaunchPath = _launchPathBuf.Trim();
                config.ClientLaunchArgs = _launchArgsBuf;

                module?.SaveConfig();

                Restart.RequestClientRestart(config.CurrentRegion);
            }

        }

        ImGui.SameLine();

        ImGui.TextDisabled("Hold CTRL to test");
        ImGui.SameLine();
        ImGuiComponents.HelpMarker("Launches a replacement client and shuts down this one. " +
            "Works even when Auth Recovery is disabled.");

        ImGuiHelpers.ScaledDummy(4f);

        ImGui.TextDisabled("Manual command: /viwirestart [NA|EU|OCE|JP]");

        ImGuiHelpers.ScaledDummy(8f);
        ImGui.Separator();
        ImGuiHelpers.ScaledDummy(8f);

        // ----------------------------
        // Restart Behaviour
        // ----------------------------

        ImGui.TextUnformatted("Restart Behaviour");
        ImGuiHelpers.ScaledDummy(4f);

        bool loginOnRestart = config.LoginOnRestartEnabled;

        if (ImGui.Checkbox("Login on Restart", ref loginOnRestart))
        {
            config.LoginOnRestartEnabled = loginOnRestart;
            module?.SaveConfig();
        }

        ImGui.SameLine();

        ImGuiComponents.HelpMarker(
            "Automatically log into your saved character following " +
            "a VIWI-managed client restart.\n\n" +
            "Applies to both automatic and manual restarts."
        );

        ImGuiHelpers.ScaledDummy(4f);

        ImGui.TextUnformatted(
            $"Current Region: {config.CurrentRegion}");

        if (config.Current.HasMinimumIdentity)
        {
            ImGui.TextUnformatted(
                $"Saved Character: {config.Current.CharacterName} " +
                $"@ {config.Current.HomeWorldName}");
        }
        else
        {
            ImGui.TextDisabled("No valid character snapshot available.");
        }

        ImGuiHelpers.ScaledDummy(8f);
        ImGui.Separator();
        ImGuiHelpers.ScaledDummy(8f);

        // ----------------------------
        // Setup Notes
        // ----------------------------

        ImGui.TextUnformatted("Setup Notes");
        ImGuiHelpers.ScaledDummy(4f);

        ImGui.BulletText("Enable automatic login in your launcher.");
        ImGui.BulletText("Ensure any required OTP authentication is handled.");
        ImGui.BulletText("Test your launch settings before enabling recovery.");
        ImGui.BulletText($"Automatic recovery cooldown: {AuthRecoveryModule.AuthRestartCooldown.TotalMinutes:g} minute(s).");

        ImGuiHelpers.ScaledDummy(4f);

        ImGui.TextWrapped(
            "This feature is experimental. Incorrect launch settings " +
            "may prevent the replacement client from opening correctly."
        );
    }

    private void DrawRecoveryStatus(LoginToolsConfig config, bool valid)
    {
        if (Restart.IsBusy || config.RestartingClient)
        {
            ImGui.TextColored(Yellow, "Client restart in progress...");
            return;
        }

        if (!config.AuthErrorEnabled)
        {
            ImGui.TextDisabled("Disabled");
            return;
        }

        if (!CorePlugin.LoginTools.LobbyErrors.IsEnabled)
        {
            ImGui.TextColored(Red, "Lobby error hook inactive");
            return;
        }

        if (!valid)
        {
            ImGui.TextColored(Red, "Invalid launch settings");
            return;
        }

        var elapsed = DateTime.UtcNow - config.LastAuthRestartUtc;
        var cooldown = AuthRecoveryModule.AuthRestartCooldown;
        var remaining = cooldown - elapsed;

        if (remaining > TimeSpan.Zero)
        {
            ImGui.TextColored(Yellow, $"Cooldown: {remaining:mm\\:ss} remaining");
        }
        else
        {
            ImGui.TextColored(Green, "Ready");
        }
    }

    private static (bool Valid, string Status, Vector4 Color)
        ValidateLaunchSettings(string? launchPath)
    {
        var path = launchPath?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(path))
            return (false, "Missing launch path.", Red);

        if (path.Contains("://", StringComparison.OrdinalIgnoreCase))
            return (true, "URI launch target - validation limited.", Yellow);

        if (!File.Exists(path))
            return (false, "Launch path does not exist.", Red);

        return (true, "Launch target exists.", Green);
    }
}