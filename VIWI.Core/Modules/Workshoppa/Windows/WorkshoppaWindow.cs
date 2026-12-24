using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Client.Game;
using System.Text;
using System.Text.RegularExpressions;
using VIWI.Modules.Workshoppa.GameData;
using VIWI.UI.Pages;
using static VIWI.Modules.Workshoppa.WorkshoppaConfig;

namespace VIWI.Modules.Workshoppa.Windows;

internal sealed class WorkshoppaWindow : Window
{
    private static readonly Regex CountAndName = new(@"^(\d{1,5})x?\s+(.*)$", RegexOptions.Compiled);

    private readonly WorkshoppaModule _module;
    private readonly IClientState _clientState;
    private readonly WorkshoppaConfig _config;
    private readonly WorkshopCache _workshopCache;
    private readonly IconCache _iconCache;
    private readonly IObjectTable _objectTable;
    private readonly IChatGui _chatGui;
    private readonly RecipeTree _recipeTree;
    private readonly IPluginLog _pluginLog;

    private string _searchString = string.Empty;
    private bool _checkInventory;
    private string _newPresetName = string.Empty;

    public WorkshoppaWindow(
        WorkshoppaModule module,
        IClientState clientState,
        WorkshoppaConfig config,
        WorkshopCache workshopCache,
        IconCache iconCache,
        IObjectTable objectTable,
        IChatGui chatGui,
        RecipeTree recipeTree,
        IPluginLog pluginLog)
            : base("Workshoppa###VIWI_WorkshoppaWindow")
    {
        _module = module;
        _clientState = clientState;
        _config = config;
        _workshopCache = workshopCache;
        _iconCache = iconCache;
        _objectTable = objectTable;
        _chatGui = chatGui;
        _recipeTree = recipeTree;
        _pluginLog = pluginLog;

        Position = new Vector2(100, 100);
        PositionCondition = ImGuiCond.FirstUseEver;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(350, 50),
            MaximumSize = new Vector2(500, 9999),
        };

        Flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.MenuBar;

