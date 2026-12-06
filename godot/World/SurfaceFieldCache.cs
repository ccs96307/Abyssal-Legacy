using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AbyssalLegacy;

/// <summary>Only immutable water and climate samples travel to a worker.
/// Buildings, terrain edits, physics and fog of war stay on the scene thread.</summary>
public sealed class SurfaceFieldCache(SurfaceGeography geography, SurfaceRivers? rivers)
{
    internal readonly record struct GroundKey(string Kind, int Seed, OverworldRegionExits Roads,
        OverworldRegionExits Shore, Vector2I? Camp, int BanditTier, string? Village,
        SettlementDistrict District, OverworldRegionExits Lanes, bool Planned, Vector2? WatchFocus = null);
    internal sealed record GroundLayer(GroundKey Inputs, Texture2D Terrain, ShaderMaterial Material, byte[] Trail, byte[]? Paving);
    internal readonly record struct CollisionSample(float Sea, float Lake, float River);
    internal sealed record Samples(Vector2[] Coverage, byte[] Water, byte[] Climate, CollisionSample[] Collision)
    {
        internal bool HasStandingWater;
        // Main thread only. Reuse immutable textures on a return trip, never live nodes.
        internal GroundLayer? Layer;
    }
    private readonly Dictionary<Vector2I, Lazy<Samples>> _cells = new();
    private volatile int _generation;

    internal bool Matches(SurfaceGeography map, SurfaceRivers? water) =>
        geography == map && rivers == water;

    internal void Stop() => _generation++;

    internal void Center(Vector2I center, Vector2I size)
    {
        Stop();
        var window = new Rect2I(center - Vector2I.One * 2, Vector2I.One * 5)
            .Intersection(new Rect2I(Vector2I.Zero, size));
        foreach (var old in _cells.Keys.Where(p => !window.HasPoint(p)).ToArray()) _cells.Remove(old);
        for (int y = window.Position.Y; y < window.End.Y; y++)
        for (int x = window.Position.X; x < window.End.X; x++)
        {
            var region = new Vector2I(x, y);
            if (!_cells.ContainsKey(region)) _cells.Add(region, new(() => Compute(region)));
        }

        // Share in-flight samples on reversals. Obsolete jobs exit at the next sector.
        // Snapshot first so a worker never reads the streaming dictionary.
        var pending = _cells.Where(kv => !kv.Value.IsValueCreated)
            .OrderBy(kv => (kv.Key - center).LengthSquared()).Select(kv => kv.Value).ToArray();
        int ticket = _generation;
        if (pending.Length == 0) return;
        // Two bounded lanes on larger machines let the adjoining corner
        // finish alongside the edge sector. No additional live chunks.
        int workers = Math.Min(pending.Length, System.Environment.ProcessorCount >= 6 ? 2 : 1);
        for (int worker = 0; worker < workers; worker++)
        {
            int start = worker;
            _ = Task.Run(() =>
            {
                for (int i = start; i < pending.Length && ticket == _generation; i += workers)
                    _ = pending[i].Value;
            });
        }
    }

    internal bool Ready(Vector2I region) => _cells[region].IsValueCreated;

    internal Samples Get(Vector2I region) => _cells[region].Value;

    private Samples Compute(Vector2I region)
    {
        const int step = OverworldRegionVisual.MaskStep;
        var size = OverworldRegionVisual.RegionPixelSize;
        int width = (int)size.X / step, height = (int)size.Y / step;
        var origin = (Vector2)region * size;
        var result = new Samples(new Vector2[width * height],
            new byte[(width + 2) * (height + 2) * 4], new byte[width * height * 2],
            new CollisionSample[OverworldRegionVisual.RegionSizeCells.X * OverworldRegionVisual.RegionSizeCells.Y]);
        for (int y = -1; y <= height; y++)
        for (int x = -1; x <= width; x++)
        {
            var point = origin + new Vector2(x + .5f, y + .5f) * step;
            float sea = geography.OceanCoverage(point), lake = geography.LakeCoverage(point);
            WriteWater(result.Water, ((y + 1) * (width + 2) + x + 1) * 4, rivers, point, sea, lake);
            if (x < 0 || y < 0 || x == width || y == height) continue;
            int i = y * width + x;
            result.HasStandingWater |= sea != 0 || lake != 0;
            result.Coverage[i] = new Vector2(sea, lake);
            var climate = geography.ClimateSurfaceBlend(point);
            result.Climate[2*i] = (byte)(climate.X * 255);
            result.Climate[2*i+1] = (byte)(climate.Y * 255);
        }
        // Cache the exact tile-center samples used by collision reconstruction.
        for (int y = 0; y < OverworldRegionVisual.RegionSizeCells.Y; y++)
        for (int x = 0; x < OverworldRegionVisual.RegionSizeCells.X; x++)
        {
            var point = origin + (new Vector2(x, y) + Vector2.One * .5f) * OverworldRegionVisual.TileSize;
            result.Collision[y * OverworldRegionVisual.RegionSizeCells.X + x] = new CollisionSample(
                geography.OceanCoverage(point), geography.LakeCoverage(point), rivers?.Sample(point).Coverage ?? 0f);
        }
        return result;
    }

    internal static void WriteWater(byte[] mask, int offset, SurfaceRivers? rivers, Vector2 p, float sea, float lake)
    {
        var (bank, flow) = rivers?.RenderSample(p) ?? (-32f, Vector2.Zero);
        mask[offset] = (byte)Mathf.Clamp(Mathf.RoundToInt((bank + 32f) * 2.5f), 0, 255);
        mask[offset + 1] = (byte)(128 + Mathf.RoundToInt((sea >= lake ? sea : -lake) * 127f));
        mask[offset + 2] = (byte)(128 + Mathf.RoundToInt(flow.X * 127f));
        mask[offset + 3] = (byte)(128 + Mathf.RoundToInt(flow.Y * 127f));
    }
}
