using AbyssalLegacy.Application;
using Godot;
using System.Linq;

namespace AbyssalLegacy;

internal static class SurfaceRegionPlan
{
    public static string Kind(OverworldState world, Vector2I region)
    {
        var biome = world.CellAt(region)?.Biome;
        if (biome == OverworldBiome.Ocean) return "ocean";
        if (region == world.Camp) return "camp";
        if (world.Towns.FirstOrDefault(town => town.Position == region) is { } town)
            return town.IsRuined ? "ruin" : "town";
        // Site terrain stays stable when its inhabitants move or are defeated.
        if (world.BanditSiteAt(region) is not null) return "bandit";
        if (world.IsDragonLairAt(region)) return "dragon_lair";
        if (biome == OverworldBiome.Marsh) return "marsh";
        if (biome == OverworldBiome.Drylands) return "drylands";
        if (biome == OverworldBiome.Snowfield) return "snowfield";
        if (SeaEdges(world, region) != OverworldRegionExits.None) return "coast";
        return biome switch { OverworldBiome.Forest => "forest", OverworldBiome.Highland => "highland", _ => "plains" };
    }

    public static OverworldRegionExits SeaEdges(OverworldState world, Vector2I region)
    {
        OverworldRegionExits edges = OverworldRegionExits.None;
        if (world.CellAt(region + Vector2I.Up)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.North;
        if (world.CellAt(region + Vector2I.Right)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.East;
        if (world.CellAt(region + Vector2I.Down)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.South;
        if (world.CellAt(region + Vector2I.Left)?.Biome == OverworldBiome.Ocean) edges |= OverworldRegionExits.West;
        return edges;
    }
}
