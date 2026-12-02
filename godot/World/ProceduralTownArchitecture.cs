using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AbyssalLegacy.Application;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

internal sealed record TownElevation(string BuildingId, string AssetKey, Rect2I Destination,
    int SourceFacadeY, int FacadeHeight, Vector2 Portal, int DoorHeight, bool PortalFacesRoute,
    int SourceDoorLeft, int SourceDoorWidth, int DoorLeft, int DoorWidth)
{
    public int GroundY => Destination.End.Y;
    public int RoofHeight => Destination.Size.Y - FacadeHeight;
}

/// <summary>Places authored full-height building elevations over parcel ground contacts.</summary>
internal static class ProceduralTownArchitecture
{
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private readonly record struct PortalAnchor(float X, float Y, float Height, float Width);
    private static readonly Lazy<IReadOnlyDictionary<string, PortalAnchor>> PortalAnchors = new(LoadPortalAnchors);

    internal static IReadOnlyList<TownElevation> PlaceBuildings(ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures)
    {
        var buildings = town.Layout.Buildings.Where(b => b.FootprintCells.Count > 0)
            .Select(b => (Building: b, Key: BuildingArtKey(b, town.Layout.Seed)))
            .OrderBy(item => item.Building.FootprintCells.Max(c => c.Y))
            .ThenBy(item => item.Building.Id, StringComparer.Ordinal).ToArray();
        var placements = new List<TownElevation>(buildings.Length);
        foreach (var (building, key) in buildings)
            placements.Add(Place(building, key, textures[key], PortalAnchors.Value[key]));
        return placements.OrderBy(placement => placement.GroundY).ToArray();
    }

    internal static void PaintShadows(Image canvas, IReadOnlyList<TownElevation> placements)
    {
        foreach (TownElevation placement in placements) DrawGroundShadow(canvas, placement);
    }

    internal static IReadOnlyList<TownWalkElevation> PaintBuildings(Image canvas, IReadOnlyList<TownElevation> placements,
        IReadOnlyDictionary<string, Image> textures, bool keepTextures)
    {
        var result = new List<TownWalkElevation>();
        foreach (TownElevation placement in placements)
        {
            using var art = FitImage(textures[placement.AssetKey], placement);
            canvas.BlendRect(art, new Rect2I(Vector2I.Zero, art.GetSize()), placement.Destination.Position);
            if (keepTextures)
                result.Add(new TownWalkElevation(placement, ImageTexture.CreateFromImage(art)));
        }
        return result;
    }

    private static readonly string[] Houses = ["house_slates", "house_clay", "house_gable", "house_corner"];
    private static readonly string[] Shops = ["shop_baker", "shop_tailor", "shop_apothecary"];

    private static string BuildingArtKey(Layout.Building building, int seed)
    {
        // Stable variants keep towns reproducible without clustering one house type.
        uint hash = unchecked((uint)(seed ^ StableHash(building.Id)));
        int variant = (int)(hash % 4);
        return building.Use switch
        {
            Layout.BuildingUse.Home => Houses[variant],
            Layout.BuildingUse.Farmhouse => variant % 2 == 0 ? "house_clay" : "house_gable",
            Layout.BuildingUse.Shop => Shops[hash % 3],
            Layout.BuildingUse.Inn => "shop_inn",
            Layout.BuildingUse.Hall => building.District == Layout.District.Civic ? "hall_clock" : "hall_merchants",
            Layout.BuildingUse.Guardhouse => "hall_watch",
            Layout.BuildingUse.Shrine or Layout.BuildingUse.Workshop => "hall_guild",
            Layout.BuildingUse.Storehouse => variant % 2 == 0 ? "house_slates" : "house_clay",
            _ => "house_slates",
        };
    }

