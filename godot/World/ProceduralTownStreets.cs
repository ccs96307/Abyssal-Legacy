using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

internal sealed record TownStreetProp(string AssetKey, Rect2I Destination);

/// <summary>Pixel-art terrain, paving and street furniture for the procedural town plan.</summary>
internal static class ProceduralTownStreets
{
    private const int PixelsPerCell = 32;
    private static readonly Vector2I[] Neighbors = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

    /// <summary>Paint the land, open spaces and actual routed street surfaces into a 32px/cell canvas.</summary>
    internal static IReadOnlySet<Vector2I> Render(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures, List<TownStreetProp> props)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(textures);
        ArgumentNullException.ThrowIfNull(props);
        props.Clear();
        int width = town.Streets.Width, height = town.Streets.Height;
        if (canvas.GetWidth() != width * PixelsPerCell || canvas.GetHeight() != height * PixelsPerCell)
            throw new ArgumentException("Town canvas must be 32 pixels per plan cell.", nameof(canvas));
        var rng = new Random(town.Streets.Seed ^ 0x43D2B91);
        var built = town.Layout.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
        var roadCells = town.Layout.RoadCells;
        var reserved = town.Layout.ReservedCells;
        var publicCells = town.Layout.Parcels.Where(p => p.IsPublicSpace).SelectMany(p => p.Cells).ToHashSet();
        var solidPropAnchors = new HashSet<Vector2I>();
        var fountainCourtKeepout = new HashSet<Vector2I>();
        var coastCells = new bool[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int index = y * width + x;
            if (town.Streets.TerrainCost[index] >= 20f) continue;
            for (int oy = -1; oy <= 1 && !coastCells[index]; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                if (ox == 0 && oy == 0) continue;
                int nx = x + ox, ny = y + oy;
                if (Inside(new Vector2I(nx, ny), width, height)
                    && town.Streets.TerrainCost[ny * width + nx] >= 20f)
                {
                    coastCells[index] = true;
                    break;
                }
            }
        }

