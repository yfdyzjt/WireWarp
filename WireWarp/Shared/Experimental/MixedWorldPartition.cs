// SPDX-License-Identifier: GPL-3.0-only
using WireWarp.Frontend.Shared.Data;
using WireWarp.Frontend.Shared.Terraria;
using Pos = (int x, int y);
namespace WireWarp.Frontend.Shared.Experimental;

// Offline/export-only ownership boundary. A successful partition establishes
// initial geometry, NOT permanent physical isolation or live authorization.
// In particular, transmuted negative frames can change a device's write origin.
internal sealed class MixedWorldPartition
{
    internal GeneralDynamicRegion Dynamic {get;}
    internal HashSet<Pos> Owned {get;}
    internal int Regions {get;}
    internal int StaticWiredCells {get;}
    internal int StaticSwitches {get;}
    internal int NonstandardFrames {get;}
    private readonly Func<int,int,Tile> get;
    private MixedWorldPartition(GeneralDynamicRegion plan, HashSet<Pos> owned,
        int regions, int staticCells, int staticSwitches, int nonstandard, Func<int,int,Tile> read) {
        Dynamic=plan;Owned=owned;Regions=regions;StaticWiredCells=staticCells;
        StaticSwitches=staticSwitches;NonstandardFrames=nonstandard;get=read;
    }
    internal Tile StaticTile(int x,int y)=>Owned.Contains((x,y))?default:get(x,y);
    internal static MixedWorldPartition Create(int width,int height,Func<int,int,Tile> read) {
        return Create(width,height,read,AutomaticDynamicDiscovery.Inspect(width,height,read));
    }
    internal static MixedWorldPartition Create(int width,int height,Func<int,int,Tile> read,AutomaticDynamicDiscovery.Result result) {
        if(result.Mode!=AutomaticDynamicDiscovery.Kind.Region||result.Rejected!=0)
            throw new InvalidDataException("Cannot partition all junction regions: "+result.Reason);
        var cells=new Dictionary<Pos,Tile>();
        foreach(var box in result.Regions)foreach(var p in box.Positions())cells.TryAdd(p,read(p.x,p.y));
        var plan=new GeneralDynamicRegion(cells,result.Regions);
        var owned=cells.Keys.ToHashSet();int staticCells=0, switches=0, nonstandard=0;
        // Guard every junction and every physical wire on the boundary, not merely
        // input/output port coordinates. Reject actuated or unsupported wired tiles.
        for(int x=0;x<width;x++)for(int y=0;y<height;y++) {
            if(owned.Contains((x,y)))continue;
            var t=read(x,y);
            if(t.HasTile&&t.type==424&&y>0&&AutomaticDynamicDiscovery.IsCandidate(read(x,y-1),t))throw new InvalidDataException($"Unowned JunctionGate module at ({x},{y})");
            if(!DynamicRoute.HasWire(t))continue;
            staticCells++;
            if(t.HasActuator||t.IsActuated)throw new InvalidDataException($"Unowned actuator at ({x},{y})");
            if(!t.HasTile)continue;
            // Scope: actual pixel driver device classes + conventional gates,
            // switches, timers, torches and campfires. Unknown devices are not
            // authorized by a successful wire-only partition.
            if(t.type is not (4 or 42 or 93 or 136 or 144 or 215 or 406 or 419 or 420 or 424 or 480))
                throw new InvalidDataException($"Unsupported ordinary device {t.type} at ({x},{y})");
            if(t.type==136||t.type==144)switches++;
            if(t.frameX<0||t.frameY<0)nonstandard++;
        }
        return new(plan,owned,result.Regions.Length,staticCells,switches,nonstandard,read);
    }
}
