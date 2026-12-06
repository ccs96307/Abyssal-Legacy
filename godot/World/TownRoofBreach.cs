using System;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

// Temporary surface coordinates for one standing, damaged building.
// U follows the ridge, V runs downhill. Nothing is retained by the walk view.
internal sealed class TownRoofBreach(Vector2I size)
{
    private readonly record struct TilePoint(int Plane, short U, short V, uint Color);
    private readonly TilePoint[] surface = new TilePoint[size.X * size.Y];
    private int planeCount;
    private uint[]? bareTiles;

    internal int ReservePlanes(int count)
    {
        int start = planeCount;
        planeCount += count;
        return start;
    }

    internal void Record(int x, int y, int plane, int u, int v, Color color, uint underSnow = 0)
    {
        if ((uint)x >= size.X || (uint)y >= size.Y) return;
        int i = x + y * size.X;
        surface[i] = new(plane, (short)(u + TownRoofTiles.Bias),
            (short)(v + TownRoofTiles.Bias), color.ToRgba32());
        if (underSnow != 0) bareTiles ??= new uint[surface.Length];
        if (bareTiles != null) bareTiles[i] = underSnow;
    }

    private static int Noise(int a, int b, int seed)
    {
        unchecked
        {
            uint k = (uint)(seed ^ (a * 73856093) ^ (b * 19349663));
            k ^= k >> 16; k *= 0x7feb352d; k ^= k >> 15; k *= 0x846ca68b;
            return (int)((k ^ (k >> 16)) & int.MaxValue);
        }
    }

    // Test against the finished elevation. Later wings, chimneys, gables and
    // clockwork can cover an otherwise valid tile sample.
    private bool Visible(int i, byte[] src)
    {
        var t = surface[i];
        if (t.Plane == 0 || src[i * 4 + 3] != 255) return false;
        for (int c = 0; c < 3; c++)
            if (Math.Abs(src[i * 4 + c] - (int)((t.Color >> (24 - c * 8)) & 255)) > 1) return false;
        return true;
    }

    // Two passes measure clearance from ornament, eave and plane boundaries.
    // Choose anywhere with enough room, including the lower and side slopes.
    private int[] Clearance(byte[] src)
    {
        int w = size.X;
        var dist = new int[surface.Length];
        int Neighbor(int i, int j) => surface[i].Plane == surface[j].Plane ? dist[j] : 0;
        for (int y = 1; y < size.Y - 1; y++) for (int x = 1; x < w - 1; x++)
        {
            int i = y * w + x;
            if (Visible(i, src)) dist[i] = 1 + Math.Min(Neighbor(i, i - 1), Neighbor(i, i - w));
        }
        for (int y = size.Y - 2; y > 0; y--) for (int x = w - 2; x > 0; x--)
        {
            int i = y * w + x;
            if (dist[i] > 0) dist[i] = Math.Min(dist[i], 1 + Math.Min(Neighbor(i, i + 1), Neighbor(i, i + w)));
        }
        return dist;
    }

    // Lobes share a seed-fixed spine. Increasing damage crosses more tile
    // thresholds; repairing never moves or rerolls the impact sites.
    private static double Score(TilePoint tile, TilePoint center, int seed, bool cedar)
    {
        const int w = TownRoofTiles.Width, h = TownRoofTiles.Height;
        int row = tile.V / h, stagger = (row & 1) * w / 2, col = (tile.U + stagger) / w;
        int chips = Noise(col, row, seed);
        double snap = cedar ? .50 : .70;
        double u = tile.U + snap * (col * w - stagger + w / 2 - tile.U) - center.U;
        double v = tile.V + snap * (row * h + h / 2 - tile.V) - center.V;
        u *= ((seed >> 8) % 2 == 0 ? -1 : 1) * (.85 + (seed % 23) * .015);
        v *= ((seed >> 10) % 2 == 0 ? -1 : 1) * (.78 + (seed % 29) * .016);
        u += v * ((seed % 13) - 6) * .045;
        static double Oval(double x, double y, int a, int b) => Math.Sqrt(x * x / (a * a) + y * y / (b * b));
        double shape = ((seed ^ (seed >> 13)) % 6) switch
        {
            0 => Oval(u, v - u * .14, 65, 18), // peeled course
            1 => Oval(u - Math.Abs(v) * .34, v, 21, 73), // crooked downhill split
            2 => Math.Min(Oval(u, v, 39, 37), Oval(u - 28, v + 19, 23, 31)),
            3 => Math.Min(Oval(u, v, 21, 52), Oval(u - 19, v + u * .7, 37, 15)), // fork
            4 => Math.Min(Oval(u, v, 29, 24), .22 + Oval(u + 47, v - 19, 22, 23)), // satellite
            _ => Oval(u + v * .54, v, 48, 39)
        };
        return shape + (chips % 31 - 15) * .01;
    }

