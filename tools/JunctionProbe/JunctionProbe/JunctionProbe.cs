// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JunctionProbe;

public sealed class JunctionProbeMod : Mod
{
    internal static readonly List<(int x, int y)> Watch = new();
    internal const int WatchLimit = 1024;
    internal static bool Trace;
    internal static bool ChangesOnly;
    internal static int Calls;
    private static int depth;
    internal static bool Local => Main.netMode == NetmodeID.SinglePlayer && !Main.gameMenu &&
        Main.ActiveWorldFileData != null && !Main.ActiveWorldFileData.IsCloudSave;

    public override void Load() => On_Wiring.HitSwitch += OnHitSwitch;
    public override void Unload() { On_Wiring.HitSwitch -= OnHitSwitch; Reset(); }
    internal static void Reset() { Watch.Clear(); Trace = false; ChangesOnly = false; Calls = 0; depth = 0; }
    internal static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Main.maxTilesX && y < Main.maxTilesY;
    internal static string Sample((int x, int y) p)
    {
        if (!InBounds(p.x, p.y)) return $"({p.x},{p.y}) out-of-bounds";
        var t = Main.tile[p.x, p.y];
        return $"({p.x},{p.y}) type={t.TileType} present={t.HasTile} frameX={t.TileFrameX} frameY={t.TileFrameY} " +
            $"wireR={t.RedWire} wireB={t.BlueWire} wireG={t.GreenWire} wireY={t.YellowWire} actuated={t.IsActuated}";
    }
    internal static void LogSnapshot(string label)
    {
        var logger = ModContent.GetInstance<JunctionProbeMod>().Logger;
        foreach (var p in Watch) logger.Info($"WWJ {label} {Sample(p)}");
    }
    internal static string[] Capture()
    {
        var snapshot = new string[Watch.Count];
        for (int k = 0; k < Watch.Count; k++) snapshot[k] = Sample(Watch[k]);
        return snapshot;
    }
    private static void LogChanges(string label, string[] before)
    {
        var logger = ModContent.GetInstance<JunctionProbeMod>().Logger;
        var after = Capture();
        if (before.Length != after.Length)
        {
            logger.Warn($"WWJ {label} incomplete snapshot; discard this event");
            return;
        }
        int changed = 0;
        for (int k = 0; k < after.Length; k++)
        {
            if (before[k] == after[k]) continue;
            logger.Info($"WWJ {label} before {before[k]}");
            logger.Info($"WWJ {label} after {after[k]}");
            changed++;
        }
        logger.Info($"WWJ {label} end changed={changed} watched={after.Length}");
    }
    private static void OnHitSwitch(On_Wiring.orig_HitSwitch orig, int i, int j)
    {
        // Always call the original exactly once. This observes the boundary of a
        // HitSwitch, not the internal order of individual HitWireSingle calls.
        bool record = Trace && Local && depth == 0 && Calls < 128;
        depth++;
        int seq = 0;
        bool changes = ChangesOnly;
        string[] before = Array.Empty<string>();
        try
        {
            if (record)
            {
                seq = ++Calls;
                try
                {
                    if (changes)
                    {
                        before = Capture();
                        ModContent.GetInstance<JunctionProbeMod>().Logger.Info($"WWJ {seq} begin switch=({i},{j}) watched={before.Length}");
                    }
                    else LogSnapshot($"{seq} before switch=({i},{j})");
                }
                catch (Exception e) { ModContent.GetInstance<JunctionProbeMod>().Logger.Warn($"WWJ sample failed: {e.Message}"); }
            }
            orig(i, j);
        }
        finally
        {
            depth--;
            if (record)
            {
                try
                {
                    if (changes) LogChanges($"{seq} switch=({i},{j})", before);
                    else LogSnapshot($"{seq} after switch=({i},{j})");
                }
                catch (Exception e) { ModContent.GetInstance<JunctionProbeMod>().Logger.Warn($"WWJ sample failed: {e.Message}"); }
                if (Calls >= 128)
                {
                    Trace = false;
                    ModContent.GetInstance<JunctionProbeMod>().Logger.Info("WWJ trace stopped: 128 outer switch calls reached.");
                }
            }
        }
    }
}
public sealed class JunctionProbeSystem : ModSystem
{
    public override void OnWorldLoad() => JunctionProbeMod.Reset();
    public override void OnWorldUnload() => JunctionProbeMod.Reset();
}
public sealed class JunctionProbeCommand : ModCommand
{
    public override CommandType Type => CommandType.World;
    public override string Command => "wwj";
    public override string Usage => "/wwj watch <x> <y> | watchbox <x1> <y1> <x2> <y2> | sample | clear | trace on|changes|off | status";
    public override string Description => "Watch tile frames around a vanilla dynamic junction fixture";
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (!JunctionProbeMod.Local) { caller.Reply("Use a local single-player backup world."); return; }
        if (args.Length == 0) { caller.Reply(Usage); return; }
        if ((args[0] == "watch" || args[0] == "watchbox" || args[0] == "box") && JunctionProbeMod.Trace)
        {
            caller.Reply("Stop tracing before changing the watch list: /wwj trace off"); return;
        }
        if ((args[0] == "watchbox" || args[0] == "box") && args.Length == 5 &&
            int.TryParse(args[1], out int x1) && int.TryParse(args[2], out int y1) &&
            int.TryParse(args[3], out int x2) && int.TryParse(args[4], out int y2))
        {
            int left = Math.Min(x1,x2), right = Math.Max(x1,x2);
            int top = Math.Min(y1,y2), bottom = Math.Max(y1,y2);
            if (!JunctionProbeMod.InBounds(left,top) || !JunctionProbeMod.InBounds(right,bottom))
            { caller.Reply("Box out of bounds; watch list unchanged."); return; }
            long width = (long)right - left + 1, height = (long)bottom - top + 1;
            if (width * height > JunctionProbeMod.WatchLimit)
            { caller.Reply($"Box exceeds {JunctionProbeMod.WatchLimit} tiles; watch list unchanged."); return; }
            var additions = new List<(int x, int y)>();
            var seen = new HashSet<(int x, int y)>(JunctionProbeMod.Watch);
            for (int row = top; row <= bottom; row++)
                for (int col = left; col <= right; col++)
                    if (seen.Add((col,row))) additions.Add((col,row));
            if (seen.Count > JunctionProbeMod.WatchLimit)
            { caller.Reply($"Combined watch list exceeds {JunctionProbeMod.WatchLimit} tiles; watch list unchanged."); return; }
            JunctionProbeMod.Watch.AddRange(additions);
            string message = $"Box ({left},{top}) to ({right},{bottom}): {width}x{height}, added={additions.Count}, watched={JunctionProbeMod.Watch.Count}.";
            ModContent.GetInstance<JunctionProbeMod>().Logger.Info($"WWJ {message}");
            caller.Reply(message); return;
        }
        if (args[0] == "watch" && args.Length == 3 && int.TryParse(args[1], out int x) && int.TryParse(args[2], out int y))
        {
            if (!JunctionProbeMod.InBounds(x,y)) { caller.Reply("Out of bounds."); return; }
            var p = (x,y);
            if (JunctionProbeMod.Watch.Contains(p)) { caller.Reply("Already watching."); return; }
            if (JunctionProbeMod.Watch.Count >= JunctionProbeMod.WatchLimit) { caller.Reply($"Watch limit: {JunctionProbeMod.WatchLimit}. Use /wwj clear."); return; }
            JunctionProbeMod.Watch.Add(p); caller.Reply(JunctionProbeMod.Sample(p)); return;
        }
        if (args.Length == 1 && args[0] == "sample")
        {
            JunctionProbeMod.LogSnapshot("manual");
            if (JunctionProbeMod.Watch.Count <= 32)
                foreach (var p in JunctionProbeMod.Watch) caller.Reply(JunctionProbeMod.Sample(p));
            else caller.Reply($"Sampled {JunctionProbeMod.Watch.Count} tiles. See client.log for WWJ lines.");
            return;
        }
        if (args.Length == 1 && args[0] == "clear") { JunctionProbeMod.Reset(); caller.Reply("Watch list cleared; trace off."); return; }
        if (args.Length == 1 && args[0] == "status") { caller.Reply($"watched={JunctionProbeMod.Watch.Count} trace={JunctionProbeMod.Trace} changesOnly={JunctionProbeMod.ChangesOnly} calls={JunctionProbeMod.Calls}/128"); return; }
        if (args.Length == 2 && args[0] == "trace" && (args[1] == "on" || args[1] == "off" || args[1] == "changes"))
        {
            if (args[1] == "off")
            { JunctionProbeMod.Trace = false; caller.Reply("Trace off."); return; }
            if (JunctionProbeMod.Watch.Count == 0)
            { caller.Reply("Add watched tiles first."); return; }
            JunctionProbeMod.Trace = false;
            JunctionProbeMod.ChangesOnly = args[1] == "changes";
            JunctionProbeMod.Calls = 0;
            if (JunctionProbeMod.ChangesOnly) JunctionProbeMod.LogSnapshot("baseline");
            JunctionProbeMod.Trace = true;
            caller.Reply($"Trace {args[1]} (up to 128 outer HitSwitch calls). See client.log for WWJ lines."); return;
        }
        caller.Reply(Usage);
    }
}
