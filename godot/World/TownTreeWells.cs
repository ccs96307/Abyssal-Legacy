using Godot;
using System;
using System.Collections.Generic;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

// Garden circles share the scale and stone courses of the public street.
// Only planned town trees get a well. Open country, roads and doors stay clear.
internal static class TownTreeWells
{
    internal static void Plant(Image canvas, ProceduralTownExperiment town, HashSet<Vector2I> gardens,
        List<TownStreetProp> props,
        List<TownPropBody> bodies, HashSet<Vector2I> reserved, Func<int,int,bool> street,
        Func<Vector2,Vector2>? climate)
    {
        if (climate is null) return;
        int count = 0;
        var w = canvas.GetWidth();
        var h = canvas.GetHeight();
        for (int i=0;i<props.Count;i++)
        {
            var tree = props[i];
            if (tree.AssetKey is not ("civic_linden" or "civic_cherry")) continue;
            var anchor = new Vector2I(tree.Destination.GetCenter().X,tree.Destination.End.Y-1);
            if (!gardens.Contains(anchor/32)) continue;
            var center = anchor - Vector2I.Down*7;
            if (climate(center).Y<.42f) continue;
            int radius = Math.Clamp(tree.Destination.Size.X/4+13,35,49);
            for (int j=0;j<bodies.Count;j++)
                if (i!=j && bodies[j].Blocks(center,radius+2))
                    radius=Math.Min(radius,(int)bodies[j].Bounds.GetCenter().DistanceTo(center)
                        -(int)(bodies[j].Bounds.Size.Length()/2)-2);
            int min = Math.Max(30,(int)(bodies[i].Bounds.Size.X*.44f)+8);
            // Shrink the entire well to fit. Never clip an arc against a curb.
            for (int y=-radius;y<=radius && radius>=min;y++)
            for (int x=-radius;x<=radius;x++)
            {
                int squared = x*x+y*y;
                if (squared>radius*radius) continue;
                var q = center+new Vector2I(x,y);
                var cell = q/32;
                if ((uint)q.X>=w || (uint)q.Y>=h
                    || reserved.Contains(cell) || town.Layout.BlockedTerrainCells.Contains(cell)
                    || street(q.X,q.Y))
                    radius=(int)Math.Sqrt(squared)-2;
            }
            if (radius<min) continue;
            Paint(canvas,center,radius,reserved);
            count++;
        }
        if (count>0) GD.Print($"TOWN_WELLS seed={town.Streets.Seed} count={count}");
    }

    private static void Paint(Image canvas, Vector2I center, int radius, HashSet<Vector2I> reserved)
    {
        Color border=new("5c6773"), side=new("9c897f"), stone=new("dac5a4"),
            sun=new("fff2cf"), ice=new("dae8ec"), inner=new("75969e");
        int sectors = radius>48 ? 20 : 16;
        for(int y=-radius;y<=radius;y++)
        for(int x=-radius;x<=radius;x++)
        {
            float d = MathF.Sqrt(x*x+y*y), edge=radius-d;
            if (edge<0) continue;
            var p = center+new Vector2I(x,y);
            reserved.Add(p/32);
            Color ground=canvas.GetPixel(p.X,p.Y);
            if (edge>12)
            {
                canvas.SetPixel(p.X,p.Y,new Color("dbe8e6").Lerp(ground,ground.A*.42f) with { A = 1f });
                continue;
            }
            float angle = MathF.Atan2(y,x);
            float fraction = angle*sectors/Mathf.Tau;
            bool joint = Math.Abs(fraction-MathF.Round(fraction))<.04f;
            Color c = edge<1.6f ? border : edge<3 ? side :
                edge<5 ? sun : edge<9 ? stone : edge<10.5f ? side : inner;
            if (edge>=3 && edge<9)
            {
                if (joint) c=side;
                if (MathF.Cos(3*angle+center.X*.02f)+.5f*MathF.Sin(angle)>.54f)
                    c=c.Lerp(ice,.84f);
            }
            // Preserve the existing projected tree shadow on the lighter masonry.
            canvas.SetPixel(p.X,p.Y,c.Darkened(Math.Clamp((.85f-ground.G)*ground.A,0,.34f)));
        }
        // Trailing winter foliage sits inside the southern coping, below
        // the crown. Breaks leave the trunk and masonry clearly visible.
        for (int direction=-1;direction<=1;direction+=2)
        {
            for (int j=0;j<4;j++)
            {
                float a = .18f + j*.29f;
                var pt = center + new Vector2I(direction*(int)((radius-15)*MathF.Cos(a)),
                    (int)((radius-15)*MathF.Sin(a)));
                int r = 5+(j+center.X)%3;
                for(int dx=-r;dx<=r;dx++)
                {
                    int up=(int)MathF.Sqrt(r*r-dx*dx);
                    for(int dy=-up;dy<=up;dy++)
                        canvas.SetPixel(pt.X+dx,pt.Y+dy,dy==up ? border :
                            dy<-up+2 ? ice : dy<0 ? new Color("5e9b83") : new Color("326663"));
                }
                if (j%2==1)
                {
                    canvas.FillRect(new Rect2I(pt.X-2,pt.Y-2,4,4),new Color("af3448"));
                    canvas.SetPixel(pt.X-1,pt.Y-2,sun);
                }
            }
        }
    }
}
