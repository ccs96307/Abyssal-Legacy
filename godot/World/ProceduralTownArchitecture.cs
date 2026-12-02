using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

/// <summary>
/// Pixel compositor for the Phase 1 town plan. Cell occupancy remains the
/// source of truth: every roof pixel is clipped to its building's real cells.
/// </summary>
internal static class ProceduralTownArchitecture
{
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private static readonly Vector2I[] Neighbors = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
    /// <summary>
    /// Draws the generated settlement into an existing native-resolution map
    /// canvas and returns that canvas. Texture keys use the supplied asset names
    /// without extensions, for example "roof_slate" and "wall_timber".
    /// </summary>
    public static Image Render(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(textures);
        int width = town.Streets.Width * Tile, height = town.Streets.Height * Tile;
        if (canvas.GetWidth() != width || canvas.GetHeight() != height)
            throw new ArgumentException($"Town canvas must be {width}x{height} (32 pixels per plan cell).", nameof(canvas));

        var ordered = town.Layout.Buildings.OrderBy(b => b.FootprintCells.Min(c => c.Y)).ThenBy(b => b.Id, StringComparer.Ordinal).ToArray();
        foreach (var building in ordered) DrawShadow(canvas, building);
        foreach (var building in ordered)
            DrawBuilding(canvas, town, building, textures);
        return canvas;
    }

    private static void DrawShadow(Image canvas, Layout.Building building)
    {
        foreach (var cell in building.FootprintCells)
        for (int py = 0; py < Tile; py++)
        for (int px = 0; px < Tile; px++)
        {
            int x = cell.X * Tile + px, y = cell.Y * Tile + py;
            Blend(canvas, x + 21, y + 25, new Color(.12f, .14f, .13f, .18f));
            Blend(canvas, x + 10, y + 14, new Color(.12f, .14f, .13f, .39f));
        }
    }

