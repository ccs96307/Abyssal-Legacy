using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

/// <summary>
/// Seeded continuous terrain field shared by the chart, runtime surface and river planner.
/// Coordinates are world pixels: 960x640 per sector, with the origin at the northwest corner.
/// </summary>
public sealed partial class SurfaceGeography
{
    public const float SectorWidth = 960f;
    public const float SectorHeight = 640f;
    public const int WorldWidth = 9;
    public const int WorldHeight = 7;
    public const int LargeWorldWidth = 257;
    public const int LargeWorldHeight = 257;
    public int Seed { get; }
    public bool IsLarge { get; }
    public int Width => IsLarge ? LargeWorldWidth : WorldWidth;
    public int Height => IsLarge ? LargeWorldHeight : WorldHeight;
    /// <summary>Sector translation from legacy regional coordinates into this map.</summary>
    public Vector2I CampaignOffset => IsLarge ? new Vector2I(124, 125) : Vector2I.Zero;

    // Stable connections used by the ferry. The island is an intentionally separate landmass.
    public static Vector2I MainlandLanding => new(1, 5);
    public static Vector2I IslandLanding => new(0, 6);

    public SurfaceGeography(int seed, bool large = false, bool coupled = false)
    {
        Seed = seed;
        IsLarge = large || coupled;
        if (coupled) (_climate, CoupledWater) = BuildCoupledTerrain();
    }

    public float OceanCoverage(Vector2 worldPoint) => IsCoupled ? CoupledOceanCoverage(worldPoint)
        : IsLarge ? LargeOceanCoverage(worldPoint) : OceanCoverage(worldPoint, Seed);

    public float Elevation(Vector2 worldPoint) => IsCoupled ? CoupledElevation(worldPoint)
        : IsLarge ? LargeElevation(worldPoint) : Elevation(worldPoint, Seed);

