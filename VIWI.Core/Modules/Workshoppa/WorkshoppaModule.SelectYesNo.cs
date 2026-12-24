using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
using static VIWI.Core.GlobalServices;

namespace VIWI.Modules.Workshoppa;

internal sealed partial class WorkshoppaModule
{
    private unsafe void SelectYesNoPostSetup(AddonEvent type, AddonArgs args)
    {
        Log.Verbose(Name, "SelectYesNo post-setup");

        AddonSelectYesno* addonSelectYesNo = (AddonSelectYesno*)args.Addon.Address;
        string text = addonSelectYesNo->PromptText->NodeText.ExtractText()
            .Replace("\n", "", StringComparison.Ordinal)
            .Replace("\r", "", StringComparison.Ordinal);
        Log.Verbose(Name, $"YesNo prompt: '{text}'");

        if (_repairKitWindow.IsOpen)
        {
            Log.Verbose(Name, $"Checking for Repair Kit YesNo ({_repairKitWindow.AutoBuyEnabled}, {_repairKitWindow.IsAwaitingYesNo})");
            if (_repairKitWindow.AutoBuyEnabled && _repairKitWindow.IsAwaitingYesNo && _gameStrings.PurchaseItemForGil.IsMatch(text))
            {
                Log.Info(Name, $"Selecting 'yes' ({text})");
                _repairKitWindow.IsAwaitingYesNo = false;
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);
            }
            else
            {
                Log.Verbose(Name, "Not a purchase confirmation match");
            }
        }
        else if (_ceruleumTankWindow.IsOpen)
        {
            Log.Verbose(Name, $"Checking for Ceruleum Tank YesNo ({_ceruleumTankWindow.AutoBuyEnabled}, {_ceruleumTankWindow.IsAwaitingYesNo})");
            if (_ceruleumTankWindow.AutoBuyEnabled && _ceruleumTankWindow.IsAwaitingYesNo && _gameStrings.PurchaseItemForCompanyCredits.IsMatch(text))
            {
                Log.Info(Name, $"Selecting 'yes' ({text})");
                _ceruleumTankWindow.IsAwaitingYesNo = false;
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);
            }
            else
            {
                Log.Verbose(Name, "Not a purchase confirmation match");
            }
        }
        else if (_grindstoneShopWindow.IsOpen)
        {
            Log.Verbose(Name, $"Checking for Mudstone YesNo ({_grindstoneShopWindow.AutoBuyEnabled}, {_grindstoneShopWindow.IsAwaitingYesNo})");
            if (_grindstoneShopWindow.AutoBuyEnabled && _grindstoneShopWindow.IsAwaitingYesNo && _gameStrings.PurchaseItemForCompanyCredits.IsMatch(text))
            {
                Log.Info(Name, $"Selecting 'yes' ({text})");
                _grindstoneShopWindow.IsAwaitingYesNo = false;
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);
            }
            else
            {
                Log.Verbose(Name, "Not a purchase confirmation match");
            }
        }
        else if (CurrentStage != Stage.Stopped)
        {
            if (CurrentStage == Stage.ConfirmMaterialDelivery && _gameStrings.TurnInHighQualityItem == text)
            {
                Log.Info(Name, $"Selecting 'yes' ({text})");
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);
            }
            else if (CurrentStage == Stage.ConfirmMaterialDelivery && _gameStrings.ContributeItems.IsMatch(text))
            {
                Log.Info(Name, $"Selecting 'yes' ({text})");
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);

                ConfirmMaterialDeliveryFollowUp();
            }
            else if (CurrentStage == Stage.ConfirmCollectProduct && _gameStrings.RetrieveFinishedItem.IsMatch(text))
            {
                Log.Info(Name, $"Selecting 'yes' ({text})");
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);

                ConfirmCollectProductFollowUp();
            }
            else if (CurrentStage == Stage.MergeStacks && _gameStrings.WorkshopMenuExit == text)
            {
                Log.Info(Name, $"Selecting ({text})");
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);
                _continueAt = DateTime.Now.AddSeconds(1.2);
            }
            else if (CurrentStage == Stage.DiscontinueProject && _gameStrings.DiscontinueItem.IsMatch(text) && _configuration.Mode == WorkshoppaConfig.TurnInMode.Leveling)
            {
                Log.Info(Name, $"Selecting 'yes' ({text})");
                addonSelectYesNo->AtkUnitBase.FireCallbackInt(0);
                if (AllLevelingMaterialsExhausted() || AllLevelingTargetsDisabled())
                {
                    ChatGui.Print("[Workshoppa] Reached Target Level or out of Materials, Stopping.");
                    CurrentStage = Stage.RequestStop;
                }
                else
                {
                    CurrentStage = Stage.TakeItemFromQueue;
                }
                ResetLevelingProject();
                _configuration.CurrentlyCraftedItem = null;
                SaveConfig();
                _continueAt = DateTime.Now.AddSeconds(1.2);
            }
        }
    }

    private void ConfirmCollectProductFollowUp()
    {
        _configuration.CurrentlyCraftedItem = null;
        SaveConfig();

        CurrentStage = Stage.TakeItemFromQueue;
        _continueAt = DateTime.Now.AddSeconds(0.5);
    }
}
