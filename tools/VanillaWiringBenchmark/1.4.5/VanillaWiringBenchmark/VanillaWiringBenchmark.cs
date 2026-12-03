// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace VanillaWiringBenchmark;

public sealed class VanillaWiringBenchmarkMod : Mod
{
    public override void Load()
    {
        On_Wiring.HitSwitch += Bench.HitSwitch;
        On_Wiring.ToggleCampFire += LegacyCampfire.Toggle;
    }
    public override void Unload()
    {
        On_Wiring.HitSwitch -= Bench.HitSwitch;
        On_Wiring.ToggleCampFire -= LegacyCampfire.Toggle;
        OutputProbe.Cancel("mod unloaded");
        Bench.Cancel("mod unloaded");
    }
}

public sealed class BenchmarkSystem : ModSystem
{
    public override void OnWorldLoad() { Bench.ResetWorld(); OutputProbe.Reset(); }
    public override void OnWorldUnload()
    {
        OutputProbe.Cancel("world unloaded");
        Bench.Cancel("world unloaded");
        Bench.ResetWorld();
    }
    public override void PostUpdateEverything() { Bench.Update(); OutputProbe.Update(); }
}

public sealed class BenchmarkCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "vb";
    public override string Usage => "/vb help | arm [x y] | pulse x y [count] | status | cancel | campfire [native|legacy] | capture x y w h | measure x y";
    public override string Description => "Measure native wiring or observed display completion";
    public override void Action(CommandCaller caller, string input, string[] args)
    {
        try
        {
            switch (args.Length == 0 ? "help" : args[0].ToLowerInvariant())
            {
                case "help":
                    caller.Reply(Usage);
                    caller.Reply("/vb campfire legacy opts into historical campfire frame behavior; native is default. Select before any benchmark activation.");
                    caller.Reply("Native /vb arm, /vb pulse and /vb capture require other mods disabled. /vb measure also permits WireWarp alone.");
                    caller.Reply($"Capture the correct display with /vb capture x y w h (up to {OutputProbe.MaxOutputTiles} tiles), restore initial state, then /vb measure x y.");
                    caller.Reply("/vb pulse x y [count] schedules 1-5 native activations, each separated by at least 5 seconds. First pulse after 5 seconds. /vb cancel only between calls.");
                    break;
                case "status" when args.Length == 1: caller.Reply(Bench.Status); caller.Reply(LegacyCampfire.Status); caller.Reply(OutputProbe.Status); break;
                case "campfire" when args.Length == 1: caller.Reply(LegacyCampfire.Status); break;
                case "campfire" when args.Length == 2 && (args[1] == "native" || args[1] == "legacy"):
                    Bench.SetCampfire(args[1] == "legacy"); caller.Reply(LegacyCampfire.Status); break;
                case "cancel" when args.Length == 1: OutputProbe.Cancel("user cancelled"); Bench.Cancel("user cancelled"); caller.Reply(Bench.Status); break;
                case "capture" when args.Length == 5: OutputProbe.Capture(Parse(args[1]), Parse(args[2]), Parse(args[3]), Parse(args[4])); break;
                case "measure" when args.Length == 3: OutputProbe.Start(Parse(args[1]), Parse(args[2])); break;
                case "arm" when args.Length == 1: Bench.Start(null, null, 1, false); caller.Reply(Bench.Status); break;
                case "arm" when args.Length == 3: Bench.Start(Parse(args[1]), Parse(args[2]), 1, false); caller.Reply(Bench.Status); break;
                case "pulse" when args.Length == 3 || args.Length == 4:
                    Bench.Start(Parse(args[1]), Parse(args[2]), args.Length == 4 ? Parse(args[3]) : 1, true);
                    caller.Reply(Bench.Status); break;
                default: caller.Reply(Usage); break;
            }
        }
        catch (Exception ex) { caller.Reply("VB: " + ex.Message); }
    }
    private static int Parse(string s) => int.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);
}

