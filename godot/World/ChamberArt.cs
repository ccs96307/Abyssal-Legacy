using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

public static class ChamberArt
{
    public static void Dress(Node2D world, DungeonWorld map, Node2D player)
    {
        int floor = map.FloorIndex;
        var shade = floor switch
        {
            0 => "#d0d4d6", 1 => "#b7c8ce", 2 => "#d0b9b6", 3 => "#b0c5d2", 4 => "#bcb8ce", _ => "#b7acbc",
        };
        world.AddChild(new CanvasModulate { Color = new Color(shade) });
        var glow = new GradientTexture2D
        {
            Width = 224, Height = 224,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1, .5f),
            Gradient = new Gradient
            {
                Offsets = [0f, .45f, 1f],
                Colors = [Colors.White, new Color(1f, 1f, 1f, .38f), Colors.Transparent],
            },
        };

        void Light(Node2D parent, Vector2 pos, string color, float scale, float energy) =>
            parent.AddChild(new PointLight2D { Position = pos, Color = new Color(color), Texture = glow, TextureScale = scale, Energy = energy });

        Light(player, Vector2.Up * 10, "#ffe1ab", 1.8f, .45f);

        void Decal(string name, Vector2 point, float scale)
        {
            world.AddChild(new Sprite2D
            {
                Texture = GD.Load<Texture2D>($"res://Assets/Art/Landmarks/{name}.png"),
                Position = point, Scale = Vector2.One * scale, ZIndex = -6,
                SelfModulate = floor == 5 && name == "Compass" ? new Color("#84919f") : Colors.White,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            });
        }

        void Place(Vector2 foot, string name, bool featured = false)
        {
            var (width, support) = name switch
            {
                "GoldenArch" => (168f, 96f),
                "RedStandard" => (featured ? 148f : 123f, 70f),
                "Mycelium" => (featured ? 146f : 115f, 73f),
                "Reliquary" => (featured ? 152f : 128f, 74f),
                "Sentinel" => (featured ? 93f : 78f, 42f),
                "BrokenColumn" => (58f, 30f),
                "Barrel" => (49f, 29f),
                "Brazier" => (58f, 38f),
                _ => (132f, 66f),
            };
            if (!HasFooting(map, foot, support)) return;
            bool catacombPiece = name is "Brazier" or "BrokenColumn" or "Barrel";
            var texture = catacombPiece ? CatacombArt.Load(name == "Brazier" ? "BrazierBase" : name)
                : GD.Load<Texture2D>(name == "Reliquary" ? WorkshopProp.DungeonFixtures + "Reliquary.png"
                    : $"res://Assets/Art/Landmarks/{name}.png");
            var fixture = new Node2D { Name = $"Chamber{name}", Position = foot };
            var art = GroundedPropArt.CreateSprite(texture, Vector2.Zero, width, DungeonTint(floor));
            art.Name = "PropArt";
            fixture.AddChild(GroundedPropArt.CreateShadow(new Vector2(support * 1.2f, featured ? 19f : 15f)));
            fixture.AddChild(art);
            world.AddChild(fixture);
            float height = -art.GetRect().Position.Y * art.Scale.Y;
            if (name == "Brazier")
                DungeonFlame.Place(fixture, new Vector2(0, -height + 9f), 1.26f, glow, 1.14f, .48f);
            else if (name is "Mycelium" or "Reliquary" or "GoldenArch")
            {
                bool fungi = name == "Mycelium";
                Light(fixture, new Vector2(0, -height * .46f), fungi ? "#7cc5e0" : "#ffc680",
                    featured ? 1.4f : 1.03f, fungi ? .28f : .34f);
            }
            // The arch has an open approach. Its columns are the only solid footings.
            if (name == "GoldenArch")
            {
                AddFootprint(fixture, new Vector2(-support * .45f, -5), new Vector2(26, 15));
                AddFootprint(fixture, new Vector2(support * .45f, -5), new Vector2(26, 15));
            }
            else AddFootprint(fixture, new Vector2(0, -5), new Vector2(support, 15));
        }

        string feature = floor switch { 2 => "RedStandard", 3 => "Mycelium", 4 or 5 => "Reliquary", _ => "Sentinel" };
        var origin = map.GetSpawnPosition();
        var end = map.GetDescentPosition();
        Decal("Runner", end + Vector2.Down * 72, .86f);
        Place(end + Vector2.Up * 23, "GoldenArch", featured: true);
        Place(end + new Vector2(-110, -36), "Brazier");
        Place(end + new Vector2(110, -36), "Brazier");
        Decal("Compass", origin, .92f);
        Place(origin + new Vector2(-179, -56), feature, featured: true);
        Place(origin + new Vector2(-231, 143), floor == 3 ? "BrokenColumn" : "Brazier");
        Place(origin + new Vector2(255, -146), floor == 2 ? "Barrel" : "Sentinel");

        foreach (Vector2I cell in map.FurnishingSites)
        {
            Vector2 foot = DungeonWorld.CellCenter(cell);
            if (foot.DistanceSquaredTo(origin) < 370 * 370 || foot.DistanceSquaredTo(end) < 250 * 250
                || foot.DistanceSquaredTo(map.GetGuardianPosition()) < 330 * 330) continue;
            int index = (cell.X + cell.Y) % 5;
            string piece = index switch
            {
                0 when floor != 3 => "Brazier",
                1 when floor == 2 => "Barrel",
                1 when floor >= 4 => "Sentinel",
                0 or 1 or 2 when floor == 3 => "BrokenColumn",
                2 => "BrokenColumn",
                _ => feature,
            };
            Place(foot, piece);
        }
        if (floor == 5)
        {
            var throne = map.GetGuardianPosition();
            Decal("Compass", throne, 1.48f);
            Light(world, throne + Vector2.Up * 38, "#9bdfcc", 1.8f, .53f);
            Place(throne + new Vector2(-185, -68), "Sentinel", featured: true);
            Place(throne + new Vector2(185, -68), "Sentinel", featured: true);
        }
    }

    internal static Color DungeonTint(int floor) => floor switch
    {
        1 => new Color("#e5dbcd"),
        2 => new Color("#f3dcc9"),
        3 => new Color("#ccdee9"),
        4 or 5 => new Color("#d8d1e3"),
        _ => Colors.White,
    };

    private static bool HasFooting(DungeonWorld map, Vector2 foot, float support)
    {
        if (!map.IsBuildableRoomFloor(DungeonWorld.WorldToCell(foot))) return false;
        for (int side = -1; side <= 1; side += 2)
        {
            var sample = foot + new Vector2(side * support * .5f, -6);
            if (!map.IsBuildableRoomFloor(DungeonWorld.WorldToCell(sample))) return false;
        }
        return true;
    }

    private static void AddFootprint(Node2D fixture, Vector2 origin, Vector2 size)
    {
        var body = new StaticBody2D { Name = "Footprint", Position = origin, CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = size } });
        fixture.AddChild(body);
    }
}
