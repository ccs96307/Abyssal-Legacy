using Godot;
using System;
using System.Linq;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

// Work on a private RGBA elevation, always in the same projected space as the
// walk sprite. Raised walls face south; floors follow the actual L/U perimeter.
internal sealed class TownRuinArt
{
    private const int Ink = 0x302735, Dark = 0x544250;
    private readonly int w, h;
    private readonly byte[] src, dst;
    private readonly Random rng;
    private TownRuinArt(Image art, int salt)
    {
        w = art.GetWidth(); h = art.GetHeight();
        src = art.GetData(); dst = new byte[src.Length]; rng = new Random(salt);
    }
    internal static void Paint(Image art, TownConstruction house, TownLoss loss)
    {
        if (loss.Condition == BuildingCondition.Sound) return;
        var painter = new TownRuinArt(art, loss.Salt);
        if (loss.Condition == BuildingCondition.Ruined) painter.Collapse(house, loss.Salt);
        else painter.Breach(house, loss.Damage, loss.Condition == BuildingCondition.Rebuilding);
        art.SetData(painter.w, painter.h, false, Image.Format.Rgba8, painter.dst);
        if (loss.Condition == BuildingCondition.Rebuilding) TownRepairArt.Paint(art, house, loss.Salt);
    }
    private int Index(int x, int y) => (y * w + x) * 4;
    private bool Solid(int x, int y) => (uint)x < w && (uint)y < h && src[Index(x, y) + 3] >= 128;
    private void Dot(int x, int y, int c)
    {
        if ((uint)x >= w || (uint)y >= h) return;
        int i = Index(x, y);
        dst[i] = (byte)(c >> 16); dst[i + 1] = (byte)(c >> 8); dst[i + 2] = (byte)c; dst[i + 3] = 255;
    }
    private void Box(int x, int y, int width, int height, int c)
    {
        for (int j = 0; j < height; j++) for (int i = 0; i < width; i++) Dot(x + i, y + j, c);
    }
    private void Line(int x, int y, int dx, int dy, int c, int thick = 1)
    {
        int n = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
        for (int i = 0; i <= n; i++) Box(x + dx * i / n, y + dy * i / n, thick, thick, c);
    }
    private int Aged(int x, int y, int burn)
    {
        int i = Index(x, y);
        int l = (src[i] * 2 + src[i + 1] * 3 + src[i + 2]) / 6;
        int Channel(int k, int baseTone) => Math.Min(255, (src[i + k] * (100 - burn) + (l * 49 / 100 + baseTone) * burn) / 100);
        return Channel(0, 30) << 16 | Channel(1, 23) << 8 | Channel(2, 32);
    }
    private void Timber(int x, int y, int dx, int dy)
    {
        Line(x - 2, y - 2, dx, dy, Ink, 6);
        Line(x - 1, y - 1, dx, dy, 0x80523d, 4);
        Line(x - 1, y - 1, dx, dy, 0xd1985b, 1);
        Box(x + dx - 1, y + dy, 3, 2, 0xf3cc89);
    }
    private void Stone(int x, int y, int size, int tint = 0)
    {
        int r = size / 2;
        int top = tint != 0 ? tint : rng.Next(3) switch { 0 => 0xd5b895, 1 => 0xb7a598, _ => 0x96888a };
        int slope = rng.Next(1, 4);
        for (int j = -r; j <= r; j++)
        {
            int left = x - size + Math.Abs(j + slope / 2) * slope / 2;
            int right = x + size - Math.Abs(j) * 2 / slope;
            for (int k = left; k <= right; k++) Dot(k, y + j,
                j == r || k == right || k == left ? Ink : j == -r ? 0xe3cda3 :
                k > right - size / 2 ? Dark : j > 1 ? 0x796365 : top);
        }
    }
    private void Crack(int x, int y, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            int dx = rng.Next(-6, 7), dy = rng.Next(3, 9);
            if (!Solid(x + dx, y + dy) || dst[Index(x + dx, y + dy) + 3] == 0) return;
            Line(x + 1, y, dx, dy, 0xb2977e);
            Line(x, y, dx, dy, Ink, i == 0 ? 2 : 1);
            if (i == 2) Line(x, y, -dx * 2, 3, Ink);
            x += dx; y += dy;
        }
    }

    private void Breach(TownConstruction b, int damage, bool worksite)
    {
        Array.Copy(src, dst, src.Length);
        var door = (Vector2I)b.Elevation.Portal - b.Elevation.Destination.Position;
        // Find an actual roof surface, even on recessed or multi-wing lots.
        var picks = b.Structure.Cells.OrderBy(p => p.X).ThenBy(p => p.Y).ToArray();
        int cx = picks[rng.Next(picks.Length)].X * 32 + 16 - b.Elevation.Destination.Position.X;
        int cy = 0;
        while (cy < h && !Solid(cx, cy)) cy++;
        cy += rng.Next(33, 82);
        int rx = 19 + damage / 2, ry = 17 + damage / 3;
        int skew = rng.Next(-4, 5);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            if (!Solid(x, y)) continue;
            int u = (x - cx) / 5 * 5, v = (y - cy) / 5 * 5;
            int d = Math.Abs(u + skew * v / 8) * 80 / rx + Math.Abs(v) * 85 / ry + Math.Abs((u * 7 + v * 3) % 29);
            int c = Aged(x, y, Math.Clamp(155 - d / 2, damage / 3, 97));
            if (d < 95 && (Math.Abs(x - door.X) > 28 || y < door.Y - b.Elevation.DoorHeight - 5))
            {
                int across = x + y * skew / 10 + 2 * w;
                int rib = across % 18;
                if ((across / 18) % 3 == 0 && v > 4) rib = 8;
                c = d > 83 ? 0x5b3b36 : rib == 2 ? 0xe0a568 : rib < 6 ? 0x915b39 :
                    y % 22 == 1 ? 0xb58353 : y % 22 < 5 ? 0x6a4035 : 0x29212d;
                if (worksite && y < cy && x > cx - rx / 2)
                {
                    int plank = (x + y / 6) % 12;
                    c = plank == 0 ? 0x563635 : plank == 1 ? 0xffdc90 : plank < 5 ? 0xd89b56 : 0xbe7947;
                }
            }
            Dot(x, y, c);
        }
        foreach (var cell in picks.Where(p => !b.Structure.Cells.Contains(p + Vector2I.Down)))
        {
            int x = cell.X * 32 + 13 - b.Elevation.Destination.Position.X;
            int y = cell.Y * 22 + 22 - b.Elevation.Destination.Position.Y;
            if (Math.Abs(x - door.X) < 36 || rng.Next(3) != 0) continue;
            Crack(x, y - 46, 6);
            for (int j = 0; j < 4; j++) Stone(x + rng.Next(-9, 10), y - 6 + rng.Next(3), rng.Next(3, 7));
        }
    }

    // A fallen section of tiles still attached to its battens, in local
    // ground perspective. Use the material of the missing roof.
    private void FallenRoof(int x, int y, int tile, int slope)
    {
        int width = rng.Next(30, 47);
        for (int j = 0; j < 24; j++)
        {
            int left = j / 5 % 3 * 4, right = width - j / 4 % 2 * 5;
            for (int i = left; i <= right; i++)
            {
                int seam = (i + j / 6 % 2 * 5) % 10;
                int c = j >= 21 || i == right || i == left || j == 0 ? Ink :
                    j == 20 ? 0xb77c55 : j % 6 == 5 || seam == 0 ? Dark :
                    j % 6 == 1 ? tile + 0x22241e : tile;
                Dot(x + i - j * slope / 3, y + j + (i - 20) * slope / 4, c);
            }
        }
    }

    private void Collapse(TownConstruction b, int salt)
    {
        var origin = b.Elevation.Destination.Position;
        var cells = b.Structure.Cells;
        var door = (Vector2I)b.Elevation.Portal - origin;
        var order = cells.OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
        int tile = b.Structure.RoofMaterial switch { "slate" => 0x627f91, "terracotta" => 0xb46447, _ => 0xad8363 };
        int[] floors = [0x594745, 0x674f47, 0x4d4145, 0x6e534a];
        foreach (var cell in order)
        {
            int x = 32 * cell.X - origin.X, y = 22 * cell.Y - origin.Y;
            Box(x, y, 32, 22, 0x42383c);
            for (int j = 0; j < 4; j++)
            {
                Box(x, y + 5 * j, 32, 4, floors[rng.Next(4)]);
                Box(x + rng.Next(20), y + j * 5, rng.Next(4, 12), 1, 0x71584e);
            }
            if (rng.Next(5) == 0) for (int j = 0; j < 4; j++)
                Box(x + rng.Next(7), y + 5 * j, rng.Next(12, 26), 5, Ink);
        }
        // Continuous stepped breaks instead of one isolated wall stub per cell.
        int Break(int pos, int phase)
        {
            int t = pos / 8;
            double shape = Math.Sin(t * .28 + phase) + .36 * Math.Sin(t * .83 + phase);
            return Math.Clamp(4 + (int)(shape * 4) + (t * 7 + phase) % 3, 1, 10) * 6;
        }
        void Wall(int x, int y, int z, bool original)
        {
            for (int j = 0; j < z; j++)
            {
                int k = y - j - 1;
                int seam = (x + j / 6 % 2 * 7) % 15;
                int c = original && Solid(x, k) ? Aged(x, k, 65)
                    : j % 6 == 0 || seam == 0 ? 0x614f53 : j % 6 == 5 ? 0xb69d83 : 0x91796e;
                Dot(x, k, j == z - 1 ? Ink : j == z - 2 ? 0xedd2a2 : j >= z - 4 ? 0xc2aa86 : j == z - 5 ? Dark : c);
            }
        }
        foreach (var row in order.GroupBy(p => p.Y))
        {
            int y = row.Key * 22 - origin.Y;
            foreach (var p in row)
            {
                int x = p.X * 32 - origin.X;
                if (!cells.Contains(p + Vector2I.Up))
                    for (int i = x; i < x + 32; i++) Wall(i, y + 6, Break(i, salt % 67), false);
                foreach (var side in new[] { Vector2I.Left, Vector2I.Right })
                {
                    if (cells.Contains(p + side)) continue;
                    int edge = x + (side.X < 0 ? 0 : 24);
                    for (int j = 0; j < 22; j += 3)
                    {
                        int z = Break(y + j, (salt % 41) + edge) / 2;
                        Box(edge, y + j - z, 8, z + 3, Dark);
                        Box(edge + 1, y + j - z, 6, 3, j % 9 == 0 ? 0x927469 : 0xd1b492);
                    }
                }
                int a = x + rng.Next(8, 24), t = y + rng.Next(7, 18);
                if (cells.Contains(p + Vector2I.Right) && rng.Next(6) == 0)
                    FallenRoof(x + 10, y - 7, tile, rng.Next(2) == 0 ? 1 : -1);
                if (rng.Next(5) < 2)
                {
                    int radius = rng.Next(8, 23);
                    for (int j = 0; j < radius; j++)
                    {
                        int px = Math.Clamp(a + rng.Next(-radius, radius), x + 10, x + 22);
                        Stone(px, t - 13 + j, rng.Next(5, 12), j % 4 == 1 ? tile : 0);
                    }
                }
                if (rng.Next(6) == 0)
                {
                    int sign = rng.Next(2) == 0 ? 1 : -1;
                    int reach = cells.Contains(p + Vector2I.Right * sign) ? 36 : 7;
                    Timber(a, t, sign * rng.Next(reach / 2, reach), -rng.Next(10, 50));
                }
            }
            foreach (var p in row.Where(p => !cells.Contains(p + Vector2I.Down)))
            {
                int start = p.X * 32 - origin.X;
                for (int x = start; x < start + 32; x++)
                {
                    int z = Break(x, (salt % 23) + 11);
                    if (y + 22 == door.Y && Math.Abs(x - door.X) < 26) z = Math.Min(z, 17);
                    Wall(x, y + 22, z, true);
                }
                if (rng.Next(2) == 0) Stone(start + 16, y + 16, 8);
            }
        }
        // Retain a connected remnant of the original wall and roof at a
        // corner. Clip against the real silhouette so courts stay open.
        int sideSign = salt % 2 == 0 ? 1 : -1;
        int reachPx = Math.Min((w - 56) * 2 / 3, 64 + salt % 90);
        int peak = salt % 4 == 1 ? 60 : TownProjection.ScreenHeight(b.Structure.WallHeight) + 55 + salt % 80;
        for (int i = 0; i < reachPx; i++)
        {
            int x = sideSign > 0 ? 28 + i : w - 29 - i;
            int column = (x + origin.X) / 32;
            int foot = order.Where(p => p.X == column).Max(p => p.Y + 1) * 22 - origin.Y;
            int height = peak * Math.Min(reachPx, (reachPx - i / 8 * 8) * 4 / 3) / reachPx
                + Break(x, salt % 65) / 3;
            if (b.Structure.Building.IsPlazaFront) height = Math.Min(height, 107 + i / 9 % 3 * 6);
            for (int j = 0; j < height; j++)
            {
                int y = foot - j - 1;
                if (!Solid(x, y)) break;
                int delta = height - j;
                Dot(x, y, delta == 1 ? Ink : delta < 4 ? 0xc0a084 : delta < 7 ? Dark :
                    Aged(x, y, Math.Max(49, 99 - delta)));
            }
            if (i % 26 == 14) Crack(x, foot - height + 7, 8);
        }
        if (b.Structure.Building.IsPlazaFront)
        {
            // The cracked, roofless clock bay remains the landmark in the wreckage.
            for (int x = door.X - 40; x <= door.X + 40; x++)
            {
                int z = 201 - Math.Max(0, x - door.X - 4) / 5 * 6 + (x / 6 % 3) * 3;
                Wall(x, door.Y, z, true);
            }
            Crack(door.X + 8, door.Y - 193, 10);
            Timber(door.X - 33, door.Y - 200, 9, -24);
        }
        // Threshold remains identifiable and physically sealed.
        Timber(door.X - 21, door.Y - 6, 35, -20);
        for (int j = 0; j < 14; j++) Stone(door.X + rng.Next(-21, 21), door.Y - 16 + j * 3 / 4, rng.Next(5, 11), j % 5 == 0 ? tile : 0);
    }
}
