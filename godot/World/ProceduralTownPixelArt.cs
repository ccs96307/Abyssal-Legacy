using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

internal sealed record TownWalkElevation(TownElevation Placement, Texture2D Texture, Lazy<Texture2D> Massing);
internal sealed record TownWalkArt(Texture2D Ground, Vector2I GroundOrigin, IReadOnlyList<TownWalkElevation> Elevations,
    IReadOnlyList<TownStreetProp> StreetProps, IReadOnlyList<TownPropBody> Obstacles,
    IReadOnlyList<(Vector2I Position, Texture2D Texture)> Boats, TownAftermath? Aftermath);

internal static class ProceduralTownPixelArt
{
    private const int ProjectedTileDepth = (int)(Tile * TownProjection.DepthScale);
    private const string Folder = "res://Assets/Art/ProceduralTown/";
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private static readonly string[] MaterialNames = ["water", "barrels"];
    private static readonly string[] StreetcraftNames =
    [
        "oak_bench", "civic_stone", "civic_lawn", "civic_basin", "civic_cherry",
        "civic_linden", "civic_flowers", "civic_lamp", "civic_stall",
    ];
    private static readonly Lazy<IReadOnlyDictionary<string, Image>> Textures = new(LoadTextures);
    private static readonly Lazy<IReadOnlyDictionary<string, Image>> RuinTextures = new(LoadRuinTextures);
    private static readonly Dictionary<string, Texture2D> SpriteTextures = new();
    private static readonly Dictionary<TownFoliageHue, Image> FoliageImages = new();
    private static readonly Dictionary<TownFoliageHue, Texture2D> FoliageSprites = new();
    private static readonly TownBuildingMaterials ArchitectureMaterials = new();

    internal static IReadOnlyDictionary<string, Image> StreetImages => Textures.Value;

    internal static Texture2D SpriteTexture(string key)
    {
        if (!SpriteTextures.TryGetValue(key, out Texture2D? texture))
            SpriteTextures[key] = texture = ImageTexture.CreateFromImage((key.StartsWith("ruined_", StringComparison.Ordinal) ? RuinTextures : Textures).Value[key]);
        return texture;
    }

    internal static Texture2D SpriteTexture(string key, Rect2I destination)
    {
        if (key != "civic_linden") return SpriteTexture(key);
        var hue = TownFoliagePalette.At(destination.Position);
        if (hue == TownFoliageHue.SunlitLinden) return SpriteTexture(key);
        if (!FoliageSprites.TryGetValue(hue, out Texture2D? texture))
        {
            var tinted = TreeImage(hue);
            FoliageSprites[hue] = texture = ImageTexture.CreateFromImage(tinted);
        }
        return texture;
    }

    internal static Image Render(ProceduralTownExperiment town, out TownWalkArt? walkArt, bool retainWalkArt = false, bool massingOnly = false)
        => Render(town, out walkArt, out _, retainWalkArt, massingOnly);

