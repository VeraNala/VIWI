using static VIWI.Core.GlobalServices;
using static VIWI.Modules.Workshoppa.WorkshoppaConfig;

namespace VIWI.Modules.Workshoppa;

internal sealed partial class WorkshoppaModule
{
    private enum WorkshopTravelState
    {
        None,
        WaitingForArrival,
        LockingOn,
        Approaching,
        StartingQueue,
        Complete
    }

    private WorkshopTravelState _workshopTravelState = WorkshopTravelState.None;
    private DateTime _nextWorkshopTravelStep = DateTime.MinValue;
    public void BeginWorkshopTravel()
    {
        if (!_configuration.TeleToWorkshop || !ClientState.IsLoggedIn)
            return;

        Log.Info(Name, "Auto-buy complete. Traveling to workshop...");
        Chat.ExecuteCommand("/li ws");

        _workshopTravelState = WorkshopTravelState.WaitingForArrival;
        _nextWorkshopTravelStep = DateTime.Now.AddSeconds(2);
    }
    private void HandleWorkshopTravel()
    {
        if (_workshopTravelState == WorkshopTravelState.None)
            return;

        if (!ClientState.IsLoggedIn || DateTime.Now < _nextWorkshopTravelStep)
            return;

        switch (_workshopTravelState)
        {
            case WorkshopTravelState.WaitingForArrival:
                {
                    if (WorkshopTerritories.Contains((ushort)ClientState.TerritoryType))
                    {
                        Log.Info(Name, $"Arrived in workshop territory {ClientState.TerritoryType}.");
                        _workshopTravelState = WorkshopTravelState.LockingOn;
                        _nextWorkshopTravelStep = DateTime.Now.AddMilliseconds(500);
                    }
                    else
                    {
                        _nextWorkshopTravelStep = DateTime.Now.AddSeconds(1.2);
                    }

                    break;
                }

            case WorkshopTravelState.LockingOn:
                {
                    if (WorkshoppaHelpers.Lockon())
                    {
                        Log.Info(Name, "Locked onto fabrication station.");
                        _workshopTravelState = WorkshopTravelState.Approaching;
                    }

                    _nextWorkshopTravelStep = DateTime.Now.AddMilliseconds(500);
                    break;
                }

            case WorkshopTravelState.Approaching:
                {
                    WorkshoppaHelpers.Approach();

                    if (WorkshoppaHelpers.AutomoveOffStation())
                    {
                        Log.Info(Name, "Reached fabrication station.");
                        _workshopTravelState = WorkshopTravelState.StartingQueue;
                    }

                    _nextWorkshopTravelStep = DateTime.Now.AddMilliseconds(250);
                    break;
                }

            case WorkshopTravelState.StartingQueue:
                {
                    Log.Info(Name, "Starting leveling queue.");
                    _configuration.Mode = TurnInMode.Leveling;
                    CurrentStage = Stage.TakeItemFromQueue;
                    ResetLevelingRuntimeState();
                    _workshopTravelState = WorkshopTravelState.Complete;
                    _nextWorkshopTravelStep = DateTime.Now.AddMilliseconds(100);
                    break;
                }

            case WorkshopTravelState.Complete:
                {
                    Log.Info(Name, "Travel sequence & handoff complete.");
                    _workshopTravelState = WorkshopTravelState.None;
                    break;
                }
        }
    }
}