    private static void DrawBuilding(Image canvas, ProceduralTownExperiment town, Layout.Building building,
        IReadOnlyDictionary<string, Image> textures)
    {
        var footprint = building.FootprintCells.ToHashSet();
        if (footprint.Count == 0) return;
        var exterior = footprint.Where(cell => Neighbors.Any(n => !footprint.Contains(cell + n))).ToHashSet();
        string roofKey = RoofKey(building, town.Layout.Seed);
        string wallKey = WallKey(building);
        Image? roof = Find(textures, roofKey);
        Image? wall = Find(textures, wallKey);
        Image? eastWall = Find(textures, "wall_east_" + wallKey.Replace("wall_", "", StringComparison.Ordinal));
        Image? door = Find(textures, "door");
        Image? window = Find(textures, "window");
        Image? chimney = Find(textures, "chimney");
        Image? awning = Find(textures, "awning");
        Image? flowerWindow = Find(textures, "flower_window");
        Image? gable = Find(textures, "gable");
        Image? ivy = Find(textures, "ivy");
        Image? crest = Find(textures, "crest");
        Image? dormer = Find(textures, "roof_dormer");
        Image? turret = Find(textures, "roof_turret");
        Image? crossGable = Find(textures, "roof_cross_gable");
        Image? bay = Find(textures, "roof_bay");
        Color roofFallback = RoofColor(roofKey);
        Color wallFallback = WallColor(wallKey);

        // South walls occupy 20 pixels (an 18–30px target), with a deep east return.
        foreach (var cell in exterior)
        {
            bool south = !footprint.Contains(cell + Vector2I.Down);
            bool east = !footprint.Contains(cell + Vector2I.Right);
            if (south)
                for (int py = 12; py < Tile; py++)
                    for (int px = 0; px < Tile; px++)
                        Set(canvas, cell.X * Tile + px, cell.Y * Tile + py,
                            Shade(SampleNative(wall, cell.X * Tile + px, cell.Y * Tile + py, wallFallback), py >= 29 ? .68f : .88f));
            if (east)
                for (int py = 0; py < Tile; py++)
                    for (int px = 26; px < Tile; px++)
                        Set(canvas, cell.X * Tile + px, cell.Y * Tile + py,
                            Shade(SampleNative(eastWall ?? wall, cell.X * Tile + px, cell.Y * Tile + py, wallFallback), .62f));
        }

        // Sample the roof atlas at native texel size, in one stable building-wide phase.
        // Shading follows a single north/south light direction and two roof slopes.
        int minY = footprint.Min(c => c.Y) * Tile;
        int maxY = (footprint.Max(c => c.Y) + 1) * Tile - 1;
        bool ridgeAlongX = LongestRun(footprint, horizontal: true) >= LongestRun(footprint, horizontal: false);
        int patternShift = StableHash(building.Id) & 31;
        foreach (var cell in footprint)
        {
            bool southEdge = !footprint.Contains(cell + Vector2I.Down);
            bool eastEdge = !footprint.Contains(cell + Vector2I.Right);
            int spanLow, spanHigh;
            if (ridgeAlongX)
            {
                spanLow = cell.Y;
                while (footprint.Contains(new Vector2I(cell.X, spanLow - 1))) spanLow--;
                spanHigh = cell.Y;
                while (footprint.Contains(new Vector2I(cell.X, spanHigh + 1))) spanHigh++;
            }
            else
            {
                spanLow = cell.X;
                while (footprint.Contains(new Vector2I(spanLow - 1, cell.Y))) spanLow--;
                spanHigh = cell.X;
                while (footprint.Contains(new Vector2I(spanHigh + 1, cell.Y))) spanHigh++;
            }
            int ridge = (spanLow * Tile + (spanHigh + 1) * Tile - 1) / 2;
            for (int py = 0; py < Tile; py++)
            for (int px = 0; px < Tile; px++)
            {
                if (southEdge && py >= 12 || eastEdge && px >= 26) continue;
                int wx = cell.X * Tile + px, wy = cell.Y * Tile + py;
                int acrossRidge = ridgeAlongX ? wy : wx;
                float slope = acrossRidge <= ridge ? 1.10f : .73f;
                float northSouth = Mathf.Lerp(1.06f, .80f, Mathf.Clamp((wy - minY) / (float)Math.Max(1, maxY - minY), 0, 1));
                float ridgeLight = Math.Abs(acrossRidge - ridge) <= 1 ? 1.28f : 1f;
                int spanOffset = acrossRidge - ridge;
                int roofX = wx + patternShift + (ridgeAlongX ? 0 : spanOffset / 9);
                int roofY = wy + (ridgeAlongX ? Math.Abs(spanOffset) / 5 : spanOffset / 5);
                Set(canvas, wx, wy, Shade(SampleNative(roof, roofX, roofY, roofFallback), slope * northSouth * ridgeLight));
            }
        }
        DrawRoofTrim(canvas, building, footprint, dormer, turret, crossGable);
        DrawProjectedFacades(canvas, building, footprint, wall, wallKey, wallFallback, window, flowerWindow);

        DrawFacadeDetails(canvas, building, footprint, wall, door, window, flowerWindow ?? window, awning, wallFallback);
        if (bay != null && building.Use is Layout.BuildingUse.Shop or Layout.BuildingUse.Inn)
        {
            Vector2I? bayCell = footprint.Where(c => c.Y == footprint.Max(p => p.Y)
                    && footprint.Contains(c + Vector2I.Left) && footprint.Contains(c + Vector2I.Right)
                    && footprint.Contains(c + Vector2I.Up)
                    && c.DistanceSquaredTo(building.Entrance.DoorCell) > 1)
                .OrderBy(c => c.DistanceSquaredTo(building.Entrance.DoorCell)).ThenBy(c => c.X)
                .Select(c => (Vector2I?)c).FirstOrDefault();
            if (bayCell is { } selectedBay)
                BlitFitClipped(canvas, bay, footprint, selectedBay.X * Tile + Tile / 2, (selectedBay.Y + 1) * Tile, 61, 60, centered: true);
        }
        var entryCell = building.Entrance.DoorCell;
        if (gable != null && footprint.Contains(entryCell) && !footprint.Contains(entryCell + Vector2I.Down)
            && building.Entrance.RouteToRoad.Count > 0 && building.Entrance.RouteToRoad[0] - entryCell == Vector2I.Down)
            BlitFit(canvas, gable, entryCell.X * Tile + Tile / 2, entryCell.Y * Tile + 13, 24, 13, centered: true);
        if (ivy != null)
            foreach (var cell in exterior.Where(c => !footprint.Contains(c + Vector2I.Down) && (c.X + c.Y) % 3 == 0))
                BlitFit(canvas, ivy, cell.X * Tile + 20, cell.Y * Tile + 17, 12, 15);
        if (crest != null && building.District is Layout.District.Civic or Layout.District.Commons)
        {
            var crestCell = footprint.OrderBy(c => c.Y).ThenBy(c => c.X).ElementAt(footprint.Count / 2);
            BlitFit(canvas, crest, crestCell.X * Tile + Tile / 2, crestCell.Y * Tile + 19, 16, 16, centered: true);
        }
        if (chimney != null && (StableHash(building.Id) & 3) != 0)
        {
            var top = footprint.Where(c => Neighbors.All(n => footprint.Contains(c + n)))
                .OrderBy(c => Math.Abs(c.X - building.Entrance.DoorCell.X) + Math.Abs(c.Y - building.Entrance.DoorCell.Y))
                .FirstOrDefault();
            if (footprint.Contains(top)) BlitFit(canvas, chimney, top.X * Tile + Tile / 2, top.Y * Tile + 25, 22, 22, centered: true);
        }
    }

