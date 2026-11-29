// SPDX-License-Identifier: GPL-3.0-only
using WireWarp.Frontend.Shared.Data;
using WireWarp.Frontend.Shared.Terraria;
using Pos=(int x,int y);
namespace WireWarp.Frontend.Shared.Experimental;

// The footprint must be recomputed at each write: negative frames are legal,
// and earlier devices can change the origin of later devices. These formulas
// describe only the whitelisted vanilla handlers, not arbitrary mod hooks.
internal static class MixedPhysicalGuard
{
    internal readonly record struct Area(int X,int Y,int Width,int Height);
    private static int Offset(short value,int span) {
        int k=value/18;
        return k>=span?k%span:k;
    }
    internal static Area Footprint(OutputID kind,Pos p,Tile t) {
        if(!t.HasTile||t.HasActuator||t.IsActuated)throw new InvalidDataException($"Changed output tile at {p}");
        return kind switch {
            OutputID.Torches when t.type==4 => new(p.x,p.y,1,1),
            OutputID.HangingLanterns when t.type==42 => new(p.x,p.y-Offset(t.frameY,2),1,2),
            OutputID.Lamps when t.type==93 => new(p.x,p.y-Offset(t.frameY,3),1,3),
            OutputID.Chimney when t.type==406 => new(p.x-t.frameX%54/18,p.y-t.frameY%54/18,3,3),
            OutputID.Monoliths when t.type==480 => new(p.x-Offset(t.frameX,2),p.y-Offset(t.frameY,3),2,3),
            OutputID.Campfires when t.type==215 => new(p.x-t.frameX%54/18,p.y-t.frameY%36/18,3,2),
            // Timer output calls WorldGen.SquareTileFrame; no bounded write
            // proof for that call in this candidate. Ordinary timer inputs
            // can be accepted separately if not active at registration.
            _=>throw new InvalidDataException($"Unproven ordinary output {kind}/{t.type} at {p}")
        };
    }
    internal static void Check(OutputID kind,Pos p,Tile t,int width,int height,IReadOnlySet<Pos> protectedCells) {
        var a=Footprint(kind,p,t);
        if(a.X<0||a.Y<0||a.X>width-a.Width||a.Y>height-a.Height)
            throw new InvalidDataException($"Ordinary {kind} footprint out of world at {p}");
        for(int x=a.X;x<a.X+a.Width;x++)for(int y=a.Y;y<a.Y+a.Height;y++)
            if(protectedCells.Contains((x,y)))throw new InvalidDataException($"Ordinary {kind} at {p} would write protected cell ({x},{y})");
    }
}
