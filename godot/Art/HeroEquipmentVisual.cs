using Godot;
using AbyssalLegacy.Combat;

namespace AbyssalLegacy.Art;

[GlobalClass]
public partial class HeroEquipmentVisual : Node2D
{
    // The steel bevel is painted at two texels per body pixel. Contact stays in native body pixels.
    private const float BladeTexelsPerPixel = 2f;
    private const string ShaderPath = "res://Art/HeroEquipmentPalette.gdshader";
    private string _facing = "down";
    private string _weapon = "";
    private string _armor = "";
    private AnimatedSprite2D? _sprite;
    private Sprite2D? _bladeSprite;
    private Sprite2D? _gripSprite;
    private Sprite2D? _guard;
    private SwordTrail? _trail;
    private bool _rolling;
    private ShaderMaterial? _material;

    private bool _threatened;

    public string Facing => _facing;
    public string Weapon => _weapon;
    public string Armor => _armor;

    public override void _Ready()
    {
        _sprite = GetParent() as AnimatedSprite2D;
        if (_sprite is null) return;
        _trail = new SwordTrail { Name = "SwordTrail" };
        AddChild(_trail);
        _bladeSprite = new Sprite2D
        {
            Name = "EquippedBlade", Texture = GD.Load<Texture2D>("res://Assets/Art/CharactersRpgMaker/AdventurerLongsword.png"),
            Centered = false, Offset = new Vector2(-5.5f, -6.5f) * BladeTexelsPerPixel, ZIndex = 1,
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(_bladeSprite);
        _guard = new Sprite2D
        {
            Name = "ExposedGuard", Texture = _bladeSprite.Texture, Centered = false,
            Offset = _bladeSprite.Offset, RegionEnabled = true, RegionRect = new Rect2(0, 0, 20, 26),
            ZIndex = 1, TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(_guard);
        _gripSprite = new Sprite2D
        {
            Name = "EquippedFist", Texture = GD.Load<Texture2D>("res://Assets/Art/CharactersRpgMaker/SwordGrip.png"),
            Centered = false,
            // SwordGrip artwork is 22x22 texels. Its closed-hand pivot is atlas texel (10,10),
            // which corresponds to native body pixel (5,5).
            Offset = new Vector2(-10, -10), ZIndex = 2,
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(_gripSprite);
        var shader = GD.Load<Shader>(ShaderPath);
        if (shader is null)
        {
            GD.PushWarning($"Hero equipment palette shader missing: {ShaderPath}");
            return;
        }
        _material = new ShaderMaterial { Shader = shader };
        _sprite.Material = _material;
        ApplyPalette();
    }

    public void PlaceBlade(Vector2 nativeGrip, Vector2 forearm, float angle, float uniformScale, float bladeLengthScale, bool rolling, bool sweeping, bool rearHand)
    {
        if (_sprite is null || _bladeSprite is null || _gripSprite is null || _guard is null || _trail is null) return;
        _rolling = rolling;
        _bladeSprite.Visible = !_rolling && _weapon.Length != 0;
        // Keep far steel behind the body during the shoulder chamber; the separate fist
        // covers only the grip point, leaving the outer guard visible.
        ShowBehindParent = false;
        _bladeSprite.ZIndex = rearHand ? -1 : 1;
        _guard.Visible = rearHand && _bladeSprite.Visible;
        var hand = _sprite.ToGlobal(nativeGrip - HeroSwordStroke.CellCenter);
        var scale = new Vector2(uniformScale * HeroSwordStroke.BladeScale * bladeLengthScale / BladeTexelsPerPixel,
            uniformScale * HeroSwordStroke.BladeScale / BladeTexelsPerPixel);
        _bladeSprite.GlobalTransform = new Transform2D(angle, scale, 0, hand);
        // The blade's x axis follows the weapon angle, but its variable length scale must
        // not squash the fist. Both layers share the exact same world-space grip origin.
        float gripScale = uniformScale / BladeTexelsPerPixel;
        // Keep the knuckles across the handle and face the cuff back toward the painted elbow.
        var cuffSide = Vector2.FromAngle(angle + Mathf.Pi / 2);
        float handedness = cuffSide.Dot(forearm) < 0 ? -1 : 1;
        _gripSprite.GlobalTransform = new Transform2D(angle, new Vector2(gripScale, gripScale * handedness), 0, hand);
        _guard.GlobalTransform = _bladeSprite.GlobalTransform;
        _guard.Modulate = _bladeSprite.Modulate;
        _gripSprite.Visible = _bladeSprite.Visible;
        _gripSprite.ZIndex = 2;
        _gripSprite.Modulate = Colors.White;
        _gripSprite.Material = _sprite.Material;
        var tip = _bladeSprite.ToGlobal(new Vector2(32 * BladeTexelsPerPixel, 0));
        _trail.Sample(hand, tip, _bladeSprite.Visible && sweeping);
    }

    /// <summary>Update the original cloak and blade colors from equipped item names.</summary>
    public void SetEquipment(string weapon, string armor)
    {
        _weapon = weapon?.Trim() ?? "";
        _armor = armor?.Trim() ?? "";
        ApplyPalette();
    }

    public void SetLivingPose(float time, float stride, bool daylight)
    {
        if (_material is null) return;
        _material.SetShaderParameter("daylight", daylight);
        if (daylight) _material.SetShaderParameter("cloth_pose", new Vector2(time, stride));
    }

    public void SetThreatened(bool value)
    {
        if (_threatened == value || _sprite is null) return;
        _threatened = value;
        _material?.SetShaderParameter("combat_rim", value);
        _sprite.ZIndex = value ? 1 : 0;
    }

    public void SetFacing(string direction)
    {
        _facing = direction?.ToLowerInvariant() switch
        {
            "north" or "up" => "up",
            "west" or "left" => "left",
            "east" or "right" => "right",
            _ => "down"
        };
    }

    private void ApplyPalette()
    {
        if (_material is null) return;
        _material.SetShaderParameter("cloak_tint", ArmorColor(_armor));
        _material.SetShaderParameter("palette_enabled", !string.IsNullOrWhiteSpace(_armor));
        if (_bladeSprite is not null)
        {
            _bladeSprite.Visible = !_rolling && !string.IsNullOrWhiteSpace(_weapon);
            _bladeSprite.Modulate = WeaponColor(_weapon);
            if (_guard is not null && !_bladeSprite.Visible) _guard.Hide();
        }
        if (_gripSprite is not null)
            _gripSprite.Visible = !_rolling && !string.IsNullOrWhiteSpace(_weapon);
    }

    private static Color ArmorColor(string name)
    {
        if (name.Contains("wayfarer", System.StringComparison.OrdinalIgnoreCase)) return new Color("#4e91b5");
        if (name.Contains("gold", System.StringComparison.OrdinalIgnoreCase) || name.Contains("plate", System.StringComparison.OrdinalIgnoreCase)) return new Color("#b99b50");
        if (name.Contains("leather", System.StringComparison.OrdinalIgnoreCase) || name.Contains("hide", System.StringComparison.OrdinalIgnoreCase)) return new Color("#9a603d");
        if (name.Contains("cloth", System.StringComparison.OrdinalIgnoreCase) || name.Contains("robe", System.StringComparison.OrdinalIgnoreCase)) return new Color("#77629d");
        if (name.Contains("abyss", System.StringComparison.OrdinalIgnoreCase) || name.Contains("crystal", System.StringComparison.OrdinalIgnoreCase)) return new Color("#469b9c");
        if (string.IsNullOrWhiteSpace(name)) return new Color("#668650");
        return new Color("#667b8c");
    }

    private static Color WeaponColor(string name)
    {
        if (name.Contains("rust", System.StringComparison.OrdinalIgnoreCase) || name.Contains("copper", System.StringComparison.OrdinalIgnoreCase)) return new Color(1.22f, 1.11f, .96f);
        if (name.Contains("gold", System.StringComparison.OrdinalIgnoreCase)) return new Color("#e4c45e");
        if (name.Contains("abyss", System.StringComparison.OrdinalIgnoreCase) || name.Contains("crystal", System.StringComparison.OrdinalIgnoreCase)) return new Color("#70e9dc");
        if (name.Contains("shadow", System.StringComparison.OrdinalIgnoreCase)) return new Color("#a681d2");
        if (string.IsNullOrWhiteSpace(name)) return new Color("#d9e0df");
        return new Color(.85f, 1.28f, 1.48f);
    }
}
