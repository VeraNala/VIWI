using Lumina.Excel;
using Lumina.Excel.Sheets;
using System;

namespace VIWI.Helpers
{
    /// <summary>
    /// Finds the data center a world is listed under on the title-screen map.
    ///
    /// The game's World sheet holds two data-center columns. <c>DataCenter</c> holds one group
    /// shared by every world of a region (Chaos for all of Europe, Aether for all of North
    /// America). The column after it, which Lumina exposes as <c>Unknown0</c>, holds the world's
    /// own data center (Light for Alpha, Primal for Excalibur). The title screen needs the second.
    /// </summary>
    internal static class WorldDataCenter
    {
        public static uint GetId(World world, ExcelSheet<WorldDCGroupType> dcSheet)
        {
            var groupId = world.DataCenter.RowId;
            uint ownId = world.Unknown0;

            if (ownId == 0 || ownId == groupId)
                return groupId;

            // Unknown0 is a generated name and can point at a different column after a game or
            // Dalamud update. Accept its value only when it is a named data center in the same
            // region as the group; otherwise keep the group.
            if (!dcSheet.TryGetRow(ownId, out var ownRow) || ownRow.Name.IsEmpty)
                return groupId;
            if (!dcSheet.TryGetRow(groupId, out var groupRow) || ownRow.Region.RowId != groupRow.Region.RowId)
                return groupId;

            return ownId;
        }

        public static bool TryGetId(ExcelSheet<World> worldSheet, ExcelSheet<WorldDCGroupType> dcSheet, string worldName, out uint dcId)
        {
            dcId = 0;
            if (string.IsNullOrWhiteSpace(worldName))
                return false;

            foreach (var world in worldSheet)
            {
                if (!world.Name.ExtractText().Equals(worldName, StringComparison.Ordinal))
                    continue;

                dcId = GetId(world, dcSheet);
                return dcId != 0;
            }

            return false;
        }
    }
}
