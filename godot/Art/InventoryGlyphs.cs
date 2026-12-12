using System.Collections.Generic;
using Godot;

namespace AbyssalLegacy.Art;

/// <summary>Small, code drawn inventory marks sharing one warm pixel palette and grid.</summary>
internal static class InventoryGlyphs
{
    private static readonly Color Bronze = new("#9d7046");
    private static readonly Color Ivory = new("#ead7b3");
    private static readonly Dictionary<string, Texture2D> Cache = new();

    // Each cell expands to a 2x2 pixel block, keeping all controls crisp at native scale.
    private static readonly Dictionary<string, string[]> Shapes = new()
    {
        ["all"] = ["........", ".##..##.", ".++..++.", "........", "........", ".##..##.", ".++..++.", "........"],
        ["gear"] = ["...##...", "..####..", ".##++##.", ".##++##.", "..####..", "...##...", "...##...", "........"],
        ["supplies"] = ["...##...", "...##...", "..####..", "..#++#..", "..#++#..", "..#++#..", "...##...", "........"],
        ["backpack"] = ["..####..", ".#++++#.", ".#++++#.", ".##++##.", ".#++++#.", ".#++++#.", "..####..", "........"],
        ["attributes"] = ["........", "......#.", "....#.+.", "....+.+.", "..#.+.+.", "..+.+.+.", ".#######", "........"],
        ["close"] = ["........", ".#....#.", "..+..+..", "...++...", "...++...", "..+..+..", ".#....#.", "........"],
        ["discard"] = ["..####..", ".######.", "..#++#..", "..#++#..", "..#++#..", "...##...", "...##...", "........"],
        ["currency"] = ["..####..", ".#++++#.", "##++++##", "##++++##", ".#++++#.", "..####..", "........", "........"],
        ["capacity"] = ["..####..", ".#++++#.", ".#++++#.", ".#++++#.", ".#++++#.", ".#++++#.", "..####..", "........"],
        ["attack"] = ["......#.", ".....##.", "....##..", "...##...", "..##....", ".##.....", "..#.....", "........"],
        ["armor"] = ["..####..", ".#++++#.", "##++++##", "##++++##", ".##++##.", "..####..", "...##...", "........"],
        ["life"] = [".##..##.", "####.###", "########", ".######.", "..####..", "...##...", "........", "........"],
    };

    public static Texture2D Get(string name)
    {
        if (Cache.TryGetValue(name, out var texture)) return texture;
        var rows = Shapes.GetValueOrDefault(name, Shapes["gear"]);
        using var image = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        for (int y = 0; y < 8; y++)
        for (int x = 0; x < 8; x++)
        {
            char cell = rows[y][x];
            if (cell == '.') continue;
            var color = cell == '#' ? Bronze : Ivory;
            image.SetPixel(x * 2, y * 2, color); image.SetPixel(x * 2 + 1, y * 2, color);
            image.SetPixel(x * 2, y * 2 + 1, color); image.SetPixel(x * 2 + 1, y * 2 + 1, color);
        }
        texture = ImageTexture.CreateFromImage(image);
        Cache[name] = texture;
        return texture;
    }
}
