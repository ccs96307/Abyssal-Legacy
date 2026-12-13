using Godot;
using System;
using System.Collections.Generic;
using AbyssalLegacy.Application;

namespace AbyssalLegacy.Art;

public partial class RpgMakerCharacterAnimator
{
    private const string WardrobeArt = LpcArt + "GearModules/";
    private static readonly Dictionary<string, Texture2D> WardrobeTextures = new();
    private readonly Dictionary<string, Sprite2D> _wardrobeLayers = new();
    private readonly Dictionary<string, string> _wardrobePieces = new();
    private Sprite2D? _offhandBackLayer;
    private (StringName Animation, int Frame, string Sheet)? _lastWardrobePose;

    private Texture2D? _wardrobePortrait;
    public Texture2D? WardrobePortrait => _workshopLpcPortrait ?? _wardrobePortrait;
    internal bool HasLpcShieldWardrobe => UseLpcWarrior && _wardrobePieces.ContainsKey("offhand");

    private void ConfigureWardrobe()
    {
        foreach (string slot in new[] { "chest", "feet", "hands", "head", "offhand" })
        {
            var layer = new Sprite2D
            {
                Name = $"Wardrobe_{slot}", TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                RegionEnabled = true, RegionFilterClipEnabled = true, Offset = _lpcNativeOffset,
                Scale = Vector2.One, Visible = false,
            };
            _sprite.AddChild(layer);
            _wardrobeLayers.Add(slot, layer);
        }
        _offhandBackLayer = new Sprite2D
        {
            Name = "Wardrobe_offhand_back", TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            RegionEnabled = true, RegionFilterClipEnabled = true, Offset = _lpcNativeOffset,
            Visible = false, ShowBehindParent = true,
        };
        _sprite.AddChild(_offhandBackLayer);
        _sprite.FrameChanged += RefreshWardrobePose;
        _sprite.AnimationChanged += RefreshWardrobePose;
    }

    public void SetWardrobe(IReadOnlyDictionary<string, string> gear, bool shieldUsable)
    {
        if (!UseLpcWarrior) return;
        _wardrobePieces.Clear();
        _lastWardrobePose = null;
        foreach (var (slot, item) in gear)
        {
            string? piece = HeroOutfits.Find(item)?.Module ?? (item switch
            {
                "Goblin Hood" => "hood_leather",
                "Larkspur Cap" => "cap_iron",
                "Wayfarer Mail" => "chest_brigandine",
                "Chitin Mail" => "chest_plate",
                "Wayfarer Gloves" => "gloves_leather",
                "Trail Boots" => "boots_traveler",
                "Pilgrim Shoes" => "boots_pilgrim",
                "Bone Greaves" => "boots_bone",
                "Aegis Buckler" when shieldUsable => "shield_aegis",
                _ => null,
            });
            if (piece is not null && _wardrobeLayers.ContainsKey(slot))
                _wardrobePieces[slot] = piece;
        }
        ApplyLpcArmorPalette();
        RefreshWardrobePose();
        UpdateWardrobePortrait();
    }

    private static Texture2D? WardrobeSheet(string piece, string action)
    {
        string path = WardrobeArt + $"{piece}_{action}.png";
        if (WardrobeTextures.TryGetValue(path, out var texture)) return texture;
        if (!ResourceLoader.Exists(path)) return null;
        texture = GD.Load<Texture2D>(path);
        WardrobeTextures.Add(path, texture);
        return texture;
    }

    private void RefreshWardrobePose()
    {
        if (_wardrobePieces.Count == 0)
        {
            foreach (var layer in _wardrobeLayers.Values) layer.Hide();
            _offhandBackLayer?.Hide();
            return;
        }

        string animation = _sprite.Animation;
        int separator = animation.IndexOf('_');
        if (separator < 0) return;
        string action = animation[..separator];
        string facing = animation[(separator + 1)..];
        int row = System.Array.IndexOf(Directions, facing);
        if (row < 0) return;

        string actionSheet = action switch
        {
            "attack" => $"attack_{_lpcWeaponKind}",
            "unarmed" => "attack",
            _ => action,
        };
        int frame = _sprite.Frame;
        var pose = (_sprite.Animation, frame, actionSheet);
        if (_lastWardrobePose == pose) return;
        _lastWardrobePose = pose;
        foreach (var (slot, layer) in _wardrobeLayers)
        {
            var texture = _wardrobePieces.TryGetValue(slot, out var piece) ? WardrobeSheet(piece, actionSheet) : null;
            ApplyGearLayer(layer, texture, row, frame);
        }

        if (_offhandBackLayer is { } back)
        {
            var texture = _wardrobePieces.TryGetValue("offhand", out var shield)
                ? WardrobeSheet(shield + "_back", actionSheet) : null;
            ApplyGearLayer(back, texture, row, frame);
        }
    }

