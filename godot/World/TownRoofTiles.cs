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
            "slate" => style % 2 == 0 ? "407682" : "4c698b",
            "terracotta" => style % 3 == 0 ? "ae5350" : "bc6647",
            _ => style % 2 == 0 ? "946342" : "806045"
        });
        Cap = field.Lerp(new Color("e2b76e"), .5f);
    }
    internal const int Width = 16, Height = 14, Bias = 2400;

    internal Color At(int u, int v, bool receding)
    {
        const int w = Width, h = Height;
        // Positive translation preserves the running bond on opposing planes.
        u += Bias; v += Bias;
        int row = v / h, yy = v % h;
        int offset = u + (row & 1) * (w / 2);
        int col = offset / w, xx = offset % w;
        int edge = Math.Min(xx, w - 1 - xx);
        if (receding) return field.Darkened(yy > h - 4 ? .16f : .06f);
        int toe = h - 1 - Math.Max(0, 2 - edge);
        if (yy > toe || xx == w - 1) return field.Darkened(.38f);
        if (yy == toe) return field.Darkened(.22f);
        if (yy == toe - 1) return field.Lightened(.19f);
        if (yy <= 1) return field.Darkened(.23f);
        int shift = (col * 11 + row * 31 + row * col * 19) % 9 - 4;
        float gain = 1 + shift * .012f + (round ? .13f * (1 - Math.Abs(xx - 5) / 8f)
            : xx == 1 ? .13f : xx < 6 ? .04f : 0);
        return new Color(field.R * gain, field.G * gain, field.B * gain);
    }
}
