using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private List<ShaderMaterial>? _rocks;
    private void BuildLairArch(Texture2D mouth)
    {
        _rocks = [];
        var shader = GD.Load<Shader>("res://World/LairArch.gdshader");
        Sprite2D Part(Texture2D sheet, Vector2 pivot, float scale, bool portal)
        {
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("arch", portal);
            var panel = new Sprite2D
            {
                Name = portal ? "LairArch" : "LairShoulder",
                Texture = sheet, TextureFilter = TextureFilterEnum.Nearest,
                Position = pivot, Offset = new(0, -sheet.GetHeight()*.5f),
                Scale = Vector2.One*scale, Material = material
            };
            DepthLayer.AddChild(panel);
            _depthSprites.Add(panel);
            _rocks.Add(material);
            return panel;
        }

        // The visible stairway and the walkable chamber share a centreline.
        // Its back plane sorts before a visitor. Both jagged flanks sort after.
        var steps = Load(RegionArt+"dragon_steps.svg");
        _groundOverlays.Add((steps,new Rect2I(160,166,128,128)));
        var wall = Part(mouth,new Vector2(224,195),1.40f,true);
        // Keep the sort plane north of the landing, with an overhang
        // behind the two buttresses so grass never shows between them.
        wall.Scale = new(1.40f, 1.27f);
        wall.Offset += Vector2.Down * 12;
        var shade = new Sprite2D
        {
            Texture = CanopyShadowTexture, Position = new(224,205), ZIndex = -1,
            Scale = new Vector2(350,205) / CanopyShadowTexture.GetSize()
        };
        DepthLayer.AddChild(shade);
        _depthSprites.Add(shade);
        var glow = new PointLight2D { Texture = VillageGlowTexture, Position = new(0,-6),
            Color = new Color("#ff9555"), TextureScale = 2.3f, Energy = 0f, Visible = false };
        wall.AddChild(glow);
        _villageLights.Add((glow,1.12f));
        var crag = Load(RegionArt+"highland_crag.png");
        foreach (int side in new[] {-1,1})
        {
            var rock = Part(crag,new Vector2(224+side*85,282),1.04f,false);
            rock.Scale = new(1.04f, side == 1 ? 1.53f : 1.29f);
            rock.FlipH = side == 1;
            rock.Modulate = new Color("#a796b8");
        }
    }

    private void PlaceLairRelics()
    {
        // The bank, a ford or the incoming trail can invalidate the default
        // perch. Look for another alcove instead of silently losing the nest.
        void Place(string id, int width, float scale, params Vector2I[] anchors)
        {
            foreach (var anchor in anchors)
            {
                if (!PlaceRegionFeature(id,anchor,new(width,2))) continue;
                var sprite = _depthSprites[^1];
                sprite.Scale = Vector2.One*scale;
                AddCanopyShadow(sprite, scale*.84f);
                if (id != "dragon_bones")
                {
                    var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://World/LairRelic.gdshader") };
                    m.SetShaderParameter("nest",id=="dragon_eggs");
                    sprite.Material=m;
                }
                return;
            }
        }
        Place("dragon_eggs",3,1.28f,new(19,6),new(18,4),new(16,12),new(18,13),new(7,13));
        Place("dragon_hoard",3,1f,new(8,11),new(6,12),new(14,5),new(15,12),new(18,10),new(13,14));
        Place("dragon_bones",4,1.13f,new(21,11),new(19,13),new(12,13),new(14,4),new(4,11));
    }

    private void UpdateRockCover(Vector2 hero)
    {
        if (_rocks == null) return;
        for (int i=0; i<_rocks.Count; i++)
        {
            _rocks[i].SetShaderParameter("hero",hero);
            _rocks[i].SetShaderParameter("sort_y", GlobalPosition.Y + (i==0 ? 195 : 282));
        }
    }
}
