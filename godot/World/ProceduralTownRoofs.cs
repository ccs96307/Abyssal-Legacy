using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

/// <summary>Projects pitched roof planes from the outline of the occupied building footprint.</summary>
internal static class ProceduralTownRoofs
{
    private const int Tile = ProceduralTownExperiment.TilePixels;
    private readonly record struct RoofWing(int X, int Y, int Width, int Depth, bool Hipped,
        bool FrontCrossGable, int SupportX, int SupportY, int SupportWidth, int SupportDepth);

    internal static void Paint(Image canvas, TownStructure structure, Vector2I origin, int wallHeight,
        TownBuildingMaterials materials, bool massingOnly = false)
    {
        int left = structure.Cells.Min(cell => cell.X) * Tile;
        int top = structure.Cells.Min(cell => cell.Y) * Tile;
        int width = (structure.Cells.Max(cell => cell.X) + 1) * Tile - left;
        int depth = (structure.Cells.Max(cell => cell.Y) + 1) * Tile - top;
        int offsetX = left - origin.X, offsetY = top - origin.Y - wallHeight;
        // Partition joined plans into their broadest rectangular wings. Each wing
        // gets a single, stable ridge; this keeps an L or T plan from becoming a
        // concentric, pyramidal roof with texture direction changing at every pixel.
        int stride = width + 2;
        int[] distances = new int[stride * (depth + 2)];
        int[] wingAtPixel = new int[width * depth];
        bool[] roofValley = new bool[width * depth];
        bool[] axisEastWestAtPixel = new bool[width * depth];
        int cellsWide = width / Tile, cellsDeep = depth / Tile;
        // Pitch is a constant rise/run ratio, so broad roofs keep a real ridge
        // instead of flattening into oversized centre plateaus.
        float pitch = structure.LowWing ? .25f
            : structure.Civic ? .28f : structure.RoofMaterial == "shingle" ? .24f : .27f;
        int Lift(int level) => Mathf.RoundToInt(Math.Max(level - 1, 0) * pitch);
        bool[] occupiedCells = new bool[cellsWide * cellsDeep];
        var wings = new List<RoofWing>();
        foreach (var cell in structure.Cells)
        {
            occupiedCells[(cell.Y - top / Tile) * cellsWide + cell.X - left / Tile] = true;
        }
        bool[] assigned = new bool[occupiedCells.Length];
        Vector2I lowWingJoin = structure.HigherWall;
        for (int y0 = 0; y0 < cellsDeep; y0++)
        for (int x0 = 0; x0 < cellsWide; x0++)
        {
            int start = y0 * cellsWide + x0;
            if (!occupiedCells[start] || assigned[start]) continue;
            int bestW = 1, bestH = 1, bestArea = 1;
            int commonWidth = cellsWide - x0;
            for (int h = 1; y0 + h <= cellsDeep; h++)
            {
                int rowWidth = 0;
                while (rowWidth < commonWidth && occupiedCells[(y0 + h - 1) * cellsWide + x0 + rowWidth]
                    && !assigned[(y0 + h - 1) * cellsWide + x0 + rowWidth]) rowWidth++;
                commonWidth = Math.Min(commonWidth, rowWidth);
                if (commonWidth == 0) break;
                int area = commonWidth * h;
                if (area > bestArea) (bestW, bestH, bestArea) = (commonWidth, h, area);
            }
            bool shapeHasExposedWings = structure.Building.Shape is Layout.FootprintShape.L or Layout.FootprintShape.U;
            bool frontCrossGable = !structure.LowWing && !structure.HasLowWing
                && (shapeHasExposedWings || structure.Style % 6 == 0) && bestW >= 2 && bestH >= 2
                && y0 + bestH == cellsDeep;
            AddWing(x0, y0, bestW, bestH, frontCrossGable);
            for (int yy = y0; yy < y0 + bestH; yy++)
            for (int xx = x0; xx < x0 + bestW; xx++)
            {
                assigned[yy * cellsWide + xx] = true;
            }

            void AddWing(int wx, int wy, int ww, int wh, bool crossGable)
            {
                int wingWidth = ww * Tile, wingDepth = wh * Tile;
                int wingIndex = wings.Count;
                bool hipped = !crossGable && !structure.HasLowWing && !structure.LowWing
                    && structure.Building.Shape == Layout.FootprintShape.Rectangle
                    && Math.Min(ww, wh) >= 2 && !structure.Civic
                    && ww == wh && (structure.Style + wingIndex) % 3 == 0;
                int sx = wx, sy = wy, sw = ww, sd = wh;
                bool expanded;
                do
                {
                    expanded = false;
                    if (CanExpandLeft(sx, sy, sd)) { sx--; sw++; expanded = true; }
                    if (CanExpandRight(sx, sy, sw, sd)) { sw++; expanded = true; }
                    if (CanExpandUp(sx, sy, sw)) { sy--; sd++; expanded = true; }
                    if (CanExpandDown(sy, sx, sw, sd)) { sd++; expanded = true; }
                } while (expanded);
                wings.Add(new RoofWing(wx, wy, ww, wh, hipped, crossGable, sx, sy, sw, sd));

                bool CanExpandLeft(int x, int y, int h)
                {
                    if (x <= 0) return false;
                    for (int row = y; row < y + h; row++)
                        if (!occupiedCells[row * cellsWide + x - 1]) return false;
                    return true;
                }
                bool CanExpandRight(int x, int y, int w, int h)
                {
                    if (x + w >= cellsWide) return false;
                    for (int row = y; row < y + h; row++)
                        if (!occupiedCells[row * cellsWide + x + w]) return false;
                    return true;
                }
                bool CanExpandUp(int x, int y, int w)
                {
                    if (y <= 0) return false;
                    for (int col = x; col < x + w; col++)
                        if (!occupiedCells[(y - 1) * cellsWide + col]) return false;
                    return true;
                }
                bool CanExpandDown(int y, int x, int w, int h)
                {
                    if (y + h >= cellsDeep) return false;
                    for (int col = x; col < x + w; col++)
                        if (!occupiedCells[(y + h) * cellsWide + col]) return false;
                    return true;
                }
            }
        }

        // Adjacent gables grow rectangular support planes into their connected
        // spine. The court remains empty because support growth is clipped to the
        // true occupied plan. Where two supports overlap, the higher plane owns
        // the roof pixel; equal heights form a continuous water valley seam.
        for (int wingIndex = 0; wingIndex < wings.Count; wingIndex++)
        {
            RoofWing wing = wings[wingIndex];
            int supportWidth = wing.SupportWidth * Tile, supportDepth = wing.SupportDepth * Tile;
            bool ridgeEastWest = wing.Width >= wing.Depth && !wing.FrontCrossGable;
            for (int py = wing.SupportY * Tile + 1; py < wing.SupportY * Tile + 1 + supportDepth; py++)
            for (int px = wing.SupportX * Tile + 1; px < wing.SupportX * Tile + 1 + supportWidth; px++)
            {
                if (!occupiedCells[(py - 1) / Tile * cellsWide + (px - 1) / Tile]) continue;
                int localX = px - (wing.SupportX * Tile + 1);
                int localY = py - (wing.SupportY * Tile + 1);
                int across = structure.LowWing
                    ? lowWingJoin.X < 0 ? supportWidth - localX
                        : lowWingJoin.X > 0 ? localX + 1
                        : lowWingJoin.Y < 0 ? supportDepth - localY
                        : localY + 1
                    : ridgeEastWest ? Math.Min(localY, supportDepth - 1 - localY)
                        : Math.Min(localX, supportWidth - 1 - localX);
                if (wing.Hipped)
                {
                    int end = ridgeEastWest ? Math.Min(localX + 1, supportWidth - localX)
                        : Math.Min(localY + 1, supportDepth - localY);
                    across = Math.Min(across, end * 3 / 2);
                }
                int level = across + 1;
                int pixelIndex = (py - 1) * width + px - 1;
                int mapIndex = py * stride + px;
                int oldLevel = distances[mapIndex];
                if (level > oldLevel)
                {
                    distances[mapIndex] = level;
                    wingAtPixel[pixelIndex] = wingIndex;
                    axisEastWestAtPixel[pixelIndex] = ridgeEastWest;
                    roofValley[pixelIndex] = false;
                }
                else if (level == oldLevel)
                {
                    RoofWing owner = wings[wingAtPixel[pixelIndex]];
                    // Equal, parallel pitches are a coincident plane, not a
                    // valley. Reserve the dark seam for intersecting pitch axes.
                    if (axisEastWestAtPixel[pixelIndex] != ridgeEastWest)
                        roofValley[pixelIndex] = true;
                    if (wing.Width * wing.Depth > owner.Width * owner.Depth)
                    {
                        distances[mapIndex] = level;
                        wingAtPixel[pixelIndex] = wingIndex;
                        axisEastWestAtPixel[pixelIndex] = ridgeEastWest;
                    }
                }
            }
        }

        Image? material = materials.Get(structure.RoofFinish);
        Image? gable = materials.Get(structure.WallFinish);
        Image? cap = materials.Get("ridge_" + structure.RoofMaterial);
        Image? eave = materials.Get("beam");
        // A wing whose ridge runs toward the street ends in a true gable at its
        // south edge. Fill the triangle with wall material before roofs are
        // painted back-to-front so rear gables naturally disappear behind wings.
        if (!structure.LowWing)
            PaintSouthGables(canvas, gable,
                materials.Get(structure.WallMaterial == "timber" ? "gable_timbers_carved" : "gable_rose"),
                occupiedCells, wings, cellsWide,
                offsetX, offsetY, Lift, massingOnly);
        else
            PaintLowWingEdgeWalls(canvas, gable, distances, stride, wingAtPixel, wings,
                width, depth, offsetX, offsetY, Lift, structure.Style, massingOnly);

        float tint = structure.Style / 11f;
        Color glaze = structure.RoofMaterial switch
        {
            "slate" => new Color(1f - .14f * tint, 1f + .04f * tint, 1f + .13f * tint),
            "terracotta" => new Color(1f, 1f + .14f * tint, 1f + .18f * tint),
            _ => new Color(1f - .06f * tint, 1f + .07f * tint, 1f),
        };
        for (int y = 1; y <= depth; y++)
        for (int x = 1; x <= width; x++)
        {
            int i = y * stride + x;
            int level = distances[i];
            if (level == 0) continue;
            int dx = distances[i + 1] - distances[i - 1], dy = distances[i + stride] - distances[i - stride];
            RoofWing wing = wings[wingAtPixel[(y - 1) * width + x - 1]];
            int sx = offsetX + x - 1, sy = offsetY + y - 1 - Lift(level);
            int previous = distances[i - stride];
            int first = previous == 0 ? sy
                : Math.Min(sy, offsetY + y - 1 - Lift(previous));
            int localX = x - 1 - wing.SupportX * Tile, localY = y - 1 - wing.SupportY * Tile;
            int supportWidth = wing.SupportWidth * Tile, supportDepth = wing.SupportDepth * Tile;
            // Shingles keep their downhill overlap and horizontal exposure. Shear
            // side pitches in projection instead of turning the shingles on end.
            bool sidePitch = Math.Abs(dx) > Math.Abs(dy);
            int u = localX + structure.Style * 13;
            int v = localY + (sidePitch ? Lift(level) / 2 : 0);
            float light = sidePitch ? (dx < 0 ? .88f : 1.04f) : (dy < 0 ? 1.04f : .90f);
            var source = Sample(material, u, v, new Color("#62685e"));
            if (structure.LowWing)
            {
                int span = lowWingJoin.X != 0 ? supportWidth : supportDepth;
                int distanceToWall = span - level + 1;
                light *= .76f + .24f * Math.Clamp(distanceToWall / 17f, 0f, 1f);
            }
            Color color;
            if (massingOnly)
                color = (sidePitch ? dx >= 0 : dy < 0)
                    ? TownMassingPalette.RoofLight : TownMassingPalette.RoofShade;
            else
                color = Light(source * glaze, light);
            // The unbroken dark verge and shadows below the ridge make the planes
            // read at the same zoom as the adventurer.
            if (!massingOnly && level == 1) color = Light(color, .84f);
            else if (!massingOnly && level == 2) color = Light(color, .93f);
            bool ridgeEastWest = wing.Width >= wing.Depth && !wing.FrontCrossGable;
            int sideDistance = ridgeEastWest ? Math.Min(localY, supportDepth - 1 - localY)
                : Math.Min(localX, supportWidth - 1 - localX);
            int endDistance = ridgeEastWest ? Math.Min(localX, supportWidth - 1 - localX)
                : Math.Min(localY, supportDepth - 1 - localY);
            int centerDistance = ridgeEastWest ? Math.Abs(2 * localY + 1 - supportDepth)
                : Math.Abs(2 * localX + 1 - supportWidth);
            int hipDistance = wing.Hipped ? Math.Abs(2 * sideDistance - 3 * endDistance) : int.MaxValue;
            int seam = structure.LowWing ? int.MaxValue
                : level == sideDistance + 1 ? Math.Min(centerDistance, hipDistance) : hipDistance;
            if (seam <= 7)
            {
                int along = ridgeEastWest ? localX : localY;
                if (massingOnly) color = TownMassingPalette.Ridge;
                else
                {
                    Color coping = Sample(cap, along, 3 + seam, color);
                    if (coping.A > .9f) color = Light(coping, seam < 3 ? 1.17f : .89f);
                }
            }
            // Where the greedy plan decomposition joins two roof wings, draw a
            // narrow, continuous valley seam. This makes the structural
            // intersection legible at normal zoom instead of reading as a
            // texture change across one enormous plane.
            int wingIndex = wingAtPixel[(y - 1) * width + x - 1];
            bool valley = roofValley[(y - 1) * width + x - 1];
            bool joinsWing = x < width && distances[i + 1] > 0
                && wingAtPixel[(y - 1) * width + x] != wingIndex
                && axisEastWestAtPixel[(y - 1) * width + x] != axisEastWestAtPixel[(y - 1) * width + x - 1]
                || y < depth && distances[i + stride] > 0
                && wingAtPixel[y * width + x - 1] != wingIndex
                && axisEastWestAtPixel[y * width + x - 1] != axisEastWestAtPixel[(y - 1) * width + x - 1];
            if (valley) color = massingOnly ? TownMassingPalette.Shadow : Light(color, .50f);
            else if (joinsWing) color = massingOnly ? TownMassingPalette.Shadow : Light(color, .56f);
            else if (massingOnly && (x > 1 && wingAtPixel[(y - 1) * width + x - 2] != wingIndex
                || y > 1 && wingAtPixel[(y - 2) * width + x - 1] != wingIndex))
                color = TownMassingPalette.Shadow;
            for (int screenY = first; screenY <= sy; screenY++) Put(canvas, sx, screenY, color);

            bool southEave = distances[i + stride] == 0;
            bool westEave = distances[i - 1] == 0;
            bool eastEave = distances[i + 1] == 0;
            if (southEave)
            {
                for (int trim = 0; trim < 7; trim++)
                {
                    Color edge = massingOnly ? TownMassingPalette.Shadow
                        : Sample(eave, x, trim + 2, new Color("#72543b"));
                    if (edge.A == 0) edge = new Color("#72543b");
                    Put(canvas, sx, sy + trim, massingOnly ? edge : Light(edge, trim < 2 ? 1.06f : .86f));
                }
            }
            else if (westEave || eastEave)
            {
                Put(canvas, sx, sy + 1, massingOnly ? TownMassingPalette.Shadow : new Color("#3e302b"));
            }

        }

        if (!massingOnly)
            StampFeatures(canvas, structure, materials, distances, stride, wings, offsetX, offsetY, Lift);
    }

