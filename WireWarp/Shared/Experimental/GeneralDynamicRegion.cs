// SPDX-License-Identifier: GPL-3.0-only
using System.Security.Cryptography;
using WireWarp.Frontend.Shared.Terraria;
using Pos = (int x, int y);
namespace WireWarp.Frontend.Shared.Experimental;

// DJ3c2c: compile a sealed rectangle from live tiles, once. No captured fixture
// coordinates or observed output expectations enter the graph. Supported topology:
// One switch per colour tree; ordinary fanout without junctions; linear dynamic
// paths with guarded inactive exits; paired lantern shifts in any colour. Interacting dynamic fanout, cycles,
// gates and clocks still reject. Colour passes retain vanilla order.
internal sealed class GeneralDynamicRegion
{
    internal const int MaxCells=65536, MaxOps=1000000, MaxOutputs=8192;
    private static readonly Pos[] D=[(0,-1),(1,0),(0,1),(-1,0)];
    internal Pos[] Inputs {get;}
    internal Pos[] Outputs {get;}
    internal Pos[] Junctions {get;}
    private readonly Dictionary<Pos,Tile> topology;
    private readonly Dictionary<Pos,int> outputId, junctionId;
    private readonly int[][][] tapes;
    private readonly int[] wireColors;
    private readonly int[][] portWires;
    // Reference traversal priority (down, up, right, left) in our N/E/S/W numbering.
    private static readonly int[] VisitOrder=[2,0,1,3];
    private static readonly int[] Colors=[1,2,4,8];
    private int opCount;
    internal bool IsLantern(int id)=>topology[Outputs[id]].type==42;
    internal int Port(Pos p)=>Array.BinarySearch(Inputs,p);
    internal int OperationCount=>opCount;
    private static Pos Near(Pos p,int d)=>(p.x+D[d].x,p.y+D[d].y);
    private static int Color(Tile t)=>(t.RedWire?1:0)|(t.BlueWire?2:0)|(t.GreenWire?4:0)|(t.YellowWire?8:0);
    private static void Need(bool ok,string reason) {if(!ok)throw new InvalidDataException(reason);}
    private static int[] Op(int tag,params int[] v) {var o=new int[7];o[0]=tag;v.CopyTo(o,1);return o;}
    private List<int> Neighbors(Pos p,int c)=>Enumerable.Range(0,4).Where(d=>topology.TryGetValue(Near(p,d),out var t)&&(Color(t)&c)!=0).ToList();
    internal readonly record struct Bounds(int X1,int Y1,int X2,int Y2) {
        internal long Cells=>((long)X2-X1+1)*((long)Y2-Y1+1);
        internal bool Valid=>X1>=0&&Y1>=0&&X2>=X1&&Y2>=Y1&&X2<=100000&&Y2<=100000&&Cells<=MaxCells;
        internal bool Border(Pos p)=>p.x==X1||p.x==X2||p.y==Y1||p.y==Y2;
        internal IEnumerable<Pos> Positions() {
            for(int x=X1;x<=X2;x++)for(int y=Y1;y<=Y2;y++)yield return (x,y);
        }
    }
    private static Bounds Enclosing(Dictionary<Pos,Tile> map) {
        Need(map.Count>0,"empty region");
        return new(map.Keys.Min(p=>p.x),map.Keys.Min(p=>p.y),map.Keys.Max(p=>p.x),map.Keys.Max(p=>p.y));
    }
    internal GeneralDynamicRegion(Dictionary<Pos,Tile> map):this(map,[Enclosing(map)]) { }
    // Every member rectangle must independently have an empty guard. The union
    // can be sparse and share empty guards, but cannot omit any guarded cell.
    internal GeneralDynamicRegion(Dictionary<Pos,Tile> map,IReadOnlyList<Bounds> regions) {
        Need(map.Count>0&&map.Count<=MaxCells&&regions.Count>0,"empty/oversized region");
        var covered=new HashSet<Pos>();
        foreach(var box in regions) {
            Need(box.Valid,"invalid region bounds");
            foreach(var p in box.Positions()) {
                Need(map.TryGetValue(p,out var tile),$"incomplete guarded rectangle at {p}");
                Need(!box.Border(p)||(!tile.HasTile&&Color(tile)==0),$"nonempty guard band at {p}");
                covered.Add(p);
            }
        }
        Need(covered.Count==map.Count,"unguarded cells in region union");
        topology=new(map);
        foreach(var (p,t) in map) {
            int c=Color(t);
            Need(!t.HasActuator&&!t.IsActuated,$"actuator at {p}");
            if(!t.HasTile)continue;
            bool valid=t.type switch {
                136=>c!=0&&t.frameX==54&&(t.frameY==0||t.frameY==18),
                4=>c!=0&&DynamicRoute.TorchOK(t),
                42=>c!=0&&t.frameY==0&&(t.frameX==0||t.frameX==18),
                424=>c!=0&&DynamicRoute.JunctionOK(t),
                _=>false
            };
            Need(valid,$"unsupported tile {t.type} at {p} frame=({t.frameX},{t.frameY}) wireMask={c}");
        }
        Inputs=map.Where(k=>k.Value.HasTile&&k.Value.type==136).Select(k=>k.Key).OrderBy(p=>p).ToArray();
        Outputs=map.Where(k=>k.Value.HasTile&&(k.Value.type==4||k.Value.type==42)).Select(k=>k.Key).OrderBy(p=>p).ToArray();
        Junctions=map.Where(k=>k.Value.HasTile&&k.Value.type==424).Select(k=>k.Key).OrderBy(p=>p).ToArray();
        Need(Inputs.Length>0&&Junctions.Length>0&&Outputs.Length<=MaxOutputs,"missing dynamic devices or too many outputs");
        outputId=Outputs.Select((p,i)=>(p,i)).ToDictionary(x=>x.p,x=>x.i);
        junctionId=Junctions.Select((p,i)=>(p,i)).ToDictionary(x=>x.p,x=>x.i);
        foreach(var p in Junctions)Need(map.TryGetValue(Near(p,0),out var t)&&t.HasTile&&t.type==42&&t.frameX+18==map[p].frameX,$"unpaired junction at {p}");
        foreach(var p in Junctions)Need((Color(map[p])&Color(map[Near(p,0)]))==0,$"same-colour lantern/junction mutation at {p}");
        foreach(var p in Outputs.Where(p=>map[p].type==42))Need(junctionId.ContainsKey(Near(p,2)),$"unpaired lantern at {p}");
        var owned=new HashSet<(Pos p,int color)>();
        var allTapes=new List<int[][]>();var allColors=new List<int>();
        portWires=new int[Inputs.Length][];
        for(int i=0;i<Inputs.Length;i++) {
            Pos start=Inputs[i];var wires=new List<int>();int maxOutputs=0;
            foreach(int color in Colors.Where(c=>(Color(map[start])&c)!=0)) {
                // Discover the potential monochromatic tree before choosing the
                // compiler. Crossing colours do not share a visited set.
                var tree=new HashSet<Pos>{start};var queue=new Queue<Pos>();queue.Enqueue(start);
                int edges=0;bool hasJunction=false;
                var visit=new List<Pos>();
                while(queue.Count>0) {
                    Pos p=queue.Dequeue();var t=map[p];visit.Add(p);
                    Need(owned.Add((p,color)),$"multiple switches on one colour at {p}");
                    Need(p==start||!t.HasTile||t.type!=136,$"multiple switches on one colour at {p}");
                    if(t.HasTile&&t.type==424)hasJunction=true;
                    var ns=Neighbors(p,color);edges+=ns.Count;
                    foreach(int d in VisitOrder)if(ns.Contains(d)&&tree.Add(Near(p,d)))queue.Enqueue(Near(p,d));
                }
                Need(edges==2*(tree.Count-1),$"cycle or rejoin on colour {color} at {start}");
                var tape=new List<int[]>();
                void Emit(Pos p) {
                    var t=map[p];
                    if(t.HasTile&&t.type==4)tape.Add(Op(1,outputId[p]));
                    if(t.HasTile&&t.type==42)tape.Add(Op(2,junctionId[Near(p,2)],outputId[p]));
                }
                if(!hasJunction) {
                    // Ordinary trees have a unique path to each tile. Queue
                    // visitation order equals native order, including branches.
                    foreach(var p in visit)Emit(p);
                    tape.Add(Op(0));
                } else {
                    // With a junction present, a single travelling path is
                    // required. Do not flatten concurrent dynamic branches.
                    var pending=new Stack<(Pos p,int incoming,int[]? parent,int slot)>();
                    pending.Push((start,-1,null,0));var reached=new HashSet<Pos>();
                    // The potential graph above is a tree with exactly one input
                    // for this colour. A frame18/36 junction never forwards to
                    // the straight-through exit. Its subtree cannot be reached
                    // from any other direction, even after a lantern shift.
                    // Keep every such cell owned and guarded, but emit no ops.
                    var inactive=new HashSet<Pos>();
                    void MarkInactive(Pos first,Pos parentPos) {
                        var work=new Stack<(Pos cell,Pos parent)>();work.Push((first,parentPos));
                        while(work.Count>0) {
                            var (cell,previous)=work.Pop();
                            Need(tree.Contains(cell)&&!reached.Contains(cell)&&inactive.Add(cell),$"inactive exit rejoin at {cell}");
                            foreach(int side in Neighbors(cell,color)) {
                                Pos next=Near(cell,side);
                                if(next!=previous)work.Push((next,cell));
                            }
                        }
                    }
                    while(pending.Count>0) {
                        var (p,incoming,parent,slot)=pending.Pop();
                        if(parent!=null)parent[slot]=tape.Count;
                        while(true) {
                            Need(!inactive.Contains(p)&&reached.Add(p),$"dynamic cycle or rejoin at {p}");
                            var t=map[p];var ns=Neighbors(p,color);ns.Remove(incoming);
                            if(t.HasTile&&t.type==424) {
                                Need(incoming>=0,$"bad junction entry at {p}");
                                var route=Op(3,junctionId[p],incoming,-1,-1,-1,-1);tape.Add(route);
                                int exitA=3-incoming,exitB=incoming^1;
                                foreach(int exitDirection in ns.OrderByDescending(direction=>direction)) {
                                    if(exitDirection==exitA||exitDirection==exitB)
                                        pending.Push((Near(p,exitDirection),(exitDirection+2)%4,route,3+exitDirection));
                                    else MarkInactive(Near(p,exitDirection),p);
                                }
                                break;
                            }
                            Need(ns.Count<=1,$"ordinary branching wire on dynamic colour {color} at {p}");
                            Emit(p);
                            if(ns.Count==0){tape.Add(Op(0));break;}
                            int direction=ns[0];p=Near(p,direction);incoming=(direction+2)%4;
                        }
                    }
                    Need(reached.Count+inactive.Count==tree.Count,$"unowned alternate path at {start}");
                    int end=tape.Count;tape.Add(Op(0));
                    foreach(var op in tape.Where(o=>o[0]==3))for(int d=3;d<7;d++)if(op[d]<0)op[d]=end;
                }
                maxOutputs+=tape.Count(op=>op[0]==1||op[0]==2);
                Need(maxOutputs<=MaxOutputs,"possible output count exceeds session limit");
                opCount+=tape.Count;Need(opCount<=MaxOps,"program too large");
                wires.Add(allTapes.Count);allTapes.Add(tape.ToArray());allColors.Add(color);
            }
            portWires[i]=wires.ToArray();
        }
        Need(map.All(k=>Colors.All(c=>(Color(k.Value)&c)==0||owned.Contains((k.Key,c)))),"unowned wire (no switch or disconnected alternate path)");
        tapes=allTapes.ToArray();wireColors=allColors.ToArray();
    }
    // Coordinate queue walk, independent of the serialized tape. Update a
    // local junction copy at each lantern activation, including earlier colours.
    internal int[] Predict(int port,Dictionary<Pos,Tile> live) {
        var ids=new List<int>();var frames=States(live);Pos start=Inputs[port];
        foreach(int color in Colors.Where(c=>(Color(live[start])&c)!=0)) {
            var seen=new HashSet<Pos>{start};var queue=new Queue<(Pos p,int incoming)>();queue.Enqueue((start,-1));
            while(queue.Count>0) {
                var (p,incoming)=queue.Dequeue();var t=live[p];
                if(outputId.TryGetValue(p,out int id)) {
                    ids.Add(id);
                    if(IsLantern(id)){int j=junctionId[Near(p,2)];frames[j]=(byte)(3-frames[j]);}
                }
                int exit=-1;
                if(t.HasTile&&t.type==424)exit=frames[junctionId[p]]==1?3-incoming:incoming^1;
                foreach(int d in VisitOrder) {
                    if(exit>=0&&d!=exit)continue;
                    Pos next=Near(p,d);
                    if(live.TryGetValue(next,out var nt)&&(Color(nt)&color)!=0&&seen.Add(next))queue.Enqueue((next,(d+2)%4));
                }
            }
        }
        return ids.ToArray();
    }
    internal Dictionary<Pos,Tile> Expected(int port,int[] ids,Dictionary<Pos,Tile> before) {
        var m=new Dictionary<Pos,Tile>(before);var p=Inputs[port];var t=m[p];t.frameY=(short)(18-t.frameY);m[p]=t;
        foreach(int id in ids) {
            Need(id>=0&&id<Outputs.Length,"bad output ID");
            p=Outputs[id];t=m[p];
            if(IsLantern(id)) {t.frameX=(short)(18-t.frameX);var j=Near(p,2);var jt=m[j];jt.frameX=(short)(54-jt.frameX);m[j]=jt;}
            else t.frameX=(short)(66-t.frameX);
            m[p]=t;
        }
        return m;
    }
    internal bool SameTopology(Dictionary<Pos,Tile> live)=>live.Count==topology.Count&&topology.All(k=>live.TryGetValue(k.Key,out var t)&&DynamicRoute.SameTopology(k.Value,t));
    internal byte[] States(Dictionary<Pos,Tile> live)=>Junctions.Select(p=>(byte)(live[p].frameX/18)).ToArray();
    private static byte[] Bytes(Action<BinaryWriter> write) {using var ms=new MemoryStream();using(var w=new BinaryWriter(ms,System.Text.Encoding.UTF8,true))write(w);return ms.ToArray();}
    private static byte[] Nodes(int count,Action<BinaryWriter,int> write)=>Bytes(w=>{w.Write(count);for(int i=0;i<count;i++)write(w,i);});
    private static void Node(BinaryWriter w,byte kind,int id,params int[] edges) {w.Write(kind);w.Write(id);w.Write(edges.Length);foreach(int e in edges)w.Write(e);}
    private static byte[] Grouped(byte[][] groups,byte[] hash)=>Bytes(w=>{w.Write(0x0BADBEEFu);w.Write(1);w.Write(hash);w.Write(groups.Length+1);int offset=44+4*(groups.Length+1);w.Write(offset);foreach(var g in groups){offset+=g.Length;w.Write(offset);}foreach(var g in groups)w.Write(g);});
    internal (byte[] graph,byte[] io,byte[] program) Export() {
        int I=Inputs.Length,O=Outputs.Length,W=I+O;
        // Direct static corridors retain ordinary targets. Dynamic tapes alone replace
        // empty graph wires. This creates a usable boundary for static AOT eligibility.
        bool Dynamic(int i) {
            if(tapes[i].Any(op=>op[0]==2||op[0]==3))return true;
            // The ordinary compiler sorts output targets by ID. Only use that
            // representation when it already equals the physical path order.
            var ids=tapes[i].Where(op=>op[0]==1).Select(op=>op[1]).ToArray();
            return !ids.SequenceEqual(ids.OrderBy(id=>id));
        }
        byte[] empty=Bytes(w=>w.Write(0));
        byte[][] groups=[Nodes(I,(w,i)=>Node(w,8,i,portWires[i].Select(wire=>W+wire).ToArray())),Nodes(O,(w,i)=>Node(w,(byte)(IsLantern(i)?36:31),I+i)),empty,empty,
            Nodes(tapes.Length,(w,i)=>Node(w,(byte)(Array.IndexOf(Colors,wireColors[i])+1),W+i,Dynamic(i)?[]:tapes[i].Where(o=>o[0]==1).Select(o=>I+o[1]).ToArray()))];
        byte[] hash=SHA256.HashData(groups.SelectMany(g=>g).ToArray());var graph=Grouped(groups,hash);
        byte[] io=Grouped([Nodes(I,(w,i)=>{var p=Inputs[i];w.Write(p.x);w.Write(p.y);w.Write(i);w.Write((byte)8);}),
            Nodes(O,(w,i)=>{var p=Outputs[i];w.Write(i);w.Write(p.x);w.Write(p.y);w.Write((byte)(IsLantern(i)?36:31));}),empty,empty,empty,empty,empty],hash);
        byte[] program=Bytes(w=>{w.Write(System.Text.Encoding.ASCII.GetBytes("WWDJC2A\0"));w.Write(SHA256.HashData(graph));w.Write(SHA256.HashData(io));w.Write(Junctions.Length);w.Write(Enumerable.Range(0,tapes.Length).Count(Dynamic));
            foreach(var p in Junctions){w.Write(p.x);w.Write(p.y);w.Write((byte)(topology[p].frameX/18));}
            for(int i=0;i<tapes.Length;i++)if(Dynamic(i)){w.Write(i);w.Write(tapes[i].Length);foreach(var op in tapes[i])foreach(int n in op)w.Write(n);}});
        return (graph,io,program);
    }
}
