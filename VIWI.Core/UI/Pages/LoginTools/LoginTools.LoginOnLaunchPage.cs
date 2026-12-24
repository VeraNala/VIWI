using Dalamud.Bindings.ImGui;
using ECommons.ImGuiMethods;
using VIWI.Modules.AutoLogin;
using VIWI.Services.Login;

namespace VIWI.UI.Pages.LoginTools
{
    public sealed class LoginOnLaunchPage : IDashboardPage
    {
        public string DisplayName => "LoginOnLaunch";
        public string Category => "Login Tools";

        public bool SupportsEnableToggle => true;
        public bool IsEnabled => LoginOnLaunchModule.Enabled;

        public void SetEnabled(bool value)
            => LoginOnLaunchModule.Instance?.SetEnabled(value);

        public void Draw()
        {
            var module = LoginOnLaunchModule.Instance;
            var config = module?._configuration;

            if (config == null)
            {
                ImGui.TextDisabled("LoginOnLaunch is not initialized yet.");
                return;
            }

            var snap = config.Current;

            // ----------------------------
            // Header
            // ----------------------------

            ImGuiHelpers.ScaledDummy(4f);

            ImGui.TextUnformatted("Login on Launch");
            ImGui.SameLine();
            ImGui.TextColored(GradientColor.Get(ImGuiHelper.RainbowColorStart, ImGuiHelper.RainbowColorEnd, 500), "Eric Andre shaking a gate."
            );

            ImGui.TextUnformatted("Enabled:");
            ImGui.SameLine();

            ImGui.TextColored(
                config.LoginOnLaunchEnabled ? new Vector4(0.3f, 1f, 0.3f, 1f) : new Vector4(1f, 0.3f, 0.3f, 1f),
                config.LoginOnLaunchEnabled ? "Yes" : "No - Click the OFF button to Enable Login on Launch!"
            );

            ImGuiHelpers.ScaledDummy(4f);
            ImGui.Separator();
            ImGuiHelpers.ScaledDummy(8f);

            // ----------------------------
            // Description
            // ----------------------------

            ImGui.TextUnformatted("Description:");
            ImGuiHelpers.ScaledDummy(4f);

            ImGui.TextWrapped(
                "Login on Launch will automatically attempt to log into " +
                "your saved character when VIWI initializes, allowing you " +
                "to skip the manual login process."
            );

            ImGuiHelpers.ScaledDummy(8f);
            ImGui.Separator();
            ImGuiHelpers.ScaledDummy(8f);

            // ----------------------------
            // Login Target
            // ----------------------------

            ImGui.TextUnformatted("Current Login Target:");
            ImGuiHelpers.ScaledDummy(4f);

            if (snap.HasMinimumIdentity)
            {
                ImGui.TextUnformatted(
                    $"Character: {snap.CharacterName} @ {snap.HomeWorldName}");

                ImGui.TextUnformatted(
                    $"Home Data Center: {snap.HomeDataCenterName}");

                if (snap.Visiting)
                {
                    ImGui.TextUnformatted(
                        $"Currently Visiting: {snap.CurrentWorldName}, " +
                        $"on {snap.CurrentDataCenterName}");
                }

                if (config.CurrentRegion != LoginRegion.Unknown)
                {
                    ImGui.TextUnformatted(
                        $"Region: {config.CurrentRegion}");
                }

                if (config.ServiceAccountIndex > 0)
                {
                    ImGui.TextUnformatted(
                        $"Service Account Index: {config.ServiceAccountIndex}");
                }
            }
            else
            {
                ImGui.TextDisabled("No valid character snapshot available.");

                ImGui.TextWrapped(
                    "Log into a character at least once to establish " +
                    "a saved login target."
                );
            }

            ImGuiHelpers.ScaledDummy(8f);
            ImGui.Separator();
            ImGuiHelpers.ScaledDummy(8f);

            // ----------------------------
            // Usage Information
            // ----------------------------

            ImGui.TextUnformatted("Usage:");
            ImGuiHelpers.ScaledDummy(4f);

            ImGui.BulletText("Automatically logs in when VIWI initializes.");
            ImGui.BulletText("Hold Shift during initialization to skip login.");
            ImGui.BulletText("Uses your current saved character snapshot.");
            ImGui.BulletText("Does not interfere with pending client restarts.");

            ImGuiHelpers.ScaledDummy(8f);

            ImGui.TextDisabled("Changes to this setting take effect on the next initialization.");
        }
    }
}