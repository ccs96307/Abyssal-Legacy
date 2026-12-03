using System;
using Godot;
using Use = AbyssalLegacy.Application.ProceduralTownParcels.BuildingUse;

namespace AbyssalLegacy;

internal static class TownRoofStack
{
    internal static Image Draw(TownStructure house)
    {
        bool forge = house.Building.Use == Use.Workshop;
        bool twin = house.Building.Use is Use.Inn or Use.Shop || house.Style % 4 == 0;
        int w = forge ? 30 : twin ? 25 : 20, h = forge ? 58 : 34 + house.Style % 3 * 7;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        Color dark = new("392e38"), shade = new("704540"), brick = new("b6684e"),
            clay = new("da8d5e"), cream = new("f1ce97"), stone = new("bc9877");
        void Box(int x, int y, int width, int height, Color c) => img.FillRect(new Rect2I(x, y, width, height), c);
        Box(2, 10, w - 4, h - 12, dark);
        for (int y = 12; y < h - 5; y++)
            for (int x = 3; x < w - 3; x++)
            {
                int joint = (x + y / 5 % 2 * 5) % 10;
                var color = y % 5 == 0 || joint == 0 ? shade
                    : forge || house.Style % 3 == 0 ? (y % 5 == 1 ? clay : brick)
                    : y % 5 == 1 ? cream : stone;
                img.SetPixel(x, y, x > w * 2 / 3 ? color.Lerp(dark, .42f) : color);
            }
        void Cap(int y)
        {
            Box(0, y, w, 6, dark); Box(1, y + 1, w - 2, 4, stone);
            Box(2, y + 1, w - 4, 2, cream); Box(w - 6, y + 3, 5, 2, shade);
        }
        Cap(h - 6);
        if (forge) Cap(h - 19);
        Cap(10);
        int count = twin ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            int x = w / 2 + (twin ? i * 10 - 5 : 0), r = forge && !twin ? 8 : 5;
            Box(x - r + 1, 3, r * 2 - 2, 10, shade); Box(x - r + 2, 5, r, 7, brick); Box(x - r + 2, 6, 2, 6, clay);
            Box(x - r, 1, 2 * r, 6, dark); Box(x - r + 1, 0, r * 2 - 2, 5, clay); Box(x - r + 2, 1, 2 * r - 4, 3, dark);
            Box(x - r + 2, 4, r, 1, cream);
        }
        return img;
    }

    // A short cast shadow follows the actual cutout. Never darken a pixel
    // outside the assembled building.
    internal static void Seat(Image roof, Image feature, int x, int baseline)
    {
        var ink = new Color("292437");
        int width = feature.GetWidth(), height = feature.GetHeight();
        for (int y = 0; y < height; y++)
            for (int col = 0; col < width; col++)
            {
                int px = x - width / 2 + col + 4 + (height - y) / 5, py = baseline - height + y + 5;
                if ((uint)px >= roof.GetWidth() || (uint)py >= roof.GetHeight()) continue;
                Color surface = roof.GetPixel(px, py);
                if (surface.A >= .99f && feature.GetPixel(col, y).A > .5f)
                    roof.SetPixel(px, py, surface.Lerp(ink, .36f));
            }
    }
}
