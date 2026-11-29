// SPDX-License-Identifier: GPL-3.0-only
using WireWarp.Frontend.Shared.Terraria;
using Pos = (int x, int y);
using Bounds = WireWarp.Frontend.Shared.Experimental.GeneralDynamicRegion.Bounds;
namespace WireWarp.Frontend.Shared.Experimental;

// Conservative startup classifier. Each potential all-colour wiring component
// is discovered independently. Only complete guarded regions are compiled;
// unrelated/unsupported components remain on native wiring.
internal static class AutomaticDynamicDiscovery
{
    internal enum Kind { Static, Region, Native }
    internal sealed record Result(Kind Mode, Bounds[] Regions, int Rejected, string Reason);
    private const int ScanLimit=GeneralDynamicRegion.MaxCells*16;
    private static readonly Pos[] Directions=[(0,-1),(1,0),(0,1),(-1,0)];
    internal static bool IsCandidate(Tile above,Tile below) =>
        above.HasTile && above.type==42 && DynamicRoute.HasWire(above) &&
        below.HasTile && below.type==424 && DynamicRoute.HasWire(below);
    internal static List<Pos> FindPairs(int width,int height,Func<int,int,Tile> get) {
        var seeds=new List<Pos>();
        for(int x=0;x<width;x++)for(int y=0;y<height-1;y++) {
            var t=get(x,y);
            if(t.HasTile&&t.type==42&&DynamicRoute.HasWire(t)&&IsCandidate(t,get(x,y+1))) seeds.Add((x,y+1));
        }
        return seeds;
    }
    internal static Result Inspect(int width, int height, Func<int,int,Tile> get)
    {
        return Inspect(width,height,get,FindPairs(width,height,get));
    }
    internal static Result Inspect(int width,int height,Func<int,int,Tile> get,IReadOnlyList<Pos> seeds) {
        if(seeds.Count==0)return new(Kind.Static,[],0,"no wired 1x2 JunctionGate modules");
        if(seeds.Count>GeneralDynamicRegion.MaxCells)return Native("JunctionGate module budget exceeded");
        var seen=new HashSet<Pos>();
        var accepted=new List<Bounds>();
        var combined=new Dictionary<Pos,Tile>();
        var reasons=new List<string>();int rejected=0;
        bool Inside(Pos p)=>p.x>=0&&p.y>=0&&p.x<width&&p.y<height;
        void Reject(Pos seed,string why) {rejected++;if(reasons.Count<4)reasons.Add($"component {seed}: {why}");}
        foreach(var seed in seeds) {
            if(!seen.Add(seed))continue;
            // A region already accepted can contain disconnected components
            // (e.g. switch corridors inside the same rectangle). Its compiler
            // has validated every wire; do not register that region twice.
            var queue=new Queue<Pos>();queue.Enqueue(seed);
            int left=seed.x,right=seed.x,top=seed.y,bottom=seed.y;
            while(queue.Count!=0) {
                var p=queue.Dequeue();
                left=Math.Min(left,p.x);right=Math.Max(right,p.x);top=Math.Min(top,p.y);bottom=Math.Max(bottom,p.y);
                foreach(var d in Directions) {
                    Pos q=(p.x+d.x,p.y+d.y);
                    if(!Inside(q)||seen.Contains(q)||!DynamicRoute.HasWire(get(q.x,q.y)))continue;
                    seen.Add(q);queue.Enqueue(q);
                    if(seen.Count>ScanLimit)return Native("potential wiring scan exceeds safety limit");
                }
            }
            if(combined.ContainsKey(seed))continue;
            var box=new Bounds(left-1,top-1,right+1,bottom+1);
            if(!box.Valid||box.X1<1||box.Y1<1||box.X2>=width-1||box.Y2>=height-1) {Reject(seed,"region exceeds size limit or has no in-world guard band");continue;}
            var map=new Dictionary<Pos,Tile>();
            foreach(var p in box.Positions())map.Add(p,get(p.x,p.y));
            try { _=new GeneralDynamicRegion(map); }
            catch(InvalidDataException e) {Reject(seed,e.Message);continue;}
            int newCells=map.Keys.Count(p=>!combined.ContainsKey(p));
            if(combined.Count+newCells>GeneralDynamicRegion.MaxCells) {Reject(seed,"combined guarded cell budget exceeded");continue;}
            // Shared guard cells may overlap; occupied cells can be included in
            // more than one rectangle only if BOTH guards are independently valid.
            foreach(var entry in map)combined.TryAdd(entry.Key,entry.Value);
            accepted.Add(box);
        }
        string detail=rejected==0?"":$"; native components={rejected}: "+string.Join("; ",reasons)+(rejected>reasons.Count?"; additional components omitted":"");
        if(accepted.Count==0)return new(Kind.Native,[],rejected,"no supported sealed region"+detail);
        try { _=new GeneralDynamicRegion(combined,accepted); }
        catch(InvalidDataException e) {return Native("combined region rejected: "+e.Message+detail);}
        return new(Kind.Region,accepted.ToArray(),rejected,$"sealed supported colour-tree regions={accepted.Count}"+detail);
    }
    private static Result Native(string reason)=>new(Kind.Native,[],0,reason);
}
