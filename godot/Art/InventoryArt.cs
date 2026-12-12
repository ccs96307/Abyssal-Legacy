using System.Collections.Generic;
using Godot;

namespace AbyssalLegacy;

internal static class InventoryArt
{
    private const int PackedSize = 128;
    private const int OpticalSize = 104;
    private static readonly Dictionary<string, Texture2D> PackedCache = new();
    private static readonly Dictionary<string, Texture2D> GlyphCache = new();

    private static Texture2D Load(string name) => GD.Load<Texture2D>($"res://Assets/Art/Interface/Gear/Pixel/{name}.png");

    /// <summary>Returns an inventory-only, optically centered version of an item sprite.</summary>
    public static Texture2D? PackIcon(string item)
    {
        var source = Icon(item);
        return source == null ? null : Pack(source, PackedCache, false);
    }

    /// <summary>Returns a consistent monochrome silhouette for an equipment slot.</summary>
    public static Texture2D SlotGlyph(string slot) => Pack(Slot(slot), GlyphCache, true);

    private static Texture2D Pack(Texture2D source, Dictionary<string, Texture2D> cache, bool silhouette)
    {
        var key = source.ResourcePath + (silhouette ? "#glyph" : "#packed");
        if (cache.TryGetValue(key, out var cached)) return cached;

        // Import textures stay untouched; conversion happens once per source and is cached.
        using var src = source.GetImage();
        var bounds = src.GetUsedRect();
        if (bounds.Size.X <= 0 || bounds.Size.Y <= 0)
        {
            cache[key] = source;
            return source;
        }

        using var cropped = src.GetRegion(bounds);
        var factor = Mathf.Min(1f, OpticalSize / (float)Mathf.Max(bounds.Size.X, bounds.Size.Y));
        var w = Mathf.Max(1, Mathf.RoundToInt(bounds.Size.X * factor));
        var h = Mathf.Max(1, Mathf.RoundToInt(bounds.Size.Y * factor));
        if (w != cropped.GetWidth() || h != cropped.GetHeight()) cropped.Resize(w, h, Image.Interpolation.Nearest);

        using var canvas = Image.CreateEmpty(PackedSize, PackedSize, false, Image.Format.Rgba8);
        canvas.Fill(Colors.Transparent);
        var ox = (PackedSize - w) / 2;
        var oy = (PackedSize - h) / 2;
        // A one-pixel deep umber edge gives varied original sprites a shared readable contour.
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var color = cropped.GetPixel(x, y);
            if (color.A <= 0) continue;
            if (silhouette)
                color = new Color(.81f, .70f, .57f, color.A);
            else
            {
                // Warm the shadows and lift the midtones without multiplying the sprite by its rarity color.
                float light = color.Luminance;
                Color grade = color.Lerp(new Color(light * 1.04f, light, light * .93f, color.A), .13f);
                color = new Color(Mathf.Min(1f, grade.R * 1.14f), Mathf.Min(1f, grade.G * 1.12f), Mathf.Min(1f, grade.B * 1.10f), color.A);
            }
            canvas.SetPixel(ox + x, oy + y, color);
        }

        var edge = new Color(0.12f, 0.09f, 0.08f, 0.94f);
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            if (cropped.GetPixel(x, y).A <= 0) continue;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var nx = x + dx; var ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < w && ny < h && cropped.GetPixel(nx, ny).A <= 0 && canvas.GetPixel(ox + nx, oy + ny).A <= 0)
                    canvas.SetPixel(ox + nx, oy + ny, edge);
            }
        }

        var packed = ImageTexture.CreateFromImage(canvas);
        cache[key] = packed;
        return packed;
    }

    public static Texture2D? Icon(string item) => string.IsNullOrEmpty(item) ? null : Load(item switch
    {
        "Rustbound Sword" => "Sword", "Echo Fang" or "Rat Fang" => "Fang",
        "Goblin Hood" => "Hood", "Wayfarer Mail" => "Mantle", "Chitin Mail" => "Mail",
        "Bone Greaves" => "Boots", "Healing Draught" => "Potion",
        "Aegis Buckler" => "Shield", "Ember Band" => "EmberBand",
        "Timber" => "Timber", "Stone" => "Stone", "Consecrated Ash" => "Ash",
        "Survey Rubbing" => "Scroll", "Luminous Mycena" => "Fungus",
        "Larkspur Cap" => "LarkspurCap", "Wayfarer Gloves" => "WayfarerGloves",
        "Pilgrim Shoes" => "PilgrimShoes", "Trail Boots" => "TrailBoots", "Silver Amulet" => "SilverAmulet",
        "Ratfang Dagger" => "RatfangDagger", "Wayfarer Staff" => "WayfarerStaff",
        "Deepstone Greatsword" => "DeepstoneGreatsword",
        _ when item.Contains("glove", System.StringComparison.OrdinalIgnoreCase) || item.Contains("gauntlet", System.StringComparison.OrdinalIgnoreCase) => "Gloves",
        _ when item.Contains("boot", System.StringComparison.OrdinalIgnoreCase) || item.Contains("greave", System.StringComparison.OrdinalIgnoreCase) || item.Contains("shoe", System.StringComparison.OrdinalIgnoreCase) => "Boots",
        _ when item.Contains("hood", System.StringComparison.OrdinalIgnoreCase) || item.Contains("helm", System.StringComparison.OrdinalIgnoreCase) || item.Contains("hat", System.StringComparison.OrdinalIgnoreCase) || item.Contains("cap", System.StringComparison.OrdinalIgnoreCase) || item.Contains("crown", System.StringComparison.OrdinalIgnoreCase) => "Hood",
        _ when item.Contains("ring", System.StringComparison.OrdinalIgnoreCase) || item.Contains("band", System.StringComparison.OrdinalIgnoreCase) => "Ring",
        _ when item.Contains("amulet", System.StringComparison.OrdinalIgnoreCase) => "SilverAmulet",
        _ when item.Contains("mail", System.StringComparison.OrdinalIgnoreCase) || item.Contains("armor", System.StringComparison.OrdinalIgnoreCase) || item.Contains("robe", System.StringComparison.OrdinalIgnoreCase) => "Mail",
        _ when item.Contains("greatsword", System.StringComparison.OrdinalIgnoreCase) => "DeepstoneGreatsword",
        _ when item.Contains("staff", System.StringComparison.OrdinalIgnoreCase) => "WayfarerStaff",
        _ when item.Contains("shield", System.StringComparison.OrdinalIgnoreCase) || item.Contains("buckler", System.StringComparison.OrdinalIgnoreCase) => "Shield",
        _ when item.Contains("dagger", System.StringComparison.OrdinalIgnoreCase) => "RatfangDagger",
        _ when item.Contains("blade", System.StringComparison.OrdinalIgnoreCase) || item.Contains("sword", System.StringComparison.OrdinalIgnoreCase) || item.Contains("fang", System.StringComparison.OrdinalIgnoreCase) => "Sword",
        _ => "Relic"
    });

    public static Texture2D Slot(string slot) => Load(slot switch
    {
        "weapon" => "Sword", "offhand" => "Shield", "head" => "Hood", "chest" => "Mail", "life" => "Potion",
        "hands" => "Gloves", "feet" => "Boots", "ring" => "Ring", "amulet" => "SilverAmulet", _ => "Ring"
    });
}
