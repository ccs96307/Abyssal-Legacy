using Godot;
using System;
using AbyssalLegacy;
using AbyssalLegacy.Art;

namespace AbyssalLegacy.Application;

/// <summary>In-world interaction marker; durable identity and state live in the session/persistence records.</summary>
public partial class WorldMarker : Node2D
{
    internal const string TreasureChestTexture = "res://Assets/Art/Dungeon/TreasureChest.png";
    public string MarkerId { get; private set; } = "";
    public string Kind { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public string Detail { get; private set; } = "";
    public string IconPath { get; private set; } = "";
    public Color NameColor { get; private set; } = new("#f3dda7");
    private float _labelOffsetY = -45;
    public float LabelOffsetY
    {
        get => _labelOffsetY;
        set
        {
            _labelOffsetY = value;
            if (_label is not null) _label.Position = new Vector2(_label.Position.X, value);
        }
    }
    internal int DungeonFloor { get; set; }
    public bool DrawRing { get; set; } = true;
    public bool IsUsed { get; private set; }

    private Sprite2D? _sprite;
    private WorkshopProp? _prop;
    private Label? _label;
    private float _pulse;
    private float _usedEffectAge = 2f;
    private Color _lootTint = Colors.White;
    private bool _traditionalChinese;
    private int _goldAmount = 1;
    private bool _isGroundGear;
    private Func<bool, (string Name, string Detail)>? _localizedText;

    public void Configure(string id, string kind, string name, string detail, string iconPath)
    {
        MarkerId = id;
        Kind = kind;
        DisplayName = name;
        Detail = detail;
        IconPath = iconPath;
        if (kind == "coins" && int.TryParse(detail, out int amount)) _goldAmount = Math.Max(1, amount);
    }

    internal void SetGoldAmount(int amount)
    {
        _goldAmount = Math.Max(1, amount);
        if (Kind != "coins") return;
        if (_label is not null)
        {
            _label.Text = $"×{_goldAmount}";
            _label.Position = new Vector2(-32, GoldPileArt.LabelY(_goldAmount));
            _label.Visible = !IsUsed;
        }
        QueueRedraw();
    }

    public override void _Ready()
    {
        var settings = new ConfigFile();
        _traditionalChinese = settings.Load("user://settings.cfg") == Error.Ok && settings.GetValue("game", "language", "zh-TW").AsString() == "zh-TW";
        AddToGroup("interactable");
        // Markers with only floating labels/icons stay above the actor. Physical props are
        // reparented to the Y-sorted world and use their own ground anchor.
        ZIndex = Kind switch { "chest" => 0, "recall" => -4, _ => 2 };
        if (MakeIcon() is { } icon)
        {
            if (Kind == "chest")
            {
                float width = DungeonFloor > 0 ? 76f : GroundedPropArt.VisibleWidth(icon, 2);
                _sprite = GroundedPropArt.CreateSprite(icon, Vector2.Zero, width, ChamberArt.DungeonTint(DungeonFloor), 2);
                AddChild(GroundedPropArt.CreateShadow(new Vector2(61, 17)));
                var obstacle = new StaticBody2D { Name = "ChestBody", Position = new Vector2(0, -15), CollisionLayer = 1, CollisionMask = 0 };
                obstacle.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(width * .88f, 32) } });
                AddChild(obstacle);
            }
            else
                _sprite = new Sprite2D { Texture = icon, Centered = true, TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
            FitLootIcon(icon);
            AddChild(_sprite);
        }
        _label = new Label
        {
            Text = GameLanguage.Translate(DisplayName, _traditionalChinese),
            Position = new Vector2(-62, LabelOffsetY),
            Size = new Vector2(124, 18),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        _label.AddThemeColorOverride("font_color", new Color("#f3d895"));
        _label.AddThemeColorOverride("font_shadow_color", new Color("#11151b"));
        _label.AddThemeFontSizeOverride("font_size", 11);
        _label.AddThemeConstantOverride("shadow_offset_x", 1);
        _label.AddThemeConstantOverride("shadow_offset_y", 1);
        AddChild(_label);
        _label.AddThemeFontOverride("font", PixelUi.Font);
        if (Kind == "gear") ShowGroundGearTag();
        if (Kind == "recall")
        {
            DrawRing = false;
            _label.ZIndex = 8;
        }
        if (Kind == "coins")
        {
            if (_sprite is not null) _sprite.Hide();
            _label.Size = new Vector2(64, 16);
            _label.AddThemeColorOverride("font_color", new Color("#ffe48b"));
            _label.AddThemeConstantOverride("outline_size", 3);
            _label.AddThemeColorOverride("font_outline_color", new Color("#39220e"));
            SetGoldAmount(_goldAmount);
        }
        if (Kind == "chest")
        {
            _label.ClipText = true;
            _label.Size = new Vector2(152, 18);
            _label.Position = new Vector2(-76, Mathf.Min(-54, PropLabelY(_sprite)));
        }

        if (Kind is "waystone" or "waystone_awake" or "grave" or "trail" or "cache" or "fungus" or "altar"
            or "expedition_spring" or "expedition_ember" or "building_bed" or "building_altar" or "camp")
        {
            string propKind = Kind switch
            {
                "waystone" or "waystone_awake" => "waystone",
                "expedition_spring" => "water",
                "expedition_ember" or "building_altar" => "altar",
                "cache" => DungeonFloor > 0 ? "supply_chest" : "crate",
                "trail" => "sign",
                "camp" => "hearth",
                "building_bed" => "bed",
                _ => Kind,
            };
            var prop = WorkshopProp.Create(propKind, Vector2.Zero);
            if (DungeonFloor > 0)
            {
                prop.DungeonFloor = DungeonFloor;
                prop.Solid = Kind is "expedition_spring" or "expedition_ember";
                prop.PresentationWidth = propKind switch
                {
                    "altar" when Kind == "expedition_ember" => 82f,
                    "water" when Kind == "expedition_spring" => 82f,
                    "waystone" => 125f, "altar" => 132f, "grave" => 83f, "fungus" => 110f, "crate" => 59f, _ => 0f,
                };
            }
            AttachProp(prop);
        }
    }

