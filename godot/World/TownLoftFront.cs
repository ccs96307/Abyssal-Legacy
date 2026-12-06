using Godot;
using System;
using Use = AbyssalLegacy.Application.ProceduralTownParcels.BuildingUse;

namespace AbyssalLegacy;

// Built up from the visible street eave. The pediment stands in front of
// the pitch, so it needs both a continuous triangular face and roof behind it.
internal static class TownLoftFront
{
    internal static bool Draw(Image canvas, TownStructure house, int x, int baseline, int room,
        Func<int,int> rise, float snow)
    {
        int peak = rise(0);
        if (house.Civic || peak < 14 || peak > 39 || room < 25) return false;
        int width = 0;
        for (int a=1; a<=Math.Min(room,69); a++)
        {
            int left = rise(-a), right = rise(a);
            if (Math.Abs(left-right)>3 || Math.Min(left,right)<2 || left>peak || right>peak) break;
            width = a;
        }
        if (width<24 || rise(-width)>9 || rise(width)>9) return false;
        var use = house.Building.Use;
        bool arcade = use is Use.Inn or Use.Shop || (use==Use.Home && house.WallMaterial=="stone");
        bool steps = use is Use.Storehouse or Use.Workshop;
        if (!arcade && !steps && house.Style%3==0) return false;
        int Height(int dx)
        {
            float u = Math.Abs(dx)/(float)width;
            int roof = rise(dx);
            if (arcade)
            {
                // Bell gable with a curved hood and concave shoulders.
                float h = u < .42f ? .76f+.24f*MathF.Sqrt(Math.Max(0,1-u*u/.1764f))
                    : .76f*MathF.Pow((1-u)/.58f,2);
                return Math.Max(roof+3, 6+(int)((peak+14)*h));
            }
            if (steps)
                return Math.Max(roof+3, 6+(peak+11)*(4-Math.Min(4,(int)(u*4.6f)))/4);
            return roof+3+(int)(15*(1-u));
        }

        // Prove every column fits the rendered shell, even on recessed wings.
        for (int dx=-width; dx<=width; dx++)
        {
            int top = baseline-Height(dx)-2;
            if (top<0 || x+dx<0 || x+dx>=canvas.GetWidth() || baseline>=canvas.GetHeight()) return false;
            for (int y=top; y<=baseline; y++)
                if (canvas.GetPixel(x+dx,y).A<.99f) return false;
        }
        Color ink = new("503848"), oak = new("985538"), gold = new("d9944f"), light = new("ffe3a1"),
            plaster = new("ffe3ad"), stone = new("e2cbc0");
        Color tile = new(house.RoofMaterial=="slate" ? "315668" :
            house.RoofMaterial=="terracotta" ? "984941" : "674943");
        void P(int dx,int up, Color c) => canvas.SetPixel(x+dx,baseline-up,c);
        int previous = Height(-width);
        for (int dx=-width; dx<=width; dx++)
        {
            int top = Height(dx), a = Math.Abs(dx);
            int next = Height(Math.Min(width,dx+1));
            int outside = Math.Min(previous,next);
            previous = top;
            for (int y=0; y<=top; y++)
            {
                int edge = top-y;
                var c = arcade || steps ? stone : plaster;
                if (steps && (y%8==0 || (dx+width+y/8%2*8)%16==0))
                    c=c.Darkened(.10f);
                if (!steps && !arcade && (Math.Abs(a-width*2/3)<2 || Math.Abs(a-width/2-y)<2))
                    c=oak;
                if (arcade && a>width*.40f && y>3 && y%7==0) c=c.Darkened(.12f);
                if (y<4) c=y==0 ? ink : y==3 ? light : oak;
                if (edge<10) c=edge switch {
                    0 or 1 => ink, 2 or 3 => gold.Lerp(new Color("e6f4fd"),snow),
                    4 or 5 => tile, 6 => gold, 7 or 8 => ink,
                    _ => c.Darkened(.2f)
                };
                if (edge>0 && y>outside+1) c=ink;
                P(dx,y,c);
            }
        }
        // Leaded amber-and-teal glass, or a shuttered loading loft.
        int r = Math.Min(14,width/3);
        Color glass = new("224056"), sky = new("47949f");
        int spring = Math.Min(peak-1,Height(r)-10);
        for (int dx=-r; dx<=r; dx++)
        {
            int a = Math.Abs(dx);
            int arch = spring+(steps ? 2 : (int)Math.Sqrt(r*r-a*a));
            int top = Math.Min(arch,Height(dx)-8);
            for (int y=5; y<=top; y++)
            {
                int edge = Math.Min(r-a,top-y);
                Color c = edge switch {0=>ink,1 or 2=>light,3=>oak,4=>ink,_=>glass};
                if (edge>=5)
                {
                    if (steps) c = y%4==0 ? ink : y%4==1 ? gold : oak;
                    else
                    {
                        c = glass.Lerp(sky,Math.Clamp((top-y-3)/9f,0,1));
                        if (edge>6 && (dx-y+81)%11<2) c=c.Lightened(.18f);
                        if (a==0 || y==spring-2) c=gold;
                        if (dx==1 || y==spring-3 || edge==5) c=ink;
                        int diamond = a+Math.Abs(y-spring+2);
                        if (r>=12 && diamond<=4) c=diamond==4 ? ink :
                            diamond>=2 ? light : new Color("ae5540");
                    }
                }
                P(dx,y,c);
            }
        }
        for (int dx=-r-2; dx<=r+2; dx++)
        {
            P(dx,6,light);
            P(dx,5,gold);
            P(dx,4,ink);
        }
        if (!steps)
            house.Windows?.Capture(canvas,new Rect2I(x-r+3,baseline-spring-r+4,
                2*r-5,spring+r-10),"loft",
                (px,py) => baseline-py <= Math.Min(Height(px-x)-13,
                    spring+(int)Math.Sqrt(r*r-(px-x)*(px-x))-5));
        return true;
    }
}
