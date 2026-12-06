using System;
using Godot;
using Use = AbyssalLegacy.Application.ProceduralTownParcels.BuildingUse;

namespace AbyssalLegacy;

internal static class TownRoofStack
{
    internal static Image Draw(TownStructure house)
    {
        bool forge = house.Building.Use == Use.Workshop;
        bool inn = house.Building.Use == Use.Inn;
        bool bakery = house.Building.Use == Use.Shop
            && house.Building.Trade == AbyssalLegacy.Application.ShopTrade.Bakery;
        bool twin = !forge && !bakery && (inn || house.Building.Use == Use.Shop || house.Style % 4 == 0);
        int w = forge ? 30 : twin || bakery ? 25 : 20, h = forge ? 58 : 34 + house.Style % 3 * 7;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        Color dark = new("392e38"), shade = new("704540"), brick = new("b6684e"),
            clay = new("da8d5e"), cream = new("f1ce97"), stone = new("bc9877"),
            soot = new("342d36"), ember = new("f4a45f");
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
            int x = w / 2 + (twin ? i * 10 - 5 : 0);
            int r = forge ? 8 : bakery ? 7 : inn ? 4 : 5;
            // Trade-specific flues keep the cutout footprint stable while
            // giving each roof stack a distinct, readable top silhouette.
            int shaftTop = forge ? 2 : bakery ? 4 : inn ? 5 : 3;
            Box(x - r + 1, shaftTop + 2, r * 2 - 2, 8, shade);
            Box(x - r + 2, shaftTop + 3, r * 2 - 4, 7, brick);
            Box(x - r + 2, shaftTop + 4, 2, 6, clay);
            Box(x - r, shaftTop, 2 * r, 5, dark);
            Box(x - r + 1, shaftTop - 1, r * 2 - 2, 4, clay);
            Box(x - r + 2, shaftTop, 2 * r - 4, 2, soot);
            Box(x - r + 2, shaftTop + 3, r * 2 - 4, 1, cream);
            if (forge)
            {
                // A broad furnace cowl with a pair of dark flue mouths.
                Box(x - r - 1, shaftTop + 7, r * 2 + 2, 2, dark);
                Box(x - 1, shaftTop, 2, 2, cream);
            }
            else if (bakery)
            {
                // Oven shoulder and glowing arched vent make this single stack
                // read as a baker's oven rather than a generic domestic flue.
                Box(x - r - 1, shaftTop + 8, r * 2 + 2, 3, brick);
                Box(x - 3, 15, 6, 5, dark);
                Box(x - 2, 16, 4, 3, soot);
                Box(x - 1, 18, 2, 1, ember);
            }
            else if (inn)
            {
                // Paired tall, narrow flues with individual rain caps.
                Box(x - r - 1, shaftTop + 8, r * 2 + 2, 2, shade);
                Box(x - r + 1, shaftTop - 2, r * 2 - 2, 2, cream);
            }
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
