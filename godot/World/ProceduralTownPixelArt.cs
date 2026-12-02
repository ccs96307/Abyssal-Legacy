using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

internal sealed record TownWalkElevation(TownElevation Placement, Texture2D Texture);
internal sealed record TownWalkArt(Texture2D Ground, IReadOnlyList<TownWalkElevation> Elevations,
    IReadOnlyList<TownStreetProp> StreetProps, IReadOnlySet<Vector2I> Obstacles);

internal static class ProceduralTownPixelArt
{
    private const string Folder = "res://Assets/Art/ProceduralTown/";
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private static readonly string[] MaterialNames =
    [
        "house_slates", "house_clay", "house_gable", "house_corner",
        "shop_baker", "shop_tailor", "shop_inn", "shop_apothecary",
        "hall_clock", "hall_merchants", "hall_guild", "hall_watch",
        "ground_grass", "ground_woodland", "water", "road_ashlar", "road_cobble", "road_gravel", "plaza_stone",
        "tree", "tree_small", "fountain", "planter", "market_stall", "barrels", "street_lamp", "flower_bed",
        "city_fountain", "city_planter", "city_statue", "city_market", "city_paving", "city_border", "city_cobble",
    ];
    private static readonly Lazy<IReadOnlyDictionary<string, Image>> Textures = new(LoadTextures);
    private static readonly Dictionary<string, Texture2D> SpriteTextures = new();

    internal static Texture2D SpriteTexture(string key)
    {
        if (!SpriteTextures.TryGetValue(key, out Texture2D? texture))
            SpriteTextures[key] = texture = ImageTexture.CreateFromImage(Textures.Value[key]);
        return texture;
    }

    internal static Image Render(ProceduralTownExperiment town, out TownWalkArt? walkArt, bool retainWalkArt = false)
    {
        var canvas = Image.CreateEmpty(town.Streets.Width * Tile, town.Streets.Height * Tile, false, Image.Format.Rgba8);
        try
        {
            var materials = Textures.Value;
            var props = new List<TownStreetProp>();
            var obstacles = ProceduralTownStreets.Render(canvas, town, materials, props);
            var placements = ProceduralTownArchitecture.PlaceBuildings(town, materials);
            ProceduralTownArchitecture.PaintShadows(canvas, placements);
            var ground = retainWalkArt ? ImageTexture.CreateFromImage(canvas) : null;
            ProceduralTownStreets.PaintProps(canvas, props, materials);
            var elevations = ProceduralTownArchitecture.PaintBuildings(canvas, placements, materials, retainWalkArt);
            walkArt = ground is null ? null : new TownWalkArt(ground, elevations, props, obstacles);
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
