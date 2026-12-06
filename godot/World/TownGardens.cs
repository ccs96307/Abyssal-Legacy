using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

internal static class TownGardens
{
    // Wildflowers are planted on parcel grass itself. A coarse occupancy map is
    // used only for safe placement; it never becomes visible in the artwork.
    internal static void Plant(Image canvas, ProceduralTownExperiment town,
        Func<int, int, bool> paved, HashSet<Vector2I> reserved, List<TownPropBody> bodies, Rect2[] silhouettes,
        Func<Vector2, Vector2>? climateAt = null)
    {
        if (town.Axis is null) return;
        const int step = 4;
        int width = canvas.GetWidth(), height = canvas.GetHeight();
        int gw = width / step, gh = height / step;
        var allowed = new bool[gw * gh];
        var parcels = town.Layout.Parcels.SelectMany(p => p.Cells).ToHashSet();
        for (int gy = 0; gy < gh; gy++)
            for (int gx = 0; gx < gw; gx++)
            {
                var cell = new Vector2I(gx / 8, gy / 8);
                allowed[gy * gw + gx] = parcels.Contains(cell) && !reserved.Contains(cell)
                    && !town.Layout.ReservedCells.Contains(cell)
                    && !town.Layout.RoadCells.Contains(cell)
                    && !town.Layout.BlockedTerrainCells.Contains(cell)
                    && !paved(gx * step + 2, gy * step + 2);
            }

        // Furniture and house bases retain a generous clear halo around them.
        foreach (var body in bodies)
        {
            Rect2 clear = body.Bounds.Grow(body.Round ? 18 : 34);
            int x0 = Math.Max(0, (int)Math.Floor(clear.Position.X / step));
            int y0 = Math.Max(0, (int)Math.Floor(clear.Position.Y / step));
            int x1 = Math.Min(gw - 1, (int)Math.Ceiling(clear.End.X / step));
            int y1 = Math.Min(gh - 1, (int)Math.Ceiling(clear.End.Y / step));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) allowed[y * gw + x] = false;
        }

        var rng = new Random(town.Streets.Seed ^ 0x5A17D31);
        int free = allowed.Count(v => v);
        int target = Math.Clamp(free / 245, 0, 180);
        var holly = new List<Vector2I>();
        var centers = new List<Vector2I>(target);
        var occupied = new bool[allowed.Length];
        int attempts = Math.Max(300, target * 90);
        for (int n = 0; n < attempts && centers.Count < target; n++)
        {
            int index = rng.Next(allowed.Length);
            if (!allowed[index] || occupied[index]) continue;
            int gx = index % gw, gy = index / gw;
            // Leave a safe margin for the full leaf and flower silhouette.
            if (!FootprintClear(gx, gy, 6, 6, allowed, gw, gh)) continue;
            var pos = new Vector2I(gx * step + 2, gy * step + 2);
            bool near = false;
            foreach (var other in centers)
            {
                int dx = pos.X - other.X, dy = pos.Y - other.Y;
                if (dx * dx + dy * dy < 48 * 48) { near = true; break; }
            }
            if (near) continue;
            var climate = climateAt?.Invoke(pos) ?? Vector2.Zero;
            // Small winter drifts follow the street, with open snow between them.
            // Keep the meadow RNG and its placement independent of these accents.
            if (climate.Y >= .42f && holly.Count < 64 &&
                !holly.Any(c => (c-pos).LengthSquared() < 115*115))
            {
                var border = new Vector2(28,24);
                var bloom = new Rect2(TownProjection.Ground(pos)-border,2*border);
                if (silhouettes.Any(r => r.Intersects(bloom))) continue;
                for (int i=0; i<8; i++)
                {
                    Vector2I q = pos + (Vector2I)(Vector2.Right.Rotated(i*Mathf.Pi/4)*53);
                    if ((uint)q.X >= width || (uint)q.Y >= height || !paved(q.X,q.Y)) continue;
                    holly.Add(pos);
                    break;
                }
            }
            if (climate.Y > .30f || climate.X > .66f) continue;
            centers.Add(pos);
            int mark = Math.Max(0, gy - 11), endY = Math.Min(gh, gy + 12);
            for (int y = mark; y < endY; y++)
                for (int x = Math.Max(0, gx - 10); x < Math.Min(gw, gx + 11); x++)
                    occupied[y * gw + x] = true;
        }

