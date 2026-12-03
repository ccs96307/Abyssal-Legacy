using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

internal sealed record TownWalkElevation(TownElevation Placement, Texture2D Texture, Lazy<Texture2D> Massing);
internal sealed record TownWalkArt(Texture2D Ground, Vector2I GroundOrigin, IReadOnlyList<TownWalkElevation> Elevations,
    IReadOnlyList<TownStreetProp> StreetProps, IReadOnlySet<Vector2I> Obstacles);

internal static class ProceduralTownPixelArt
{
    private const int ProjectedTileDepth = (int)(Tile * TownProjection.DepthScale);
    private const string Folder = "res://Assets/Art/ProceduralTown/";
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private static readonly string[] MaterialNames =
    [
        "ground_grass", "ground_woodland", "water", "road_ashlar", "road_cobble", "road_gravel", "plaza_stone",
        "tree", "tree_small", "fountain", "planter", "market_stall", "barrels", "street_lamp", "flower_bed",
        "city_fountain", "city_planter", "city_statue", "city_market", "city_paving", "city_border", "city_cobble",
    ];
    private static readonly string[] StreetcraftNames =
    [
        "market_basin", "square_lime", "square_plum", "oak_bench", "guild_lamp", "herbal_stall", "bakery_stall",
        "rose_bed", "shrine_statue", "square_ashlar", "street_setts", "verge_gravel", "meadow",
    ];
    private static readonly Lazy<IReadOnlyDictionary<string, Image>> Textures = new(LoadTextures);
    private static readonly Dictionary<string, Texture2D> SpriteTextures = new();
    private static readonly TownBuildingMaterials ArchitectureMaterials = new();

    internal static Texture2D SpriteTexture(string key)
    {
        if (!SpriteTextures.TryGetValue(key, out Texture2D? texture))
            SpriteTextures[key] = texture = ImageTexture.CreateFromImage(Textures.Value[key]);
        return texture;
    }

    internal static Image Render(ProceduralTownExperiment town, out TownWalkArt? walkArt, bool retainWalkArt = false, bool massingOnly = false)
        => Render(town, out walkArt, out _, retainWalkArt, massingOnly);

    internal static Image Render(ProceduralTownExperiment town, out TownWalkArt? walkArt,
        out Vector2I renderOrigin, bool retainWalkArt = false, bool massingOnly = false)
    {
        var canvas = Image.CreateEmpty(town.Streets.Width * Tile, town.Streets.Height * Tile, false, Image.Format.Rgba8);
        try
        {
            var materials = Textures.Value;
            var props = new List<TownStreetProp>();
            var obstacles = ProceduralTownStreets.Render(canvas, town, materials, props);
            var placements = ProceduralTownArchitecture.Plan(town);
            ProceduralTownArchitecture.PaintShadows(canvas, placements);
            // Roof crests and trees can project north of a perfectly valid edge parcel.
            // Expand the artwork in world pixels and carry the origin into the walk view.
            for (int i = 0; i < props.Count; i++)
            {
                var sprite = props[i].Destination;
                // Props are already painted in three-quarter view. Project their feet
                // onto the land while keeping the native scale of the upright artwork.
                int baseline = Mathf.RoundToInt(sprite.End.Y * TownProjection.DepthScale);
                sprite.Position = new Vector2I(sprite.Position.X, baseline - sprite.Size.Y);
                props[i] = props[i] with { Destination = sprite };
            }
            var size = new Vector2I(canvas.GetWidth(), town.Streets.Height * ProjectedTileDepth);
            var bounds = new Rect2I(Vector2I.Zero, size);
            foreach (var prop in props) bounds = bounds.Merge(prop.Destination);
            foreach (var placement in placements) bounds = bounds.Merge(placement.Elevation.Destination);
            var startCell = new Vector2I(Mathf.FloorToInt((float)bounds.Position.X / Tile),
                Mathf.FloorToInt((float)bounds.Position.Y / ProjectedTileDepth));
            var endCell = new Vector2I(Mathf.CeilToInt((float)bounds.End.X / Tile),
                Mathf.CeilToInt((float)bounds.End.Y / ProjectedTileDepth));
            var start = new Vector2I(startCell.X * Tile, startCell.Y * ProjectedTileDepth);
            renderOrigin = start;
            if (startCell != Vector2I.Zero || endCell != new Vector2I(town.Streets.Width, town.Streets.Height))
            {
                using var land = canvas;
                canvas = ExtendLand(land, startCell * Tile, endCell * Tile, town, materials);
            }
            canvas.Resize(canvas.GetWidth(), (endCell.Y - startCell.Y) * ProjectedTileDepth, Image.Interpolation.Nearest);
            var ground = retainWalkArt ? ImageTexture.CreateFromImage(canvas) : null;
            var elevations = new List<TownWalkElevation>();
            var orderedProps = props.OrderBy(prop => prop.Destination.End.Y).ToArray();
            int next = 0;
            foreach (TownConstruction building in placements)
            {
                while (next < orderedProps.Length && orderedProps[next].Destination.End.Y <= building.Elevation.GroundY)
                    PaintProp(canvas, orderedProps[next++], materials, start);
                using var facade = ProceduralTownArchitecture.Assemble(building, ArchitectureMaterials, massingOnly);
                canvas.BlendRect(facade, new Rect2I(Vector2I.Zero, facade.GetSize()), building.Elevation.Destination.Position - start);
                if (retainWalkArt)
                {
                    elevations.Add(new TownWalkElevation(building.Elevation, ImageTexture.CreateFromImage(facade), new(() =>
                    {
                        using var neutral = ProceduralTownArchitecture.Assemble(building, ArchitectureMaterials, massingOnly: true);
                        return ImageTexture.CreateFromImage(neutral);
                    })));
                }
            }
            while (next < orderedProps.Length) PaintProp(canvas, orderedProps[next++], materials, start);
            walkArt = ground is null ? null : new TownWalkArt(ground, start, elevations, props, obstacles);
            return canvas;
        }
        catch
        {
            canvas.Dispose();
            throw;
        }
    }

