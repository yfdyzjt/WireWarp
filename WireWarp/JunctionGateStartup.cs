// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using WireWarp.Frontend.Shared;
using WireWarp.Frontend.Shared.Experimental;
using WireWarp.Frontend.Shared.Data;
namespace WireWarp.Frontend.tModLoader;

internal static class JunctionGateStartup
{
    private static LiveMixedWorld? prepared;
    private static string? ticket;
    private static bool targeted;
    private static string? generation;
    internal static bool Targeted => targeted;
    internal static string Status => prepared?.Status ?? "JunctionGate acceleration inactive; native wiring (see startup log).";
    private static void Publish(string state,string reason) {
        if(ticket==null)return;
        using var process=Process.GetCurrentProcess();
        var data=JsonSerializer.Serialize(new {version=1,pid=Environment.ProcessId,started=process.StartTime.ToUniversalTime().ToFileTimeUtc().ToString(System.Globalization.CultureInfo.InvariantCulture),world=Path.GetFullPath(Path.ChangeExtension(Access.Instance.WorldPathName,null)),kind=targeted?"junction":"ordinary",generation,state,work=prepared?.DirectoryPath,reason});
        File.WriteAllText(ticket+".tmp",data);File.Move(ticket+".tmp",ticket,true);
    }
    private static void BeginTicket() {
        generation=Guid.NewGuid().ToString("N");
        ticket=Path.Combine(Path.GetTempPath(),"WireWarp-junction-v43-"+Environment.ProcessId+".json");
    }
    private static void ClearTicket() {
        if(ticket!=null){try{File.Delete(ticket);File.Delete(ticket+".tmp");}catch(IOException){}catch(UnauthorizedAccessException){}}
        ticket=null;generation=null;
    }
    // Ticket failures must not prevent ordinary V4.2 startup/manual selection.
    private static void PublishOrdinary(string state) {
        try{Publish(state,"ordinary fixed-routing world");}
        catch(Exception e){ClearTicket();Runtime.DiagnosticSink?.Invoke("Automatic world selection unavailable: "+e.Message);}
    }
    internal static void StartOrdinary() {
        if(Runtime.IsOpen)return;
        ClearTicket();
        if(Main.netMode==NetmodeID.SinglePlayer&&!Main.ActiveWorldFileData.IsCloudSave) {
            try{BeginTicket();PublishOrdinary("preparing");}
            catch(Exception e){ClearTicket();Runtime.DiagnosticSink?.Invoke("Automatic world selection unavailable: "+e.Message);}
        }
        try {
            Runtime.Startup(()=>PublishOrdinary("waiting"));
            PublishOrdinary("connected");
        } catch {ClearTicket();throw;}
    }
    internal static void StopOrdinary() {
        try{Runtime.Shutdown();}finally{ClearTicket();}
    }
    internal static void OrdinaryFault() {if(!targeted&&!Runtime.IsOpen)ClearTicket();}
    internal static bool TryStart() {
        End();
        var access=Access.Instance;
        access.Status("Checking for 1x2 JunctionGate modules...");
        var seeds=AutomaticDynamicDiscovery.FindPairs(access.MaxTilesX,access.MaxTilesY,access.GetTile);
        // The 729,965 fixed junctions in the legacy RGB world never enter
        // the dynamic compiler. No marker, extra graph, or mixed guard.
        if(seeds.Count==0)return false;
        targeted=true;
        try {
            if(Main.netMode!=NetmodeID.SinglePlayer||Main.ActiveWorldFileData.IsCloudSave)throw new InvalidDataException("JunctionGate acceleration requires a local single-player world");
            BeginTicket();
            Publish("preparing","preparing JunctionGate export");
            var selection=AutomaticDynamicDiscovery.Inspect(access.MaxTilesX,access.MaxTilesY,access.GetTile,seeds);
            if(selection.Mode!=AutomaticDynamicDiscovery.Kind.Region||selection.Rejected!=0)throw new InvalidDataException(selection.Reason);
            prepared=LiveMixedWorld.Prepare(selection);
            Publish("waiting",selection.Reason);
            access.Status("Waiting for backend open... Run Setup.cmd");
            Transport.Open(); // same default pipe and single runtime as V4.2
            prepared.Connect();
            Publish("connected",selection.Reason);
            access.Notify("WireWarp: JunctionGate acceleration active. "+Runtime.FrontendStatus);
            Runtime.DiagnosticSink?.Invoke(prepared.Status);
        } catch(Exception e) { Fail(e.Message); }
        return true;
    }
    internal static void Fail(string reason) {
        try{prepared?.Dispose();}catch(Exception e){Runtime.DiagnosticSink?.Invoke(e.Message);}
        prepared=null;
        try{Publish("native",reason);}catch(Exception e){Runtime.DiagnosticSink?.Invoke(e.Message);}
        Access.Instance.Notify("WireWarp JunctionGate fallback: native wiring; reload world before reconnecting. "+reason);
        Runtime.DiagnosticSink?.Invoke("JunctionGate fallback: "+reason+". No queued events replayed.");
    }
    internal static string Check()=>prepared!=null&&Runtime.IsOpen?prepared.RequestCheck():Status;
    internal static bool Hit(On_Wiring.orig_HitSwitch orig,int x,int y) {
        if(!targeted)return false;
        if(!Runtime.IsOpen){orig(x,y);return true;}
        if(!IOGraph.Inputs.ContainsKey((x,y))) {
            var t=Access.Instance.GetTile(x,y);
            if(t.HasTile&&t.type==136&&!DynamicRoute.HasWire(t)){orig(x,y);return true;}
            Fail("unmapped input; pending frame discarded");
            orig(x,y);return true;
        }
        try{Runtime.HitInput(x,y);}catch(Exception e){Fail(e.Message);}
        return true;
    }
    internal static void End() {
        try{prepared?.Dispose();}finally{
            prepared=null;targeted=false;
            ClearTicket();
        }
    }
}
