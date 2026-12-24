namespace VIWI.Modules.Workshoppa.External;
using static VIWI.Core.GlobalServices;

internal sealed class ExternalPluginHandler
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly PandoraIpc _pandoraIpc;

    private bool? _pandoraState;

    public ExternalPluginHandler(IDalamudPluginInterface pluginInterface)
    {
        _pluginInterface = pluginInterface;

        _pandoraIpc = new PandoraIpc(pluginInterface);
    }

    public bool Saved { get; private set; }

    public void Save()
    {
        if (Saved)
        {
            PluginLog.Information("Not overwriting external plugin state");
            return;
        }

        PluginLog.Information("Saving external plugin state...");
        SaveYesAlreadyState();
        SavePandoraState();
        Saved = true;
    }

    private void SaveYesAlreadyState()
    {
        if (_pluginInterface.TryGetData<HashSet<string>>("YesAlready.StopRequests", out var data) &&
            !data.Contains(nameof(Workshoppa)))
        {
            PluginLog.Debug("Disabling YesAlready");
            data.Add(nameof(Workshoppa));
        }
    }

    private void SavePandoraState()
    {
        _pandoraState = _pandoraIpc.DisableIfNecessary();
        PluginLog.Information($"Previous pandora feature state: {_pandoraState}");
    }

    /// <summary>
    /// Unlike Pandora/YesAlready, we only disable TextAdvance during the item turn-in so that the cutscene skip
    /// still works (if enabled).
    /// </summary>
    public void SaveTextAdvance()
    {
        if (_pluginInterface.TryGetData<HashSet<string>>("TextAdvance.StopRequests", out var data) &&
            !data.Contains(nameof(Workshoppa)))
        {
            PluginLog.Debug("Disabling textadvance");
            data.Add(nameof(Workshoppa));
        }
    }

    public void Restore()
    {
        if (Saved)
        {
            RestoreYesAlready();
            RestorePandora();
        }

        Saved = false;
        _pandoraState = null;
    }

    private void RestoreYesAlready()
    {
        if (_pluginInterface.TryGetData<HashSet<string>>("YesAlready.StopRequests", out var data) &&
            data.Contains(nameof(Workshoppa)))
        {
            PluginLog.Debug("Restoring YesAlready");
            data.Remove(nameof(Workshoppa));
        }
    }

    private void RestorePandora()
    {
        PluginLog.Information($"Restoring previous pandora state: {_pandoraState}");
        if (_pandoraState == true)
            _pandoraIpc.Enable();
    }

    public void RestoreTextAdvance()
    {
        if (_pluginInterface.TryGetData<HashSet<string>>("TextAdvance.StopRequests", out var data) &&
            data.Contains(nameof(Workshoppa)))
        {
            PluginLog.Debug("Restoring textadvance");
            data.Remove(nameof(Workshoppa));
        }
    }
}