    internal void SetLocalizedText(Func<bool, (string Name, string Detail)> text) => _localizedText = text;

    internal void Respond()
    {
        GetNodeOrNull<HumanNpcVisual>("HumanVisual")?.Respond();
        _prop?.Respond();
    }

    public void SetLanguage(bool traditionalChinese)
    {
        _traditionalChinese = traditionalChinese;
        if (_localizedText is not null) (DisplayName, Detail) = _localizedText(traditionalChinese);
        if (_label is not null) _label.Text = Kind == "coins" ? $"×{_goldAmount}" : GameLanguage.Translate(DisplayName, traditionalChinese);
        if (_isGroundGear) FitGroundGearTag();
    }

    internal void ShowGroundGearTag()
    {
        if (_label is null) return;
        _isGroundGear = true;
        _label.Name = "GroundGearName";
        _label.AddThemeFontSizeOverride("font_size", 15);
        _label.AddThemeColorOverride("font_color", NameColor);
        _label.Visible = !IsUsed;
        FitGroundGearTag();
    }

    private void FitGroundGearTag()
    {
        if (_label is null) return;
        _label.AddThemeStyleboxOverride("normal", PixelUi.Frame(new Color("#15131bee"), NameColor.Darkened(.43f), 4));
        _label.Size = _label.GetMinimumSize().Max(new Vector2(68, 23));
        _label.Position = new Vector2(Mathf.Round(-_label.Size.X / 2), -46);
    }

    internal bool HitsGroundTag(Vector2 worldPoint) => _isGroundGear && _label is { Visible: true }
        && new Rect2(Vector2.Zero, _label.Size).HasPoint(_label.GetGlobalTransform().AffineInverse() * worldPoint);