    private static Image ExtendLand(Image land, Vector2I start, Vector2I end,
        ProceduralTownExperiment town, IReadOnlyDictionary<string, Image> materials)
    {
        var size = end - start;
        var canvas = Image.CreateEmpty(size.X, size.Y, false, land.GetFormat());
        // Only terrain continues under projecting trees and towers. Mirroring the
        // assembled ground here would duplicate roads and doorstep paving.
        for (int y = start.Y / Tile; y < end.Y / Tile; y++)
        for (int x = start.X / Tile; x < end.X / Tile; x++)
        {
            if (x >= 0 && y >= 0 && x < town.Streets.Width && y < town.Streets.Height) continue;
            var cell = new Vector2I(x, y);
            ProceduralTownStreets.PaintGroundCell(canvas, materials, town, cell, cell - start / Tile);
        }
        canvas.BlitRect(land, new Rect2I(Vector2I.Zero, land.GetSize()), -start);
        return canvas;
    }

    private static void PaintProp(Image canvas, TownStreetProp prop, IReadOnlyDictionary<string, Image> materials, Vector2I start)
    {
        var area = prop.Destination;
        area.Position -= start;
        ProceduralTownStreets.PaintProps(canvas, [prop with { Destination = area }], materials);
    }

    public static Rect2I PreviewBounds(ProceduralTownExperiment town, Vector2I origin)
    {
        var cells = town.Layout.Buildings.SelectMany(building => building.FootprintCells)
            .Concat(town.Layout.RoadCells).ToArray();
        if (cells.Length == 0)
            return new Rect2I(-origin, new Vector2I(town.Streets.Width * Tile, town.Streets.Height * ProjectedTileDepth));
        int left = Math.Max(0, cells.Min(cell => cell.X) - 5);
        int right = Math.Min(town.Streets.Width, cells.Max(cell => cell.X) + 6);
        int top = Math.Max(origin.Y / ProjectedTileDepth, cells.Min(cell => cell.Y) - 12);
        int bottom = Math.Min(town.Streets.Height, cells.Max(cell => cell.Y) + 6);
        return new Rect2I(left * Tile - origin.X, top * ProjectedTileDepth - origin.Y, (right - left) * Tile, (bottom - top) * ProjectedTileDepth);
    }

    private static IReadOnlyDictionary<string, Image> LoadTextures()
    {
        var textures = new Dictionary<string, Image>();
        foreach (string name in MaterialNames.Concat(StreetcraftNames))
        {
            string folder = Array.IndexOf(StreetcraftNames, name) >= 0 ? Folder + "Modular/" : Folder;
            using var texture = GD.Load<Texture2D>($"{folder}{name}.png");
            var image = texture?.GetImage();
            if (image is null || image.IsEmpty())
                throw new InvalidOperationException($"Missing procedural town art: {name}.png");
            textures.Add(name, image);
        }
        return textures;
    }
}
