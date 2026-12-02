using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

/// <summary>Paints only occupied south edges plus narrow side returns, preserving footprint cutouts.</summary>
internal static class ProceduralTownFacades
{
    private const int Tile = 32;

    internal static void Paint(Image canvas, TownStructure structure, Vector2I origin, int wallHeight,
        TownBuildingMaterials materials)
    {
        if (structure.Cells.Count == 0) return;
        var cells = structure.Cells;
        int height = Math.Max(1, wallHeight);
        int minY = cells.Min(c => c.Y), maxY = cells.Max(c => c.Y);
        string use = structure.Building.Use.ToString().ToLowerInvariant();
        bool shop = use is "shop" or "inn";
        bool civic = use is "hall" or "guardhouse" or "shrine";
        Image? wall = First(materials, structure.WallMaterial, "plaster", "stone", "wall_plaster", "wall_stone");
        Image? stone = First(materials, "foundation", "stone", "wall_stone");
        Image? timber = First(materials, "timber", "beam");
        Image? beam = First(materials, "beam", "timber");

        // Back-to-front. Only south-facing exposed edges are full elevations; inner recesses
        // remain open and north walls are not hallucinated on a top-down image.
        for (int row = minY; row <= maxY; row++)
        {
            var rowCells = cells.Where(c => c.Y == row).ToArray();
            if (rowCells.Length == 0) continue;
            var exposedSouthXs = rowCells.Where(c => !cells.Contains(c + Vector2I.Down))
                .Select(c => c.X).Order().ToArray();
            int ground = (row + 1) * Tile - origin.Y;
            int top = ground - height;
            foreach (var run in Runs(exposedSouthXs))
            {
                int x = run.Start * Tile - origin.X;
                int width = (run.End - run.Start + 1) * Tile;
                PaintWallRun(canvas, structure, materials, wall, stone, timber, beam, x, top, ground,
                    width, height, row, run.Start, run.End, origin.X, shop, civic);
            }

            // Side returns are deliberately shallow oblique planes placed at their real world x.
            // They add depth without projecting an east/west frontage onto the y axis.
            foreach (Vector2I cell in rowCells)
            {
                if (!cells.Contains(cell + Vector2I.Left))
                    PaintReturn(canvas, wall, stone, beam, cell.X * Tile - origin.X, top, ground, height, 14, false);
                if (!cells.Contains(cell + Vector2I.Right))
                    PaintReturn(canvas, wall, stone, beam, (cell.X + 1) * Tile - origin.X - 14, top, ground, height, 14, true);
            }
        }
    }

