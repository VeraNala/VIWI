using Dalamud.Hooking;
using System.Runtime.InteropServices;
using VIWI.Modules.AutoLogin;
using static VIWI.Core.GlobalServices;

namespace VIWI.Services.Login;

internal sealed class LobbyErrorService : IDisposable
{
    private const string Name = "LobbyError";
    public const ushort AuthErrorCode = 0x332C;
    private const ushort NoKillErrorCode = 0x3E80;
    private const string LobbyErrorSignature = "40 53 48 83 EC 30 48 8B D9 49 8B C8 E8 ?? ?? ?? ?? 8B D0";
    private readonly LoginToolsConfig _config;

    private delegate char LobbyErrorHandlerDelegate(
        long a1,
        long a2,
        long a3);

    private Hook<LobbyErrorHandlerDelegate>? _hook;

    public bool IsEnabled => _hook is { IsEnabled: true };

    public event Action<ushort>? ErrorDetected;
    public LobbyErrorService(LoginToolsConfig config)
    {
        _config = config;
        PluginLog.Information("LobbyErrorService initialized.");
    }

    public void Enable()
    {
        if (IsEnabled)
            return;
        try
        {
            if (_hook == null)
            {
                var address = SigScanner.ScanText(LobbyErrorSignature);

                _hook = HookProvider.HookFromAddress<LobbyErrorHandlerDelegate>(
                    address,
                    LobbyErrorHandlerDetour);
            }
            _hook.Enable();
            PluginLog.Information("Lobby error hook enabled.");
        }
        catch (Exception ex)
        {
            PluginLog.Error(Name, ex, "Failed to enable lobby error hook.");
        }
    }

    public void Disable()
    {
        if (!IsEnabled)
            return;

        _hook!.Disable();
        PluginLog.Information("Lobby error hook disabled.");
    }

    private char LobbyErrorHandlerDetour(
        long a1,
        long a2,
        long a3)
    {
        if (a3 == 0)
            return _hook!.Original(a1, a2, a3);

        var p3 = new IntPtr(a3);
        var t1 = Marshal.ReadByte(p3);
        var error = ((t1 & 0xF) > 0) ? (uint)Marshal.ReadInt32(p3 + 8) : 0;
        var error16 = (ushort)error;

        if (error > 0)
        {
            PluginLog.Debug($"Lobby error detected: 0x{error16:X4}");

            try
            {
                ErrorDetected?.Invoke(error16);
            }
            catch (Exception ex)
            {
                PluginLog.Error(Name, ex, "Lobby error subscriber failed.");
            }

            if (_config.ReconnectEnabled && error16 != AuthErrorCode)
            {
                Marshal.WriteInt64(p3 + 8, NoKillErrorCode);
            }
        }

        return _hook!.Original(a1, a2, a3);
    }

    public void Dispose()
    {
        Disable();

        _hook?.Dispose();
        _hook = null;

        ErrorDetected = null;

        PluginLog.Information("LobbyErrorService disposed.");
    }
}