    /// <summary>Creates chart cells for this geography mode, preserving the legacy 9×7 window.</summary>
    public IReadOnlyList<OverworldCell> GenerateCells()
    {
        if (!IsLarge) return Generate(Seed);
        var cells = new OverworldCell[Width * Height];
        var template = Generate(Seed);
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            var p = new Vector2I(x, y);
            Vector2 center = new((x + .5f) * SectorWidth, (y + .5f) * SectorHeight);
            bool land = OceanCoverage(center) < .5f;
            // These regional guarantees are the same ones used by the small starter map.
            Vector2I local = p - CampaignOffset;
            OverworldBiome biome;
            if (local.X >= 0 && local.X < WorldWidth && local.Y >= 0 && local.Y < WorldHeight)
            {
                var regional = template[local.Y * WorldWidth + local.X];
                land = regional.Passable;
                biome = regional.Biome;
            }
            else
            {
                biome = !land ? OverworldBiome.Ocean
                    : IsCoupled ? CoupledBiome(y * Width + x) : BiomeAt(center, Seed, this);
            }
            cells[y * Width + x] = new OverworldCell(p, biome, land);
        }
        return cells;
    }

    private float LargeOceanCoverage(Vector2 point)
    {
        // Coordinates for the old map are retained exactly inside its 9×7 region. Beyond it,
        // a bounded, low-frequency continental field supplies continuous land and sea.
        Vector2 size = new(SectorWidth, SectorHeight);
        Vector2 sector = point / size;
        Vector2 local = sector - (Vector2)CampaignOffset;
        Vector2 oldPoint = point - (Vector2)CampaignOffset * size;
        float blend = CampaignBlend(local);
        if (blend <= 0f && local.Y <= 7f) return OceanCoverage(oldPoint, Seed);
        float land = BroadLandScore(sector, Seed);
        if (blend < 1f)
            land = Mathf.Lerp(Mathf.Clamp(RegionalLandScore(oldPoint, Seed) / 760f, -7f, 7f), land, blend);
        float corridor = SouthCorridorSignedDistance(sector);
        float corridorBlend = Mathf.SmoothStep(7f, 7.25f, local.Y);
        land = Mathf.Lerp(land, Math.Max(land, corridor), corridorBlend);
        return Mathf.Clamp(.5f - land / .24f, 0f, 1f);
    }

    private static float BroadLandScore(Vector2 s, int seed)
    {
        // Warped continental shelves produce bays, peninsulas, and offshore islands.
        float phase = Phase(seed);
        float a = EllipseSignedDistance(s, new Vector2(124 + 5 * Mathf.Sin(phase), 124), new Vector2(38, 34));
        float b = EllipseSignedDistance(s, new Vector2(183 + 6 * Mathf.Sin(phase * 1.7f), 193), new Vector2(58, 48));
        float c = EllipseSignedDistance(s, new Vector2(189, 54 + 7 * Mathf.Cos(phase)), new Vector2(36, 26));
        float d = EllipseSignedDistance(s, new Vector2(65 + 4 * Mathf.Sin(phase * 2.3f), 194), new Vector2(40, 32));
        float land = Math.Max(Math.Max(a, b), Math.Max(c, d));
        float waviness = (SmoothNoise(s, 15f, seed, 811) - .5f) * 15f
            + (SmoothNoise(s, 5.2f, seed, 812) - .5f) * 5f
            + (SmoothNoise(s, .42f, seed, 813) - .5f) * .65f;
        // A tidal inlet connects the starter archipelago to the western ocean.
        float inletY = 129f + 3f * Mathf.Sin((s.X - 96f) * .13f);
        float inlet = EllipseSignedDistance(s, new Vector2(104, inletY), new Vector2(26, 4.4f));
        return Math.Min(land + waviness, -inlet + waviness * .17f);
    }

    // A broad, irregular isthmus continues the starter mainland south into the southern continent.
    private static float SouthCorridorSignedDistance(Vector2 p)
    {
        Vector2 start = new(128.5f, 129f), end = new(134f, 180f);
        Vector2 segment = end - start;
        float t = Mathf.Clamp((p - start).Dot(segment) / segment.LengthSquared(), 0f, 1f);
        var axis = start + segment * t;
        axis.X += Mathf.Sin((axis.Y - 132f) * .43f) * .64f;
        float distance = (p - axis).Length();
        float width = Mathf.Lerp(1.7f, 6.5f, Mathf.SmoothStep(132f, 145f, p.Y));
        return (width - distance) * 9f;
    }

    private float LargeElevation(Vector2 point)
    {
        Vector2 local = point / new Vector2(SectorWidth, SectorHeight) - (Vector2)CampaignOffset;
        float blend = CampaignBlend(local);
        if (blend <= 0f)
            return Elevation(point - (Vector2)CampaignOffset * new Vector2(SectorWidth, SectorHeight), Seed);
        float broad = SmoothNoise(point / new Vector2(SectorWidth, SectorHeight), 13f, Seed, 811);
        float detail = SmoothNoise(point / new Vector2(SectorWidth, SectorHeight), 4f, Seed, 812);
        float coast = 1f - OceanCoverage(point);
        Vector2 sector = point / new Vector2(SectorWidth, SectorHeight);
        float bend = 10f * Mathf.Sin(sector.Y * .089f + Phase(Seed)) + 6f * (broad - .5f);
        float ridge = Mathf.Abs(Mathf.Sin((sector.X + sector.Y * .45f + bend) * .078f));
        float peaks = (1f - Mathf.SmoothStep(.08f, .44f, ridge)) * (.48f + .5f * broad);
        float large = Mathf.Clamp(.12f + broad * .24f + detail * .18f + peaks * .66f * coast, 0f, 1f);
        if (blend >= 1f) return large;
        float legacy = Elevation(point - (Vector2)CampaignOffset * new Vector2(SectorWidth, SectorHeight), Seed);
        return Mathf.Lerp(legacy, large, blend);
    }

    private static float CampaignBlend(Vector2 local)
    {
        float radial = ((local - new Vector2(4.5f, 3.5f)) / new Vector2(7.5f, 6.4f)).Length();
        return Mathf.SmoothStep(.82f, 1.8f, radial);
    }

    public bool SupportsSite(Vector2I sector, Vector2 offset)
    {
        Vector2 center = ((Vector2)sector + offset) * new Vector2(SectorWidth, SectorHeight);
        return OceanCoverage(center) < .12f && LakeCoverage(center) < .12f;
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
            {
                var point = seam + direction * along * 46f + tangent * across * 28f;
                if (OceanCoverage(point) >= .44f || LakeCoverage(point) >= .42f) return false;
            }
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
    public static float OceanCoverage(Vector2 worldPoint, int seed) =>
        Mathf.Clamp(.5f - RegionalLandScore(worldPoint, seed) / 180f, 0f, 1f);

    private static float RegionalLandScore(Vector2 worldPoint, int seed)
    {
        float mainland = EllipseSignedDistance(worldPoint, new Vector2(4380, 2210), new Vector2(3820, 2580));
        // Deep, asymmetric inlets carve the northwest gulf and southeast bay into the crown.
        float gulf = EllipseSignedDistance(worldPoint, new Vector2(1210, 850), new Vector2(1020, 1110));
        float bay = EllipseSignedDistance(worldPoint, new Vector2(7460, 3570), new Vector2(990, 1060));
        float island = EllipseSignedDistance(worldPoint, new Vector2(480, 4160), new Vector2(470, 390));
        float landDistance = Math.Max(mainland, island);
        float coastNoise = CoastNoise(worldPoint, seed) * 82f;
        // An inlet only subtracts land where it overlaps the continental silhouette.
        // Smooth only the local intersection of shoreline constraints. A hard minimum
        // leaves a cusp where a peninsula meets an inlet; away from the crossing this
        // returns the exact legacy value and preserves the existing starter coastline.
        const float coastJunctionRadius = 200f;
        float carved = SmoothMinimumNearZero(landDistance, -gulf, coastJunctionRadius);
        carved = SmoothMinimumNearZero(carved, -bay, coastJunctionRadius);
        return carved + coastNoise;
    }

    private static float SmoothMinimumNearZero(float a, float b, float radius)
    {
        float lo = Math.Min(a, b);
        float overlap = radius - Math.Abs(a - b);
        if (overlap <= 0f || Math.Abs(lo) >= radius * 2f) return lo;
        // Taper smoothly outside the surf zone. A hard distance cutoff would
        // introduce another step along the sand or on the blended world chart.
        float fade = 1f - Mathf.SmoothStep(radius, radius * 2f, Math.Abs(lo));
        return lo - fade * overlap * overlap / (4f * radius);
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

    private static OverworldBiome BiomeAt(Vector2 point, int seed, SurfaceGeography geography)
    {
        float elevation = geography.Elevation(point);
        float moisture = Mathf.Clamp(.25f + SmoothNoise(point / new Vector2(SectorWidth, SectorHeight), 12f, seed, 37) * .48f
            + (1f - elevation) * .18f, 0f, 1f);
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
        .46f * Mathf.Sin(p.X / 610f + p.Y / 745f + Phase(seed))
        + .32f * Mathf.Sin(p.Y / 390f - p.X / 475f + Phase(seed + 17))
        + .17f * Mathf.Sin(p.X / 280f + p.Y / 335f + Phase(seed + 53))
        + .05f * Mathf.Sin(p.Y / 205f - p.X / 240f + Phase(seed + 101));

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