    private static void PaintWallRun(Image canvas, TownStructure structure, TownBuildingMaterials materials,
        Image? wall, Image? stone, Image? timber, Image? beam, int x, int top, int ground, int width,
        int height, int row, int startCell, int endCell, int originX, bool shop, bool civic)
    {
        // Wall and plinth textures repeat at their authored pixel scale; no horizontal stretching.
        TileFill(canvas, wall, x, top, width, height, new Color("#9a8063"));
        TileFill(canvas, stone, x - 2, ground - 14, width + 4, 14, new Color("#625849"));
        HLine(canvas, x - 2, x + width + 1, ground - 15, new Color("#d0bb91"));
        HLine(canvas, x, x + width - 1, ground - 1, new Color("#403a32"));

        int storeys = Math.Clamp(structure.Storeys, 1, 3);
        const int upperHeight = TownStructure.UpperStorey;
        // A continuous top rail, corner posts and one tied sill per upper storey form a readable
        // half-timber frame without covering the masonry texture with large opaque panels.
        TileFill(canvas, beam, x + 3, top + 2, width - 6, 5, new Color("#483b2d"));
        TileFill(canvas, beam, x + 3, ground - 21, width - 6, 5, new Color("#574431"));
        int postW = structure.WallMaterial == "stone" ? 7 : 6;
        for (int px = x + 5; px < x + width - 20; px += width >= 200 ? 48 : 44)
            TileFill(canvas, timber, px, top + 5, postW, height - 23, new Color("#584631"));
        TileFill(canvas, timber, x + width - postW - 4, top + 5, postW, height - 23, new Color("#584631"));
        Image? corner = First(materials, structure.WallMaterial == "stone" ? "quoin" : "post");
        if (corner is not null)
        {
            foreach (int edge in new[] { x + 1, x + width - corner.GetWidth() - 1 })
            {
                for (int baseY = ground - 3; baseY > ground - height + 27; baseY -= 42)
                    canvas.BlendRect(corner, new Rect2I(Vector2I.Zero, corner.GetSize()),
                        new Vector2I(edge, baseY - corner.GetHeight()));
            }
        }
        for (int level = 1; level < storeys; level++)
        {
            int sill = ground - TownStructure.GroundStorey - (level - 1) * upperHeight;
            TileFill(canvas, beam, x + 1, sill - 2, width - 2, 5, new Color("#493a2b"));
            HLine(canvas, x + 6, x + width - 7, sill - upperHeight + 1, new Color("#d0b890"));
        }

        Vector2I doorCell = structure.Building.Entrance.DoorCell;
        bool hasDoor = structure.Facing == Vector2I.Down && doorCell.Y == row
            && doorCell.X >= startCell && doorCell.X <= endCell && cellsAtDoor(structure, doorCell);
        int doorLeft = 0, doorWidth = 0;
        if (hasDoor)
        {
            doorWidth = Math.Min(structure.DoorWidth, width - 8);
            doorLeft = Mathf.RoundToInt(structure.Threshold.X - originX - doorWidth / 2f);
            doorLeft = Math.Clamp(doorLeft, x + 3, x + width - doorWidth - 3);
        }

        PaintWindows(canvas, structure, materials, x, top, ground, width, storeys, shop, civic, hasDoor, doorLeft, doorWidth);
        if (hasDoor)
        {
            int doorHeight = Math.Min(structure.DoorHeight, height - 10);
            // Dark recess remains behind the sprite's transparent glass/shadow pixels.
            Fill(canvas, doorLeft - 1, ground - doorHeight, doorWidth + 2, doorHeight + 1, new Color("#302b29"));
            Image? door = First(materials, civic || structure.Civic ? "door_arch" : "door_oak", "door");
            if (door != null)
                BlitNearest(canvas, door, doorLeft + doorWidth / 2 - door.GetWidth() / 2, ground - door.GetHeight(),
                    door.GetWidth(), door.GetHeight());
            else
                DrawFallbackDoor(canvas, doorLeft, ground - doorHeight, doorWidth, doorHeight);

            if (shop && width >= 128)
            {
                Image? awning = First(materials, "awning");
                if (awning != null)
                    StampCentered(canvas, awning, x + width * 3 / 4 - awning.GetWidth() / 2,
                        ground - 53 - awning.GetHeight() / 2, awning.GetWidth(), awning.GetHeight(),
                        new Color("#a84f3f"));
                else
                    Fill(canvas, doorLeft - 5, ground - doorHeight - 14, doorWidth + 10, 8, new Color("#a84f3f"));
            }
            else
            {
                PaintLamp(canvas, materials, doorLeft - 10, ground - 45);
                PaintLamp(canvas, materials, doorLeft + doorWidth + 5, ground - 45);
            }
        }
    }

    // The door predicate is isolated to make the south-edge condition explicit and testable.
    private static bool cellsAtDoor(TownStructure structure, Vector2I door) => structure.Cells.Contains(door);