    private static void DrawFacadeDetails(Image canvas, Layout.Building building, HashSet<Vector2I> footprint,
        Image? wall, Image? door, Image? window, Image? flowerWindow, Image? awning, Color fallback)
    {
        Vector2I doorCell = building.Entrance.DoorCell;
        Vector2I outside = building.Entrance.RouteToRoad.Count > 0 ? building.Entrance.RouteToRoad[0] : doorCell + Vector2I.Down;
        Vector2I outward = outside - doorCell;
        bool doorSouth = outward == Vector2I.Down;
        bool doorEast = outward == Vector2I.Right;
        bool doorNorth = outward == Vector2I.Up;
        bool doorWest = outward == Vector2I.Left;
        foreach (var cell in footprint)
        {
            foreach (var direction in Neighbors)
            {
                if (footprint.Contains(cell + direction)) continue;
                bool south = direction == Vector2I.Down;
                bool east = direction == Vector2I.Right;
                bool isDoor = cell == doorCell && (south && doorSouth || east && doorEast || direction == Vector2I.Up && doorNorth || direction == Vector2I.Left && doorWest);
                int x = cell.X * Tile, y = cell.Y * Tile;
                if (isDoor)
                {
                    int doorX = doorWest ? 0 : east ? 22 : 8;
                    int doorY = doorNorth ? 0 : south ? 8 : 16;
                    if (doorSouth && door != null)
                        BlitFitClipped(canvas, door, footprint, x + Tile / 2, y + Tile, 24, 35, centered: true);
                    else
                    {
                        // Non-south entries stay legible as aligned thresholds and short steps.
                        DrawThreshold(canvas, x, y, doorX, doorY, doorNorth, doorSouth, doorEast, doorWest);
                    }
                }
                else if (south && flowerWindow != null && StableHash($"{building.Id}:flower:{cell.X}:{cell.Y}") % 5 == 0)
                    BlitFit(canvas, flowerWindow, x + Tile / 2, y + 31, 22, 12, centered: true);
                else if ((south || east) && window != null && Math.Abs(StableHash($"{building.Id}:window:{cell.X}:{cell.Y}") % 4) == 0)
                {
                    BlitFit(canvas, window, x + (east ? 26 : Tile / 2), y + (south ? 31 : 18), east ? 6 : 22, 12, centered: south);
                    if (south && awning != null && building.District == Layout.District.Market)
                        BlitFit(canvas, awning, x + Tile / 2, y + 23, 29, 18, centered: true);
                }
                else if (south || east)
                    Set(canvas, x + (east ? 30 : 5), y + (south ? 26 : 7), fallback.Lightened(.12f));
            }
        }
    }

