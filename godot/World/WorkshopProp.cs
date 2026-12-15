using Godot;
using System;
using AbyssalLegacy.Art;

namespace AbyssalLegacy;

/// <summary>World-space props with different idle cues and readable, persistent interaction states.</summary>
public partial class WorkshopProp : Node2D, IBladeCuttable
{
    private const string Art = "res://Assets/Art/";
    internal const string DungeonFixtures = Art + "Dungeon/Fixtures/";
    private Sprite2D? _sprite;
    private Sprite2D? _flame;
    private Sprite2D? _secondary;
    private float _clock;
    private float _useAge;
    private float _responseAge = 2f;
    private Node2D _effects = null!;
    private Color _baseColor = Colors.White;
    private Vector2 _baseSpriteScale = Vector2.One;
    private float _spriteWidth;
    public string Kind { get; private set; } = "chest";
    /// <summary>Applies the quieter palette used for props placed in dungeon rooms.</summary>
    internal int DungeonFloor { get; set; }
    /// <summary>Optional explicit visible art width in world pixels; zero keeps the workshop size.</summary>
    internal float PresentationWidth { get; set; }
    public bool IsUsed { get; private set; }
    public Action? BladeCut { get; set; }
    public bool Solid { get; set; }
    public float ContactRadius => 17;

    public static WorkshopProp Create(string kind, Vector2 position) => new()
    {
        Kind = kind,
        Position = position,
        TextureFilter = TextureFilterEnum.Nearest,
        _clock = Mathf.Abs(position.X * .071f + position.Y * .113f) % 12,
    };