    private static void PaintSouthGables(Image canvas, Image? wall, Image? pediment,
        bool[] occupied, IReadOnlyList<RoofWing> wings, int cellsWide, int offsetX, int offsetY,
        Func<int, int> lift, bool massingOnly)
    {
        foreach (RoofWing wing in wings)
        {
            int wingWidth = wing.Width * Tile;
            int southCellY = wing.Y + wing.Depth - 1;
            // A vertical ridge ends in a gable on every exposed south run,
            // including inner recesses and wings joined behind the frontage.
            if (wing.Hipped || (wing.Width >= wing.Depth && !wing.FrontCrossGable)) continue;
            int dx = 0;
            while (dx < wingWidth)
            {
                int cellX = wing.X + dx / Tile;
                if (southCellY + 1 < occupied.Length / cellsWide
                    && occupied[(southCellY + 1) * cellsWide + cellX])
                {
                    dx = Math.Min(wingWidth, (cellX - wing.X + 1) * Tile);
                    continue;
                }
                int runStart = dx;
                while (dx < wingWidth)
                {
                    cellX = wing.X + dx / Tile;
                    if (southCellY + 1 < occupied.Length / cellsWide
                        && occupied[(southCellY + 1) * cellsWide + cellX]) break;
                    dx++;
                }
            PaintGableRun(canvas, wall, pediment, wing, runStart, dx - 1, wingWidth,
                    offsetX, offsetY, lift, massingOnly);
            }
        }
    }

