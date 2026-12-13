using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

/// <summary>The testing hall and combat court share the campaign stone, arch and flame art.</summary>
internal partial class WorkshopRoomArt : Node2D
{
    private const int Tile = 48;
    private static Texture2D? _glow;
    private Texture2D _paving = null!;
    private Vector2I _tileCount;
    private bool _arena;

    public static void Build(Node2D world, Rect2 room, bool arena, string? name = null)
    {
        var art = new WorkshopRoomArt
        {
            Name = name ?? (arena ? "WorkshopCombatCourt" : "WorkshopHall"),
            Position = room.Position,
            ZIndex = -10,
            TextureFilter = TextureFilterEnum.Nearest,
            _arena = arena,
            _tileCount = new Vector2I((int)room.Size.X / Tile, (int)room.Size.Y / Tile),
            _paving = CatacombArt.Load("Paving"),
        };
        world.AddChild(art);
        art.BuildWalls(room.Size);

        if (arena)
        {
            var compass = GD.Load<Texture2D>("res://Assets/Art/Landmarks/Compass.png");
            art.AddChild(new Sprite2D
            {
                Texture = compass, Position = room.Size * .5f,
                Modulate = new Color("#b7a17d", .72f), Scale = Vector2.One * 1.12f,
            });
        }
        else
        {
            var runner = GD.Load<Texture2D>("res://Assets/Art/Landmarks/Runner.png");
            for (int y = 1020; y < room.Size.Y - 90; y += 312)
                art.AddChild(new Sprite2D { Texture = runner, Position = new Vector2(960, y), Modulate = new Color("#97856b") });
        }
    }

    private void BuildWalls(Vector2 size)
    {
        const float width = 48;
        Wall(new Rect2(0, 0, size.X, width));
        Wall(new Rect2(0, size.Y - width, size.X, width));
        Wall(new Rect2(0, width, width, size.Y - width * 2));
        Wall(new Rect2(size.X - width, width, width, size.Y - width * 2));

        for (int x = 120; x < size.X - 60; x += 336)
        {
            Brazier(new Vector2(x, 83));
            if (_arena) Brazier(new Vector2(x, size.Y - 59));
        }
    }

    private void Wall(Rect2 span)
    {
        var wall = new StaticBody2D { Position = span.GetCenter(), CollisionLayer = 1, CollisionMask = 0 };
        wall.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = span.Size } });
        AddChild(wall);
    }

    private void Brazier(Vector2 position)
    {
        var texture = CatacombArt.Load("BrazierBase");
        var figure = new Sprite2D
        {
            Texture = texture,
            Position = position,
            Offset = new Vector2(0, -texture.GetHeight() * .40f),
            Scale = Vector2.One * .66f,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 3,
        };
        AddChild(figure);
        _glow ??= new GradientTexture2D
        {
            Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1, .5f),
            Gradient = new Gradient { Colors = [Colors.White, Colors.Black] },
        };
        DungeonFlame.Place(figure, new Vector2(0, -72), 2.1f, _glow, 1.65f, .35f);
    }

    public static Node2D EnemyDoor(Node2D world, Vector2 position, string name, bool dangerous)
    {
        var root = new Node2D { Name = name, Position = position, TextureFilter = TextureFilterEnum.Nearest };
        var runner = GD.Load<Texture2D>("res://Assets/Art/Landmarks/Runner.png");
        root.AddChild(new Sprite2D
        {
            Texture = runner, Position = new Vector2(12, 10), Scale = new Vector2(.92f, .78f),
            ZIndex = -4, Modulate = dangerous ? new Color("#c99172") : new Color("#9ab6ac"),
        });
        var gate = GroundedPropArt.CreateSprite(CatacombArt.Load("Portcullis"), new Vector2(0, 4), 84,
            dangerous ? new Color("#a76d60") : new Color("#708e93"));
        gate.Name = "Gate";
        root.AddChild(gate);
        var arch = GroundedPropArt.CreateSprite(CatacombArt.Load("Arch"), new Vector2(0, 4), 124, Colors.White);
        arch.Name = "Arch";
        root.AddChild(arch);
        var body = new StaticBody2D { CollisionLayer = 1, CollisionMask = 0, Position = new Vector2(0, -7) };
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(60, 17) } });
        root.AddChild(body);
        world.AddChild(root);
        return root;
    }

    public override void _Draw()
    {
        var trim = CatacombArt.Load("WallSouth");
        var corner = new Color("#0e161d");
        for (int y = 0; y < _tileCount.Y; y++)
        for (int x = 0; x < _tileCount.X; x++)
        {
            var cell = new Rect2(x * Tile, y * Tile, Tile, Tile);
            var source = new Rect2(((x * 13 + y * 31) & 3) * Tile, ((x * 3 + y * y) & 3) * Tile, Tile, Tile);
            bool border = x == 0 || y == 0 || x == _tileCount.X - 1 || y == _tileCount.Y - 1;
            bool feature = _arena
                ? x >= 6 && x < _tileCount.X - 6 && y >= 3 && y < _tileCount.Y - 3
                : x >= 18 && x <= 21 || y >= 19 && y <= 20;
            DrawTextureRectRegion(_paving, cell, source,
                border ? new Color("#59646b") : feature ? new Color("#bfb7a2") : new Color("#a7aeb3"));
            if (y == 0) DrawTextureRect(trim, cell, false, new Color("#8ba29e"));
            if (y == _tileCount.Y - 1) DrawRect(new Rect2(cell.Position, new Vector2(Tile, 7)), corner);
            if (x is 0 || x == _tileCount.X - 1)
                DrawRect(new Rect2(cell.Position + Vector2.Right * (x == 0 ? 41 : 0), new Vector2(7, Tile)), corner);
        }
    }
}
