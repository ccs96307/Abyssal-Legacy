using Godot;

namespace AbyssalLegacy;

public readonly record struct FloorTheme(string Name, Color Floor, Color FloorAlt, Color Wall, Color WallEdge, Color Accent, Color Glow)
{
    public static FloorTheme For(int floor) => floor switch
    {
        0 => new("Entrance", new("#394640"), new("#424d45"), new("#202b2a"), new("#4a5141"), new("#d1ae67"), new("#a5d2a9")),
        1 => new("Abandoned Dungeon", new("#3c4540"), new("#454a43"), new("#202d32"), new("#56605a"), new("#bd9c64"), new("#d1ae75")),
        2 => new("Goblin Hold", new("#383f35"), new("#414537"), new("#262e25"), new("#5c5540"), new("#c78e55"), new("#d8ba6b")),
        3 => new("Gloom Caverns", new("#2b3940"), new("#334249"), new("#19262d"), new("#475761"), new("#73c6b6"), new("#62cbbf")),
        4 => new("Necropolis", new("#393640"), new("#44404a"), new("#25232f"), new("#5c5261"), new("#c7b88e"), new("#b6a7d7")),
        _ => new("Abyssal Threshold", new("#30283e"), new("#392e49"), new("#1c172b"), new("#574263"), new("#dc75a4"), new("#df73b7")),
    };
}