        // Sample full material images in map coordinates so their grain continues across cell borders.
        // A low-frequency mask blends the two ground materials into broad, natural woodland edges.
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            PaintGroundCell(canvas, textures, town, new Vector2I(x, y), new Vector2I(x, y));
        }
        PaintShoreline(canvas, town, textures);

        // Plazas and planted commons are filled before paving so street junctions remain continuous.
        foreach (var square in town.Layout.Parcels.Where(parcel => parcel.PublicUse == "central_plaza"))
            PaintSquare(canvas, textures, square.Cells.ToHashSet());

        PaintMeadowCourtyards(canvas, town, textures, built, roadCells, reserved);

        // Give the civic and market blocks a legible pedestrian surface that reaches their
        // frontages. The paving uses a restrained stone palette and follows the actual parcel
        // footprint, rather than laying a uniform tile checker over the whole settlement.
        PaintPublicRealm(canvas, town, textures, built, roadCells, reserved);

        // Paved entrance aprons and short court walks make frontage read clearly in the overhead map.
        Image? apron = Find(textures, "verge_gravel") ?? Find(textures, "road_gravel");
        foreach (var building in town.Layout.Buildings)
        {
            Vector2I last = building.Entrance.DoorCell;
            foreach (Vector2I cell in building.Entrance.RouteToRoad)
            {
                PaintApproach(canvas, textures, apron, last, cell);
                last = cell;
            }
        }
        // Render all planar road segments by distance to their real centerlines. This preserves bends,
        // variable hierarchy widths and joined junctions instead of creating stair-step cell paths.
        foreach (var road in town.Streets.Roads.Where(r => r.Class != TownRoadClass.Boundary)
                     .OrderByDescending(r => r.Class))
        {
            Image? tex = Find(textures, road.Class == TownRoadClass.Lane ? "street_setts" : RoadTexture(road.Class))
                ?? Find(textures, RoadTexture(road.Class));
            float half = road.Width * PixelsPerCell * .5f;
            for (int i = 1; i < road.Points.Count; i++)
            {
                Vector2 a = road.Points[i - 1] * PixelsPerCell, b = road.Points[i] * PixelsPerCell;
                float margin = half + 6;
                int x0 = Math.Max(0, (int)MathF.Floor(Math.Min(a.X, b.X) - margin));
                int x1 = Math.Min(canvas.GetWidth() - 1, (int)MathF.Ceiling(Math.Max(a.X, b.X) + margin));
                int y0 = Math.Max(0, (int)MathF.Floor(Math.Min(a.Y, b.Y) - margin));
                int y1 = Math.Min(canvas.GetHeight() - 1, (int)MathF.Ceiling(Math.Max(a.Y, b.Y) + margin));
                Vector2 ab = b - a; float denom = Math.Max(.001f, ab.LengthSquared());
                for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    // Stop road surface and verge pixels at the same water cells used for walk collision.
                    int cellX = px / PixelsPerCell, cellY = py / PixelsPerCell;
                    int cellIndex = cellY * width + cellX;
                    // Keep a narrow unpaved bank at the shore; roads never draw on water
                    // cells and their verge does not visually spill over the coastline.
                    if (town.Streets.TerrainCost[cellIndex] >= 20f || coastCells[cellIndex]) continue;
                    Vector2 p = new(px + .5f, py + .5f);
                    float t = Math.Clamp((p - a).Dot(ab) / denom, 0f, 1f);
                    float d = p.DistanceTo(a + ab * t);
                    if (d > half + 6f) continue;
                    if (d > half)
                    {
                        // A narrow worn verge softens the paving edge and gives walls/doors a grounded threshold.
                        float fade = 1f - (d - half) / 6f;
                        Color ground = canvas.GetPixel(px, py);
                        Color worn = Sample(apron, px, py, new Color("#a49a82"));
                        canvas.SetPixel(px, py, ground.Lerp(worn, .44f * fade));
                        continue;
                    }
                    Color color = Sample(tex, px, py, road.Class == TownRoadClass.Lane ? new Color("#918c78") : new Color("#b7ac94"));
                    // Let the texture and the narrow ground verge define the boundary. A dark
                    // outline around every segment makes bends read as rigid stamped strips.
                    canvas.SetPixel(px, py, color);
                }
            }
        }

        // Broken stone edging around the civic square and a prominent fountain if its center is clear.
        foreach (var parcel in town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza"))
        {
            var cells = parcel.Cells.ToHashSet();
            foreach (var cell in cells)
                for (int side = 0; side < 4; side++)
                    if (!cells.Contains(cell + Neighbors[side]))
                        DrawEdge(canvas, textures, cell, side);
            var placement = FindFountainPlacement(parcel.Cells.ToHashSet(), roadCells, reserved, built, width, height);
            if (placement is { } fountain)
            {
                int pixelX = fountain.Anchor.X * 32;
                int pixelY = fountain.Size >= 70 ? (fountain.Anchor.Y + 1) * 32 : fountain.Anchor.Y * 32 + 18;
                var settingCenter = new Vector2I(pixelX, pixelY - 18);
                int settingRadius = fountain.Size >= 70 ? 50 : 30;
                DrawFountainSetting(canvas, textures, settingCenter, cells, settingRadius);
                // Keep trees, planters and furniture out of the fountain's visible setting.
                // This reservation affects decoration placement, not walk collision.
                float decorationClearance = settingRadius + 44f;
                foreach (var cell in cells)
                {
                    Vector2 cellCenter = ((Vector2)cell + Vector2.One * .5f) * PixelsPerCell;
                    if (cellCenter.DistanceTo((Vector2)settingCenter) <= decorationClearance)
                        fountainCourtKeepout.Add(cell);
                }
                string fountainKey = Find(textures, "city_fountain") != null ? "city_fountain" : "fountain";
                if (AddProp(textures, canvas, props, fountainKey, pixelX - fountain.Size / 2,
                        pixelY - fountain.Size, fountain.Size, fountain.Size))
                {
                    solidPropAnchors.Add(fountain.Anchor);
                    if (fountain.Size >= 70) solidPropAnchors.Add(fountain.Anchor + Vector2I.Left);
                }
            }
        }

        PlaceStreetProps(canvas, town, textures, built, roadCells, reserved, publicCells,
            fountainCourtKeepout, solidPropAnchors, props, rng);
        ProceduralTownInteriors.PaintSideEntranceThresholds(canvas, town.Layout.Buildings);
        return solidPropAnchors;
    }

    private static void PaintPublicRealm(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures, HashSet<Vector2I> buildings,
        IReadOnlySet<Vector2I> roads, IReadOnlySet<Vector2I> reserved)
    {
        var pavedFrontages = new HashSet<Vector2I>();
        foreach (var parcel in town.Layout.Parcels.Where(p => p.District is Layout.District.Market or Layout.District.Craft))
        {
            foreach (var cell in parcel.Cells)
            {
                if (buildings.Contains(cell) || roads.Contains(cell) || reserved.Contains(cell)
                    || town.Streets.TerrainCost[cell.Y * town.Streets.Width + cell.X] >= 20f) continue;
                // Leave planted rear yards green; pave only frontage and the short pedestrian
                // connections between nearby buildings and the street.
                bool frontage = Neighbors.Any(n => buildings.Contains(cell + n) || roads.Contains(cell + n));
                if (!frontage) continue;
                pavedFrontages.Add(cell);
            }
        }

        // Exclude isolated leftover cells. A doorstep is always painted from the
        // real entrance route, so a stray paving square has no purpose here.
        var continuous = pavedFrontages.Where(cell => Neighbors.Any(n => pavedFrontages.Contains(cell + n)))
            .ToHashSet();
        PaintPaving(canvas, Find(textures, "square_ashlar") ?? Find(textures, "road_ashlar"), continuous, .86f);


    }

    private static void PaintPaving(Image canvas, Image? paving, HashSet<Vector2I> cells, float opacity)
    {
        if (paving is null) return;
        foreach (var cell in cells)
        {
            bool north = !cells.Contains(cell + Vector2I.Up), south = !cells.Contains(cell + Vector2I.Down);
            bool west = !cells.Contains(cell + Vector2I.Left), east = !cells.Contains(cell + Vector2I.Right);
            for (int y = 0; y < PixelsPerCell; y++)
            for (int x = 0; x < PixelsPerCell; x++)
            {
                int px = cell.X * PixelsPerCell + x, py = cell.Y * PixelsPerCell + y;
                int edge = PixelsPerCell;
                if (north) edge = Math.Min(edge, y);
                if (south) edge = Math.Min(edge, PixelsPerCell - 1 - y);
                if (west) edge = Math.Min(edge, x);
                if (east) edge = Math.Min(edge, PixelsPerCell - 1 - x);
                float texture = MathF.Sin(px * .28f + py * .18f) * 1.6f
                    + MathF.Cos(py * .37f - px * .11f);
                float weight = opacity * Math.Clamp((edge + texture - 1) / 8f, 0f, 1f);
                Color stone = Sample(paving, px, py, new Color("#a99a80"));
                canvas.SetPixel(px, py, canvas.GetPixel(px, py).Lerp(stone, weight));
            }
        }
    }

    private static void PaintSquare(Image canvas, IReadOnlyDictionary<string, Image> textures, HashSet<Vector2I> cells)
    {
        var ashlar = Find(textures, "square_ashlar") ?? Find(textures, "road_ashlar");
        var trim = Find(textures, "plaza_stone");
        var baseStone = new Color("#97856c");
        foreach (var cell in cells)
        {
            bool north = !cells.Contains(cell + Vector2I.Up), south = !cells.Contains(cell + Vector2I.Down);
            bool west = !cells.Contains(cell + Vector2I.Left), east = !cells.Contains(cell + Vector2I.Right);
            for (int y = 0; y < PixelsPerCell; y++)
            for (int x = 0; x < PixelsPerCell; x++)
            {
                int px = cell.X * PixelsPerCell + x, py = cell.Y * PixelsPerCell + y;
                int distance = PixelsPerCell;
                if (north) distance = Math.Min(distance, y);
                if (south) distance = Math.Min(distance, PixelsPerCell - 1 - y);
                if (west) distance = Math.Min(distance, x);
                if (east) distance = Math.Min(distance, PixelsPerCell - 1 - x);
                Color stone = Sample(ashlar, px, py, baseStone);
                // A broad, low contrast tonal drift keeps large paved areas from reading as
                // a repeated square checker while retaining the individual stone joints.
                float drift = MathF.Sin(px * .017f + py * .009f) * .025f
                    + MathF.Cos(py * .021f - px * .013f) * .018f;
                stone = drift >= 0 ? stone.Lightened(drift) : stone.Darkened(-drift);
                bool insetStone = distance < 5 && ((cell.X * 13 + cell.Y * 7 + sideNoise(cell)) & 3) == 0;
                if (insetStone) stone = Sample(trim, px, py, baseStone).Lightened(.025f);
                float blend = Math.Clamp((distance + (px * 3 + py * 5) % 4) / 4f, .34f, 1f);
                canvas.SetPixel(px, py, canvas.GetPixel(px, py).Lerp(stone, blend));
            }
        }
    }

    private static void DrawFountainSetting(Image canvas, IReadOnlyDictionary<string, Image> textures,
        Vector2I center, HashSet<Vector2I> square, int outerRadius)
    {
        var paving = Find(textures, "plaza_stone") ?? Find(textures, "square_ashlar") ?? Find(textures, "road_ashlar");
        var curb = Find(textures, "city_border") ?? paving;
        for (int y = -outerRadius; y <= outerRadius; y++)
        for (int x = -outerRadius; x <= outerRadius; x++)
        {
            int px = center.X + x, py = center.Y + y;
            float radius = MathF.Sqrt(x * x + y * y);
            if (radius > outerRadius || px < 0 || py < 0
                || !square.Contains(new Vector2I(px / PixelsPerCell, py / PixelsPerCell))) continue;
            if (radius < outerRadius - 8)
            {
                Color stone = Sample(paving, px, py, new Color("#bda276")).Lightened(.13f);
                canvas.SetPixel(px, py, canvas.GetPixel(px, py).Lerp(stone, .82f));
            }
            else
            {
                // A readable eight-pixel circular curb separates the basin apron from the square paving.
                Color stone = Sample(curb, px, py, new Color("#bda276"));
                canvas.SetPixel(px, py, stone.Lightened(.16f));
            }
        }
    }

    private static void PaintApproach(Image canvas, IReadOnlyDictionary<string, Image> textures,
        Image? surface, Vector2I from, Vector2I to)
    {
        Vector2 a = ((Vector2)from + Vector2.One * .5f) * PixelsPerCell;
        Vector2 b = ((Vector2)to + Vector2.One * .5f) * PixelsPerCell;
        const float radius = 16f;
        int left = Math.Max(0, Mathf.FloorToInt(Math.Min(a.X, b.X) - radius));
        int top = Math.Max(0, Mathf.FloorToInt(Math.Min(a.Y, b.Y) - radius));
        int right = Math.Min(canvas.GetWidth(), Mathf.CeilToInt(Math.Max(a.X, b.X) + radius));
        int bottom = Math.Min(canvas.GetHeight(), Mathf.CeilToInt(Math.Max(a.Y, b.Y) + radius));
        for (int y = top; y < bottom; y++)
        for (int x = left; x < right; x++)
        {
            Vector2 pos = new(x + .5f, y + .5f);
            float distance = pos.DistanceTo(Geometry2D.GetClosestPointToSegment(pos, a, b));
            if (distance >= radius) continue;
            float weight = Math.Min(1, (radius - distance) / 5f);
            Image? path = Find(textures, "verge_gravel");
            Color paving = Sample(path ?? surface, x, y, new Color("#a49a82"));
            canvas.SetPixel(x, y, canvas.GetPixel(x, y).Lerp(paving, weight));
        }
    }

    private static void PaintMeadowCourtyards(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures, HashSet<Vector2I> buildings,
        IReadOnlySet<Vector2I> roads, IReadOnlySet<Vector2I> reserved)
    {
        var green = town.Layout.Parcels.Where(p => p.PublicUse == "shared_courtyard_or_unbuildable_lot")
            .SelectMany(p => p.Cells)
            .Where(c => !buildings.Contains(c) && !roads.Contains(c) && !reserved.Contains(c)).ToHashSet();
        PaintPaving(canvas, Find(textures, "meadow"), green, .86f);
    }

    private static void PlaceStreetProps(Image canvas, ProceduralTownExperiment town, IReadOnlyDictionary<string, Image> textures,
        HashSet<Vector2I> buildings, IReadOnlySet<Vector2I> roads, IReadOnlySet<Vector2I> reserved,
        HashSet<Vector2I> publicCells, HashSet<Vector2I> fountainCourtKeepout, HashSet<Vector2I> solidPropAnchors,
        List<TownStreetProp> props, Random rng)
    {
        int w = town.Streets.Width, h = town.Streets.Height;
        var occupied = new HashSet<Vector2I>(buildings);
        occupied.UnionWith(reserved);
        occupied.UnionWith(solidPropAnchors);
        occupied.UnionWith(fountainCourtKeepout);
        // One restrained civic sculpture gives a large square a secondary focal point. Anchor it
        // toward the edge so the central basin and its walking clearance remain visible.
        foreach (var square in town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza"))
        {
            PutSquareTree(canvas, town, textures, square.Cells, roads, occupied, solidPropAnchors, props);
            var statueCells = square.Cells.Where(c => !occupied.Contains(c) && !roads.Contains(c)
                    && Neighbors.Count(n => square.Cells.Contains(c + n)) >= 2)
                .OrderByDescending(c => Math.Abs(c.X - square.Cells.Average(p => p.X)) + Math.Abs(c.Y - square.Cells.Average(p => p.Y)))
                .ThenBy(c => c.Y).ThenBy(c => c.X).ToArray();
            if (statueCells.Length > 0)
            {
                string key = Find(textures, "shrine_statue") != null ? "shrine_statue"
                    : Find(textures, "city_statue") != null ? "city_statue" : "statue";
                foreach (var statue in statueCells)
                {
                    int statueBaseX = statue.X * PixelsPerCell + PixelsPerCell / 2;
                    int statueBaseY = (statue.Y + 1) * PixelsPerCell - 2;
                    if (!VisualRectClearOfCells(statueBaseX - 36, statueBaseY - 78, 72, 78,
                            occupied, reserved, w, h)) continue;
                    if (!AddProp(textures, canvas, props, key, statueBaseX - 36, statueBaseY - 78, 72, 78)) continue;
                    occupied.Add(statue);
                    solidPropAnchors.Add(statue);
                    break;
                }
            }
        }
        // Tree clusters concentrate at the mapped woodland/water edge and leave doors, streets and yards clear.
        for (int y = 1; y < h - 1; y++)
        for (int x = 1; x < w - 1; x++)
        {
            var c = new Vector2I(x, y);
            int terrain = y * w + x;
            if (town.Streets.TerrainCost[terrain] >= 20f || roads.Contains(c) || occupied.Contains(c) || publicCells.Contains(c)) continue;
            bool woodland = town.Streets.TerrainCost[terrain] > 2.35f;
            bool nearWater = Neighbors.Any(n => town.Streets.TerrainCost[(y + n.Y) * w + x + n.X] >= 20f);
            bool nearEdge = x < 6 || y < 6 || x >= w - 6 || y >= h - 6;
            if (!(woodland || nearWater || nearEdge) || rng.Next(woodland ? 7 : nearWater ? 10 : 16) != 0) continue;
            int crown = rng.Next(54, 91);
            string treeKey = Find(textures, "tree_small") != null && rng.Next(4) == 0 ? "tree_small" : "tree";
            // Canopies may overlap a verge; the trunk cell itself stays off all streets and reserved access.
            if (AddProp(textures, canvas, props, treeKey, x * 32 + 16 + rng.Next(-4, 5) - crown / 2,
                    y * 32 + 28 + rng.Next(-4, 3) - (crown + 9), crown, crown + 9))
                solidPropAnchors.Add(c);
            occupied.Add(c);
        }

        // Plant a few road corners near the occupied core, where a single bed or planter reads as civic care.
        foreach (var node in town.Streets.Nodes)
        {
            var junction = new Vector2I(Mathf.RoundToInt(node.X), Mathf.RoundToInt(node.Y));
            if (rng.Next(3) != 0) continue;
            var candidates = Neighbors.Select(n => junction + n)
                .Where(c => Inside(c, w, h) && !roads.Contains(c) && !occupied.Contains(c)
                    && !reserved.Contains(c) && !publicCells.Contains(c)
                    && town.Streets.TerrainCost[c.Y * w + c.X] < 20f
                    && buildings.Any(b => Math.Abs(b.X - c.X) + Math.Abs(b.Y - c.Y) <= 5))
                .OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();
            if (candidates.Length == 0) continue;
            var cell = candidates[rng.Next(candidates.Length)];
            string key = Find(textures, "flower_bed") != null ? "flower_bed" : "planter";
            bool shadeTree = (rng.Next(4) == 0)
                && Neighbors.Count(n => !occupied.Contains(cell + n) && !roads.Contains(cell + n)) >= 2;
            if (shadeTree) key = "tree_small";
            if (AddProp(textures, canvas, props, key, cell.X * 32 + (shadeTree ? -20 : 2),
                    cell.Y * 32 + (shadeTree ? -49 : 4), shadeTree ? 72 : 28, shadeTree ? 77 : 24))
                solidPropAnchors.Add(cell);
            occupied.Add(cell);
        }

        // Lamps and market furniture sit beside roads or in public space, never on doors/footprints.
        foreach (var parcel in town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza"
                     || p.District is Layout.District.Market or Layout.District.Craft))
        {
            foreach (var cell in parcel.Cells.OrderBy(c => c.Y).ThenBy(c => c.X))
            {
                if (occupied.Contains(cell) || roads.Contains(cell)) continue;
                bool streetEdge = Neighbors.Any(n => roads.Contains(cell + n));
                bool plazaInterior = publicCells.Contains(cell);
                if (parcel.District == Layout.District.Market && streetEdge && rng.Next(12) == 0)
                {
                    string stallKey = Find(textures, "bakery_stall") != null ? "bakery_stall"
                        : Find(textures, "city_market") != null ? "city_market" : "market_stall";
                    int baseX = cell.X * PixelsPerCell + PixelsPerCell / 2;
                    int baseY = (cell.Y + 1) * PixelsPerCell - 2;
                    if (VisualRectClearOfCells(baseX - 40, baseY - 58, 80, 58, buildings, reserved, w, h)
                        && AddProp(textures, canvas, props, stallKey, baseX - 40, baseY - 58, 80, 58)) solidPropAnchors.Add(cell);
                    occupied.Add(cell);
                }
                else if (parcel.District == Layout.District.Craft && streetEdge && rng.Next(18) == 0)
                {
                    string craftProp = Find(textures, "herbal_stall") != null && rng.Next(3) == 0 ? "herbal_stall" : "barrels";
                    int propWidth = craftProp == "herbal_stall" ? 72 : 28;
                    int propHeight = craftProp == "herbal_stall" ? 56 : 25;
                    if (AddProp(textures, canvas, props, craftProp, cell.X * 32 + 16 - propWidth / 2,
                            (cell.Y + 1) * 32 - propHeight, propWidth, propHeight)) solidPropAnchors.Add(cell);
                    occupied.Add(cell);
                }
                else if (streetEdge && rng.Next(16) == 0)
                {
                    string lamp = Find(textures, "guild_lamp") != null ? "guild_lamp" : "street_lamp";
                    int baseX = cell.X * PixelsPerCell + PixelsPerCell / 2;
                    int baseY = (cell.Y + 1) * PixelsPerCell - 2;
                    if (VisualRectClearOfCells(baseX - 35, baseY - 70, 70, 70, buildings, reserved, w, h)
                        && AddProp(textures, canvas, props, lamp, baseX - 35, baseY - 70, 70, 70))
                        solidPropAnchors.Add(cell);
                    occupied.Add(cell);
                }
                else if (plazaInterior && rng.Next(10) == 0)
                {
                    string key = rng.Next(2) == 0 ? (Find(textures, "rose_bed") != null ? "rose_bed" : "flower_bed")
                        : Find(textures, "city_planter") != null ? "city_planter" : "planter";
                    if (key == "city_planter")
                    {
                        int baseX = cell.X * PixelsPerCell + PixelsPerCell / 2;
                        int baseY = (cell.Y + 1) * PixelsPerCell - 2;
                        if (VisualRectClearOfCells(baseX - 46, baseY - 88, 92, 88, buildings, reserved, w, h)
                            && AddProp(textures, canvas, props, key, baseX - 46, baseY - 88, 92, 88)) solidPropAnchors.Add(cell);
                    }
                    else if (AddProp(textures, canvas, props, key, cell.X * 32 + 16 - 18, cell.Y * 32 + 30 - 30, 36, 32)) solidPropAnchors.Add(cell);
                    occupied.Add(cell);
                }
            }
        }
    }

    private static void PutSquareTree(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures, IReadOnlyList<Vector2I> square,
        IReadOnlySet<Vector2I> roads, HashSet<Vector2I> occupied,
        HashSet<Vector2I> solidPropAnchors, List<TownStreetProp> props)
    {
        int w = town.Streets.Width, h = town.Streets.Height;
        var plaza = square.ToHashSet();
        var buildings = town.Layout.Buildings.SelectMany(building => building.FootprintCells).ToHashSet();
        var reserved = town.Layout.ReservedCells;
        bool Free(Vector2I cell) => Inside(cell, w, h) && plaza.Contains(cell) && !occupied.Contains(cell)
            && !roads.Contains(cell) && !reserved.Contains(cell) && town.Streets.TerrainCost[cell.Y * w + cell.X] < 20f;

        // Two tall park trees form a loose pair at the square edge, with the fountain and clear
        // walking line left open between them. Their canopies may overlap paving, never routes.
        var planted = new List<Vector2I>();
        Vector2 centroid = plaza.Aggregate(Vector2.Zero, (sum, cell) => sum + (Vector2)cell) / Math.Max(1, plaza.Count);
        var treeCandidates = square.Where(Free)
            .OrderByDescending(cell => (cell - centroid).LengthSquared())
            .ThenBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
        foreach (var cell in treeCandidates)
        {
            if (planted.Count >= 2 || planted.Any(other => other.DistanceTo(cell) < 3)
                || solidPropAnchors.Any(anchor => anchor.DistanceTo(cell) < 2.5f)) continue;
            int baseX = cell.X * PixelsPerCell + PixelsPerCell / 2;
            int baseY = (cell.Y + 1) * PixelsPerCell - 2;
            string key = planted.Count == 0 && Find(textures, "square_lime") != null ? "square_lime"
                : planted.Count > 0 && Find(textures, "square_plum") != null ? "square_plum" : "tree";
            if (!VisualRectClearOfCells(baseX - 46, baseY - 104, 92, 104, buildings, reserved, w, h)) continue;
            if (!AddProp(textures, canvas, props, key, baseX - 44, baseY - 100, 88, 100)) continue;
            occupied.Add(cell);
            solidPropAnchors.Add(cell);
            planted.Add(cell);
        }

        // Bench pairs face the basin from opposite edges and remain outside mapped paths.
        if (Find(textures, "oak_bench") is null) return;
        var benches = square.Where(Free).OrderByDescending(cell => (cell - centroid).LengthSquared())
            .ThenBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
        var placed = new List<Vector2I>();
        foreach (var cell in benches)
        {
            if (placed.Count >= 2 || placed.Any(other => other.DistanceTo(cell) < 3)
                || solidPropAnchors.Any(anchor => anchor.DistanceTo(cell) < 2f)) continue;
            int baseX = cell.X * PixelsPerCell + PixelsPerCell / 2;
            int baseY = (cell.Y + 1) * PixelsPerCell - 2;
            if (!VisualRectClearOfCells(baseX - 28, baseY - 24, 56, 24, buildings, reserved, w, h)) continue;
            if (!AddProp(textures, canvas, props, "oak_bench", baseX - 28, baseY - 24, 56, 24)) continue;
            occupied.Add(cell);
            solidPropAnchors.Add(cell);
            placed.Add(cell);
        }
    }

    private static string RoadTexture(TownRoadClass cls) => cls switch
    {
        TownRoadClass.Arterial => "road_ashlar",
        TownRoadClass.Secondary => "city_cobble",
        _ => "road_gravel",
    };

    private static Image? Find(IReadOnlyDictionary<string, Image> textures, string key) =>
        textures.TryGetValue(key, out var image) && image is not null && !image.IsEmpty() ? image : null;

    internal static void PaintGroundCell(Image dst, IReadOnlyDictionary<string, Image> textures,
        ProceduralTownExperiment town, Vector2I cell, Vector2I destination)
    {
        int width = town.Streets.Width, height = town.Streets.Height;
        int mappedX = Math.Clamp(cell.X, 0, width - 1), mappedY = Math.Clamp(cell.Y, 0, height - 1);
        float terrain = town.Streets.TerrainCost[mappedY * width + mappedX];
        bool water = terrain >= 20f;
        Image grass = textures["ground_grass"], forest = textures["ground_woodland"];
        Image flowers = textures["meadow"], lake = textures["water"];
        float phase = (town.Streets.Seed & 255) * .19f;
        for (int y = 0; y < PixelsPerCell; y++)
        for (int x = 0; x < PixelsPerCell; x++)
        {
            int px = cell.X * PixelsPerCell + x, py = cell.Y * PixelsPerCell + y;
            Color color;
            if (water)
                color = lake.GetPixel(Mathf.PosMod(px, lake.GetWidth()), Mathf.PosMod(py, lake.GetHeight()));
            else
            {
                float grove = MathF.Sin(px * .009f + py * .012f + phase);
                float clearing = MathF.Cos(py * .019f - px * .014f);
                // Break the repeating grain at large scales. All phases use world pixels,
                // so the meadow stays continuous through parcel and export boundaries.
                int u = px + Mathf.RoundToInt(7 * grove + 5 * MathF.Sin(py * .022f));
                int v = py + Mathf.RoundToInt(8 * clearing);
                Color baseGrass = grass.GetPixel(Mathf.PosMod(u, grass.GetWidth()), Mathf.PosMod(v, grass.GetHeight()));
                Color woodland = forest.GetPixel(Mathf.PosMod(u + 13, forest.GetWidth()), Mathf.PosMod(v, forest.GetHeight()));
                Color meadow = flowers.GetPixel(Mathf.PosMod(px + 35, flowers.GetWidth()), Mathf.PosMod(py, flowers.GetHeight()));
                float treeCover = Math.Clamp((terrain - 2.1f) / .8f + grove * .12f, 0, 1);
                float meadowCover = Math.Clamp(.32f + grove * .36f + clearing * .28f, 0, .82f);
                color = baseGrass.Lerp(meadow, meadowCover).Lerp(woodland, treeCover);
            }
            float edge = Math.Min(Math.Min(px, width * PixelsPerCell - 1 - px),
                Math.Min(py, height * PixelsPerCell - 1 - py));
            float fade = Math.Clamp((96f - edge) / 96f, 0f, 1f);
            if (fade > 0) color = color.Darkened(.22f * fade * fade * (3f - 2f * fade));
            dst.SetPixel(destination.X * PixelsPerCell + x, destination.Y * PixelsPerCell + y, color);
        }
    }

    private static void PaintShoreline(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures)
    {
        int width = town.Streets.Width, height = town.Streets.Height;
        var water = town.Streets.TerrainCost.Select(cost => cost >= 20f).ToArray();
        var signedDistance = new float[water.Length];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            bool isWater = water[y * width + x];
            float nearest = 128f;
            // The signed distance at each cell center comes from the actual terrain mask;
            // the local window is enough for the narrow shoreline transition band.
            for (int oy = -4; oy <= 4; oy++)
            for (int ox = -4; ox <= 4; ox++)
            {
                int nx = x + ox, ny = y + oy;
                if (!Inside(new Vector2I(nx, ny), width, height) || water[ny * width + nx] == isWater) continue;
                nearest = Math.Min(nearest, MathF.Sqrt(ox * ox + oy * oy) * PixelsPerCell - PixelsPerCell * .5f);
            }
            signedDistance[y * width + x] = isWater ? -nearest : nearest;
        }

        Image? waterTexture = Find(textures, "water");
        Image? grassTexture = Find(textures, "ground_grass");
        if (waterTexture is null || grassTexture is null) return;
        for (int py = 0; py < canvas.GetHeight(); py++)
        for (int px = 0; px < canvas.GetWidth(); px++)
        {
            int cellX = px / PixelsPerCell, cellY = py / PixelsPerCell;
            if (MathF.Abs(signedDistance[cellY * width + cellX]) > 48f) continue;
            float gx = px / (float)PixelsPerCell - .5f, gy = py / (float)PixelsPerCell - .5f;
            int x0 = Math.Clamp(Mathf.FloorToInt(gx), 0, width - 1);
            int y0 = Math.Clamp(Mathf.FloorToInt(gy), 0, height - 1);
            int x1 = Math.Min(width - 1, x0 + 1), y1 = Math.Min(height - 1, y0 + 1);
            float tx = Math.Clamp(gx - MathF.Floor(gx), 0f, 1f), ty = Math.Clamp(gy - MathF.Floor(gy), 0f, 1f);
            float top = Mathf.Lerp(signedDistance[y0 * width + x0], signedDistance[y0 * width + x1], tx);
            float bottom = Mathf.Lerp(signedDistance[y1 * width + x0], signedDistance[y1 * width + x1], tx);
            float distance = Mathf.Lerp(top, bottom, ty);
            if (distance <= -13f || distance >= 13f) continue;
            float landWeight = Math.Clamp((distance + 13f) / 26f, 0f, 1f);
            landWeight = landWeight * landWeight * (3f - 2f * landWeight);
            bool isWater = water[cellY * width + cellX];
            Color current = canvas.GetPixel(px, py);
            Color other = isWater
                ? Sample(grassTexture, px, py, new Color("#788365"))
                : Sample(waterTexture, px, py, new Color("#557b83"));
            float mix = isWater ? landWeight : 1f - landWeight;
            canvas.SetPixel(px, py, current.Lerp(other, mix));
        }
    }

    private static Color Sample(Image? texture, int x, int y, Color fallback) => texture is null ? fallback : texture.GetPixel(Math.Abs(x) % texture.GetWidth(), Math.Abs(y) % texture.GetHeight());
    private static bool Inside(Vector2I c, int w, int h) => c.X >= 0 && c.Y >= 0 && c.X < w && c.Y < h;
    private static bool VisualRectClearOfCells(int x, int y, int width, int height,
        HashSet<Vector2I> buildings, IReadOnlySet<Vector2I> reserved, int mapWidth, int mapHeight)
    {
        int left = Math.Max(0, x / PixelsPerCell);
        int top = Math.Max(0, y / PixelsPerCell);
        int right = Math.Min(mapWidth - 1, Math.Max(x, x + width - 1) / PixelsPerCell);
        int bottom = Math.Min(mapHeight - 1, Math.Max(y, y + height - 1) / PixelsPerCell);
        for (int cy = top; cy <= bottom; cy++)
        for (int cx = left; cx <= right; cx++)
        {
            var cell = new Vector2I(cx, cy);
            if (buildings.Contains(cell) || reserved.Contains(cell)) return false;
        }
        return true;
    }
    private static void Fill(Image image, int x, int y, int w, int h, Color color)
    { for (int py = Math.Max(0, y); py < Math.Min(image.GetHeight(), y + h); py++) for (int px = Math.Max(0, x); px < Math.Min(image.GetWidth(), x + w); px++) image.SetPixel(px, py, color); }
    private readonly record struct FountainPlacement(Vector2I Anchor, int Size);

    private static FountainPlacement? FindFountainPlacement(HashSet<Vector2I> plaza, IReadOnlySet<Vector2I> roads,
        IReadOnlySet<Vector2I> reserved, HashSet<Vector2I> buildings, int width, int height)
    {
        // Restrict choices to the part of the open square reachable from a road frontage.
        var reachable = new HashSet<Vector2I>();
        var pending = new Queue<Vector2I>();
        foreach (var cell in plaza)
            if (Neighbors.Any(n => roads.Contains(cell + n)) && reachable.Add(cell)) pending.Enqueue(cell);
        while (pending.TryDequeue(out var cell))
            foreach (var n in Neighbors)
            {
                var next = cell + n;
                if (plaza.Contains(next) && reachable.Add(next)) pending.Enqueue(next);
            }
        if (reachable.Count == 0) return null;

        Vector2 centroid = reachable.Aggregate(Vector2.Zero, (sum, c) => sum + (Vector2)c + Vector2.One * .5f) / reachable.Count;
        bool Free(Vector2I c) => Inside(c, width, height) && reachable.Contains(c)
            && !roads.Contains(c) && !reserved.Contains(c) && !buildings.Contains(c);
        var squares = reachable.Where(c => Enumerable.Range(0, 4).All(y => Enumerable.Range(0, 4)
                .All(x => Free(c + new Vector2I(x, y)))))
            .OrderBy(c => ((Vector2)c + new Vector2(2, 2) - centroid).LengthSquared()).ThenBy(c => c.Y).ThenBy(c => c.X)
            .ToArray();
        if (squares.Length > 0)
        {
            var upperLeft = squares[0];
            // A large sprite and its round apron need a true four by four tile clearance.
            // Center the basin with its visual base near the plaza's lower half.
            return new FountainPlacement(upperLeft + new Vector2I(2, 2), 88);
        }

        // A compact basin still needs a two by two paved court for its circular setting.
        var pairs = reachable.Where(c => Free(c) && Free(c + Vector2I.Right)
                && Free(c + Vector2I.Down) && Free(c + Vector2I.One))
            .OrderBy(c => ((Vector2)c + Vector2.One - centroid).LengthSquared()).ThenBy(c => c.Y).ThenBy(c => c.X)
            .ToArray();
        return pairs.Length > 0 ? new FountainPlacement(pairs[0] + Vector2I.One, 50) : null;
    }

    private static void DrawEdge(Image canvas, IReadOnlyDictionary<string, Image> textures, Vector2I cell, int side)
    {
        int x = cell.X * 32, y = cell.Y * 32;
        var tex = Find(textures, "square_ashlar") ?? Find(textures, "city_border") ?? Find(textures, "plaza_stone");
        Color c = tex is null ? new Color("#8d806b") : Sample(tex, x + 3, y + 3, new Color("#8d806b"));
        int seed = Math.Abs(cell.X * 37 + cell.Y * 61 + side * 19);
        if ((seed & 3) == 0) return;
        int offset = 2 + seed % 4;
        int length = 22 + seed % 9;
        int thickness = 2;
        if (side == 0) Fill(canvas, x + offset, y, length, thickness, c.Darkened(.10f));
        else if (side == 1) Fill(canvas, x + 30, y + offset, thickness, length, c.Darkened(.10f));
        else if (side == 2) Fill(canvas, x + offset, y + 30, length, thickness, c.Darkened(.10f));
        else Fill(canvas, x, y + offset, thickness, length, c.Darkened(.10f));
    }

    private static int sideNoise(Vector2I cell) => Math.Abs(cell.X * 37 + cell.Y * 61);
    internal static void PaintProps(Image canvas, IReadOnlyList<TownStreetProp> props,
        IReadOnlyDictionary<string, Image> textures)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(props);
        ArgumentNullException.ThrowIfNull(textures);
        foreach (TownStreetProp prop in props)
        {
            Image? source = Find(textures, prop.AssetKey);
            if (source is null) continue;
            Rect2I dest = prop.Destination;
            for (int py = 0; py < dest.Size.Y; py++)
            for (int px = 0; px < dest.Size.X; px++)
            {
                int dx = dest.Position.X + px, dy = dest.Position.Y + py;
                if (dx < 0 || dy < 0 || dx >= canvas.GetWidth() || dy >= canvas.GetHeight()) continue;
                Color c = source.GetPixel(px * source.GetWidth() / dest.Size.X, py * source.GetHeight() / dest.Size.Y);
                if (c.A <= .08f) continue;
                Color opaque = new(c.R, c.G, c.B);
                canvas.SetPixel(dx, dy, c.A < .99f ? canvas.GetPixel(dx, dy).Lerp(opaque, c.A) : opaque);
            }
        }
    }

    private static bool AddProp(IReadOnlyDictionary<string, Image> textures, Image canvas,
        List<TownStreetProp> props, string key, int x, int y, int width, int height)
    {
        Image? source = Find(textures, key); if (source is null) return false;
        int sw = source.GetWidth(), sh = source.GetHeight();
        float scale = Math.Min(width / (float)sw, height / (float)sh);
        int drawWidth = Math.Max(1, (int)MathF.Round(sw * scale));
        int drawHeight = Math.Max(1, (int)MathF.Round(sh * scale));
        int drawX = x + (width - drawWidth) / 2;
        int drawY = y + height - drawHeight; // bottom-center anchor preserves natural sprite proportions
        if (height >= 44) DrawPropShadow(canvas, drawX, drawY, drawWidth, drawHeight);
        props.Add(new TownStreetProp(key, new Rect2I(drawX, drawY, drawWidth, drawHeight)));
        return true;
    }

    private static void DrawPropShadow(Image canvas, int x, int y, int width, int height)
    {
        // A small, soft shadow falls down-right from the base; keep it independent of sprite height.
        float rx = Math.Max(5f, width * .38f), ry = Math.Max(2.5f, Math.Min(7f, width * .085f));
        float cx = x + width * .5f + 4f, cy = y + height + 1f;
        int left = Math.Max(0, Mathf.FloorToInt(cx - rx - 1));
        int right = Math.Min(canvas.GetWidth() - 1, Mathf.CeilToInt(cx + rx + 1));
        int top = Math.Max(0, Mathf.FloorToInt(cy - ry - 1));
        int bottom = Math.Min(canvas.GetHeight() - 1, Mathf.CeilToInt(cy + ry + 1));
        for (int py = top; py <= bottom; py++)
        for (int px = left; px <= right; px++)
        {
            float dx = (px + .5f - cx) / rx, dy = (py + .5f - cy) / ry;
            float distance = dx * dx + dy * dy;
            if (distance >= 1f) continue;
            float opacity = .19f * (1f - distance) * Math.Clamp((1f - distance) * 2.5f, 0f, 1f);
            Color ground = canvas.GetPixel(px, py);
            canvas.SetPixel(px, py, ground.Lerp(new Color("#403c39"), opacity));
        }
    }
}
