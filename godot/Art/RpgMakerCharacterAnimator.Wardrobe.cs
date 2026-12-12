using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Art;

public partial class RpgMakerCharacterAnimator
{
    private const string WardrobeArt = LpcArt + "GearModules/";
    private static readonly Dictionary<string, Texture2D> WardrobeTextures = new();
    private readonly Dictionary<string, Sprite2D> _wardrobeLayers = new();
    private readonly Dictionary<string, string> _wardrobePieces = new();

    private bool _shieldRaised;
    private Texture2D? _wardrobePortrait;
    public Texture2D? WardrobePortrait => _workshopLpcPortrait ?? _wardrobePortrait;

    internal void SetShieldRaised(bool raised)
    {
        if (!UseLpcWarrior || raised == _shieldRaised) return;
        _shieldRaised = raised;
        RefreshWardrobePose();
    }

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
        _sprite.FrameChanged += RefreshWardrobePose;
        _sprite.AnimationChanged += RefreshWardrobePose;
    }

    public void SetWardrobe(IReadOnlyDictionary<string, string> gear, bool shieldUsable)
    {
        if (!UseLpcWarrior) return;
        _wardrobePieces.Clear();
        foreach (var (slot, item) in gear)
        {
            string? piece = item switch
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
            };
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
            "guard" => "idle",
            "guardwalk" => "walk",
            _ => action,
        };
        foreach (var (slot, layer) in _wardrobeLayers)
        {
            layer.Texture = _wardrobePieces.TryGetValue(slot, out string? piece)
                ? WardrobeSheet(piece, actionSheet) : null;
            layer.Visible = layer.Texture is not null && (slot != "offhand" || !_shieldRaised);
            int frame = action == "guard" ? Mathf.Min(_sprite.Frame, 1) : _sprite.Frame;
            layer.RegionRect = new Rect2(frame * LpcCell, row * LpcCell, LpcCell, LpcCell);
        }
    }

    private void UpdateWardrobePortrait()
    {
        var idle = (AtlasTexture)_sprite.SpriteFrames.GetFrameTexture("idle_down", 0);
        using var atlas = idle.Atlas.GetImage();
        using var composition = atlas.GetRegion(new Rect2I(0, 0, LpcCell, LpcCell));
        var cell = new Rect2I(0, 0, LpcCell, LpcCell);
        foreach (string slot in _wardrobeLayers.Keys)
        {
            if (!_wardrobePieces.TryGetValue(slot, out var piece) || WardrobeSheet(piece, "idle") is not { } sheet) continue;
            using var overlay = sheet.GetImage();
            composition.BlendRect(overlay, cell, Vector2I.Zero);
        }
        using var cropped = composition.GetRegion(new Rect2I(37, 39, 54, 58));
        _wardrobePortrait = ImageTexture.CreateFromImage(cropped);
    }

    private void RefreshWardrobeScale()
    {
        foreach (var layer in _wardrobeLayers.Values)
        {
            layer.Scale = Vector2.One;
            layer.Offset = _lpcNativeOffset;
        }
    }
}
