using System.Collections.Generic;
using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

internal static class InventoryArt
{
    private const string AtlasDirectory = "res://Assets/Art/Interface/Gear/Unified/";
    private const int AtlasColumns = 4;
    private const int CanvasSize = 128;
    private const int ArtSize = 106;

    private static readonly string[] EquipmentCells =
    [
        "Sword", "DeepstoneGreatsword", "RatfangDagger", "WayfarerStaff",
        "Fang", "Shield", "LarkspurCap", "Hood",
        "Mail", "Mantle", "Gloves", "Boots",
        "BoneGreaves", "PilgrimShoes", "Ring", "SilverAmulet",
    ];
    private static readonly string[] SupplyCells =
    [
        "Potion", "Timber", "Stone", "Ash",
        "Scroll", "Fungus", "Relic", "Coins",
        "WayfarerMail", "EmberBand", "Pendant", "WayfarerGloves",
        "TrailBoots", "Herbs", "LarkspurTrade", "SupplyCrate",
    ];
    private static readonly Dictionary<string, Texture2D> PackedIcons = new();
    private static readonly Dictionary<string, Texture2D> SlotGlyphs = new();

    private static Texture2D Load(string name) => GD.Load<Texture2D>($"res://Assets/Art/Interface/Gear/Pixel/{name}.png");

    /// <summary>Uses the same illustrated icon library for the bag, equipment and item details.</summary>
    public static Texture2D? PackIcon(string item)
    {
        if (string.IsNullOrEmpty(item)) return null;
        if (HeroOutfits.Find(item) is { } wearable) return WearableIcon(wearable);
        string name = item switch
        {
            "Wayfarer Mail" => "WayfarerMail",
            "Bone Greaves" => "BoneGreaves",
            "Gold Coins" or "gold_coins" => "Coins",
            "Ashen Herb" => "Herbs",
            "Larkspur Trader" => "LarkspurTrade",
            "Goblin Token" => "Pendant",
            "Supply Crate" => "SupplyCrate",
            _ => ItemName(item),
        };
        EnsureAtlases();
        return PackedIcons.GetValueOrDefault(name, PackedIcons["Relic"]);
    }

    /// <summary>Empty slots retain the same silhouettes as the matching equipped item art.</summary>
    public static Texture2D SlotGlyph(string slot)
    {
        string name = SlotName(slot);
        if (SlotGlyphs.TryGetValue(name, out var glyph)) return glyph;
        EnsureAtlases();
        using var image = PackedIcons[name].GetImage();
        for (int y = 0; y < CanvasSize; y++)
        for (int x = 0; x < CanvasSize; x++)
        {
            Color source = image.GetPixel(x, y);
            if (source.A <= 0) continue;
            float light = Mathf.Floor(Mathf.Clamp(source.Luminance, 0, 1) * 5f) / 5f;
            image.SetPixel(x, y, new Color(.38f + light * .45f, .28f + light * .44f, .24f + light * .35f, source.A));
        }
        return SlotGlyphs[name] = ImageTexture.CreateFromImage(image);
    }

    private static void EnsureAtlases()
    {
        if (PackedIcons.Count > 0) return;
        ReadAtlas("Equipment.png", EquipmentCells);
        ReadAtlas("Supplies.png", SupplyCells);
    }

    private static void ReadAtlas(string fileName, string[] names)
    {
        using var atlas = GD.Load<Texture2D>(AtlasDirectory + fileName).GetImage();
        var size = atlas.GetSize();
        for (int i = 0; i < names.Length; i++)
        {
            int column = i % AtlasColumns;
            int row = i / AtlasColumns;
            var start = new Vector2I(column * size.X / AtlasColumns, row * size.Y / AtlasColumns);
            var end = new Vector2I((column + 1) * size.X / AtlasColumns, (row + 1) * size.Y / AtlasColumns);
            using var cell = atlas.GetRegion(new Rect2I(start, end - start));
            using var art = cell.GetRegion(IconBounds(cell));
            float scale = ArtSize / (float)Mathf.Max(art.GetWidth(), art.GetHeight());
            int w = Mathf.Max(1, Mathf.RoundToInt(art.GetWidth() * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(art.GetHeight() * scale));
            art.Resize(w, h, Image.Interpolation.Nearest);
            using var sprite = Image.CreateEmpty(CanvasSize, CanvasSize, false, Image.Format.Rgba8);
            sprite.BlitRect(art, new Rect2I(0, 0, w, h), new Vector2I((CanvasSize - w) / 2, (CanvasSize - h) / 2));
            PackedIcons.Add(names[i], ImageTexture.CreateFromImage(sprite));
        }
    }

    private static Rect2I IconBounds(Image cell)
    {
        var size = cell.GetSize();
        var first = size;
        var last = Vector2I.Zero;
        for (int y = 0; y < size.Y; y++)
        for (int x = 0; x < size.X; x++)
        {
            // The generated sheets have faint alpha outside cutouts. Measure the visible art
            // while retaining the alpha edge in the two-pixel margin around each sprite.
            if (cell.GetPixel(x, y).A < .5f) continue;
            first.X = Mathf.Min(x, first.X);
            first.Y = Mathf.Min(y, first.Y);
            last.X = Mathf.Max(x, last.X);
            last.Y = Mathf.Max(y, last.Y);
        }
        return first.X <= last.X
            ? new Rect2I(first, last - first + Vector2I.One).Grow(2).Intersection(new Rect2I(Vector2I.Zero, size))
            : new Rect2I(Vector2I.Zero, size);
    }

    public static Texture2D? Icon(string item)
    {
        if (string.IsNullOrEmpty(item)) return null;
        return HeroOutfits.Find(item) is { } wearable ? WearableIcon(wearable) : Load(ItemName(item));
    }

    private static Texture2D WearableIcon(HeroWearable wearable) =>
        GD.Load<Texture2D>($"res://Assets/Art/Interface/Gear/Wearables/{wearable.Module}.png");

    private static string ItemName(string item) => item switch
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
        _ => "Relic",
    };

    public static Texture2D Slot(string slot) => Load(SlotName(slot));

    private static string SlotName(string slot) => slot switch
    {
        "weapon" => "Sword", "offhand" => "Shield", "head" => "Hood", "chest" => "Mail", "life" => "Potion",
        "hands" => "Gloves", "feet" => "Boots", "ring" => "Ring", "amulet" => "SilverAmulet", _ => "Ring",
    };
}
