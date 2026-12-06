using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    internal const int MaskStep = 4;

    // Compile this large mask loop up front. Tier transitions during a first
    // forest crossing cost several milliseconds on the scene thread.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private void AddContinuousGround(SurfaceFieldCache.Samples? samples, SurfaceFieldCache.GroundKey inputs)
    {
        if (samples?.Layer is { } cached && cached.Inputs == inputs)
        {
            (_stepTrail, _stepPaving) = (cached.Trail, cached.Paving);
            MountGround(cached.Terrain, cached.Material);
            return;
        }
        int width = (int)RegionPixelSize.X / MaskStep;
        int height = (int)RegionPixelSize.Y / MaskStep;
        // RGBA carries trail, loam, water and sand/volcanic soil coverage. The render grid is
        // finer than the collision grid and samples the same phase on every seam.
        var rgba = new byte[width * height * 4];
        // Neighboring masks share one exterior texel on every edge, including corners.
        int stride = width + 2;
        var waterMask = samples?.Water ?? new byte[stride * (height + 2) * 4];
        int villagePavement = VillagePavement;
        byte[]? pavingMask = villagePavement == 0 ? null : VillagePavingMask(width, height);
        byte[]? climateMask = _geography?.IsCoupled == true ? samples?.Climate ?? new byte[width * height * 2] : null;
        Vector2 regionOrigin = (Vector2)_coordinate * RegionPixelSize;
        byte[] trail = TrailMask(width, height);
        bool soil = false;
        foreach (var tile in _ground)
            if (tile is Ground.Damp or Ground.Tilled or Ground.Sand) { soil = true; break; }
        // X terrain coordinates repeat for every row. Resolve them once so the
        // per-pixel mask loop only interpolates swatches rather than dividing
        // and flooring the same horizontal positions again.
        var terrainX = soil ? new (int Cell, float Factor)[width + 2] : System.Array.Empty<(int Cell, float Factor)>();
        // The terrain swatch at a cell is fixed for this region. Cache the
        // interpolation neighborhood once instead of repeating four bounds
        // checks and ground lookups for every scanline.
        int swatchWidth = RegionSizeCells.X + 2;
        var terrainSwatches = soil ? new Color[swatchWidth * (RegionSizeCells.Y + 2)] : System.Array.Empty<Color>();
        if (soil)
        {
            for (int cellY = -1; cellY <= RegionSizeCells.Y; cellY++)
            for (int cellX = -1; cellX <= RegionSizeCells.X; cellX++)
                terrainSwatches[(cellY + 1) * swatchWidth + cellX + 1] = TerrainMask(new Vector2I(cellX, cellY));
            for (int x = -1; x <= width; x++)
            {
                float sample = (x + .5f) * MaskStep / TileSize - .5f;
                int cell = Mathf.FloorToInt(sample);
                terrainX[x + 1] = (cell, sample - cell);
            }
        }
        bool ordinary = samples != null && _kind is not ("bandit" or "dragon_lair");
        if (ordinary && !soil && samples is { HasStandingWater: false })
        {
            // River banks have their own mask. On dry land only the trail
            // channel needs writing, without per-sample vector arithmetic.
            for (int i = 0; i < trail.Length; i++) rgba[i * 4] = trail[i];
        }
        else for (int y = -1; y <= height; y++)
        {
            bool bare = !soil;
            int cachedCellX = int.MinValue;
            Color topLeft = default, topRight = default, bottomLeft = default, bottomRight = default;
            int cellY = 0;
            float factorY = 0;
            if (soil)
            {
                float terrainY = (y + .5f) * MaskStep / TileSize - .5f;
                cellY = Mathf.FloorToInt(terrainY);
                factorY = terrainY - cellY;
            }
            for (int x = -1; x <= width; x++)
            {
                Vector2 local = new Vector2(x + .5f, y + .5f) * MaskStep;
                bool exterior = x < 0 || y < 0 || x == width || y == height;
                if (exterior && samples != null) continue;
                var wet = samples?.Coverage[y * width + x] ??
                    new Vector2(SeaCoverage(regionOrigin + local), LakeCoverage(local));
                float sea = wet.X, lake = wet.Y;
                if (samples == null)
                    SurfaceFieldCache.WriteWater(waterMask, ((y + 1) * stride + x + 1) * 4,
                        _rivers, regionOrigin + local, sea, lake);
                if (exterior) continue;
                Color surface = default;
                if (soil)
                {
                    // Samples advance horizontally across each row. Resolve the four terrain
                    // swatches only when entering a new cell, while preserving the
                    // horizontal-then-vertical interpolation order exactly.
                    var (cellX, factorX) = terrainX[x + 1];
                    var cell = new Vector2I(cellX, cellY);
                    if (cellX != cachedCellX)
                    {
                        cachedCellX = cellX;
                        int swatch = (cell.Y + 1) * swatchWidth + cell.X + 1;
                        topLeft = terrainSwatches[swatch];
                        topRight = terrainSwatches[swatch + 1];
                        bottomLeft = terrainSwatches[swatch + swatchWidth];
                        bottomRight = terrainSwatches[swatch + swatchWidth + 1];
                        bare = topLeft == default && topRight == default &&
                            bottomLeft == default && bottomRight == default;
                    }
                    if (!bare) surface = topLeft.Lerp(topRight, factorX)
                        .Lerp(bottomLeft.Lerp(bottomRight, factorX), factorY);
                }
                // A single damp tile used to force 38,400 colour blends
                // throughout the forest. Dry spans need only their trail byte.
                if (ordinary && bare && sea == 0 && lake == 0)
                {
                    int dry = y * width + x;
                    rgba[dry * 4] = trail[dry];
                    continue;
                }
                if (samples == null && climateMask is not null)
                {
                    var climate = _geography!.ClimateSurfaceBlend(regionOrigin + local);
                    int channel = (y * width + x) * 2;
                    climateMask[channel] = (byte)(climate.X * 255f);
                    climateMask[channel + 1] = (byte)(climate.Y * 255f);
                }
                if (_kind == "bandit")
                {
                    Vector2 radius = new Vector2(139 + _banditTier * 54, 108 + _banditTier * 35);
                    float outskirts = ((local - RegionPixelSize * .5f) / radius).Length();
                    surface.G = Mathf.Max(surface.G, .61f * (1f - Mathf.SmoothStep(.28f, 1.23f, outskirts)));
                }
                surface.B = Mathf.Max(lake, sea);
                // Keep salinity separate from land moisture so narrow coast bands
                // never interpolate through a swatch of dark wet grass.
                surface.G = Mathf.Max(surface.G, Mathf.SmoothStep(.01f, .35f, lake)) * .38f;
                surface.A = _kind == "dragon_lair" ? LairCoverage(local)
                    : Mathf.Max(surface.A, Mathf.SmoothStep(.012f, .22f, sea));
                int sample = y * width + x;
                surface.R = trail[sample] / 255f * (1f - surface.B);
                int index = sample * 4;
                rgba[index] = (byte)surface.R8;
                rgba[index + 1] = (byte)surface.G8;
                rgba[index + 2] = (byte)surface.B8;
                rgba[index + 3] = (byte)surface.A8;
            }
        }

        using var masks = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        using var waterways = Image.CreateFromData(stride, height + 2, false, Image.Format.Rgba8, waterMask);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/OverworldGround.gdshader") };
        material.SetShaderParameter("grass", Load(RegionArt + "camp_grass_1.png"));
        material.SetShaderParameter("grass_variant", Load(RegionArt + "camp_grass_2.png"));
        material.SetShaderParameter("earth", Load(RegionArt + "road_beaten_earth.png")
            ?? Load(RegionArt + "surface_path.png"));
        if (pavingMask is not null)
        {
            using var paving = Image.CreateFromData(width, height, false, Image.Format.L8, pavingMask);
            material.SetShaderParameter("paving_mask", ImageTexture.CreateFromImage(paving));
            material.SetShaderParameter("paving", Load(RegionArt +
                (villagePavement == 1 ? "road_weathered_brick.png" : "road_dressed_flagstone.png")));
            material.SetShaderParameter("paving_enabled", true);
        }
        material.SetShaderParameter("water", Load(RegionArt + "surface_water.png"));
        material.SetShaderParameter("waterways_mask", ImageTexture.CreateFromImage(waterways));
        if (climateMask is not null)
        {
            using var climate = Image.CreateFromData(width, height, false, Image.Format.Rg8, climateMask);
            material.SetShaderParameter("climate_mask", ImageTexture.CreateFromImage(climate));
            material.SetShaderParameter("climate_enabled", true);
        }
        material.SetShaderParameter("loam", Load(RegionArt + "surface_loam.png"));
        material.SetShaderParameter("basalt", Load("res://Assets/Art/DungeonTiles/BasaltPaving.png"));
        material.SetShaderParameter("volcanic", _kind == "dragon_lair");
        if (_kind == "dragon_lair") material.SetShaderParameter("lair_form",(int)_form);
        material.SetShaderParameter("region_origin", regionOrigin);
        material.SetShaderParameter("region_extent", RegionPixelSize);
        material.SetShaderParameter("pixel_pitch", SunlitCamp.PixelScale);
        var texture = ImageTexture.CreateFromImage(masks);
        (_stepTrail, _stepPaving) = (trail, pavingMask);
        if (samples != null) samples.Layer = new(inputs, texture, material, trail, pavingMask);
        MountGround(texture, material);
    }

    private void MountGround(Texture2D texture, ShaderMaterial material)
    {
        AddChild(new Sprite2D {
            Name = "ContinuousGround", Texture = texture,
            Centered = false, Scale = Vector2.One * MaskStep, Material = material,
            TextureFilter = TextureFilterEnum.Linear, ZIndex = -2,
        });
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
            Ground.Sand => new Color(0, 0, 0, 1),
            _ => new Color(0, 0, 0, 0)
        };
    }
}
