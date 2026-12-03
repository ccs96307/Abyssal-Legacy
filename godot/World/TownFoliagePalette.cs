using Godot;

namespace AbyssalLegacy;

internal enum TownFoliageHue { SunlitLinden, JadeShade, Amber }

internal static class TownFoliagePalette
{
    // Palette assignment happens in broad world-space patches, so nearby trees
    // share a hue and the result stays stable between the map and walk views.
    internal static TownFoliageHue At(Vector2I spritePosition)
    {
        int patchX = Mathf.FloorToInt(spritePosition.X / 256f);
        int patchY = Mathf.FloorToInt(spritePosition.Y / 256f);
        uint hash = unchecked((uint)(patchX * 0x45d9f3b ^ patchY * 0x119de1f3));
        hash ^= hash >> 16;
        hash *= 0x7feb352d;
        hash ^= hash >> 15;
        int choice = (int)(hash % 100);
        return choice < 7 ? TownFoliageHue.Amber
            : choice < 37 ? TownFoliageHue.JadeShade
            : TownFoliageHue.SunlitLinden;
    }

    // Recolor only green/yellow-green pixels; bark and all transparent edges
    // remain authored. Scaling by source luminance retains the pixel-art shading.
    internal static Image RecolorLeaves(Image source, TownFoliageHue hue)
    {
        if (hue == TownFoliageHue.SunlitLinden) return source;
        var target = hue == TownFoliageHue.JadeShade
            ? new Color("#287c70") : new Color("#c79438");
        var result = (Image)source.Duplicate();
        float targetLuma = target.R * .30f + target.G * .59f + target.B * .11f;
        for (int y = 0; y < result.GetHeight(); y++)
            for (int x = 0; x < result.GetWidth(); x++)
            {
                Color pixel = result.GetPixel(x, y);
                if (pixel.A == 0 || pixel.G < pixel.R * .88f || pixel.G < pixel.B * 1.12f) continue;
                float luma = pixel.R * .30f + pixel.G * .59f + pixel.B * .11f;
                Color pastel = hue == TownFoliageHue.JadeShade ? new("d6ef99") : new("ffeb90");
                Color toned = luma < targetLuma
                    ? target.Darkened(1f - luma / targetLuma)
                    : target.Lerp(pastel, (luma - targetLuma) / (1f - targetLuma));
                toned.A = pixel.A;
                result.SetPixel(x, y, toned);
            }
        return result;
    }
}