    private static void PaintLowWingEdgeWalls(Image canvas, Image? wall, int[] distances, int stride,
        int[] wingAtPixel, IReadOnlyList<RoofWing> wings, int width, int depth, int offsetX, int offsetY,
        Func<int, int> lift, int style, bool massingOnly)
    {
        // A mono-pitch roof floats above the wall along its exposed edges. Fill
        // that projected wedge before the shingles are drawn so the ground can
        // never show through beneath the sloping eave.
        for (int y = 1; y <= depth; y++)
        for (int x = 1; x <= width; x++)
        {
            int i = y * stride + x;
            int level = distances[i];
            if (level == 0) continue;
            if (distances[i - 1] > 0 && distances[i + 1] > 0
                && distances[i - stride] > 0 && distances[i + stride] > 0) continue;

            RoofWing wing = wings[wingAtPixel[(y - 1) * width + x - 1]];
            int wallBase = offsetY + y - 1;
            int roofEdge = wallBase - lift(level);
            int localX = x - 1 - wing.SupportX * Tile;
            int localY = y - 1 - wing.SupportY * Tile;
            for (int py = roofEdge + 1; py <= wallBase; py++)
            {
                Color color = massingOnly ? TownMassingPalette.Side : Sample(wall, localX * 2 + style * 3,
                    localY * 2 + (py - roofEdge) * 2, new Color("#b8a681"));
                if (color.A <= 0) color = new Color("#b8a681");
                Put(canvas, offsetX + x - 1, py, color);
            }
        }
    }

