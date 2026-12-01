using System;
using System.Collections.Generic;
using Godot;
using System.Linq;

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

    /// <summary>Builds a complete, deterministic chart texture. Each sector is pixelsPerSector square.</summary>
    public static ImageTexture CreateTerrainTexture(OverworldState state, int pixelsPerSector = 48)
    {
        ArgumentNullException.ThrowIfNull(state);
        pixelsPerSector = Mathf.Clamp(pixelsPerSector, 8, 256);
        int width = OverworldState.Width * pixelsPerSector;
        int height = OverworldState.Height * pixelsPerSector;
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var geometry = new ChartGeometry(state);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float worldX = (x + .5f) * WorldPixelsPerSectorX / pixelsPerSector;
            float worldY = (y + .5f) * WorldPixelsPerSectorY / pixelsPerSector;
            image.SetPixel(x, y, Sample(geometry, worldX, worldY, pixelsPerSector));
        }
        return ImageTexture.CreateFromImage(image);
    }

    private static Color Sample(ChartGeometry geometry, float worldX, float worldY, int pixelsPerSector)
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

        // Paint the playable trails, including their exact shared seam entrances.
        float pixelWidth = WorldPixelsPerSectorX / (float)pixelsPerSector;
        float road = 1f - Smooth(13f, 19f + pixelWidth * .5f, roadDistance);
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
        cellX = Mathf.Clamp(cellX, 0f, OverworldState.Width - 1f);
        cellY = Mathf.Clamp(cellY, 0f, OverworldState.Height - 1f);
        int x0 = Mathf.Clamp(Mathf.FloorToInt(cellX), 0, OverworldState.Width - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(cellY), 0, OverworldState.Height - 1);
        int x1 = Mathf.Min(x0 + 1, OverworldState.Width - 1), y1 = Mathf.Min(y0 + 1, OverworldState.Height - 1);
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
        cellX = Mathf.Clamp(cellX, 0f, OverworldState.Width - 1f);
        cellY = Mathf.Clamp(cellY, 0f, OverworldState.Height - 1f);
        int x0 = Mathf.Clamp(Mathf.FloorToInt(cellX), 0, OverworldState.Width - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(cellY), 0, OverworldState.Height - 1);
        int x1 = Mathf.Min(x0 + 1, OverworldState.Width - 1);
        int y1 = Mathf.Min(y0 + 1, OverworldState.Height - 1);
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
        _ => Meadow,
    };

    private sealed class ChartGeometry
    {
        private readonly Vector2[] _seaCenters;
        private readonly IReadOnlyList<OverworldRegionVisual.TrailSegment>[,] _trails =
            new IReadOnlyList<OverworldRegionVisual.TrailSegment>[OverworldState.Width, OverworldState.Height];
        private readonly IReadOnlyList<OverworldRegionVisual.LakeBasin>?[,] _lakes =
            new IReadOnlyList<OverworldRegionVisual.LakeBasin>?[OverworldState.Width, OverworldState.Height];

        public int Seed { get; }
        public SurfaceGeography? Geography { get; }
        private readonly SurfaceRivers? _rivers;
        public OverworldBiome[,] Biomes { get; } = new OverworldBiome[OverworldState.Width, OverworldState.Height];

        public ChartGeometry(OverworldState state)
        {
            Seed = state.Seed;
            Geography = state.Geography;
            _rivers = state.Rivers;
            _seaCenters = state.SeaRegions.Select(OverworldRegionVisual.SeaCenter).ToArray();
            foreach (var cell in state.Cells)
            {
                var at = cell.Position;
                Biomes[at.X, at.Y] = cell.Biome;
                var kind = SurfaceRegionPlan.Kind(state, at);
                var trace = OverworldRegionVisual.PlanTrail(at, kind, Seed,
                    (OverworldRegionExits)state.RoadExitsAt(at), SurfaceRegionPlan.SeaEdges(state, at), state.Camp, Geography, _rivers).Segments;
                _trails[at.X, at.Y] = trace;
                if (kind == "marsh")
                    _lakes[at.X, at.Y] = OverworldRegionVisual.PlanLakeBasins(at, Seed, _seaCenters, trace, Geography, _rivers);
            }
        }

        public (float Ocean, float Lake, SurfaceRiverSample River, float RoadDistance) SampleWaterAndRoad(Vector2 point)
        {
            Vector2 regionSize = OverworldRegionVisual.RegionPixelSize;
            Vector2I cell = (Vector2I)(point / regionSize).Floor();
            Vector2 local = point - (Vector2)cell * regionSize;
            float ocean = Geography?.OceanCoverage(point) ?? OverworldRegionVisual.OceanCoverage(point, Seed,
                OverworldRegionVisual.OceanDistance(point, _seaCenters));
            float lake = _lakes[cell.X, cell.Y] is { } basins ? OverworldRegionVisual.LakeCoverage(local, basins) : 0f;
            float road = float.PositiveInfinity;
            foreach (var segment in _trails[cell.X, cell.Y])
                road = Math.Min(road, OverworldRegionVisual.DistanceToTrail(local, segment));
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
