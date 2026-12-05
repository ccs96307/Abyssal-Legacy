using System;
using Godot;

namespace AbyssalLegacy;

internal static class SurfaceLandingArt
{
    // Compose in projected pixels before the deck is painted. Semi-transparent
    // water accents preserve the animated current underneath the pilings.
    internal static void Paint(Image layer, SurfaceTownPlan plan, OverworldState world, Image paving)
    {
        var frame = new Rect2I(Vector2I.Zero, layer.GetSize());
        float Water(Vector2I at) => SurfaceHarbor.Water(world, plan.Origin,
            TownProjection.UnprojectGround(at));
        // The carved wooden cap narrows before it meets the road. A course
        // of stone tucked underneath prevents a thin strip of grass showing
        // between the sprite and the rounded paving on the dry bank.
        foreach (var span in plan.Bridges)
        {
            var along = span.Horizontal ? Vector2I.Right : Vector2I.Down;
            var side = span.Horizontal ? Vector2I.Down : Vector2I.Right;
            foreach (int sign in new[] { -1, 1 })
            {
                var end = (Vector2I)((sign < 0 ? span.Start : span.End) / SurfaceTownPlan.Scale).Round();
                for (int t = -8; t < 11; t++)
                for (int k = -18; k <= 18; k++)
                {
                    var at = end + along * (t * sign) + side * k;
                    if (!frame.HasPoint(at) || (Math.Abs(k) > 16 && t > 8)) continue;
                    if (t >= 0 && Water(at) > .45f) continue;
                    var uv = (Vector2I)TownProjection.UnprojectGround(at).Floor();
                    var stone = paving.GetPixel(uv.X % paving.GetWidth(), uv.Y % paving.GetHeight());
                    if (t == 10 || Math.Abs(k) == 18) stone = stone.Darkened(.30f);
                    else if (t == 9 || k == -17) stone = stone.Lightened(.18f);
                    layer.SetPixelv(at, stone);
                }
            }
        }
        foreach (var dock in plan.Town.Docks)
        {
            var deck = new Rect2(TownProjection.Ground(dock.Deck.Position), TownProjection.Ground(dock.Deck.Size));
            var shade = new Rect2(deck.Position + new Vector2(6, 15), deck.Size);
            var zone = ((Rect2I)shade.Grow(6)).Intersection(frame);
            for (int y = zone.Position.Y; y < zone.End.Y; y++)
            for (int x = zone.Position.X; x < zone.End.X; x++)
            {
                var p = new Vector2I(x,y);
                if (deck.HasPoint(p) || layer.GetPixelv(p).A > .15f || Water(p) < .5f) continue;
                var offset = ((Vector2)p - shade.GetCenter()).Abs() - shade.Size * .5f;
                float fade = Mathf.SmoothStep(-2f,6f,Math.Max(offset.X,offset.Y));
                layer.SetPixelv(p, new Color(.035f,.13f,.20f,.56f*(1f-fade)));
            }
            foreach (int sign in new[] { -1, 1 })
            {
                var anchor = (Vector2I)TownProjection.Ground(dock.End - dock.Axis * 6
                    + dock.Side * (dock.Width/2 * sign)).Round() + Vector2I.Down * 8;
                for (int y = -8; y <= 8; y++)
                for (int x = -16; x <= 16; x++)
                {
                    int radius = x*x + 4*y*y;
                    if (!(radius is >= 61 and <= 88 || (y > 1 && radius is >= 163 and <= 200))) continue;
                    var p = anchor + new Vector2I(x,y);
                    if (!frame.HasPoint(p) || Water(p) < .51f || layer.GetPixelv(p).A > .8f) continue;
                    layer.SetPixelv(p,new Color(.79f,.94f,.84f,radius < 100 ? .68f : .43f));
                }
            }
        }

        // A shallow tidal flat may offer a beach exit but no water deep enough
        // for a pier. Let the street pattern disappear under windblown sand.
        if (plan.Town.Docks.Length != 0) return;
        foreach (var beach in TownDock.Plan(plan.Town))
        {
            if (SurfaceHarbor.Water(world,plan.Origin,beach.End) >= .5f) continue;
            var origin = TownProjection.Ground(beach.Approach);
            var drift = new FastNoiseLite { Seed = plan.Town.Streets.Seed, Frequency = .037f };
            var axis = beach.Axis;
            for (int t = 0; t < 150; t++)
            for (int k = -29; k <= 29; k++)
            {
                var at = (Vector2I)origin.Round() + axis * t + beach.Side * k;
                if (!frame.HasPoint(at) || layer.GetPixelv(at).A > .1f) continue;
                var local = (Vector2I)TownProjection.UnprojectGround(at).Round();
                float progress = (local - beach.Approach).Length() / 150f;
                float lateral = Math.Abs(k) / (axis.X == 0 ? 30f : 21f);
                float exposed = 1.1f - progress - .78f * lateral * lateral +
                    drift.GetNoise2D(at.X,at.Y) * .56f;
                if (exposed < 0 || Water(at) > .45f) continue;
                var color = paving.GetPixel(local.X % paving.GetWidth(),local.Y % paving.GetHeight());
                color.A = Mathf.SmoothStep(.08f,.60f,exposed) * .86f;
                layer.SetPixelv(at,color);
            }
            drift.Dispose();
        }
    }
}