    private static void PaintGableRun(Image canvas, Image? wall, Image? pediment, RoofWing wing, int runStart,
        int runEnd, int wingWidth, int offsetX, int offsetY, Func<int, int> lift, bool massingOnly)
    {
        int baseY = (wing.Y + wing.Depth) * Tile - 1;
        for (int dx = runStart; dx <= runEnd; dx++)
        {
            int across = Math.Min(dx, wingWidth - 1 - dx);
            int top = baseY - lift(across + 1);
            int x = offsetX + wing.X * Tile + dx;
            for (int y = top; y <= baseY; y++)
            {
                Color color = massingOnly ? TownMassingPalette.Wall
                    : Sample(wall, dx * 2, (y - top) * 2, new Color("#c0a77d"));
                if (color.A <= 0) color = new Color("#c0a77d");
                Put(canvas, x, offsetY + y, massingOnly ? color : Light(color, .94f));
            }
        }

        if (!massingOnly && pediment is not null && runStart == 0 && runEnd + 1 == wingWidth && wingWidth >= 85)
        {
            int height = lift(wingWidth / 2) - 3;
            // This module is a carved pediment inside the gable field. Preserve
            // its authored proportions instead of flattening the art to the
            // full 2:1 roof triangle.
            int width = Math.Min(wingWidth - 10,
                Mathf.RoundToInt(height * pediment.GetWidth() / (float)pediment.GetHeight()));
            using var panel = (Image)pediment.Duplicate();
            panel.Resize(width, height, Image.Interpolation.Nearest);
            Stamp(canvas, panel, offsetX + wing.X * Tile + wingWidth / 2, offsetY + baseY - 1);
        }

        // Bargeboards trace the full ridge-end profile; the sill is limited to
        // this exposed run so open courts and adjoining wings keep their edges.
        for (int dx = runStart; dx <= runEnd; dx++)
        {
            int rise = lift(Math.Min(dx, wingWidth - 1 - dx) + 1);
            int px = offsetX + wing.X * Tile + dx;
            Color barge = massingOnly ? TownMassingPalette.Ridge : new Color("#593e2c");
            Put(canvas, px, offsetY + baseY - rise, barge);
            Put(canvas, px, offsetY + baseY, massingOnly ? TownMassingPalette.Shadow : new Color("#5b402e"));
        }
    }