    internal bool HitsPropSprite(Vector2 worldPoint) => _sprite is { Visible: true }
        && _sprite.GetRect().HasPoint(_sprite.ToLocal(worldPoint));

    internal void SetIconPath(string iconPath)
    {
        IconPath = iconPath ?? "";
        if (_sprite is null) return;
        _sprite.Texture = MakeIcon();
        if (_sprite.Texture is { } icon) FitLootIcon(icon);
        _sprite.Visible = _sprite.Texture is not null;
    }

    private void FitLootIcon(Texture2D icon)
    {
        if (_sprite is null || Kind is not ("coins" or "gear" or "potion" or "supply" or "cache" or "relic" or "fungus" or "dropped_item")) return;
        bool compact = Kind is "coins" or "potion";
        if (DungeonFloor > 0)
        {
            float diameter = compact ? 27f : 34f;
            Vector2 visible = GroundedPropArt.VisibleSize(icon);
            _sprite.Scale = Vector2.One * Mathf.Min(2f, diameter / Mathf.Max(visible.X, visible.Y));
            return;
        }
        float surfaceDiameter = compact ? 20f : 26f;
        _sprite.Scale = Vector2.One * Mathf.Min(1f, surfaceDiameter / Mathf.Max(icon.GetWidth(), icon.GetHeight()));
    }

    internal void SetLootColors(Color name, Color tint)
    {
        if (Kind == "coins") return;
        _lootTint = tint;
        NameColor = name;
        _label?.AddThemeColorOverride("font_color", name);
        if (_isGroundGear) FitGroundGearTag();
        if (_sprite is not null) _sprite.Modulate = tint;
    }

    /// <summary>Attach authored world prop art and let marker state drive its interaction response.</summary>
    internal void AttachProp(WorkshopProp prop)
    {
        if (_prop is not null && GodotObject.IsInstanceValid(_prop))
        {
            _prop.QueueFree();
        }
        _prop = prop;
        prop.Name = $"PhysicalProp_{MarkerId.Replace('-', '_')}";
        AddChild(prop);
        // The marker itself is a direct child of the Y-sorted world. Put the physical art
        // on the actor's depth plane so the whole prop sorts by its foot anchor.
        ZIndex = 0;
        if (_label is not null)
        {
            _label.ZIndex = 2;
            if (DungeonFloor > 0) LabelOffsetY = Mathf.Min(LabelOffsetY, PropLabelY(prop.GetNodeOrNull<Sprite2D>("PropArt")));
        }
        if (_sprite is not null) _sprite.Hide();
        if (IsUsed) _prop.SetUsed();
    }

    private static float PropLabelY(Sprite2D? sprite) => sprite is null
        ? -45f
        : sprite.Position.Y + sprite.GetRect().Position.Y * sprite.Scale.Y - 16f;

    public void SetHighlighted(bool highlighted)
    {
        if (_label is not null) _label.Visible = Kind == "coins" || _isGroundGear ? !IsUsed : highlighted && MarkerId != "stair-0"
            && Kind is not ("house_door" or "surface_bell" or "surface_lair");
        QueueRedraw();
    }

    public void MarkUsed()
    {
        IsUsed = true;
        RemoveFromGroup("interactable");
        _usedEffectAge = 0f;
        _prop?.SetUsed();
        if (_sprite is not null)
        {
            if (Kind == "chest") _sprite.Frame = 1;
            else _sprite.Modulate = new Color(0.45f, 0.53f, 0.50f, 0.75f);
        }
        if (_label is not null) _label.Visible = false;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (Kind == "coins") return;
        if (_sprite is null) return;
        _pulse += (float)delta;
        if (Kind == "chest")
        {
            _usedEffectAge = Mathf.Min(2f, _usedEffectAge + (float)delta);
            QueueRedraw();
            return;
        }
        if (IsUsed) return;
        _sprite.Position = new Vector2(0, Mathf.Round(Mathf.Sin(_pulse * 2.4f) * 1.2f));
        _sprite.Modulate = new Color(_lootTint, 0.88f + 0.12f * Mathf.Sin(_pulse * 2.4f));
    }

