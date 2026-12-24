using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;
using static VIWI.Core.GlobalServices;

namespace VIWI.Modules.Workshoppa.External;

internal sealed class PandoraIpc
{
    private const string AutoTurnInFeature = "Auto-select Turn-ins";

    private readonly ICallGateSubscriber<string, bool?> _getEnabled;
    private readonly ICallGateSubscriber<string, bool, object?> _setEnabled;

    public PandoraIpc(IDalamudPluginInterface pluginInterface)
    {
        _getEnabled = pluginInterface.GetIpcSubscriber<string, bool?>("PandorasBox.GetFeatureEnabled");
        _setEnabled = pluginInterface.GetIpcSubscriber<string, bool, object?>("PandorasBox.SetFeatureEnabled");
    }

    public bool? DisableIfNecessary()
    {
        try
        {
            bool? enabled = _getEnabled.InvokeFunc(AutoTurnInFeature);
            PluginLog.Information($"Pandora's {AutoTurnInFeature} is {enabled?.ToString() ?? "null"}");
            if (enabled == true)
                _setEnabled.InvokeAction(AutoTurnInFeature, false);

            return enabled;
        }
        catch (IpcNotReadyError e)
        {
            PluginLog.Error(e, "Unable to read pandora state");
            return null;
        }
    }

    public void Enable()
    {
        try
        {
            _setEnabled.InvokeAction(AutoTurnInFeature, true);
        }
        catch (IpcNotReadyError e)
        {
            PluginLog.Error(e, "Unable to restore pandora state");
        }
    }
}
