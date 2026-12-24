using Dalamud.Hooking;
using ECommons.Automation.NeoTaskManager;
using ECommons.ExcelServices;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;
using static VIWI.Core.GlobalServices;

namespace VIWI.Services.Login;

internal unsafe sealed class LoginService : IDisposable
{
    private readonly TaskManager _taskManager = new();

    private const string Name = "LoginService";

    private bool _running;
    private LoginSnapshot? _currentSnapshot;

    public bool IsRunning => _running;
    public bool IsBusy => _running || _taskManager.IsBusy;

    public LoginSnapshot? CurrentSnapshot => _currentSnapshot;

    public event Action<LoginSnapshot>? LoginStarted;
    public event Action<LoginSnapshot>? LoginCompleted;
    public event System.Action? LoginStopped;
    public event Action<int>? ServiceAccountSelected;

    public void Start(LoginSnapshot snapshot, int serviceAccountIndex)
    {
        if (_running)
        {
            PluginLog.Verbose(Name, "Login already running.");
            return;
        }

        if (!snapshot.HasMinimumIdentity)
        {
            PluginLog.Warning("Cannot start login: snapshot is incomplete.");
            return;
        }

        _taskManager.Abort();
        _currentSnapshot = snapshot.Copy();
        _running = true;

        PluginLog.Information($"Starting login: {snapshot.CharacterName}@{snapshot.HomeWorldName}");
        LoginStarted?.Invoke(snapshot);
        EnqueueLoginLoop(snapshot, serviceAccountIndex);
    }

    public void Stop()
    {
        if (!_running && !_taskManager.IsBusy)
            return;

        PluginLog.Information("Stopping login.");

        _taskManager.Abort();

        _running = false;
        _currentSnapshot = null;

        UnhookServiceAccountPopup();

        LoginStopped?.Invoke();
    }

    public void NotifyLoggedIn()
    {
        if (!_running)
            return;

        var snapshot = _currentSnapshot;

        _running = false;
        _currentSnapshot = null;

        UnhookServiceAccountPopup();

        if (snapshot != null)
            LoginCompleted?.Invoke(snapshot);
    }