    private static TownElevation Place(Layout.Building building, string key, Image art, PortalAnchor portal)
    {
        var cells = building.FootprintCells.ToHashSet();
        var door = building.Entrance.DoorCell;
        var route = building.Entrance.RouteToRoad;
        bool facesSouth = route.Count > 0 && route[0] - door == Vector2I.Down;
        var runs = cells.Where(cell => !cells.Contains(cell + Vector2I.Down))
            .GroupBy(cell => cell.Y)
            .SelectMany(row => Runs(row.Select(cell => cell.X).Order().ToArray())
                .Select(run => (row.Key, run.Start, run.End, run.Length)))
            .OrderByDescending(run => facesSouth && run.Key == door.Y
                && run.Start <= door.X && door.X <= run.End && run.Length >= 3)
            .ThenByDescending(run => run.Length)
            .ThenByDescending(run => run.Key)
            .ThenBy(run => run.Start).ToArray();
        var frontage = runs[0];
        bool facesRoute = facesSouth && frontage.Key == door.Y
            && frontage.Start <= door.X && door.X <= frontage.End;
        int groundY = (frontage.Key + 1) * Tile;
        int left = frontage.Start * Tile;
        int right = (frontage.End + 1) * Tile;
        int availableWidth = right - left;

        // Fit the entrance independently from the upper floors and roof.
        // Narrow frontage changes the storefront's first story, while roof pitch stays intact.
        int artworkHeight = art.GetHeight();
        float openingRatio = building.District == Layout.District.Civic ? 1.29f : 1.15f;
        float targetDoor = ProceduralTownArtWalk.AdventurerHeight * openingRatio;
        float facadeScale = targetDoor / (portal.Height * artworkHeight);
        float widthScale = Math.Min((availableWidth + 8f) / art.GetWidth(), facadeScale);
        int drawWidth = Mathf.RoundToInt(art.GetWidth() * widthScale);
        int split = Math.Clamp(Mathf.RoundToInt((portal.Y - portal.Height * 1.35f) * artworkHeight), 1, artworkHeight - 1);
        int roofHeight = Math.Max(1, Mathf.RoundToInt(split * widthScale));
        int facadeHeight = Mathf.RoundToInt((artworkHeight - split) * facadeScale);
        int sourceDoorWidth = Mathf.RoundToInt(portal.Width * art.GetWidth());
        int sourceDoorLeft = Mathf.RoundToInt(portal.X * art.GetWidth() - sourceDoorWidth / 2f);
        int naturalWidth = Mathf.RoundToInt(sourceDoorWidth * widthScale);
        float targetWidth = ProceduralTownArtWalk.AdventurerWidth * (openingRatio + .01f);
        int doorWidth = Math.Max(naturalWidth, Mathf.RoundToInt(targetWidth));
        int doorOffset = Mathf.RoundToInt(drawWidth * portal.X);
        int doorLeft = Math.Clamp(doorOffset - doorWidth / 2, 1, drawWidth - doorWidth - 1);
        int desiredX = facesRoute ? door.X * Tile + Tile / 2 - (doorLeft + doorWidth / 2)
            : left + (availableWidth - drawWidth) / 2;
        int drawX = Math.Clamp(desiredX, left - 4, right + 4 - drawWidth);
        var destination = new Rect2I(drawX, groundY - roofHeight - facadeHeight, drawWidth, roofHeight + facadeHeight);
        var portalPosition = new Vector2(drawX + doorLeft + doorWidth / 2f,
            groundY - (1f - portal.Y) * artworkHeight * facadeScale);
        return new TownElevation(building.Id, key, destination, split, facadeHeight,
            portalPosition, Mathf.RoundToInt(targetDoor), facesRoute,
            sourceDoorLeft, sourceDoorWidth, doorLeft, doorWidth);
    }