        RespectCloseHotkey = true;
        AllowClickthrough = false;
    }

    public EOpenReason OpenReason { get; set; } = EOpenReason.None;
    public bool NearFabricationStation { get; set; }
    public ButtonState State { get; set; } = ButtonState.None;

    private bool IsDiscipleOfHandOrLand =>
        _objectTable.LocalPlayer != null && _objectTable.LocalPlayer.ClassJob.RowId is >= 8 and <= 18;

    public override void Draw()
    {
        if (ImGui.BeginMenuBar())
        {
            ImGui.BeginDisabled(_module.CurrentStage != Stage.Stopped);
            DrawPresetsMenu();
            DrawClipboardMenu();
            ImGui.EndDisabled();
            ImGui.EndMenuBar();
        }

        var currentItem = _config.CurrentlyCraftedItem;
        if (currentItem != null)
        {
            var currentCraft = _workshopCache.Crafts.Single(x => x.WorkshopItemId == currentItem.WorkshopItemId);
            ImGui.Text("Currently Crafting:");

            IDalamudTextureWrap? icon = _iconCache.GetIcon(currentCraft.IconId);
            if (icon != null)
            {
                ImGui.Image(icon.Handle, new Vector2(ImGui.GetFrameHeight()));
                ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + (ImGui.GetFrameHeight() - ImGui.GetTextLineHeight()) / 2);
            }

            ImGui.TextUnformatted($"{currentCraft.Name}");
            ImGui.Spacing();

            if (_module.CurrentStage == Stage.Stopped)
            {
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Search, "Check Inventory"))
                    _checkInventory = !_checkInventory;

                ImGui.SameLine();
                ImGui.BeginDisabled(!NearFabricationStation || !IsDiscipleOfHandOrLand);

                if (currentItem.StartedCrafting)
                {
                    if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Play, "Resume"))
                    {
                        State = ButtonState.Resume;
                        _checkInventory = false;
                    }
                }
                else
                {
                    if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Play, "Start Crafting"))
                    {
                        State = ButtonState.Start;
                        _checkInventory = false;
                    }
                }

                ImGui.EndDisabled();
                ImGui.SameLine();

                bool keysHeld = ImGui.GetIO().KeyCtrl && ImGui.GetIO().KeyShift;
                ImGui.BeginDisabled(!keysHeld);
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Times, "Cancel"))
                {
                    State = ButtonState.Pause;
                    _config.CurrentlyCraftedItem = null;
                    _config.Mode = TurnInMode.Normal;
                    Save();
                }
                ImGui.EndDisabled();

                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled) && !keysHeld)
                    ImGui.SetTooltip("Hold CTRL+SHIFT to remove this as craft. You have to manually use the fabrication station to cancel or finish the workshop project before you can continue using the queue.");

                ShowErrorConditions();
            }
            else
            {
                ImGui.BeginDisabled(_module.CurrentStage == Stage.RequestStop);
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Pause, "Pause"))
                    State = ButtonState.Pause;
                ImGui.EndDisabled();
            }
        }
        else
        {
            ImGui.Text("Currently Crafting: ---");

            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Search, "Check Inventory"))
                _checkInventory = !_checkInventory;

            ImGui.SameLine();

            bool grindstoneEnabled = _module._configuration.Mode == WorkshoppaConfig.TurnInMode.Leveling;

            bool canStartCrafting =
                NearFabricationStation
                && _config.ItemQueue.Sum(x => x.Quantity) > 0
                && _module.CurrentStage == Stage.Stopped
                && IsDiscipleOfHandOrLand;

            bool canLevel =
                NearFabricationStation
                && _module.CurrentStage == Stage.Stopped
                && IsDiscipleOfHandOrLand
                && _module.AnyLevelingTargetsEnabled();

            ImGui.BeginDisabled(grindstoneEnabled ? !canLevel : !canStartCrafting);

            if (!grindstoneEnabled)
            {
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Play, "Start Crafting"))
                {
                    State = ButtonState.Start;
                    _checkInventory = false;
                }
            }
            else
            {
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.LevelUpAlt, "Level Up Classes"))
                {
                    StartLevelingConditions();
                    _checkInventory = false;
                }
            }

            ImGui.EndDisabled();

            if (ImGui.Checkbox("Enable Grindstone", ref grindstoneEnabled))
            {
                _module._configuration.Mode = grindstoneEnabled ? WorkshoppaConfig.TurnInMode.Leveling : WorkshoppaConfig.TurnInMode.Normal;

                _module.SaveConfig();
            }

            ImGui.SameLine();

            ImGuiComponents.HelpMarker(
                "SEE VIWI CONFIG - WORKSHOPPA - GRINDSTONE\n" +
                "**Note that clicking Level Up Classes will clear your QUEUE!!**\n\n" +
                "This is an experimental leveling feature that will repeatedly start and\n" +
                "discontinue projects while turning in materials to level various classes.\n\n" +
                "This only requires you to meet a minimum level to start,\n" +
                "and is a bit costly in later levels, but takes minimal time and effort on your part.\n\n" +
                "Note that after level 90, Workshop projects no longer grant EXP.");

            ImGui.SameLine();

            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Cog, "QuickConfig"))
            {
                GlobalServices.DashboardWindow.OpenToPage<WorkshoppaPage>();
            }
            ShowErrorConditions();

        }
        if (_checkInventory)
        {
            ImGui.Separator();
            CheckMaterial();
        }

        ImGui.Separator();
        if (_module._configuration.Mode == WorkshoppaConfig.TurnInMode.Leveling)
        {
            DrawLevelingTimeEstimate();
        }
        else
        {
            ImGui.Text("Queue:");
            ImGui.BeginDisabled(_module.CurrentStage != Stage.Stopped);

            WorkshoppaConfig.QueuedItem? itemToRemove = null;
            for (int i = 0; i < _config.ItemQueue.Count; ++i)
            {
                using var _ = ImRaii.PushId($"ItemQueue{i}");
                var item = _config.ItemQueue[i];
                var craft = _workshopCache.Crafts.Single(x => x.WorkshopItemId == item.WorkshopItemId);

                var icon = _iconCache.GetIcon(craft.IconId);
                if (icon != null)
                {
                    ImGui.Image(icon.Handle, new Vector2(ImGui.GetFrameHeight()));
                    ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
                }

                ImGui.SetNextItemWidth(Math.Max(100 * ImGui.GetIO().FontGlobalScale,
                    4 * (ImGui.GetFrameHeight() + ImGui.GetStyle().FramePadding.X)));

                int quantity = item.Quantity;
                if (ImGui.InputInt(craft.Name, ref quantity))
                {
                    item.Quantity = Math.Max(0, quantity);
                    Save();
                }

                ImGui.OpenPopupOnItemClick($"###Context{i}");
                using var popup = ImRaii.ContextPopup($"###Context{i}");
                if (popup)
                {
                    if (ImGui.MenuItem($"Remove {craft.Name}"))
                        itemToRemove = item;
                }
            }

            if (itemToRemove != null)
            {
                _config.ItemQueue.Remove(itemToRemove);
                Save();
            }

            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
            if (ImGui.BeginCombo("##CraftSelection", "Add Craft...", ImGuiComboFlags.HeightLarge))
            {
                ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
                ImGui.InputTextWithHint("", "Filter...", ref _searchString, 256);

                foreach (var craft in _workshopCache.Crafts
                             .Where(x => x.Name.Contains(_searchString, StringComparison.OrdinalIgnoreCase))
                             .OrderBy(x => x.WorkshopItemId))
                {
                    IDalamudTextureWrap? icon = _iconCache.GetIcon(craft.IconId);
                    Vector2 pos = ImGui.GetCursorPos();
                    Vector2 iconSize = new(ImGui.GetTextLineHeight() + ImGui.GetStyle().ItemSpacing.Y);

                    if (icon != null)
                        ImGui.SetCursorPos(pos + new Vector2(iconSize.X + ImGui.GetStyle().FramePadding.X, ImGui.GetStyle().ItemSpacing.Y / 2));

                    if (ImGui.Selectable($"{craft.Name}##SelectCraft{craft.WorkshopItemId}", false, ImGuiSelectableFlags.SpanAllColumns))
                    {
                        _config.ItemQueue.Add(new WorkshoppaConfig.QueuedItem
                        {
                            WorkshopItemId = craft.WorkshopItemId,
                            Quantity = 1,
                        });
                        Save();
                    }

                    if (icon != null)
                    {
                        ImGui.SameLine(0, 0);
                        ImGui.SetCursorPos(pos);
                        ImGui.Image(icon.Handle, iconSize);
                    }
                }

                ImGui.EndCombo();
            }

            ImGui.EndDisabled();
        }
        ImGui.Separator();
        ImGui.Text($"Debug (Stage): {_module.CurrentStage}");
    }

    private void Save()
    {
        WorkshoppaModule.Instance?.SaveConfig();
    }

    public void Toggle(EOpenReason reason)
    {
        if (!IsOpen)
        {
            IsOpen = true;
            OpenReason = reason;
        }
        else
        {
            IsOpen = false;
        }
    }

    public override void OnClose()
    {
        OpenReason = EOpenReason.None;
    }

    private void DrawPresetsMenu()
    {
        if (!ImGui.BeginMenu("Presets")) return;

        if (_config.Presets.Count == 0)
        {
            ImGui.BeginDisabled();
            ImGui.MenuItem("Import Queue from Preset");
            ImGui.EndDisabled();
        }
        else if (ImGui.BeginMenu("Import Queue from Preset"))
        {
            foreach (var preset in _config.Presets)
            {
                ImGui.PushID($"Preset{preset.Id}");
                if (ImGui.MenuItem(preset.Name))
                {
                    foreach (var item in preset.ItemQueue)
                    {
                        var queuedItem = _config.ItemQueue.FirstOrDefault(x => x.WorkshopItemId == item.WorkshopItemId);
                        if (queuedItem != null)
                            queuedItem.Quantity += item.Quantity;
                        else
                            _config.ItemQueue.Add(new WorkshoppaConfig.QueuedItem { WorkshopItemId = item.WorkshopItemId, Quantity = item.Quantity });
                    }

                    Save();
                    _chatGui.Print($"Imported {preset.ItemQueue.Count} items from preset.");
                }
                ImGui.PopID();
            }
            ImGui.EndMenu();
        }

        if (_config.ItemQueue.Count == 0)
        {
            ImGui.BeginDisabled();
            ImGui.MenuItem("Export Queue to Preset");
            ImGui.EndDisabled();
        }
        else if (ImGui.BeginMenu("Export Queue to Preset"))
        {
            ImGui.InputTextWithHint("", "Preset Name...", ref _newPresetName, 64);

            ImGui.BeginDisabled(_config.Presets.Any(x => x.Name.Equals(_newPresetName, StringComparison.OrdinalIgnoreCase)));
            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Save, "Save"))
            {
                _config.Presets.Add(new WorkshoppaConfig.Preset
                {
                    Id = Guid.NewGuid(),
                    Name = _newPresetName,
                    ItemQueue = _config.ItemQueue.Select(x => new WorkshoppaConfig.QueuedItem
                    {
                        WorkshopItemId = x.WorkshopItemId,
                        Quantity = x.Quantity
                    }).ToList()
                });

                Save();
                _chatGui.Print($"Saved queue as preset '{_newPresetName}'.");
                _newPresetName = string.Empty;
            }
            ImGui.EndDisabled();

            ImGui.EndMenu();
        }

        if (_config.Presets.Count == 0)
        {
            ImGui.BeginDisabled();
            ImGui.MenuItem("Delete Preset");
            ImGui.EndDisabled();
        }
        else if (ImGui.BeginMenu("Delete Preset"))
        {
            Guid? presetToRemove = null;
            foreach (var preset in _config.Presets)
            {
                ImGui.PushID($"Preset{preset.Id}");
                if (ImGui.MenuItem(preset.Name))
                    presetToRemove = preset.Id;
                ImGui.PopID();
            }

            if (presetToRemove != null)
            {
                var preset = _config.Presets.First(x => x.Id == presetToRemove);
                _config.Presets.Remove(preset);
                Save();
                _chatGui.Print($"Deleted preset '{preset.Name}'.");
            }

            ImGui.EndMenu();
        }

        ImGui.EndMenu();
    }

    private void DrawClipboardMenu()
    {
        if (!ImGui.BeginMenu("Clipboard")) return;

        List<WorkshoppaConfig.QueuedItem> fromClipboardItems = new();
        try
        {
            string? clipboardText = GetClipboardText();
            if (!string.IsNullOrWhiteSpace(clipboardText))
            {
                foreach (var clipboardLine in clipboardText.ReplaceLineEndings().Split(Environment.NewLine))
                {
                    var match = CountAndName.Match(clipboardLine);
                    if (!match.Success) continue;

                    var craft = _workshopCache.Crafts.FirstOrDefault(x =>
                        x.Name.Equals(match.Groups[2].Value, StringComparison.OrdinalIgnoreCase));

                    if (craft != null && int.TryParse(match.Groups[1].Value, out int quantity))
                        fromClipboardItems.Add(new WorkshoppaConfig.QueuedItem { WorkshopItemId = craft.WorkshopItemId, Quantity = quantity });
                }
            }
        }
        catch
        {
            // ignore
        }

        ImGui.BeginDisabled(fromClipboardItems.Count == 0);
        if (ImGui.MenuItem("Import Queue from Clipboard"))
        {
            foreach (var item in fromClipboardItems)
            {
                var queuedItem = _config.ItemQueue.FirstOrDefault(x => x.WorkshopItemId == item.WorkshopItemId);
                if (queuedItem != null)
                    queuedItem.Quantity += item.Quantity;
                else
                    _config.ItemQueue.Add(new WorkshoppaConfig.QueuedItem { WorkshopItemId = item.WorkshopItemId, Quantity = item.Quantity });
            }

            Save();
            _chatGui.Print($"Imported {fromClipboardItems.Count} items from clipboard.");
        }
        ImGui.EndDisabled();

        ImGui.BeginDisabled(_config.ItemQueue.Count == 0);
        if (ImGui.MenuItem("Export Queue to Clipboard"))
        {
            var lines = _config.ItemQueue
                .Select(x => new { Name = _workshopCache.Crafts.Single(y => x.WorkshopItemId == y.WorkshopItemId).Name, x.Quantity })
                .Select(x => $"{x.Quantity}x {x.Name}");
            ImGui.SetClipboardText(string.Join(Environment.NewLine, lines));
            _chatGui.Print("Copied queue content to clipboard.");
        }

        if (ImGui.MenuItem("Export Material List to Clipboard"))
        {
            var mats = _recipeTree.ResolveRecipes(GetMaterialList()).Where(x => x.Type == Ingredient.EType.Craftable);
            ImGui.SetClipboardText(string.Join(Environment.NewLine, mats.Select(x => $"{x.TotalQuantity}x {x.Name}")));
            _chatGui.Print("Copied material list to clipboard.");
        }

        if (ImGui.MenuItem("Export Gathered/Venture materials to Clipboard"))
        {
            var mats = _recipeTree.ResolveRecipes(GetMaterialList()).Where(x => x.Type == Ingredient.EType.Gatherable);
            ImGui.SetClipboardText(string.Join(Environment.NewLine, mats.Select(x => $"{x.TotalQuantity}x {x.Name}")));
            _chatGui.Print("Copied material list to clipboard.");
        }

        ImGui.EndDisabled();
        ImGui.EndMenu();
    }

    private unsafe string? GetClipboardText()
    {
        byte* ptr = ImGuiNative.GetClipboardText();
        if (ptr == null) return null;

        int byteCount = 0;
        while (ptr[byteCount] != 0) ++byteCount;

        return Encoding.UTF8.GetString(ptr, byteCount);
    }

    private unsafe void CheckMaterial()
    {
        ImGui.Text("Items needed for all crafts in queue:");
        var items = GetMaterialList();

        ImGui.Indent(20);
        InventoryManager* inventoryManager = InventoryManager.Instance();

        foreach (var item in items)
        {
            int inInventory =
                inventoryManager->GetInventoryItemCount(item.ItemId, true, false, false) +
                inventoryManager->GetInventoryItemCount(item.ItemId, false, false, false);

            var icon = _iconCache.GetIcon(item.IconId);
            if (icon != null)
            {
                ImGui.Image(icon.Handle, new Vector2(ImGui.GetFrameHeight()));
                ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + (ImGui.GetFrameHeight() - ImGui.GetTextLineHeight()) / 2);
            }

            ImGui.TextColored(inInventory >= item.TotalQuantity ? ImGuiColors.HealerGreen : ImGuiColors.DalamudRed,
                $"{item.Name} ({inInventory} / {item.TotalQuantity})");
        }

        ImGui.Unindent(20);
    }

    private List<Ingredient> GetMaterialList()
    {
        List<uint> workshopItemIds = _config.ItemQueue
            .SelectMany(x => Enumerable.Range(0, x.Quantity).Select(_ => x.WorkshopItemId))
            .ToList();

        Dictionary<uint, int> completedForCurrentCraft = new();
        var currentItem = _config.CurrentlyCraftedItem;
        if (currentItem != null)
        {
            workshopItemIds.Add(currentItem.WorkshopItemId);

            var craft = _workshopCache.Crafts.Single(x => x.WorkshopItemId == currentItem.WorkshopItemId);
            for (int i = 0; i < currentItem.PhasesComplete; ++i)
            {
                foreach (var item in craft.Phases[i].Items)
                    AddMaterial(completedForCurrentCraft, item.ItemId, item.TotalQuantity);
            }

            if (currentItem.PhasesComplete < craft.Phases.Count)
            {
                foreach (var item in currentItem.ContributedItemsInCurrentPhase)
                    AddMaterial(completedForCurrentCraft, item.ItemId, (int)item.QuantityComplete);
            }
        }

        return workshopItemIds
            .Select(x => _workshopCache.Crafts.Single(y => y.WorkshopItemId == x))
            .SelectMany(x => x.Phases)
            .SelectMany(x => x.Items)
            .GroupBy(x => new { x.Name, x.ItemId, x.IconId })
            .OrderBy(x => x.Key.Name)
            .Select(x => new Ingredient
            {
                ItemId = x.Key.ItemId,
                IconId = x.Key.IconId,
                Name = x.Key.Name,
                TotalQuantity = completedForCurrentCraft.TryGetValue(x.Key.ItemId, out var completed)
                    ? x.Sum(y => y.TotalQuantity) - completed
                    : x.Sum(y => y.TotalQuantity),
                Type = Ingredient.EType.Craftable,
            })
            .ToList();
    }

    private static void AddMaterial(Dictionary<uint, int> completedForCurrentCraft, uint itemId, int quantity)
    {
        if (completedForCurrentCraft.TryGetValue(itemId, out var existingQuantity))
            completedForCurrentCraft[itemId] = quantity + existingQuantity;
        else
            completedForCurrentCraft[itemId] = quantity;
    }

    private void ShowErrorConditions()
    {
        if (!_module.WorkshopTerritories.Contains((ushort)GlobalServices.ClientState.TerritoryType))
            ImGui.TextColored(ImGuiColors.DalamudRed, "You are not in the Company Workshop.");
        else if (!NearFabricationStation)
            ImGui.TextColored(ImGuiColors.DalamudRed, "You are not near a Fabrication Station.");

        if (!IsDiscipleOfHandOrLand)
            ImGui.TextColored(ImGuiColors.DalamudRed, "You need to be a Disciple of the Hand or Land to start crafting.");
    }
    public void StartLevelingConditions()
    {
        if (NearFabricationStation && _module.CurrentStage == Stage.Stopped && IsDiscipleOfHandOrLand)
        {
            _checkInventory = false;
            _module.ResetLevelingRuntimeState();
            State = ButtonState.Start;
        }
        else
        {
            _chatGui.PrintError($"[Workshoppa] Leveling Failed - Are you on a DoH/oL Class and by a usable workshop?");
        }
    }
    private unsafe void DrawLevelingTimeEstimate()
    {
        const int materialsPerTurnin = 55;
        const double secondsPerSetOfThreeTurnins = 7.0;

        InventoryManager* inventoryManager = InventoryManager.Instance();
        if (inventoryManager == null)
            return;

        int elmLumber = GetInventoryCount(inventoryManager, 5367); // Elm Lumber
        int mudstone = GetInventoryCount(inventoryManager, 5229);  // Mudstone
        int spruceLog = GetInventoryCount(inventoryManager, 5395); // Spruce Log

        int elmTurnins = elmLumber / materialsPerTurnin;
        int mudTurnins = mudstone / materialsPerTurnin;
        int spruceTurnins = spruceLog / materialsPerTurnin;

        int totalTurnins = elmTurnins + mudTurnins + spruceTurnins;

        double estimatedSeconds = (totalTurnins / 3.0) * secondsPerSetOfThreeTurnins;
        var eta = TimeSpan.FromSeconds(estimatedSeconds);

        ImGui.Text("Leveling Materials:");
        ImGui.Indent(20);

        DrawIfAny("Elm Lumber", elmLumber, elmTurnins);
        DrawIfAny("Mudstone", mudstone, mudTurnins);
        DrawIfAny("Spruce Log", spruceLog, spruceTurnins);

        ImGui.Spacing();
        ImGui.TextUnformatted($"Remaining Turn-ins: {totalTurnins:N0}");
        ImGui.TextUnformatted($"Estimated Time Remaining: {FormatEta(eta)}");

        ImGui.Unindent(20);
    }
    void DrawIfAny(string label, int mats, int turnins)
    {
        if (mats <= 0 && turnins <= 0) return;
        ImGui.TextUnformatted($"{label}: {mats:N0} materials / {turnins:N0} turn-ins");
    }
    private static unsafe int GetInventoryCount(InventoryManager* inventoryManager, uint itemId)
    {
        return inventoryManager->GetInventoryItemCount(itemId, true, false, false)
             + inventoryManager->GetInventoryItemCount(itemId, false, false, false);
    }

    private static string FormatEta(TimeSpan eta)
    {
        if (eta.TotalHours >= 1)
            return $"{(int)eta.TotalHours}h {eta.Minutes}m {eta.Seconds}s";

        if (eta.TotalMinutes >= 1)
            return $"{eta.Minutes}m {eta.Seconds}s";

        return $"{eta.Seconds}s";
    }

    public enum ButtonState
    {
        None,
        Start,
        Resume,
        Pause,
        Stop,
    }

    public enum EOpenReason
    {
        None,
        Command,
        NearFabricationStation,
        PluginInstaller,
    }
}