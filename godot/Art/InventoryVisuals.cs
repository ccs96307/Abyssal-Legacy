using System.Collections.Generic;
using Godot;

namespace AbyssalLegacy.Art;

/// <summary>Pixel-cut bronze fittings and recessed item wells shared by the inventory.</summary>
internal static class InventoryVisuals
{
    private static readonly Dictionary<(Color, bool), Texture2D> Wells = new();
    private static Texture2D? _armory;

    internal static readonly Color Ink = new("#18171e");
    internal static readonly Color Brass = new("#b89365");
    internal static readonly Color Ivory = new("#f2ddae");
    internal static readonly Color Recess = new("#171419");

    internal static StyleBoxTexture Well(Color rarity, bool emphasized = false, int padding = 4)
    {
        if (!Wells.TryGetValue((rarity, emphasized), out var texture))
        {
            var shade = new Color("#201b20");
            var edge = rarity.A > 0 ? rarity.Darkened(.46f) : new Color("#58463e");
            using var image = Image.CreateEmpty(18, 38, false, Image.Format.Rgba8);
            image.Fill(new Color("#0d0b10"));
            image.FillRect(new Rect2I(1, 1, 16, 36), edge.Darkened(.46f));
            image.FillRect(new Rect2I(2, 2, 14, 34), shade);
            for (int y = 3; y < 35; y++)
            {
                float position = (y - 3) / 31f;
                Color fill = rarity.A > 0
                    ? shade.Lerp(rarity, .07f + position * position * .31f)
                    : shade.Lerp(Recess, .20f + position * .64f);
                image.FillRect(new Rect2I(3, y, 12, 1), fill);
            }
            image.FillRect(new Rect2I(3, 2, 12, 1), edge);
            image.FillRect(new Rect2I(3, 35, 12, 1), rarity.A > 0 ? rarity.Darkened(.17f) : new Color("#594238"));
            var pin = emphasized ? Ivory : edge.Lightened(.14f);
            foreach (var corner in new[] { new Vector2I(2, 2), new Vector2I(15, 2), new Vector2I(2, 35), new Vector2I(15, 35) })
                image.SetPixel(corner.X, corner.Y, pin);
            if (emphasized)
            {
                image.FillRect(new Rect2I(3, 1, 12, 1), Ivory);
                image.FillRect(new Rect2I(3, 36, 12, 1), Ivory);
                image.FillRect(new Rect2I(1, 3, 1, 32), Ivory);
                image.FillRect(new Rect2I(16, 3, 1, 32), Ivory);
            }
            image.SetPixel(0, 0, Colors.Transparent);
            image.SetPixel(17, 0, Colors.Transparent);
            image.SetPixel(0, 37, Colors.Transparent);
            image.SetPixel(17, 37, Colors.Transparent);
            Wells[(rarity, emphasized)] = texture = ImageTexture.CreateFromImage(image);
        }
        var style = new StyleBoxTexture { Texture = texture };
        style.SetTextureMarginAll(4);
        foreach (Side side in new[] { Side.Left, Side.Right, Side.Top, Side.Bottom })
            style.SetContentMargin(side, padding);
        return style;
    }

    internal static Texture2D Armory()
    {
        if (_armory is not null) return _armory;
        const int width = 360, height = 202;
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var baseStone = new Color("#221d26");
        var insetStone = new Color("#100f18");
        var light = new Color("#45303d");
        var ringShade = new Color("#493633");
        var ringLight = new Color("#765841");
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int dx = x - width / 2;
            float dy = Mathf.Min(y - 76, 0);
            float arch = Mathf.Sqrt(dx * dx + dy * dy * 1.53f);
            Color color = baseStone.Lerp(insetStone, Mathf.Abs(dx) / 270f);
            if (arch <= 88f)
            {
                float glow = Mathf.Clamp(1 - Mathf.Abs(dx) / 110f - Mathf.Abs(y - 95) / 190f, 0, 1);
                color = insetStone.Lerp(light, Mathf.Floor(glow * 13f) / 13f);
            }
            if (arch is > 88 and <= 99)
            {
                color = arch is > 91 and < 94 ? ringLight : ringShade;
                if (y >= 76 && (y - 76) % 21 < 2) color = insetStone;
            }
            if (y >= 155)
                color = color.Lerp(insetStone, .32f + (y - 155) / 80f);
            image.SetPixel(x, y, color);
        }
        image.FillRect(new Rect2I(113, 151, 134, 3), new Color("#8d6e4c"));
        image.FillRect(new Rect2I(105, 154, 150, 4), new Color("#544039"));
        image.FillRect(new Rect2I(97, 158, 166, 2), new Color("#352a2c"));
        _armory = ImageTexture.CreateFromImage(image);
        return _armory;
    }
}