        foreach (var center in centers)
            TownGardenArt.PaintClump(canvas, center, rng);
        foreach (var pos in holly)
            if (!centers.Any(c => (c-pos).LengthSquared() < 54*54))
                WinterDrift(canvas, pos, rng);
        GD.Print($"TOWN_MEADOW seed={town.Streets.Seed} clumps={centers.Count} winter_candidates={holly.Count}");
    }

    // Low branches embedded in the snow. All painted pixels stay within
    // the checked 24px radius, including the isolated trailing sprig.
    private static void WinterDrift(Image canvas, Vector2I p, Random rng)
    {
        Color deep = new("355764"), pine = new("39766a"), mint = new("71ab91"),
            frost = new("bedde3"), light = new("fff6e4"), berry = new("c13e46");
        int side = rng.Next(2)*2-1;
        void Sprig(int x,int y,int r)
        {
            for (int dx=-r; dx<=r; dx++)
            {
                int a = Math.Abs(dx);
                int top = -r+a*2/3+(a%4==2 ? 2:0);
                for (int dy=top; dy<=r/2-a/4; dy++)
                {
                    var c = dy==r/2-a/4 ? deep : dy-top<2 ? (dx<=0 ? light:frost)
                        : dy-top<4 ? mint : pine;
                    canvas.SetPixel(x+dx,y+dy,c);
                }
            }
            canvas.FillRect(new Rect2I(x-2,y-3,4,4),berry);
            canvas.SetPixel(x-2,y-2,light);
        }
        // Flowering hellebores emerge through gaps between the deeper drifts.
        // Keep the foliage below the traveller and group flower colour by bed.
        if (rng.Next(3) != 0)
        {
            Color petal = rng.Next(2)==0 ? new("d87f92") : new("ac91c9");
            Color throat = new("ffce64");
            int n = rng.Next(3,6);
            for (int i=0;i<n;i++)
            {
                int dxStem = i switch {0 => -3, 1 => 7, 2 => -10, 3 => 2, _ => 13};
                int x = p.X+side*(dxStem+rng.Next(-2,2));
                int h = rng.Next(8,14);
                int y = p.Y+(-4+i*4)+rng.Next(-1,2);
                canvas.FillRect(new Rect2I(x-1,y-h,2,h),deep);
                for (int j=-5;j<=5;j++)
                {
                    int t = Math.Abs(j);
                    int row = y-(t*t)/5;
                    canvas.SetPixel(x+j,row,deep);
                    for (int k=1; k<=Math.Min(4,7-t); k++)
                        canvas.SetPixel(x+j,row-k,k<=2 ? pine : mint);
                }
                // A nodding cup frames the warm centre.
                y -= h;
                for (int dx=-4;dx<=4;dx++)
                for (int dy=-5;dy<=5;dy++)
                {
                    int r = dx*dx+dy*dy;
                    if (r>23 || (dy==-3 && Math.Abs(dx)==3)) continue;
                    var c = r<=3 ? throat : dy<-1 ? petal.Lerp(light,.66f) :
                        dy>2 ? petal.Darkened(.24f) : petal;
                    canvas.SetPixel(x+dx,y+dy,c);
                }
            }
            return;
        }
        Sprig(p.X-side*4,p.Y-6,11);
        Sprig(p.X+side*5,p.Y+rng.Next(1,5),9);
        if (rng.Next(3)!=0) Sprig(p.X-side*11,p.Y+4,8);
        if (rng.Next(2)==0) Sprig(p.X+side*16,p.Y-5,4);
    }

    private static bool FootprintClear(int gx, int gy, int rx, int ry, bool[] allowed, int w, int h)
    {
        for (int y = gy - ry; y <= gy + ry; y++)
            for (int x = gx - rx; x <= gx + rx; x++)
            {
                if ((uint)x >= w || (uint)y >= h) return false;
                if ((x - gx) * (x - gx) * ry * ry + (y - gy) * (y - gy) * rx * rx
                    <= rx * rx * ry * ry && !allowed[y * w + x]) return false;
            }
        return true;
    }
}