    private static void DrawProjectedFacades(Image canvas, Layout.Building building, HashSet<Vector2I> footprint,
        Image? wall, string wallKey, Color fallback, Image? window, Image? flowerWindow)
    {
        int targetHeight = building.Use switch
        {
            Layout.BuildingUse.Hall or Layout.BuildingUse.Guardhouse or Layout.BuildingUse.Shrine => 68,
            Layout.BuildingUse.Shop or Layout.BuildingUse.Inn => 56,
            Layout.BuildingUse.Workshop or Layout.BuildingUse.Storehouse => 48,
            _ => 32,
        };
        var southCells = footprint.Where(c => !footprint.Contains(c + Vector2I.Down))
            .GroupBy(c => c.Y).OrderByDescending(g => g.Key);
        foreach (var row in southCells)
        {
            var xs = row.Select(c => c.X).Order().ToArray();
            for (int index = 0; index < xs.Length;)
            {
                int left = xs[index], right = left;
                index++;
                while (index < xs.Length && xs[index] == right + 1) right = xs[index++];
                int depth = Enumerable.Range(left, right - left + 1).Min(x =>
                {
                    int count = 0;
                    for (int y = row.Key; footprint.Contains(new Vector2I(x, y)); y--) count++;
                    return count;
                });
                // Large front elevations need enough owned footprint depth behind them.
                int height = Math.Min(targetHeight, Math.Max(20, depth * Tile - 16));
                int bottom = (row.Key + 1) * Tile;
                int top = bottom - height;
                int frontageWidth = (right - left + 1) * Tile;
                for (int py = top; py < bottom; py++)
                for (int px = left * Tile; px < (right + 1) * Tile; px++)
                {
                    if (!footprint.Contains(new Vector2I(px / Tile, py / Tile))) continue;
                    int relativeY = py - top;
                    Color color = SampleNative(wall, px, py, fallback);
                    float light = relativeY < 3 ? .58f : relativeY > height - 4 ? .68f : .94f;
                    color = Shade(color, light);
                    if (wallKey == "wall_stone")
                    {
                        if (relativeY % 9 == 0 || (px - left * Tile) % 19 == 0) color = color.Darkened(.26f);
                        if (relativeY % 9 == 1) color = color.Lightened(.12f);
                    }
                    else if (wallKey == "wall_timber")
                    {
                        int beamX = (px - left * Tile + 3) % 20;
                        if (beamX < 3 || relativeY < 3) color = color.Darkened(.34f);
                        else if (beamX == 3) color = color.Lightened(.14f);
                    }
                    else if (relativeY % 7 == 0) color = color.Darkened(.10f);
                    Set(canvas, px, py, color);
                }

                // Cast-shadow eave and a warm top highlight give the tall wall a readable cap.
                for (int px = left * Tile; px < (right + 1) * Tile; px++)
                {
                    if (footprint.Contains(new Vector2I(px / Tile, top / Tile)))
                    {
                        Set(canvas, px, top, new Color("#3e382f"));
                        if (top + 1 < bottom && footprint.Contains(new Vector2I(px / Tile, (top + 1) / Tile)))
                            Set(canvas, px, top + 1, fallback.Lightened(.22f));
                    }
                }

                // Taller civic and commercial faces receive a couple of large, aligned openings.
                if (height >= 40 && window != null)
                {
                    int count = frontageWidth >= 96 ? 2 : 1;
                    for (int i = 0; i < count; i++)
                    {
                        int center = left * Tile + frontageWidth * (i + 1) / (count + 1);
                        int anchorY = top + Math.Min(height - 7, Math.Max(20, height / 2 + 8));
                        Image sprite = flowerWindow != null && i == 0 ? flowerWindow : window;
                        if (center - 13 >= left * Tile && center + 13 <= (right + 1) * Tile)
                            BlitFitClipped(canvas, sprite, footprint, center, anchorY, 24, 20, centered: true);
                    }
                }
            }
        }
    }

    private static int LongestRun(HashSet<Vector2I> footprint, bool horizontal)
    {
        int longest = 0;
        foreach (var cell in footprint)
        {
            int count = 1;
            Vector2I step = horizontal ? Vector2I.Right : Vector2I.Down;
            for (Vector2I next = cell + step; footprint.Contains(next); next += step) count++;
            longest = Math.Max(longest, count);
        }
        return longest;
    }