    public override void _Draw()
    {
        if (Kind == "recall")
        {
            Vector2[] rim = [new(-26, -16), new(26, -16), new(36, -6), new(36, 6), new(26, 16),
                new(-26, 16), new(-36, 6), new(-36, -6), new(-26, -16)];
            DrawColoredPolygon(rim[..^1], new Color("#252f3188"));
            DrawPolyline(rim, new Color("#7d8c82"), 2);
            DrawPolyline([new(0, -9), new(11, 0), new(0, 9), new(-11, 0), new(0, -9)], new Color("#69c5bd"), 2);
            DrawRect(new Rect2(-2, -2, 4, 4), new Color("#afded6"));
            return;
        }
        if (Kind == "coins")
        {
            if (!IsUsed) GoldPileArt.Draw(this, _goldAmount);
            return;
        }
        if (Kind == "chest")
        {
            if (!IsUsed)
            {
                float phase = _pulse * 1.7f;
                var glint = new Color("#ffdf8a", .5f + .35f * Mathf.Sin(phase));
                DrawRect(new Rect2(12, -26 + Mathf.Round(Mathf.Sin(phase) * 2), 2, 2), glint);
                DrawRect(new Rect2(-14, -20 + Mathf.Round(Mathf.Sin(phase + 2) * 2), 2, 2), glint with { A = .65f });
            }
            else if (_usedEffectAge < .58f)
            {
                float progress = _usedEffectAge / .58f;
                var burst = new Color("#ffd98b", 1f - progress);
                int chestRadius = 12 + Mathf.RoundToInt(progress * 23f);
                for (int i = 0; i < 8; i++)
                {
                    Vector2 point = Vector2.FromAngle(i * Mathf.Tau / 8f) * chestRadius;
                    DrawRect(new Rect2((point + new Vector2(0, -20)).Round(), new Vector2(2, 2)), burst);
                }
            }
            return;
        }
        if (IsUsed) return;
        if (!DrawRing) return;
        var color = Kind switch
        {
            "exit" or "portal" => new Color("#ebc775"),
            "grave" => new Color("#d8c8a4"),
            "cleric" or "guide" => new Color("#8de0cb"),
            "cache" or "fungus" => new Color("#83d6c7"),
            "chest" => new Color("#e3b45f"),
            _ => new Color("#e0bd78"),
        };
        int radius = Kind == "exit" ? 13 : 10;
        var tint = new Color(color, .55f);
        for (int corner = 0; corner < 4; corner++)
        {
            var direction = Vector2.FromAngle(corner * Mathf.Pi * .5f).Round();
            var tip = direction * radius;
            var side = direction.Orthogonal();
            for (int pixel = -2; pixel <= 2; pixel++)
            {
                var at = tip + side * pixel - direction * (Mathf.Abs(pixel) == 2 ? 1 : 0);
                DrawRect(new Rect2(at, Vector2.One), tint);
            }
        }
    }

    private Texture2D? MakeIcon()
    {
        if (Kind == "recall") return null;
        if (Kind == "chest") return GD.Load<Texture2D>(TreasureChestTexture);
        if (string.IsNullOrWhiteSpace(IconPath)) return null;
        var texture = ResourceLoader.Load<Texture2D>(IconPath);
        if (texture is null) return null;
        if (IconPath.Contains("_sheet"))
        {
            var regionSize = Kind switch
            {
                "slime" or "enemy" => new Vector2(32, 24),
                "boss" => new Vector2(64, 64),
                _ => new Vector2(32, 40),
            };
            return new AtlasTexture { Atlas = texture, Region = new Rect2(Vector2.Zero, regionSize) };
        }
        return texture;
    }
}
