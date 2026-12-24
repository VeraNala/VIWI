using System.Diagnostics;
using System.IO;
using Dalamud.Game.Command;
using ECommons.Automation.NeoTaskManager;
using ECommons.Automation.UIInput;
using FFXIVClientStructs.FFXIV.Component.GUI;
using VIWI.Modules.AutoLogin;
using static VIWI.Core.GlobalServices;

namespace VIWI.Services.Login;

internal sealed class ClientRestartService : IDisposable
{
    private const string Name = "ClientRestart";
    private const string RestartCommand = "/viwirestart";
    private bool _commandRegistered;

    private readonly LoginToolsConfig _config;
    private readonly Action _save;

    private readonly LoginService _login;
    private readonly LoginSnapshotService _snapshots;

    private readonly TaskManager _taskManager = new();

    private bool _restartInProgress;
    private DateTime _lastRestartRequest = DateTime.MinValue;

    public bool IsRestarting => _restartInProgress;
    public bool IsBusy => _restartInProgress || _taskManager.IsBusy;
    public bool WasRestarted { get; private set; }
    private static readonly object LaunchLock = new();

    public ClientRestartService(LoginToolsConfig config, Action save, LoginService login, LoginSnapshotService snapshots)
    {
        _config = config;
        _save = save;
        _login = login;
        _snapshots = snapshots;

        RegisterCommand();

        Log.Info(Name, "ClientRestartService initialized.");
    }

    public void Dispose()
    {
        if (_commandRegistered)
        {
            CommandManager.RemoveHandler(RestartCommand);
            _commandRegistered = false;
        }
        _taskManager.Abort();
        _taskManager.Dispose();

        Log.Info(Name, "ClientRestartService disposed.");
    }

    public bool RequestClientRestart(LoginRegion? regionOverride = null)
    {
        if (IsBusy || _config.RestartingClient)
            return false;

        if ((DateTime.UtcNow - _lastRestartRequest).TotalSeconds < 20)
            return false;

        if (!TryGetLaunchSettings(out var launchPath, out var launchArgs))
            return false;

        var region = regionOverride ?? _config.CurrentRegion;

        _restartInProgress = true;
        _lastRestartRequest = DateTime.UtcNow;

        try
        {
            _config.RestartingClient = true;
            _config.PendingRestartRegion = region;

            _save();

            if (!TryLaunchClient(launchPath, launchArgs))
            {
                _restartInProgress = false;
                ClearRestartFlag();

                return false;
            }

            Log.Info(Name, $"Refresh launch requested. Region: {region}");
        }
        catch (Exception ex)
        {
            Log.Error(Name, ex, "Failed to prepare client restart.");

            _restartInProgress = false;
            ClearRestartFlag();

            return false;
        }

        _login.Stop();

        ShutdownClient();

        return true;
    }

