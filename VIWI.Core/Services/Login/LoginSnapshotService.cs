using Dalamud.Utility;
using Lumina.Excel.Sheets;
using System.Xml.Linq;
using VIWI.Modules.AutoLogin;
using static VIWI.Core.GlobalServices;
using Action = System.Action;

namespace VIWI.Services.Login;

internal sealed class LoginSnapshotService
{
    private readonly LoginToolsConfig _config;
    private readonly Action _save;

    public LoginSnapshotService(LoginToolsConfig config, Action save)
    {
        _config = config;
        _save = save;
    }
    public LoginSnapshot Current => _config.Current;
    public Dictionary<LoginRegion, LoginSnapshot> LastByRegion => _config.LastByRegion;

    public void OnLogin()
    {
        UpdateSnapshot();
    }

    public void OnLogout(int type, int code)
    {

        if (!Current.HasMinimumIdentity)
            return;

        var region = DetectRegion(Current);

        if (region != LoginRegion.Unknown)
            LastByRegion[region] = Current.Copy();
    }

    public void UpdateSnapshot()
    {
        if (!ClientState.IsLoggedIn)
            return;

        var player = PlayerState;
        if (player == null)
            return;

        var worldSheet = DataManager.GetExcelSheet<World>();

        Current.CharacterName = player.CharacterName;
        Current.HomeWorldName = player.HomeWorld.Value.Name.ExtractText();
        Current.CurrentWorldName = player.CurrentWorld.Value.Name.ExtractText();

        var homeRow = worldSheet?.GetRow(player.HomeWorld.RowId);

        if (homeRow != null && TryGetWorldDC(homeRow.Value, out var homeDCID, out var homeDCName))
        {
            Current.HomeDataCenterID = homeDCID;
            Current.HomeDataCenterName = homeDCName;
        }

        var currentRow = worldSheet?.GetRow(player.CurrentWorld.RowId);

        if (currentRow != null && TryGetWorldDC(currentRow.Value, out var currentDCID, out var currentDCName))
        {
            Current.CurrentDataCenterID = currentDCID;
            Current.CurrentDataCenterName = currentDCName;
        }

        Current.Visiting = !string.Equals(Current.CurrentWorldName, Current.HomeWorldName, StringComparison.Ordinal);

        var region = DetectRegion(Current);

        if (region != LoginRegion.Unknown && Current.HasMinimumIdentity)
        {
            LastByRegion[region] = Current.Copy();
        }

        _save();
    }
    public static bool TryGetWorldDC(World world, out int dcID, out string dcName)
    {
        dcID = 0;
        dcName = string.Empty;

        var dcSheet = DataManager.GetExcelSheet<WorldDCGroupType>();
        if (dcSheet == null || !dcSheet.TryGetRow(world.Unknown0, out var dc) || dc.RowId == 0) {
            return false;
        }

        dcID = (int)dc.RowId;
        dcName = dc.Name.ExtractText();
        return true;
    }

    public bool TryGetLast(LoginRegion region, out LoginSnapshot snapshot)
    {
        if (LastByRegion.TryGetValue(region, out var stored))
        {
            snapshot = stored.Copy();
            return true;
        }

        snapshot = new LoginSnapshot();
        return false;
    }

    private static LoginRegion DetectRegion(LoginSnapshot snapshot)
    {
        var dcName = snapshot.Visiting && !string.IsNullOrWhiteSpace(snapshot.CurrentDataCenterName) ? snapshot.CurrentDataCenterName : snapshot.HomeDataCenterName;

        return DetectRegionFromDcName(dcName);
    }

    private static LoginRegion DetectRegionFromDcName(string? dcName)
    {
        if (string.IsNullOrWhiteSpace(dcName))
            return LoginRegion.Unknown;

        var dc = dcName.Trim();

        if (dc.Equals("Aether", StringComparison.OrdinalIgnoreCase) ||
            dc.Equals("Primal", StringComparison.OrdinalIgnoreCase) ||
            dc.Equals("Crystal", StringComparison.OrdinalIgnoreCase) ||
            dc.Equals("Dynamis", StringComparison.OrdinalIgnoreCase))
        {
            return LoginRegion.NA;
        }

        if (dc.Equals("Chaos", StringComparison.OrdinalIgnoreCase) ||
            dc.Equals("Light", StringComparison.OrdinalIgnoreCase))
        {
            return LoginRegion.EU;
        }

        if (dc.Equals("Materia", StringComparison.OrdinalIgnoreCase))
        {
            return LoginRegion.OCE;
        }

        if (dc.Equals("Elemental", StringComparison.OrdinalIgnoreCase) ||
            dc.Equals("Gaia", StringComparison.OrdinalIgnoreCase) ||
            dc.Equals("Mana", StringComparison.OrdinalIgnoreCase) ||
            dc.Equals("Meteor", StringComparison.OrdinalIgnoreCase))
        {
            return LoginRegion.JP;
        }

        return LoginRegion.Unknown;
    }
}
