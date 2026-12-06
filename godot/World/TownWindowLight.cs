using System;
using System.Collections.Generic;
using Godot;

namespace AbyssalLegacy;

// Byte 255 marks colour-preserving enamel. Glass occupies 0–254. Matching the
// finished pixels drops panes subsequently hidden by a wing, roof or damage.
internal sealed class TownWindowLight
{
    internal sealed record Mask(Rect2I Bounds, byte[] Data);
    private readonly List<(Rect2I Area, byte[] Stamp, float Strength, bool Honey, bool Enamel)> panes = [];

    internal void Capture(Image canvas, Rect2I area, string module, Func<int,int,bool>? allow = null)
    {
        float inset = module switch
        {
            "bay_flowers" or "bay_shutters" or "casement_indigo" or "casement_herb"
                or "clean_casement" => .28f,
            "bay_oriel" or "bay_tracery" or "civic_lancet" or "lancet_glass" => .12f,
            "gallery" or "loft" or "dial" or "trade_enamel" => 0,
            "civic_dormer" => .39f, "shop_crossgable" => .33f,
            _ => -1, // Signs, awnings, bottles and open shop displays are not glass.
        };
        if (inset < 0) return;
        int margin = (int)(area.Size.X * inset);
        area = area.GrowIndividual(-margin, 0, -margin, 0)
            .Intersection(new Rect2I(Vector2I.Zero, canvas.GetSize()));
        if (!area.HasArea()) return;
        using var stamp = canvas.GetRegion(area);
        if (allow != null)
            for (int y=0;y<area.Size.Y;y++)
            for (int x=0;x<area.Size.X;x++)
                if (!allow(area.Position.X+x,area.Position.Y+y)) stamp.SetPixel(x,y,Colors.Transparent);
        if (module == "dial")
            for (int y = 0; y < 41; y++)
            for (int x = 0; x < 41; x++)
                if ((x - 20) * (x - 20) + (y - 20) * (y - 20) > 400) stamp.SetPixel(x, y, Colors.Transparent);
        float strength = module == "gallery" ? 1 : .78f + .055f * ((area.Position.X + area.Position.Y) % 5);
        panes.Add((area, stamp.GetData(), strength, module is "casement_herb" or "civic_dormer" or "dial", module == "trade_enamel"));
    }

    internal Mask? Finish(Image art, int damage = 0)
    {
        if (panes.Count == 0) return null;
        var bounds = panes[0].Area;
        foreach (var pane in panes) bounds = bounds.Merge(pane.Area);
        bounds = bounds.Grow(10).Intersection(new Rect2I(Vector2I.Zero, art.GetSize()));
        int stride = bounds.Size.X;
        byte[] data = new byte[stride * bounds.Size.Y];
        bool any = false;
        foreach (var (area, stamp, strength, honey, enamel) in panes)
        {
            using var final = art.GetRegion(area);
            var pixels = final.GetData();
            var delta = area.Position - bounds.Position;
            bool lit = false;
            for (int y = 0, i = 0; y < area.Size.Y; y++)
            for (int x = 0; x < area.Size.X; x++, i += 4)
            {
                int r = stamp[i], g = stamp[i + 1], b = stamp[i + 2];
                bool glass = enamel ? Math.Max(r, Math.Max(g,b)) > 125 : honey ? r > 174 && g >= 100 && r > g + 10 && g > b + 36
                    : g >= r + 10 && b >= r + 5 && g <= b + 32;
                if (!glass || stamp[i + 3] != 255 || pixels[i + 3] != 255) continue;
                // Soot changes even intact glass. Compare its exact aged colour
                // so fallen beams and broken panes still erase the emission.
                int expected = damage > 0 ? TownRuinArt.AgedTone(r, g, b, damage / 3) : r << 16 | g << 8 | b;
                if ((pixels[i] << 16 | pixels[i + 1] << 8 | pixels[i + 2]) != expected) continue;
                data[(delta.Y + y) * stride + delta.X + x] =
                    enamel ? (byte)255 : (byte)Math.Min(254, strength * (1f - damage * .003f) * (132 + g * .60f));
                lit = true;
            }
            if (!lit) continue;
            any = true;
            if (enamel) continue;
            // A quiet falloff across the sill. Keep stone and leadwork dark.
            var halo = area.Grow(10).Intersection(bounds);
            var center = area.GetCenter();
            for (int y = halo.Position.Y; y < halo.End.Y; y++)
            for (int x = halo.Position.X; x < halo.End.X; x++)
            {
                float nx = (x - center.X) / (area.Size.X * .5f + 10);
                float ny = (y - center.Y) / (area.Size.Y * .5f + 10);
                float f = Math.Max(0, 1 - nx * nx - ny * ny);
                int j = (y - bounds.Position.Y) * stride + x - bounds.Position.X;
                data[j] = Math.Max(data[j], (byte)(45 * strength * f * f));
            }
        }
        return any ? new Mask(bounds, data) : null;
    }
}