    private static void StampFeatures(Image canvas, TownStructure structure, TownBuildingMaterials materials,
        int[] distances, int stride, List<RoofWing> wings, int offsetX, int offsetY, Func<int, int> lift)
    {
        // The lowered attachment is a simple lean-to plane. Keep the primary
        // mass as the single source of rooftop furniture and silhouettes.
        if (structure.LowWing) return;
        var use = structure.Building.Use;
        var primary = wings.MaxBy(w => w.Width * w.Depth);
        // Fit accessories independently on each wing; a bounding-box midpoint can
        // lie in a courtyard. Paint farther roofs' furniture first.
        foreach (var wing in wings.OrderBy(w => w.Y + w.Depth))
        {
            int w = wing.Width * Tile, d = wing.Depth * Tile;
            if (w < 55 || d < 55) continue;
            bool main = wing == primary;
            string? feature = (use, main) switch
            {
                (Layout.BuildingUse.Hall, true) => "guild_clock",
                (Layout.BuildingUse.Shrine, true) => "chapel_belfry",
                (Layout.BuildingUse.Guardhouse, true) => "corner_turret",
                (Layout.BuildingUse.Inn, true) => "long_clerestory",
                (Layout.BuildingUse.Shop, true) => "shop_crossgable",
                (Layout.BuildingUse.Storehouse or Layout.BuildingUse.Workshop, true) => "slate_lucarne",
                _ when structure.Style % 4 == 0 => null,
                _ => (structure.Style + wing.X) % 2 == 0 ? "slate_lucarne" : "dormer",
            };
            if (feature is not null && materials.Get(feature) is { } part && w >= part.GetWidth() + 8)
            {
                // Roof furniture sits uphill from the eaves. Long clerestories
                // are scaled down so they read as dormers, not a second storey
                // laid across the front pitch.
                using var fitted = (Image)part.Duplicate();
                int featureWidth = Math.Max(1, part.GetWidth() * 3 / 4);
                int featureHeight = Math.Max(1, part.GetHeight() * 3 / 4);
                fitted.Resize(featureWidth, featureHeight, Image.Interpolation.Nearest);
                int uphill = feature == "long_clerestory" ? d / 2 : d - Math.Min(d / 2, 48);
                Place(fitted, w / 2, uphill);
            }
            if (main && w >= 86 && materials.Get(use == Layout.BuildingUse.Workshop
                    || structure.Style % 4 == 0 ? "stack_pots" : "chimney") is { } chimney)
                Place(chimney, w * (structure.Style % 2 == 0 ? 3 : 1) / 4, d / 3);

            void Place(Image part, int localX, int localY)
            {
                int px = wing.X * Tile + localX, py = wing.Y * Tile + localY;
                py = Math.Clamp(py, wing.Y * Tile + 1, (wing.Y + wing.Depth) * Tile - 2);
                int x = offsetX + px, y = offsetY + py - lift(distances[(py + 1) * stride + px + 1]);
                PaintChimneyShadow(canvas, x + 3, y);
                Stamp(canvas, part, x, y);
            }
        }
    }

