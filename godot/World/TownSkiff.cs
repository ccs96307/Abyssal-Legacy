using System;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

internal readonly record struct TownSkiff(Vector2I Center, Vector2I Bow, Vector2I Anchor)
{
    private const int HalfLength = 54;
    private const int Beam = 22;
    internal static TownSkiff? Moor(TownPlan coast, TownDock dock)
    {
        // Prefer alongside. A shallow bay sometimes has room for a boat
        // parallel to the beach instead. Test the whole berth, not the center.
        foreach (bool parallel in new[] { true, false })
        foreach (int side in new[] { -1, 1 })
        {
            var normal = dock.Side * side;
            var bow = parallel ? dock.Axis : -normal;
            var center = dock.End - dock.Axis * (parallel ? 57 : 18)
                + normal * (dock.Width / 2 + (parallel ? Beam : HalfLength) + 14);
            var reach = bow.Abs() * HalfLength + new Vector2I(bow.Y, bow.X).Abs() * Beam;
            var first = ((Vector2)(center - reach - Vector2I.One * 6) / 32).Floor();
            var last = ((Vector2)(center + reach + Vector2I.One * 6) / 32).Floor();
            if (first.X < 0 || first.Y < 0 || last.X >= coast.Width || last.Y >= coast.Height) continue;
            bool wet = true;
            for (int y = (int)first.Y; y <= last.Y && wet; y++)
            for (int x = (int)first.X; x <= last.X; x++)
                if (coast.TerrainCost[y * coast.Width + x] < 20) { wet = false; break; }
            if (wet) return new(center, bow, dock.End - dock.Axis * 6 + normal * (dock.Width / 2));
        }
        return null;
    }

    internal Vector2I Position => (Vector2I)TownProjection.Ground(Center).Round();
    internal void PaintRope(Image canvas, Vector2I origin)
    {
        var a = TownProjection.Ground(Anchor) - (Vector2)origin - Vector2.Down * 10;
        var b = TownProjection.Ground(Center + Bow * 46) - (Vector2)origin - Vector2.Down * 7;
        for (int i = 0; i <= 100; i++)
        {
            float t = i * .01f;
            var p = (Vector2I)(a.Lerp(b, t) + Vector2.Down * (20 * t * (1 - t))).Round();
            canvas.SetPixelv(p + Vector2I.Down, new Color("#624539"));
            canvas.SetPixelv(p, new Color("#dfbc85"));
        }
    }

    // Project the hull and gunwale from the same plan view in all four
    // orientations. Vertical layers keep the boat upright on opposite banks.
    internal Image Draw()
    {
        var image = Image.CreateEmpty(128, 104, false, Image.Format.Rgba8);
        var across = new Vector2I(-Bow.Y, Bow.X);
        var ink = new Color("#382739");
        for (int lift = -4; lift <= 7; lift++)
        for (int y = -42; y <= 42; y++)
        for (int x = -60; x <= 60; x++)
        {
            var p = new Vector2(x, y / TownProjection.DepthScale);
            float s = p.Dot(Bow), t = p.Dot(across);
            float n = (s + 6) / 60;
            float edge = Math.Min(s + HalfLength, Beam * (1 - n * n) - Math.Abs(t));
            if (edge < -4 || s > HalfLength + 3) continue;
            Color color;
            if (lift == -4)
                color = edge < -2 ? new Color(.48f,.81f,.84f,.52f) : new Color(.04f,.14f,.22f,.67f);
            else if (edge < 0 || lift < 0) continue;
            else if (lift < 7)
                color = lift switch
                {
                    0 => ink, 2 => new("#206b73"), 3 => new("#2b8b87"),
                    5 => new("#e8ad5b"), _ => new("#493541")
                };
            else
            {
                int rib = Mathf.PosMod((int)t, 6);
                float seat = Math.Min(Math.Abs(s + 23), Math.Abs(s - 12));
                color = edge switch
                {
                    < 1.5f => ink, < 3.1f => new("#ffdc91"), < 4.6f => new("#b97538"),
                    < 6f => new("#643732"), _ => rib == 0 ? new("#76422f") : new("#995930")
                };
                if (edge >= 4 && (seat <= 5 || s > 34 || s < -42))
                    color = seat >= 4 && seat <= 5 ? ink : seat >= 2 && seat <= 3
                        ? new("#fed28a") : new("#c8874d");
                // A paddle rests diagonally across both thwarts.
                if (s > -37 && s < 32 && Math.Abs(t + s * .27f) < (s < -20 ? 4 : 2))
                    color = t + s * .27f > 0 ? new("#704135") : new("#ffdca0");
            }
            image.SetPixel(64+x, 52+y-lift, color);
        }
        return image;
    }
}
