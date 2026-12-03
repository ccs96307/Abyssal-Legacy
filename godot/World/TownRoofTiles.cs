using System;
using Godot;
namespace AbyssalLegacy;

// Cut tile courses in roof-plane coordinates. The same restrained outline,
// rim and enamel tones recur on the civic belfry, gable boards and cornices.
internal readonly struct TownRoofTiles
{
    internal static readonly Color[] Fascia = [new("513f42"), new("eed095"), new("b98552"), new("794d39"), new("493536")];
    private readonly Color field;
    private readonly bool round;
    internal Color Cap { get; }
    internal TownRoofTiles(string material, int style)
    {
        round = material == "terracotta";
        field = new Color(material switch
        {
            "slate" => (style % 3) switch { 0 => "377882", 1 => "416585", _ => "4a798c" },
            "terracotta" => (style % 3) switch { 0 => "ab4d46", 1 => "bc633e", _ => "a65144" },
            _ => (style % 3) switch { 0 => "915d42", 1 => "745042", _ => "8c6345" }
        });
        Cap = field.Lerp(new Color("e2b76e"), .5f);
    }
    internal const int Width = 13, Height = 12, Bias = 2400;

    internal Color At(int u, int v, bool receding)
    {
        const int w = Width, h = Height;
        // Positive translation preserves the running bond on opposing planes.
        u += Bias; v += Bias;
        int row = v / h, yy = v % h;
        int offset = u + (row & 1) * (w / 2);
        int col = offset / w, xx = offset % w;
        int edge = Math.Min(xx, w - 1 - xx);
        // Compressed rear pitches need low-contrast seams, not a flat color bar.
        if (receding) return field.Darkened(xx == 0 ? .30f : yy > h - 4 ? .12f : .19f);
        int toe = h - 1 - Math.Max(0, 2 - edge);
        if (yy > toe || xx == w - 1) return field.Darkened(.38f);
        if (yy == toe) return field.Darkened(.22f);
        if (yy == toe - 1) return field.Lightened(.19f);
        if (yy <= 1) return field.Darkened(.23f);
        uint batch = unchecked((uint)(col * 73856093 ^ row * 19349663));
        batch ^= batch >> 13;
        float gain = .81f + batch % 11 * .014f + yy * .022f;
        gain += round ? .24f * (1 - Math.Abs(xx - 4) / 5f)
            : xx == 1 ? .19f : xx < 5 ? .04f : -.02f;
        var c = new Color(field.R * gain, field.G * gain, field.B * gain);
        if (yy == toe - 2 && xx < 5 && batch % 5 < 2)
            c = c.Lerp(new Color(1f, .88f, .65f), .24f);
        return c;
    }
}