    public void Dispose()
    {
        Stop();

        _taskManager.Abort();
        _taskManager.Dispose();

        UnhookServiceAccountPopup();
    }
    private void EnqueueLoginLoop(LoginSnapshot snap, int serviceAccountIndex)
    {
        var homeWorld = snap.HomeWorldName;
        var homeDc = snap.HomeDataCenterID;
        var character = snap.CharacterName;
        var currentWorld = snap.CurrentWorldName;

        _taskManager.Enqueue(SelectDataCenterMenu, "Login.SelectDataCenterMenu");
        _taskManager.Enqueue(() => SelectDataCenter(homeDc, currentWorld), "Login.SelectDataCenter");
        _taskManager.Enqueue(() => SelectServiceAccountIndex(serviceAccountIndex), "Login.SelectServiceAccount");
        _taskManager.Enqueue(() => SelectCharacter(character, homeWorld, currentWorld, homeDc), "Login.SelectCharacter");
        _taskManager.Enqueue(ConfirmLogin, "Login.Confirm");
    }
    #region Step 0 - Lobby Error Detection
    private bool IsLobbyErrorVisible()
    {
        if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "Dialogue", out var dialogue) && GenericHelpers.IsAddonReady(dialogue) && dialogue->IsVisible)
        {
            return true;
        }

        foreach (var name in new[] {"_TitleError", "TitleError", "TitleServerError", "TitleNetworkError"})
        {
            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, name, out var errorAddon) && GenericHelpers.IsAddonReady(errorAddon) && errorAddon->IsVisible)
            {
                return true;
            }
        }
        return false;
    }
    #endregion
    #region Step 1 - Title Screen
    private bool SelectDataCenterMenu()  // Title Screen -> Selecting Data Center Menu
        {
            if (IsLobbyErrorVisible()) return false;
            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "TitleDCWorldMap", out var dcMenu) && dcMenu->IsVisible)
            {
                PluginLog.Information("DC Selection Menu Visible");
                return true;
            }
            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_CharaSelectListMenu", out var charaMenu) && charaMenu->IsVisible)
            {
                PluginLog.Information("Character Selection Menu Visible");
                return true;
            }

            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_TitleMenu", out var titleMenuAddon) && GenericHelpers.IsAddonReady(titleMenuAddon))
            {
                var menu = new AddonMaster._TitleMenu((void*)titleMenuAddon);

                if (menu.IsReady && EzThrottler.Throttle("LoginService.TitleMenu", 100))
                {
                    PluginLog.Information("Title Screen => Starting Login Process");
                    menu.DataCenter();
                    return false;
                }
            }

            return false;
        }
        #endregion

        #region Step 2 - Data Center Selection Menu
        private bool SelectDataCenter(int dc, string currWorld)
        {
            if (IsLobbyErrorVisible()) return false;
            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_CharaSelectListMenu", out var charaMenu) && charaMenu->IsVisible)
            {
                PluginLog.Information("Character Selection Menu Visible");
                return true;
            }

            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "TitleDCWorldMap", out var dcMenuAddon) && GenericHelpers.IsAddonReady(dcMenuAddon))
            {
                var targetDc = dc;
                var worldSheet = DataManager.GetExcelSheet<World>();
                var visitingWorldRow = worldSheet?
                    .FirstOrDefault(row => row.Name.ExtractText()
                        .Equals(currWorld, StringComparison.Ordinal));

                if (visitingWorldRow != null)
                {
                    var visitingDc = LoginSnapshotService.TryGetWorldDC(visitingWorldRow.Value, out var vDc, out _) ? vDc : 0;

                    if (visitingDc != 0 && visitingDc != dc)
                    {
                        PluginLog.Information($"World {currWorld} is on a different DC {visitingDc}. " +
                            $"Overriding home DC {dc}.");
                        targetDc = visitingDc;
                    }
                    else
                    {
                        PluginLog.Information($"World {currWorld} is on the same DC ({visitingDc}) " +
                            $"as home DC ({dc}); using home DC.");
                    }
                }

                var m = new AddonMaster.TitleDCWorldMap((void*)dcMenuAddon);
                if (EzThrottler.Throttle("LoginService.SelectDC", 100))
                {
                    PluginLog.Information($"Selecting Data Center index {targetDc}");
                    m.Select(targetDc);
                    return false;
                }
            }

            return false;
        }
        #endregion

        #region Step 2.5 - Service Account Menu

        private Hook<AddonSelectString.PopupMenuDerive.Delegates.ReceiveEvent>? _serviceAccountHook;
        private unsafe AddonSelectString.PopupMenuDerive* _hookedPopup;
        private bool _serviceAccountPromptActive;

        private unsafe bool SelectServiceAccountIndex(int serviceAccountIndex)
        {
            if (IsLobbyErrorVisible())
                return false;

            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_CharaSelectWorldServer", out var _))
                return true;

            if (TryGetServiceAccountSelectString(out var master, out var entryCount))
            {
                if (!_serviceAccountPromptActive)
                {
                    _serviceAccountPromptActive = true;
                    PluginLog.Information($"Service account prompt detected (entries={entryCount}). Pausing LoginService.");
                // TODO: Automatically choose serviceAccountIndex.
                }

            EnsureServiceAccountHook();
                return false;
            }
            if (_serviceAccountPromptActive)
            {
                _serviceAccountPromptActive = false;
                UnhookServiceAccountPopup();
                PluginLog.Verbose(Name, "Service account prompt closed.");
            }

            return false;
        }

        private bool TryGetServiceAccountSelectString(out AddonMaster.SelectString m, out int entryCount)
        {
            m = default!;
            entryCount = 0;

            if (!ECommons.GenericHelpers.TryGetAddonMaster<AddonMaster.SelectString>(out var master))
                return false;

            if (!master.IsAddonReady)
                return false;

            var compareTo = DataManager.GetExcelSheet<Lobby>()?.GetRow(11).Text.ExtractText();
            if (string.IsNullOrEmpty(compareTo))
                return false;

            if (!string.Equals(master.Text, compareTo, StringComparison.Ordinal))
                return false;

            entryCount = master.Entries?.Count() ?? 0;
            if (entryCount <= 0)
                return false;

            m = master;
            return true;
        }

        private unsafe void EnsureServiceAccountHook()
        {
            if (_serviceAccountHook != null)
                return;

            if (!AddonHelpers.TryGetAddonByName<AddonSelectString>(GameGui, "SelectString", out var addon))
                return;

            if (!AddonState.IsAddonReady(&addon->AtkUnitBase))
                return;

            var popup = (AddonSelectString.PopupMenuDerive*)&addon->PopupMenu;

            var vtbl = *(nint**)popup;
            if (vtbl == null)
                return;

            var receiveEventPtr = vtbl[2]; // 0=Dtor, 1=ReceiveGlobalEvent, 2=ReceiveEvent
            if (receiveEventPtr == nint.Zero)
                return;

            _hookedPopup = popup;

            _serviceAccountHook = HookProvider.HookFromAddress<AddonSelectString.PopupMenuDerive.Delegates.ReceiveEvent>(receiveEventPtr, ServiceAccountReceiveEventDetour);
            _serviceAccountHook.Enable();

            PluginLog.Information("Hooked SelectString PopupMenu ReceiveEvent.");
        }

        private unsafe void ServiceAccountReceiveEventDetour(AddonSelectString.PopupMenuDerive* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
        {
            try
            {
                if (_serviceAccountPromptActive)
                {
                    if (TryGetServiceAccountSelectString(out _, out var entryCount))
                    {
                        var idx = eventParam;

                        if (idx >= 0 && idx < entryCount)
                        {
                            PluginLog.Information($"Service account selected: {idx}");

                            ServiceAccountSelected?.Invoke(idx);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Error(Name, ex, "ServiceAccountReceiveEventDetour failed.");
            }

            _serviceAccountHook!.Original(
                thisPtr,
                eventType,
                eventParam,
                atkEvent,
                atkEventData);
        }

        private void UnhookServiceAccountPopup()
        {
            _serviceAccountHook?.Disable();
            _serviceAccountHook?.Dispose();
            _serviceAccountHook = null;
            _hookedPopup = null;
        }

        #endregion

        #region Step 3 - Character Selection
        private bool? SelectCharacter(string name, string homeWorld, string currWorld, int dc)
        {
            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "SelectYesno", out _) || AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "SelectOk", out _))
                return true;

            var worldSheet = DataManager.GetExcelSheet<World>();
            var currWorldRow = worldSheet?.FirstOrDefault(row => row.Name.ExtractText().Equals(currWorld, StringComparison.Ordinal));

        int currDc = currWorldRow != null && LoginSnapshotService.TryGetWorldDC(currWorldRow.Value, out var cDc, out _) ? cDc : dc;
            bool sameDc = currDc == dc;
            string targetWorld = sameDc ? homeWorld : currWorld;

            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_CharaSelectWorldServer", out var worldServerAddon) && GenericHelpers.IsAddonReady(worldServerAddon) && worldServerAddon->IsVisible)
            {
                if (SelectWorldFromWorldServerMenu(targetWorld))
                {
                    PluginLog.Information($"Selected target world {targetWorld}.");
                    return false;
                }

                PluginLog.Warning($"Target world {targetWorld} was not found.");
                return false;
            }

            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_CharaSelectListMenu", out var charMenuAddon) &&
                GenericHelpers.IsAddonReady(charMenuAddon))
            {
                var menu = new AddonMaster._CharaSelectListMenu((void*)charMenuAddon);

                foreach (var c in menu.Characters)
                {
                    if (!string.Equals(c.Name, name, StringComparison.Ordinal))
                        continue;

                    var cHome = ExcelWorldHelper.GetName(c.HomeWorld);
                    var cCurr = ExcelWorldHelper.GetName(c.CurrentWorld);

                    bool matchesHome = string.Equals(targetWorld, cHome, StringComparison.Ordinal);
                    bool matchesCurrent = string.Equals(targetWorld, cCurr, StringComparison.Ordinal);

                    if (matchesHome || matchesCurrent)
                    {
                        if (EzThrottler.Throttle("LoginService.SelectChara", 150))
                        {
                            PluginLog.Information($"Logging in to world {cCurr} as {c.Name}@{cHome}");
                            c.Login();
                        }
                        return false;
                    }

                    if (SelectCharacterWorld(menu, c, targetWorld))
                    {
                        PluginLog.Information($"Switching {c.Name} to target world {targetWorld} before login.");
                        return false;
                    }

                    return false;
                }
            }

            return false;
        }

        private bool SelectCharacterWorld(AddonMaster._CharaSelectListMenu menu, AddonMaster._CharaSelectListMenu.Character characterEntry, string targetWorld)
        {
            if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_CharaSelectWorldServer", out var worldServerAddon) &&
                GenericHelpers.IsAddonReady(worldServerAddon) &&
                worldServerAddon->IsVisible)
            {
                return SelectWorldFromWorldServerMenu(targetWorld);
            }

            if (EzThrottler.Throttle("LoginService.OpenWorldSelect", 200))
            {
                if (!characterEntry.IsSelected)
                {
                    PluginLog.Information($"Selecting character {characterEntry.Name} before opening world selector.");
                    characterEntry.Select();
                    return true;
                }

                PluginLog.Information($"Opening world selector for {characterEntry.Name}.");
                menu.World();
                return true;
            }

            return false;
        }

        private bool SelectWorldFromWorldServerMenu(string targetWorld)
        {
            if (!AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "_CharaSelectWorldServer", out var addon) || !GenericHelpers.IsAddonReady(addon) || !addon->IsVisible)
                return false;

            var worldMenu = new AddonMaster._CharaSelectWorldServer((void*)addon);

            foreach (var world in worldMenu.Worlds)
            {
                if (!string.Equals(world.Name, targetWorld, StringComparison.Ordinal))
                    continue;

                if (EzThrottler.Throttle("LoginService.SelectWorldServer", 200))
                {
                    PluginLog.Information($"Selecting target world/server: {targetWorld}");
                    world.Select();
                }

                return true;
            }

            return false;
        }
    #endregion

    #region Step 4 - Login Confirmation Windows
    private bool? ConfirmLogin()
    {
        if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "SelectOk", out _)) return true;


        if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "SelectYesno", out var yesnoPtr) && GenericHelpers.IsAddonReady(yesnoPtr))
        {
            var m = new AddonMaster.SelectYesno((void*)yesnoPtr);

            if (IsLoginPrompt(m.Text))
            {
                if (EzThrottler.Throttle("LoginService.ConfirmLogin", 150))
                {
                    PluginLog.Debug("Confirming login...");
                    m.Yes();
                }
            }
            return false;
        }

        return false;
    }
    private bool IsLoginPrompt(string text)
    {
        ReadOnlySpan<uint> lobbyIds = [25, 95, 96, 1237];

        foreach (var id in lobbyIds)
        {
            var lobbyText = SeStringEvaluator.EvaluateFromLobby(id).ToString();

            if (!string.IsNullOrEmpty(lobbyText) &&
                text.Contains(lobbyText, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
    #endregion
}