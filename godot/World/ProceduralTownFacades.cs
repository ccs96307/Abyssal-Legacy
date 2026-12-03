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
        int projectedWallHeight = TownProjection.ScreenHeight(wallHeight);
        if (massingOnly)
        {
            PaintMassing(canvas, structure, origin, projectedWallHeight);
            return;
        }
        // Recesses, returns and the main frontage use the actual exposed footprint edges.
        foreach (var row in structure.Cells.GroupBy(c => c.Y).OrderBy(group => group.Key))
        {
            int ground = Mathf.RoundToInt(TownProjection.LocalGround(
                new Vector2(0, (row.Key + 1) * Tile), origin).Y);
            int top = ground - projectedWallHeight;
            foreach (var cell in row)
            {
                if (!structure.Cells.Contains(cell + Vector2I.Left))
                    Return(cell.X * Tile - origin.X, false);
                if (!structure.Cells.Contains(cell + Vector2I.Right))
                    Return((cell.X + 1) * Tile - origin.X - 9, true);
            }

            void Return(int x, bool east)
            {
                var rect = new Rect2I(x, top, 9, projectedWallHeight);
                PaintWall(canvas, materials, structure, rect);
                Shade(canvas, rect, east ? .16f : .08f);
            }

            var footprint = structure.Building.FootprintCells;
            var frontage = row.Where(c => !structure.Cells.Contains(c + Vector2I.Down))
                .Select(c => (X: c.X, Join: footprint.Contains(c + Vector2I.Down)
                    || structure.SharedEdges.Contains((c, Vector2I.Down))))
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
                PaintRun(canvas, structure, materials, x, top, ground, width, portal);
            }
        }
    }

    private static void PaintMassing(Image canvas, TownStructure structure, Vector2I origin,
        int wallHeight)
    {
        foreach (var row in structure.Cells.GroupBy(c => c.Y).OrderBy(group => group.Key))
        {
            int ground = Mathf.RoundToInt(TownProjection.LocalGround(
                new Vector2(0, (row.Key + 1) * Tile), origin).Y);
            int top = ground - wallHeight;
            foreach (var cell in row)
            {
                if (!structure.Cells.Contains(cell + Vector2I.Left))
                    Fill(new Rect2I(cell.X * Tile - origin.X, top, 9, wallHeight), TownMassingPalette.Side);
                if (!structure.Cells.Contains(cell + Vector2I.Right))
                    Fill(new Rect2I((cell.X + 1) * Tile - origin.X - 9, top, 9, wallHeight), TownMassingPalette.Side);
            }

            var frontage = row.Where(c => !structure.Cells.Contains(c + Vector2I.Down)).OrderBy(c => c.X).ToArray();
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
                    int height = TownProjection.ScreenHeight(structure.DoorHeight);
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
        var area = new Rect2I(x, top, width, ground - top);
        PaintWall(canvas, materials, structure, area);
        // A quiet rendered joint keeps the split volume finished while keeping its
        // seam free of street-facing openings, doors, and display pieces.
        int belt = ground - TownProjection.ScreenHeight(TownStructure.GroundStorey);
        if (structure.WallMaterial == "timber")
        {
            DrawBeam(canvas, new Rect2I(x, top, width, 4));
            DrawBeam(canvas, new Rect2I(x, belt - 2, width, 4));
            DrawBeam(canvas, new Rect2I(x, ground - 5, width, 3));
            DrawBeam(canvas, new Rect2I(x, top, 5, ground - top));
            DrawBeam(canvas, new Rect2I(x + width - 5, top, 5, ground - top));
        }
        else
        {
            Shade(canvas, new Rect2I(x, top + 3, width, 3), .12f);
            Shade(canvas, new Rect2I(x, belt - 2, width, 3), .12f);
            Shade(canvas, new Rect2I(x, ground - 5, width, 3), .1f);
            Shade(canvas, new Rect2I(x, top, 3, ground - top), .08f);
            Shade(canvas, new Rect2I(x + width - 3, top, 3, ground - top), .08f);
        }

        // The taller volume's wall over a lower annex is a real upper-storey
        // frontage, not a blank party seam. Keep its openings above the low
        // roofline and reuse the same windows as the exposed street façade.
        int upperFloorTop = top;
        for (int floor = structure.Storeys - 1; floor >= 1; floor--)
        {
            int courseHeight = TownProjection.ScreenHeight(TownStructure.UpperStorey);
            int count = Math.Max(1, width / 126);
            string key = structure.Civic || structure.WallMaterial == "stone" ? "lancet_glass" : "clean_casement";
            var opening = materials.Get(key) ?? materials.Get("casement_herb")!;
            for (int i = 0; i < count; i++)
            {
                int center = x + width * (i + 1) / (count + 1);
                int openingHeight = Math.Min(ProjectedHeight(opening), courseHeight - 4);
                var aperture = new Rect2I(center - opening.GetWidth() / 2,
                    upperFloorTop + (courseHeight - openingHeight) / 2,
                    opening.GetWidth(), openingHeight);
                StampProjected(canvas, opening, aperture.Position, aperture.Size.Y);
                Shade(canvas, new Rect2I(aperture.Position.X, aperture.Position.Y,
                    aperture.Size.X, 2), .24f);
            }
            if (structure.WallMaterial == "timber")
                DrawBeam(canvas, new Rect2I(x, upperFloorTop + courseHeight - 4, width, 4));
            else Shade(canvas, new Rect2I(x, upperFloorTop + courseHeight - 4, width, 3), .12f);
            upperFloorTop += courseHeight;
        }
    }

    private static void PaintRun(Image canvas, TownStructure building, TownBuildingMaterials materials,
        int x, int top, int ground, int width, int? portal)
    {
        PaintWall(canvas, materials, building, new Rect2I(x, top, width, ground - top));
        int groundStoreyHeight = TownProjection.ScreenHeight(TownStructure.GroundStorey);
        int upperStoreyHeight = TownProjection.ScreenHeight(TownStructure.UpperStorey);
        int lowerTop = ground - groundStoreyHeight;
        int sill = ground - TownProjection.ScreenHeight(12);
        var use = building.Building.Use;
        Rect2I? portalOpening = null;
        Rect2I? signBay = null;
        if (portal is int center)
        {
            var door = materials.Get(use == Use.Workshop && width >= 2 * Tile
                ? "civic_workshop_door" : "civic_door")!;
            // Keep the entire frame within this frontage run. The door remains
            // usable at an edge threshold by shifting its visual frame inward;
            // the routed threshold itself stays fixed and falls under a leaf.
            int portalClearance = width <= Tile ? 2 : 4;
            Rect2I module = PortalModuleBounds(center, x, width, door.GetWidth(), portalClearance);
            int portalWidth = module.Size.X;
            int portalX = module.Position.X;
            int portalHeight = PortalModuleHeight(door.GetHeight(), door.GetWidth(), portalWidth,
                building.DoorHeight, groundStoreyHeight);
            var doorZone = new Rect2I(portalX, ground - portalHeight, portalWidth, portalHeight);
            portalOpening = doorZone;
            int leftEnd = Math.Max(x, doorZone.Position.X);
            int rightStart = Math.Min(x + width, doorZone.End.X);
            // Fit the inn key to a real ground-floor bay. Reserve its
            // silhouette before placing windows and let the eave cover it.
            var key = use == Use.Inn ? materials.Get("key_sign") : null;
            bool leftKey = leftEnd - x >= 40;
            if (key is not null && (leftKey || x + width - rightStart >= 40))
                signBay = new Rect2I(leftKey ? leftEnd - 34 : rightStart + 6, lowerTop + 10, 28, 23);
            PaintCourse(x, leftEnd, lowerTop, sill, 0);
            PaintCourse(rightStart, x + width, lowerTop, sill, 0);
            if (key is not null && signBay is { } bay)
            {
                using var sign = (Image)key.Duplicate();
                if (!leftKey) sign.FlipX();
                StampProjected(canvas, sign, bay.Position, bay.Size.Y, bay.Size.X);
            }
            Plinth(x, leftEnd);
            Plinth(rightStart, x + width);
            StampProjected(canvas, door, doorZone.Position, portalHeight, portalWidth);
        }
        else
        {
            PaintCourse(x, x + width, lowerTop, sill, 0);
            Plinth(x, x + width);
        }

        for (int floor = 1; floor < building.Storeys; floor++)
        {
            int bottom = lowerTop - (floor - 1) * upperStoreyHeight;
            PaintCourse(x, x + width, bottom - upperStoreyHeight, bottom, floor);
            Shade(canvas, new Rect2I(x, bottom, width, 4), .17f);
        }
        if (building.WallMaterial == "plaster")
        {
            // Upright corner posts carry the wall plate. Keep the plaster bays
            // open so the frame, portal and windows read from walking distance.
            CornerPost(x);
            CornerPost(x + width - 4);
            DrawBeam(canvas, new Rect2I(x, top, width, 4));
            if (building.Storeys > 1)
                DrawBeam(canvas, new Rect2I(x, lowerTop - 2, width, 4));
        }
        Shade(canvas, new Rect2I(x, top + 3, width, 4), .21f);
        Shade(canvas, new Rect2I(x, top + 7, width, 3), .08f);

        void CornerPost(int postX)
        {
            var post = new Rect2I(postX, top, 4, sill - top);
            if (portalOpening is not Rect2I opening || !post.Intersects(opening))
            {
                DrawBeam(canvas, post);
                return;
            }
            // The portal's own jamb is the ground-floor frame where it meets a
            // corner post. Stop the post at the lintel instead of painting over
            // the routed doorway's surround.
            int upperEnd = Math.Min(post.End.Y, opening.Position.Y);
            if (upperEnd > post.Position.Y)
                DrawBeam(canvas, new Rect2I(post.Position.X, post.Position.Y,
                    post.Size.X, upperEnd - post.Position.Y));
            int lowerStart = Math.Max(post.Position.Y, opening.End.Y);
            if (post.End.Y > lowerStart)
                DrawBeam(canvas, new Rect2I(post.Position.X, lowerStart,
                    post.Size.X, post.End.Y - lowerStart));
        }

        void Plinth(int left, int right)
        {
            if (right <= left) return;
            var area = new Rect2I(left, sill, right - left, ground - sill);
            Color stone = building.WallMaterial == "stone" ? new Color("#c5b28d")
                : building.WallMaterial == "timber" ? new Color("#a77b4a")
                : new Color("#d8c9a9");
            Fill(canvas, area, stone);
            Shade(canvas, new Rect2I(left, ground - 2, right - left, 2), .1f);
        }

        void PaintCourse(int left, int right, int y, int bottom, int floor)
        {
            int span = right - left;
            if (span < 5) return;
            int courseHeight = bottom - y;
            var courseArea = new Rect2I(left, y, span, courseHeight);
            PaintWall(canvas, materials, building, courseArea);

            // A facade is one wall with a measured structural rhythm, rather than a
            // row of individually framed 72px panels. Continuous courses unify it.
            int course = floor == 0 ? 4 : 3;
            int pier = building.WallMaterial == "timber" ? 5
                : building.Civic || use is Use.Hall or Use.Shrine ? 5 : 3;
            if (building.WallMaterial == "timber")
            {
                DrawBeam(canvas, new Rect2I(left, y, span, course));
                DrawBeam(canvas, new Rect2I(left, y, pier, courseHeight));
                DrawBeam(canvas, new Rect2I(right - pier, y, pier, courseHeight));
            }
            else
            {
                Shade(canvas, new Rect2I(left, y, span, course), .12f);
                Shade(canvas, new Rect2I(left, bottom - 2, span, 2), .1f);
                Shade(canvas, new Rect2I(left, y, pier, courseHeight), .08f);
                Shade(canvas, new Rect2I(right - pier, y, pier, courseHeight), .08f);
            }

            if (building.Building.IsPlazaFront && portal is int gate)
            {
                // Keep the same flanking window axes on all floors. Never
                // stamp half an aperture behind the clock pilasters.
                var glass = materials.Get("civic_lancet")!;
                foreach (var (l,r) in new[] { (x + 4, gate - 45), (gate + 45, x + width - 4) })
                {
                    if (l < left || r > right || r - l < 24) continue;
                    int ww = Math.Min(36, r-l-2);
                    int hh = Math.Min(courseHeight - 5, 39);
                    StampProjected(canvas,glass,new((l+r-ww)/2,y+(courseHeight-hh)/2),hh,ww);
                }
                return;
            }
            int spacing = floor == 0 ? 122 : 136;
            int count = Math.Max(1, span / spacing);
            const int openingWidth = 52;
            count = Math.Min(count, Math.Max(1, span / (openingWidth + 34)));
            // Portal pixels belong only to the ground course. Upper windows remain clear.
            int portalHalf = use == Use.Workshop ? 28 : 24;
            var reserved = floor == 0 && portal is int p
                ? new Rect2I(p - portalHalf, y, portalHalf * 2, courseHeight) : new Rect2I();
            for (int i = 0; i < count; i++)
            {
                int center = left + span * (i + 1) / (count + 1);
                string key = floor == 0 && use == Use.Shop ? "civic_shop" :
                    building.Civic || building.WallMaterial == "stone" ? "civic_lancet" :
                    use is Use.Workshop or Use.Storehouse ? "clean_casement" : "civic_window";
                var opening = materials.Get(key) ?? materials.Get("casement_indigo")!;
                int openingMargin = floor == 0 && use == Use.Shop ? 1 : 5;
                int windowWidth = Math.Min(opening.GetWidth(), span - 2 * (pier + openingMargin));
                if (windowWidth < (key == "civic_shop" ? 40 : 26)) continue;
                int openingHeight = Math.Min(ProjectedHeight(opening) * windowWidth / opening.GetWidth(), courseHeight - 4);
                var aperture = new Rect2I(center - windowWidth / 2,
                    y + (courseHeight - openingHeight) / 2, windowWidth, openingHeight);
                if (floor == 0 && signBay is { } sign && sign.Grow(3).Intersects(aperture)) continue;
                if (reserved.HasArea() && aperture.Intersects(reserved)) continue;
                if (aperture.Position.X < left + pier + openingMargin ||
                    aperture.End.X > right - pier - openingMargin) continue;
                StampProjected(canvas, opening, aperture.Position, aperture.Size.Y, aperture.Size.X);
            }
        }
    }

    internal static Rect2I PortalModuleBounds(int center, int runX, int runWidth, int assetWidth, int clearance)
    {
        int moduleWidth = Math.Min(assetWidth, Math.Max(1, runWidth - 2 * clearance));
        int minimumX = runX + clearance;
        int maximumX = runX + runWidth - moduleWidth - clearance;
        int moduleX = Mathf.Clamp(center - moduleWidth / 2, minimumX, maximumX);
        return new Rect2I(moduleX, 0, moduleWidth, 0);
    }

    internal static int PortalModuleHeight(int sourceHeight, int sourceWidth, int moduleWidth,
        int requestedDoorHeight, int groundStoreyHeight) => Math.Clamp(
            TownProjection.ScreenHeight(sourceHeight * moduleWidth / (float)sourceWidth),
            Math.Min(TownProjection.ScreenHeight(requestedDoorHeight), groundStoreyHeight - 2),
            groundStoreyHeight - 2);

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

    private static void PaintWall(Image canvas, TownBuildingMaterials materials, TownStructure structure, Rect2I area)
    {
        Image? wall = materials.Get(structure.WallFinish);
        if (wall is not null) Repeat(canvas, wall, area);
    }

    private static void DrawBeam(Image canvas, Rect2I area)
    {
        Fill(canvas, area, new Color("#845632"));
        if (area.Size.X >= 2 && area.Size.Y > 0)
            Fill(canvas, new Rect2I(area.Position.X, area.Position.Y, area.Size.X, 1), new Color("#c28b4c"));
        if (area.Size.Y >= 2)
            Fill(canvas, new Rect2I(area.Position.X, area.Position.Y + 1, 1, area.Size.Y - 1), new Color("#a96e3c"));
        if (area.Size.X >= 2)
            Fill(canvas, new Rect2I(area.End.X - 1, area.Position.Y, 1, area.Size.Y), new Color("#67452f"));
    }

    private static void Fill(Image canvas, Rect2I area, Color color)
    {
        area = area.Intersection(new Rect2I(Vector2I.Zero, canvas.GetSize()));
        if (area.HasArea()) canvas.FillRect(area, color);
    }

    private static void StampNative(Image canvas, Image texture, Vector2I position)
    {
        var destination = new Rect2I(position, texture.GetSize()).Intersection(new Rect2I(Vector2I.Zero, canvas.GetSize()));
        if (!destination.HasArea()) return;
        var source = new Rect2I(destination.Position - position, destination.Size);
        canvas.BlendRect(texture, source, destination.Position);
    }

    private static int ProjectedHeight(Image texture) => TownProjection.ScreenHeight(texture.GetHeight());

    private static void StampProjected(Image canvas, Image texture, Vector2I position,
        int? targetHeight = null, int? targetWidth = null)
    {
        int height = targetHeight ?? ProjectedHeight(texture);
        int width = targetWidth ?? texture.GetWidth();
        if (height == texture.GetHeight() && width == texture.GetWidth())
        {
            StampNative(canvas, texture, position);
            return;
        }
        using var projected = (Image)texture.Duplicate();
        projected.Resize(width, height, Image.Interpolation.Bilinear);
        StampNative(canvas, projected, position);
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
