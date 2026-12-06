using Godot;
using System;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

// Projected roof module. The octagonal drum, curved metal cap, glazing
// and finial share the street's palette and the parent elevation's depth.
internal static class TownRoofLantern
{
    internal static Image Draw(ShopTrade trade, float snow)
    {
        bool dome = trade == ShopTrade.Chartmaker;
        bool spire = trade == ShopTrade.Herbalist;
        bool copper = trade == ShopTrade.Bakery;
        int rise = dome ? 23 : spire ? 32 : copper ? 20 : 16;
        int eave = 12 + rise;
        var image = Image.CreateEmpty(51,eave+31,false,Image.Format.Rgba8);
        Color ink = new("352b40"), dark = new("69413d"), bronze = new("b37442"),
            gold = new("e7b467"), glint = new("ffebaf");
        Color metal = new(dome ? "375984" : spire ? "327167" : copper ? "ab5240" : "71608b");
        Color high = new(dome ? "82c5e2" : spire ? "95ddbc" : copper ? "ffbd78" : "d3afe1");
        void Pixel(int x,int y,Color c) => image.SetPixel(25+x,y,c);
        // Four clipped corners, raised mouldings and three arched lights.
        for (int x=-23; x<=23; x++)
        {
            int ax=Math.Abs(x), side=Math.Max(0,ax-11);
            for (int y=0;y<=29;y++)
            {
                bool sill=y>=22;
                if (ax>(sill ? 22:20)) continue;
                Color c = sill ? y switch
                {
                    22 or 26 => gold, 23 => bronze, 24 or 28 => dark, 25 => ink,
                    27 => bronze, _ => ink
                } : ax is 10 or 20 ? ink : ax is 9 or 19 ? gold : bronze;
                int u=ax<=9 ? ax : Math.Abs(ax-15);
                int r=ax<=9 ? 7 : 3;
                if (u<=r && !sill)
                {
                    int arch=6+(int)Math.Round(r-Math.Sqrt(r*r-u*u));
                    if (y>=arch) c=u==r || y==arch || y==21 ? ink :
                        y==14 || x==0 ? gold :
                        u==r-2 ? new Color("78bac4") : new Color("30617b");
                }
                if (side>0) c=c.Darkened(x<0 ? .08f : .27f);
                Pixel(x,eave+y-side/2,c);
            }
        }
        var previous = new int[51];
        for (int y=0;y<=rise+4;y++)
        {
            float t=Math.Min(1,y/(float)rise);
            float profile=dome ? MathF.Sqrt(t*(2-t)) :
                spire ? .77f*t+.23f*t*t*t : copper ? MathF.Sin(t*1.4f) : .24f+.76f*t;
            int radius=Math.Clamp((int)(23*profile),2,23);
            if (y>=rise) radius=25;
            for (int x=-radius;x<=radius;x++)
            {
                float u=x/(float)radius;
                int side=Math.Max(0,Math.Abs(x)-radius/2);
                int yy=12+y-side/2;
                Color c;
                if (y>=rise) c=(y-rise) switch {0=>glint,1=>gold,2=>dark,3=>bronze,_=>ink};
                else
                {
                    float shine=Math.Clamp(1-Math.Abs(u+.34f)*2.8f,0,1);
                    c=metal.Lerp(high,.76f*shine);
                    if (u>.54f) c=c.Darkened(.28f);
                    if ((y==rise/2 && !dome) || Math.Abs(x)==radius/2) c=gold;
                    else if (Math.Abs(x)==radius/2+1) c=dark;
                    if (snow>.16f && (t<.26f-.09f*u || t>.92f))
                        c=c.Lerp(new Color(x<0 ? "fff6e5":"b6d4e1"),snow);
                }
                // As the cap widens the near rim moves forward in projection.
                // Rasterize the full span or the side facets leak dotted rows.
                int last = previous[x+25];
                if (last > 0)
                    for (int gap=last+1;gap<yy;gap++) Pixel(x,gap,c);
                previous[x+25]=yy;
                Pixel(x,yy,Math.Abs(x)==radius ? ink : c);
            }
        }
        // Compass rose above the map shop, a bud above the glasshouse.
        for (int y=0;y<15;y++)
        {
            int r=dome ? Math.Max(1,6-2*Math.Abs(y-6)) :
                Math.Max(1, (spire?4:3)-Math.Abs(y-6));
            if (y==12 || y==13) r=3;
            for(int x=-r;x<=r;x++)
                Pixel(x,y,x==r ? ink : x==-r ? bronze : x<=0 ? glint : gold);
        }
        return image;
    }
}
