using Godot;
using System;
using AbyssalLegacy.Application;
using System.Linq;
using Use = AbyssalLegacy.Application.ProceduralTownParcels.BuildingUse;

namespace AbyssalLegacy;

internal static class ProceduralTownFacades
{
    private const int Tile = ProceduralTownExperiment.TilePixels;

    internal static void Paint(Image canvas, TownStructure structure, Vector2I origin, int wallHeight,
        TownBuildingMaterials materials)
    {
        // Recesses, returns and the main frontage use the actual exposed footprint edges.
        foreach (var row in structure.Cells.GroupBy(c => c.Y).OrderBy(group => group.Key))
        {
            int ground = (row.Key + 1) * Tile - origin.Y;
            int top = ground - wallHeight;
            foreach (var cell in row)
            {
                if (!structure.Cells.Contains(cell + Vector2I.Left))
                    Return(cell.X * Tile - origin.X, false);
                if (!structure.Cells.Contains(cell + Vector2I.Right))
                    Return((cell.X + 1) * Tile - origin.X - 9, true);
            }

            void Return(int x, bool east)
            {
                var rect = new Rect2I(x, top, 9, wallHeight);
                Repeat(canvas, materials.Get(structure.WallMaterial)!, rect);
                Shade(canvas, rect, east ? .32f : .14f);
            }

            var frontage = row.Where(c => !structure.Cells.Contains(c + Vector2I.Down))
                .Select(c => c.X).Order().ToArray();
            for (int i = 0; i < frontage.Length;)
            {
                int start = frontage[i++];
                int end = start;
                while (i < frontage.Length && frontage[i] == end + 1) end = frontage[i++];
                int x = start * Tile - origin.X;
                int width = (end - start + 1) * Tile;
                var door = structure.Building.Entrance.DoorCell;
                int? portal = structure.Facing == Vector2I.Down && door.Y == row.Key && door.X >= start && door.X <= end
                    ? Mathf.RoundToInt(structure.Threshold.X) - origin.X : null;
                PaintRun(canvas, structure, materials, x, top, ground, width, portal, start + row.Key);
            }
        }
    }

    private static void PaintRun(Image canvas, TownStructure building, TownBuildingMaterials materials,
        int x, int top, int ground, int width, int? portal, int segment)
    {
        Repeat(canvas, materials.Get(building.WallMaterial)!, new Rect2I(x, top, width, ground - top));
        int lowerTop = ground - TownStructure.GroundStorey;
        int sill = ground - 12;
        var use = building.Building.Use;
        if (portal is int center)
        {
            var door = materials.Get(building.Civic || use == Use.Guardhouse ? "door_arch" : "door_oak")!;
            int portalWidth = Math.Min(width, door.GetWidth());
            int doorX = center - portalWidth / 2;
            // The exterior portal can sit on the last cell of a wing. Keep the opening
            // at the real entrance and clip only its surround at the corner.
            var doorZone = new Rect2I(doorX, ground - door.GetHeight(), portalWidth, door.GetHeight());
            int leftEnd = Math.Max(x, doorZone.Position.X);
            int rightStart = Math.Min(x + width, doorZone.End.X);
            PaintCourse(x, leftEnd, lowerTop, sill, 0);
            PaintCourse(rightStart, x + width, lowerTop, sill, 0);
            Plinth(x, leftEnd);
            Plinth(rightStart, x + width);
            var visible = doorZone.Intersection(new Rect2I(x, top, width, ground - top));
            if (visible.HasArea())
            {
                int sourceX = visible.Position.X - doorX + (door.GetWidth() - portalWidth) / 2;
                canvas.BlendRect(door, new Rect2I(sourceX, 0, visible.Size.X, visible.Size.Y), visible.Position);
            }
        }
        else
        {
            PaintCourse(x, x + width, lowerTop, sill, 0);
            Plinth(x, x + width);
        }

        for (int floor = 1; floor < building.Storeys; floor++)
        {
            int bottom = lowerTop - (floor - 1) * TownStructure.UpperStorey;
            PaintCourse(x, x + width, bottom - TownStructure.UpperStorey, bottom, floor);
            Shade(canvas, new Rect2I(x, bottom, width, 4), .33f);
        }
        Shade(canvas, new Rect2I(x, top, width, 4), .42f);
        Shade(canvas, new Rect2I(x, top + 4, width, 4), .18f);

        void Plinth(int left, int right)
        {
            if (right <= left) return;
            Repeat(canvas, materials.Get("foundation")!, new Rect2I(left, sill, right - left, ground - sill));
            Shade(canvas, new Rect2I(left, ground - 2, right - left, 2), .33f);
        }

        void PaintCourse(int left, int right, int y, int bottom, int floor)
        {
            int span = right - left;
            if (span < 5) return;
            int courseHeight = bottom - y;
            int spacing = floor == 0 ? 64 : 53;
            int count = Math.Max(1, (span + spacing / 2) / spacing);
            for (int i = 0; i < count; i++)
            {
                int from = left + span * i / count;
                int to = left + span * (i + 1) / count;
                int bayWidth = to - from;
                int pattern = Mathf.PosMod(building.Style * 3 + segment + (from - x) / spacing + floor, 11);
                string key = PickBay(use, floor, pattern, bayWidth);
                if (bayWidth < 27)
                {
                    Repeat(canvas, materials.Get(building.WallMaterial)!, new Rect2I(from, y, bayWidth, courseHeight));
                    continue;
                }
                if (key == "quiet_wall")
                {
                    var panel = new Rect2I(from, y, bayWidth, courseHeight);
                    Repeat(canvas, materials.Get(building.WallMaterial)!, panel);
                    var opening = materials.Get(use is Use.Guardhouse or Use.Shrine ? "window_stone"
                        : floor == 0 && use == Use.Home ? "window_flowers" : "window_oak")!;
                    int windowY = y + (courseHeight - opening.GetHeight()) / 2;
                    canvas.BlendRect(opening, new Rect2I(Vector2I.Zero, opening.GetSize()),
                        new Vector2I(from + (bayWidth - opening.GetWidth()) / 2, windowY));
                    Repeat(canvas, materials.Get("timber")!, new Rect2I(from, y, 3, courseHeight));
                    continue;
                }
                Stamp(canvas, materials.Get(key)!, new Rect2I(from, y, bayWidth, courseHeight));
                if (key == "bay_apothecary" && building.Style % 3 != 0 && bayWidth >= 50)
                {
                    var awning = materials.Get("awning")!;
                    Stamp(canvas, awning, new Rect2I(from - 1, y - 3, bayWidth + 2, 26));
                }
            }
        }
    }

