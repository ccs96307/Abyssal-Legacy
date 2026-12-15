using Godot;

namespace AbyssalLegacy.Application;

/// <summary>Original pixel art drawn in marker coordinates, with three distinct pile sizes.</summary>
internal static class GoldPileArt
{
    private static readonly Color Shadow = new("#171319a0");
    private static readonly Color Edge = new("#573019");
    private static readonly Color Side = new("#a75b18");
    private static readonly Color Gold = new("#e6a72d");
    private static readonly Color Light = new("#ffdc69");
    private static readonly Color Shine = new("#fff0aa");

    internal static int Tier(int amount) => amount <= 7 ? 0 : amount <= 24 ? 1 : 2;
    internal static float LabelY(int amount) => Tier(amount) switch { 0 => -25, 1 => -34, _ => -43 };

    // Each scan line is integral, so the coins retain hard edges at the game's pixel scale.
    private static void Oval(CanvasItem canvas, int x, int y, int radiusX, int radiusY, Color color)
    {
        for (int dy = -radiusY; dy <= radiusY; dy++)
        {
            float ratio = dy / (float)(radiusY + 1);
            int width = Mathf.FloorToInt(radiusX * Mathf.Sqrt(1 - ratio * ratio));
            canvas.DrawRect(new Rect2(x - width, y + dy, width * 2 + 1, 1), color);
        }
    }

    private static void Coin(CanvasItem canvas, int x, int y, int size = 1)
    {
        int rx = size == 2 ? 5 : 4;
        Oval(canvas, x, y + 2, rx + 1, 2, Edge);
        Oval(canvas, x, y + 1, rx, 2, Side);
        Oval(canvas, x, y - 1, rx + 1, 3, Edge);
        Oval(canvas, x, y - 1, rx, 2, Gold);
        canvas.DrawRect(new Rect2(x - rx + 1, y - 2, rx + 1, 1), Light);
        canvas.DrawRect(new Rect2(x - 1, y - 1, 3, 1), Side);
        canvas.DrawRect(new Rect2(x - rx + 1, y + 2, 1, 1), Light);
        canvas.DrawRect(new Rect2(x + rx - 2, y + 2, 1, 1), Gold);
    }

    internal static void Draw(CanvasItem canvas, int amount)
    {
        int tier = Tier(amount);
        Oval(canvas, 0, 4, 11 + tier * 5, 3 + tier, Shadow);
        // Back-to-front placement gives each pile a stepped silhouette.
        (int X, int Y)[] coins = tier switch
        {
            0 => [(-5, 0), (3, -2), (3, -6), (0, 3)],
            1 => [(-10, -1), (0, -4), (9, -2), (-4, -8), (4, -10), (4, -14), (-8, 3), (1, 3), (11, 2)],
            _ => [(-15, -1), (-5, -4), (7, -5), (16, -1), (-10, -7), (0, -10), (10, -9),
                (-6, -13), (4, -16), (4, -20), (-13, 3), (-3, 3), (8, 3), (17, 3)],
        };
        foreach (var (x, y) in coins) Coin(canvas, x, y, tier == 2 ? 2 : 1);
        int glintX = tier switch { 0 => 1, 1 => 2, _ => 2 };
        int glintY = tier switch { 0 => -10, 1 => -18, _ => -24 };
        canvas.DrawRect(new Rect2(glintX - 2, glintY, 5, 1), Shine);
        canvas.DrawRect(new Rect2(glintX, glintY - 2, 1, 5), Shine);
    }
}
