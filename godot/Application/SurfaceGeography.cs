using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

/// <summary>
/// Seeded continuous terrain field shared by the chart, runtime surface and river planner.
/// Coordinates are world pixels: 960x640 per sector, with the origin at the northwest corner.
/// </summary>
public sealed class SurfaceGeography
{
    public const float SectorWidth = 960f;
    public const float SectorHeight = 640f;
    public const int WorldWidth = 9;
    public const int WorldHeight = 7;
    public int Seed { get; }

    // Stable connections used by the ferry. The island is an intentionally separate landmass.
    public static Vector2I MainlandLanding => new(1, 5);
    public static Vector2I IslandLanding => new(0, 6);

    public SurfaceGeography(int seed) => Seed = seed;
    public float OceanCoverage(Vector2 worldPoint) => OceanCoverage(worldPoint, Seed);
    public float Elevation(Vector2 worldPoint) => Elevation(worldPoint, Seed);

    public bool SupportsSite(Vector2I sector, Vector2 offset)
    {
        Vector2 center = ((Vector2)sector + offset) * new Vector2(SectorWidth, SectorHeight);
        return OceanCoverage(center) < .12f;
    }

    public float TrailCrossing(Vector2I owner, bool eastWest, float preferred)
    {
        Vector2 origin = (Vector2)owner * new Vector2(SectorWidth, SectorHeight);
        Vector2 direction = eastWest ? Vector2.Right : Vector2.Down;
        Vector2 tangent = eastWest ? Vector2.Down : Vector2.Right;
        bool Dry(float fraction)
        {
            Vector2 seam = origin + (eastWest ? new Vector2(SectorWidth, fraction * SectorHeight)
                : new Vector2(fraction * SectorWidth, SectorHeight));
            for (int along = -1; along <= 1; along++)
            for (int across = -1; across <= 1; across++)
                if (OceanCoverage(seam + direction * along * 46f + tangent * across * 28f) >= .44f) return false;
            return true;
        }
        if (Dry(preferred)) return preferred;
        for (int step = 1; step <= 17; step++)
        {
            float low = preferred - step * .025f;
            float high = preferred + step * .025f;
            if (low >= .09f && Dry(low)) return low;
            if (high <= .91f && Dry(high)) return high;
        }
        return float.NaN;
    }

    public static IReadOnlyList<OverworldCell> Generate(int seed)
    {
        var cells = new OverworldCell[WorldWidth * WorldHeight];
        for (int y = 0; y < WorldHeight; y++)
        for (int x = 0; x < WorldWidth; x++)
        {
            var position = new Vector2I(x, y);
            Vector2 center = new((x + .5f) * SectorWidth, (y + .5f) * SectorHeight);
            // Classify substantial coastal spill as land too. Runtime movement uses the
            // continuous field, but chart/connectivity systems still need those sectors open.
            bool land = OceanCoverage(center, seed) < .5f || LandCoverage(position, seed) >= .25f;

            // Guarantee useful continental breadth for settlement/resource placement while
            // keeping the island distinct from the mainland.
            if ((position == MainlandLanding || position == new Vector2I(4, 3) || position == new Vector2I(5, 3)
                || position == new Vector2I(6, 4) || position == new Vector2I(7, 4))) land = true;
            if (position == IslandLanding) land = true;

            OverworldBiome biome = land ? BiomeAt(center, seed) : OverworldBiome.Ocean;
            cells[y * WorldWidth + x] = new OverworldCell(position, biome, land);
        }

        // The island is deliberately only one sector, distinct from the mainland.
        return cells;
    }

    private static float LandCoverage(Vector2I sector, int seed)
    {
        const int samplesPerAxis = 8;
        int landSamples = 0;
        for (int y = 0; y < samplesPerAxis; y++)
        for (int x = 0; x < samplesPerAxis; x++)
        {
            var point = new Vector2(
                (sector.X + (x + .5f) / samplesPerAxis) * SectorWidth,
                (sector.Y + (y + .5f) / samplesPerAxis) * SectorHeight);
            if (OceanCoverage(point, seed) < .5f) landSamples++;
        }
        return landSamples / (float)(samplesPerAxis * samplesPerAxis);
    }

