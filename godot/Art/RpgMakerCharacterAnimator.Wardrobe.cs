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
                Scale = Vector2.One * LpcTextureDensity, Visible = false,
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
        if (LpcTextureDensity > 1f)
        {
            UpdateHighDetailWardrobePortrait();
            return;
        }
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
            layer.Scale = Vector2.One * LpcTextureDensity;
            layer.Offset = _lpcNativeOffset;
        }
    }

    private void UpdateHighDetailWardrobePortrait()
    {
        const int logicalCropX = 37, logicalCropY = 39, logicalCropWidth = 54, logicalCropHeight = 58;
        int density = Mathf.Max(1, (int)LpcTextureDensity);
        int cropX = logicalCropX * density, cropY = logicalCropY * density;
        int cropWidth = logicalCropWidth * density, cropHeight = logicalCropHeight * density;
        using var composition = Image.CreateEmpty(cropWidth, cropHeight, false, Image.Format.Rgba8);
        string idlePath = HeroAppearanceStyle.TexturePath(AppearanceStyleId, "lpc_idle.png");
        if (HeroAppearanceStyle.TryGetPackedCel(AppearanceStyleId, "lpc_idle.png", "idle_down", 0, out var cel))
        {
            using var atlas = GD.Load<Texture2D>(idlePath).GetImage();
            int left = Math.Max(cropX, cel.Margin.X), top = Math.Max(cropY, cel.Margin.Y);
            int right = Math.Min(cropX + cropWidth, cel.Margin.X + cel.Region.Size.X);
            int bottom = Math.Min(cropY + cropHeight, cel.Margin.Y + cel.Region.Size.Y);
            if (right > left && bottom > top)
            {
                var source = new Rect2I(cel.Region.Position.X + left - cel.Margin.X,
                    cel.Region.Position.Y + top - cel.Margin.Y, right - left, bottom - top);
                var destination = new Vector2I(left - cropX, top - cropY);
                composition.BlitRect(atlas, source, destination);
            }
        }

        foreach (string slot in _wardrobeLayers.Keys)
        {
            if (!_wardrobePieces.TryGetValue(slot, out var piece) || WardrobeSheet(piece, "idle") is not { } sheet) continue;
            using var image = sheet.GetImage();
            if (image.GetWidth() < LpcCell || image.GetHeight() < LpcCell) continue;
            using var cropped = image.GetRegion(new Rect2I(logicalCropX, logicalCropY, logicalCropWidth, logicalCropHeight));
            cropped.Resize(cropWidth, cropHeight, Image.Interpolation.Nearest);
            composition.BlendRect(cropped, new Rect2I(0, 0, cropWidth, cropHeight), Vector2I.Zero);
        }
        _wardrobePortrait = ImageTexture.CreateFromImage(composition);
    }
}
