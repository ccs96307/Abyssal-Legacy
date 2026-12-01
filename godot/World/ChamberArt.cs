using Godot;

namespace AbyssalLegacy;

public static class ChamberArt
{
    public static void Dress(Node2D world, DungeonWorld map, Node2D player)
    {
        int floor = map.FloorIndex;
        string feature = floor switch { 2 => "RedStandard", 3 => "Mycelium", 4 or 5 => "Reliquary", _ => "Sentinel" };
        var shade = floor switch {
            0 => "#d0d4d6", 1 => "#b7c8ce", 2 => "#d0b9b6", 3 => "#b0c5d2",
            4 => "#bcb8ce", _ => "#b7acbc"
        };
        world.AddChild(new CanvasModulate { Color = new Color(shade) });
        var glow = new GradientTexture2D {
            Width = 224, Height = 224, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1,.5f),
            Gradient = new Gradient { Offsets = new float[] { 0, .45f, 1 }, Colors = new[] {
                Colors.White, new Color(.5f,.5f,.5f), Colors.Black } }
        };
        void Light(Node2D parent, Vector2 pos, string color, float scale, float energy) =>
            parent.AddChild(new PointLight2D { Position = pos, Color = new Color(color), Texture = glow, TextureScale = scale, Energy = energy });
        Light(player, Vector2.Up * 10, "#ffe1ab", 1.8f, .45f);

        Texture2D Texture(string piece) => GD.Load<Texture2D>($"res://Assets/Art/Landmarks/{piece}.png");
        void Decal(string name, Vector2 point, float scale = 1)
        {
            world.AddChild(new Sprite2D { Texture = Texture(name), Position = point, Scale = Vector2.One * scale,
                ZIndex = -6, SelfModulate = floor == 5 && name == "Compass" ? new Color("#84919f") : Colors.White, TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
        }
        void Place(Vector2 foot, string name, bool luminous = false)
        {
            if (!map.IsWalkable(DungeonWorld.WorldToCell(foot))) return;
            var tex = name == "Brazier" ? CatacombArt.Load("BrazierBase") : Texture(name);
            world.AddChild(new Sprite2D {
                Texture = tex, Position = foot + new Vector2(tex.GetWidth() * .08f, 4),
                Scale = new Vector2(.92f,.21f), Skew = -.38f, ZIndex = -5,
                SelfModulate = new Color(.04f,.07f,.08f,.40f), TextureFilter = CanvasItem.TextureFilterEnum.Nearest
            });
            var figure = new Sprite2D { Texture = tex, Position = foot, Offset = new Vector2(0, -tex.GetHeight() * .41f),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
            world.AddChild(figure);
            if (name == "Brazier") DungeonFlame.Place(figure, new Vector2(0, -73), 2.55f, glow, 1.35f, .50f);
            else if (luminous) Light(figure, new Vector2(0, -32), name is "Wyrdwood" or "Mycelium" ? "#86e6db" : "#ffca85", 1.55f, .46f);
            var body = new StaticBody2D { CollisionLayer = 1, CollisionMask = 0 };
            body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(tex.GetWidth() * .62f, 16) } });
            figure.AddChild(body);
        }

        var origin = map.GetSpawnPosition();
        var end = map.GetDescentPosition();
        Decal("Runner", end + Vector2.Down * 72, .86f);
        Place(end + Vector2.Up * 23, "GoldenArch", true);
        Place(end + new Vector2(-94, -38), "Brazier", true);
        Place(end + new Vector2(94, -38), "Brazier", true);
        Decal("Compass", origin, .92f);
        if (floor == 0)
        {
            Place(origin + new Vector2(-168, -46), "PilgrimTent", true);
            Place(origin + new Vector2(-230, 128), "Wyrdwood", true);
            Place(origin + new Vector2(34, -139), "Sentinel");
            Place(origin + new Vector2(276, 204), "RedStandard");
        }
        else
        {
            Place(origin + new Vector2(-179,-56), feature, true);
            Place(origin + new Vector2(-227,135), floor == 3 ? "Wyrdwood" : "Brazier", true);
            Place(origin + new Vector2(255,-146), floor == 2 ? "PilgrimTent" : "Sentinel");
        }
        foreach (Vector2I cell in map.FurnishingSites)
        {
            Vector2 foot = ((Vector2)cell + Vector2.One * .5f) * DungeonWorld.TileSize;
            if (foot.DistanceSquaredTo(origin) < 370 * 370 || foot.DistanceSquaredTo(end) < 250 * 250 ||
                foot.DistanceSquaredTo(map.GetGuardianPosition()) < 330 * 330) continue;
            var piece = ((cell.X + cell.Y) % 5) switch { 0 => "Brazier", 1 => "Wyrdwood", 2 => "Sentinel", _ => feature };
            Place(foot, piece);
        }
        if (floor == 5)
        {
            var throne = map.GetGuardianPosition();
            Decal("Compass", throne, 1.48f);
            Light(world, throne + Vector2.Up * 38, "#9bdfcc", 1.8f, .53f);
            Place(throne + new Vector2(-185,-68), "Sentinel", true);
            Place(throne + new Vector2(185,-68), "Sentinel", true);
        }
    }
}