    private static void DrawRoofTrim(Image canvas, Layout.Building building, HashSet<Vector2I> footprint,
        Image? dormer, Image? turret, Image? crossGable)
    {
        Image? choice = building.Use switch
        {
            Layout.BuildingUse.Hall or Layout.BuildingUse.Guardhouse => turret,
            Layout.BuildingUse.Shop or Layout.BuildingUse.Inn => crossGable ?? dormer,
            Layout.BuildingUse.Workshop or Layout.BuildingUse.Storehouse => dormer ?? crossGable,
            _ => dormer,
        };
        if (choice == null) return;
        Vector2I? topLeft = FindSolidRect(footprint, 2, 2, building.Entrance.DoorCell);
        if (topLeft is { } area)
        {
            // Large trim has a reserved 2×2 cell window. Its sprite keeps its
            // source aspect and is cropped only by the building footprint.
            BlitFitClipped(canvas, choice, footprint, area.X * Tile + Tile,
                (area.Y + 2) * Tile, 64, 59, centered: true);
            return;
        }
        Vector2I? tallBay = choice == turret ? FindSolidRect(footprint, 1, 2, building.Entrance.DoorCell) : null;
        if (tallBay is { } vertical)
        {
            BlitFitClipped(canvas, choice, footprint, vertical.X * Tile + Tile / 2,
                (vertical.Y + 2) * Tile, 24, 42, centered: true);
            return;
        }
        // Small lots only receive a proportional dormer module that fits within
        // a single roof cell; tower and cross gable assets wait for clear space.
        if (choice == turret || choice == crossGable) return;
        var roofCells = footprint.Where(c => footprint.Contains(c + Vector2I.Down))
            .OrderBy(c => Math.Abs(c.X - building.Entrance.DoorCell.X)
                + Math.Abs(c.Y - building.Entrance.DoorCell.Y)).ThenBy(c => c.Y).ToArray();
        if (roofCells.Length == 0) return;
        var cell = roofCells[0];
        BlitFitClipped(canvas, choice, footprint, cell.X * Tile + Tile / 2,
            (cell.Y + 1) * Tile, 28, 22, centered: true);
    }

    private static Vector2I? FindSolidRect(HashSet<Vector2I> footprint, int width, int height, Vector2I toward)
    {
        return footprint.Where(cell => Enumerable.Range(0, width).All(dx => Enumerable.Range(0, height)
                .All(dy => footprint.Contains(cell + new Vector2I(dx, dy)))))
            .OrderBy(cell => Math.Abs(cell.X - toward.X) + Math.Abs(cell.Y - toward.Y))
            .ThenBy(cell => cell.Y).ThenBy(cell => cell.X)
            .Select(cell => (Vector2I?)cell).FirstOrDefault();
    }

    private static string RoofKey(Layout.Building building, int seed)
    {
        int variant = (int)((uint)(seed ^ StableHash(building.Id)) % 5);
        return building.District switch
        {
            Layout.District.Civic => variant == 0 ? "roof_terracotta" : "roof_slate",
            Layout.District.Craft => variant < 2 ? "roof_shingle" : "roof_slate",
            Layout.District.Market => variant == 0 ? "roof_slate" : "roof_terracotta",
            _ => variant < 2 ? "roof_slate" : "roof_shingle",
        };
    }
    private static string WallKey(Layout.Building building) => building.Use switch
    {
        Layout.BuildingUse.Hall or Layout.BuildingUse.Shrine or Layout.BuildingUse.Guardhouse => "wall_stone",
        Layout.BuildingUse.Workshop or Layout.BuildingUse.Storehouse or Layout.BuildingUse.Inn => "wall_timber",
        _ => building.District == Layout.District.Craft ? "wall_stone" : "wall_plaster",
    };
    private static Color RoofColor(string key) => key switch
    {
        "roof_terracotta" => new Color("#a95842"), "roof_shingle" => new Color("#69594b"), _ => new Color("#586878"),
    };
    private static Color WallColor(string key) => key switch
    {
        "wall_timber" => new Color("#76553a"), "wall_stone" => new Color("#8a8174"), _ => new Color("#c4b697"),
    };
    private static int StableHash(string value)
    {
        unchecked
        {
            int hash = 17;
            foreach (char c in value) hash = hash * 31 + c;
            return hash;
        }
    }
    private static Image? Find(IReadOnlyDictionary<string, Image> textures, string key) =>
        textures.TryGetValue(key, out var image) && image != null && !image.IsEmpty() ? image : null;

