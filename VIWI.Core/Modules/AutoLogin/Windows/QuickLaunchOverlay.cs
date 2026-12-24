using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System.IO;
using VIWI.Services.Login;
using static VIWI.Core.GlobalServices;

namespace VIWI.Modules.AutoLogin.Windows
{
    internal sealed unsafe class QuickLaunchOverlay : Window
    {
        private LoginToolsService LoginTools => CorePlugin.LoginTools;
        private LoginService Login => LoginTools.Login;
        private ClientRestartService Restart => LoginTools.Restart;
        private ISharedImmediateTexture? _viwiIcon;

        public QuickLaunchOverlay()
            : base("VIWI QuickLaunch##VIWI_QuickLaunch",
                  ImGuiWindowFlags.AlwaysAutoResize |
                  ImGuiWindowFlags.NoCollapse |
                  ImGuiWindowFlags.NoTitleBar |
                  ImGuiWindowFlags.NoFocusOnAppearing,
                  true)
        {
            RespectCloseHotkey = false;
            IsOpen = true;
            var imgPath = Path.Combine(PluginInterface.AssemblyLocation.DirectoryName!, "VIWI.png");
            _viwiIcon = TextureProvider.GetFromFileAbsolute(imgPath);
        }
        public override void PreDraw()
        {
            ImGui.SetNextWindowPos(new Vector2(30, 30), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSize(new Vector2(ComputeDesiredWindowWidth(), 0f), ImGuiCond.Appearing);
            ImGui.SetNextWindowBgAlpha(0.85f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 12f * ImGuiHelpers.GlobalScale);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1.0f);
            ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(1f, 1f, 0f, 0.8f));
        }
        public override void PostDraw()
        {
            ImGui.PopStyleColor();
            ImGui.PopStyleVar(2);
        }
        public override bool DrawConditions()
        {
            var module = QuickLaunchModule.Instance;
            var config = CoreConfig.LoginTools;
            if (module == null || config == null || !config.QuickLaunchEnabled)
                return false;

            return IsOnTitleOrLoginScreens();
        }

        public override void Draw()
        {
            var module = QuickLaunchModule.Instance;
            var config = CoreConfig.LoginTools;
            if (module == null || config == null || !config.QuickLaunchEnabled)
                return;

            bool ctrlHeld = ImGui.GetIO().KeyCtrl;

            bool canMultiLaunch =
                !string.IsNullOrWhiteSpace(config.ClientLaunchPath);

            bool multiLaunchMode = ctrlHeld && canMultiLaunch;

            bool restartBusy = Restart.IsBusy || config.RestartingClient;

            bool disableRegionButtons = restartBusy || (ctrlHeld ? !canMultiLaunch : ClientState.IsLoggedIn || Login.IsBusy);

            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(0f, 0f),
                MaximumSize = new Vector2(380f * ImGuiHelpers.GlobalScale, ImGui.GetWindowViewport().Size.Y * 0.5f)
            };

            const string title = "VIWI - QuickLaunch";

            float iconSize = 24f * ImGuiHelpers.GlobalScale;
            float spacing = ImGui.GetStyle().ItemSpacing.X;

            var textSize = ImGui.CalcTextSize(title);

            float totalWidth = textSize.X + spacing;
            if (_viwiIcon != null)
                totalWidth += iconSize;

