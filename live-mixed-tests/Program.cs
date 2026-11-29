// SPDX-License-Identifier: GPL-3.0-only
// Actual shared runtime/Transport and live integration class on a stub tile map.
// The saved game remains private. Stub physical handlers are NOT Terraria proof.
using System.Diagnostics;
using WireWarp.Frontend.Shared;
using WireWarp.Frontend.Shared.Data;
using WireWarp.Frontend.Shared.Experimental;
using WireWarp.Frontend.Shared.Terraria;
using WireWarp.Frontend.tModLoader;
using Pos=(int x,int y);

static void Need(bool ok,string reason) {if(!ok)throw new InvalidDataException(reason);}
static void Reject(Action act) {try{act();}catch(InvalidDataException){return;}throw new Exception("Expected footprint rejection");}
var protectedCells=new HashSet<Pos>{(12,40)};
var lamp=new Tile{HasTile=true,type=93,frameY=-216};
Need(MixedPhysicalGuard.Footprint(OutputID.Lamps,(12,28),lamp)==new MixedPhysicalGuard.Area(12,40,1,3),"negative lamp origin");
Reject(()=>MixedPhysicalGuard.Check(OutputID.Lamps,(12,28),lamp,100,100,protectedCells));
lamp.frameY=-198;MixedPhysicalGuard.Check(OutputID.Lamps,(12,26),lamp,100,100,protectedCells);
var chimney=new Tile{HasTile=true,type=406,frameX=-18,frameY=-54};
Need(MixedPhysicalGuard.Footprint(OutputID.Chimney,(20,20),chimney)==new MixedPhysicalGuard.Area(21,20,3,3),"negative chimney modulo");
var lantern=new Tile{HasTile=true,type=42,frameY=-18};
Need(MixedPhysicalGuard.Footprint(OutputID.HangingLanterns,(5,5),lantern)==new MixedPhysicalGuard.Area(5,6,1,2),"negative lantern origin");
var monolith=new Tile{HasTile=true,type=480,frameX=-36,frameY=-54};
Need(MixedPhysicalGuard.Footprint(OutputID.Monoliths,(5,5),monolith)==new MixedPhysicalGuard.Area(7,8,2,3),"negative monolith origin");
Reject(()=>MixedPhysicalGuard.Check(OutputID.Monoliths,(99,99),monolith,100,100,protectedCells));
var timer=new Tile{HasTile=true,type=144};Reject(()=>MixedPhysicalGuard.Check(OutputID.Timers,(1,1),timer,100,100,protectedCells));
Console.WriteLine("PASS: signed frame-dependent footprint calculation, collision, bounds and unsupported output rejection.");
var fixedJunction=new Tile{HasTile=true,type=424,BlueWire=true,frameX=0,frameY=0};
Need(AutomaticDynamicDiscovery.Inspect(300,300,(_,_)=>fixedJunction).Mode==AutomaticDynamicDiscovery.Kind.Static,"large fixed network must retain V4.2 startup");
var candidateLantern=new Tile{HasTile=true,type=42,RedWire=true,frameX=0,frameY=0};
Need(AutomaticDynamicDiscovery.IsCandidate(candidateLantern,fixedJunction),"invalid paired frame must be classified, not silently frozen");
Need(AutomaticDynamicDiscovery.Inspect(20,20,(x,y)=>x==10&&y==9?candidateLantern:x==10&&y==10?fixedJunction:default).Mode==AutomaticDynamicDiscovery.Kind.Native,"unsupported module must fail closed");
Console.WriteLine("PASS: >65,536 fixed junctions are not dynamic seeds; malformed exact pair rejected.");
if(args.Length!=3&&!(args.Length==4&&args[3]=="--modules-only"))throw new ArgumentException("LiveMixed <private tile map> <macha directory> <python exe> [--modules-only]");
bool modulesOnly=args.Length==4;
using var r=new BinaryReader(File.OpenRead(args[0]));Need(r.ReadUInt32()==0x31544D57,"bad tile map");
int width=r.ReadInt32(),height=r.ReadInt32(),count=r.ReadInt32();Need(width>0&&height>0&&count>=0&&count<10000000,"bad map counts");
var tiles=new Dictionary<Pos,Tile>();
for(int i=0;i<count;i++) {
    int x=r.ReadInt32(),y=r.ReadInt32();ushort type=r.ReadUInt16();short fx=r.ReadInt16(),fy=r.ReadInt16();byte f=r.ReadByte();
    Need(x>=0&&x<width&&y>=0&&y<height&&(f&128)==0,"bad map cell");
    tiles.Add((x,y),new Tile{type=type,frameX=fx,frameY=fy,HasTile=(f&1)!=0,HasActuator=(f&2)!=0,IsActuated=(f&4)!=0,RedWire=(f&8)!=0,BlueWire=(f&16)!=0,GreenWire=(f&32)!=0,YellowWire=(f&64)!=0});
}
Need(r.BaseStream.Position==r.BaseStream.Length,"trailing tile bytes");
string macha=Path.GetFullPath(args[1]);string python=args[2];
void Run(string exe,params string[] argv) {
    var si=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=macha};foreach(var a in argv)si.ArgumentList.Add(a);
    using var p=Process.Start(si)??throw new Exception("could not launch "+exe);
    p.WaitForExit();Need(p.ExitCode==0,"build command failed: "+exe);
}
if(modulesOnly) {
    var regions=AutomaticDynamicDiscovery.Inspect(width,height,(x,y)=>tiles.TryGetValue((x,y),out var t)?t:default);
    Need(regions.Mode==AutomaticDynamicDiscovery.Kind.Region&&regions.Rejected==0,"cannot extract module-only fixture");
    var owned=regions.Regions.SelectMany(b=>b.Positions()).ToHashSet();
    tiles=tiles.Where(k=>owned.Contains(k.Key)).ToDictionary(k=>k.Key,k=>k.Value);
}
Access.Instance=new StubAccess(width,height,tiles,Path.Combine(macha,"stub.wld"));
var pairs=AutomaticDynamicDiscovery.FindPairs(width,height,Access.Instance.GetTile);
Need(pairs.Count>0,"no exact module pairs in test map");
Console.WriteLine($"Targeted JunctionGate pairs: {pairs.Count}");
using var mixed=LiveMixedWorld.Prepare();
string dir=mixed.DirectoryPath;
Run(python,"tools/compose_mixed_graph.py",Path.Combine(dir,"static"),Path.Combine(dir,"dynamic"),Path.Combine(dir,"combined"),"--ordinary-lanterns");
Run(python,"tools/generate_for_world.py",Path.Combine(dir,"combined.wwir"),"--mode","v4.1","--profiles",Path.Combine(macha,"profiles","live-test"));
Run("zig","build","--release=fast","--prefix","zig-out-mixed-test");
string pipe="WireWarpTest"+Guid.NewGuid().ToString("N");
var connect=Task.Run(()=>Transport.Open(pipe));
var wait=Stopwatch.StartNew();
while(!NativePipe.WaitNamedPipe(@"\\.\pipe\"+pipe,100)) {
    Need(!connect.IsFaulted&&wait.Elapsed.TotalSeconds<15,"ordinary pipe listen timeout");Thread.Sleep(10);
}
var start=new ProcessStartInfo(Path.Combine(macha,"zig-out-mixed-test","bin","macha.exe")){UseShellExecute=false,RedirectStandardError=true,RedirectStandardOutput=true,CreateNoWindow=true};
start.ArgumentList.Add("serve");start.ArgumentList.Add("--pipe");start.ArgumentList.Add(@"\\.\pipe\"+pipe);
using var backend=Process.Start(start)??throw new Exception("could not launch mixed backend");
var stderr=backend.StandardError.ReadToEndAsync();var stdout=backend.StandardOutput.ReadToEndAsync();
try {
    Need(connect.Wait(15000),"ordinary pipe startup timeout");
    mixed.Connect();Need(Transport.BackendMode==(modulesOnly?"junction-generic":"mixed-v4.1"),"unexpected backend mode");
    var inputs=IOGraph.Inputs.OrderBy(k=>k.Value.portId).ToArray();
    var dyn=inputs.Where(k=>k.Value.portId>=mixed.StaticInputCount).ToArray();
    Need(dyn.Length>0,"no dynamic inputs");
    // Find a runnable ordinary root, without blindly pulsing every possible
    // transmutation combination. Apply one ordinary pulse per drained frame.
    Pos? ordinaryRoot=null;
    foreach(var k in inputs.Where(k=>k.Value.portId<mixed.StaticInputCount&&k.Value.type==InputID.Switches)) {
        Need(Runtime.HitInput(k.Key.x,k.Key.y),"ordinary input not mapped");
        for(int tick=0;tick<4;tick++)Runtime.Tick();
        if(mixed.StaticActivations>0){ordinaryRoot=k.Key;break;}
    }
    Need(modulesOnly ? mixed.StaticInputCount==0 && mixed.StaticActivations==0 : mixed.StaticActivations>0,"ordinary input/output classification wrong");
    // Queue multiple dynamic ports into the actual asynchronous compact frames.
    // Repeat to cover alternate orientation transitions without full graph rebuild.
    foreach(int round in Enumerable.Range(0,4)) {
        if(round==0&&ordinaryRoot is {} root)Need(Runtime.HitInput(root.x,root.y),"interleaved ordinary input not mapped");
        foreach(var k in dyn)Need(Runtime.HitInput(k.Key.x,k.Key.y),"dynamic input not mapped");
        for(int tick=0;tick<4;tick++)Runtime.Tick();
    }
    Need(mixed.DynamicEvents==dyn.Length*4&&mixed.DynamicOutputs>0,"dynamic frame events lost");
    mixed.RequestCheck();Runtime.Tick();Need(mixed.DigestChecks==2,"mixed state digest not checked");
    Console.WriteLine("PASS: actual mixed live lifecycle on stub tiles, ordinary output application, interleaved multi-event async frames, compact/RLE decoder and backend state digest. "+mixed.Status);
    mixed.Dispose();Need(backend.WaitForExit(15000),"backend close timed out");
    string log=stderr.GetAwaiter().GetResult()+stdout.GetAwaiter().GetResult();Console.WriteLine(log);
    Need(backend.ExitCode==0&&log.Contains("JunctionGate session closed")&&log.Contains("frontend closed the connection"),"mixed backend did not close cleanly");
} finally {if(!backend.HasExited){backend.Kill();backend.WaitForExit();}}

sealed class StubAccess(int width,int height,Dictionary<Pos,Tile> tiles,string path):Access {
    public override string WorldPathName=>path;
    public override int MaxTilesX=>width;public override int MaxTilesY=>height;
    public override Tile GetTile(int x,int y)=>tiles.TryGetValue((x,y),out var t)?t:default;
    public override void SetTile(int x,int y,Tile tile)=>tiles[(x,y)]=tile;
    public override void SaveWorld(bool resetTime=false,bool useTemps=false,bool canBeSkipped=false)=>throw new InvalidOperationException("read-only saved world");
    public override void LoadWorld()=>throw new InvalidOperationException("read-only saved world");
    public override void Execute(InputID type,int port,int x,int y){var t=GetTile(x,y);t.frameY=(short)(t.frameY==0?18:0);SetTile(x,y,t);}
    public override void Execute(OutputID kind,int port,int x,int y) => Raw(kind,port,x,y);
    public override Action<int,int,int>? ResolveOutputHandler(OutputID type)=>LiveMixedWorld.Current is {} mixed?mixed.Wrap(type,(port,x,y)=>Raw(type,port,x,y)):(port,x,y)=>Raw(type,port,x,y);
    public override Action<int,int,int>? ResolveDeviceHandler(OutputID type)=>ResolveOutputHandler(type);
    private void Raw(OutputID kind,int port,int x,int y) {
        var t=GetTile(x,y);var a=MixedPhysicalGuard.Footprint(kind,(x,y),t);
        int chimneyDelta=kind==OutputID.Chimney?(GetTile(a.X,a.Y).frameY>=108?-108:54):0;
        for(int i=a.X;i<a.X+a.Width;i++)for(int j=a.Y;j<a.Y+a.Height;j++) {
            var v=GetTile(i,j);
            if(kind==OutputID.Torches)v.frameX=(short)(v.frameX<66?v.frameX+66:v.frameX-66);
            else if(kind is OutputID.HangingLanterns or OutputID.Lamps)v.frameX=(short)(v.frameX+(t.frameX>0?-18:18));
            else if(kind==OutputID.Chimney)v.frameY=(short)(v.frameY+chimneyDelta);
            else if(kind==OutputID.Monoliths&&v.HasTile&&v.type==480)v.frameY=(short)(v.frameY+(v.frameY<54?54:-54));
            else if(kind==OutputID.Campfires&&v.HasTile&&v.type==215)v.frameY=(short)(v.frameY+(v.frameY<36?36:-36));
            SetTile(i,j,v);
        }
    }
    public override void Tick(){}public override void Reset(){}public override void Status(string m){}public override void Notify(string m)=>Console.WriteLine(m);
}

static class NativePipe {
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
    [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    internal static extern bool WaitNamedPipe(string name,uint timeout);
}
