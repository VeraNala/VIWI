using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Utility;
using System.IO;
using VIWI.UI.Pages;
using VIWI.UI.Pages.LoginTools;

namespace VIWI.UI.Windows
{
    public sealed class MainDashboardWindow : Window
    {
        private IDashboardPage? activePage;
        private readonly VIWIConfig _config;
        private const string DonationUrl = "https://ko-fi.com/veralynnala";
        private ISharedImmediateTexture? _sidebarImage;
        private bool ShouldShowPage(IDashboardPage page) => DashboardRegistry.ShouldShowPage(page);
        private Type? _pendingPageType;

        public MainDashboardWindow(VIWIConfig config)
            : base("VIWI - Vera's Integrated World Improvements##VIWI Dashboard",
                  ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
        {
            _config = config;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(600, 600),
                MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
            };
            var imgPath = Path.Combine(GlobalServices.PluginInterface.AssemblyLocation.DirectoryName!, "VIWI.png");
            _sidebarImage = GlobalServices.TextureProvider.GetFromFileAbsolute(imgPath);

            DashboardRegistry.Register(new OverviewDashboardPage());
            DashboardRegistry.Register(new LoginOnLaunchPage());
            DashboardRegistry.Register(new QuickLaunchPage());
            DashboardRegistry.Register(new ReconnectPage());
            DashboardRegistry.Register(new AuthRecoveryPage());
            DashboardRegistry.Register(new KitchenSinkPage());
            //DashboardRegistry.Register(new ViwiwiPage());
            DashboardRegistry.Register(new WorkshoppaPage());

            activePage = DashboardRegistry.Pages.FirstOrDefault();
        }

        public override void Draw()
        {
            ApplyPendingPageSwitch();

            var sidebarWidth = 210f * ImGuiHelpers.GlobalScale;

            using (ImRaii.Child("##viwi_sidebar", new Vector2(sidebarWidth, 0), true))
            {
                DrawSidebar();
            }

            ImGui.SameLine();

            using (ImRaii.Child("##viwi_content", Vector2.Zero, false))
            {
                if (activePage != null && !ShouldShowPage(activePage))
                    activePage = DashboardRegistry.Pages.FirstOrDefault(p => p.DisplayName == "Overview");

                activePage?.Draw();
            }
        }
        public void Dispose()
        {

        }

