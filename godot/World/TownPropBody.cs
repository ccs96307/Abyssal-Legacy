using Godot;

namespace AbyssalLegacy;

// Contact patches in plan pixels. The source art includes height above ground;
// only its base should block a traveller. Unproject that depth exactly once.
internal readonly record struct TownPropBody(Rect2 Bounds, bool Round)
{
    internal static TownPropBody From(string key, Rect2I sprite)
    {
        float h = sprite.Size.Y;
        var (width, depth, round) = key switch
        {
            "civic_basin"   => (.94f, .43f * h, true),
            "civic_linden"  => (.32f, .11f * h, true),
            "civic_cherry"  => (.46f, .20f * h, true),
            "civic_lamp"    => (.98f, 15f, true),
            "oak_bench"     => (.98f, .48f * h, false),
            "civic_stall"   => (.94f, .30f * h, false),
            "civic_flowers" => (.94f, .47f * h, true),
            _               => (.94f, .53f * h, false),
        };
        var size = new Vector2(width * sprite.Size.X, depth / TownProjection.DepthScale);
        return new(new Rect2(new Vector2(sprite.GetCenter().X - size.X / 2, sprite.End.Y - size.Y), size), round);
    }

    internal bool Blocks(Vector2 center, float radius = 7f)
    {
        Vector2 half = Bounds.Size * .5f;
        Vector2 nearest = ((center - Bounds.GetCenter()).Abs() - Vector2.One * radius).Max(Vector2.Zero);
        return nearest.X < half.X && nearest.Y < half.Y
            && (!Round || (nearest / half).LengthSquared() < 1f);
    }
}
