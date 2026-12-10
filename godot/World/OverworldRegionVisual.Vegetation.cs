using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private const string NativeTreeArt = "SunlitCamp/Native27/Variants/";
    private static ShaderMaterial? _canopyMaterial;
    private static Texture2D? _canopyShadowTexture;

    /// <summary>
    /// Places biome-specific canopies from a world-space field. The field uses
    /// global cell coordinates, so a cluster pattern continues through chunk seams.
    /// </summary>
    private void PlantCanopies(int seed)
    {
        float density = _kind switch
        {
            "forest" => .074f,
            "marsh" => .029f,
            "ruin" or "highland" => .042f,
            "plains" => .027f,
            "coast" or "snowfield" => .021f,
            _ => 0f,
        };
        if (density <= 0f)
        {
            PlantWildernessGrass(seed, new HashSet<Vector2I>());
            return;
        }

        var candidates = new List<(Vector2I Cell, float Priority, uint Variant)>();
        for (int y = 0; y < RegionSizeCells.Y; y++)
        for (int x = 0; x < RegionSizeCells.X; x++)
        {
            int worldX = _coordinate.X * RegionSizeCells.X + x;
            int worldY = _coordinate.Y * RegionSizeCells.Y + y;
            uint hash = VegetationHash(worldX, worldY, seed, 0x74A3u);
            float chance = density * (.25f + ClusterNoise(worldX, worldY, seed) * 1.5f)
                * BoundaryFade(x, y);
            float roll = UnitFloat(hash);
            if (roll >= chance) continue;
            candidates.Add((new Vector2I(x, y), roll, hash));
        }

        // Deterministic priority avoids a top-left bias when nearby footprints overlap.
        candidates.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        var occupied = new HashSet<Vector2I>();
        foreach (var candidate in candidates)
        {
            bool small = (candidate.Variant & 7u) == 0u;
            Vector2I footprint = small ? new Vector2I(2, 2) : new Vector2I(3, 3);
            if (!CanPlantCanopy(candidate.Cell, footprint, occupied)) continue;

            Vector2I trunk = candidate.Cell + new Vector2I(footprint.X / 2, footprint.Y - 1);
            Vector2 foot = ((Vector2)trunk + Vector2.One * .5f) * TileSize;
            if (Watch != null && Mathf.Abs(Watch.Position.X - foot.X) < 125
                && Mathf.Abs(Watch.Position.Y - foot.Y) < 160) continue;
            if (SeaCoverage((Vector2)_coordinate * RegionPixelSize + foot) > .16f) continue;
            string file = TreeVariant(candidate.Variant, small);
            PlaceTexture(NativeTreeArt + file, candidate.Cell, footprint, blocks: false);
            var sprite = _depthSprites[^1];
            sprite.Material = CanopyMaterial;
            float scale = .92f + UnitFloat(VegetationHash(
                _coordinate.X * RegionSizeCells.X + candidate.Cell.X,
                _coordinate.Y * RegionSizeCells.Y + candidate.Cell.Y,
                seed, 0x19D5u)) * .16f;
            sprite.Scale = Vector2.One * scale * SunlitCamp.PixelScale;
            sprite.FlipH = (candidate.Variant & 0x100u) != 0u;
            sprite.Position = foot;
            float cold = ClimateAtFoot(sprite.Position).Y;
            int fir = NorthernFir.Choose(candidate.Variant, cold);
            if (fir >= 0)
            {
                float originalHeight = sprite.Texture.GetHeight();
                sprite.Texture = NorthernFir.Texture(fir);
                sprite.Offset = new Vector2(0,-sprite.Texture.GetHeight()/2f);
                float fit = originalHeight / sprite.Texture.GetHeight();
                sprite.Scale *= fit;
                scale *= fit * .81f;
            }
            if (cold > .20f)
                sprite.SetInstanceShaderParameter("snow", (fir >= 0 ? .88f : 1f) * Mathf.SmoothStep(.20f, .92f, cold));
            AddCanopyShadow(sprite, scale);
            ReserveProp(sprite, new Rect2I(trunk, Vector2I.One), fir >= 0 ? .12f : .16f, 12f);
            for (int y = 0; y < footprint.Y; y++)
            for (int x = 0; x < footprint.X; x++)
                occupied.Add(candidate.Cell + new Vector2I(x, y));
        }
        PlantWildernessGrass(seed, occupied);
    }

    private Vector2 ClimateAtFoot(Vector2 local) =>
        _geography?.ClimateSurfaceBlend((Vector2)_coordinate * RegionPixelSize + local)
        ?? (_kind == "snowfield" ? Vector2.Down : Vector2.Zero);

    private bool SupportsMeadowPlants(Vector2I cell)
    {
        Vector2 foot = ((Vector2)cell + Vector2.One * .5f) * TileSize;
        var climate = ClimateAtFoot(foot);
        return climate.Y < .30f && climate.X < .66f
            && SeaCoverage((Vector2)_coordinate * RegionPixelSize + foot) < .13f;
    }

    private void PlantWildernessGrass(int seed, HashSet<Vector2I> canopyFootprint)
    {
        int desired = _kind switch
        {
            "forest" => 13,
            "marsh" => 7,
            "plains" => 12,
            "highland" => 9,
            "coast" => 6,
            "megabeast" => 6,
            _ => 0,
        };
        if (desired == 0) return;

        var rng = NewRandom(unchecked(seed ^ 0xC477A));
        var placed = new List<Vector2I>(desired);
        int attempts = desired * 12;
        while (placed.Count < desired && attempts-- > 0)
        {
            var cell = new Vector2I(rng.RandiRange(1, RegionSizeCells.X - 2),
                rng.RandiRange(1, RegionSizeCells.Y - 2));
            if (!InBounds(cell) || !_walkable[cell.X, cell.Y] || IsConnector(cell.X, cell.Y)
                || canopyFootprint.Contains(cell)
                || _ground[cell.X, cell.Y] is not (Ground.Meadow or Ground.Damp)) continue;
            bool crowded = false;
            foreach (var other in placed)
                if (other.DistanceSquaredTo(cell) < 5) { crowded = true; break; }
            if (crowded || !SupportsMeadowPlants(cell)) continue;

            var tuft = new BladeCuttableGrass
            {
                Name = $"CuttableGrass_{cell.X}_{cell.Y}",
                Position = new Vector2((cell.X + .5f) * TileSize, (cell.Y + 1f) * TileSize),
            };
            AddStreamedDepthNode(tuft);
            placed.Add(cell);
        }
    }

    private bool CanPlantCanopy(Vector2I anchor, Vector2I footprint, HashSet<Vector2I> occupied)
    {
        for (int y = anchor.Y; y < anchor.Y + footprint.Y; y++)
        for (int x = anchor.X; x < anchor.X + footprint.X; x++)
        {
            var cell = new Vector2I(x, y);
            if (!InBounds(cell) || !_walkable[x, y] || IsConnector(x, y) || occupied.Contains(cell)) return false;
            if (_ground[x, y] is not (Ground.Meadow or Ground.Damp)) return false;
        }
        return true;
    }

    private float BoundaryFade(int x, int y)
    {
        int edgeDistance = Math.Min(Math.Min(x, RegionSizeCells.X - 1 - x),
            Math.Min(y, RegionSizeCells.Y - 1 - y));
        float t = Mathf.Clamp(edgeDistance / 5f, 0f, 1f);
        t = t * t * (3f - 2f * t);
        // Keep a light presence at the seam while softening density there.
        return .42f + .58f * t;
    }

    private static float ClusterNoise(int worldX, int worldY, int seed)
    {
        const int spacing = 8;
        int gx = FloorDiv(worldX, spacing);
        int gy = FloorDiv(worldY, spacing);
        float tx = (worldX - gx * spacing) / (float)spacing;
        float ty = (worldY - gy * spacing) / (float)spacing;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float top = Mathf.Lerp(UnitFloat(VegetationHash(gx, gy, seed, 0xB31u)),
            UnitFloat(VegetationHash(gx + 1, gy, seed, 0xB31u)), tx);
        float bottom = Mathf.Lerp(UnitFloat(VegetationHash(gx, gy + 1, seed, 0xB31u)),
            UnitFloat(VegetationHash(gx + 1, gy + 1, seed, 0xB31u)), tx);
        return Mathf.Lerp(top, bottom, ty);
    }

    private static int FloorDiv(int value, int divisor) =>
        value >= 0 ? value / divisor : (value - divisor + 1) / divisor;

    private static uint VegetationHash(int x, int y, int seed, uint salt)
    {
        unchecked
        {
            uint hash = 2166136261u ^ salt;
            hash = (hash ^ (uint)x) * 16777619u;
            hash = (hash ^ (uint)y) * 16777619u;
            hash = (hash ^ (uint)seed) * 16777619u;
            hash ^= hash >> 16;
            hash *= 0x7FEB352Du;
            hash ^= hash >> 15;
            hash *= 0x846CA68Bu;
            return hash ^ (hash >> 16);
        }
    }

    private static float UnitFloat(uint value) => (value >> 8) / 16777216f;

    private static string TreeVariant(uint hash, bool small)
    {
        if (small) return (hash & 0x20u) == 0u ? "Tree_71.png" : "Tree_82.png";
        return ((hash >> 5) % 3u) switch
        {
            0u => "Tree_116.png",
            1u => "Tree_118.png",
            _ => "Tree_132.png",
        };
    }

    private static ShaderMaterial CanopyMaterial => _canopyMaterial ??= new ShaderMaterial
    {
        Shader = GD.Load<Shader>("res://World/OverworldCanopy.gdshader"),
    };

    public static void UpdateCanopyView(Vector2 playerPosition) =>
        _canopyMaterial?.SetShaderParameter("player_position", playerPosition);

    private void AddCanopyShadow(Sprite2D tree, float scale)
    {
        var texture = CanopyShadowTexture;
        float width = tree.Texture!.GetWidth() * scale * SunlitCamp.PixelScale;
        float height = tree.Texture.GetHeight() * scale * SunlitCamp.PixelScale;
        var shadow = new Sprite2D
        {
            Name = "CanopyGroundShadow",
            Texture = texture,
            Position = tree.Position + new Vector2(width * .12f, -height * .04f),
            Scale = new Vector2(width * .72f / texture.GetWidth(), height * .22f / texture.GetHeight()),
            ZIndex = -1,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
        DepthLayer.AddChild(shadow);
        _depthSprites.Add(shadow);
    }

    private static Texture2D CanopyShadowTexture => _canopyShadowTexture ??= new GradientTexture2D
    {
        Width = 96,
        Height = 96,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(.5f, .5f),
        FillTo = new Vector2(1f, .5f),
        Gradient = new Gradient
        {
            Offsets = [0f, .6f, 1f],
            Colors = [new Color(.12f, .16f, .14f, .30f), new Color(.12f, .18f, .15f, .20f), new Color(.12f, .18f, .15f, 0f)],
        },
    };
}
