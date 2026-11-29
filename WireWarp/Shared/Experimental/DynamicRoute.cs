// SPDX-License-Identifier: GPL-3.0-only
using WireWarp.Frontend.Shared.Terraria;
namespace WireWarp.Frontend.Shared.Experimental;
internal static class DynamicRoute
{
    internal const ushort Switch=136, Junction=424, Torch=4;
    internal static bool HasWire(Tile t) => t.BlueWire || t.RedWire || t.GreenWire || t.YellowWire;
    internal static bool SwitchOK(Tile t) => t.HasTile && t.type==Switch && t.frameX==54 && (t.frameY==0 || t.frameY==18) && t.BlueWire && !t.RedWire && !t.GreenWire && !t.YellowWire && !t.HasActuator && !t.IsActuated;
    internal static bool TorchOK(Tile t) => t.HasTile && t.type==Torch && t.frameY==0 && (t.frameX==0 || t.frameX==66);
    internal static bool JunctionOK(Tile t) => t.HasTile && t.type==Junction && t.frameY==0 && (t.frameX==18 || t.frameX==36);
    internal static bool SameTopology(Tile a,Tile b) => a.HasTile==b.HasTile && (!a.HasTile || a.type==b.type) && a.HasActuator==b.HasActuator && a.IsActuated==b.IsActuated && a.RedWire==b.RedWire && a.BlueWire==b.BlueWire && a.GreenWire==b.GreenWire && a.YellowWire==b.YellowWire;
    internal static bool SameState(Tile a,Tile b) => SameTopology(a,b) && (!a.HasTile || (a.frameX==b.frameX && a.frameY==b.frameY));
}
