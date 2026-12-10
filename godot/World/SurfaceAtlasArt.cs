using System;
using System.Collections.Generic;
using Godot;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace AbyssalLegacy;

/// <summary>
/// Shared seeded terrain painting for the parchment world atlas and the surface minimap.
/// Sampling happens in streamed-world pixels, so biome transitions, coastlines, and relief
/// remain continuous across sector boundaries at every output resolution.
/// </summary>
public static class SurfaceAtlasArt
{
    private static readonly int WorldPixelsPerSectorX = (int)OverworldRegionVisual.RegionPixelSize.X;
    private static readonly int WorldPixelsPerSectorY = (int)OverworldRegionVisual.RegionPixelSize.Y;
    private static readonly Color OceanDeep = new("#16466c");
    private static readonly Color OceanMid = new("#236b91");
    private static readonly Color OceanLight = new("#438aad");
    private static readonly Color Meadow = new("#83a957");
    private static readonly Color Forest = new("#4c7d4a");
    private static readonly Color Marsh = new("#637c55");
    private static readonly Color Highland = new("#918b78");
    private static readonly Color Drylands = new("#b49a62");
    private static readonly Color Snowfield = new("#b8c3bd");
    private static readonly float[] OverviewOffsets = [-.34f, 0f, .34f];
    private static readonly ConditionalWeakTable<OverworldState, ChartGeometry> GeometryCache = new();
    private static ChartGeometry GeometryFor(OverworldState state) => GeometryCache.GetValue(state, world => new ChartGeometry(world));