    private static void ApplyGearLayer(Sprite2D layer, Texture2D? texture, int row, int frame)
    {
        layer.Texture = texture;
        layer.Visible = texture is not null && (frame + 1) * LpcCell <= texture.GetWidth()
            && (row + 1) * LpcCell <= texture.GetHeight();
        if (layer.Visible) layer.RegionRect = new Rect2(frame * LpcCell, row * LpcCell, LpcCell, LpcCell);
    }

    private bool TryPlayLpcGuard()
    {
        if (_workshopLpcSprite is not null || !HasLpcShieldWardrobe || _guardProgress <= .001f)
            return false;

        if (_guardProgress >= .999f && _moving && _guardMoving)
        {
            string walk = $"guardwalk_{FacingDirection}";
            if (_sprite.Animation != walk || !_sprite.IsPlaying()) _sprite.Play(walk);
            return true;
        }

        string guard = $"guard_{FacingDirection}";
        if (_sprite.Animation != guard) _sprite.Animation = guard;
        if (_sprite.IsPlaying()) _sprite.Pause();
        int frame = Mathf.RoundToInt(_guardProgress * (_sprite.SpriteFrames.GetFrameCount(guard) - 1));
        if (_sprite.Frame != frame) _sprite.SetFrameAndProgress(frame, 0);
        return true;
    }

    private void UpdateWardrobePortrait() => _wardrobePortrait = ComposeWardrobePortrait(0);

    internal Texture2D? WardrobePortraitFor(int row) => row == 0 || _workshopLpcPortrait is not null
        ? WardrobePortrait : ComposeWardrobePortrait(row);

    private Texture2D ComposeWardrobePortrait(int row)
    {
        var idle = (AtlasTexture)_sprite.SpriteFrames.GetFrameTexture($"idle_{Directions[row]}", 0);
        using var atlas = idle.Atlas.GetImage();
        var size = new Vector2I(LpcCell, LpcCell);
        var wardrobeCell = new Rect2I(0, row * LpcCell, LpcCell, LpcCell);
        using var composition = Image.CreateEmpty(LpcCell, LpcCell, false, Image.Format.Rgba8);
        if (_wardrobePieces.TryGetValue("offhand", out var offhand)
            && WardrobeSheet(offhand + "_back", "idle") is { } backSheet)
        {
            using var back = backSheet.GetImage();
            composition.BlendRect(back, wardrobeCell, Vector2I.Zero);
        }

        composition.BlendRect(atlas, new Rect2I((Vector2I)idle.Region.Position, size), Vector2I.Zero);
        foreach (string slot in _wardrobeLayers.Keys)
        {
            if (!_wardrobePieces.TryGetValue(slot, out var piece) || WardrobeSheet(piece, "idle") is not { } sheet) continue;
            using var overlay = sheet.GetImage();
            composition.BlendRect(overlay, wardrobeCell, Vector2I.Zero);
        }

        using var cropped = composition.GetRegion(new Rect2I(32, 30, 64, 67));
        return ImageTexture.CreateFromImage(cropped);
    }

    private void RefreshWardrobeScale()
    {
        foreach (var layer in _wardrobeLayers.Values)
        {
            layer.Scale = Vector2.One;
            layer.Offset = _lpcNativeOffset;
        }
        if (_offhandBackLayer is not null)
        {
            _offhandBackLayer.Scale = Vector2.One;
            _offhandBackLayer.Offset = _lpcNativeOffset;
        }
    }
}