    private static void PaintWindows(Image canvas, TownStructure structure, TownBuildingMaterials materials, int x, int top, int ground,
        int width, int storeys, bool shop, bool civic, bool hasDoor, int doorLeft, int doorWidth)
    {
        int lowerY = ground - 58;
        int lowerWindowW = shop ? 34 : 22, lowerWindowH = shop ? 27 : 25;
        if (shop)
        {
            foreach (int wx in new[] { x + 7, x + width - lowerWindowW - 7 })
                if (wx + lowerWindowW < x + width - 3 && (!hasDoor || wx + lowerWindowW < doorLeft - 2 || wx > doorLeft + doorWidth + 2))
                    PaintWindow(canvas, First(materials, "shop_window", "window_oak", "window"), wx,
                        lowerY, lowerWindowW, lowerWindowH);
        }
        else if (width >= 72)
        {
            int windowW = Math.Min(22, Math.Max(16, width / 6));
            foreach (int wx in new[] { x + width / 4 - windowW / 2, x + width * 3 / 4 - windowW / 2 })
                if (!hasDoor || wx + windowW < doorLeft - 2 || wx > doorLeft + doorWidth + 2)
                    PaintWindow(canvas, First(materials, "window_stone", "window_oak", "window"), wx,
                        lowerY, windowW, lowerWindowH);
        }

        for (int level = 1; level < storeys; level++)
        {
            int bandTop = ground - TownStructure.GroundStorey - level * TownStructure.UpperStorey;
            Image? module = First(materials, civic ? "window_stone" : level == 1 && structure.Style % 4 == 1 ? "window_flowers" : "window_oak", "window");
            int count = width >= 208 ? 3 : 2;
            int nativeW = module?.GetWidth() ?? (civic ? 24 : 20);
            int nativeH = module?.GetHeight() ?? (civic ? 29 : 24);
            int wy = bandTop + Math.Max(0, (TownStructure.UpperStorey - nativeH) / 2);
            for (int i = 1; i <= count; i++)
            {
                int center = x + i * width / (count + 1);
                StampCentered(canvas, module, center - nativeW / 2, wy, nativeW, nativeH,
                    new Color("#c5aa81"));
                // Small sill projection reads as a stone drip without obscuring the module.
                HLine(canvas, center - nativeW / 2 - 2, center + nativeW / 2 + 1, wy + nativeH,
                    new Color("#564638"));
            }
            if (level == 1 && (civic || structure.Style % 3 != 2) && width > 100)
            {
                int center = x + width / 2;
                Image? bay = First(materials, "window_bay");
                if (bay != null)
                {
                    int bayW = bay.GetWidth(), bayH = bay.GetHeight();
                    // Small masonry corbels and a dark side return ground the bay
                    // in the facade. The authored cutout provides the leading face.
                    Fill(canvas, center - bayW / 2 - 2, wy + 5, bayW + 7, bayH - 6,
                        new Color("#5a4835"));
                    HLine(canvas, center - bayW / 2 - 3, center + bayW / 2 + 6, wy + bayH - 1,
                        new Color("#3a3129"));
                    StampCentered(canvas, bay, center - bayW / 2, wy - 2, bayW, bayH,
                        new Color("#d4bd94"));
                }
                else
                {
                    HLine(canvas, center - 13, center + 13, wy - 3, new Color("#d4bd94"));
                    HLine(canvas, center - 10, center + 10, wy - 2, new Color("#554332"));
                }
            }
        }
    }

    private static void PaintWindow(Image canvas, Image? module, int x, int y, int width, int height)
    {
        if (module != null)
        {
            int nativeW = module.GetWidth(), nativeH = module.GetHeight();
            BlitNearest(canvas, module, x + (width - nativeW) / 2, y, nativeW, nativeH);
            return;
        }
        Fill(canvas, x - 2, y - 2, width + 4, height + 4, new Color("#543c2f"));
        Fill(canvas, x + 2, y + 2, width - 4, height - 4, new Color("#87b4b0"));
        VLine(canvas, x + width / 2, y + 1, y + height - 2, new Color("#50392c"));
        HLine(canvas, x, x + width - 1, y + height / 2, new Color("#50392c"));
    }

    private static void PaintReturn(Image canvas, Image? wall, Image? stone, Image? beam,
        int x, int top, int ground, int height, int width, bool right)
    {
        TileFill(canvas, wall, x, top, width, height, new Color("#786a58"));
        TileFill(canvas, stone, x, ground - 12, width, 12, new Color("#574c3e"));
        int edge = right ? x + width - 2 : x;
        VLine(canvas, edge, top + 2, ground - 1, new Color("#39342f"));
        for (int y = top + 8; y < ground - 18; y += 32)
            HLine(canvas, x + 2, x + width - 3, y, new Color("#5b4936"));
        TileFill(canvas, beam, x, top + 2, width, 4, new Color("#483b2d"));
    }

    private static void PaintLamp(Image canvas, TownBuildingMaterials materials, int x, int y)
    {
        Image? lamp = First(materials, "lamp");
        if (lamp != null) StampCentered(canvas, lamp, x - lamp.GetWidth() / 2, y - lamp.GetHeight() / 2,
            lamp.GetWidth(), lamp.GetHeight(), new Color("#e9c97a"));
        else
        {
            Fill(canvas, x - 3, y - 3, 7, 8, new Color("#ddb96b"));
            Dot(canvas, x, y, new Color("#fff0b0"));
        }
    }