internal static class Bench
{
    private const int GapSeconds = 5;
    private static string? dir;
    private static int? targetX, targetY;
    private static int remaining, index;
    private static bool scheduled, measuring, issuing, sessionStarted;
    private static long due;
    private static string last = "No benchmark yet.";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };
    internal static bool Busy => remaining > 0 || measuring;
    internal static string Status => remaining > 0
        ? $"VB {(scheduled ? "scheduled" : "armed")}: {remaining} remaining; {(targetX.HasValue ? $"tile ({targetX},{targetY})" : "next wired switch/lever")}. Output: {dir}"
        : last;

    internal static void Notify(string message)
    {
        ModContent.GetInstance<VanillaWiringBenchmarkMod>().Logger.Info(message);
        if (!Main.gameMenu && Main.netMode == NetmodeID.SinglePlayer) Main.NewText(message);
    }

    private static void CheckEnvironment()
    {
        if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.ActiveWorldFileData.IsCloudSave)
            throw new InvalidOperationException("Use a local single-player backup world (not Steam Cloud).");
        var others = ModLoader.Mods.Where(m => m.Name != "ModLoader" && m.Name != "VanillaWiringBenchmark").Select(m => m.Name).ToArray();
        if (others.Length != 0) throw new InvalidOperationException("Native-only test: disable other mods first: " + string.Join(", ", others));
    }

    internal static void ResetWorld()
    {
        dir = null; targetX = targetY = null;
        remaining = index = 0; scheduled = measuring = issuing = sessionStarted = false;
        last = "No benchmark yet.";
        LegacyCampfire.Reset();
    }

    internal static void SetCampfire(bool legacy)
    {
        CheckEnvironment();
        if (legacy == LegacyCampfire.Enabled) return;
        if (sessionStarted || Busy || OutputProbe.Busy || !LegacyCampfire.TrySet(legacy))
            throw new InvalidOperationException("Reload an untouched backup before changing campfire mode.");
    }

    internal static bool Eligible(int x, int y)
    {
        if (x < 2 || y < 2 || x >= Main.maxTilesX - 2 || y >= Main.maxTilesY - 2) return false;
        var t = Main.tile[x,y];
        return t.HasTile && !t.IsActuated && (t.TileType == 136 || t.TileType == 132) &&
            (t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire);
    }

    private static object TileSnapshot(int x,int y)
    {
        var t=Main.tile[x,y];
        return new { x, y, active=t.HasTile, type=t.TileType, frame_x=t.TileFrameX, frame_y=t.TileFrameY,
            red=t.RedWire, blue=t.BlueWire, green=t.GreenWire, yellow=t.YellowWire, actuated=t.IsActuated };
    }

    private static Process? TryGetProcess()
    {
        try { return Process.GetCurrentProcess(); } catch { return null; }
    }

    internal static string HashFile(string path)
    {
        using var stream = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    internal static void Start(int? x,int? y,int count,bool auto)
    {
        if (Busy || OutputProbe.Busy) throw new InvalidOperationException("Benchmark already active. /vb cancel first.");
        CheckEnvironment();
        if (count < 1 || count > 5) throw new ArgumentOutOfRangeException(nameof(count),"Use 1-5 events; start with one on a large world.");
        if (x.HasValue != y.HasValue || (x.HasValue && !Eligible(x.Value,y!.Value)))
            throw new InvalidOperationException("Target must be a wired, active vanilla switch (136) or lever (132) tile, inside the world.");
        if (auto && !x.HasValue) throw new InvalidOperationException("Coordinates required.");
        string worldPath = Main.worldPathName;
        if (string.IsNullOrEmpty(worldPath) || !File.Exists(worldPath)) throw new InvalidOperationException("Save the local backup before benchmarking.");
        string hash = HashFile(worldPath); // Outside the measured call. Hash of saved file, not live state.
        string twld = Path.ChangeExtension(worldPath,".twld");
        string? overlay = File.Exists(twld) ? HashFile(twld) : null;
        string folder = Path.Combine(Path.GetDirectoryName(worldPath)!,"Vanilla-Wiring-Benchmarks",$"{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        WriteDurable(Path.Combine(folder,"session.json"),JsonSerializer.Serialize(new {
            schema=1, tool="VanillaWiringBenchmark", tool_version="0.2.0", engine="terraria-native", campfire=LegacyCampfire.Name,
            mechanics=LegacyCampfire.Enabled?"native wiring with opt-in legacy campfire toggle override":"unmodified native wiring mechanics",
            method="synchronous Wiring.HitSwitch wall time; not backend-only time, not FPS or delayed effects",
            utc=DateTime.UtcNow.ToString("O"), world_file=Path.GetFileName(worldPath), saved_wld_sha256=hash, saved_twld_sha256=overlay,
            width=Main.maxTilesX,height=Main.maxTilesY, requested_events=count, mode=auto?"scheduled":"manual", target_x=x,target_y=y,
            game_assembly=typeof(Main).Assembly.FullName, mods=ModLoader.Mods.Select(m=>new { name=m.Name,version=m.Version.ToString() }).ToArray(),
            os=Environment.OSVersion.ToString(), logical_processors=Environment.ProcessorCount, stopwatch_frequency=Stopwatch.Frequency,
            note="File hashes identify saved files, not in-memory tile state. Stop clocks and restore identical copies between engines."
        },new JsonSerializerOptions{WriteIndented=true})+"\n",false);
        sessionStarted=true; dir=folder; targetX=x; targetY=y; remaining=count; index=0; scheduled=auto; issuing=false;
        due=Stopwatch.GetTimestamp()+GapSeconds*Stopwatch.Frequency;
        last="VB ready.";
        Notify(auto ? "VB: first native activation in 5 seconds. It may freeze the game for minutes; do not force close." : "VB: armed. Activate the intended switch once. The game may freeze for minutes.");
    }

    internal static void WriteDurable(string path,string text,bool append)
    {
        using var f=new FileStream(path,append?FileMode.Append:FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        byte[] bytes=Encoding.UTF8.GetBytes(text);
        f.Write(bytes,0,bytes.Length);
        f.Flush(true);
    }
    private static void Journal(object record)
    {
        if(dir==null) throw new InvalidOperationException("Missing benchmark directory.");
        WriteDurable(Path.Combine(dir,"events.jsonl"),JsonSerializer.Serialize(record,JsonOptions)+"\n",true);
    }

    internal static void HitSwitch(On_Wiring.orig_HitSwitch orig,int x,int y)
    {
        if (remaining==0 || measuring || (scheduled && !issuing) ||
            (targetX.HasValue && (targetX.Value!=x || targetY!.Value!=y)) || !Eligible(x,y))
        { orig(x,y); return; }
        // Native traversal remains unchanged; optional legacy campfire hook affects only device toggles.
        int id=++index;
        object before=TileSnapshot(x,y);
        try
        {
            Journal(new { kind="started", event_id=id, utc=DateTime.UtcNow.ToString("O"), x,y, before, campfire=LegacyCampfire.Name });
        }
        catch(Exception ex)
        {
            Cancel("cannot write start record: "+ex.Message);
            // Never swallow a real manual gameplay activation due to a logging failure.
            // Scheduled calls were made by this utility and can safely be skipped.
            if(!issuing) orig(x,y);
            return;
        }
        measuring=true;
        try
        {
            using var proc=TryGetProcess();
            double? cpuBefore=null;
            try { if(proc!=null) cpuBefore=proc.TotalProcessorTime.TotalMilliseconds; } catch { /* Optional telemetry. */ }
            int g0=GC.CollectionCount(0),g1=GC.CollectionCount(1),g2=GC.CollectionCount(2);
            long a0=GC.GetTotalAllocatedBytes(false);
            long c0=LegacyCampfire.Calls, l0=LegacyCampfire.Applied, b0=LegacyCampfire.BoundsRejected;
            long t0=Stopwatch.GetTimestamp();
            Exception? failure=null;
            try { orig(x,y); }
            catch(Exception ex) { failure=ex; throw; }
            finally
            {
                long t1=Stopwatch.GetTimestamp(); // immediately after native return/throw
                double ms=Stopwatch.GetElapsedTime(t0,t1).TotalMilliseconds;
                try
                {
                    double? cpu=null;
                    try { if(proc!=null && cpuBefore.HasValue) { proc.Refresh(); cpu=proc.TotalProcessorTime.TotalMilliseconds-cpuBefore.Value; } } catch { /* Optional telemetry. */ }
                    Journal(new { kind=failure==null?"completed":"failed",event_id=id,utc=DateTime.UtcNow.ToString("O"),x,y,
                        native_wall_ms=ms,game_process_cpu_ms=cpu,managed_allocated_bytes=GC.GetTotalAllocatedBytes(false)-a0,
                        gc0=GC.CollectionCount(0)-g0,gc1=GC.CollectionCount(1)-g1,gc2=GC.CollectionCount(2)-g2,
                        campfire=LegacyCampfire.Name, campfire_calls=LegacyCampfire.Calls-c0, legacy_campfire_applied=LegacyCampfire.Applied-l0,
                        campfire_bounds_rejected=LegacyCampfire.BoundsRejected-b0, after=TileSnapshot(x,y), error=failure?.ToString() });
                    last=$"VB event {id} at ({x},{y}): {ms:F3} ms ({ms/1000:F3} s) native call; {(failure==null?"completed":"failed")}. Saved: {dir}";
                    Notify(last);
                    Notify($"VB: campfire={LegacyCampfire.Name} calls={LegacyCampfire.Calls-c0} legacyApplied={LegacyCampfire.Applied-l0} boundsRejected={LegacyCampfire.BoundsRejected-b0}");
                    remaining=failure==null?remaining-1:0;
                    if(remaining>0) due=Stopwatch.GetTimestamp()+GapSeconds*Stopwatch.Frequency;
                }
                catch(Exception ex) { Cancel("cannot export completion: "+ex.Message); }
            }
        }
        finally { measuring=false; }
    }

    internal static void Update()
    {
        if(!scheduled || remaining<=0 || measuring || Stopwatch.GetTimestamp()<due) return;
        try
        {
            CheckEnvironment();
            int x=targetX!.Value,y=targetY!.Value;
            if(!Eligible(x,y)) { Cancel("target is no longer a wired switch/lever"); return; }
            int old=index;
            issuing=true;
            try { Wiring.HitSwitch(x,y); }
            finally { issuing=false; }
            if(index==old) Cancel("native hook did not observe scheduled activation");
        }
        catch(Exception ex) { Cancel("scheduled activation failed: "+ex.Message); ModContent.GetInstance<VanillaWiringBenchmarkMod>().Logger.Error(ex.ToString()); }
    }

    internal static void Cancel(string reason)
    {
        if(remaining<=0 && !measuring) return;
        remaining=0; scheduled=false;
        last=$"VB stopped: {reason}. Saved: {dir}";
        try { Journal(new {kind="cancelled",utc=DateTime.UtcNow.ToString("O"),reason}); }
        catch { /* A start record remains useful even if later I/O fails. */ }
        try { Notify(last); } catch { }
    }
}
