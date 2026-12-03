// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace VanillaWiringBenchmark;

// Output-observation harness. No WireWarp internals or hooks are required.
internal static class OutputProbe
{
    internal const int MaxOutputTiles = 16384;
    private sealed class Reference
    {
        public Reference() { }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int WorldWidth { get; set; }
        public int WorldHeight { get; set; }
        public string CaptureCampfire { get; set; } = "";
        public string Digest { get; set; } = "";
        public string SavedWorldHash { get; set; } = "";
    }
    private static Reference? expected;
    private static string? dir;
    private static int x, y, stableSamples;
    private static long due, start, returnAt, firstMatch;
    private static bool scheduled, active;
    private static string status = "No output benchmark yet.";
    internal static bool Busy => scheduled || active;
    internal static string Status => status;
    private static string Root => Path.Combine(Path.GetDirectoryName(Main.worldPathName)!, "Vanilla-Wiring-Benchmarks");
    private static double Ms(long a, long b) => (b-a)*1000.0/Stopwatch.Frequency;
    private static string Engine(bool nativeOnly = false)
    {
        if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.ActiveWorldFileData.IsCloudSave || !File.Exists(Main.worldPathName))
            throw new InvalidOperationException("Use a saved local single-player backup.");
        var others = ModLoader.Mods.Where(m => m.Name != "ModLoader" && m.Name != "VanillaWiringBenchmark").ToArray();
        if (others.Length == 0) return "terraria-native";
        if (!nativeOnly && others.Length == 1 && string.Equals(others[0].Name,"WireWarp",StringComparison.OrdinalIgnoreCase))
            return "WireWarp " + others[0].Version;
        throw new InvalidOperationException(nativeOnly ? "Capture the reference with WireWarp and other mods disabled." : "Enable only the benchmark and, optionally, WireWarp.");
    }
    private static void Validate(Reference r)
    {
        if(r.Width<=0 || r.Height<=0 || (long)r.Width*r.Height>MaxOutputTiles || r.X<0 || r.Y<0 || (long)r.X+r.Width>Main.maxTilesX || (long)r.Y+r.Height>Main.maxTilesY || r.WorldWidth!=Main.maxTilesX || r.WorldHeight!=Main.maxTilesY)
            throw new InvalidOperationException($"Output region must fit the same world dimensions and contain 1–{MaxOutputTiles} tiles.");
    }
    private static string Digest(Reference r)
    {
        // Only active/type and sprite frames, not cosmetic wall/paint or volatile block framing.
        // Intended for an output rectangle of wire bulbs / frame-important tiles.
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
        for(int j=r.Y;j<r.Y+r.Height;j++) for(int i=r.X;i<r.X+r.Width;i++)
        {
            Tile t=Main.tile[i,j];
            writer.Write(t.HasTile);
            if(t.HasTile) { writer.Write(t.TileType); writer.Write(t.TileFrameX); writer.Write(t.TileFrameY); writer.Write(t.IsActuated); }
        }
        return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }
    internal static void Capture(int ox,int oy,int w,int h)
    {
        if(Busy || Bench.Busy) throw new InvalidOperationException("Finish or cancel the active benchmark first.");
        Engine(true);
        var r=new Reference{X=ox,Y=oy,Width=w,Height=h,WorldWidth=Main.maxTilesX,WorldHeight=Main.maxTilesY,SavedWorldHash=Bench.HashFile(Main.worldPathName),CaptureCampfire=LegacyCampfire.Name};
        Validate(r); r.Digest=Digest(r);
        Directory.CreateDirectory(Root);
        string path=Path.Combine(Root,"expected-output.json");
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        Bench.WriteDurable(temp,JsonSerializer.Serialize(r,new JsonSerializerOptions{WriteIndented=true})+"\n",false);
        File.Move(temp,path,true);
        Bench.Notify("VB expected output saved: "+path+". Restore the untouched initial world before /vb measure.");
    }
    internal static void Start(int sx,int sy)
    {
        if(Busy || Bench.Busy) throw new InvalidOperationException("Benchmark already active.");
        string engine=Engine();
        if(!Bench.Eligible(sx,sy)) throw new InvalidOperationException("Select a wired active switch/lever.");
        string path=Path.Combine(Root,"expected-output.json");
        var r=JsonSerializer.Deserialize<Reference>(File.ReadAllText(path)) ?? throw new InvalidOperationException("Capture a native reference first.");
        Validate(r);
        if(r.CaptureCampfire != "native" && r.CaptureCampfire != "legacy-1.4.4.9")
            throw new InvalidOperationException("Capture a new reference in this 1.4.5+ build first.");
        if(engine == "terraria-native" && r.CaptureCampfire != LegacyCampfire.Name)
            throw new InvalidOperationException("Select the same /vb campfire mode used to capture the reference.");
        if(engine != "terraria-native" && LegacyCampfire.Enabled)
            throw new InvalidOperationException("Reload with benchmark campfires native; configure WireWarp's own campfire mode separately.");
        if(r.Digest.Length!=64) throw new InvalidOperationException("Invalid reference digest.");
        if(Digest(r)==r.Digest) throw new InvalidOperationException("Output already matches reference. Restore the untouched initial world or choose a changing frame.");
        expected=r; x=sx; y=sy; dir=Path.Combine(Root,"output-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+"-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Bench.WriteDurable(Path.Combine(dir,"session.json"),JsonSerializer.Serialize(new {schema=1,engine,method="input call to first observed matching output rectangle; two subsequent update checks for stability; not full backend drain",campfire=LegacyCampfire.Name,reference_campfire=r.CaptureCampfire,wirewarp_campfire_note="For WireWarp, select and verify matching mechanics with its own command; the benchmark cannot verify its internal mode.",build="dev-1.4.5-output-probe",x,y,expected=r,saved_wld_sha256=Bench.HashFile(Main.worldPathName),game_assembly=typeof(Main).Assembly.FullName,mods=ModLoader.Mods.Select(m=>new{name=m.Name,version=m.Version.ToString()}).ToArray(),utc=DateTime.UtcNow.ToString("O")},new JsonSerializerOptions{WriteIndented=true})+"\n",false);
        due=Stopwatch.GetTimestamp()+5*Stopwatch.Frequency; scheduled=true;
        status="VB output measurement scheduled in 5 seconds: "+dir; Bench.Notify(status);
    }
    private static void Journal(object o) => Bench.WriteDurable(Path.Combine(dir!,"output-events.jsonl"),JsonSerializer.Serialize(o)+"\n",true);
    internal static void Update()
    {
        if(!Busy) return;
        try
        {
            if(scheduled)
            {
                if(Stopwatch.GetTimestamp()<due) return;
                Engine();
                if(!Bench.Eligible(x,y)) { Cancel("input no longer eligible"); return; }
                string before=Digest(expected!);
                if(before==expected!.Digest) { Cancel("output matched before input"); return; }
                Journal(new{kind="started",utc=DateTime.UtcNow.ToString("O"),x,y,before_digest=before,expected_digest=expected.Digest});
                scheduled=false; active=true; stableSamples=0; firstMatch=0; returnAt=0;
                start=Stopwatch.GetTimestamp();
                Wiring.HitSwitch(x,y); // Actual currently installed wiring engine, including WireWarp hooks.
                returnAt=Stopwatch.GetTimestamp();
                // Observe immediately on return for synchronous engines. Later observations run each update.
            }
            if(active)
            {
                bool match=Digest(expected!)==expected!.Digest;
                long now=Stopwatch.GetTimestamp();
                if(match)
                {
                    if(stableSamples==0) firstMatch=now;
                    stableSamples++;
                    if(stableSamples>=3)
                    {
                        Journal(new{kind="completed",utc=DateTime.UtcNow.ToString("O"),input_call_ms=Ms(start,returnAt),observed_output_ms=Ms(start,firstMatch),confirmed_ms=Ms(start,now),matching_samples=stableSamples,output_digest=expected.Digest});
                        active=false; status=$"VB matched output: {Ms(start,firstMatch):F3} ms (input call {Ms(start,returnAt):F3} ms). Saved: {dir}"; Bench.Notify(status); return;
                    }
                }
                else { stableSamples=0; firstMatch=0; }
                if(now-returnAt>=60L*Stopwatch.Frequency) Cancel("output did not remain matched within 60 seconds after input returned");
            }
        }
        catch(Exception ex) { Cancel("output probe failed: "+ex.Message); }
    }
    internal static void Cancel(string reason)
    {
        if(!Busy) return;
        scheduled=active=false;
        try { Journal(new{kind="incomplete",utc=DateTime.UtcNow.ToString("O"),reason}); } catch { }
        status="VB output benchmark stopped: "+reason+". Saved: "+dir;
        try { Bench.Notify(status); } catch { }
    }
    internal static void Reset() { scheduled=active=false; expected=null; dir=null; status="No output benchmark yet."; }
}