    private static Color SampleNative(Image? source, int x, int y, Color fallback)
    {
        if (source == null || source.IsEmpty()) return fallback;
        int sx = ((x % source.GetWidth()) + source.GetWidth()) % source.GetWidth();
        int sy = ((y % source.GetHeight()) + source.GetHeight()) % source.GetHeight();
        Color color = source.GetPixel(sx, sy);
        if (color.A < .05f) return fallback;
        return color.A >= .99f ? color : new Color(
            color.R * color.A + fallback.R * (1 - color.A),
            color.G * color.A + fallback.G * (1 - color.A),
            color.B * color.A + fallback.B * (1 - color.A), 1);
    }
    private static void BlitFit(Image canvas, Image source, int anchorX, int anchorY, int maxWidth, int maxHeight, bool centered = false)
    {
        if (source.IsEmpty()) return;
        float scale = Math.Min(maxWidth / (float)source.GetWidth(), maxHeight / (float)source.GetHeight());
        int width = Math.Max(1, Mathf.RoundToInt(source.GetWidth() * scale));
        int height = Math.Max(1, Mathf.RoundToInt(source.GetHeight() * scale));
        int x0 = centered ? anchorX - width / 2 : anchorX;
        int y0 = anchorY - height;
        for (int py = 0; py < height; py++) for (int px = 0; px < width; px++)
        {
            int dx = x0 + px, dy = y0 + py;
            if (dx < 0 || dy < 0 || dx >= canvas.GetWidth() || dy >= canvas.GetHeight()) continue;
            Color c = source.GetPixel(px * source.GetWidth() / width, py * source.GetHeight() / height);
            if (c.A > .05f) Blend(canvas, dx, dy, c);
        }
    }
    private static void BlitFitClipped(Image canvas, Image source, HashSet<Vector2I> footprint,
        int anchorX, int anchorY, int maxWidth, int maxHeight, bool centered = false)
    {
        if (source.IsEmpty()) return;
        float scale = Math.Min(maxWidth / (float)source.GetWidth(), maxHeight / (float)source.GetHeight());
        int width = Math.Max(1, Mathf.RoundToInt(source.GetWidth() * scale));
        int height = Math.Max(1, Mathf.RoundToInt(source.GetHeight() * scale));
        int x0 = centered ? anchorX - width / 2 : anchorX;
        int y0 = anchorY - height;
        for (int py = 0; py < height; py++) for (int px = 0; px < width; px++)
        {
            int dx = x0 + px, dy = y0 + py;
            if (dx < 0 || dy < 0 || dx >= canvas.GetWidth() || dy >= canvas.GetHeight()
                || !footprint.Contains(new Vector2I(dx / Tile, dy / Tile))) continue;
            Color c = source.GetPixel(px * source.GetWidth() / width, py * source.GetHeight() / height);
            if (c.A > .05f) Blend(canvas, dx, dy, c);
        }
    }
    private static void DrawThreshold(Image canvas, int x, int y, int offsetX, int offsetY, bool north, bool south, bool east, bool west)
    {
        int px = x + offsetX, py = y + offsetY;
        Color stone = new("#b49c78"), shade = new("#665846");
        for (int step = 0; step < 3; step++)
            for (int across = -5; across <= 5; across++)
            {
                int sx = px + (east ? step : west ? -step : across);
                int sy = py + (north ? -step : south ? step : across);
                if (sx >= x && sx < x + Tile && sy >= y && sy < y + Tile)
                    Set(canvas, sx, sy, step == 0 ? shade : stone.Darkened(step * .12f));
            }
    }
    private static Color Shade(Color color, float factor) => new(
        Mathf.Clamp(color.R * factor, 0, 1), Mathf.Clamp(color.G * factor, 0, 1), Mathf.Clamp(color.B * factor, 0, 1), color.A);
    private static void Set(Image image, int x, int y, Color color)
    {
        if (x >= 0 && y >= 0 && x < image.GetWidth() && y < image.GetHeight()) image.SetPixel(x, y, color);
    }
    private static void Blend(Image image, int x, int y, Color source)
    {
        if (x < 0 || y < 0 || x >= image.GetWidth() || y >= image.GetHeight()) return;
        Color dest = image.GetPixel(x, y);
        image.SetPixel(x, y, new Color(source.R * source.A + dest.R * (1 - source.A), source.G * source.A + dest.G * (1 - source.A), source.B * source.A + dest.B * (1 - source.A), 1));
    }
}