    private static Image? First(TownBuildingMaterials materials, params string[] keys)
    {
        foreach (string key in keys)
        {
            Image? image = materials.Get(key);
            if (image != null && !image.IsEmpty()) return image;
        }
        return null;
    }

    private static IEnumerable<(int Start, int End)> Runs(int[] sorted)
    {
        if (sorted.Length == 0) yield break;
        int start = sorted[0], end = sorted[0];
        for (int i = 1; i < sorted.Length; i++)
        {
            if (sorted[i] == end + 1) { end = sorted[i]; continue; }
            yield return (start, end);
            start = end = sorted[i];
        }
        yield return (start, end);
    }

    private static void TileFill(Image canvas, Image? texture, int x, int y, int width, int height, Color fallback)
    {
        if (texture == null || texture.IsEmpty()) { Fill(canvas, x, y, width, height, fallback); return; }
        int tw = texture.GetWidth(), th = texture.GetHeight();
        int xa = Math.Max(0, x), ya = Math.Max(0, y), xb = Math.Min(canvas.GetWidth(), x + width), yb = Math.Min(canvas.GetHeight(), y + height);
        for (int py = ya; py < yb; py++) for (int px = xa; px < xb; px++)
            BlendPixel(canvas, px, py, texture.GetPixel(((px - x) % tw + tw) % tw, ((py - y) % th + th) % th));
    }

    private static void StampCentered(Image canvas, Image? source, int x, int y, int width, int height, Color fallback)
    {
        if (source == null || source.IsEmpty()) { Fill(canvas, x, y, width, height, fallback); return; }
        BlitNearest(canvas, source, x, y, width, height);
    }

    private static void BlitNearest(Image canvas, Image source, int x, int y, int width, int height)
    {
        int sw = source.GetWidth(), sh = source.GetHeight();
        if (sw <= 0 || sh <= 0 || width <= 0 || height <= 0) return;
        int xa = Math.Max(0, x), ya = Math.Max(0, y), xb = Math.Min(canvas.GetWidth(), x + width), yb = Math.Min(canvas.GetHeight(), y + height);
        for (int py = ya; py < yb; py++) for (int px = xa; px < xb; px++)
        {
            int sx = Math.Clamp((px - x) * sw / width, 0, sw - 1);
            int sy = Math.Clamp((py - y) * sh / height, 0, sh - 1);
            BlendPixel(canvas, px, py, source.GetPixel(sx, sy));
        }
    }

    private static void DrawFallbackDoor(Image canvas, int x, int y, int width, int height)
    {
        Fill(canvas, x - 3, y - 4, width + 6, height + 5, new Color("#c3a77b"));
        Fill(canvas, x, y, width, height, new Color("#70472f"));
        VLine(canvas, x + width / 2, y + 2, y + height - 3, new Color("#493324"));
        Dot(canvas, x + width - 6, y + height / 2, new Color("#e4c26f"));
    }

    private static void BlendPixel(Image canvas, int x, int y, Color source)
    {
        if (x < 0 || y < 0 || x >= canvas.GetWidth() || y >= canvas.GetHeight() || source.A < .02f) return;
        canvas.SetPixel(x, y, source.A >= .99f ? source : canvas.GetPixel(x, y).Blend(source));
    }
    private static void Fill(Image canvas, int x, int y, int width, int height, Color color)
    {
        int xa = Math.Max(0, x), ya = Math.Max(0, y), xb = Math.Min(canvas.GetWidth(), x + width), yb = Math.Min(canvas.GetHeight(), y + height);
        for (int py = ya; py < yb; py++) for (int px = xa; px < xb; px++) canvas.SetPixel(px, py, color);
    }
    private static void HLine(Image canvas, int x1, int x2, int y, Color color) => Fill(canvas, x1, y, x2 - x1 + 1, 1, color);
    private static void VLine(Image canvas, int x, int y1, int y2, Color color) => Fill(canvas, x, y1, 1, y2 - y1 + 1, color);
    private static void Dot(Image canvas, int x, int y, Color color) => Fill(canvas, x, y, 2, 2, color);
}
