using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

internal static class ProceduralTownPixelArt
{
    private const string Folder = "res://Assets/Art/ProceduralTown/";
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private static readonly string[] MaterialNames =
    [
        "roof_slate", "roof_terracotta", "roof_shingle", "wall_timber", "wall_stone", "wall_plaster",
        "ground_grass", "ground_woodland", "water", "road_ashlar", "road_cobble", "road_gravel", "plaza_stone",
        "door", "window", "chimney", "crest", "awning", "flower_window", "gable", "ivy",
        "roof_dormer", "roof_turret", "roof_cross_gable", "roof_bay",
        "tree", "tree_small", "fountain", "planter", "market_stall", "barrels", "street_lamp", "flower_bed",
    ];
    private static readonly Lazy<IReadOnlyDictionary<string, Image>> Textures = new(LoadTextures);

    public static Image Render(ProceduralTownExperiment town, out IReadOnlySet<Vector2I> obstacles)
    {
        var canvas = Image.CreateEmpty(town.Streets.Width * Tile, town.Streets.Height * Tile, false, Image.Format.Rgba8);
        try
        {
            var materials = Textures.Value;
            obstacles = ProceduralTownStreets.Render(canvas, town, materials);
            ProceduralTownArchitecture.Render(canvas, town, materials);
            return canvas;
        }
        catch
        {
            canvas.Dispose();
            throw;
        }
    }

    public static Rect2I PreviewBounds(ProceduralTownExperiment town)
    {
        var cells = town.Layout.Buildings.SelectMany(building => building.FootprintCells)
            .Concat(town.Layout.RoadCells).ToArray();
        if (cells.Length == 0)
            return new Rect2I(0, 0, town.Streets.Width * Tile, town.Streets.Height * Tile);
        int left = Math.Max(0, cells.Min(cell => cell.X) - 5);
        int right = Math.Min(town.Streets.Width, cells.Max(cell => cell.X) + 6);
        int top = Math.Max(0, cells.Min(cell => cell.Y) - 5);
        int bottom = Math.Min(town.Streets.Height, cells.Max(cell => cell.Y) + 6);
        return new Rect2I(left * Tile, top * Tile, (right - left) * Tile, (bottom - top) * Tile);
    }

    private static IReadOnlyDictionary<string, Image> LoadTextures()
    {
        var textures = new Dictionary<string, Image>();
        foreach (string name in MaterialNames)
        {
            using var texture = GD.Load<Texture2D>($"{Folder}{name}.png");
            var image = texture?.GetImage();
            if (image is null || image.IsEmpty())
                throw new InvalidOperationException($"Missing procedural town art: {name}.png");
            textures.Add(name, image);
        }
        return textures;
    }
}