    internal byte[] Paint(byte[] src, byte[] dst, string material, TownLoss loss)
    {
        int w = size.X, salt = loss.Salt;
        var clearance = Clearance(src);
        var holes = new byte[surface.Length];
        int Site(int seed, int other)
        {
            long best = 0;
            int hit = -1;
            for (int i = 0; i < surface.Length; i++)
            {
                if (clearance[i] < 4 || (other >= 0 &&
                    Math.Abs(i % w - other % w) + Math.Abs(i / w - other / w) < 94)) continue;
                long rank = (long)Math.Min(clearance[i], other < 0 ? 24 : 15) * Noise(i % w, i / w, seed);
                if (rank > best) { best = rank; hit = i; }
            }
            return hit;
        }
        int main = Site(salt, -1);
        if (main < 0) return holes;
        int extra = loss.Damage >= 51 + salt % 15 ? Site(salt ^ 71, main) : -1;
        bool cedar = material == "shingle";
        double extent = .56 + (loss.Damage - 25) * .012;
        for (int i = 0; i < surface.Length; i++)
        {
            if (clearance[i] < 2) continue;
            var p = surface[i];
            double score = p.Plane == surface[main].Plane ? Score(p, surface[main], salt, cedar) : 9;
            double secondary = extra >= 0 && p.Plane == surface[extra].Plane
                ? .40 + 1.7 * Score(p, surface[extra], salt ^ 71, cedar) : 9;
            double d = Math.Min(score, secondary) - extent;
            if (d < 0) holes[i] = (byte)(secondary < score ? 2 : 1);
            else if (d < .42 && bareTiles != null && bareTiles[i] != 0)
            {
                // Snow slips away from the opening, revealing the actual tile
                // courses underneath. Leave a blue cut edge and a bright lip.
                double rim = .17 + .05 * Math.Sin(p.U*.19 + p.V*.12);
                if (d < rim)
                {
                    int rgb = (int)(bareTiles[i] >> 8);
                    rgb = Shade(rgb, d < .04 || rim-d < .03 ? 68 : 85);
                    dst[i*4] = (byte)(rgb >> 16);
                    dst[i*4+1] = (byte)(rgb >> 8);
                    dst[i*4+2] = (byte)rgb;
                }
                else if (d < rim+.095)
                {
                    bool edgeShadow = d < rim+.035;
                    for (int c=0; c<3; c++)
                        dst[i*4+c] = (byte)(edgeShadow ? dst[i*4+c]*.76 :
                            dst[i*4+c]*.64 + 248*.36);
                }
            }
            else if (d < .42) // Localized soot, keeping the original tile pattern.
                for (int c = 0; c < 3; c++) dst[i * 4 + c] = (byte)(dst[i * 4 + c] * (.72 + d * .66));
        }
        int edge = material == "slate" ? 0xa1b6bd : cedar ? 0xd4ad76 : 0xe29060;
        for (int i = 0; i < holes.Length; i++)
        {
            if (holes[i] == 0) continue;
            var p = surface[i];
            var center = surface[holes[i] == 1 ? main : extra];
            int seed = holes[i] == 1 ? salt : salt ^ 71;
            int color = Interior(p, center, seed, loss.Condition == BuildingCondition.Rebuilding,
                loss.Damage, holes[i] == 2);
            // The upper lip casts a shadow into the opening. Splinters and
            // fired/cloven edges catch light only on the lower broken rim.
            if (holes[i - w] == 0 || holes[i - 1] == 0) color = 0x302632;
            else if (holes[i + w] == 0 || holes[i + 1] == 0) color = edge;
            else if (holes[i - 2 * w] == 0) color = 0x62463d;
            else if (holes[i + 2 * w] == 0) color = 0x684338;
            else if (i >= 5 * w && (holes[i - 3 * w] == 0 || holes[i - 5 * w] == 0))
                color = Shade(color, 64);
            dst[i * 4] = (byte)(color >> 16); dst[i * 4 + 1] = (byte)(color >> 8); dst[i * 4 + 2] = (byte)color;
        }
        return holes;
    }