    internal static Image Render(ProceduralTownExperiment town, out TownWalkArt? walkArt,
        out Vector2I renderOrigin, bool retainWalkArt = false, bool massingOnly = false,
        Action<IReadOnlyList<TownPropBody>, IReadOnlyList<TownStreetProp>>? inspect = null,
        Action<TownVisibility.Sample[]>? inspectVisibility = null, TownAftermath? aftermath = null)
    {
        var canvas = Image.CreateEmpty(town.Streets.Width * Tile, town.Streets.Height * Tile, false, Image.Format.Rgba8);
        try
        {
            var materials = aftermath is { Active: true } ? RuinTextures.Value : Textures.Value;
            var props = new List<TownStreetProp>();
            var placements = ProceduralTownArchitecture.Plan(town);
            var obstacles = ProceduralTownStreets.Render(canvas, town, materials, props, placements, inspect is not null);
            if (aftermath is { Active: true })
            {
                for (int i = 0; i < props.Count; i++)
                {
                    var p = props[i];
                    var foot = new Vector2I(p.Destination.GetCenter().X, p.Destination.End.Y - 1);
                    if (aftermath.At(foot / Tile) >= 60)
                        props[i] = p with { AssetKey = "ruined_" + p.AssetKey };
                }
            }
            inspect?.Invoke(obstacles, props);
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
            if (town.Docks.Any(d => d.End.Y < 80))
                bounds = bounds.Expand(new Vector2I(0, -3 * ProjectedTileDepth));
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
            var boats = new List<TownSkiff>();
            var boatSprites = new List<(Vector2I, Texture2D)>();
            foreach (var dock in town.Docks)
            {
                var offset = startCell * Tile;
                TownDockArt.Paint(canvas, dock with { Start = dock.Start - offset, End = dock.End - offset }, materials["civic_lamp"]);
                if (TownSkiff.Moor(town.Streets, dock) is { } boat)
                {
                    boat.PaintRope(canvas, start);
                    boats.Add(boat);
                }
            }
            if (aftermath is { Active: true }) TownRuinGround.Paint(canvas, town, start, aftermath);
            var ground = retainWalkArt ? ImageTexture.CreateFromImage(canvas) : null;
            foreach (var boat in boats)
            {
                using var hull = boat.Draw();
                canvas.BlendRect(hull, new Rect2I(Vector2I.Zero, hull.GetSize()),
                    boat.Position - start - hull.GetSize() / 2);
                if (retainWalkArt) boatSprites.Add((boat.Position, ImageTexture.CreateFromImage(hull)));
            }
            var elevations = new List<TownWalkElevation>();
            var orderedProps = props.OrderBy(prop => prop.Destination.End.Y).ToArray();
            var visibility = inspectVisibility == null ? null : new TownVisibility(canvas.GetSize(),start);
            int next = 0;
            foreach (TownConstruction building in placements)
            {
                while (next < orderedProps.Length && orderedProps[next].Destination.End.Y <= building.Elevation.GroundY)
                    PaintProp(canvas, orderedProps[next++], materials, start, visibility);
                var loss = aftermath?.Buildings[building.Elevation.BuildingId];
                var roof = loss?.Condition is BuildingCondition.Damaged or BuildingCondition.Rebuilding
                    ? new TownRoofBreach(building.Elevation.Destination.Size) : null;
                using var facade = ProceduralTownArchitecture.Assemble(building, ArchitectureMaterials, massingOnly, roof);
                if (loss != null) TownRuinArt.Paint(facade, building, loss, roof);
                visibility?.Add(building.Elevation,facade);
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
            while (next < orderedProps.Length) PaintProp(canvas, orderedProps[next++], materials, start, visibility);
            if (visibility != null) inspectVisibility!(visibility.Results());
            walkArt = ground is null ? null : new TownWalkArt(ground, start, elevations, props, obstacles, boatSprites, aftermath);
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

    private static void PaintProp(Image canvas, TownStreetProp prop, IReadOnlyDictionary<string, Image> materials, Vector2I start, TownVisibility? visibility)
    {
        Image source = materials[prop.AssetKey];
        visibility?.AddProp(prop.Destination, source);
        var area = prop.Destination;
        area.Position -= start;
        if (prop.AssetKey == "civic_linden")
            source = TreeImage(TownFoliagePalette.At(prop.Destination.Position));
        ProceduralTownStreets.PaintProp(canvas, area, source);
    }

    private static Image TreeImage(TownFoliageHue hue)
    {
        if (!FoliageImages.TryGetValue(hue, out Image? tinted))
            FoliageImages[hue] = tinted = TownFoliagePalette.RecolorLeaves(Textures.Value["civic_linden"], hue);
        return tinted;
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

    private static IReadOnlyDictionary<string, Image> LoadRuinTextures()
    {
        var textures = new Dictionary<string, Image>(Textures.Value);
        foreach (string key in new[] { "civic_basin", "oak_bench", "civic_cherry", "civic_linden", "civic_lamp", "civic_stall", "civic_flowers", "barrels" })
        {
            var original = textures[key];
            var aged = key == "civic_basin" ? TownBrokenFountain.Create(original) : (Image)original.Duplicate();
            for (int y = 0; y < aged.GetHeight(); y++)
                for (int x = 0; x < aged.GetWidth(); x++)
                {
                    var c = aged.GetPixel(x, y);
                    if (c.A == 0) continue;
                    float v = (c.R * .3f + c.G * .6f + c.B * .1f) * (key == "civic_lamp" ? .28f : .78f);
                    var sepia = new Color(v * 1.12f + .04f, v, v * .76f + .035f, c.A);
                    aged.SetPixel(x, y, c.Lerp(sepia, key == "civic_lamp" ? 1f : .76f));
                }
            textures["ruined_" + key] = aged;
        }
        return textures;
    }
}