    private static string PickBay(Use use, int floor, int pattern, int width)
    {
        if (width < 38) return "bay_braces";
        if (use == Use.Shrine) return pattern % 4 == 0 && floor == 0 ? "bay_arcade" : "bay_tracery";
        if (use == Use.Hall) return floor == 0 ? "bay_arcade" : pattern % 3 == 0 ? "bay_oriel" : "bay_tracery";
        if (use == Use.Guardhouse) return floor == 0 && pattern % 3 == 0 ? "bay_loading" : "quiet_wall";
        if (floor == 0)
        {
            if (use is Use.Shop or Use.Inn) return pattern % 3 == 0 ? "bay_shutters" : "bay_apothecary";
            if (use is Use.Workshop or Use.Storehouse) return pattern % 3 == 0 ? "quiet_wall" : pattern % 3 == 1 ? "bay_braces" : "bay_loading";
            return pattern % 3 == 0 ? "quiet_wall" : pattern % 3 == 1 ? "bay_flowers" : "bay_shutters";
        }
        return (pattern % 5) switch
        {
            0 => "bay_braces",
            1 or 2 when use is Use.Inn or Use.Shop or Use.Home => "bay_oriel",
            3 => "bay_flowers",
            _ => "bay_shutters",
        };
    }

    private static void Repeat(Image canvas, Image texture, Rect2I area)
    {
        for (int y = area.Position.Y; y < area.End.Y; y += texture.GetHeight())
        for (int x = area.Position.X; x < area.End.X; x += texture.GetWidth())
        {
            var size = new Vector2I(Math.Min(texture.GetWidth(), area.End.X - x),
                Math.Min(texture.GetHeight(), area.End.Y - y));
            canvas.BlendRect(texture, new Rect2I(Vector2I.Zero, size), new Vector2I(x, y));
        }
    }

    private static void Stamp(Image canvas, Image texture, Rect2I area)
    {
        using var panel = (Image)texture.Duplicate();
        panel.Resize(area.Size.X, area.Size.Y, Image.Interpolation.Nearest);
        canvas.BlendRect(panel, new Rect2I(Vector2I.Zero, area.Size), area.Position);
    }

    private static void Shade(Image image, Rect2I area, float opacity)
    {
        var shade = new Color("#2b2330");
        area = area.Intersection(new Rect2I(Vector2I.Zero, image.GetSize()));
        for (int y = area.Position.Y; y < area.End.Y; y++)
        for (int x = area.Position.X; x < area.End.X; x++)
        {
            var color = image.GetPixel(x, y);
            if (color.A > .99f) image.SetPixel(x, y, color.Lerp(shade, opacity));
        }
    }
}