    /// <summary>Builds a complete, deterministic chart texture. Each sector is pixelsPerSector square.</summary>
    public static ImageTexture CreateTerrainTexture(OverworldState state, int pixelsPerSector = 48)
    {
        ArgumentNullException.ThrowIfNull(state);
        // Large worlds use a deliberately small overview. The detailed view is generated
        // only for the portion currently in view (CreateTerrainRegion below).
        if (state.IsLargeWorld) pixelsPerSector = 1;
        pixelsPerSector = Mathf.Clamp(pixelsPerSector, state.IsLargeWorld ? 1 : 8, 256);
        int width = state.GridSize.X * pixelsPerSector;
        int height = state.GridSize.Y * pixelsPerSector;
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var geometry = GeometryFor(state);
        var pixels = new Color[width * height];
        Parallel.For(0, height, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, System.Environment.ProcessorCount) }, y =>
        {
            for (int x = 0; x < width; x++)
            {
                float worldX = (x + .5f) * WorldPixelsPerSectorX / pixelsPerSector;
                float worldY = (y + .5f) * WorldPixelsPerSectorY / pixelsPerSector;
                Color color = Sample(geometry, worldX, worldY, pixelsPerSector);
                // A one-pixel-per-sector overview can otherwise skip a narrow lake
                // between its center samples. Use a small footprint query to retain
                // continental water at overview scale.
                if (state.IsLargeWorld && geometry.Geography is { IsCoupled: true } geography)
                {
                    float lake = 0;
                    foreach (float oy in OverviewOffsets)
                    foreach (float ox in OverviewOffsets)
                        lake = Math.Max(lake, geography.LakeCoverage(new Vector2(
                            worldX + ox * WorldPixelsPerSectorX, worldY + oy * WorldPixelsPerSectorY)));
                    if (lake > .08f)
                        color = color.Lerp(new Color("#78a384").Lerp(new Color("#296d69"), Smooth(.18f, .72f, lake)), Smooth(.08f, .62f, lake));
                }
                pixels[y * width + x] = color;
            }
        });
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            image.SetPixel(x, y, pixels[y * width + x]);
        if (state.IsLargeWorld && state.Rivers is { } rivers)
        {
            foreach (var path in rivers.Paths)
            {
                for (int i = 0; i < path.Count; i++)
                {
                    var a = path[Math.Max(0, i - 1)];
                    var b = path[i];
                    int steps = Math.Max(1, Mathf.CeilToInt(a.DistanceTo(b) / 270f));
                    for (int step = 0; step <= steps; step++)
                    {
                        var p = a.Lerp(b, step / (float)steps);
                        if (state.Geography!.OceanCoverage(p) >= .55f) continue;
                        var pixel = (Vector2I)(p / new Vector2(WorldPixelsPerSectorX, WorldPixelsPerSectorY)).Floor();
                        if (state.IsInBounds(pixel))
                            image.SetPixelv(pixel, image.GetPixelv(pixel).Lerp(new Color("#4b8b93"), .72f));
                    }
                }
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Builds high detail only for a visible sector rectangle.</summary>
    public static ImageTexture CreateTerrainRegion(OverworldState state, Vector2 origin, Vector2 extent, int pixelsPerSector = 48, bool exploredOnly = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        pixelsPerSector = Mathf.Clamp(pixelsPerSector, 1, 96);
        int width = Mathf.Max(1, Mathf.CeilToInt(extent.X * pixelsPerSector));
        int height = Mathf.Max(1, Mathf.CeilToInt(extent.Y * pixelsPerSector));
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var geometry = GeometryFor(state);
        var townPlans = pixelsPerSector >= 4 ? geometry.TownPlansNear(state, origin, extent)
            : Array.Empty<ChartGeometry.TownOverlay>();
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float sx = Mathf.Clamp(origin.X + (x + .5f) * extent.X / width, 0, state.GridSize.X - .0001f);
            float sy = Mathf.Clamp(origin.Y + (y + .5f) * extent.Y / height, 0, state.GridSize.Y - .0001f);
            if (exploredOnly && !state.IsVisited(new Vector2I((int)sx, (int)sy))) continue;
            if (pixelsPerSector >= 4) geometry.EnsureDetail(state, new Vector2I((int)sx, (int)sy));
            var worldPoint = new Vector2(sx * WorldPixelsPerSectorX, sy * WorldPixelsPerSectorY);
            bool stockRoad = !townPlans.Any(plan => plan.Bounds.HasPoint(worldPoint));
            image.SetPixel(x, y, Sample(geometry, worldPoint.X, worldPoint.Y, pixelsPerSector, stockRoad));
        }
        if (townPlans.Length > 0) ChartGeometry.DrawTownPlans(image, state, origin, extent, townPlans, pixelsPerSector, exploredOnly);
        if (exploredOnly && state.IsLargeWorld && pixelsPerSector >= 4)
            SurfaceChart.FeatherDetail(image,state,origin,extent);
        return ImageTexture.CreateFromImage(image);
    }

    // Only the 5x4 local window is cached. Store bare terrain, never fog,
    // buildings or discovery state. Newly planned sectors lose stock roads.
    internal static ImageTexture LocalDetail(OverworldState state, Vector2I origin, int density)
    {
        var geometry = GeometryFor(state);
        var size = new Vector2I(5, 4);
        var plans = geometry.TownPlansNear(state, origin, size);
        var cache = geometry.LocalTiles;
        foreach (var old in cache.Keys.Where(c => !new Rect2I(origin, size).HasPoint(c)).ToArray())
            cache.Remove(old);
        using var image = Image.CreateEmpty(size.X * density, size.Y * density, false, Image.Format.Rgba8);
        var missing = new List<LocalTileSample>();
        for (int row = 0; row < size.Y; row++)
        for (int col = 0; col < size.X; col++)
        {
            var sector = origin + new Vector2I(col, row);
            var center = (sector + Vector2.One * .5f) * OverworldRegionVisual.RegionPixelSize;
            bool stock = !plans.Any(p => p.Bounds.HasPoint(center));
            var offset = new Vector2I(col, row) * density;
            var rect = new Rect2I(offset, Vector2I.One * density);
            if (cache.TryGetValue(sector, out var tile) && (tile.Stock == stock || tile.Stock)
                && tile.Day == state.Day && tile.Bytes.Length == density * density * 4)
            {
                using var src = Image.CreateFromData(density, density, false, Image.Format.Rgba8, tile.Bytes);
                if (tile.Stock && !stock && tile.TrailInk != null)
                {
                    foreach (var (at, background) in tile.TrailInk) src.SetPixelv(at, background);
                    cache[sector] = (false, state.Day, src.GetData(), null);
                }
                image.BlitRect(src, new Rect2I(Vector2I.Zero, rect.Size), offset);
                continue;
            }
            geometry.EnsureDetail(state, sector);
            missing.Add(new LocalTileSample(sector, offset, rect, stock, density));
        }

        // The cache and Godot Image stay on the scene thread. Sampling new
        // sector rows is pure/read-only after EnsureDetail, so spread that
        // work across workers while preserving each pixel's exact sample.
        Parallel.For(0, missing.Count * density,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, System.Environment.ProcessorCount) }, row =>
        {
            var tile = missing[row / density];
            int localY = row % density;
            for (int localX = 0; localX < density; localX++)
            {
                float px = (origin.X + tile.Offset.X / (float)density + (localX + .5f) / density) * WorldPixelsPerSectorX;
                float py = (origin.Y + tile.Offset.Y / (float)density + (localY + .5f) / density) * WorldPixelsPerSectorY;
                int index = localY * density + localX;
                tile.Pixels[index] = Sample(geometry, px, py, density, tile.Stock, out var bare);
                tile.Bare[index] = bare;
                tile.HasInk[index] = tile.Pixels[index] != bare;
            }
        });

        foreach (var tile in missing)
        {
            List<(Vector2I, Color)>? ink = null;
            for (int localY = 0; localY < density; localY++)
            for (int localX = 0; localX < density; localX++)
            {
                int index = localY * density + localX;
                var shade = tile.Pixels[index];
                image.SetPixel(tile.Offset.X + localX, tile.Offset.Y + localY, shade);
                if (tile.HasInk[index]) (ink ??= []).Add((new(localX, localY), tile.Bare[index]));
            }
            using var baseTile = image.GetRegion(tile.Rect);
            cache[tile.Sector] = (tile.Stock, state.Day, baseTile.GetData(), ink);
        }
        ChartGeometry.DrawTownPlans(image, state, origin, size, plans, density, false);
        return ImageTexture.CreateFromImage(image);
    }

    private sealed class LocalTileSample(Vector2I sector, Vector2I offset, Rect2I rect, bool stock, int density)
    {
        public Vector2I Sector { get; } = sector;
        public Vector2I Offset { get; } = offset;
        public Rect2I Rect { get; } = rect;
        public bool Stock { get; } = stock;
        public Color[] Pixels { get; } = new Color[density * density];
        public Color[] Bare { get; } = new Color[density * density];
        public bool[] HasInk { get; } = new bool[density * density];
    }

    internal static void LoadTown(OverworldState state, string id, SurfaceTownPlan live)
        => GeometryFor(state).TryGetTownOverlay(state, id, out _, live);

    private static Color Sample(ChartGeometry geometry, float worldX, float worldY, int pixelsPerSector, bool drawSeedRoads = true)
        => Sample(geometry, worldX, worldY, pixelsPerSector, drawSeedRoads, out _);

    private static Color Sample(ChartGeometry geometry, float worldX, float worldY, int pixelsPerSector, bool drawSeedRoads, out Color terrain)
    {
        int seed = geometry.Seed;
        Color biome = SampleBiome(geometry, worldX / WorldPixelsPerSectorX - .5f, worldY / WorldPixelsPerSectorY - .5f);
        Vector2 point = new(worldX, worldY);
        var (ocean, lake, river, roadDistance) = geometry.SampleWaterAndRoad(point);
        float broad = ValueNoise(worldX, worldY, 212f, seed, 0x1234);
        float fine = ValueNoise(worldX, worldY, 39f, seed, 0x9876);
        float grain = Hash01(Mathf.FloorToInt(worldX / 8), Mathf.FloorToInt(worldY / 8), seed, 0x7711) - .5f;
        float sweep = ValueNoise(worldX, worldY * 1.65f, 710f, seed, 0x1A70);
        float slope = sweep - ValueNoise(worldX - 48f, (worldY - 36f) * 1.65f, 710f, seed, 0x1A70);
        float forestWeight = SampleBiomeWeight(geometry, worldX / WorldPixelsPerSectorX - .5f,
            worldY / WorldPixelsPerSectorY - .5f, OverworldBiome.Forest);
        float highlandWeight = SampleBiomeWeight(geometry, worldX / WorldPixelsPerSectorX - .5f,
            worldY / WorldPixelsPerSectorY - .5f, OverworldBiome.Highland);
        if (geometry.Geography is { } geography)
        {
            float elevation = geography.Elevation(point);
            highlandWeight = Smooth(.58f, .77f, elevation);
            biome = biome.Lerp(Highland, highlandWeight * .78f);
            slope += (elevation - geography.Elevation(point - new Vector2(55, 42))) * .48f;
        }
        float relief = (broad - .5f) * .09f + slope * .6f + grain * .022f;
        Color land = biome.Lightened(Mathf.Max(0, relief)).Darkened(Mathf.Max(0, -relief));
        float meadowShade = Smooth(.35f, .73f, sweep + (broad - .5f) * .22f);
        float openLand = 1f - Math.Max(forestWeight, highlandWeight);
        land = land.Lerp(new Color("#658f58"), meadowShade * openLand * .47f);
        land = land.Lerp(new Color("#a9b96a"), (1f - meadowShade) * openLand * .38f);
        if (grain > .13f && fine > .47f)
            land = land.Lightened(.068f * openLand);
        land = Quantize(land, 8f / 255f);

        // Warping both axes breaks the stamp lattice into loose coppices and ridges.
        float warpX = (ValueNoise(worldX, worldY, 322f, seed, 0x7A17) - .5f) * 174f;
        float warpY = (ValueNoise(worldX, worldY, 297f, seed, 0x45FE) - .5f) * 154f;
        float grove = Smooth(.20f, .6f, broad * .4f + sweep * .6f);
        land = PaintForestCanopy(land, Math.Max(forestWeight * (.78f + .22f * grove), openLand * grove * .14f),
            worldX + warpX, worldY + warpY, seed);
        land = PaintMountain(land, highlandWeight, worldX + warpX, worldY + warpY, seed);

        // Marshland carries cool reed-dark pockets and fine water channels.
        float wet = SampleBiomeWeight(geometry, worldX / WorldPixelsPerSectorX - .5f,
            worldY / WorldPixelsPerSectorY - .5f, OverworldBiome.Marsh);
        if (wet > .08f)
        {
            float pool = Smooth(.70f, .82f, ValueNoise(worldX, worldY, 76f, seed, 0xB09));
            land = land.Lerp(new Color("#315b5c"), pool * wet * .43f);
        }

        // Use the same continuous cold field as the ground, including snow
        // on otherwise temperate mountain peaks. Keep the relief facets
        // readable in blue shadow. Water, streets and fog go on afterwards.
        if (geometry.Geography is { IsCoupled: true } climate)
        {
            float frost = Smooth(.20f,.92f,climate.ClimateSurfaceBlend(point).Y);
            if (frost > 0f)
            {
                float light = Smooth(.31f,.79f,land.Luminance);
                Color snow = new Color(.27f,.46f,.54f).Lerp(new Color(.96f,.98f,.96f),light);
                land = land.Lerp(snow,frost);
            }
        }

        // Draw narrow sand and shelf contours on either side of the real shoreline.
        float coastGrain = grain * .14f;
        float sand = Smooth(.04f, .42f, ocean + coastGrain);
        land = land.Lerp(new Color("#d7c491"), sand);
        Color water = OceanMid.Lerp(OceanDeep, Smooth(.70f, 1f, ocean) * .83f);
        water = water.Lerp(OceanLight, (1f - Smooth(.50f, .86f, ocean + coastGrain)) * .85f);
        float wave = ValueNoise(worldX, worldY, 82f, seed, 0xA7E2);
        water = water.Lerp(new Color("#2e7899"), Smooth(.66f, .91f, wave) * .16f);
        if (IsSeaDapple(worldX, worldY, seed))
            water = water.Lightened(.10f);
        Color result = land.Lerp(water, Smooth(.45f, .55f, ocean));

        if (lake > 0)
        {
            result = result.Lerp(new Color("#a7a268"), Smooth(.08f, .42f, lake) * .8f);
            Color fresh = new Color("#78a384").Lerp(new Color("#296d69"), Smooth(.42f, .85f, lake));
            if (IsSeaDapple(worldX, worldY, seed ^ 0x274B)) fresh = fresh.Lightened(.15f);
            result = result.Lerp(fresh, Smooth(.16f, .68f, lake));
        }

        if (river.Coverage > 0 && ocean < .55f)
        {
            Color channel = new Color("#9eac79").Lerp(new Color("#286e80"), Smooth(.13f, .72f, river.Coverage));
            result = result.Lerp(channel, Smooth(.06f, .62f, river.Coverage) * (1f - ocean));
        }

        terrain = result;
        // Paint the playable trails, including their exact shared seam entrances.
        float pixelWidth = WorldPixelsPerSectorX / (float)pixelsPerSector;
        float road = drawSeedRoads ? 1f - Smooth(13f, 19f + pixelWidth * .5f, roadDistance) : 0f;
        if (road > 0)
        {
            Color roadInk = river.Coverage > .28f ? new Color("#b68853") : new Color("#dcc48f");
            result = result.Lerp(roadInk, road * (1f - Math.Max(ocean, lake)));
        }
        return result;
    }

    private static Color PaintForestCanopy(Color land, float forest, float x, float y, int seed)
    {
        if (forest < .08f) return land;
        const float spacingX = 142f;
        const float spacingY = 126f;
        int gx = Mathf.FloorToInt(x / spacingX), gy = Mathf.FloorToInt(y / spacingY);
        float best = 99f;
        bool conifer = false;
        float lit = 0;
        for (int oy = -1; oy <= 1; oy++)
        for (int ox = -1; ox <= 1; ox++)
        {
            int cx = gx + ox, cy = gy + oy;
            if (Hash01(cx, cy, seed, 0x713E) < .17f) continue;
            float centerX = (cx + .5f + (Hash01(cx, cy, seed, 0x2441) - .5f) * .86f) * spacingX;
            float centerY = (cy + .5f + (Hash01(cx, cy, seed, 0xBEEF) - .5f) * .86f) * spacingY;
            float scale = .76f + Hash01(cx, cy, seed, 0xF047) * .58f;
            float dx = (x - centerX) / (51f * scale);
            float dy = (y - centerY) / (45f * scale);
            bool isConifer = Hash01(cx, cy, seed, 0xC01F) > .57f;
            float edge;
            if (isConifer)
            {
                float t = Mathf.Clamp((.96f - dy) / 1.62f, 0, 1);
                float halfWidth = .16f + t * .68f;
                edge = Mathf.Max(Mathf.Abs(dx) - halfWidth, Mathf.Max(.01f - t, t - .99f)) * 51f;
                if (edge < best) { best = edge; conifer = true; lit = Mathf.Clamp((dx * -.7f - dy * .25f + 1f) * .5f, 0, 1); }
            }
            else
            {
                float jitter = (ValueNoise(x + cx * 21, y + cy * 17, 37f, seed, 0xA33) - .5f) * .22f;
                edge = (Mathf.Sqrt(dx * dx + dy * dy) - 1f - jitter) * 50f;
                if (edge < best) { best = edge; conifer = false; lit = Mathf.Clamp(-dx * .55f - dy * .35f + .45f, 0, 1); }
            }
        }
        if (best > 5f) return land;
        Color shadow = conifer ? new Color("#315b3d") : new Color("#355f3c");
        Color crown = conifer ? new Color("#4b7946") : new Color("#527f45");
        Color highlight = conifer ? new Color("#83a85b") : new Color("#77a850");
        Color canopy = shadow.Lerp(crown, (1f - Smooth(-20f, -3f, best)) * .94f);
        canopy = canopy.Lerp(highlight, Smooth(.38f, .87f, lit) * .47f);
        return land.Lerp(canopy, Smooth(.08f, .98f, forest) * (best < -6f ? .98f : .86f));
    }

    private static Color PaintMountain(Color land, float highland, float x, float y, int seed)
    {
        if (highland < .09f) return land;
        const float spacingX = 205f, spacingY = 198f;
        int gx = Mathf.FloorToInt(x / spacingX), gy = Mathf.FloorToInt(y / spacingY);
        float best = 99f, facet = 0;
        for (int oy = -1; oy <= 1; oy++)
        for (int ox = -1; ox <= 1; ox++)
        {
            int cx = gx + ox, cy = gy + oy;
            if (Hash01(cx, cy, seed, 0xA017) < .24f) continue;
            float peakX = (cx + .5f + (Hash01(cx, cy, seed, 0xD411) - .5f) * .78f) * spacingX;
            float baseY = (cy + .76f + (Hash01(cx, cy, seed, 0x9B13) - .5f) * .72f) * spacingY;
            float width = 72f + Hash01(cx, cy, seed, 0xABCD) * 27f;
            float height = 88f + Hash01(cx, cy, seed, 0xEE01) * 33f;
            float rise = (baseY - y) / height;
            if (rise <= 0 || rise >= 1.04f) continue;
            float half = width * (1f - rise) + 5f;
            float side = (x - peakX) / half;
            float edge = Mathf.Abs(x - peakX) - half;
            if (edge >= best || Mathf.Abs(side) > 1) continue;
            best = edge;
            facet = side < -.13f ? 0 : 1;
        }
        if (best > 3f) return land;
        Color rock = facet < .5f ? new Color("#c6c0aa") : new Color("#6e6b61");
        Color highlight = new("#e0d8bc");
        float edgeMix = 1f - Smooth(-3f, 3f, best);
        rock = rock.Lerp(highlight, facet < .5f ? .34f : .02f);
        return land.Lerp(rock, edgeMix * highland * .92f);
    }

    private static bool IsSeaDapple(float x, float y, int seed)
    {
        // Broken horizontal strokes read as tiny hand placed wave pixels at atlas scale.
        int row = Mathf.FloorToInt(y / 34f);
        int column = Mathf.FloorToInt(x / 138f);
        if (Hash01(column, row, seed, 0x0CEA) < .52f) return false;
        float start = column * 138f + Hash01(column, row, seed, 0xDAD) * 48f;
        float length = 42f + Hash01(column, row, seed, 0xE11) * 80f;
        return x >= start && x <= start + length
            && Mathf.Abs(y - (row + .5f) * 34f) < 7.5f;
    }

    private static Color Quantize(Color color, float step) => new(
        Mathf.Round(color.R / step) * step, Mathf.Round(color.G / step) * step,
        Mathf.Round(color.B / step) * step, 1f);

    private static float SampleBiomeWeight(ChartGeometry geometry, float cellX, float cellY, OverworldBiome wanted)
    {
        int width = geometry.Width, height = geometry.Height;
        cellX = Mathf.Clamp(cellX, 0f, width - 1f);
        cellY = Mathf.Clamp(cellY, 0f, height - 1f);
        int x0 = Mathf.Clamp(Mathf.FloorToInt(cellX), 0, width - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(cellY), 0, height - 1);
        int x1 = Mathf.Min(x0 + 1, width - 1), y1 = Mathf.Min(y0 + 1, height - 1);
        float tx = Smooth(0, 1, Mathf.Clamp(cellX - Mathf.Floor(cellX), 0, 1));
        float ty = Smooth(0, 1, Mathf.Clamp(cellY - Mathf.Floor(cellY), 0, 1));
        float a = Mathf.Lerp(geometry.Biomes[x0, y0] == wanted ? 1 : 0,
            geometry.Biomes[x1, y0] == wanted ? 1 : 0, tx);
        float b = Mathf.Lerp(geometry.Biomes[x0, y1] == wanted ? 1 : 0,
            geometry.Biomes[x1, y1] == wanted ? 1 : 0, tx);
        return Mathf.Lerp(a, b, ty);
    }

    private static Color SampleBiome(ChartGeometry geometry, float cellX, float cellY)
    {
        int width = geometry.Width, height = geometry.Height;
        cellX = Mathf.Clamp(cellX, 0f, width - 1f);
        cellY = Mathf.Clamp(cellY, 0f, height - 1f);
        int x0 = Mathf.Clamp(Mathf.FloorToInt(cellX), 0, width - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(cellY), 0, height - 1);
        int x1 = Mathf.Min(x0 + 1, width - 1);
        int y1 = Mathf.Min(y0 + 1, height - 1);
        float tx = Smooth(0, 1, Mathf.Clamp(cellX - Mathf.Floor(cellX), 0, 1));
        float ty = Smooth(0, 1, Mathf.Clamp(cellY - Mathf.Floor(cellY), 0, 1));
        Color a = BiomeColor(geometry.Biomes[x0, y0]).Lerp(BiomeColor(geometry.Biomes[x1, y0]), tx);
        Color b = BiomeColor(geometry.Biomes[x0, y1]).Lerp(BiomeColor(geometry.Biomes[x1, y1]), tx);
        return a.Lerp(b, ty);
    }

    private static Color BiomeColor(OverworldBiome biome) => biome switch
    {
        OverworldBiome.Ocean => Meadow,
        OverworldBiome.Forest => Forest,
        OverworldBiome.Marsh => Marsh,
        OverworldBiome.Highland => Highland,
        OverworldBiome.Drylands => Drylands,
        OverworldBiome.Snowfield => Snowfield,
        _ => Meadow,
    };

    private sealed class ChartGeometry
    {
        internal readonly Dictionary<Vector2I, (bool Stock, int Day, byte[] Bytes, List<(Vector2I, Color)>? TrailInk)> LocalTiles = [];
        private const int TownOverlayCapacity = 12;
        private const float TownTile = 32f;
        private static readonly Vector2 TownScale = TownProjection.Ground(SurfaceTownPlan.Scale);
        private readonly Vector2[] _seaCenters;
        private readonly IReadOnlyList<OverworldRegionVisual.TrailSegment>[,] _trails;
        private readonly IReadOnlyList<OverworldRegionVisual.LakeBasin>?[,] _lakes;

        public int Seed { get; }
        public SurfaceGeography? Geography { get; }
        private readonly SurfaceRivers? _rivers;
        private sealed record OverlayEntry(TownOverlay Art, object? Snapshot, WeakReference<SurfaceTownPlan>? Live);
        private readonly Dictionary<string, OverlayEntry> _townOverlays = new(StringComparer.Ordinal);
        private readonly LinkedList<string> _townOverlayLru = new();
        private readonly Dictionary<string, LinkedListNode<string>> _townOverlayNodes = new(StringComparer.Ordinal);
        public OverworldBiome[,] Biomes { get; }
        public int Width { get; }
        public int Height { get; }

        public ChartGeometry(OverworldState state)
        {
            Seed = state.Seed;
            Width = state.GridSize.X; Height = state.GridSize.Y;
            Biomes = new OverworldBiome[Width, Height];
            _trails = new IReadOnlyList<OverworldRegionVisual.TrailSegment>[Width, Height];
            _lakes = new IReadOnlyList<OverworldRegionVisual.LakeBasin>?[Width, Height];
            Geography = state.Geography;
            _rivers = state.Rivers;
            _seaCenters = state.IsLargeWorld ? Array.Empty<Vector2>() : state.SeaRegions.Select(OverworldRegionVisual.SeaCenter).ToArray();
            if (state.IsLargeWorld)
            {
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    Biomes[x, y] = state.CellAt(new Vector2I(x, y))?.Biome ?? OverworldBiome.Meadow;
                return;
            }
            foreach (var cell in state.Cells)
            {
                var at = cell.Position;
                Biomes[at.X, at.Y] = cell.Biome;
                var kind = SurfaceRegionPlan.Kind(state, at);
                var trace = OverworldRegionVisual.PlanTrail(at, kind, Seed,
                    SurfaceRegionPlan.RoadExits(state, at), SurfaceRegionPlan.SeaEdges(state, at), state.Camp, Geography, _rivers).Segments;
                _trails[at.X, at.Y] = trace;
                if (kind == "marsh")
                    _lakes[at.X, at.Y] = OverworldRegionVisual.PlanLakeBasins(at, Seed, _seaCenters, trace, Geography, _rivers);
            }
        }

        public void EnsureDetail(OverworldState state, Vector2I at)
        {
            if (_trails[at.X, at.Y] is not null) return;
            var kind = SurfaceRegionPlan.Kind(state, at);
            var trace = OverworldRegionVisual.PlanTrail(at, kind, Seed,
                SurfaceRegionPlan.RoadExits(state, at), SurfaceRegionPlan.SeaEdges(state, at), state.Camp, Geography, _rivers).Segments;
            _trails[at.X, at.Y] = trace;
            if (kind == "marsh")
                _lakes[at.X, at.Y] = OverworldRegionVisual.PlanLakeBasins(at, Seed, _seaCenters, trace, Geography, _rivers);
        }

        public TownOverlay[] TownPlansNear(OverworldState state, Vector2 origin, Vector2 extent)
        {
            // Town markers anchor near their stored territory. Expand the viewport
            // enough to catch plans whose edge crosses into the visible sector range.
            Rect2 visible = new(origin - Vector2.One * 5, extent + Vector2.One * 10);
            var selected = state.Towns.Where(town => visible.HasPoint((Vector2)town.Position))
                .Select(town => town.Id).ToHashSet(StringComparer.Ordinal);
            var plans = new List<TownOverlay>(selected.Count);
            foreach (var id in selected.OrderBy(id => id, StringComparer.Ordinal))
            {
                // Leave room for bridges straddling the sector boundary.
                if (state.StoredTerritory(id) is not { } rect ||
                    !((Rect2)rect).Grow(.5f).Intersects(new Rect2(origin, extent))) continue;
                if (TryGetTownOverlay(state, id, out var overlay)) plans.Add(overlay);
            }
            return plans.ToArray();
        }

        public static void DrawTownPlans(Image image, OverworldState state, Vector2 origin, Vector2 extent, TownOverlay[] plans, int pixelsPerSector, bool exploredOnly)
        {
            var bounds = new Rect2I(Vector2I.Zero, image.GetSize());
            var scale = extent / (Vector2)bounds.Size;
            var highlight = new Color("#b68857");
            var fill = new Color("#936542");
            var shadow = new Color("#573d34");
            bool Visible(Vector2I pixel)
            {
                if (!exploredOnly) return true;
                var sector = new Vector2I(
                    Mathf.FloorToInt(origin.X + (pixel.X + .5f) * scale.X),
                    Mathf.FloorToInt(origin.Y + (pixel.Y + .5f) * scale.Y));
                return state.IsInBounds(sector) && state.IsVisited(sector);
            }
            foreach (var overlay in plans)
            {
                foreach (var building in overlay.Buildings)
                {
                    var occupied = new HashSet<Vector2I>();
                    foreach (var footprint in building)
                    {
                        var rect = ToImageRect(footprint, origin, pixelsPerSector);
                        rect = rect.Intersection(bounds);
                        for (int y = rect.Position.Y; y < rect.End.Y; y++)
                        for (int x = rect.Position.X; x < rect.End.X; x++) occupied.Add(new Vector2I(x, y));
                    }
                    // Paint the union of a building's cells, then outline only exposed
                    // edges so joined cells do not form a dark grid or fill courtyards.
                    foreach (var pixel in occupied)
                    {
                        if (!Visible(pixel)) continue;
                        bool near = !occupied.Contains(pixel + Vector2I.Down) || !occupied.Contains(pixel + Vector2I.Right);
                        bool far = !occupied.Contains(pixel + Vector2I.Up) || !occupied.Contains(pixel + Vector2I.Left);
                        image.SetPixelv(pixel, near ? shadow : far ? highlight : fill);
                    }
                }
                foreach (var road in overlay.Roads)
                {
                    for (int i = 1; i < road.Points.Length; i++)
                    {
                        Vector2 a = ToImagePoint(road.Points[i - 1], origin, pixelsPerSector);
                        Vector2 b = ToImagePoint(road.Points[i], origin, pixelsPerSector);
                        int width = Mathf.Clamp(Mathf.RoundToInt(road.Width * TownTile
                            * TownScale.X * pixelsPerSector / WorldPixelsPerSectorX), 1, 5);
                        DrawImageLine(image, a, b, new Color("#d0b47d"), width, Visible);
                    }
                }
                // The surface town collision uses each planned dock's deck. Paint
                // that same projected footprint so the atlas shows the playable pier.
                foreach (var dock in overlay.Docks)
                {
                    var deck = ToImageRect(dock.Deck, origin, pixelsPerSector);
                    var rect = deck.Intersection(bounds);
                    for (int y = rect.Position.Y; y < rect.End.Y; y++)
                    for (int x = rect.Position.X; x < rect.End.X; x++)
                    {
                        var pixel = new Vector2I(x, y);
                        if (!Visible(pixel)) continue;
                        bool edge = x == deck.Position.X || y == deck.Position.Y
                            || x == deck.End.X - 1 || y == deck.End.Y - 1;
                        bool plank = (dock.Horizontal ? x - deck.Position.X : y - deck.Position.Y) % 3 == 0;
                        image.SetPixelv(pixel, edge ? new Color("#493b32")
                            : plank ? new Color("#c29a62") : new Color("#98714b"));
                    }
                }
            }
        }

        internal bool TryGetTownOverlay(OverworldState state, string id, out TownOverlay overlay, SurfaceTownPlan? linked = null)
        {
            var token = state.StoredPlanToken(id);
            _townOverlays.TryGetValue(id, out var previous);
            if (previous != null && ReferenceEquals(token, previous.Snapshot)
                && (linked == null || (previous.Live != null && previous.Live.TryGetTarget(out var live)
                    && ReferenceEquals(linked, live))))
            {
                overlay = previous.Art;
                TouchTownOverlay(id);
                return true;
            }
            var source = linked == null ? null : new WeakReference<SurfaceTownPlan>(linked);
            var origin = linked?.Origin ?? default;
            var plan = linked?.Town;
            if (plan == null && !state.TryTownPlan(id, out origin, out plan))
            {
                overlay = null!;
                return false;
            }
            Vector2 Project(Vector2 point) => (Vector2)origin + point * TownTile * TownScale;
            if (linked == null && state.StoredTerritory(id) is { } territory)
            {
                linked = SurfaceTownPlan.RestoreAccess(state, territory, plan, SurfaceTownPlan.Gates(state, territory));
                plan = linked.Town;
            }
            var roads = (linked?.PublicStreets ?? plan.Streets).Roads.Where(road => road.Class != TownRoadClass.Boundary)
                .Select(road => new TownRoadOverlay(road.Width, road.Points.Select(Project).ToArray())).ToArray();
            if (linked?.Approaches is { } approaches)
                roads = roads.Concat(approaches.Select(path => new TownRoadOverlay(.72f,
                    path.Select(point => (Vector2)origin + point * TownScale).ToArray()))).ToArray();
            roads = roads.Concat(plan.Docks.Select(d => new TownRoadOverlay(1.65f,
                [(Vector2)origin + (Vector2)d.Approach * TownScale, (Vector2)origin + (Vector2)d.Start * TownScale]))).ToArray();
            var buildings = plan.Layout.Buildings.Select(building => building.FootprintCells.Distinct()
                .Select(cell => new Rect2(Project(cell), TownTile * TownScale)).ToArray())
                .Where(footprints => footprints.Length > 0).ToArray();
            var docks = plan.Docks.Select(dock =>
            {
                Rect2 deck = new(dock.Deck.Position, dock.Deck.Size);
                return new TownDockOverlay(new Rect2((Vector2)origin + deck.Position * TownScale, deck.Size * TownScale),
                    dock.Axis.Y == 0);
            }).ToArray();
            if (linked != null)
                docks = docks.Concat(linked.Bridges.Select(b => new TownDockOverlay(
                    new Rect2((Vector2)origin + b.Deck.Position, b.Deck.Size), b.Horizontal))).ToArray();
            overlay = new TownOverlay(roads, buildings,
                docks,
                new Rect2(origin, new Vector2(plan.Streets.Width * TownTile * TownScale.X,
                    plan.Streets.Height * TownTile * TownScale.Y)));
            _townOverlays[id] = new(overlay, token, source);
            if (previous != null)
            {
                // A loaded plan supersedes even a chart opened before arrival.
                // Reuse the LRU node and invalidate the HUD's raster once.
                TouchTownOverlay(id);
                if (source != null) state.RefreshTownChart();
                return true;
            }
            var node = _townOverlayLru.AddFirst(id);
            _townOverlayNodes[id] = node;
            while (_townOverlays.Count > TownOverlayCapacity)
            {
                string oldest = _townOverlayLru.Last!.Value;
                _townOverlayLru.RemoveLast();
                _townOverlayNodes.Remove(oldest);
                _townOverlays.Remove(oldest);
            }
            return true;
        }

        private void TouchTownOverlay(string id)
        {
            var node = _townOverlayNodes[id];
            _townOverlayLru.Remove(node);
            _townOverlayLru.AddFirst(node);
        }

        private static Rect2I ToImageRect(Rect2 worldRect, Vector2 origin, int density)
        {
            var sectorPixels = new Vector2(WorldPixelsPerSectorX, WorldPixelsPerSectorY);
            Vector2 position = (worldRect.Position - origin * sectorPixels) / sectorPixels * density;
            Vector2 size = worldRect.Size / sectorPixels * density;
            // Quantize shared edges identically so fine alleys stay open.
            var start = (Vector2I)position.Round();
            var end = (Vector2I)(position + size).Round();
            return new Rect2I(start, (end - start).Max(Vector2I.Zero));
        }

        private static Vector2 ToImagePoint(Vector2 world, Vector2 origin, int density) =>
            (world - origin * new Vector2(WorldPixelsPerSectorX, WorldPixelsPerSectorY))
            / new Vector2(WorldPixelsPerSectorX, WorldPixelsPerSectorY) * density;

        private static void DrawImageLine(Image image, Vector2 from, Vector2 to, Color color, int width, Func<Vector2I, bool> visible)
        {
            Vector2 delta = to - from;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y))));
            int radius = Math.Max(0, width / 2);
            for (int step = 0; step <= steps; step++)
            {
                Vector2I center = (Vector2I)from.Lerp(to, step / (float)steps).Round();
                for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    var point = center + new Vector2I(x, y);
                    if (new Rect2I(0, 0, image.GetWidth(), image.GetHeight()).HasPoint(point) && visible(point))
                        image.SetPixelv(point, color);
                }
            }
        }

        public sealed record TownRoadOverlay(float Width, Vector2[] Points);
        public sealed record TownDockOverlay(Rect2 Deck, bool Horizontal);
        public sealed record TownOverlay(TownRoadOverlay[] Roads, Rect2[][] Buildings,
            TownDockOverlay[] Docks, Rect2 Bounds);

        public (float Ocean, float Lake, SurfaceRiverSample River, float RoadDistance) SampleWaterAndRoad(Vector2 point)
        {
            Vector2 regionSize = OverworldRegionVisual.RegionPixelSize;
            Vector2I cell = (Vector2I)(point / regionSize).Floor();
            Vector2 local = point - (Vector2)cell * regionSize;
            float ocean = Geography?.OceanCoverage(point) ?? OverworldRegionVisual.OceanCoverage(point, Seed,
                OverworldRegionVisual.OceanDistance(point, _seaCenters));
            float lake = Geography is { IsCoupled: true } coupledGeography
                ? coupledGeography.LakeCoverage(point)
                : cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height
                    && _lakes[cell.X, cell.Y] is { } basins ? OverworldRegionVisual.LakeCoverage(local, basins) : 0f;
            float road = float.PositiveInfinity;
            if (cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height && _trails[cell.X, cell.Y] is { } trails)
                foreach (var segment in trails) road = Math.Min(road, OverworldRegionVisual.DistanceToTrail(local, segment));
            return (ocean, lake, _rivers?.Sample(point) ?? default, road);
        }
    }

    private static float ValueNoise(float x, float y, float scale, int seed, int salt)
    {
        float gx = x / scale, gy = y / scale;
        int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
        float tx = Smooth(0, 1, gx - ix), ty = Smooth(0, 1, gy - iy);
        float top = Mathf.Lerp(Hash01(ix, iy, seed, salt), Hash01(ix + 1, iy, seed, salt), tx);
        float bottom = Mathf.Lerp(Hash01(ix, iy + 1, seed, salt), Hash01(ix + 1, iy + 1, seed, salt), tx);
        return Mathf.Lerp(top, bottom, ty);
    }

    private static float Hash01(int x, int y, int seed, int salt)
    {
        uint h = unchecked((uint)(x * 0x1f123bb5) ^ (uint)(y * 0x5f356495) ^ (uint)seed ^ (uint)salt);
        h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
        return (h & 0x00ffffff) / 16777215f;
    }

    private static float Smooth(float from, float to, float value)
    {
        float t = Mathf.Clamp((value - from) / Mathf.Max(.0001f, to - from), 0, 1);
        return t * t * (3f - 2f * t);
    }
}
