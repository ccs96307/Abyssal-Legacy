using Godot;
using System;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    // Place beside a real travel lane. The bell should not obscure a bend,
    // stand in water or force its own way through existing trees and cliffs.
    internal Sprite2D? Watch { get; private set; }
    internal Sprite2D? BuildWatch(Vector2 toward)
    {
        Vector2? best = null;
        Vector2? landing = null;
        float score = float.PositiveInfinity;
        bool lair = _kind == "dragon_lair";
        for (int y = 5; y < RegionSizeCells.Y - 2; y++)
        for (int x = 2; x < RegionSizeCells.X - 4; x++)
        {
            Vector2 baseAt = new((x+1.5f)*TileSize,(y+1)*TileSize);
            if (lair && LairCoverage(baseAt) > .65f) continue;
            Rect2 visible = new(baseAt - new Vector2(49,178), new Vector2(98,178));
            if (lair && visible.Intersects(new Rect2(120,114,206,184))) continue;
            bool clear = true;
            for (int j = y-1; clear && j <= y+1; j++)
            for (int i = x-1; clear && i <= x+3; i++)
                clear = _walkable[i,j] && !_bridge[i,j] &&
                    (j != y || i < x || i > x+2 || !IsConnector(i,j));
            if (!clear) continue;
            var front = baseAt + Vector2.Down * 21;
            float distance = float.PositiveInfinity;
            foreach (var strip in _trail)
                distance = Mathf.Min(distance, DistanceToTrail(front, strip));
            if (distance > 195) continue;
            float cost = toward.DistanceTo(baseAt) * (lair ? .87f : .4f) + distance;
            if (cost >= score) continue;
            if (_depthSprites.Any(s => s.ZIndex >= 0 && (s.Transform * s.GetRect()).Intersects(visible))) continue;
            // A short path into the *front* of the steps. Never paint it
            // through the plinth or across water to a nearby road.
            Vector2? link = null;
            float reach = 196;
            foreach (var strip in _trail)
            {
                var foot = Geometry2D.GetClosestPointToSegment(front, strip.A, strip.B);
                float length = foot.DistanceTo(front);
                if (length >= reach || foot.Y < baseAt.Y+14) continue;
                bool clearWay = true;
                for (float k=0; clearWay && k<length+8; k+=8)
                {
                    var at = front.MoveToward(foot,k);
                    for (int q=-1;q<=1;q++)
                    {
                        var cross = (front.DirectionTo(foot)).Orthogonal()*14*q;
                        var tile = (Vector2I)((at+cross)/TileSize).Floor();
                        if (!IsWalkableCell(tile) || _bridge[tile.X,tile.Y]) clearWay = false;
                    }
                }
                if (!clearWay) continue;
                reach = length;
                link = foot;
            }
            cost += link == null ? 600 : Math.Max(0,reach-distance);
            if (cost >= score) continue;
            landing = link;
            score = cost;
            best = new Vector2(x,y);
        }
        if (best is not { } site) return null;
        PlaceTexture("ProceduralTown/Modular/watch_bell.svg", (Vector2I)site, new(3,1));
        var bell = _depthSprites[^1];
        if (landing is { } join)
        {
            var apron = bell.Position + Vector2.Down * 21;
            _trail.Add(new(bell.Position,apron, VillageLane:true));
            _trail.Add(new(apron,join, VillageLane:true));
        }
        bell.Name = "WatchBell";
        bell.Scale = Vector2.One * SunlitCamp.PixelScale;
        bell.Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://World/WatchBell.gdshader") };
        var light = new PointLight2D { Texture = VillageGlowTexture, Position = new(0,-52),
            TextureScale = 1.4f, Color = new Color("#ffcf91"), Visible = false, Energy = 0 };
        bell.AddChild(light);
        _villageLights.Add((light, .8f));
        AddCanopyShadow(bell, 1.45f);
        return bell;
    }
}
