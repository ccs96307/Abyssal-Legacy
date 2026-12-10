using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

/// <summary>GPU independent art resources loaded on the main thread before worker baking.</summary>
internal sealed class SurfaceTownBakeResources
{
    private SurfaceTownBakeResources(IReadOnlyDictionary<string, Image> surface, TownBuildingMaterials buildings)
    {
        Surface = surface;
        Buildings = buildings;
    }

    internal IReadOnlyDictionary<string, Image> Surface { get; }
    internal TownBuildingMaterials Buildings { get; }

    /// <summary>Call on the Godot main thread before dispatching SurfaceTownBake.Bake.</summary>
    internal static SurfaceTownBakeResources Preload()
    {
        var surface = ProceduralTownPixelArt.StreetImages;

        var buildings = new TownBuildingMaterials();
        foreach (string file in ResourceLoader.ListDirectory("res://Assets/Art/ProceduralTown/Modular"))
            if (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || file.EndsWith("_emblem.svg", StringComparison.Ordinal))
                _ = buildings.Get(Path.GetFileNameWithoutExtension(file));
        // Legacy material fallbacks live beside the modular atlas. Resolve them
        // before a worker starts so TownBuildingMaterials.Get is cache-only there.
        foreach (string key in new[] { "wall_stone", "wall_plaster", "wall_timber", "roof_slate", "roof_terracotta",
            "roof_shingle", "door", "window", "flower_window", "roof_bay", "awning", "street_lamp",
            "roof_dormer", "chimney", "gable", "roof_turret" })
            _ = buildings.Get(key);
        return new SurfaceTownBakeResources(surface, buildings);
    }
}

internal sealed record SurfaceTownBakedElevation(ProceduralTownParcels.Building Building,
    TownElevation Placement, Image Art, bool Closed, TownWindowLight.Mask? Glazing, Rect2I DoorFrame, bool Paired);

/// <summary>CPU image output ready for main-thread ImageTexture creation.</summary>
internal sealed class SurfaceTownBakeResult : IDisposable
{
    internal SurfaceTownBakeResult(SurfaceTownPlan plan, Image ground, Vector2I groundOrigin,
        IReadOnlyList<SurfaceTownBakedElevation> elevations, IReadOnlyList<TownStreetProp> props,
        IReadOnlyList<TownPropBody> obstacles)
    {
        Plan = plan;
        Ground = ground;
        GroundOrigin = groundOrigin;
        Elevations = elevations;
        Props = props;
        Obstacles = obstacles;
    }

    internal SurfaceTownPlan Plan { get; }
    internal byte[]? EncodedPlan { get; init; }
    internal Image Ground { get; }
    internal Vector2I GroundOrigin { get; }
    internal IReadOnlyList<SurfaceTownBakedElevation> Elevations { get; }
    internal IReadOnlyList<TownStreetProp> Props { get; }
    internal IReadOnlyList<TownPropBody> Obstacles { get; }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(Ground)) Ground.Dispose();
        foreach (var elevation in Elevations)
            if (GodotObject.IsInstanceValid(elevation.Art)) elevation.Art.Dispose();
    }
}

/// <summary>Builds the campaign town plan and all its CPU pixel art away from the render thread.</summary>
internal static class SurfaceTownBake
{
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private const int ProjectedTileDepth = 22;