        private void DrawSidebar()
        {
            if (_sidebarImage != null)
            {
                if (_sidebarImage.TryGetWrap(out IDalamudTextureWrap? wrap, out Exception? ex) && wrap != null)
                {
                    float availableWidth = ImGui.GetContentRegionAvail().X;
                    float maxHeight = 100f * ImGuiHelpers.GlobalScale;

                    float aspect = (float)wrap.Width / wrap.Height;
                    float height = Math.Min(maxHeight, wrap.Height);
                    float width = height * aspect;
                    float cursorX = ImGui.GetCursorPosX();
                    float centeredX = cursorX + (availableWidth - width) * 0.5f;
                    ImGui.SetCursorPosX(centeredX);

                    ImGui.Image(wrap.Handle, new Vector2(width, height));

                    ImGuiHelpers.ScaledDummy(8f);
                    ImGui.Separator();
                    ImGuiHelpers.ScaledDummy(6f);
                }
            }

            float footerHeight = 48f * ImGuiHelpers.GlobalScale;
            float sidebarHeight = ImGui.GetContentRegionAvail().Y;

            using (ImRaii.Child("##viwi_sidebar_content", new Vector2(0, sidebarHeight - footerHeight), false))
            {
                var pages = DashboardRegistry.Pages.Where(ShouldShowPage).ToList();
                var overview = pages.FirstOrDefault(p => p.DisplayName == "Overview");
                if (overview != null)
                {
                    DrawPageEntry(overview);
                    DrawDonateButton();

                    ImGuiHelpers.ScaledDummy(6f);
                    ImGui.Separator();
                    ImGuiHelpers.ScaledDummy(6f);
                }

                var grouped = pages
                    .Where(p => !ReferenceEquals(p, overview))
                    .GroupBy(p => p.Category)
                    .OrderBy(g => g.Key);

                foreach (var group in grouped)
                {
                    ImGui.TextDisabled(group.Key);
                    ImGuiHelpers.ScaledDummy(1f);

                    foreach (var page in group.OrderBy(p => p.DisplayName))
                        DrawPageEntry(page);

                    ImGuiHelpers.ScaledDummy(6f);
                    ImGui.Separator();
                    ImGuiHelpers.ScaledDummy(6f);
                }
            }

            ImGui.Separator();
            using (ImRaii.Child("##viwi_sidebar_footer", new Vector2(0, 0), false))
            {
                DrawPasskeyField();
            }
        }
        private void DrawPageEntry(IDashboardPage page)
        {
            bool isActive = ReferenceEquals(page, activePage);

            ImGui.PushID(page.DisplayName);

            float totalWidth = ImGui.GetContentRegionAvail().X;
            bool hasToggle = page.SupportsEnableToggle;
            float toggleWidth = hasToggle ? 50f * ImGuiHelpers.GlobalScale : 0f;
            float spacing = hasToggle ? 4f * ImGuiHelpers.GlobalScale : 0f;
            float epsilon = 2f * ImGuiHelpers.GlobalScale;
            float mainButtonWidth = hasToggle ? MathF.Max(10f * ImGuiHelpers.GlobalScale, totalWidth - toggleWidth - spacing - epsilon) : totalWidth;

            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 14f * ImGuiHelpers.GlobalScale);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(14f, 7f) * ImGuiHelpers.GlobalScale);
            ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new Vector2(0.5f, 0.5f));
            using (ImRaii.PushColor(ImGuiCol.Button, isActive ? 0xFFF5652Du : 0xFFAC5F41u))
            using (ImRaii.PushColor(ImGuiCol.ButtonHovered, isActive ? 0xFFFFA26Du : 0xFFD0896Du))
            using (ImRaii.PushColor(ImGuiCol.ButtonActive, isActive ? 0xFFFFA26Du : 0xFFD0896Du))
            {
                if (ImGui.Button(page.DisplayName, new Vector2(mainButtonWidth, 0)))
                { 
                activePage = page;
                }
            }
            ImGui.PopStyleVar(3);

            if (hasToggle)
            {
                float rightEdge = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
                float toggleX = rightEdge - toggleWidth;

                ImGui.SameLine(0, spacing);
                ImGui.SetCursorPosX(toggleX);

                bool enabled = page.IsEnabled;
                string label = enabled ? "ON" : "OFF";

                uint colBase = enabled ? 0xFF27AE60u : 0xFF7F8C8Du;
                uint colHovered = enabled ? 0xFF2ECC71u : 0xFF95A5A6u;
                uint colActive = enabled ? 0xFF1E8449u : 0xFF7F8C8Du;

                ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 14f * ImGuiHelpers.GlobalScale);
                ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(14f, 7f) * ImGuiHelpers.GlobalScale);
                ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new Vector2(0.5f, 0.5f));
                using (ImRaii.PushColor(ImGuiCol.Button, colBase))
                using (ImRaii.PushColor(ImGuiCol.ButtonHovered, colHovered))
                using (ImRaii.PushColor(ImGuiCol.ButtonActive, colActive))

                if (ImGui.Button(label, new Vector2(toggleWidth, 0)))
                {
                    page.SetEnabled(!enabled);
                }
                
                ImGui.PopStyleVar(3);
            }

            ImGui.PopID();
            ImGuiHelpers.ScaledDummy(2f);
        }
        private void DrawDonateButton()
        {
            float totalWidth = ImGui.GetContentRegionAvail().X;

            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 14f * ImGuiHelpers.GlobalScale);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(14f, 7f) * ImGuiHelpers.GlobalScale);
            ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new Vector2(0.5f, 0.5f));

            using (ImRaii.PushColor(ImGuiCol.Button, 0xFFE8AFC9u))
            using (ImRaii.PushColor(ImGuiCol.ButtonHovered, 0xFFDD94B8u))
            using (ImRaii.PushColor(ImGuiCol.ButtonActive, 0xFFD07FAAu))
            {
                if (ImGui.Button("♥ Donate ♥", new Vector2(totalWidth, 0)))
                    Util.OpenLink(DonationUrl);
            }
            ImGui.PopStyleVar(3);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Support Vera and the development of VIWI ♥\nOpens Kofi in your browser.");
        }

        private string _passkeyInput = string.Empty;
        private string _passkeyStatus = string.Empty;
        private const string PasskeyHash1 = "0d2ca3afc299c9adec3c2e3bb52b229c768a52051f20f87f2ad81c1b329fda0a";
        private const string PasskeyHash2 = "65957907ff7279ae6160476cab6e59f3e810622a51a07ff34cff3440fb79ffd7";
        private Vector4 _passkeyStatusColor = Vector4.One;
        private void DrawPasskeyField()
        {
            ImGuiHelpers.ScaledDummy(4f);

            var hint = string.IsNullOrEmpty(_passkeyStatus) ? "Passkey" : _passkeyStatus;

            if (!string.IsNullOrEmpty(_passkeyStatus))
                ImGui.PushStyleColor(ImGuiCol.TextDisabled, _passkeyStatusColor);

            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
            bool submitted = ImGui.InputTextWithHint("##viwi_passkey", hint, ref _passkeyInput, 128, ImGuiInputTextFlags.EnterReturnsTrue);

            if (!string.IsNullOrEmpty(_passkeyStatus))
                ImGui.PopStyleColor();

            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Press Enter to submit.");
            if (!string.IsNullOrEmpty(_passkeyStatus) && ImGui.IsItemActive() && ImGui.IsItemEdited())
            {
                _passkeyStatus = string.Empty;
                _passkeyStatusColor = Vector4.One;
            }
            if (submitted)
            {
                var attempt = _passkeyInput;
                _passkeyInput = string.Empty;
                var result = IsPasskeyValid(attempt);
                switch (result)
                {
                    case 1:
                    {
                        _passkeyStatus = "Unlocked!";
                        _passkeyStatusColor = new Vector4(0.3f, 1f, 0.3f, 1f);
                        _config.Unlocked = true;
                        _config.Save();
                        break;
                    }
                    case 2:
                    {
                        _passkeyStatus = "♥Unlocked♥";
                        _passkeyStatusColor = new Vector4(1f, 0.3f, 0.8f, 1f);
                        _config.SillyMode = true;
                        _config.Save();
                        break;
                    }
                    case 0:
                    {
                        _passkeyStatus = "Incorrect passkey.";
                        _passkeyStatusColor = new Vector4(1f, 0.3f, 0.3f, 1f);
                        break;
                    }
                }
            }
            //For Testing
            /*if (_config.FeaturesUnlocked && ImGui.Button("Lock"))
            {
                _config.FeaturesUnlocked = false;
                _config.Save();

                _passkeyStatus = "Locked.";
                _passkeyStatusColor = new Vector4(0.7f, 0.7f, 0.7f, 1f);
            }*/

            ImGuiHelpers.ScaledDummy(4f);
        }
        public void OpenToPage<T>() where T : IDashboardPage
        {
            IsOpen = true;
            _pendingPageType = typeof(T);
        }
        private void ApplyPendingPageSwitch()
        {
            if (_pendingPageType == null)
                return;

            var page = DashboardRegistry.Pages.FirstOrDefault(p => p.GetType() == _pendingPageType);
            if (page != null && ShouldShowPage(page))
                activePage = page;

            _pendingPageType = null;
        }
        private static int IsPasskeyValid(string attempt)
        {
            var normalized = attempt.Trim().ToLowerInvariant();
            var hash = ComputeSha256(normalized);
            if (hash == PasskeyHash1) return 1;
            if (hash == PasskeyHash2) return 2;
            return 0;
        }
        private static string ComputeSha256(string input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;

            using var sha = System.Security.Cryptography.SHA256.Create();
            var bytes = System.Text.Encoding.UTF8.GetBytes(input);
            var hash = sha.ComputeHash(bytes);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}