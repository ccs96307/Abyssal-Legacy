using System;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

/// <summary>Projects pitched roof planes from the outline of the occupied building footprint.</summary>
internal static class ProceduralTownRoofs
{
    private const int Tile = ProceduralTownExperiment.TilePixels;

    internal static void Paint(Image canvas, TownStructure structure, Vector2I origin, int wallHeight,
        TownBuildingMaterials materials)
    {
        int left = structure.Cells.Min(cell => cell.X) * Tile;
        int top = structure.Cells.Min(cell => cell.Y) * Tile;
        int width = (structure.Cells.Max(cell => cell.X) + 1) * Tile - left;
        int depth = (structure.Cells.Max(cell => cell.Y) + 1) * Tile - top;
        int offsetX = left - origin.X, offsetY = top - origin.Y - wallHeight;
        // The padded mask lets a two-pass distance transform find eaves and hips
        // across both exterior corners and the concave edges of courtyards.
        int stride = width + 2;
        int[] distances = new int[stride * (depth + 2)];
        foreach (var cell in structure.Cells)
        {
            int startX = cell.X * Tile - left + 1, startY = cell.Y * Tile - top + 1;
            for (int y = startY; y < startY + Tile; y++)
                Array.Fill(distances, width + depth, y * stride + startX, Tile);
        }
        for (int y = 1; y <= depth; y++)
        for (int x = 1; x <= width; x++)
        {
            int i = y * stride + x;
            if (distances[i] == 0) continue;
            distances[i] = 1 + Math.Min(distances[i - 1],
                Math.Min(distances[i - stride - 1], Math.Min(distances[i - stride], distances[i - stride + 1])));
        }
        for (int y = depth; y >= 1; y--)
        for (int x = width; x >= 1; x--)
        {
            int i = y * stride + x;
            if (distances[i] == 0) continue;
            distances[i] = Math.Min(distances[i], 1 + Math.Min(distances[i + 1],
                Math.Min(distances[i + stride - 1], Math.Min(distances[i + stride], distances[i + stride + 1]))));
        }

        Image? material = materials.Get(structure.RoofMaterial);
        Image? cap = materials.Get("ridge_" + structure.RoofMaterial);
        Image? eave = materials.Get("beam");
        float pitch = structure.Civic ? .72f : structure.RoofMaterial == "shingle" ? .57f : .64f;
        int Lift(int level) => Math.Min(74, Mathf.RoundToInt(Math.Max(level - 1, 0) * pitch));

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
            bool horizontal = Math.Abs(dy) >= Math.Abs(dx);
            int u = horizontal ? x - 1 : y - 1;
            int v = horizontal ? y - 1 : dx > 0 ? x - 1 : width - x;
            float light = horizontal ? (dy < 0 ? 1.16f : .84f) : (dx > 0 ? 1.03f : .70f);
            Color color = Light(Sample(material, u, v, new Color("#62685e")), light);
            // The unbroken dark verge and shadows below the ridge make the planes
            // read at the same zoom as the adventurer.
            if (level <= 2) color = Light(color, level == 1 ? .46f : .72f);
            for (int screenY = first; screenY <= sy; screenY++) Put(canvas, sx, screenY, color);

            bool southEave = distances[i + stride] == 0;
            bool westEave = distances[i - 1] == 0;
            bool eastEave = distances[i + 1] == 0;
            if (southEave)
            {
                for (int trim = 0; trim < 6; trim++)
                {
                    Color edge = Sample(eave, x * 2, trim * 3 + 1, new Color("#72543b"));
                    if (edge.A == 0) edge = new Color("#72543b");
                    Put(canvas, sx, sy + trim, Light(edge, trim < 3 ? .90f : .65f));
                }
            }
            else if (westEave || eastEave)
            {
                Put(canvas, sx, sy + 1, new Color("#3e302b"));
            }

            // Trace actual raised ridges. Rotating the sampling on north–south
            // runs keeps the same ceramic joinery aligned to each crest.
            bool crestY = level > 8 && distances[i - stride] <= level && distances[i + stride] < level
                && distances[i - 1] == level && distances[i + 1] == level;
            bool crestX = level > 8 && distances[i - 1] <= level && distances[i + 1] < level
                && distances[i - stride] == level && distances[i + stride] == level;
            if (crestY || crestX)
            {
                int along = crestY ? x : y;
                Color ridge = Light(Sample(cap, along, 5, color), 1.16f);
                Put(canvas, sx, sy, ridge);
                Put(canvas, sx, sy - 1, Light(ridge, 1.15f));
                if (crestY) Put(canvas, sx, sy + 1, Light(ridge, .79f));
            }
        }

        StampFeatures(canvas, structure, materials, distances, stride, width, depth, offsetX, offsetY, Lift);
    }

    private static void StampFeatures(Image canvas, TownStructure structure, TownBuildingMaterials materials,
        int[] distances, int stride, int width, int depth, int offsetX, int offsetY, Func<int, int> lift)
    {
        // A dormer sits on the player-facing pitch. Anchors must have actual roof
        // underneath them across the complete span, including beside a courtyard.
        Image? dormer = materials.Get("dormer");
        Image? gable = materials.Get("gable");
        Image? chimney = materials.Get("chimney");
        Image? turret = materials.Get("turret");
        bool landmark = structure.Building.Use is Layout.BuildingUse.Hall or Layout.BuildingUse.Guardhouse;
        if (structure.Building.Use is not Layout.BuildingUse.Farmhouse and not Layout.BuildingUse.Storehouse)
        {
            int count = width >= 220 && structure.Building.Use == Layout.BuildingUse.Inn ? 2 : 1;
            for (int index = 0; index < count; index++)
            {
                int x = (index + 1) * width / (count + 1);
                int y = FindSouthPitch(distances, stride, x, depth, landmark || structure.Style % 4 == 0 ? 9 : 21);
                if (y == 0) continue;
                Image? part = landmark || structure.Style % 4 == 0 ? gable : dormer;
                Stamp(canvas, part, offsetX + x - 1, offsetY + y - 1 - lift(distances[y * stride + x]) + 4);
            }
        }
        int chimneyX = width * 3 / 4;
        int chimneyY = FindSouthPitch(distances, stride, chimneyX, depth, 32);
        if (distances[chimneyY * stride + chimneyX] > 13)
        {
            int x = offsetX + chimneyX - 1, y = offsetY + chimneyY - 1 - lift(distances[chimneyY * stride + chimneyX]);
            if (landmark && turret is not null && chimney is not null)
            {
                // The tower base and copper roof are separate pieces. Raised joinery
                // is reserved for the high-status buildings on civic streets.
                Stamp(canvas, chimney, x, y + 6);
                Stamp(canvas, turret, x, y - chimney.GetHeight() + 18);
            }
            else if (structure.Style % 3 != 1) Stamp(canvas, chimney, x, y + 4);
        }
    }

    private static int FindSouthPitch(int[] distances, int stride, int x, int depth, int target)
    {
        for (int y = depth; y >= 1; y--)
            if (distances[y * stride + x] >= target) return y;
        return 0;
    }

    private static void Stamp(Image canvas, Image? part, int x, int baseline)
    {
        if (part is null || baseline <= 0) return;
        Vector2I size = part.GetSize();
        canvas.BlendRect(part, new Rect2I(Vector2I.Zero, size), new Vector2I(x - size.X / 2, baseline - size.Y));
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