    /// <summary>Continuous ocean coverage. 0 is dry land and 1 is fully ocean.</summary>
    public static float OceanCoverage(Vector2 worldPoint, int seed)
    {
        float mainland = EllipseSignedDistance(worldPoint, new Vector2(4380, 2210), new Vector2(3820, 2580));
        // Deep, asymmetric inlets carve the northwest gulf and southeast bay into the crown.
        float gulf = EllipseSignedDistance(worldPoint, new Vector2(1210, 850), new Vector2(1020, 1110));
        float bay = EllipseSignedDistance(worldPoint, new Vector2(7460, 3570), new Vector2(990, 1060));
        float island = EllipseSignedDistance(worldPoint, new Vector2(480, 4160), new Vector2(470, 390));
        float landDistance = Math.Max(mainland, island);
        float coastNoise = CoastNoise(worldPoint, seed) * 112f;
        // An inlet only subtracts land where it overlaps the continental silhouette.
        float carved = Math.Min(landDistance, Math.Min(-gulf, -bay));
        float signedLand = carved + coastNoise;
        return Mathf.Clamp(.5f - signedLand / 180f, 0f, 1f);
    }

    /// <summary>Elevation in [0,1], with clustered ridges and lower coastal ground.</summary>
    public static float Elevation(Vector2 worldPoint, int seed)
    {
        float ridgeA = Mathf.Abs(Mathf.Sin((worldPoint.X + worldPoint.Y * .48f) / 1020f + Phase(seed)));
        float ridgeB = Mathf.Abs(Mathf.Sin((worldPoint.X * .57f - worldPoint.Y) / 1310f + Phase(seed + 71)));
        float ridgeMask = Mathf.Clamp((.72f - ridgeA) * 2.4f, 0f, 1f) * Mathf.Clamp((.68f - ridgeB) * 2.0f, 0f, 1f);
        float broad = SmoothNoise(worldPoint, 1550f, seed, 11);
        float detail = SmoothNoise(worldPoint, 520f, seed, 23);
        float coast = 1f - OceanCoverage(worldPoint, seed);
        return Mathf.Clamp(.13f + broad * .29f + detail * .12f + ridgeMask * .45f * coast, 0f, 1f);
    }

    public static float Moisture(Vector2 worldPoint, int seed) =>
        Mathf.Clamp(.25f + SmoothNoise(worldPoint, 1170f, seed, 37) * .48f
            + (1f - Elevation(worldPoint, seed)) * .18f, 0f, 1f);

    private static OverworldBiome BiomeAt(Vector2 point, int seed)
    {
        float elevation = Elevation(point, seed);
        float moisture = Moisture(point, seed);
        if (elevation > .69f) return OverworldBiome.Highland;
        if (moisture > .73f && elevation < .43f) return OverworldBiome.Marsh;
        if (moisture > .49f && elevation < .62f) return OverworldBiome.Forest;
        return OverworldBiome.Meadow;
    }

    private static float EllipseSignedDistance(Vector2 point, Vector2 center, Vector2 radii)
    {
        Vector2 p = (point - center) / radii;
        return (1f - p.Length()) * Math.Min(radii.X, radii.Y);
    }

    private static float CoastNoise(Vector2 p, int seed) =>
        .38f * Mathf.Sin(p.X / 355f + p.Y / 491f + Phase(seed))
        + .31f * Mathf.Sin(p.Y / 219f - p.X / 307f + Phase(seed + 17))
        + .21f * Mathf.Sin(p.X / 137f + p.Y / 183f + Phase(seed + 53))
        + .10f * Mathf.Sin(p.Y / 81f - p.X / 97f + Phase(seed + 101));

    private static float SmoothNoise(Vector2 p, float scale, int seed, int salt)
    {
        float x = p.X / scale, y = p.Y / scale;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float tx = Fade(x - ix), ty = Fade(y - iy);
        float a = Mathf.Lerp(Hash(ix, iy, seed, salt), Hash(ix + 1, iy, seed, salt), tx);
        float b = Mathf.Lerp(Hash(ix, iy + 1, seed, salt), Hash(ix + 1, iy + 1, seed, salt), tx);
        return Mathf.Lerp(a, b, ty);
    }

    private static float Hash(int x, int y, int seed, int salt)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041 + salt * 1013904223);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00ffffff) / 16777215f;
        }
    }

    private static float Fade(float t) => t * t * (3f - 2f * t);
    private static float Phase(int seed) => (seed & 0x7fff) * .0001917f;
}
