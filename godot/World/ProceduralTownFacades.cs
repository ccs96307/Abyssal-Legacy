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
        TownBuildingMaterials materials, bool massingOnly = false)
    {
        if (massingOnly)
        {
            PaintMassing(canvas, structure, origin, wallHeight);
            return;
        }
        // Recesses, returns and the main frontage use the actual exposed footprint edges.
        foreach (var row in structure.Cells.GroupBy(c => c.Y).OrderBy(group => group.Key))
        {
            int ground = (row.Key + 1) * Tile - origin.Y;
            int top = ground - wallHeight;
            foreach (var cell in row)
            {
                if (!structure.Cells.Contains(cell + Vector2I.Left)
                    && !structure.SharedEdges.Contains((cell, Vector2I.Left)))
                    Return(cell.X * Tile - origin.X, false);
                if (!structure.Cells.Contains(cell + Vector2I.Right)
                    && !structure.SharedEdges.Contains((cell, Vector2I.Right)))
                    Return((cell.X + 1) * Tile - origin.X - 9, true);
            }

            void Return(int x, bool east)
            {
                var rect = new Rect2I(x, top, 9, wallHeight);
                Repeat(canvas, materials.Get(structure.WallFinish)!, rect);
                Shade(canvas, rect, east ? .32f : .14f);
            }

            var footprint = structure.Building.FootprintCells;
            var frontage = row.Where(c => !structure.Cells.Contains(c + Vector2I.Down)
                && !structure.SharedEdges.Contains((c, Vector2I.Down)))
                .Select(c => (X: c.X, Join: footprint.Contains(c + Vector2I.Down)))
                .OrderBy(item => item.X).ToArray();
            for (int i = 0; i < frontage.Length;)
            {
                int start = frontage[i].X;
                bool join = frontage[i++].Join;
                int end = start;
                while (i < frontage.Length && frontage[i].X == end + 1 && frontage[i].Join == join)
                    end = frontage[i++].X;
                int x = start * Tile - origin.X;
                int width = (end - start + 1) * Tile;
                if (join)
                {
                    PaintJoinWall(canvas, structure, materials, x, top, ground, width);
                    continue;
                }
                var door = structure.Building.Entrance.DoorCell;
                int? portal = structure.Facing == Vector2I.Down && door.Y == row.Key && door.X >= start && door.X <= end
                    ? Mathf.RoundToInt(structure.Threshold.X) - origin.X : null;
                PaintRun(canvas, structure, materials, x, top, ground, width, portal, start + row.Key);
            }
        }
    }

    private static void PaintMassing(Image canvas, TownStructure structure, Vector2I origin, int wallHeight)
    {
        foreach (var row in structure.Cells.GroupBy(c => c.Y).OrderBy(group => group.Key))
        {
            int ground = (row.Key + 1) * Tile - origin.Y;
            int top = ground - wallHeight;
            foreach (var cell in row)
            {
                if (!structure.Cells.Contains(cell + Vector2I.Left)
                    && !structure.SharedEdges.Contains((cell, Vector2I.Left)))
                    Fill(new Rect2I(cell.X * Tile - origin.X, top, 9, wallHeight), TownMassingPalette.Side);
                if (!structure.Cells.Contains(cell + Vector2I.Right)
                    && !structure.SharedEdges.Contains((cell, Vector2I.Right)))
                    Fill(new Rect2I((cell.X + 1) * Tile - origin.X - 9, top, 9, wallHeight), TownMassingPalette.Side);
            }

            var frontage = row.Where(c => !structure.Cells.Contains(c + Vector2I.Down)
                && !structure.SharedEdges.Contains((c, Vector2I.Down))).OrderBy(c => c.X).ToArray();
            foreach (var cell in frontage)
            {
                int x = cell.X * Tile - origin.X;
                var face = new Rect2I(x, top, Tile, wallHeight);
                Fill(face, TownMassingPalette.Wall);
                // An actual portal remains visible in the massing view and stays
                // centered on the footprint's door cell.
                if (structure.Facing == Vector2I.Down && cell == structure.Building.Entrance.DoorCell)
                {
                    int width = structure.DoorWidth;
                    int height = structure.DoorHeight;
                    Fill(new Rect2I(x + (Tile - width) / 2, ground - height, width, height),
                        TownMassingPalette.Shadow);
                    Fill(new Rect2I(x + (Tile - width) / 2, ground - 3, width, 3),
                        TownMassingPalette.Side);
                }
            }
        }

        void Fill(Rect2I area, Color color)
        {
            area = area.Intersection(new Rect2I(Vector2I.Zero, canvas.GetSize()));
            if (!area.HasArea()) return;
            canvas.FillRect(area, color);
        }
    }

    private static void PaintJoinWall(Image canvas, TownStructure structure, TownBuildingMaterials materials,
        int x, int top, int ground, int width)
    {
        var wall = materials.Get(structure.WallFinish)!;
        var area = new Rect2I(x, top, width, ground - top);
        Repeat(canvas, wall, area);
        // A quiet rendered joint keeps the split volume finished while keeping its
        // seam free of street-facing openings, doors, and display pieces.
        Shade(canvas, new Rect2I(x, top + 3, width, 3), .2f);
        int belt = ground - TownStructure.GroundStorey;
        Shade(canvas, new Rect2I(x, belt - 2, width, 3), .18f);
        Shade(canvas, new Rect2I(x, ground - 5, width, 3), .14f);
        Shade(canvas, new Rect2I(x, top, 3, ground - top), .1f);
        Shade(canvas, new Rect2I(x + width - 3, top, 3, ground - top), .1f);

        // The taller volume's wall over a lower annex is a real upper-storey
        // frontage, not a blank party seam. Keep its openings above the low
        // roofline and reuse the same windows as the exposed street façade.
        int upperFloorTop = top;
        for (int floor = structure.Storeys - 1; floor >= 1; floor--)
        {
            int courseHeight = TownStructure.UpperStorey;
            int count = Math.Max(1, width / 126);
            string key = structure.Civic || structure.WallMaterial == "stone" ? "lancet_glass"
                : structure.Building.Use == Use.Inn ? "casement_herb"
                : structure.Style % 2 == 0 ? "casement_herb" : "casement_indigo";
            var opening = materials.Get(key)!;
            for (int i = 0; i < count; i++)
            {
                int center = x + width * (i + 1) / (count + 1);
                var aperture = new Rect2I(center - opening.GetWidth() / 2,
                    upperFloorTop + (courseHeight - opening.GetHeight()) / 2,
                    opening.GetWidth(), opening.GetHeight());
                StampNative(canvas, opening, aperture.Position);
                Shade(canvas, new Rect2I(aperture.Position.X, aperture.Position.Y,
                    aperture.Size.X, 2), .34f);
            }
            Shade(canvas, new Rect2I(x, upperFloorTop + courseHeight - 4, width, 3), .3f);
            upperFloorTop += courseHeight;
        }
    }

    private static void PaintRun(Image canvas, TownStructure building, TownBuildingMaterials materials,
        int x, int top, int ground, int width, int? portal, int segment)
    {
        Repeat(canvas, materials.Get(building.WallFinish)!, new Rect2I(x, top, width, ground - top));
        int lowerTop = ground - TownStructure.GroundStorey;
        int sill = ground - 12;
        var use = building.Building.Use;
        string? loggiaKey = use switch
        {
            Use.Shop => "market_bay_fitting",
            // Lodging fronts use a hanging key sign and domestic windows; the
            // striped market canopy belongs to a sales room.
            Use.Inn => null,
            Use.Workshop or Use.Storehouse => "herbal_loggia",
            _ => null,
        };
        Image? loggia = loggiaKey is null ? null : materials.Get(loggiaKey);
        Rect2I display = default;
        Rect2I produce = default;
        int displayWidth = loggia is not null && use == Use.Shop && width <= 128
            ? 42 : loggia?.GetWidth() ?? 0;
        int displayHeight = loggia is not null && displayWidth > 0
            ? Mathf.RoundToInt(loggia.GetHeight() * displayWidth / (float)loggia.GetWidth()) : 0;
        if (loggia is not null && width >= displayWidth + 16)
        {
            int leftCenter = x + 4 + displayWidth / 2;
            int rightCenter = x + width - 4 - displayWidth / 2;
            int moduleCenter = portal is int doorCenter
                ? Math.Abs(leftCenter - doorCenter) >= Math.Abs(rightCenter - doorCenter) ? leftCenter : rightCenter
                : x + width / 2;
            var candidate = new Rect2I(moduleCenter - displayWidth / 2, ground - displayHeight,
                displayWidth, displayHeight);
            var doorClear = portal is int pc ? new Rect2I(pc - 34, ground - displayHeight, 68, displayHeight) : default;
            if (candidate.Position.X >= x + 4 && candidate.End.X <= x + width - 4 &&
                (!doorClear.HasArea() || !candidate.Intersects(doorClear))) display = candidate;
        }
        if (display == default && width >= 100 && building.Style % 3 == 1)
        {
            int leftCenter = x + 30;
            int rightCenter = x + width - 30;
            int counterCenter = portal is int doorCenter
                ? Math.Abs(leftCenter - doorCenter) >= Math.Abs(rightCenter - doorCenter) ? leftCenter : rightCenter
                : (building.Style % 2 == 0 ? leftCenter : rightCenter);
            produce = new Rect2I(counterCenter - 28, ground - 53, 56, 53);
            var doorClear = portal is int pc ? new Rect2I(pc - 46, ground - 53, 92, 53) : default;
            if (produce.Position.X < x + 3 || produce.End.X > x + width - 3 ||
                (doorClear.HasArea() && produce.Intersects(doorClear))) produce = default;
        }
        if (portal is int center)
        {
            string? fittingKey = use switch
            {
                Use.Workshop => "workshop_double_door",
                Use.Hall or Use.Shrine or Use.Shop => "portal_oak_carved",
                _ => null,
            };
            Image? fitting = fittingKey is null ? null : materials.Get(fittingKey);
            bool customFits = fitting is not null && width >= 2 * Tile;
            var porch = customFits ? fitting! : materials.Get("moss_porch")!;
            bool usePorch = width >= 100 || customFits;
            var framedDoor = materials.Get(building.Civic || use == Use.Guardhouse ? "door_arch" : "door_oak")!;
            int portalWidth = usePorch ? customFits
                ? Math.Min(width - 8, Math.Min(72, fitting!.GetWidth()))
                : Math.Min(width - 8, Math.Min(72, porch.GetWidth()))
                : Math.Min(width, framedDoor.GetWidth());
            int portalX = center - portalWidth / 2;
            int portalHeight = usePorch ? customFits
                ? Mathf.RoundToInt(fitting!.GetHeight() * portalWidth / (float)fitting.GetWidth())
                : Mathf.RoundToInt(porch.GetHeight() * portalWidth / (float)porch.GetWidth())
                : framedDoor.GetHeight();
            var doorZone = new Rect2I(portalX, ground - portalHeight, portalWidth, portalHeight);
            int leftEnd = Math.Max(x, doorZone.Position.X);
            int rightStart = Math.Min(x + width, doorZone.End.X);
            PaintCourse(x, leftEnd, lowerTop, sill, 0);
            PaintCourse(rightStart, x + width, lowerTop, sill, 0);
            Plinth(x, leftEnd);
            Plinth(rightStart, x + width);
            if (usePorch) PaintPortal(porch, doorZone, center, ground, customFits, x, width);
            else
            {
                var visible = doorZone.Intersection(new Rect2I(x, top, width, ground - top));
                if (visible.HasArea())
                {
                    int sourceX = visible.Position.X - portalX + (framedDoor.GetWidth() - portalWidth) / 2;
                    canvas.BlendRect(framedDoor, new Rect2I(sourceX, 0, visible.Size.X, visible.Size.Y), visible.Position);
                }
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

        if (display.HasArea() && loggia is not null)
        {
            // A short offset shadow and dark cheek establish projection from the wall.
            Shade(canvas, new Rect2I(display.Position.X + 3, display.Position.Y + 7,
                Math.Max(1, display.Size.X - 2), 8), .45f);
            Shade(canvas, new Rect2I(display.Position.X + display.Size.X - 5,
                display.Position.Y + 10, 5, display.Size.Y - 12), .36f);
            if (display.Size != loggia.GetSize()) Stamp(canvas, loggia, display);
            else StampNative(canvas, loggia, display.Position);
        }
        if (produce.HasArea())
        {
            Shade(canvas, new Rect2I(produce.Position.X + produce.Size.X - 4,
                produce.Position.Y + 8, 4, produce.Size.Y - 8), .42f);
            StampNative(canvas, materials.Get("produce_counter")!, produce.Position);
        }

        void PaintPortal(Image porch, Rect2I zone, int center, int floorY, bool hasDoorArt,
            int wallLeft, int wallWidth)
        {
            using (var panel = (Image)porch.Duplicate())
            {
                panel.Resize(zone.Size.X, zone.Size.Y, Image.Interpolation.Nearest);
                // Keep the opening centered on the routed threshold, but crop the
                // outer surround to the real wall run when a door is near a corner.
                var visible = zone.Intersection(new Rect2I(wallLeft, zone.Position.Y,
                    wallWidth, zone.Size.Y));
                if (visible.HasArea())
                {
                    var source = new Rect2I(visible.Position.X - zone.Position.X, 0,
                        visible.Size.X, visible.Size.Y);
                    canvas.BlendRect(panel, source, visible.Position);
                }
            }
            // Reuse only the wooden leaf from the old framed door. The porch now owns
            // the jamb and arch, while the open center remains the one real entrance.
            if (hasDoorArt) return;
            var door = materials.Get("door_oak")!;
            var leaf = door.GetRegion(new Rect2I(19, 7, Math.Min(34, door.GetWidth() - 19),
                Math.Min(58, door.GetHeight() - 7)));
            using (leaf)
            {
                int leafWidth = Math.Min(34, leaf.GetWidth());
                int leafHeight = Math.Min(52, leaf.GetHeight());
                leaf.Resize(leafWidth, leafHeight, Image.Interpolation.Nearest);
                StampNative(canvas, leaf, new Vector2I(center - leafWidth / 2, floorY - 14 - leafHeight));
            }
        }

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
            var wall = materials.Get(building.WallFinish)!;
            Repeat(canvas, wall, new Rect2I(left, y, span, courseHeight));

            // A facade is one wall with a measured structural rhythm, rather than a
            // row of individually framed 72px panels. Continuous courses unify it.
            int course = floor == 0 ? 4 : 3;
            Shade(canvas, new Rect2I(left, y, span, course), .2f);
            Shade(canvas, new Rect2I(left, bottom - 2, span, 2), .17f);
            int pier = building.Civic || use is Use.Hall or Use.Shrine ? 5 : 3;
            Shade(canvas, new Rect2I(left, y, pier, courseHeight), .12f);
            Shade(canvas, new Rect2I(right - pier, y, pier, courseHeight), .12f);

            int spacing = floor == 0 ? 122 : 136;
            int count = Math.Max(1, span / spacing);
            const int openingWidth = 52;
            count = Math.Min(count, Math.Max(1, span / (openingWidth + 34)));
            // Portal pixels belong only to the ground course. Upper windows remain clear.
            var reserved = floor == 0 && portal is int p ? new Rect2I(p - 42, y, 84, courseHeight) : new Rect2I();
            bool hasOriel = floor == 1 && use is Use.Home or Use.Inn or Use.Hall && span >= 100 &&
                Mathf.PosMod(building.Style + segment, 3) == 0;
            if (hasOriel)
            {
                var orielAsset = materials.Get("bracket_oriel")!;
                var orielZone = new Rect2I(left + span / 2 - orielAsset.GetWidth() / 2,
                    y + (courseHeight - orielAsset.GetHeight()) / 2, orielAsset.GetWidth(), orielAsset.GetHeight());
                reserved = reserved.HasArea() ? reserved.Merge(orielZone) : orielZone;
            }
            bool hasFrame = floor > 0 && !hasOriel && span >= 120 &&
                use is Use.Home or Use.Inn or Use.Shop or Use.Workshop &&
                building.Style % 3 != 0;
            Rect2I frameZone = default;
            if (hasFrame)
            {
                var frame = materials.Get("frame_braced")!;
                int frameWidth = Math.Min(94, Math.Min(span - 16, Math.Max(78, span / 3)));
                frameZone = new Rect2I(left + (span - frameWidth) / 2, bottom - frame.GetHeight(),
                    frameWidth, frame.GetHeight());
                Stamp(canvas, frame, frameZone);
                reserved = reserved.HasArea() ? reserved.Merge(frameZone) : frameZone;
            }
            if (floor == 0 && display.HasArea()) reserved = reserved.HasArea()
                ? reserved.Merge(display) : display;
            if (floor == 0 && produce.HasArea()) reserved = reserved.HasArea()
                ? reserved.Merge(produce) : produce;
            if (floor == 0 && building.WallMaterial == "stone" && span >= 90)
            {
                int chainWidth = materials.Get("stone_chain")!.GetWidth();
                var corners = new Rect2I(left, y, chainWidth, courseHeight)
                    .Merge(new Rect2I(right - chainWidth, y, chainWidth, courseHeight));
                reserved = reserved.HasArea() ? reserved.Merge(corners) : corners;
            }
            var positions = new System.Collections.Generic.List<int>();
            for (int i = 0; i < count; i++)
            {
                int center = left + span * (i + 1) / (count + 1);
                string key = building.Civic || building.WallMaterial == "stone" ? "lancet_glass" :
                    Mathf.PosMod(building.Style + segment + floor + i, 6) == 0 ? "casement_leaded" :
                    Mathf.PosMod(building.Style + segment + floor + i, 4) == 0 ? "window_oak" :
                    use is Use.Shop or Use.Workshop or Use.Storehouse ? "casement_indigo" :
                    use == Use.Inn ? "casement_herb" :
                    building.Style % 2 == 0 ? "casement_herb" : "casement_indigo";
                var opening = materials.Get(key)!;
                var aperture = new Rect2I(center - opening.GetWidth() / 2,
                    y + (courseHeight - opening.GetHeight()) / 2, opening.GetWidth(), opening.GetHeight());
                if (reserved.HasArea() && aperture.Intersects(reserved)) continue;
                if (aperture.Position.X < left + pier + 5 || aperture.End.X > right - pier - 5) continue;
                positions.Add(center);
                StampNative(canvas, opening, aperture.Position);
                // Recess shadow touches the frame edge; no detached ornamental strips.
                Shade(canvas, new Rect2I(aperture.Position.X, aperture.Position.Y, aperture.Size.X, 2), .36f);
                Shade(canvas, new Rect2I(aperture.Position.X, aperture.End.Y - 2, aperture.Size.X, 2), .2f);
                if (floor > 0 && key == "window_oak" && building.Style % 3 == 0)
                    DrawArch(canvas, aperture, new Color("#765f4d"));
                if (building.WallMaterial == "timber" && floor == 0 && (building.Style + segment) % 2 == 0)
                    DrawBrace(canvas, aperture.Position.X - 3, aperture.End.Y - 3,
                        Math.Min(aperture.Position.X + 12, left + span / 3), aperture.End.Y - 13);
            }

            if (hasFrame && frameZone.HasArea())
            {
                string key = use is Use.Shop or Use.Workshop or Use.Storehouse ? "casement_indigo" : "casement_herb";
                var featuredWindow = materials.Get(key)!;
                var windowPos = new Vector2I(frameZone.GetCenter().X - featuredWindow.GetWidth() / 2,
                    bottom - 15 - featuredWindow.GetHeight());
                StampNative(canvas, featuredWindow, windowPos);
            }

            if (floor == 0 && use is Use.Shop or Use.Inn && positions.Count > 0 && building.Style % 2 == 0)
            {
                var awning = materials.Get("awning")!;
                int center = positions[positions.Count / 2];
                Stamp(canvas, awning, new Rect2I(center - awning.GetWidth() / 2,
                    y + Math.Max(0, courseHeight / 2 - awning.GetHeight() / 2), awning.GetWidth(), awning.GetHeight()));
            }

            if (hasOriel)
            {
                int center = left + span / 2;
                var oriel = materials.Get("bracket_oriel")!;
                // The cheek shadows expose the projection depth; only one oriel anchors
                // a whole frontage, leaving the neighboring wall courses continuous.
                int ox = center - oriel.GetWidth() / 2;
                int oy = y + (courseHeight - oriel.GetHeight()) / 2;
                Shade(canvas, new Rect2I(ox - 5, oy + 8, oriel.GetWidth() + 10, 8), .43f);
                Shade(canvas, new Rect2I(ox - 4, oy + 15, 4, oriel.GetHeight() - 17), .38f);
                StampNative(canvas, oriel, new Vector2I(ox, oy));
            }

            if (building.WallMaterial == "stone" && floor == 0 && span >= 90)
            {
                var chain = materials.Get("stone_chain")!;
                StampNative(canvas, chain, new Vector2I(left, y + 5));
                StampNative(canvas, chain, new Vector2I(right - chain.GetWidth(), y + 5));
            }

            // The low annex marks a real jetty on its taller companion wing. Place
            // several native braces edge-to-edge across that wing's upper floor.
            if (floor == 1 && building.HasLowWing && !building.LowWing && span >= 160)
            {
                var brackets = materials.Get("jetty_brackets")!;
                int runCount = span / brackets.GetWidth();
                if (runCount >= 2)
                {
                    int runWidth = runCount * brackets.GetWidth();
                    int start = left + (span - runWidth) / 2;
                    for (int i = 0; i < runCount; i++)
                        StampNative(canvas, brackets,
                            new Vector2I(start + i * brackets.GetWidth(), bottom - brackets.GetHeight()));
                }
            }

            // Slightly projecting upper floors sit on occasional short corbels.
            if (floor == 1 && span >= 110)
            {
                int supports = Math.Max(2, span / 96);
                for (int i = 0; i < supports; i++)
                {
                    int cx = left + span * (i + 1) / (supports + 1);
                    var corbel = new Rect2I(cx - 3, bottom - 4, 6, 5);
                    Shade(canvas, corbel, .28f);
                }
            }
        }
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

    private static void StampNative(Image canvas, Image texture, Vector2I position)
    {
        var destination = new Rect2I(position, texture.GetSize()).Intersection(new Rect2I(Vector2I.Zero, canvas.GetSize()));
        if (!destination.HasArea()) return;
        var source = new Rect2I(destination.Position - position, destination.Size);
        canvas.BlendRect(texture, source, destination.Position);
    }

    private static void DrawBrace(Image canvas, int x0, int y0, int x1, int y1)
    {
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        if (steps == 0) return;
        var timber = new Color("#715a45");
        for (int i = 0; i <= steps; i++)
        {
            int x = x0 + (x1 - x0) * i / steps;
            int y = y0 + (y1 - y0) * i / steps;
            if (x < 0 || y < 0 || x >= canvas.GetWidth() || y >= canvas.GetHeight()) continue;
            var original = canvas.GetPixel(x, y);
            if (original.A > .99f) canvas.SetPixel(x, y, original.Lerp(timber, .34f));
        }
    }

    private static void DrawArch(Image canvas, Rect2I opening, Color ink)
    {
        int width = opening.Size.X;
        int y = opening.Position.Y;
        for (int x = 0; x < width; x++)
        {
            int edgeDistance = Math.Min(x, width - 1 - x);
            int lift = Math.Min(4, edgeDistance / 3);
            int px = opening.Position.X + x;
            int py = y - 1 - lift;
            if (px < 0 || py < 0 || px >= canvas.GetWidth() || py >= canvas.GetHeight()) continue;
            var original = canvas.GetPixel(px, py);
            if (original.A > .99f) canvas.SetPixel(px, py, original.Lerp(ink, .36f));
        }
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