    private static int Shade(int color, int percent)
    {
        int Tone(int channel) => ((color >> channel) & 255) * percent / 100;
        return Tone(16) << 16 | Tone(8) << 8 | Tone(0);
    }

    private static int Interior(TilePoint p, TilePoint center, int seed, bool repairs, int damage, bool satellite)
    {
        int u = p.U - center.U, v = p.V - center.V;
        int pitch = 24 + seed % 19;
        int rib = p.U % pitch;
        int beam = Noise(p.U / pitch, 0, seed);
        int split = v - (beam % 33 - 16) + rib / 2;
        if (repairs)
        {
            // Staggered cut ends or spaced battens, laid along the local
            // pitch. Each site keeps its repair direction as damage recedes.
            int across = seed % 3 == 0 ? p.V : p.U;
            int along = (seed % 3 == 0 ? u : v) * (seed % 2 == 0 ? 1 : -1);
            int strip = 10 + seed % 6, plank = across % strip;
            int end = Noise(across / strip, 1, seed) % 23 - 9;
            if (plank > 0 && (seed % 4 == 0 ? across / strip % 2 == 0 : along < end))
                return plank == 1 ? 0xf1ce8d : plank == strip - 1 ? 0x77412e :
                    along == end - 1 ? 0xf5d8a4 : plank < 4 ? 0xd99b59 : 0xbc7b4c;
        }
        // Missing tiles may expose intact sheathing. A larger impact tears
        // through those boards, starting on one irregular, splintered side.
        int course = p.V / 9, groove = p.V % 9;
        int board = Noise(course, 3, seed);
        int depth = (seed >> 5) % 3;
        int tear = (seed % 2 == 0 ? u : -u) + board % 21 - 10 + groove / 2;
        int tornEdge = damage - 51 + depth * 18 - (satellite ? 25 : 0);
        if (tear >= tornEdge)
        {
            int tone = groove == 0 ? 0x422f31 : groove == 1 ? 0xb08056 :
                tear - tornEdge < 2 ? 0xc7a074 : groove >= 7 ? 0x654332 : 0x885d43;
            return Shade(tone, 88 + board % 18);
        }
        if (rib < 6 && (beam % 3 == 0 || Math.Abs(split) > 8 + beam % 13))
            return rib == 0 || rib == 5 ? 0x39262d : Math.Abs(split) == 9 + beam % 13 ? 0xe4ba79 :
                rib == 1 ? 0xab7954 : rib < 4 ? 0x946043 : 0x674033;
        // Broken uneven laths flank dark open portions rather than a full grid.
        int n = Noise(p.V / 11, 2, seed), yy = p.V % 11;
        int tip = (n % 2 == 0 ? u : -u) - (n % 39 - 11) + yy / 3;
        if (tip > 0 && yy < 8 && n % 3 != 0)
            return tip < 3 ? 0xb78554 : yy == 0 ? 0x966644 : yy < 5 ? 0x704636 : 0x4d3230;
        // A second, recessed layer of dim joists gives the void depth.
        int joist = (p.U + pitch / 2) % pitch;
        int under = joist < 2 ? 0x685051 : joist < 6 ? 0x4b353a :
            joist < 10 ? 0x211b24 : 0x44323a;
        return Shade(under, Math.Clamp(91 + v / 2, 67, 112));
    }
}
