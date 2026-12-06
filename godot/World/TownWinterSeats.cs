using System;
using System.Collections.Generic;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

// Paint only beneath existing benches. No collision or prop layout changes.
internal static class TownWinterSeats
{
    internal static void Paint(Image canvas, Image stone, ProceduralTownExperiment town,
        List<TownStreetProp> props, List<TownPropBody> bodies, HashSet<Vector2I> reserved,
        Func<int,int,bool> street, Func<Vector2,Vector2>? climate)
    {
        if (climate == null) return;
        int width = canvas.GetWidth(), height = canvas.GetHeight();
        var painted = new HashSet<Vector2I>();
        for (int i = 0; i < props.Count; i++)
        {
            if (props[i].AssetKey != "oak_bench") continue;
            var box = bodies[i].Bounds;
            var p = (Vector2I)box.GetCenter() + Vector2I.Down * 5;
            if (climate(p).Y < .40f || street(p.X,p.Y)) continue;
            int rx = (int)box.Size.X/2 + 12, ry = (int)box.Size.Y/2 + 18;
            bool Safe(Vector2I point)
            {
                if ((uint)point.X >= width || (uint)point.Y >= height) return false;
                var cell = point/32;
                if (reserved.Contains(cell) || town.Layout.BlockedTerrainCells.Contains(cell)
                    || town.Streets.TerrainCost[cell.Y*town.Streets.Width+cell.X] >= 20) return false;
                return true;
            }
            // Connect the front or either end to the nearest clear curb.
            Vector2I facing = Vector2I.Zero;
            int gap = 80;
            foreach (var dir in new[] {Vector2I.Down, Vector2I.Left, Vector2I.Right})
            {
                Vector2I start = p + dir * (dir.Y == 0 ? rx : ry);
                Vector2I side = new(-dir.Y, dir.X);
                for (int t = 0; t < gap; t++)
                {
                    Vector2I q = start + dir*t;
                    if (!Safe(q) || !Safe(q+side*14) || !Safe(q-side*14)) break;
                    bool clear = true;
                    for (int j=0; j<bodies.Count && clear; j++)
                        if (j != i && bodies[j].Blocks(q,14)) clear = false;
                    if (!clear) break;
                    if (!street(q.X,q.Y)) continue;
                    facing = dir;
                    gap = t;
                    break;
                }
            }
            var rim = new Color("78858b");
            var ice = new Color("d6e4ea");
            void Paver(Vector2I q, int edge)
            {
                if (edge < 0 || !Safe(q) || street(q.X,q.Y)) return;
                Color c = stone.GetPixel(q.X*4/3 % stone.GetWidth(),q.Y*4/3 % stone.GetHeight());
                canvas.SetPixel(q.X,q.Y,edge < 2 ? rim : edge < 4 ? ice :
                    box.HasPoint(q) ? c.Darkened(.22f) : c.Lerp(ice,.09f));
                painted.Add(q/32);
            }
            for (int y=-ry; y<=ry; y++)
            for (int x=-rx; x<=rx; x++)
            {
                int a = rx-Math.Abs(x), b = ry-Math.Abs(y);
                Paver(p+new Vector2I(x,y),Math.Min(Math.Min(a,b),a+b-10));
            }
            if (facing != Vector2I.Zero && gap > 0)
            {
                int steps = Math.Max(1,(gap+10)/22);
                for (int t=0; t<gap; t++)
                for (int s=-13; s<=13; s++)
                {
                    int step = t*steps/gap;
                    int edge = Math.Min(t-step*gap/steps-2,(step+1)*gap/steps-t-2);
                    var q = p + facing*((facing.Y==0 ? rx:ry)+t) + new Vector2I(-facing.Y,facing.X)*s;
                    int side = 13-Math.Abs(s);
                    Paver(q, gap<16 ? side : Math.Min(Math.Min(edge,side),edge+side-3)*2);
                }
            }
        }
        reserved.UnionWith(painted);
    }
}
