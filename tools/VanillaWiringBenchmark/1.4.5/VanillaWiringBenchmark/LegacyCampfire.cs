// SPDX-License-Identifier: GPL-3.0-only
// Frame transform adapted from WireWarp V4.3 CampfireMode (yfdyzjt, RussDev7), GPL-3.0-only.
using Terraria;
using Terraria.ID;

namespace VanillaWiringBenchmark;

internal static class LegacyCampfire
{
    internal static bool Enabled { get; private set; }
    internal static long Calls { get; private set; }
    internal static long Applied { get; private set; }
    internal static long BoundsRejected { get; private set; }
    internal static string Name => Enabled ? "legacy-1.4.4.9" : "native";
    internal static string Status => $"campfire={Name} wiredCampfireCalls={Calls} legacyApplied={Applied} campfireBoundsRejected={BoundsRejected}";

    internal static void Reset()
    {
        Enabled = false;
        Calls = Applied = BoundsRejected = 0;
    }

    internal static bool TrySet(bool enabled)
    {
        if (enabled != Enabled && Calls != 0) return false;
        Enabled = enabled;
        return true;
    }

    internal static void Toggle(On_Wiring.orig_ToggleCampFire orig, int i, int j, Tile tile,
        bool? forcedStateWhereTrueIsOn, bool doSkipWires)
    {
        // Only intercept unforced wire-driven vanilla campfire toggles in a local session.
        // Manual interactions, forced-state calls and multiplayer always retain native behavior.
        if (Main.netMode != NetmodeID.SinglePlayer || !doSkipWires ||
            forcedStateWhereTrueIsOn.HasValue || tile.TileType != TileID.Campfire)
        {
            orig(i, j, tile, forcedStateWhereTrueIsOn, doSkipWires);
            return;
        }
        Calls++;
        if (!Enabled)
        {
            orig(i, j, tile, forcedStateWhereTrueIsOn, doSkipWires);
            return;
        }
        // Signed C# remainder/division deliberately match the existing WireWarp legacy mode.
        int x = i - tile.TileFrameX % 54 / 18;
        int y = j - tile.TileFrameY % 36 / 18;
        if (x < 0 || y < 0 || x > Main.maxTilesX - 3 || y > Main.maxTilesY - 2)
        {
            BoundsRejected++;
            return;
        }
        int delta = Main.tile[x, y].TileFrameY >= 36 ? -36 : 36;
        for (int k = x; k < x + 3; k++)
        for (int l = y; l < y + 2; l++)
        {
            // Preserve native multi-tile deduplication (WireWarp itself does not need SkipWire).
            Wiring.SkipWire(k, l);
            Tile target = Main.tile[k, l];
            // Mixed cells are intentional for historical transmutation. Do not reframe or kill tiles.
            target.TileFrameY = unchecked((short)(target.TileFrameY + delta));
        }
        Applied++;
    }
}