    internal static SurfaceTownBakeResult? Bake(OverworldState world, OverworldTown town, Rect2I area,
        ProceduralTownExperiment? storedTown, Vector2[] gates, int assault, SurfaceTownBakeResources resources,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(resources);
        var plan = SurfaceTownPlan.Make(world, town, area, storedTown, gates, cancellation);
        if (plan is null) return null;

        Vector2 Climate(Vector2 p) => world.Geography!.ClimateSurfaceBlend(
            (Vector2)plan.Origin + TownProjection.Ground(p) * SurfaceTownPlan.Scale);
        var townAftermath = new TownAftermath(plan.Town, assault, 0,
            (AttackSide)Mathf.PosMod(plan.Town.Layout.Seed, 4));
        var neighbors = new HashSet<int>();
        for (int x = 0; x < area.Size.X; x++)
            if (SurfaceRegionPlan.InTerritory(world, area.Position + new Vector2I(x, -1)))
                neighbors.UnionWith(Enumerable.Range(x * 26 - 1, 28));
        var placements = ProceduralTownArchitecture.Plan(plan.Town, neighbors, campaign: true);
        var width = plan.Town.Streets.Width * Tile;
        var height = plan.Town.Streets.Height * Tile;
        cancellation.ThrowIfCancellationRequested();
        var canvas = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var props = new List<TownStreetProp>();
        IReadOnlyList<TownPropBody> obstacles = [];
        var bakedElevations = new List<SurfaceTownBakedElevation>();
        try
        {
            obstacles = ProceduralTownStreets.Render(canvas, plan.Town with { Streets = plan.PublicStreets }, resources.Surface, props, placements,
                approaches: plan.Approaches, climateAt: Climate, occupiedNorth: neighbors,
                bridgeClearances: plan.Bridges.Select(b => new Rect2(b.Deck.Position / SurfaceTownPlan.Scale,
                    b.Deck.Size / SurfaceTownPlan.Scale).Grow(32)));

            cancellation.ThrowIfCancellationRequested();
            if (townAftermath.Active)
            {
                for (int i = 0; i < props.Count; i++)
                {
                    var p = props[i];
                    var foot = new Vector2I(p.Destination.GetCenter().X, p.Destination.End.Y - 1);
                    if (townAftermath.At(foot / Tile) >= 60)
                        props[i] = p with { AssetKey = "ruined_" + p.AssetKey };
                }
            }

            ProceduralTownArchitecture.PaintShadows(canvas, placements);
            for (int i = 0; i < props.Count; i++)
            {
                var sprite = props[i].Destination;
                int baseline = Mathf.RoundToInt(sprite.End.Y * TownProjection.DepthScale);
                sprite.Position = new Vector2I(sprite.Position.X, baseline - sprite.Size.Y);
                props[i] = props[i] with { Destination = sprite };
            }

            canvas.Resize(width, plan.Town.Streets.Height * ProjectedTileDepth, Image.Interpolation.Nearest);
            var groundOrigin = Vector2I.Zero;

            SurfaceLandingArt.Paint(canvas, plan, world, resources.Surface["civic_stone"]);
            foreach (var dock in plan.Town.Docks)
            {
                TownDockArt.Paint(canvas, dock, resources.Surface["civic_lamp"]);
            }
            if (townAftermath.Active) TownRuinGround.Paint(canvas, plan.Town, groundOrigin, townAftermath);

            foreach (var construction in placements)
            {
                cancellation.ThrowIfCancellationRequested();
                TownLoss? loss = townAftermath.Buildings.GetValueOrDefault(construction.Elevation.BuildingId);
                var breach = loss?.Condition is BuildingCondition.Damaged or BuildingCondition.Rebuilding
                    ? new TownRoofBreach(construction.Elevation.Destination.Size) : null;
                var cells = construction.Structure.Building.FootprintCells;
                var center = cells.Aggregate(Vector2.Zero, (total, cell) => total + (Vector2)cell) / cells.Count;
                float snow = Mathf.SmoothStep(.20f, .92f, Climate((center + Vector2.One * .5f) * Tile).Y);
                var windows = loss?.Closed == true ? null : new TownWindowLight();
                Rect2I doorFrame = default;
                bool paired = false;
                var art = ProceduralTownArchitecture.Assemble(construction, resources.Buildings,
                    roof: breach, snow: snow, windows: windows,
                    recordPortal: (bounds, pair) => (doorFrame, paired) = (bounds, pair));
                try
                {
                    if (loss is not null) TownRuinArt.Paint(art, construction, loss, breach);
                    var building = plan.Town.Layout.Buildings.First(item => item.Id == construction.Elevation.BuildingId);
                    bakedElevations.Add(new SurfaceTownBakedElevation(building, construction.Elevation, art,
                        loss?.Closed ?? false, windows?.Finish(art, loss?.Condition == BuildingCondition.Damaged ? loss.Damage : 0),
                        doorFrame, paired));
                }
                catch
                {
                    art.Dispose();
                    throw;
                }
            }

            return new SurfaceTownBakeResult(plan, canvas, groundOrigin, bakedElevations.ToArray(),
                props.ToArray(), obstacles.ToArray())
                { EncodedPlan = storedTown == null ? OverworldState.EncodeTown(plan.Town) : null };
        }
        catch
        {
            if (GodotObject.IsInstanceValid(canvas)) canvas.Dispose();
            foreach (var elevation in bakedElevations)
                if (GodotObject.IsInstanceValid(elevation.Art)) elevation.Art.Dispose();
            throw;
        }
    }

}