    private static void Stamp(Image canvas, Image? part, int x, int baseline)
    {
        if (part is null || baseline <= 0) return;
        Vector2I size = part.GetSize();
        canvas.BlendRect(part, new Rect2I(Vector2I.Zero, size), new Vector2I(x - size.X / 2, baseline - size.Y));
    }

    private static void PaintChimneyShadow(Image canvas, int centerX, int centerY)
    {
        for (int y = -3; y <= 3; y++)
        for (int x = -8; x <= 8; x++)
        {
            if (x * x * 9 + y * y * 64 > 64 * 9) continue;
            int px = centerX + x, py = centerY + y;
            if ((uint)px >= (uint)canvas.GetWidth() || (uint)py >= (uint)canvas.GetHeight()) continue;
            Color roof = canvas.GetPixel(px, py);
            canvas.SetPixel(px, py, roof.Lerp(new Color("#211e1a"), .48f));
        }
    }

    private static Color Sample(Image? material, int x, int y, Color fallback) =>
        material is null ? fallback : material.GetPixel(Mathf.PosMod(x, material.GetWidth()),
            Mathf.PosMod(y, material.GetHeight()));

    private static Color Light(Color color, float brightness) => new(
        Mathf.Clamp(color.R * brightness, 0f, 1f), Mathf.Clamp(color.G * brightness, 0f, 1f),
        Mathf.Clamp(color.B * brightness, 0f, 1f), color.A);

    private static void Put(Image canvas, int x, int y, Color pixel)
    {
        if ((uint)x < (uint)canvas.GetWidth() && (uint)y < (uint)canvas.GetHeight())
            canvas.SetPixel(x, y, pixel);
    }
}
