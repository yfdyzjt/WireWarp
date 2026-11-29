// SPDX-License-Identifier: GPL-3.0-only
using System.Security.Cryptography;
using System.Text;
using WireWarp.Frontend.Shared;
using WireWarp.Frontend.Shared.Data;
using WireWarp.Frontend.Shared.Experimental;
using WireWarp.Frontend.Shared.File;
using TileState=WireWarp.Frontend.Shared.Terraria.Tile;
using Pos=(int x,int y);
namespace WireWarp.Frontend.tModLoader;

// Single live graph, normal async frame pipeline. No world snapshots or graph
// regeneration during execution. Guarded candidate for independent components;
// interacting gate->dynamic routes are deliberately not authorized.
internal sealed class LiveMixedWorld : IDisposable {
    internal static LiveMixedWorld? Current {get;private set;}
    internal string DirectoryPath {get;}
    private readonly MixedWorldPartition partition;
    private readonly byte[] initialHash, combinedHash;
    private readonly Dictionary<Pos,(int portId,InputID type)> staticInputs;
    private readonly Dictionary<int,(Pos pos,OutputID type)> staticOutputs;
    private readonly HashSet<Pos> protectedCells;
    private readonly Dictionary<Pos,TileState> expected, staticTopology;
    private bool disposed;
    private readonly List<int> sentDynamic=[], expectedOutputs=[];
    private bool digestRequested;
    private long dynamicEvents,dynamicOutputs,staticEvents,staticActivations,digestChecks;
    internal int StaticInputCount=>staticInputs.Count;
    internal long StaticActivations=>staticActivations;
    internal long DynamicEvents=>dynamicEvents;
    internal long DynamicOutputs=>dynamicOutputs;
    internal long DigestChecks=>digestChecks;
    internal string Status => $"mixed guardedStaticCells={staticTopology.Count} dynamicInputs={partition.Dynamic.Inputs.Length} junctions={partition.Dynamic.Junctions.Length} staticInputs={staticInputs.Count} dynamicEvents={dynamicEvents} dynamicOutputs={dynamicOutputs} staticEvents={staticEvents} staticOutputs={staticActivations} digestChecks={digestChecks}; {Runtime.DiagnosticStatus()} {Runtime.FrontendStatus}";
    private static void Need(bool ok,string text){if(!ok)throw new InvalidDataException(text);}
    private LiveMixedWorld(string dir,MixedWorldPartition p,byte[] hash,byte[] combined,
        Dictionary<Pos,(int portId,InputID type)> inputs,Dictionary<int,(Pos pos,OutputID type)> outputs,HashSet<Pos> protect,Dictionary<Pos,TileState> staticGuard) {
        DirectoryPath=dir;partition=p;initialHash=hash;combinedHash=combined;staticInputs=inputs;staticOutputs=outputs;protectedCells=protect;staticTopology=staticGuard;
        expected=p.Owned.ToDictionary(x=>x,x=>Access.Instance.GetTile(x.x,x.y));
    }
    internal static LiveMixedWorld Prepare(AutomaticDynamicDiscovery.Result? selection=null) {
        var live=Access.Instance;
        var p=MixedWorldPartition.Create(live.MaxTilesX,live.MaxTilesY,live.GetTile,selection??AutomaticDynamicDiscovery.Inspect(live.MaxTilesX,live.MaxTilesY,live.GetTile));
        var hash=global::WireWarp.Frontend.Shared.Conversion.Hash.Execute();
        string dir=Path.Combine(Path.GetTempPath(),$"WireWarp-mixed-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try {
            var d=p.Dynamic.Export();
            File.WriteAllBytes(Path.Combine(dir,"dynamic.wwir"),d.graph);File.WriteAllBytes(Path.Combine(dir,"dynamic.wwio"),d.io);File.WriteAllBytes(Path.Combine(dir,"dynamic.wwdp"),d.program);
            Dictionary<Pos,(int portId,InputID type)> inputs;
            Dictionary<int,(Pos pos,OutputID type)> outputs;
            var protect=new HashSet<Pos>(p.Owned);
            // Existing ordinary wire cells and their adjacent cells are
            // guarded per frame, not per pulse. This candidate bounds memory
            // and checking cost; larger worlds remain on the old path.
            var staticGuard=new Dictionary<Pos,TileState>();
            void Guard(int x,int y) {
                if(x<0||y<0||x>=live.MaxTilesX||y>=live.MaxTilesY||p.Owned.Contains((x,y)))return;
                staticGuard.TryAdd((x,y),live.GetTile(x,y));
                if(staticGuard.Count>500000)throw new InvalidDataException("Mixed static topology guard exceeds candidate budget");
            }
            for(int x=0;x<live.MaxTilesX;x++)for(int y=0;y<live.MaxTilesY;y++) {
                if(p.Owned.Contains((x,y)))continue;
                var t=live.GetTile(x,y);
                if(!DynamicRoute.HasWire(t))continue;
                if(t.HasTile&&t.type==424)protect.Add((x,y));
                Guard(x,y);Guard(x-1,y);Guard(x+1,y);Guard(x,y-1);Guard(x,y+1);
            }
            try {
                Access.Instance=new ExportAccess(live,p,Path.Combine(dir,"static.wld"));
                var h=global::WireWarp.Frontend.Shared.Conversion.Hash.Execute();
                WiringGraph.Build();WiringGraph.SetHash(h);IOGraph.Build();
                inputs=IOGraph.Inputs.ToDictionary(k=>k.Key,k=>k.Value);outputs=IOGraph.Outputs.ToDictionary(k=>k.Key,k=>k.Value);
                Need(inputs.Values.Select(v=>v.portId).OrderBy(i=>i).SequenceEqual(Enumerable.Range(0,inputs.Count)),"Ordinary multi-tile input aliases not supported");
                Need(outputs.Keys.OrderBy(i=>i).SequenceEqual(Enumerable.Range(0,outputs.Count)),"Nonsequential ordinary outputs");
                Need(!inputs.Keys.Any(p.Owned.Contains)&&!outputs.Values.Any(v=>p.Owned.Contains(v.pos)),"Static I/O overlaps guarded region");
                Need(!IOGraph.GatePos.Values.Any(p.Owned.Contains)&&!IOGraph.LampPos.Values.Any(p.Owned.Contains),"Static gates/lamps overlap guarded region");
                protect.UnionWith(IOGraph.GatePos.Values);protect.UnionWith(IOGraph.LampPos.Values);
                foreach(var pos in IOGraph.GatePos.Values.Concat(IOGraph.LampPos.Values))Guard(pos.x,pos.y);
                Need(IOExtra.Teleporter.Count==0&&IOExtra.Pumps.Count==0&&IOExtra.WireBulb.Count==0,"Unsupported ordinary IO extras");
                foreach(var (pos,entry) in inputs) {
                    var tile=live.GetTile(pos.x,pos.y);
                    Need((entry.type==InputID.Switches&&tile.HasTile&&tile.type==136)||(entry.type==InputID.Timers&&tile.HasTile&&tile.type==144&&tile.frameY==0),$"Unsupported ordinary input {entry.type} at {pos}; active timers require a fresh idle world");
                }
                foreach(var v in outputs.Values) MixedPhysicalGuard.Check(v.type,v.pos,live.GetTile(v.pos.x,v.pos.y),live.MaxTilesX,live.MaxTilesY,protect);
                WiringFile.Save();IOFile.Save();
            } finally {Access.Instance=live;WiringGraph.Clean();IOGraph.Clean();}
            // Independently calculate the composer's embedded identity from
            // precisely these exports. Do not accept an unrelated combined map.
            using var id=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            id.AppendData(Encoding.ASCII.GetBytes("WireWarp-composed-v1\0"));
            foreach(string name in new[]{"static.wwir","static.wwio","dynamic.wwir","dynamic.wwio","dynamic.wwdp"})id.AppendData(SHA256.HashData(File.ReadAllBytes(Path.Combine(dir,name))));
            return new(dir,p,hash,id.GetHashAndReset(),inputs,outputs,protect,staticGuard);
        } catch {try{Directory.Delete(dir,true);}catch{}throw;}
    }
    internal void Connect() {
        // Native world is allowed to run while Setup builds. If any relevant
        // tile changed, reject this export rather than initialize stale state.
        Need(global::WireWarp.Frontend.Shared.Conversion.Hash.Execute().AsSpan().SequenceEqual(initialHash),"World changed during Setup; close and reload before reconnecting");
        CheckBoundary();
        Current=this;
        Runtime.StartupPreparedMixed(combinedHash,Path.Combine(DirectoryPath,"combined.wwir"),()=>{
            IOFile.LoadFrom(Path.Combine(DirectoryPath,"combined.wwio"));
            Need(IOGraph.Hash.Span.SequenceEqual(combinedHash),"Combined IO identity differs from prepared exports");
            Need(IOGraph.Inputs.Count==staticInputs.Count+partition.Dynamic.Inputs.Length&&IOGraph.Outputs.Count==staticOutputs.Count+partition.Dynamic.Outputs.Length,"Combined map count mismatch");
            foreach(var kv in staticInputs)Need(IOGraph.Inputs.TryGetValue(kv.Key,out var originalInput)&&originalInput==kv.Value,"Static input remap mismatch");
            foreach(var kv in staticOutputs)Need(IOGraph.Outputs.TryGetValue(kv.Key,out var originalOutput)&&originalOutput==kv.Value,"Static output remap mismatch");
            for(int i=0;i<partition.Dynamic.Inputs.Length;i++)Need(IOGraph.Inputs.TryGetValue(partition.Dynamic.Inputs[i],out var input)&&input==(staticInputs.Count+i,InputID.Switches),"Dynamic input remap mismatch");
            for(int i=0;i<partition.Dynamic.Outputs.Length;i++)Need(IOGraph.Outputs.TryGetValue(staticOutputs.Count+i,out var output)&&output==(partition.Dynamic.Outputs[i],partition.Dynamic.IsLantern(i)?OutputID.HangingLanterns:OutputID.Torches),"Dynamic output remap mismatch");
        });
        VerifyDigest();
        Runtime.MixedBeforeTick=CheckTopology;
        Runtime.MixedBeforeApply=BeforeApply;
        Runtime.MixedAfterApply=AfterApply;
        Runtime.MixedBeforeSend=BeforeSend;
        Runtime.MixedBeforeInput=BeforeInput;
        Runtime.MixedAfterInput=AfterInput;
    }
    private void CheckTopology() {
        CheckBoundary();
        foreach(var (p,t) in staticTopology)if(!DynamicRoute.SameTopology(t,Access.Instance.GetTile(p.x,p.y)))throw new InvalidDataException($"Ordinary wiring topology drift at {p}");
    }
    private void CheckBoundary() {
        foreach(var (p,t) in expected)if(!DynamicRoute.SameState(t,Access.Instance.GetTile(p.x,p.y)))throw new InvalidDataException($"Dynamic physical state/topology drift at {p}");
    }
    private void VerifyDigest() {
        Need(Transport.MixedDigest().AsSpan().SequenceEqual(SHA256.HashData(partition.Dynamic.States(expected))),"Mixed backend junction digest mismatch");
        digestChecks++;
    }
    internal string RequestCheck(){digestRequested=true;return "Mixed state check queued at next completed frame boundary. "+Status;}
    private void BeforeInput(int id,int x,int y,bool hit) {
        var p=(x,y);var t=Access.Instance.GetTile(x,y);
        if(id>=staticInputs.Count)Need(hit&&expected.TryGetValue(p,out var old)&&DynamicRoute.SameState(old,t),$"Dynamic input drift at {p}");
        else Need(staticInputs.TryGetValue(p,out var input)&&input.portId==id&&t.HasTile&&t.type==(input.type==InputID.Switches?136:144),$"Static input drift at {p}");
    }
    private void AfterInput(int id,int x,int y,bool hit) {
        if(id<staticInputs.Count)return;
        var p=(x,y);var t=expected[p];t.frameY=(short)(18-t.frameY);expected[p]=t;
        Need(DynamicRoute.SameState(t,Access.Instance.GetTile(x,y)),"Dynamic switch physical mismatch");
    }
    private void BeforeSend(IReadOnlyList<int> ids) {
        sentDynamic.Clear();
        foreach(int id in ids)if(id>=staticInputs.Count){sentDynamic.Add(id-staticInputs.Count);dynamicEvents++;}else staticEvents++;
    }
    private void UpdateOutput(Dictionary<Pos,TileState> map,int id) {
        var p=partition.Dynamic.Outputs[id];var t=map[p];
        if(partition.Dynamic.IsLantern(id)) {
            t.frameX=(short)(18-t.frameX);var j=(p.x,p.y+1);var jt=map[j];jt.frameX=(short)(54-jt.frameX);map[j]=jt;
        } else t.frameX=(short)(66-t.frameX);
        map[p]=t;
    }
    private void BeforeApply(IReadOnlyList<(int portId,int count)> runs) {
        var want=expectedOutputs;want.Clear();
        if(sentDynamic.Count>0) {
            var scratch=new Dictionary<Pos,TileState>(expected);
            foreach(int port in sentDynamic) {
                foreach(int id in partition.Dynamic.Predict(port,scratch)){want.Add(id);UpdateOutput(scratch,id);}
            }
        }
        int n=0;
        foreach(var (id,count) in runs) {
            Need(id>=0&&id<IOGraph.Outputs.Count&&count>0,"Invalid mixed output run");
            if(id<staticOutputs.Count)continue;
            Need(count<=want.Count-n,"Unexpected dynamic output count");
            for(int k=0;k<count;k++)Need(want[n++]==id-staticOutputs.Count,"Mixed ordered dynamic output mismatch");
        }
        Need(n==want.Count,"Missing dynamic output");
    }
    private void AfterApply() {
        CheckBoundary();
        if(digestRequested){VerifyDigest();digestRequested=false;Access.Instance.Notify("Mixed state digest matched. "+Status);Runtime.DiagnosticSink?.Invoke("Mixed state digest matched. "+Status);}
    }
    internal Action<int,int,int> Wrap(OutputID kind,Action<int,int,int>? handler) {
        if(handler==null)throw new InvalidDataException("Missing mixed device handler "+kind);
        return (port,x,y)=>{
            var p=(x,y);var t=Access.Instance.GetTile(x,y);
            if(port<staticOutputs.Count) {
                Need(staticOutputs.TryGetValue(port,out var map)&&map==(p,kind),"Static device mapping changed");
                // Recompute the real frame-dependent footprint immediately
                // before each physical write. Earlier outputs may change it.
                MixedPhysicalGuard.Check(kind,p,t,Access.Instance.MaxTilesX,Access.Instance.MaxTilesY,protectedCells);
                handler(port,x,y);staticActivations++;
            } else {
                int id=port-staticOutputs.Count;
                Need((uint)id<(uint)partition.Dynamic.Outputs.Length&&p==partition.Dynamic.Outputs[id]&&DynamicRoute.SameState(expected[p],t),"Dynamic device state changed before write");
                if(partition.Dynamic.IsLantern(id)) {
                    var j=(p.Item1,p.Item2+1);
                    Need(DynamicRoute.SameState(expected[j],Access.Instance.GetTile(j.Item1,j.Item2)),"Dynamic junction state changed before write");
                }
                handler(port,x,y);UpdateOutput(expected,id);dynamicOutputs++;
            }
        };
    }
    public void Dispose() {
        if(disposed)return;disposed=true;
        try {if(Runtime.IsOpen)Runtime.Shutdown();else Transport.Close();}
        finally {Runtime.ClearMixedHooks();if(Current==this)Current=null;try{Directory.Delete(DirectoryPath,true);}catch{}}
    }
    private sealed class ExportAccess(Access live,MixedWorldPartition p,string path):Access {
        public override string WorldPathName=>path;
        public override int MaxTilesX=>live.MaxTilesX;public override int MaxTilesY=>live.MaxTilesY;
        public override TileState GetTile(int x,int y)=>x>=0&&y>=0&&x<MaxTilesX&&y<MaxTilesY?p.StaticTile(x,y):default;
        public override void SetTile(int x,int y,TileState t)=>throw new InvalidOperationException("Read-only partition");
        public override void SaveWorld(bool resetTime=false,bool useTemps=false,bool canBeSkipped=false)=>throw new InvalidOperationException("Read-only partition");
        public override void LoadWorld()=>throw new InvalidOperationException("Read-only partition");
        public override void Execute(InputID type,int port,int x,int y)=>throw new InvalidOperationException("Read-only partition");
        public override void Execute(OutputID type,int port,int x,int y)=>throw new InvalidOperationException("Read-only partition");
        public override void Tick()=>throw new InvalidOperationException("Read-only partition");public override void Reset()=>throw new InvalidOperationException("Read-only partition");
        public override void Status(string message)=>live.Status(message);public override void Notify(string message)=>live.Notify(message);
    }
}