    private void ClearRestartFlag()
    {
        _config.RestartingClient = false;
        _config.PendingRestartRegion = LoginRegion.Unknown;

        _save();
    }
    private void ShutdownClient()
    {
        _taskManager.Abort();

        _taskManager.EnqueueDelay(500);
        _taskManager.Enqueue(() =>
        {
            Log.Info(Name, "Attempting graceful shutdown.");

            Chat.ExecuteCommand("/shutdown");

            return true;
        }, "ClientRestart.ShutdownAttempt1");

        _taskManager.EnqueueDelay(1000);
        _taskManager.Enqueue(() =>
        {
            Log.Info(Name, "Retrying graceful shutdown.");

            ClearDisconnectErrors();
            Chat.ExecuteCommand("/shutdown");

            return true;
        }, "ClientRestart.ShutdownAttempt2");

        _taskManager.EnqueueDelay(1000);
        _taskManager.Enqueue(() =>
        {
            Log.Warn(Name, "Graceful shutdown failed, using /xlkill fallback.");

            CommandManager.ProcessCommand("/xlkill");

            return true;
        }, "ClientRestart.ShutdownFallbackKill");

        _taskManager.EnqueueDelay(1000);
        _taskManager.Enqueue(() =>
        {
            Log.Warn(Name, "All shutdown attempts failed. Forcing termination.");

            Process.GetCurrentProcess().Kill();

            return true;
        }, "ClientRestart.ShutdownForceKill");
    }
    private unsafe bool ClearDisconnectErrors()
    {
        if (AddonHelpers.TryGetAddonByName<AtkUnitBase>(GameGui, "Dialogue", out var dialogue) && GenericHelpers.IsAddonReady(dialogue) && dialogue->IsVisible)
        {
            var btn = dialogue->GetComponentButtonById(4);
            if (btn != null)
            {
                btn->ClickAddonButton(dialogue);

                Log.Info(Name, "Clearing potential shutdown blocker dialogue.");

                return true;
            }
        }

        return false;
    }
    public bool CheckRestartFlag()
    {
        if (!_config.RestartingClient)
            return false;

        WasRestarted = true;

        var region = _config.PendingRestartRegion;

        Log.Info(Name, $"Detected pending client restart. Region: {region}");

        ClearRestartFlag();

        if (!_config.LoginOnRestartEnabled)
        {
            Log.Info(Name, "Login on restart is disabled.");
            return true;
        }

        if (ClientState.IsLoggedIn || _login.IsBusy)
            return true;

        LoginSnapshot snapshot;

        if (region == LoginRegion.Unknown)
        {
            snapshot = _snapshots.Current.Copy();
        }
        else if (!_snapshots.TryGetLast(region, out snapshot))
        {
            Log.Warn(Name, $"No saved snapshot for restart region: {region}");
            return true;
        }

        if (!snapshot.HasMinimumIdentity)
        {
            Log.Warn(Name, "Cannot resume login: invalid character snapshot.");
            return true;
        }

        _config.Current = snapshot.Copy();
        _config.CurrentRegion = region;

        _save();

        Log.Info(Name, $"Resuming login after restart: {snapshot}");

        _login.Start(snapshot, _config.ServiceAccountIndex);

        return true;
    }
    public bool TryLaunchClient(Guid? requestId = null)
    {
        if (!TryGetLaunchSettings(out var launchPath, out var launchArgs))
            return false;

        lock (LaunchLock)
        {
            const string variableName = ClientLaunchService.EnvironmentVariable;

            var previousValue =
                Environment.GetEnvironmentVariable(variableName);

            try
            {
                Environment.SetEnvironmentVariable(variableName, requestId?.ToString());

                return TryLaunchClient(launchPath, launchArgs);
            }
            catch (Exception ex)
            {
                Log.Error(Name, ex, "Failed to prepare client launch.");

                return false;
            }
            finally
            {
                Environment.SetEnvironmentVariable(variableName, previousValue);
            }
        }
    }
    private bool TryLaunchClient(string launchPath, string launchArgs)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = launchPath,
                Arguments = launchArgs,
                UseShellExecute = true,
            });

            Log.Info(Name, "Client launch requested successfully.");

            return true;
        }
        catch (Exception ex)
        {
            Log.Error(Name, ex, "Failed to launch client.");

            return false;
        }
    }

    private bool TryGetLaunchSettings(out string launchPath, out string launchArgs)
    {
        launchPath = _config.ClientLaunchPath?.Trim() ?? string.Empty;
        launchArgs = _config.ClientLaunchArgs ?? string.Empty;

        if (string.IsNullOrWhiteSpace(launchPath))
        {
            Log.Warn(Name, "Client launch path is not configured.");
            return false;
        }

        if (!launchPath.Contains("://", StringComparison.OrdinalIgnoreCase)
            && !File.Exists(launchPath))
        {
            Log.Warn(Name, $"Launch target does not exist: {launchPath}");
            return false;
        }

        return true;
    }

    private void OnRestartCommand(string command, string args)
    {
        var region = _config.CurrentRegion;

        if (!string.IsNullOrWhiteSpace(args))
        {
            var parsedRegion = ParseRegionArg(args);

            if (parsedRegion == null)
            {
                Log.Warn(Name, "Invalid region. Usage: /viwirestart [NA|EU|OCE|JP]");
                return;
            }

            region = parsedRegion.Value;
        }

        RequestClientRestart(region);
    }

    private static LoginRegion? ParseRegionArg(string? args)
    {
        return args?.Trim().ToUpperInvariant() switch
        {
            "NA" => LoginRegion.NA,
            "EU" => LoginRegion.EU,
            "OCE" => LoginRegion.OCE,
            "JP" => LoginRegion.JP,
            _ => null,
        };
    }
    private void RegisterCommand()
    {
        if (_commandRegistered)
            return;

        _commandRegistered = CommandManager.AddHandler(
            RestartCommand,
            new CommandInfo(OnRestartCommand)
            {
                HelpMessage = "Restarts the client using VIWI launch settings. " +
                              "Optional: /viwirestart NA|EU|OCE|JP",
                ShowInHelp = true,
            });

        if (_commandRegistered)
            Log.Info(Name, $"Registered {RestartCommand}.");
        else
            Log.Warn(Name, $"Failed to register {RestartCommand}.");
    }
}