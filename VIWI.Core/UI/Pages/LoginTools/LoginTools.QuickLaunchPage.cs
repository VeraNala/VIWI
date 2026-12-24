
using Dalamud.Bindings.ImGui;
using ECommons.ImGuiMethods;
using VIWI.Modules.AutoLogin;
using VIWI.Services.Login;

namespace VIWI.UI.Pages.LoginTools
{
    public sealed class QuickLaunchPage : IDashboardPage
    {
        public string DisplayName => "QuickLaunch";
        public string Category => "Login Tools";
        public bool SupportsEnableToggle => true;

        public bool IsEnabled => QuickLaunchModule.Enabled;

        public void SetEnabled(bool value)
            => QuickLaunchModule.Instance?.SetEnabled(value);

        public void Draw()
        {
            var module = QuickLaunchModule.Instance;
            var config = module?._configuration;

            if (config == null)
            {
                ImGui.TextDisabled("QuickLaunch is not initialized yet.");
                return;
            }

            // ----------------------------
            // Header
            // ----------------------------
            ImGuiHelpers.ScaledDummy(4f);
            ImGui.TextUnformatted("QuickLaunch");
            ImGui.SameLine();

            ImGui.TextColored(
                GradientColor.Get(
                    ImGuiHelper.RainbowColorStart,
                    ImGuiHelper.RainbowColorEnd,
                    500),
                "Adventure awaits!"
            );

            ImGui.TextUnformatted("Enabled:");
            ImGui.SameLine();

            ImGui.TextColored(
                config.QuickLaunchEnabled ? new Vector4(0.3f, 1f, 0.3f, 1f) : new Vector4(1f, 0.3f, 0.3f, 1f),
                config.QuickLaunchEnabled ? "Yes" : "No - Click the OFF button to Enable QuickLaunch!!"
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
                "QuickLaunch provides a convenient menu on the title screen " +
                "that allows you to quickly log into your most recently " +
                "played character from each region.\n\n" +
                "Character information is automatically updated when logging " +
                "in and changing territories.\n\n" +
                "Simply select a character from the QuickLaunch menu " +
                "and VIWI will handle the login process for you."
            );

            ImGuiHelpers.ScaledDummy(8f);
            ImGui.Separator();
            ImGuiHelpers.ScaledDummy(8f);

            // ----------------------------
            // Regional Snapshots
            // ----------------------------
            ImGui.TextUnformatted("Most Recent Character Per Region:");
            ImGuiHelpers.ScaledDummy(4f);

            DrawRegionRow(config, LoginRegion.NA);
            DrawRegionRow(config, LoginRegion.EU);
            DrawRegionRow(config, LoginRegion.OCE);
            DrawRegionRow(config, LoginRegion.JP);

            ImGuiHelpers.ScaledDummy(8f);
            ImGui.Separator();
            ImGuiHelpers.ScaledDummy(8f);

            // ----------------------------
            // Additional Information
            // ----------------------------
            ImGui.TextUnformatted("Usage:");
            ImGuiHelpers.ScaledDummy(4f);

            ImGui.BulletText("Log into a character to register it for its region.");
            ImGui.BulletText("Return to the title screen to access QuickLaunch.");
            ImGui.BulletText("Select a character to begin logging in.");
            ImGui.BulletText("Click Stop AutoLogin to cancel an active login.");

            ImGuiHelpers.ScaledDummy(4f);

            ImGui.TextDisabled("QuickLaunch operates independently of Reconnect.");
        }

        private static void DrawRegionRow(LoginToolsConfig config, LoginRegion region)
        {
            if (config.LastByRegion == null || !config.LastByRegion.TryGetValue(region, out var snap) || snap == null || !snap.HasMinimumIdentity)
            {
                ImGui.TextDisabled($"{region}: (No saved character)");
                return;
            }

            var visiting = snap.Visiting ? $" (visiting {snap.CurrentWorldName})" : string.Empty;

            ImGui.TextColored(new Vector4(0.3f, 1f, 0.3f, 1f),$"{region}:");

            ImGui.SameLine();

            ImGui.TextUnformatted($"{snap.CharacterName} @ {snap.HomeWorldName}{visiting}"
            );
        }
    }
}
