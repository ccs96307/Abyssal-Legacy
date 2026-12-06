using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private enum LairForm { Vault, Caldera, Geode }
    private LairForm _form = LairForm.Caldera;
    private float _lairPhase, _lairLean;
    internal List<Rect2>? RelicBounds { get; private set; }
    private readonly List<LairOutgrowth> _lairOutgrowths = [];

    // Unit directions and lengths are prepared once when relics are placed;
    // the ground-mask sampler only needs dot products to grow their rock back
    // into the main court.
    private readonly record struct LairOutgrowth(Vector2 Start, Vector2 Direction, float Length);

    // Keep the same chamber and stair footprint in all worlds. Changes in
    // silhouette come from the arch and its two independently sorted flanks.
    private static LairForm FormAt(Vector2I coordinate, SurfaceGeography? geography, int seed)
    {
        Vector2 site = ((Vector2)coordinate + Vector2.One * .5f) * RegionPixelSize;
        Vector2 climate = geography?.ClimateSurfaceBlend(site) ?? Vector2.Zero;
        return climate.Y >= .57f ? LairForm.Geode : climate.X >= .72f ? LairForm.Caldera
            : (LairForm)(unchecked((uint)seed) % 3);
    }

    internal static Texture2D LairMapIcon(OverworldState world)
    {
        string file = FormAt(world.DragonLairLocation, world.Geography, world.Seed) switch
        {
            LairForm.Geode => "lair_geode_icon.svg",
            LairForm.Vault => "lair_vault_icon.svg",
            _ => "dragon_map_icon.png"
        };
        return GD.Load<Texture2D>(RegionArt + file);
    }

    private void ChooseLairForm(int seed)
    {
        _form = FormAt(_coordinate, _geography, seed);
        uint key = unchecked((uint)seed);
        _lairPhase = (key % 157)*.04f;
        _lairLean = Mathf.Cos(_lairPhase);
        SetMeta("lair_form", _form.ToString());
    }

    internal (string En, string Zh) LairDetail => _form switch
    {
        LairForm.Vault => ("A golden winged seal guards the stone vault.", "金翼紋章守著古老的石門。"),
        LairForm.Geode => ("Blue fire flickers among the crystal spires.", "晶簇間閃爍著幽藍火光。"),
        _ => ("Embers drift up from the basalt steps.", "餘燼從玄武岩石階間升起。")
    };

    internal bool StirLair()
    {
        if (_rocks == null || _rocks[0].GetShaderParameter("echo").AsSingle() > .01f) return false;
        var tween = CreateTween().SetParallel();
        foreach (var material in _rocks)
        {
            material.SetShaderParameter("echo",1f);
            tween.TweenProperty(material,"shader_parameter/echo",0f,1.65);
        }
        return true;
    }

    private List<ShaderMaterial>? _rocks;
    private void BuildLairArch(Texture2D mouth)
    {
        _rocks = [];
        var shader = GD.Load<Shader>("res://World/LairArch.gdshader");
        Sprite2D Part(Texture2D sheet, Vector2 pivot, float scale, bool portal)
        {
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("arch", portal);
            material.SetShaderParameter("form", (int)_form);
            if (_form != LairForm.Caldera)
            {
                string detail = _form == LairForm.Vault
                    ? (portal ? "vault" : "pillar") : (portal ? "crystals" : "cluster");
                material.SetShaderParameter("detail", Load(RegionArt+"lair_"+detail+".svg"));
            }
            else if (!portal) material.SetShaderParameter("detail",Load(RegionArt+"lair_fissures.svg"));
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
        var steps = Load(RegionArt + (_form switch
        {
            LairForm.Vault => "lair_vault_steps.svg",
            LairForm.Geode => "lair_geode_steps.svg",
            _ => "dragon_steps.svg"
        }));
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
            Color = new Color(_form == LairForm.Geode ? "#7eccff" : "#ff9555"), TextureScale = 2.3f, Energy = 0f, Visible = false };
        wall.AddChild(glow);
        _villageLights.Add((glow,1.12f));
        var crag = Load(RegionArt+"highland_crag.png");
        foreach (int side in new[] {-1,1})
        {
            var rock = Part(crag,new Vector2(224+side*85,282),1.04f,false);
            rock.Scale = _form switch
            {
                LairForm.Vault => new(1.22f,1.84f),
                LairForm.Geode => new(1.08f,side==1 ? 1.82f : 1.30f),
                _ => new(1.04f,side==1 ? 1.53f : 1.29f)
            };
            AddCanopyShadow(rock, .94f);
            rock.FlipH = side == 1;
            rock.Modulate = new Color("#a796b8");
        }
    }

    private void PlaceLairCrag(Vector2I cell)
    {
        bool geode = _form == LairForm.Geode;
        if (!PlaceRegionFeature("highland_crag",cell,new(3,2),
            tint:new Color(geode ? "#879ac3" : "#ab96a9"))) return;
        var sprite = _depthSprites[^1];
        sprite.FlipH = cell.X > 14;
        AddCanopyShadow(sprite,.91f);
        if (geode)
        {
            // Smaller crystal fans rooted in the same exposed rock formation.
            var crystal = new Sprite2D {
                Texture = Load(RegionArt+"lair_cluster.svg"), TextureFilter = TextureFilterEnum.Nearest,
                Position = new(sprite.FlipH ? -18 : 18,-7), Offset = new(0,-40),
                Scale = Vector2.One * (sprite.FlipH ? .51f : .68f),
                FlipH = sprite.FlipH
            };
            sprite.AddChild(crystal);
        }
    }

    private void PlaceLairRelics(int seed)
    {
        RelicBounds = [];
        _lairOutgrowths.Clear();
        // Keep a clear apron around the stairs and the southern approach. The outer two cell band is also left clear so
        // scaled sprites do not get cut off at a neighbouring region seam.
        bool SafePerch(Vector2I p, int width) =>
            p.X >= 2 && p.Y >= 2 && p.X + width <= RegionSizeCells.X - 2 && p.Y <= RegionSizeCells.Y - 4 &&
            !(p.X <= 10 && p.X + width > 5 && p.Y >= 5 && p.Y <= 11);

        using var rng = NewRandom(0x4C414952 ^ ((int)_form * 0x1021) ^ seed);
        void Place(string id, int width, float scale, Vector2I[] candidates)
        {
            // A stable per-region shuffle gives each seed a different alcove
            // arrangement while preserving the same walkable stair footprint.
            for (int i = candidates.Length - 1; i > 0; i--)
            {
                int j = rng.RandiRange(0, i);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
            // Keep the shuffled order among equally good perches. First
            // separate silhouettes and balance both sides of the promenade.
            int Penalty(Vector2I anchor)
            {
                Vector2 foot = new((anchor.X + width*.5f)*TileSize, (anchor.Y+2)*TileSize);
                var clearance = new Rect2(foot-new Vector2(width*16+10,88), new Vector2(width*32+20,98));
                int score = LairCoverage(foot) < .45f ? 1 : 0;
                if (RelicBounds.Count == 1 && (foot.Y < 310) == (RelicBounds[0].End.Y < 310))
                    score += 2;
                foreach (var used in RelicBounds)
                    if (clearance.Intersects(used)) score += 4;
                return score;
            }
            foreach (var anchor in candidates.OrderBy(Penalty))
            {
                if (!SafePerch(anchor, width)) continue;
                if (!PlaceRegionFeature(id,anchor,new(width,2))) continue;
                var sprite = _depthSprites[^1];
                sprite.Scale = Vector2.One*scale;
                var bounds = sprite.Transform * sprite.GetRect();
                RelicBounds.Add(bounds);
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
        // For a northern or eastern approach, the southern forecourt is
        // open. Keep the secondary perch close to the dais. With a southern
        // road, move it to the side instead so the entry lane remains clear.
        int nearCourt = _openExits.HasFlag(OverworldRegionExits.South) ? 4 : 8;
        var eggs = new[] { new Vector2I(16,4), new(18,4), new(16,12), new(18,13), new(12,14), new(19,3), new(nearCourt,13) };
        var hoard = new[] { new Vector2I(14,5), new(15,12), new(19,11), new(13,14), new(22,13), new(nearCourt,13), new(18,3) };
        var bones = new[] { new Vector2I(21,11), new(19,13), new(12,13), new(14,4), new(nearCourt,13), new(22,12), new(nearCourt+1,14) };

        // The form changes what catches the eye: a guarded cache in the vault,
        // a nursery in the geode, and old remains around the caldera.
        switch (_form)
        {
            case LairForm.Vault:
                Place("dragon_hoard",3,1.08f,hoard);
                Place("dragon_eggs",3,1.16f,eggs);
                Place("dragon_bones",4,1.04f,bones);
                break;
            case LairForm.Geode:
                Place("dragon_eggs",3,1.30f,eggs);
                Place("dragon_hoard",3,.94f,hoard);
                Place("dragon_bones",4,1.06f,bones);
                break;
            default:
                Place("dragon_bones",4,1.15f,bones);
                Place("dragon_hoard",3,1f,hoard);
                Place("dragon_eggs",3,1.08f,eggs);
                break;
        }

        // Build connectors only after all relics have been selected. Candidate
        // scoring above therefore sees the same original land mask and keeps
        // every seeded perch in its established position.
        Vector2 outgrowthRoot = new(405 + _lairLean * 12, 350 + Mathf.Sin(_lairPhase) * 8);
        foreach (var bounds in RelicBounds)
        {
            Vector2 perch = new(bounds.GetCenter().X, bounds.End.Y - 15);
            Vector2 delta = outgrowthRoot - perch;
            float length = delta.Length();
            if (length > 1f)
                _lairOutgrowths.Add(new LairOutgrowth(perch, delta / length, length));
        }
    }

    private void UpdateRockCover(Vector2 hero)
    {
        if (_rocks == null) return;
        for (int i=0; i<_rocks.Count; i++)
        {
            _rocks[i].SetShaderParameter("opening",GlobalPosition+new Vector2(224,195));
            _rocks[i].SetShaderParameter("hero",hero);
            _rocks[i].SetShaderParameter("sort_y", GlobalPosition.Y + (i==0 ? 195 : 282));
        }
    }
}
