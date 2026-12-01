using Godot;

namespace AbyssalLegacy;

internal static class InventoryArt
{
    private static Texture2D Load(string name) => GD.Load<Texture2D>($"res://Assets/Art/Interface/Gear/Pixel/{name}.png");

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
        "weapon" => "Sword", "offhand" => "Shield", "head" => "Hood", "chest" => "Mail",
        "hands" => "Gloves", "feet" => "Boots", "ring" => "Ring", "amulet" => "SilverAmulet", _ => "Ring"
    });
}
