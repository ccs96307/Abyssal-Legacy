using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private const int MaskStep = 4;

    private void AddContinuousGround()
    {
        int width = (int)RegionPixelSize.X / MaskStep;
        int height = (int)RegionPixelSize.Y / MaskStep;
        // RGBA carries trail, loam, water and sand/volcanic soil coverage. The render grid is
        // finer than the collision grid and samples the same phase on every seam.
        var rgba = new byte[width * height * 4];
        Vector2 regionOrigin = (Vector2)_coordinate * RegionPixelSize;
        byte[] trail = TrailMask(width, height);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Vector2 local = new Vector2(x + .5f, y + .5f) * MaskStep;
            Color surface = SampleTerrain(local);
            float sea = SeaCoverage(regionOrigin + local);
            if (_kind == "bandit")
            {
                Vector2 radius = new Vector2(139 + _banditTier * 54, 108 + _banditTier * 35);
                float outskirts = ((local - RegionPixelSize * .5f) / radius).Length();
                surface.G = Mathf.Max(surface.G, .61f * (1f - Mathf.SmoothStep(.28f, 1.23f, outskirts)));
            }
            surface.B = Mathf.Max(surface.B, sea);
            // Green carries land moisture when dry and the saltwater mask
            // under water, so lakes and sea can share the same streamed chunk.
            surface.G = Mathf.Max(surface.G * (1f - surface.B), sea);
            surface.A = _kind == "dragon_lair" ? LairCoverage(local)
                : Mathf.Max(surface.A, Mathf.SmoothStep(.012f, .22f, sea));
            surface.R = trail[y * width + x] / 255f * (1f - surface.B);
            int index = (y * width + x) * 4;
            rgba[index] = (byte)surface.R8;
            rgba[index + 1] = (byte)surface.G8;
            rgba[index + 2] = (byte)surface.B8;
            rgba[index + 3] = (byte)surface.A8;
        }

        using var masks = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/OverworldGround.gdshader") };
        material.SetShaderParameter("grass", Load(RegionArt + "camp_grass_1.png"));
        material.SetShaderParameter("grass_variant", Load(RegionArt + "camp_grass_2.png"));
        material.SetShaderParameter("earth", Load(RegionArt + "surface_path.png"));
        material.SetShaderParameter("water", Load(RegionArt + "surface_water.png"));
        material.SetShaderParameter("loam", Load(RegionArt + "surface_loam.png"));
        material.SetShaderParameter("basalt", Load("res://Assets/Art/DungeonTiles/BasaltPaving.png"));
        material.SetShaderParameter("volcanic", _kind == "dragon_lair");
        material.SetShaderParameter("region_origin", regionOrigin);
        material.SetShaderParameter("region_extent", RegionPixelSize);
        material.SetShaderParameter("pixel_pitch", SunlitCamp.PixelScale);
        AddChild(new Sprite2D {
            Name = "ContinuousGround", Texture = ImageTexture.CreateFromImage(masks),
            Centered = false, Scale = Vector2.One * MaskStep, Material = material,
            TextureFilter = TextureFilterEnum.Linear, ZIndex = -2,
        });
    }

    private Color SampleTerrain(Vector2 position)
    {
        Vector2 sample = position / TileSize - Vector2.One * .5f;
        Vector2I cell = (Vector2I)sample.Floor();
        Vector2 factor = sample - (Vector2)cell;
        return TerrainMask(cell).Lerp(TerrainMask(cell + Vector2I.Right), factor.X)
            .Lerp(TerrainMask(cell + Vector2I.Down).Lerp(TerrainMask(cell + Vector2I.One), factor.X), factor.Y);
    }

    private Color TerrainMask(Vector2I cell)
    {
        if (!InBounds(cell))
        {
            cell = new Vector2I(Mathf.Clamp(cell.X, 0, RegionSizeCells.X - 1),
                Mathf.Clamp(cell.Y, 0, RegionSizeCells.Y - 1));
        }
        return _ground[cell.X, cell.Y] switch
        {
            Ground.Damp or Ground.Tilled => new Color(0, 1, 0, 0),
            Ground.Water => new Color(0, 0, 1, 0),
            Ground.Sand => new Color(0, 0, 0, 1),
            _ => new Color(0, 0, 0, 0)
        };
    }
}
