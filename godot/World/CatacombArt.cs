using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

/// <summary>Optional visual treatment for the first dungeon floor.</summary>
internal static partial class CatacombArt
{
    private const string AssetDirectory = "res://Assets/Art/DungeonTiles/Catacomb/";
    internal static Texture2D Load(string piece)
    {
        string directory = piece is "Arch" or "Portcullis" or "Stair" or "BrokenColumn" or "Barrel"
            ? AssetDirectory + "Detail/" : AssetDirectory;
        return GD.Load<Texture2D>(directory + piece + ".png");
    }

    internal static void Dress(Node2D world, DungeonWorld map, Node2D player)
    {
        world.AddChild(new CanvasModulate { Color = new Color("#8e8d94") });
        var glow = new GradientTexture2D
        {
            Width = 192,
            Height = 192,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f, .5f),
            FillTo = new Vector2(1f, .5f),
            Gradient = new Gradient
            {
                Offsets = new[] { 0f, .46f, 1f },
                Colors = new[] { Colors.White, new Color(1f, 1f, 1f, .36f), Colors.Transparent },
            },
        };
        AddLight(player, glow, new Vector2(0, -12), "#decee0", 2.1f, .32f);
        var stair = Load("Stair");
        var column = Load("BrokenColumn");
        var barrel = Load("Barrel");
        var sconce = Load("SconceBase");
        var portcullis = Load("Portcullis");
        var spawn = map.GetSpawnPosition();
        var exit = map.GetDescentPosition();

        var stairs = Place(world, stair, exit + new Vector2(0, 32), 116);
        stairs.ZIndex = -5;
        // The feet can reach the interaction point, with the raised back rim blocking passage.
        AddFootprint(world, exit + Vector2.Up * 27, 92, 18, "StairRimFootprint");
        foreach (int side in new[] { -1, 1 })
        {
            Vector2 foot = exit + new Vector2(side * 104, -8);
            if (!map.IsWalkable(DungeonWorld.WorldToCell(foot))) continue;
            PlaceSolid(world, column, foot, 46, 22, 20, "StairColumnFootprint");
            PlaceTorch(world, sconce, glow, foot + new Vector2(0, -32));
        }

        for (int roomId = 0; roomId < map.GetRoomCount(); roomId++)
        {
            Rect2I room = map.GetRoomBounds(roomId);
            int y = room.Position.Y;
            var lit = new System.Collections.Generic.HashSet<int>();
            bool CanMount(int x) => x > room.Position.X && x < room.End.X - 1
                && !map.IsWalkable(new Vector2I(x, y)) && map.IsWalkable(new Vector2I(x, y + 1));
            void Mount(int x)
            {
                if (!CanMount(x) || !lit.Add(x)) return;
                PlaceTorch(world, sconce, glow, new Vector2(x + .5f, y + 1) * DungeonWorld.TileSize);
            }
            // A doorway is a contiguous run of boundary cells. Place one arch per
            // opening, centered on the run, with its jambs seated on the wall.
            for (int x = room.Position.X; x < room.End.X;)
            {
                var tile = new Vector2I(x, y);
                if (!map.IsDoor(tile)) { x++; continue; }
                int left = x;
                while (x < room.End.X && map.IsDoor(new Vector2I(x, y))) x++;
                int count = x - left;
                if (count < 2 || left <= room.Position.X || x >= room.End.X) continue;
                float centerX = (left + count * .5f) * DungeonWorld.TileSize;
                float wallFootY = (y + 1) * DungeonWorld.TileSize - 5;
                world.AddChild(new MasonryArch(count * DungeonWorld.TileSize)
                {
                    Name = "JoinedMasonryArch", Position = new Vector2(centerX, wallFootY),
                });
                if (CanMount(left - 1) && CanMount(x))
                {
                    Mount(left - 1);
                    Mount(x);
                }
            }
            if (lit.Count != 0) continue;
            for (int x = room.Position.X + 2; x < room.End.X - 2; x++)
            {
                int offset = x - room.Position.X;
                if (offset == room.Size.X / 3 || offset == room.Size.X * 2 / 3)
                    Mount(x);
            }
        }

        foreach (var tile in map.FurnishingSites)
        {
            Vector2 foot = ((Vector2)tile + new Vector2(.5f, .5f)) * DungeonWorld.TileSize;
            if (!map.IsWalkable(tile) || foot.DistanceSquaredTo(spawn) < 140 * 140 || foot.DistanceSquaredTo(exit) < 130 * 130)
                continue;
            bool useColumn = (tile.X + tile.Y) % 3 == 0;
            var fixture = Place(world, useColumn ? column : barrel, foot, useColumn ? 62 : 54);
            PlaceContactShadow(world, foot, useColumn ? 35 : 39, 13);
            fixture.Name = useColumn ? "SolidTallColumn" : "SolidBarrel";
            // Anchor Y sorting at the feet; the sprite can then pass in front of actors
            // approaching from the north and behind actors approaching from the south.
            float fixtureWidth = useColumn ? 22 : 27;
            float fixtureDepth = useColumn ? 20 : 23;
            AddFootprint(world, foot + new Vector2(0, -fixtureDepth * .5f), fixtureWidth, fixtureDepth,
                useColumn ? "ColumnFootprint" : "BarrelFootprint");
        }

