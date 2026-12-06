using Godot;
using System;

namespace AbyssalLegacy;

// Sized to the existing linden envelope. Trunks stay on the planned anchors.
// The winter shaders turn the light upper facets into snow, leaving the
// undersides green. Build the same cutout for the crown and its cast shadow.
internal static class NorthernFir
{
    const int Count = 8, Width = 94, Height = 100;
    private static readonly Lazy<Image[]> Cutouts = new(() =>
    {
        var art = new Image[Count];
        for (int i=0; i<Count; i++) art[i]=Paint(i);
        return art;
    });
    private static readonly ImageTexture?[] Textures = new ImageTexture?[Count];
    internal static Image Art(int kind) => Cutouts.Value[kind];
    // Called on the scene thread only.
    internal static Texture2D Texture(int kind) => Textures[kind] ??= ImageTexture.CreateFromImage(Art(kind));

    internal static int Choose(uint hash, float cold)
    {
        // Mix low bits too. Wilderness placement already selects very low rolls.
        hash ^= hash >> 16;
        hash *= 0x7feb352d;
        hash ^= hash >> 15;
        return (hash & 255) < 148 * Mathf.SmoothStep(.22f,.86f,cold) ? (int)(hash >> 8) % Count : -1;
    }

    private static Image Paint(int variant)
    {
        var rng = new Random(9167 + variant * 413);
        var ink = Image.CreateEmpty(Width,Height,false,Image.Format.Rgba8);
        Color[] bark = [new("302631"),new("704034"),new("bb6943"),new("e59a55")];
        Color[] needles = [new("2d4746"),new("234f43"),new("30654d"),new("41836a"),
            new("6da57c"),new("95c98e"),new("c0e6a0"),new("e9f4bf")];
        int cx = Width/2;
        // Flared roots, warm west face and two dark seams.
        for (int y=59; y<97; y++)
        {
            int r = 5 + Math.Max(0,y-90);
            for (int x=-r; x<=r; x++)
            {
                if (y>94 && Math.Abs(x)<r-4) continue;
                int tone = Math.Abs(x)==r || y==96 ? 0 :
                    x==-r+2 || x==-1 && y>83 ? 3 : x>1 || x==-3 ? 1 : 2;
                ink.SetPixel(cx+x,y,bark[tone]);
            }
        }
        // A low uneven skirt sits on the trunk anchor and catches the same
        // snow as the branches. Keep the bottom outline in the ground shade.
        for (int x=-19; x<=19; x++)
        {
            int depth = 6 - Math.Abs(x)/4 + (x*x+variant)%3/2;
            if (Math.Abs(x)<4) depth -= 3;
            int bottom = 98-Math.Abs(x)/9;
            for (int j=0; j<depth; j++)
                ink.SetPixel(cx+x,bottom-j,needles[j==0 ? 1 : j>=depth-2 ? 6 : 4]);
        }
        // Looking down on the crown: paint from the lowest whorl up,
        // from outer branches toward the lower, foreshortened front sprays.
        bool spreading = variant >= 4;
        int tiers = 5 + variant%3, lean = rng.Next(-8,9);
        float spread = 27 + variant%4*3.6f;
        for (int i=tiers; i>=1; i--)
        {
            float t = i/(float)tiers;
            int crownTop = spreading ? 9 : 2;
            int y = crownTop + (int)((60-crownTop)*(i-1f)/(tiers-1));
            int x = cx + (int)(lean*(1-t)) + rng.Next(-2,3);
            float profile = spreading ? .28f + .75f*MathF.Sin(2.25f*t) : MathF.Pow(t,.81f);
            float width = spread*profile;
            int sprays = i == 1 ? 3 : 5;
            for (int n=0; n<sprays; n++)
            {
                float side = n==sprays-1 ? .20f*MathF.Sin(i*2.1f+variant) : (n%2==0?-1:1)*(1-n/2*.51f);
                int dx = Math.Clamp((int)(side*width) + rng.Next(-4,5), 4-x, Width-5-x);
                int drop = 14 + (int)(10*(1-Math.Abs(side))) + rng.Next(-3,3);
                var tip = new Vector2(dx,drop);
                float length = tip.Length(), radius = 4.75f + t*6f;
                var axis = tip / length;
                var normal = new Vector2(-axis.Y,axis.X);
                if (normal.Y > .1f) normal = -normal;
                float phase = rng.NextSingle()*6;
                for (int yy=y; yy<=Math.Min(92,y+drop+7); yy++)
                for (int xx=Math.Max(0,x+Math.Min(0,dx)-11);xx<Math.Min(Width,x+Math.Max(0,dx)+12);xx++)
                {
                    var p = new Vector2(xx-x,yy-y);
                    float u = p.Dot(axis)/length;
                    if (u<=0 || u>=1) continue;
                    float v = p.Dot(normal);
                    float wave = MathF.Sin(u*length*.93f - MathF.Abs(v)*.86f + phase);
                    float half = radius*MathF.Sin(MathF.PI*u)*(1+.14f*wave);
                    float edge = half - MathF.Abs(v);
                    if (edge<0) continue;
                    float band = MathF.Abs(v/half - .31f);
                    float lit = 6.55f - band*5.2f - u*.9f + .46f*wave - side*.52f
                        - t*(.58f+.15f*(variant%3)) - .65f*(xx-cx)/spread;
                    int shade = edge<1.15f ? 0 : Math.Clamp((int)MathF.Round(lit),1,7);
                    ink.SetPixel(xx,yy,needles[shade]);
                }
            }
        }
        return ink;
    }
}