    private static IReadOnlyDictionary<string, PortalAnchor> LoadPortalAnchors()
    {
        using var manifest = JsonDocument.Parse(FileAccess.GetFileAsString(
            "res://Assets/Art/ProceduralTown/elevation_manifest.json"));
        return manifest.RootElement.GetProperty("elevations").EnumerateObject().ToDictionary(
            entry => entry.Name, entry =>
            {
                var value = entry.Value.GetProperty("portal");
                return new PortalAnchor(value.GetProperty("center_x").GetSingle(),
                    value.GetProperty("threshold_y").GetSingle(), value.GetProperty("clear_height").GetSingle(),
                    value.GetProperty("clear_width").GetSingle());
            });
    }

    private static IEnumerable<(int Start, int End, int Length)> Runs(int[] values)
    {
        int start = values[0], end = start;
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] == end + 1) { end = values[i]; continue; }
            yield return (start, end, end - start + 1);
            start = end = values[i];
        }
        yield return (start, end, end - start + 1);
    }

    private static void DrawGroundShadow(Image canvas, TownElevation elevation)
    {
        var rect = elevation.Destination;
        int contactWidth = rect.Size.X * 4 / 5;
        int contactX = rect.Position.X + (rect.Size.X - contactWidth) / 2;
        int depth = Math.Clamp(rect.Size.Y / 6, 14, 28);
        var shade = new Color("#223027");
        for (int y = -7; y <= depth; y++)
        for (int x = -4; x < contactWidth + 4; x++)
        {
            float side = Mathf.Clamp(Math.Min(x + 4, contactWidth + 3 - x) / 10f, 0, 1);
            float falloff = 1f - Math.Max(0, y) / (float)depth;
            Blend(canvas, contactX + x + (y + 7) / 2, elevation.GroundY + y,
                new Color(shade.R, shade.G, shade.B, side * falloff * .43f));
        }
    }

    private static Image FitImage(Image source, TownElevation placement)
    {
        var size = placement.Destination.Size;
        int sourceWidth = source.GetWidth();
        int sourceHeight = source.GetHeight();
        int sourceDoorRight = placement.SourceDoorLeft + placement.SourceDoorWidth;
        var fitted = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8);
        for (int y = 0; y < size.Y; y++)
        {
            bool upperFloors = y < placement.RoofHeight;
            int sy = upperFloors ? y * placement.SourceFacadeY / placement.RoofHeight
                : placement.SourceFacadeY + (y - placement.RoofHeight)
                    * (sourceHeight - placement.SourceFacadeY) / placement.FacadeHeight;
            // Ease the widening into the ground storey over a short band under
            // the cornice. At shoulder height the frame is wider than the hero.
            float amount = upperFloors ? 0f : Mathf.Clamp((y - placement.RoofHeight) / 10f, 0f, 1f);
            float left = Mathf.Lerp(placement.SourceDoorLeft * size.X / (float)sourceWidth,
                placement.DoorLeft, amount);
            float right = Mathf.Lerp(sourceDoorRight * size.X / (float)sourceWidth,
                placement.DoorLeft + placement.DoorWidth, amount);
            for (int x = 0; x < size.X; x++)
            {
                float mapped = x < left ? x * placement.SourceDoorLeft / left
                    : x < right ? placement.SourceDoorLeft + (x - left) * placement.SourceDoorWidth / (right - left)
                    : sourceDoorRight + (x - right) * (sourceWidth - sourceDoorRight) / (size.X - right);
                fitted.SetPixel(x, y, source.GetPixel(Math.Clamp((int)mapped, 0, sourceWidth - 1), sy));
            }
        }
        return fitted;
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            int hash = 17;
            foreach (char c in value) hash = hash * 31 + c;
            return hash;
        }
    }

    private static void Blend(Image image, int x, int y, Color source)
    {
        if (x < 0 || y < 0 || x >= image.GetWidth() || y >= image.GetHeight()) return;
        Color dest = image.GetPixel(x, y);
        image.SetPixel(x, y, new Color(
            source.R * source.A + dest.R * (1 - source.A),
            source.G * source.A + dest.G * (1 - source.A),
            source.B * source.A + dest.B * (1 - source.A), 1));
    }
}