    public override void _Ready()
    {
        if (BladeCut is not null) AddToGroup("blade_cuttable");
        var (fixture, fixtureWidth) = Kind switch
        {
            "waystone" => ("Waystone", 120f),
            "reliquary" => ("Reliquary", 108f),
            "water" when DungeonFloor > 0 => ("Cistern", 105f),
            "lever" when DungeonFloor > 0 => ("Lever", 76f),
            "altar" when DungeonFloor > 0 => ("Altar", 118f),
            "supply_chest" => ("SupplyChest", 68f),
            _ => ("", 0f),
        };
        var (path, scale) = Kind switch
        {
            "brazier" or "hearth" => ("DungeonTiles/Catacomb/BrazierBase.png", .72f),
            "door" => ("DungeonTiles/Catacomb/Detail/Arch.png", 1f),
            "lever" => ("DungeonTiles/Catacomb/BrokenColumn.png", .76f),
            "altar" => ("Camp/Altar.png", 1.24f),
            "flora" => ("SunlitCamp/Native27/Variants/Flowers_46.png", 2.5f),
            "fungus" or "spores" => ("Landmarks/Mycelium.png", .57f),
            "workbench" => ("Camp/Workbench.png", 1.27f),
            "bed" => ("Camp/Bed.png", 1.27f),
            "grave" => ("Landmarks/GraveMarker.png", 1.65f),
            "crate" when DungeonFloor > 0 => ("DungeonTiles/Catacomb/Barrel.png", .55f),
            "crate" => ("SunlitCamp/Native27/Variants/Crates_54.png", 1.5f),
            "salvage" => ("DungeonTiles/Catacomb/Barrel.png", .46f),
            "loot" => ("Camp/Workbench.png", 1.1f),
            "chest" => ("Dungeon/TreasureChest.png", 1.22f),
            _ => ("", 1f)
        };
        if (fixture.Length != 0 || path.Length != 0)
        {
            var texture = GD.Load<Texture2D>(fixture.Length != 0 ? DungeonFixtures + fixture + ".png" : Art + path);
            int frames = Kind == "chest" ? 2 : 1;
            float width = PresentationWidth > 0 ? PresentationWidth
                : fixtureWidth > 0 ? fixtureWidth
                : Kind == "door" ? 112f
                : Kind == "chest" ? 76f
                : GroundedPropArt.VisibleWidth(texture, frames) * scale;
            _spriteWidth = width;
            _baseColor = Kind switch
            {
                "grave" => new Color("#8b9db4"), "spores" => new Color("#bdb183"),
                _ => ChamberArt.DungeonTint(DungeonFloor),
            };
            _sprite = GroundedPropArt.CreateSprite(texture, Vector2.Zero, width, Colors.White, frames);
            _sprite.Name = "PropArt";
            _baseSpriteScale = _sprite.Scale;
            _sprite.SelfModulate = _baseColor;
            AddChild(_sprite);
            // The shadow describes the contact patch, not the full silhouette (door, tree, etc.).
            float baseWidth = width * (Kind is "flora" or "fungus" or "spores" ? .38f : .72f);
            var shadow = GroundedPropArt.CreateShadow(new Vector2(baseWidth, Mathf.Max(4f, baseWidth * .22f)), .38f);
            shadow.Name = "ContactShadow";
            shadow.ZIndex = -1;
            AddChild(shadow);
        }
        else if (Kind is "water" or "sign")
        {
            var shadow = GroundedPropArt.CreateShadow(Kind == "water" ? new Vector2(DungeonFloor > 0 ? 90 : 72, 16) : new Vector2(40, 9), .38f);
            shadow.Name = "ContactShadow";
            shadow.ZIndex = -1;
            AddChild(shadow);
        }

        if (Kind is "brazier" or "hearth")
        {
            _flame = new Sprite2D
            {
                Name = "Flame", Texture = GD.Load<Texture2D>(Art + "SunlitCamp/Firepit/flame_cels.png"),
                Hframes = 8, Position = new Vector2(0, _sprite!.GetRect().Position.Y * _sprite.Scale.Y + 9f),
            };
            AddChild(_flame);
        }
        if (Kind == "door")
        {
            _secondary = GroundedPropArt.CreateSprite(CatacombArt.Load("Portcullis"), new Vector2(0, -2), 78,
                new Color("#7e9da3"));
            _secondary.Name = "Gate";
            AddChild(_secondary);
            MoveChild(_secondary, 0);
        }
        if (Kind == "loot")
        {
            _secondary = new Sprite2D
            {
                Name = "SampleGoods", Texture = GD.Load<Texture2D>(Art + "Interface/Gear/Potion.png"),
                Position = new Vector2(0, -38), Scale = Vector2.One * .44f,
            };
            AddChild(_secondary);
        }
        if ((Solid || Kind is "crate" or "chest") && Kind is not ("flora" or "loot" or "sign"))
        {
            var (width, depth, centerY) = Kind switch
            {
                "crate" => (46f, 16f, 2f),
                "chest" => (62f, 16f, 3f),
                "supply_chest" => (47f, 16f, 0f),
                "water" or "reliquary" when DungeonFloor > 0 => (Mathf.Min(_spriteWidth * .73f, 84f), 22f, -7f),
                "altar" when DungeonFloor > 0 => (Mathf.Min(_spriteWidth * .76f, 82f), 25f, -10f),
                "lever" when DungeonFloor > 0 => (48f, 16f, -4f),
                "workbench" => (64f, 16f, 1f),
                "bed" => (54f, 18f, 9f),
                _ => (45f, 14f, 0f),
            };
            var body = new StaticBody2D
            {
                Name = "Footprint",
                Position = new Vector2(0, centerY),
                CollisionLayer = 1,
                CollisionMask = 0,
            };
            body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(width, depth) } });
            AddChild(body);
        }
        if (Kind == "salvage")
        {
            SetProcess(false);
            return;
        }
        _effects = new WorkshopPropEffects { Name = "PropEffects", ZIndex = 1 };
        AddChild(_effects);
    }

    public bool TryCut(Vector2 hand, Vector2 tip)
    {
        if (IsUsed || BladeCut is null) return false;
        var contact = GlobalPosition + Vector2.Up * 9;
        if (Geometry2D.GetClosestPointToSegment(contact, hand, tip).DistanceSquaredTo(contact) > ContactRadius * ContactRadius)
            return false;
        BladeCut();
        return IsUsed;
    }

    /// <summary>Play the response; the open, spent or lit art remains for the rest of this visit.</summary>
    public void SetUsed()
    {
        if (IsUsed) return;
        IsUsed = true;
        _useAge = 0f;
        if (Kind == "chest" && _sprite is not null) _sprite.Frame = 1;
        if (Kind == "lever" && DungeonFloor > 0 && _sprite is not null) _sprite.FlipH = true;
        if (Kind == "flora") _sprite?.Hide();
        QueueRedraw();
    }

    public void Respond()
    {
        if (!IsUsed) _responseAge = 0f;
    }

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        _responseAge = Mathf.Min(_responseAge + (float)delta, 2);
        if (IsUsed) _useAge = Mathf.Min(_useAge + (float)delta, 2f);
        if (_sprite is { } sprite)
        {
            float idle = Mathf.Sin(_clock * 2.3f);
            if (Kind is "flora" or "fungus" or "spores")
                sprite.Position = new Vector2(Mathf.Round(idle), 0);
            if (Kind == "spores" && IsUsed) sprite.SelfModulate = _baseColor.Darkened(.35f);
            if (Kind == "fungus" && IsUsed)
            {
                sprite.Scale = new Vector2(_baseSpriteScale.X, _baseSpriteScale.Y * .47f);
                sprite.SelfModulate = new Color("#91a39e");
            }
            if (DungeonFloor > 0 && Kind is ("water" or "supply_chest") && IsUsed)
                sprite.SelfModulate = _baseColor.Darkened(.24f);
            if (Kind is "bed" or "workbench" or "crate" && IsUsed)
                sprite.SelfModulate = new Color("#cdbda0");
            if (Kind == "altar" && IsUsed)
                sprite.SelfModulate = _baseColor.Darkened(.39f);
            else if (Kind is "waystone" or "reliquary" or "altar" or "grave")
                sprite.SelfModulate = _baseColor.Lerp(IsUsed ? new Color("#a2cfbd") : new Color("#c5c8bf"),
                    IsUsed ? .50f + .13f * idle : .14f + .10f * idle);
        }
        if (_flame is { } fire)
        {
            fire.Frame = (int)(_clock * 7) % 8;
            fire.SelfModulate = IsUsed ? Colors.White : new Color("#c7916e");
            fire.Scale = Vector2.One * (IsUsed ? 1.7f : 1f);
        }
        if (_secondary is { } moving)
        {
            if (Kind == "door" && IsUsed)
                moving.Position = new Vector2(0, Mathf.Round(-2 - 31 * Mathf.SmoothStep(0, .45f, _useAge)));
            if (Kind == "loot")
            {
                moving.Position = new Vector2(0, -38 + (IsUsed
                    ? -Mathf.Round(_useAge * 46)
                    : Mathf.Round(Mathf.Sin(_clock * 2.5f) * 2f)));
                moving.SelfModulate = new Color(1, 1, 1, IsUsed ? 1 - Mathf.Clamp(_useAge / .39f, 0, 1) : 1);
            }
        }
        QueueRedraw();
        _effects.QueueRedraw();
    }

    public override void _Draw()
    {
        float age = IsUsed ? _useAge : _responseAge;
        switch (Kind)
        {
            case "water" when DungeonFloor == 0: DrawBasin(age); break;
            case "sign": DrawSign(); break;
            case "lever" when DungeonFloor == 0: DrawLever(); break;
        }
    }

    internal void DrawEffects()
    {
        float age = IsUsed ? _useAge : _responseAge;
        if (Kind is "waystone" or "reliquary" or "altar" or "grave")
        {
            var color = IsUsed ? new Color("#95dfbf") : new Color("#bda16a");
            int step = (int)(_clock * 5f) % 7;
            _effects.DrawRect(new Rect2(-2, -28 - step * 3, 4, 4), color with { A = .88f - step * .085f });
            if (IsUsed) _effects.DrawRect(new Rect2(-8, -18, 16, 2), color);
        }
        if (Kind is "chest" or "crate" or "workbench" or "bed" or "door")
            DrawFixtureDetails();
        if (Kind == "water" && DungeonFloor > 0 && !IsUsed)
            DrawCisternRipples();
        if (age > 0 && age < .64f)
        {
            Color hue = Kind switch
            {
                "spores" => new Color("#cca85d"), "flora" => new Color("#dba5c0"),
                "water" => new Color("#8ed8db"), _ => new Color("#ffd98b"),
            };
            for (int i = 0; i < 8; i++)
            {
                float progress = age / .64f;
                var spread = Vector2.FromAngle(i * Mathf.Tau / 8f);
                var at = (spread * Mathf.Lerp(5f, Kind == "spores" ? 54f : 33f, progress)
                    + new Vector2(0, -18f - 10f * progress)).Round();
                _effects.DrawRect(new Rect2(at, new Vector2(i % 2 == 0 ? 4 : 2, 2)), hue with { A = 1 - progress });
            }
        }
        if (Kind == "flora" && IsUsed)
        {
            _effects.DrawRect(new Rect2(-13, -2, 26, 4), new Color("#526f49"));
            _effects.DrawRect(new Rect2(-5, -5, 10, 3), new Color("#71905d"));
        }
    }

    private void DrawFixtureDetails()
    {
        float beat = .50f + .30f * Mathf.Sin(_clock * 2);
        var brass = new Color("#e5bf81", beat);
        switch (Kind)
        {
            case "chest":
                if (!IsUsed) _effects.DrawRect(new Rect2(-2, -17, 4, 2), brass);
                break;
            case "crate" when DungeonFloor == 0:
                _effects.DrawRect(new Rect2(-12, -19, IsUsed ? 24 : 7, 2),
                    IsUsed ? new Color("#392c25") : brass);
                if (IsUsed) _effects.DrawRect(new Rect2(-11, -23, 24, 4), new Color("#9f7954"));
                break;
            case "workbench":
                int x = (int)(_clock * 5) % 5 * 3;
                _effects.DrawRect(new Rect2(-17 + x, -33 - x / 3, 2, 2), brass);
                if (IsUsed) _effects.DrawRect(new Rect2(-6, -34, 12, 3), new Color("#b7c6bb"));
                break;
            case "bed":
                var fold = new Color(IsUsed ? "#89a6a0" : "#b5ae87", beat);
                _effects.DrawRect(new Rect2(-10, -9 + (IsUsed ? 3 : 0), 20, 2), fold);
                break;
            case "door":
                _effects.DrawRect(new Rect2(-2, -56, 4, 3), IsUsed ? new Color("#aeebc4") : brass);
                break;
        }
    }

    private void DrawCisternRipples()
    {
        // Reflections stay inside the recessed water of the painted cistern.
        float y = Mathf.Round(-_spriteWidth * .43f);
        for (int i = 0; i < 3; i++)
        {
            float x = Mathf.Round(_spriteWidth * (i - 1) * .15f + Mathf.Sin(_clock * 2f + i) * 3f);
            float alpha = .36f + .20f * Mathf.Sin(_clock * 2.5f + i);
            _effects.DrawRect(new Rect2(x - 4, y + i % 2 * 4, 8, 1), new Color(.53f, .94f, .90f, alpha));
        }
    }

    private void DrawBasin(float age)
    {
        DrawRect(new Rect2(-41, -24, 82, 41), new Color("#161d29"));
        DrawRect(new Rect2(-35, -27, 70, 38), new Color("#767d71"));
        DrawRect(new Rect2(-42, -20, 84, 25), new Color("#5a696d"));
        DrawRect(new Rect2(-35, -22, 70, 24), new Color("#1c333c"));
        if (IsUsed && age > .7f)
        {
            DrawRect(new Rect2(-17, -12, 34, 8), new Color("#294956"));
            DrawRect(new Rect2(-9, -10, 16, 2), new Color("#779c9b"));
            return;
        }
        DrawRect(new Rect2(-30, -19, 60, 17), new Color("#356679"));
        for (int i = 0; i < 4; i++)
        {
            int x = -23 + i * 12 + Mathf.RoundToInt(Mathf.Sin(_clock * 2.1f + i) * 3f);
            int y = -17 + i % 2 * 7;
            DrawRect(new Rect2(x, y, 8, 2), new Color("#7baeb1"));
        }
        DrawRect(new Rect2(-29, 1, 58, 3), new Color("#9b9a83"));
    }

    private void DrawSign()
    {
        DrawRect(new Rect2(-3, -49, 6, 55), new Color("#554331"));
        DrawRect(new Rect2(-29, -46, 58, 26), new Color("#392c26"));
        DrawRect(new Rect2(-26, -43, 52, 20), new Color("#876a48"));
        DrawRect(new Rect2(-22, -40, 44, 14), new Color("#655438"));
        int shine = Mathf.RoundToInt(Mathf.Sin(_clock * 1.6f) * 2f);
        var ink = IsUsed ? new Color("#a5d6b3") : new Color("#d0ab6a");
        DrawRect(new Rect2(-13 + shine, -36, 27, 2), ink);
        DrawRect(new Rect2(-10, -31, 20, 2), ink.Darkened(.17f));
    }

    private void DrawLever()
    {
        DrawRect(new Rect2(5, -17, 35, 16), new Color("#313a3b"));
        DrawRect(new Rect2(9, -20, 27, 12), new Color("#69746c"));
        int shift = IsUsed ? -12 : 10;
        DrawLine(new Vector2(22, -15), new Vector2(22 + shift, -35), new Color("#b2a28b"), 4);
        DrawRect(new Rect2(19 + shift, -39, 7, 6), IsUsed ? new Color("#99c5ac") : new Color("#c48762"));
    }
}

internal partial class WorkshopPropEffects : Node2D
{
    public override void _Draw() => GetParent<WorkshopProp>().DrawEffects();
}
