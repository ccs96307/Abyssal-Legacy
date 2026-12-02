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
    private readonly record struct RoofWing(int X, int Y, int Width, int Depth, bool Hipped);

    internal static void Paint(Image canvas, TownStructure structure, Vector2I origin, int wallHeight,
        TownBuildingMaterials materials)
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
        int cellsWide = width / Tile, cellsDeep = depth / Tile;
        bool[] occupiedCells = new bool[cellsWide * cellsDeep];
        var wings = new List<RoofWing>();
        foreach (var cell in structure.Cells)
        {
            occupiedCells[(cell.Y - top / Tile) * cellsWide + cell.X - left / Tile] = true;
        }
        bool[] assigned = new bool[occupiedCells.Length];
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
            int wingX = x0 * Tile + 1, wingY = y0 * Tile + 1;
            int wingWidth = bestW * Tile, wingDepth = bestH * Tile;
            int wingIndex = wings.Count;
            bool hipped = Math.Min(bestW, bestH) >= 2
                && (structure.Civic || bestW == bestH || (structure.Style + wingIndex) % 3 != 0);
            wings.Add(new RoofWing(x0, y0, bestW, bestH, hipped));
            for (int yy = y0; yy < y0 + bestH; yy++)
            for (int xx = x0; xx < x0 + bestW; xx++)
            {
                assigned[yy * cellsWide + xx] = true;
            }
            for (int py = wingY; py < wingY + wingDepth; py++)
            for (int px = wingX; px < wingX + wingWidth; px++)
            {
                int across = wingWidth >= wingDepth ? Math.Min(py - wingY, wingY + wingDepth - 1 - py)
                    : Math.Min(px - wingX, wingX + wingWidth - 1 - px);
                if (hipped)
                {
                    int end = wingWidth >= wingDepth ? Math.Min(px - wingX, wingX + wingWidth - 1 - px)
                        : Math.Min(py - wingY, wingY + wingDepth - 1 - py);
                    across = Math.Min(across, end * 3 / 2);
                }
                // px and py are already one-based interior coordinates; the
                // padding is represented by the array index, not added again.
                distances[py * stride + px] = across + 1;
                wingAtPixel[(py - 1) * width + px - 1] = wingIndex;
            }
        }

        Image? material = materials.Get(structure.RoofMaterial);
        Image? gable = materials.Get(structure.WallMaterial);
        Image? cap = materials.Get("ridge_" + structure.RoofMaterial);
        Image? eave = materials.Get("beam");
        float pitch = structure.Civic ? .48f : structure.RoofMaterial == "shingle" ? .38f : .43f;
        int Lift(int level) => Math.Min(48, Mathf.RoundToInt(Math.Max(level - 1, 0) * pitch));

        // A wing whose ridge runs toward the street ends in a true gable at its
        // south edge. Fill the triangle with wall material before roofs are
        // painted back-to-front so rear gables naturally disappear behind wings.
        PaintSouthGables(canvas, gable, materials.Get("gable_rose"), occupiedCells, wings, cellsWide,
            offsetX, offsetY, Lift);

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
            int sx = offsetX + x - 1, sy = offsetY + y - 1 - Lift(level);
            int first = distances[i - stride] == 0
                ? sy : Math.Min(sy, offsetY + y - 1 - Lift(distances[i - stride]));
            RoofWing wing = wings[wingAtPixel[(y - 1) * width + x - 1]];
            int localX = x - 1 - wing.X * Tile, localY = y - 1 - wing.Y * Tile;
            // Shingles keep their downhill overlap and horizontal exposure. Shear
            // side pitches in projection instead of turning the shingles on end.
            bool sidePitch = Math.Abs(dx) > Math.Abs(dy);
            int u = (localX + structure.Style * 13) * 5 / 4;
            int v = localY * 5 / 4 + (sidePitch ? Lift(level) / 2 : 0);
            float light = sidePitch ? (dx < 0 ? .76f : 1.13f) : (dy < 0 ? 1.12f : .83f);
            var source = Sample(material, u, v, new Color("#62685e"));
            Color color = Light(source * glaze, light);
            // The unbroken dark verge and shadows below the ridge make the planes
            // read at the same zoom as the adventurer.
            if (level == 1) color = Light(color, .72f);
            else if (level == 2) color = Light(color, .88f);
            int sideDistance = wing.Width >= wing.Depth ? Math.Min(localY, wing.Depth * Tile - 1 - localY)
                : Math.Min(localX, wing.Width * Tile - 1 - localX);
            int endDistance = wing.Width >= wing.Depth ? Math.Min(localX, wing.Width * Tile - 1 - localX)
                : Math.Min(localY, wing.Depth * Tile - 1 - localY);
            int centerDistance = wing.Width >= wing.Depth ? Math.Abs(2 * localY + 1 - wing.Depth * Tile)
                : Math.Abs(2 * localX + 1 - wing.Width * Tile);
            int hipDistance = wing.Hipped ? Math.Abs(2 * sideDistance - 3 * endDistance) : int.MaxValue;
            int seam = level == sideDistance + 1 ? Math.Min(centerDistance, hipDistance) : hipDistance;
            if (seam <= 7)
            {
                int along = wing.Width >= wing.Depth ? localX : localY;
                Color coping = Sample(cap, along, 3 + seam, color);
                if (coping.A > .9f) color = Light(coping, seam < 3 ? 1.17f : .89f);
            }
            for (int screenY = first; screenY <= sy; screenY++) Put(canvas, sx, screenY, color);

            bool southEave = distances[i + stride] == 0;
            bool westEave = distances[i - 1] == 0;
            bool eastEave = distances[i + 1] == 0;
            if (southEave)
            {
                for (int trim = 0; trim < 7; trim++)
                {
                    Color edge = Sample(eave, x, trim + 2, new Color("#72543b"));
                    if (edge.A == 0) edge = new Color("#72543b");
                    Put(canvas, sx, sy + trim, Light(edge, trim < 2 ? 1.06f : .86f));
                }
            }
            else if (westEave || eastEave)
            {
                Put(canvas, sx, sy + 1, new Color("#3e302b"));
            }


        }

        StampFeatures(canvas, structure, materials, distances, stride, wings, offsetX, offsetY, Lift);
    }

    private static void PaintSouthGables(Image canvas, Image? wall, Image? pediment,
        bool[] occupied, IReadOnlyList<RoofWing> wings, int cellsWide, int offsetX, int offsetY,
        Func<int, int> lift)
    {
        foreach (RoofWing wing in wings)
        {
            int wingWidth = wing.Width * Tile;
            int southCellY = wing.Y + wing.Depth - 1;
            // A vertical ridge ends in a gable on every exposed south run,
            // including inner recesses and wings joined behind the frontage.
            if (wing.Hipped || wing.Width >= wing.Depth) continue;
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
                    offsetX, offsetY, lift);
            }
        }
    }

    private static void PaintGableRun(Image canvas, Image? wall, Image? pediment, RoofWing wing, int runStart,
        int runEnd, int wingWidth, int offsetX, int offsetY, Func<int, int> lift)
    {
        int baseY = (wing.Y + wing.Depth) * Tile - 1;
        for (int dx = runStart; dx <= runEnd; dx++)
        {
            int across = Math.Min(dx, wingWidth - 1 - dx);
            int top = baseY - lift(across + 1);
            int x = offsetX + wing.X * Tile + dx;
            for (int y = top; y <= baseY; y++)
            {
                Color color = Sample(wall, dx * 2, (y - top) * 2, new Color("#c0a77d"));
                if (color.A <= 0) color = new Color("#c0a77d");
                Put(canvas, x, offsetY + y, Light(color, .94f));
            }
        }

        if (pediment is not null && runStart == 0 && runEnd + 1 == wingWidth && wingWidth >= 85)
        {
            int height = lift(wingWidth / 2) - 3;
            int width = Math.Min(wingWidth - 10, height * 2);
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
            Put(canvas, px, offsetY + baseY - rise, new Color("#593e2c"));
            Put(canvas, px, offsetY + baseY, new Color("#5b402e"));
        }
    }

    private static void StampFeatures(Image canvas, TownStructure structure, TownBuildingMaterials materials,
        int[] distances, int stride, List<RoofWing> wings, int offsetX, int offsetY, Func<int, int> lift)
    {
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
                Place(part, w / 2, d - Math.Min(d / 3, 22));
            if (main && w >= 86 && materials.Get(use == Layout.BuildingUse.Workshop
                    || structure.Style % 4 == 0 ? "stack_pots" : "chimney") is { } chimney)
                Place(chimney, w * (structure.Style % 2 == 0 ? 3 : 1) / 4, d / 3);

            void Place(Image part, int localX, int localY)
            {
                int px = wing.X * Tile + localX, py = wing.Y * Tile + localY;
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
        material is null ? fallback : material.GetPixel(x % material.GetWidth(), y % material.GetHeight());

    private static Color Light(Color color, float brightness) => new(
        Mathf.Clamp(color.R * brightness, 0f, 1f), Mathf.Clamp(color.G * brightness, 0f, 1f),
        Mathf.Clamp(color.B * brightness, 0f, 1f), color.A);

    private static void Put(Image canvas, int x, int y, Color pixel)
    {
        if ((uint)x < (uint)canvas.GetWidth() && (uint)y < (uint)canvas.GetHeight())
            canvas.SetPixel(x, y, pixel);
    }
}
