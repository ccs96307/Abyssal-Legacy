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
        int belt = ground - TownProjection.ScreenHeight(structure.BaseStorey);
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
            int count = Math.Max(1, width / 60);
            TownCarvedBays.Finish(canvas, structure, new Rect2I(x, upperFloorTop, width, courseHeight), false);
            string key = structure.Civic || structure.WallMaterial == "stone" ? "lancet_glass" : "clean_casement";
            var opening = materials.Get(key) ?? materials.Get("casement_herb")!;
            for (int i = 0; i < count; i++)
            {
                int center = x + width * (2 * i + 1) / (2 * count);
                int ww = Math.Min(opening.GetWidth(), width / count - 16);
                if (ww < 19) continue;
                int openingHeight = Math.Min(ProjectedHeight(opening) * ww / opening.GetWidth(), courseHeight - 7);
                var aperture = new Rect2I(center - ww / 2,
                    upperFloorTop + 2 + (courseHeight - openingHeight) / 2, ww, openingHeight);
                StampProjected(canvas, opening, aperture.Position, openingHeight, ww);
                structure.Windows?.Capture(canvas, aperture, key);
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
        int groundStoreyHeight = TownProjection.ScreenHeight(building.BaseStorey);
        int upperStoreyHeight = TownProjection.ScreenHeight(TownStructure.UpperStorey);
        int lowerTop = ground - groundStoreyHeight;
        int sill = ground - TownProjection.ScreenHeight(12);
        var use = building.Building.Use;
        bool gallery = use == Use.Inn && width >= 96
            || use == Use.Home && portal.HasValue && width >= 192;
        Rect2I? signBay = null;
        var trade = building.Building.Trade;
        var emblem = use == Use.Shop && portal.HasValue
            ? materials.Get(trade.ToString().ToLowerInvariant() + "_emblem") : null;

        if (portal is int center)
        {
            // Scale the arch with the ground floor; retain the hinge clearance
            // on narrow corner bays and leave the workshop double leaf intact.
            string doorKey = use == Use.Workshop && width >= 2 * Tile
                ? "civic_workshop_door" : "civic_door";
            var door = materials.Get(doorKey) ?? materials.Get("civic_door")!;
            // Keep the entire frame within this frontage run. The door remains
            // usable at an edge threshold by shifting its visual frame inward;
            // the routed threshold itself stays fixed and falls under a leaf.
            int portalClearance = width <= Tile ? 2 : 4;
            bool paired = door.GetWidth() > 40;
            int desiredWidth = paired ? door.GetWidth()
                : Math.Min(50, Mathf.RoundToInt(door.GetWidth() * building.BaseStorey / (float)TownStructure.GroundStorey));
            Rect2I module = PortalModuleBounds(center, x, width, desiredWidth, portalClearance);
            int portalWidth = module.Size.X;
            int portalX = module.Position.X;
            int portalHeight = PortalModuleHeight(door.GetHeight(), door.GetWidth(), portalWidth,
                building.DoorHeight, groundStoreyHeight);
            var doorZone = new Rect2I(portalX, ground - portalHeight, portalWidth, portalHeight);
            int leftEnd = Math.Max(x, doorZone.Position.X);
            int rightStart = Math.Min(x + width, doorZone.End.X);
            // Fit the inn key to a real ground-floor bay. Reserve its
            // silhouette before placing windows and let the eave cover it.
            var key = use == Use.Inn ? materials.Get("key_sign") : null;
            bool leftKey = leftEnd - x >= 40;
            if (key is not null && (leftKey || x + width - rightStart >= 40))
                signBay = new Rect2I(leftKey ? leftEnd - 34 : rightStart + 6, lowerTop + 10, 28, 23);
            if (emblem != null)
            {
                if (leftEnd - x >= 36)
                    signBay = new Rect2I(leftEnd - 33, lowerTop + 12, 30, 35);
                else if (x + width - rightStart >= 36)
                    signBay = new Rect2I(rightStart + 3, lowerTop + 12, 30, 35);
                else if (building.Storeys > 1)
                    signBay = new Rect2I(x + (width - 30) / 2, lowerTop - 37, 30, 35);
            }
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
            building.RecordPortal?.Invoke(doorZone, paired);
            if (!building.Civic && use != Use.Workshop)
                DressHouseDoor(canvas, building, doorZone, ground);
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
            if (gallery && floor == 1)
                TimberGallery(canvas, x + 4, bottom, width - 8, building.Style);
        }
        if (emblem != null && signBay is { } shield)
            TradeSign(canvas, shield.Position, emblem, trade);
        int eaveShade = gallery && building.Storeys == 2 ? 9 : 15;
        for (int d = 0; d < eaveShade; d++)
            Shade(canvas, new Rect2I(x, top + d, width, 1), .40f * (eaveShade - d) / eaveShade);

        if (emblem != null && signBay is { } marked)
            building.Windows?.Capture(canvas, new Rect2I(marked.Position + new Vector2I(3, 9),
                new Vector2I(24, 22)), "trade_enamel");

        void Plinth(int left, int right)
        {
            if (right <= left) return;
            var area = new Rect2I(left, sill, right - left, ground - sill);
            Fill(canvas, area, new Color("#766057"));
            for (int u = left; u < right; u += 18)
            {
                int w = Math.Min(17, right - u);
                Color block = (u / 18 % 3 == 0) ? new("#b59980") : new("#c1ab8d");
                Fill(canvas, new Rect2I(u, sill + 1, w, ground - sill - 3), block);
                Fill(canvas, new Rect2I(u, sill + 1, w, 1), new Color("#e9d1ac"));
            }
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
                    var bay = new Rect2I((l+r-ww)/2,y+(courseHeight-hh)/2,ww,hh);
                    StampProjected(canvas,glass,bay.Position,hh,ww);
                    building.Windows?.Capture(canvas, bay, "civic_lancet");
                }
                return;
            }
            if (!building.Building.IsPlazaFront)
                TownCarvedBays.Finish(canvas,building,courseArea,floor == 0);
            if (floor == 0 && signBay is { } hanging && courseArea.Intersects(hanging))
            {
                if (hanging.GetCenter().X > left + span / 2) right = hanging.Position.X - 3;
                else left = hanging.End.X + 3;
                span = right - left;
            }
            // The back of a one-cell courtyard cannot carry a full shop bay.
            // Seat a slim stairwell light between its exposed corner posts.
            if (portal is null && width == Tile && span == Tile && courseHeight >= 26)
            {
                var glass = materials.Get("civic_lancet")!;
                int h = Math.Min(floor==0 ? 35 : 24, courseHeight-8);
                var bay = new Rect2I(left+6, y+(courseHeight-h)/2,20,h);
                StampProjected(canvas,glass,bay.Position,h,20);
                building.Windows?.Capture(canvas,bay,"civic_lancet");
                return;
            }
            int count = Math.Max(1, span / (floor == 0 ? 88 : 76));
            // Portal pixels belong only to the ground course. Upper windows remain clear.
            int portalHalf = use == Use.Workshop ? 28 : 24;
            var reserved = floor == 0 && portal is int p
                ? new Rect2I(p - portalHalf, y, portalHalf * 2, courseHeight) : new Rect2I();
            for (int i = 0; i < count; i++)
            {
                int center = left + span * (2 * i + 1) / (2 * count);
                string key = floor == 0 && use == Use.Shop
                    ? (center > portal && portal - x >= 70 ? "casement_herb" : "civic_shop") :
                    building.Civic || building.WallMaterial == "stone" ? "civic_lancet" :
                    use is Use.Workshop or Use.Storehouse ? "clean_casement" :
                    gallery && floor == 1 ? "casement_indigo" :
                    use == Use.Home && floor > 0 && building.Style % 3 == 2 ? "clean_casement" :
                    use == Use.Farmhouse ? "casement_herb" : (building.Style % 3) switch
                    {
                        0 => "clean_casement",
                        1 => "casement_indigo",
                        _ => "casement_herb",
                    };
                // Keep complete shop displays in broad bays. Small frontages and
                // upper stories get lighter openings with their original surrounds.
                if (span / count >= 62 && floor == 0 && !building.Civic)
                {
                    key = use switch
                    {
                        Use.Shop => trade switch
                        {
                            ShopTrade.Herbalist => i % 2 == 0 ? "herbal_loggia" : "bay_apothecary",
                            ShopTrade.Bakery => "market_bay_fitting",
                            ShopTrade.Chartmaker => "bay_oriel",
                            _ => "civic_shop",
                        },
                        Use.Inn => "bay_oriel",
                        Use.Home when building.LowWing => building.Style % 3 == 1
                            ? "clean_casement" : "casement_herb",
                        Use.Storehouse => center > portal || i != 0 ? "clean_casement" : "bay_loading",
                        Use.Workshop => center < portal && i == 0 ? "bay_loading"
                            : building.Style % 2 == 0 ? "bay_apothecary" : "bay_oriel",
                        Use.Guardhouse => "bay_tracery",
                        _ => (building.Style % 3) switch { 0 => "bay_shutters", 1 => "bay_flowers", _ => "bay_oriel" },
                    };
                }
                var opening = materials.Get(key) ?? materials.Get("casement_indigo")!;
                int openingMargin = floor == 0 && use == Use.Shop ? 1 : 5;
                int windowWidth = Math.Min(Math.Min(72, opening.GetWidth()), span / count - 2 * (pier + openingMargin));
                if (windowWidth < (key == "civic_shop" ? 40 : 26)) continue;
                int openingHeight = Math.Min(ProjectedHeight(opening) * windowWidth / opening.GetWidth(), courseHeight - 4);
                var aperture = new Rect2I(center - windowWidth / 2,
                    y + (gallery && floor == 1 ? 5 : (courseHeight - openingHeight) / 2), windowWidth, openingHeight);
                if (signBay is { } sign && sign.Grow(3).Intersects(aperture)) continue;
                if (reserved.HasArea() && aperture.Intersects(reserved)) continue;
                if (aperture.Position.X < left + pier + openingMargin ||
                    aperture.End.X > right - pier - openingMargin) continue;
                Shade(canvas, new Rect2I(aperture.Position + new Vector2I(2, 3), aperture.Size), .21f);
                StampProjected(canvas, opening, aperture.Position, aperture.Size.Y, aperture.Size.X);
                building.Windows?.Capture(canvas, aperture, key);
                // A narrow dressed sill anchors each opening. The tiny colored
                // end caps carry the shop, inn, or workshop identity at street scale.
                if (!building.Civic && aperture.End.Y + 3 < bottom)
                {
                    Color enamel = use switch
                    {
                        Use.Shop => new Color("#347784"),
                        Use.Inn => new Color("#a05d39"),
                        Use.Workshop => new Color("#637a55"),
                        Use.Guardhouse => new Color("#40536d"),
                        Use.Farmhouse => new Color("#b7833d"),
                        _ => new Color("#80604a"),
                    };
                    Fill(canvas, new Rect2I(aperture.Position.X - 2, aperture.End.Y,
                        aperture.Size.X + 4, 2), new Color("#f0d9aa"));
                    Fill(canvas, new Rect2I(aperture.Position.X, aperture.End.Y + 2,
                        aperture.Size.X, 1), new Color("#8b6848"));
                    Fill(canvas, new Rect2I(center - 2, aperture.End.Y + 3, 4, 2), enamel);
                    Fill(canvas, new Rect2I(center - 1, aperture.End.Y + 3, 1, 1), new Color("#f2c76d"));
                }
            }
        }
    }

    // Keep the balcony on the upper course, clear of the arch and the inn
    // key. Draw after glass capture so opaque posts interrupt night emission.
    private static void TimberGallery(Image art, int x, int y, int width, int style)
    {
        Color ink = new("492c32"), oak = new("9a553d"), lit = new("df9958"),
            brass = new("f9d68a"), cloth = style % 2 == 0 ? new("236876") : new("87304b");
        void Box(int u, int v, int w, int h, Color c) =>
            Fill(art, new Rect2I(x+u,y+v,w,h),c);

        Shade(art,new Rect2I(x,y-12,width,12),.25f);
        Box(0,-3,width,3,ink);
        Box(1,-2,width-2,2,oak);
        Box(2,-2,width-4,1,lit);
        int bays = Math.Max(2, (width+22)/48);
        for (int n=0; n<=bays; n++)
        {
            int post = 3 + (width-7)*n/bays;
            if (n < bays)
            {
                int end = 3 + (width-7)*(n+1)/bays;
                int bars = (end-post)/7;
                for (int j=1; j<bars; j++)
                {
                    int u = post+(end-post)*j/bars;
                    Box(u-1,-10,3,8,ink);
                    Box(u-1,-10,2,7,oak);
                    Box(u-1,-8,1,4,lit);
                }
                Box(post,-13,end-post,4,ink);
                Box(post,-13,end-post,1,lit);
                Box(post,-12,end-post,2,oak);
                if (n==0 || n==bays-1)
                {
                    int mid=(post+end)/2;
                    for (int u=-7;u<=7;u++)
                    {
                        int h=12-Math.Abs(u)/2;
                        Box(mid+u,-13,1,h+1,ink);
                        Box(mid+u,-13,1,h,Math.Abs(u)==6 ? lit : cloth);
                        Box(mid+u,h-14,1,1,brass);
                    }
                    Box(mid-1,-8,3,3,brass);
                    Box(mid,-10,1,7,brass);
                }
            }
            Box(post-2,-15,5,15,ink);
            Box(post-1,-14,3,14,oak);
            Box(post-1,-14,1,13,lit);
            Box(post-3,-15,7,3,ink);
            Box(post-2,-16,5,2,lit);
            Box(post-1,-16,2,1,brass);
        }
    }

    private static void TradeSign(Image wall, Vector2I origin, Image emblem, ShopTrade trade)
    {
        // Wrought bracket, two suspension links and a bevelled enamel board.
        // Paint on the facade so cutaways, roof occlusion and damage apply too.
        void Ink(int x, int y, int w, int h, string rgb) =>
            Fill(wall, new Rect2I(origin + new Vector2I(x, y), new Vector2I(w, h)), new Color(rgb));
        Ink(0,0,30,3,"#382932");
        Ink(1,0,28,1,"#bd8252");
        foreach (int x in new[] { 5,22 })
        {
            Ink(x,1,3,7,"#32252e");
            Ink(x+1,2,1,5,"#e6bb74");
        }
        Ink(2,6,26,29,"#432b32");
        Ink(0,8,30,25,"#382531");
        Ink(2,7,26,26,"#ac7142");
        Ink(2,7,26,1,"#f8cf86");
        Ink(2,8,1,23,"#edb76d");
        Ink(3,9,24,22,trade switch
        {
            ShopTrade.Bakery => "#702d37",
            ShopTrade.Grocer => "#244239",
            ShopTrade.Chartmaker => "#273352",
            _ => "#293547"
        });
        wall.BlendRect(emblem, new Rect2I(Vector2I.Zero, emblem.GetSize()), origin + new Vector2I(4,9));
        Ink(4,31,22,1,"#dba453");
        foreach (int pin in new[] { 4,25 })
        {
            Ink(pin,10,1,1,"#ffe3a0");
            Ink(pin,29,1,1,"#c69251");
        }
        Ink(13,33,4,2,"#895333");
        Ink(14,32,2,2,"#f4ba60");
    }

    private static void DressHouseDoor(Image canvas, TownStructure building, Rect2I door, int ground)
    {
        // Stain the wood only. Preserve the transom, limestone arch and bright ironwork.
        int finish = building.Style % 4;
        for (int y = door.Position.Y + door.Size.Y * 2 / 5; y < ground; y++)
            for (int x = door.Position.X + door.Size.X / 4; x < door.End.X - door.Size.X / 4; x++)
            {
                var c = canvas.GetPixel(x, y);
                if (c.G > c.R * .57f) continue;
                canvas.SetPixel(x, y, finish switch
                {
                    0 => new Color(c.B * .84f, c.R * .66f, c.R * .69f, c.A),
                    1 => new Color(c.R * .77f, c.G * .66f, c.B * 1.18f, c.A),
                    2 => new Color(c.G * .75f, c.R * .54f, c.B * 1.32f, c.A),
                    _ => c,
                });
            }
        Fill(canvas, new Rect2I(door.Position.X, ground - 2, door.Size.X, 1), new Color("#e0d2b5"));
        Fill(canvas, new Rect2I(door.Position.X, ground - 1, door.Size.X, 1), new Color("#806756"));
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
        Image? wall = materials.Wall(structure);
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
