using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public sealed partial class SurfaceGeography
{
    private static readonly Vector2 SectorPixels = new(SectorWidth, SectorHeight);
    private const float SeaLevel = CoupledClimate.SeaLevel;
    private readonly CoupledClimate? _climate;
    internal CoupledHydrology? CoupledWater { get; }
    private float[]? _lakeFootprint;
    private float[]? _starterRelief;
    public bool IsCoupled => _climate is not null;

    private (CoupledClimate Climate, CoupledHydrology Water) BuildCoupledTerrain()
    {
        var climate = new CoupledClimate(Seed, Width, Height);
        var protectedSectors = new bool[Width * Height];
        _starterRelief = new float[protectedSectors.Length];

        // Join the familiar starter coast to dry ground in this seed's nearest substantial landmass.
        // Away from this narrow transition the continental shape is entirely seed-driven.
        Vector2 foot = (Vector2)CampaignOffset + new Vector2(4.5f, 5.6f);
        Vector2 anchor = FindMainlandAnchor(climate.Elevation, foot);
        var (inlet, outlet) = FindOpenSeawardOutlet(climate.Elevation);
        Vector2 inletAxis = inlet.DirectionTo(outlet), inletNormal = inletAxis.Orthogonal();
        float inletLength = inlet.DistanceTo(outlet);
        Vector2 axis = foot.DirectionTo(anchor);
        Vector2 lateral = axis.Orthogonal();
        float length = foot.DistanceTo(anchor);
        float phase = Phase(Seed);
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            int index = y * Width + x;
            Vector2 sector = new(x + .5f, y + .5f);
            Vector2 local = sector - (Vector2)CampaignOffset;
            float blend = StarterBlend(local);
            if (blend < 1f)
            {
                float legacy = StarterHeight(local);
                _starterRelief[index] = (legacy - SeaLevel) * (1f - blend);
                climate.Elevation[index] = Mathf.Lerp(legacy, climate.Elevation[index], blend);
            }
            if (blend > 0f && inletLength > 1f)
            {
                float along = Mathf.Clamp((sector - inlet).Dot(inletAxis) / inletLength, 0f, 1f);
                var channel = inlet.Lerp(outlet, along) + inletNormal * Mathf.Sin(along * Mathf.Pi)
                    * (Mathf.Sin(along * 9f + phase) * Mathf.Min(inletLength * .17f, 7f));
                float bank = 2.8f + Mathf.Sin(along * 11f + phase) * .85f - sector.DistanceTo(channel);
                if (bank > -1.25f)
                {
                    float waterline = SeaLevel - Mathf.Clamp(bank * .07f, -.082f, .14f);
                    climate.Elevation[index] = Mathf.Lerp(climate.Elevation[index],
                        Math.Min(climate.Elevation[index], waterline), Mathf.SmoothStep(0, .23f, blend));
                }
            }
            float t = Mathf.Clamp((sector - foot).Dot(axis) / length, 0f, 1f);
            var shore = foot.Lerp(anchor, t) + lateral * Mathf.Sin(t * Mathf.Pi)
                * (Mathf.Sin(t * 8f + phase) * Mathf.Min(length * .14f, 6f));
            float edge = 2.5f + 2f * Mathf.Sin(t * Mathf.Pi) - sector.DistanceTo(shore);
            float support = Mathf.SmoothStep(0, .4f, blend + Mathf.SmoothStep(6.9f, 7.8f, local.Y) * .5f);
            if (support > 0 && edge > -1.5f)
            {
                float connection = SeaLevel + Mathf.Clamp(edge * .065f, -.11f, .19f);
                climate.Elevation[index] = Mathf.Lerp(climate.Elevation[index],
                    Math.Max(climate.Elevation[index], connection), support);
            }
            protectedSectors[index] = blend < .85f;
        }

        climate.RecomputeClimate();
        var water = new CoupledHydrology(Width, Height, climate.Elevation, climate.Rainfall, climate.Drainage, protectedSectors);
        Array.Copy(water.Elevation, climate.Elevation, water.Elevation.Length);
        climate.RecomputeClimate();
        _lakeFootprint = new float[water.LakeDepth.Length];
        for (int i = 0; i < _lakeFootprint.Length; i++)
            _lakeFootprint[i] = water.LakeDepth[i] > 0f ? 1f : 0f;
        return (climate, water);
    }

    private Vector2 FindMainlandAnchor(float[] elevation, Vector2 foot)
    {
        var search = new Queue<int>();
        var group = new List<int>();
        var marked = new bool[elevation.Length];
        Vector2 best = foot + new Vector2(0, 22);
        float bestCost = float.PositiveInfinity;
        for (int first = 0; first < elevation.Length; first++)
        {
            if (marked[first] || elevation[first] <= SeaLevel) continue;
            marked[first] = true;
            search.Enqueue(first);
            group.Clear();
            while (search.TryDequeue(out int index))
            {
                group.Add(index);
                foreach (int other in NearbyIndices(index))
                {
                    if (marked[other] || elevation[other] <= SeaLevel) continue;
                    marked[other] = true;
                    search.Enqueue(other);
                }
            }
            if (group.Count < 550) continue;
            foreach (int i in group)
            {
                if (elevation[i] < .555f) continue;
                Vector2 point = new(i % Width + .5f, i / Width + .5f);
                float distance = point.DistanceSquaredTo(foot);
                if (distance < 14 * 14 || point.Y < foot.Y + 9) continue;
                if (distance >= bestCost) continue;
                bestCost = distance;
                best = point;
            }
        }
        return best;
    }

    private (Vector2 Inlet, Vector2 Outlet) FindOpenSeawardOutlet(float[] elevation)
    {
        Vector2 center = (Vector2)CampaignOffset + new Vector2(4.5f, 3.5f);
        Vector2 outlet = center;
        float best = float.PositiveInfinity;
        var pending = new Queue<int>();
        var ocean = new bool[elevation.Length];
        for (int i = 0; i < elevation.Length; i++)
        {
            int x = i % Width, y = i / Width;
            if (elevation[i] >= SeaLevel || (x != 0 && y != 0 && x != Width - 1 && y != Height - 1)) continue;
            ocean[i] = true;
            pending.Enqueue(i);
        }
        while (pending.TryDequeue(out int i))
        {
            var point = new Vector2(i % Width + .5f, i / Width + .5f);
            float distance = point.DistanceSquaredTo(center);
            if (point.Y < center.Y + 3f && distance > 13 * 13 && elevation[i] < .44f && distance < best)
            {
                best = distance;
                outlet = point;
            }
            foreach (int next in NearbyIndices(i))
            {
                if (ocean[next] || elevation[next] >= SeaLevel) continue;
                ocean[next] = true;
                pending.Enqueue(next);
            }
        }
        return (center + center.DirectionTo(outlet) * 4.8f, outlet);
    }

    private float StarterBlend(Vector2 local) => StarterBlend(local, out _);

    private float StarterBlend(Vector2 local, out float radius)
    {
        Vector2 offset = (local - new Vector2(4.5f, 3.5f)) / new Vector2(7.5f, 6.4f);
        radius = offset.Length();
        if (radius <= .82f) return 0f;
        if (radius >= 2.08f) return 1f;
        float angle = offset.Angle(), phase = Phase(Seed);
        float transition = 1.76f + .21f * Mathf.Sin(angle * 3f + phase)
            + .10f * Mathf.Sin(angle * 7f - phase);
        return Mathf.SmoothStep(.82f, transition, radius);
    }

    private IEnumerable<int> NearbyIndices(int at)
    {
        int x = at % Width, y = at / Width;
        if (x > 0) yield return at - 1;
        if (x + 1 < Width) yield return at + 1;
        if (y > 0) yield return at - Width;
        if (y + 1 < Height) yield return at + Width;
    }

    private float StarterHeight(Vector2 local) =>
        SeaLevel + Mathf.Clamp(RegionalLandScore(local * SectorPixels, Seed) / 4700f, -.21f, .25f);

    private float CoupledOceanCoverage(Vector2 point)
    {
        Vector2 sector = point / SectorPixels;
        Vector2 local = sector - (Vector2)CampaignOffset;
        float blend = StarterBlend(local, out float radius);
        // The starter coast and continental shelf use different sea-level
        // fields. A branch at row 7 sliced bays in half. Blend signed
        // shoreline distances up to the drier of the two at the shared
        // edge, so this correction never floods an existing road or home.
        float edge = StarterCoastEdge(local, radius);
        if (edge <= -CoastBlendWidth) return OceanCoverage(point - (Vector2)CampaignOffset * SectorPixels, Seed);
        var at = FieldPosition(sector);
        return ContinentalOcean(point, local, blend, edge, at, SampleField(_climate!.Elevation, at));
    }

    private const float CoastBlendWidth = .45f;
    private static float StarterCoastEdge(Vector2 local, float radius) =>
        Math.Max((radius - .82f) * 6.4f, local.Y - 7f);

    private float ContinentalOcean(Vector2 point, Vector2 local, float blend, float edge, Vector2 at, float height)
    {
        if (blend < 1f)
            height += (StarterHeight(local) - SeaLevel) * (1f - blend) - SampleField(_starterRelief!, at);
        float land = (height - SeaLevel) / .028f;
        if (edge < CoastBlendWidth)
        {
            float original = RegionalLandScore(point - (Vector2)CampaignOffset * SectorPixels, Seed) / 180f;
            land = Mathf.Lerp(Math.Max(original, land), edge < 0 ? original : land,
                Mathf.SmoothStep(0, CoastBlendWidth, Math.Abs(edge)));
        }
        return Mathf.Clamp(.5f - land, 0f, 1f);
    }

    private float CoupledElevation(Vector2 point)
    {
        Vector2 sector = point / SectorPixels;
        Vector2 local = sector - (Vector2)CampaignOffset;
        float blend = StarterBlend(local);
        if (blend <= 0f) return Elevation(point - (Vector2)CampaignOffset * SectorPixels, Seed);
        float relief = SampleField(_climate!.Elevation, FieldPosition(sector));
        relief = Mathf.Clamp(.28f + (relief - SeaLevel) * 2.12f, 0f, 1f);
        if (blend >= 1f) return relief;
        return Mathf.Lerp(Elevation(point - (Vector2)CampaignOffset * SectorPixels, Seed), relief, blend);
    }

    public float LakeCoverage(Vector2 point)
    {
        if (_lakeFootprint is null) return 0f;
        var sector = point / SectorPixels;
        var at = FieldPosition(sector);
        float lake = SampleField(_lakeFootprint, at);
        if (lake < .12f) return 0f;
        // A freshwater bank stays above sea level even where the interpolation reaches a coast.
        float grade = SampleField(_climate!.Elevation, at);
        return Freshwater(lake, grade);
    }

    private static float Freshwater(float lake, float grade) =>
        Mathf.SmoothStep(.23f, .77f, lake) * Mathf.SmoothStep(SeaLevel + .012f, SeaLevel + .017f, grade);

    private Vector2 FieldPosition(Vector2 sector)
    {
        Vector2 at = sector - Vector2.One * .5f;
        // Bend within each coarse cell without displacing the samples used by climate and routing.
        float phase = Phase(Seed);
        float soften = Mathf.Sin(at.X * Mathf.Pi) * Mathf.Sin(at.Y * Mathf.Pi);
        return at + new Vector2(Mathf.Sin(sector.Y * 3.7f + phase), Mathf.Sin(sector.X * 4.1f - phase)) * (.18f * soften);
    }

    private float SampleField(float[] field, Vector2 at)
    {
        float x = Mathf.Clamp(at.X, 0, Width - 1), y = Mathf.Clamp(at.Y, 0, Height - 1);
        int ix = (int)x, iy = (int)y;
        int right = Math.Min(ix + 1, Width - 1), bottom = Math.Min(iy + 1, Height - 1);
        return Mathf.Lerp(Mathf.Lerp(field[iy * Width + ix], field[iy * Width + right], x - ix),
            Mathf.Lerp(field[bottom * Width + ix], field[bottom * Width + right], x - ix), y - iy);
    }

    private OverworldBiome CoupledBiome(int i)
    {
        float elevation = _climate!.Elevation[i];
        float warmth = _climate.Temperature[i];
        float rain = _climate.Rainfall[i];
        float drain = _climate.Drainage[i];
        if (warmth < .33f || (elevation >= .78f && warmth < .57f)) return OverworldBiome.Snowfield;
        if (elevation > .699f) return OverworldBiome.Highland;
        if (CoupledWater!.LakeDepth[i] > 0f || (rain > .32f && drain < .23f && elevation < .61f)) return OverworldBiome.Marsh;
        if (rain < .143f && warmth > .51f) return OverworldBiome.Drylands;
        return rain > .246f ? OverworldBiome.Forest : OverworldBiome.Meadow;
    }

    internal Vector2I CoupledLakeSector() => _lakeFootprint is null ? new(-1, -1)
        : StrongestLakeCenter();

    private Vector2I StrongestLakeCenter()
    {
        float deepest = 0;
        int best = -1;
        for (int i = 0; i < CoupledWater!.LakeDepth.Length; i++)
        {
            if (CoupledWater.LakeDepth[i] <= deepest) continue;
            var center = new Vector2(i % Width + .5f, i / Width + .5f) * SectorPixels;
            if (LakeCoverage(center) < .65f) continue;
            deepest = CoupledWater.LakeDepth[i];
            best = i;
        }
        return best < 0 ? new Vector2I(-1, -1) : new Vector2I(best % Width, best / Width);
    }

    internal Vector4? InspectClimate(Vector2I cell)
    {
        if (_climate is null || cell.X < 0 || cell.Y < 0 || cell.X >= Width || cell.Y >= Height) return null;
        int index = cell.Y * Width + cell.X;
        return new Vector4(_climate.Elevation[index], _climate.Temperature[index],
            _climate.Rainfall[index], _climate.Drainage[index]);
    }

    // The streamed field cache asks for these three values at the same raster
    // samples. Share the warped climate coordinate and elevation interpolation
    // while retaining the same formulas and sample order as the individual APIs.
    internal void SurfaceBlendSample(Vector2 worldPoint, out float ocean, out float lake, out Vector2 climate)
    {
        if (_climate is null)
        {
            ocean = OceanCoverage(worldPoint);
            lake = LakeCoverage(worldPoint);
            climate = Vector2.Zero;
            return;
        }

        var sector = worldPoint / SectorPixels;
        var local = sector - (Vector2)CampaignOffset;
        float blend = StarterBlend(local, out float radius);
        float edge = StarterCoastEdge(local, radius);
        if (edge <= -CoastBlendWidth)
        {
            // Inside the original starter coast, StarterBlend is already zero.
            ocean = OceanCoverage(worldPoint - (Vector2)CampaignOffset * SectorPixels, Seed);
            lake = LakeCoverage(worldPoint);
            climate = Vector2.Zero;
            return;
        }

        var at = FieldPosition(sector);
        float grade = SampleField(_climate.Elevation, at);
        ocean = ContinentalOcean(worldPoint, local, blend, edge, at, grade);
        float depth = _lakeFootprint is null ? 0f : SampleField(_lakeFootprint, at);
        lake = depth < .12f ? 0f : Freshwater(depth, grade);
        climate = blend <= 0f ? Vector2.Zero : ClimateWeights(at, blend, grade);
    }

    internal Vector2 ClimateSurfaceBlend(Vector2 worldPoint)
    {
        if (_climate is null) return Vector2.Zero;
        var sector = worldPoint / SectorPixels;
        float blend = StarterBlend(sector - (Vector2)CampaignOffset);
        if (blend <= 0f) return Vector2.Zero;
        var at = FieldPosition(sector);
        return ClimateWeights(at, blend, SampleField(_climate.Elevation, at));
    }

    private Vector2 ClimateWeights(Vector2 at, float blend, float elevation)
    {
        float warmth = SampleField(_climate!.Temperature, at);
        float rain = SampleField(_climate.Rainfall, at);
        float warmSnowline = Mathf.Lerp(.33f, .56f, Mathf.SmoothStep(.70f, .81f, elevation));
        float cold = 1f - Mathf.SmoothStep(warmSnowline - .06f, warmSnowline + .04f, warmth);
        float dry = (1f - Mathf.SmoothStep(.092f, .19f, rain)) * Mathf.SmoothStep(.48f, .60f, warmth);
        return new Vector2(dry, cold) * blend;
    }
}