        foreach (var gate in map.JailGates)
        {
            Vector2 foot = ((Vector2)gate + new Vector2(.5f, 1f)) * DungeonWorld.TileSize;
            var bars = Place(world, portcullis, foot, 144);
            bars.ZIndex = 28;
        }
        for (int i = 0; i < map.JailPockets.Count; i++)
        {
            var pocket = map.JailPockets[i];
            var wallCell = pocket.Position + new Vector2I(1, 0);
            Vector2 foot = ((Vector2)wallCell + new Vector2(.5f, 1f)) * DungeonWorld.TileSize;
            var fixture = PlaceTorch(world, sconce, glow, foot);
            fixture.ZIndex = 0;
        }
    }

    // The arch stones share the cool palette and squared courses of the joined dungeon walls.
    private partial class MasonryArch : Node2D
    {
        private readonly float _halfOpening;
        private static readonly Color Mortar = new("#2d312f");
        private static readonly Color Light = new("#787b68");
        private static readonly Color[] Stone = [new("#65685a"), new("#5c6054"), new("#6d7060"), new("#565b52")];

        public MasonryArch(float opening) => _halfOpening = opening / 2f;

        public override void _Draw()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float x = Mathf.Round(side * (_halfOpening + 8f) - 10f);
                DrawRect(new Rect2(x - 1, -39, 22, 40), Mortar);
                for (int course = 0; course < 3; course++)
                {
                    int y = -38 + course * 12;
                    DrawRect(new Rect2(x + 1, y, 18, 11), Stone[course]);
                    DrawRect(new Rect2(x + 1, y, 17, 2), Light);
                }
                DrawRect(new Rect2(x - 2, -5, 24, 5), Stone[1]);
            }
            const int segments = 11;
            const float springLine = -36;
            Vector2 Arc(float angle, float width, float rise) =>
                new Vector2(Mathf.Cos(angle) * width, springLine - Mathf.Sin(angle) * rise).Round();
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.Pi / segments;
                float b = (i + 1) * Mathf.Pi / segments;
                Vector2[] wedge = [Arc(a, _halfOpening + 18, 37), Arc(b, _halfOpening + 18, 37),
                    Arc(b, _halfOpening - 2, 22), Arc(a, _halfOpening - 2, 22)];
                DrawColoredPolygon(wedge, Stone[i % Stone.Length]);
                DrawPolyline([wedge[0], wedge[1], wedge[2], wedge[3], wedge[0]], Mortar, 2);
                DrawLine(wedge[0].Lerp(wedge[3], .15f), wedge[1].Lerp(wedge[2], .15f), Light, 1);
            }
        }
    }

    private static Sprite2D PlaceTorch(Node2D world, Texture2D sconce, Texture2D glow, Vector2 foot)
    {
        var fixture = Place(world, sconce, foot, 25);
        float top = fixture.GetRect().Position.Y * fixture.Scale.Y;
        DungeonFlame.Place(fixture, new Vector2(8, top + 1), 2.12f, glow, 1.7f, .68f);
        return fixture;
    }

    private static Sprite2D PlaceSolid(Node2D world, Texture2D texture, Vector2 foot, float width, float solidWidth, float solidDepth, string name)
    {
        var fixture = Place(world, texture, foot, width);
        PlaceContactShadow(world, foot, solidWidth * 1.2f, 14);
        AddFootprint(world, foot + new Vector2(0, -solidDepth * .5f), solidWidth, solidDepth, name);
        return fixture;
    }

    private static void AddFootprint(Node2D world, Vector2 center, float width, float depth, string name)
    {
        var body = new StaticBody2D { Name = name, Position = center, CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(width, depth) } });
        world.AddChild(body);
    }

    private static Sprite2D Place(Node2D world, Texture2D texture, Vector2 foot, float width)
    {
        var sprite = GroundedPropArt.CreateSprite(texture, foot, width, ChamberArt.DungeonTint(1));
        world.AddChild(sprite);
        return sprite;
    }

    private static void PlaceContactShadow(Node2D world, Vector2 foot, float width, float depth)
    {
        var shadow = GroundedPropArt.CreateShadow(new Vector2(width, depth));
        shadow.Position += foot;
        shadow.ZIndex = -5;
        world.AddChild(shadow);
    }

    private static void AddLight(Node2D parent, Texture2D glow, Vector2 position, string color, float radius, float energy)
    {
        parent.AddChild(new PointLight2D
        {
            Position = position,
            Texture = glow,
            TextureScale = radius,
            Color = new Color(color),
            Energy = energy,
        });
    }
}