            float avail = ImGui.GetContentRegionAvail().X;

            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, (avail - totalWidth) * 0.5f));

            if (_viwiIcon != null && _viwiIcon.TryGetWrap(out var wrap, out _))
            {
                ImGui.Image(wrap.Handle, new Vector2(iconSize, iconSize));

                if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                    CorePlugin.DashboardWindow?.Toggle();

                if (ImGui.IsItemHovered())
                {
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                    ImGui.SetTooltip("Meow");
                }

                ImGui.SameLine();
            }

            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(title);

            ImGuiHelpers.ScaledDummy(1);
            ImGui.Separator();
            ImGuiHelpers.ScaledDummy(2);

            if (Restart.IsBusy || config.RestartingClient)
            {
                ImGui.TextDisabled("Restarting client... Bye Bye!");
                return;
            }

            if (Login.IsRunning)
            {
                var snap = Login.CurrentSnapshot;

                if (snap != null && !string.IsNullOrWhiteSpace(snap.CharacterName))
                    ImGui.TextDisabled($"Logging In: {snap.CharacterName}@{snap.HomeWorldName}");
                else
                    ImGui.TextDisabled("AutoLogin is running...");

                ImGui.TextDisabled("Click button to cancel");

                ImGuiHelpers.ScaledDummy(3);

                float fullWidth = ImGui.GetContentRegionAvail().X;
                float height = ImGui.GetFrameHeight() * 1.25f;

                if (ImGui.Button("Stop AutoLogin", new Vector2(fullWidth, height)))
                {
                    Login.Stop();
                }

            }
            if (!Login.IsRunning || multiLaunchMode)
            {
                var regions = new[] { LoginRegion.NA, LoginRegion.EU, LoginRegion.OCE, LoginRegion.JP };

                config.LastByRegion ??= new();

                var entries = new List<(LoginRegion Region, LoginSnapshot Snap)>();

                foreach (var r in regions)
                {
                    if (config.LastByRegion.TryGetValue(r, out var snap) &&
                        snap != null &&
                        !string.IsNullOrWhiteSpace(snap.CharacterName))
                    {
                        entries.Add((r, snap));
                    }
                }

                if (entries.Count == 0)
                {
                    return;
                }

                float regionColumnWidth = ImGui.CalcTextSize("[OCE]  ").X;
                float buttonHeightScale = 1.2f;
                float maxTextWidth = 220f * ImGuiHelpers.GlobalScale;
                float minSharedButtonWidth = 180f * ImGuiHelpers.GlobalScale;
                float maxSharedButtonWidth = 250f * ImGuiHelpers.GlobalScale;

                float sharedButtonWidth = minSharedButtonWidth;

                foreach (var e in entries)
                {
                    var rawLabel = $"{e.Snap.CharacterName}@{e.Snap.HomeWorldName}";
                    var displayLabel = TruncateLabel(rawLabel, maxTextWidth);

                    var dim = ImGuiHelpers.GetButtonSize(displayLabel);
                    sharedButtonWidth = Math.Max(sharedButtonWidth, dim.X + 18f * ImGuiHelpers.GlobalScale);
                }

                sharedButtonWidth = Math.Min(sharedButtonWidth, maxSharedButtonWidth);
                foreach (var e in entries)
                {
                    var regionText = $"[{GetRegionShort(e.Region)}]";
                    var rawLabel = $"{e.Snap.CharacterName}@{e.Snap.HomeWorldName}";
                    var displayLabel = TruncateLabel(rawLabel, maxTextWidth);

                    ImGui.AlignTextToFramePadding();
                    ImGui.TextDisabled(regionText);

                    ImGui.SameLine(regionColumnWidth + ImGui.GetStyle().ItemSpacing.X);

                    float buttonWidth = sharedButtonWidth;
                    float buttonHeight = ImGui.GetFrameHeight() * buttonHeightScale;

                    using (ImRaii.PushId((int)e.Region))
                    using (ImRaii.Disabled(disableRegionButtons))
                    using (ImRaii.PushColor(ImGuiCol.Button, new Vector4(0.16f, 0.36f, 0.23f, 1f), multiLaunchMode)
                        .Push(ImGuiCol.ButtonHovered, new Vector4(0.22f, 0.48f, 0.30f, 1f), multiLaunchMode)
                        .Push(ImGuiCol.ButtonActive, new Vector4(0.12f, 0.28f, 0.18f, 1f), multiLaunchMode))
                    {
                        if (ImGui.Button( displayLabel, new Vector2(buttonWidth, buttonHeight)))
                        {
                            if (multiLaunchMode)
                                module.LaunchNewClient(e.Region);
                            else
                                module.QuickLaunchToRegion(e.Region);
                        }
                    }

                    if (ImGui.IsItemHovered() && displayLabel != rawLabel)
                        ImGui.SetTooltip(rawLabel);
                }
                if (canMultiLaunch)
                {
                    ImGuiHelpers.ScaledDummy(1);

                    string text = multiLaunchMode ? "Open a new client and login to char." : "Hold CTRL to launch a new client";

                    float textWidth = ImGui.CalcTextSize(text).X;
                    float availWidth = ImGui.GetContentRegionAvail().X;

                    ImGui.SetCursorPosX(ImGui.GetCursorPosX() +
                        Math.Max(0f, (availWidth - textWidth) * 0.5f));

                    if (multiLaunchMode)
                        ImGui.TextColored(new Vector4(0.45f, 0.85f, 0.55f, 1f), text);
                    else
                        ImGui.TextDisabled(text);
                }
                bool canRestart = config.AuthErrorEnabled && !string.IsNullOrWhiteSpace(config.ClientLaunchPath);

                if (canRestart)
                {
                    ImGuiHelpers.ScaledDummy(2);

                    float fullWidth = regionColumnWidth + ImGui.GetStyle().ItemSpacing.X + sharedButtonWidth;

                    float height = ImGui.GetFrameHeight() * 1.15f;

                    using (ImRaii.Disabled(!ctrlHeld || Restart.IsBusy || config.RestartingClient))
                    {
                        if (ImGui.Button("Restart Client", new Vector2(fullWidth, height)))
                        {
                            Restart.RequestClientRestart(config.CurrentRegion);
                        }
                    }

                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        ImGui.SetTooltip("Hold CTRL while clicking to restart the client.");
                }
            }
        }
        private static string GetRegionShort(LoginRegion region)
        {
            return region switch
            {
                LoginRegion.NA => "NA",
                LoginRegion.EU => "EU",
                LoginRegion.JP => "JP",
                LoginRegion.OCE => "OCE",
                _ => "?"
            };
        }

        private static string BuildLabel(LoginRegion region, LoginSnapshot snap)
        {
            var baseText = $"{region}: {snap.CharacterName}@{snap.HomeWorldName}";
            if (snap.Visiting && !string.IsNullOrWhiteSpace(snap.CurrentWorldName))
                baseText += $" (→ {snap.CurrentWorldName})";
            return baseText;
        }
        private static string TruncateLabel(string text, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            if (ImGui.CalcTextSize(text).X <= maxWidth)
                return text;

            const string ellipsis = "...";
            int len = text.Length;

            while (len > 0)
            {
                var candidate = text[..len] + ellipsis;
                if (ImGui.CalcTextSize(candidate).X <= maxWidth)
                    return candidate;
                len--;
            }

            return ellipsis;
        }

        private static string BuildCharacterLabel(LoginSnapshot snap)
        {
            return $"{snap.CharacterName}@{snap.HomeWorldName}";
        }

        public static bool IsOnTitleOrLoginScreens()
        {
            if (ClientState.IsLoggedIn) return false;
            foreach (var name in new[]
            {
                "_TitleMenu", "TitleMenu",
                "TitleDCWorldMap",
                "_CharaSelectListMenu",
                "_CharaSelectWorldServer",
                "SelectString",
            })
            {
                if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, name, out var a) &&
                    a != null &&
                    a->IsVisible &&
                    GenericHelpers.IsAddonReady(a))
                {
                    return true;
                }
            }
            return false;
        }
        private float ComputeDesiredWindowWidth()
        {
            var module = QuickLaunchModule.Instance;
            var config = CoreConfig.LoginTools;
            if (module == null || config == null)
                return 300f * ImGuiHelpers.GlobalScale;

            const float maxWindowWidth = 380f;
            const float minWindowWidth = 280f;

            float iconSize = 24f * ImGuiHelpers.GlobalScale;
            float spacing = ImGui.GetStyle().ItemSpacing.X;
            float windowPadding = ImGui.GetStyle().WindowPadding.X * 2f;

            float titleWidth = ImGui.CalcTextSize("VIWI - QuickLaunch").X + iconSize + spacing;

            float regionColumnWidth = ImGui.CalcTextSize("[OCE]  ").X;
            float maxTextWidth = 220f * ImGuiHelpers.GlobalScale;
            float minSharedButtonWidth = 180f * ImGuiHelpers.GlobalScale;
            float maxSharedButtonWidth = 250f * ImGuiHelpers.GlobalScale;

            float sharedButtonWidth = minSharedButtonWidth;

            if (config.LastByRegion != null)
            {
                foreach (var snap in config.LastByRegion.Values)
                {
                    if (snap == null || string.IsNullOrWhiteSpace(snap.CharacterName))
                        continue;

                    var rawLabel = $"{snap.CharacterName}@{snap.HomeWorldName}";
                    var displayLabel = TruncateLabel(rawLabel, maxTextWidth);
                    var dim = ImGuiHelpers.GetButtonSize(displayLabel);
                    sharedButtonWidth = Math.Max(sharedButtonWidth, dim.X + 18f * ImGuiHelpers.GlobalScale);
                }
            }

            sharedButtonWidth = Math.Min(sharedButtonWidth, maxSharedButtonWidth);

            float contentWidth = Math.Max(
                titleWidth,
                regionColumnWidth + spacing + sharedButtonWidth);

            return Math.Clamp(contentWidth + windowPadding, minWindowWidth * ImGuiHelpers.GlobalScale, maxWindowWidth * ImGuiHelpers.GlobalScale);
        }
    }
}