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

        // Sample full material images in map coordinates so their grain continues across cell borders.
        // A low-frequency mask blends the two ground materials into broad, natural woodland edges.
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int idx = y * width + x;
            bool water = town.Streets.TerrainCost[idx] >= 20f;
            float terrain = town.Streets.TerrainCost[idx];
            bool darkEdge = Math.Min(Math.Min(x, width - 1 - x), Math.Min(y, height - 1 - y)) < 3;
            string primary = water ? "water" : darkEdge || terrain > 2.55f ? "ground_woodland" : "ground_grass";
            string secondary = primary == "ground_grass" ? "ground_woodland" : "ground_grass";
            PaintGroundCell(canvas, textures, x, y, primary, secondary, terrain, water, darkEdge);
        }

        // Plazas and planted commons are filled before paving so street junctions remain continuous.
        foreach (var square in town.Layout.Parcels.Where(parcel => parcel.PublicUse == "central_plaza"))
            PaintSquare(canvas, textures, square.Cells.ToHashSet());

        DrawInnerCourtyardPockets(canvas, town, textures, built, roadCells, reserved);

        // Give the civic and market blocks a legible pedestrian surface that reaches their
        // frontages. The paving uses a restrained stone palette and follows the actual parcel
        // footprint, rather than laying a uniform tile checker over the whole settlement.
        PaintPublicRealm(canvas, town, textures, built, roadCells, reserved);

        // Paved entrance aprons and short court walks make frontage read clearly in the overhead map.
        Image? apron = Find(textures, "road_gravel");
        foreach (var building in town.Layout.Buildings)
        {
            Vector2I last = building.Entrance.DoorCell;
            foreach (Vector2I cell in building.Entrance.RouteToRoad)
            {
                PaintApproach(canvas, apron, last, cell);
                last = cell;
            }
        }

        // Render all planar road segments by distance to their real centerlines. This preserves bends,
        // variable hierarchy widths and joined junctions instead of creating stair-step cell paths.
        foreach (var road in town.Streets.Roads.Where(r => r.Class != TownRoadClass.Boundary)
                     .OrderByDescending(r => r.Class))
        {
            Image? tex = Find(textures, RoadTexture(road.Class));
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
                    if (d > half - 2.2f) color = color.Darkened(.12f); // worn kerb edge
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
                int pixelX = fountain.Anchor.X * 32 + (fountain.Size >= 70 ? 0 : 16);
                int pixelY = (fountain.Anchor.Y + 1) * 32;
                if (fountain.Size >= 70)
                    DrawFountainSetting(canvas, textures, new Vector2I(pixelX, pixelY - 30), cells);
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
            solidPropAnchors, props, rng);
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
                if (buildings.Contains(cell) || roads.Contains(cell) || reserved.Contains(cell)) continue;
                // Leave planted rear yards green; pave only frontage and the short pedestrian
                // connections between nearby buildings and the street.
                bool frontage = Neighbors.Any(n => buildings.Contains(cell + n) || roads.Contains(cell + n));
                if (!frontage) continue;
                pavedFrontages.Add(cell);
            }
        }

        PaintPaving(canvas, Find(textures, "road_ashlar"), pavedFrontages, .90f);

        // Wide roads receive intermittent pedestrian verges. These are one cell deep and stop at
        // plots, access reservations and road crossings, keeping every assigned door route open.
        var vergeSeeds = new HashSet<Vector2I>();
        foreach (var road in town.Streets.Roads.Where(r => r.Class is TownRoadClass.Arterial or TownRoadClass.Secondary))
        {
            float halfCells = road.Width * .5f;
            foreach (var point in road.Points)
            {
                var center = new Vector2I(Mathf.RoundToInt(point.X), Mathf.RoundToInt(point.Y));
                int radius = Math.Max(1, (int)MathF.Ceiling(halfCells + 1));
                for (int y = center.Y - radius; y <= center.Y + radius; y++)
                for (int x = center.X - radius; x <= center.X + radius; x++)
                {
                    var cell = new Vector2I(x, y);
                    if (!Inside(cell, town.Streets.Width, town.Streets.Height) || roads.Contains(cell)
                        || buildings.Contains(cell) || reserved.Contains(cell)) continue;
                    if (Neighbors.Count(n => roads.Contains(cell + n)) == 0) continue;
                    vergeSeeds.Add(cell);
                }
            }
        }
        vergeSeeds.ExceptWith(pavedFrontages);
        PaintPaving(canvas, Find(textures, "city_cobble"), vergeSeeds, .42f);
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
        var ashlar = Find(textures, "road_ashlar");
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
                Color stone = distance < 7 ? Sample(trim, px, py, baseStone).Lightened(.09f)
                    : Sample(ashlar, px, py, baseStone).Darkened(.07f);
                float blend = Math.Clamp((distance + (px + py) % 3) / 3f, .26f, 1f);
                canvas.SetPixel(px, py, canvas.GetPixel(px, py).Lerp(stone, blend));
            }
        }
    }

    private static void DrawFountainSetting(Image canvas, IReadOnlyDictionary<string, Image> textures,
        Vector2I center, HashSet<Vector2I> square)
    {
        var trim = Find(textures, "plaza_stone");
        for (int y = -28; y <= 28; y++)
        for (int x = -33; x <= 33; x++)
        {
            int px = center.X + x, py = center.Y + y;
            float radius = x * x / 1089f + y * y / 784f;
            if (radius < .7f || radius > 1f || px < 0 || py < 0
                || !square.Contains(new Vector2I(px / PixelsPerCell, py / PixelsPerCell))) continue;
            canvas.SetPixel(px, py, Sample(trim, px, py, new Color("#bda276")).Lightened(.16f));
        }
    }

    private static void PaintApproach(Image canvas, Image? surface, Vector2I from, Vector2I to)
    {
        Vector2 a = ((Vector2)from + Vector2.One * .5f) * PixelsPerCell;
        Vector2 b = ((Vector2)to + Vector2.One * .5f) * PixelsPerCell;
        const float radius = 11f;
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
            float weight = Math.Min(1, (radius - distance) / 3f);
            Color paving = Sample(surface, x, y, new Color("#a49a82"));
            canvas.SetPixel(x, y, canvas.GetPixel(x, y).Lerp(paving, weight));
        }
    }

    private static void DrawInnerCourtyardPockets(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures, HashSet<Vector2I> buildings,
        IReadOnlySet<Vector2I> roads, IReadOnlySet<Vector2I> reserved)
    {
        foreach (var parcel in town.Layout.Parcels.Where(p => p.IsPublicSpace
                     && p.PublicUse == "shared_courtyard_or_unbuildable_lot"))
        {
            var cells = parcel.Cells.ToHashSet();
            var frontage = cells.Where(cell => Neighbors.Any(n => buildings.Contains(cell + n)))
                .Where(cell => !roads.Contains(cell) && !reserved.Contains(cell))
                .OrderBy(cell => (cell.X * 37 + cell.Y * 61 + StableSeed(parcel.Id)) & 255)
                .ToArray();
            if (frontage.Length == 0) continue;
            // A small 2–4 tile stoop court beside a building, leaving most of the yard as grass.
            int desired = Math.Min(4, Math.Max(2, cells.Count / 22));
            var patch = new HashSet<Vector2I> { frontage[0] };
            foreach (var seed in frontage.Skip(1))
            {
                if (patch.Count >= desired) break;
                if (Neighbors.Any(n => patch.Contains(seed + n))) patch.Add(seed);
            }
            foreach (var cell in patch)
                PaintMaterialCell(canvas, textures, "plaza_stone", cell.X, cell.Y);
        }
    }

    private static int StableSeed(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in value) hash = (hash ^ c) * 16777619;
            return (int)hash;
        }
    }

    private static void PlaceStreetProps(Image canvas, ProceduralTownExperiment town, IReadOnlyDictionary<string, Image> textures,
        HashSet<Vector2I> buildings, IReadOnlySet<Vector2I> roads, IReadOnlySet<Vector2I> reserved,
        HashSet<Vector2I> publicCells, HashSet<Vector2I> solidPropAnchors,
        List<TownStreetProp> props, Random rng)
    {
        int w = town.Streets.Width, h = town.Streets.Height;
        var occupied = new HashSet<Vector2I>(buildings);
        occupied.UnionWith(reserved);
        occupied.UnionWith(solidPropAnchors);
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
                string key = Find(textures, "city_statue") != null ? "city_statue" : "statue";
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
            if (!(woodland || nearWater || nearEdge) || rng.Next(woodland ? 3 : nearWater ? 5 : 9) != 0) continue;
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
                    string stallKey = Find(textures, "city_market") != null ? "city_market" : "market_stall";
                    int baseX = cell.X * PixelsPerCell + PixelsPerCell / 2;
                    int baseY = (cell.Y + 1) * PixelsPerCell - 2;
                    if (VisualRectClearOfCells(baseX - 40, baseY - 58, 80, 58, buildings, reserved, w, h)
                        && AddProp(textures, canvas, props, stallKey, baseX - 40, baseY - 58, 80, 58)) solidPropAnchors.Add(cell);
                    occupied.Add(cell);
                }
                else if (parcel.District == Layout.District.Craft && streetEdge && rng.Next(18) == 0)
                {
                    if (AddProp(textures, canvas, props, "barrels", cell.X * 32 + 2, cell.Y * 32 + 4, 28, 25)) solidPropAnchors.Add(cell);
                    occupied.Add(cell);
                }
                else if (streetEdge && rng.Next(16) == 0)
                {
                    if (AddProp(textures, canvas, props, "street_lamp", cell.X * 32 + 8, cell.Y * 32 - 15, 16, 43)) solidPropAnchors.Add(cell);
                    occupied.Add(cell);
                }
                else if (plazaInterior && rng.Next(20) == 0)
                {
                    string key = rng.Next(2) == 0 ? "flower_bed"
                        : Find(textures, "city_planter") != null ? "city_planter" : "planter";
                    if (key == "city_planter")
                    {
                        int baseX = cell.X * PixelsPerCell + PixelsPerCell / 2;
                        int baseY = (cell.Y + 1) * PixelsPerCell - 2;
                        if (VisualRectClearOfCells(baseX - 46, baseY - 88, 92, 88, buildings, reserved, w, h)
                            && AddProp(textures, canvas, props, key, baseX - 46, baseY - 88, 92, 88)) solidPropAnchors.Add(cell);
                    }
                    else if (AddProp(textures, canvas, props, key, cell.X * 32 + 16 - 12, cell.Y * 32 + 28 - 22, 24, 22)) solidPropAnchors.Add(cell);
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
        bool Free(Vector2I point) => Inside(point, w, h) && !occupied.Contains(point) && !roads.Contains(point)
            && !plaza.Contains(point) && town.Streets.TerrainCost[point.Y * w + point.X] < 20f;
        var candidates = square.SelectMany(c => Neighbors.Select(n => c + n)).Distinct()
            .Where(cell => Free(cell) && Free(cell + Vector2I.Right))
            .OrderByDescending(cell => Neighbors.Count(n => Free(cell + n)))
            .ThenByDescending(cell => cell.Y).ThenBy(cell => cell.X);
        foreach (var cell in candidates)
        {
            int x = (cell.X + 1) * PixelsPerCell, y = (cell.Y + 1) * PixelsPerCell - 3;
            if (!AddProp(textures, canvas, props, "city_planter", x - 48, y - 92, 96, 92)) continue;
            occupied.Add(cell);
            occupied.Add(cell + Vector2I.Right);
            solidPropAnchors.Add(cell);
            solidPropAnchors.Add(cell + Vector2I.Right);
            break;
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

    private static void PaintGroundCell(Image dst, IReadOnlyDictionary<string, Image> textures, int cx, int cy,
        string primary, string secondary, float terrain, bool water, bool darkEdge)
    {
        int ox = cx * 32, oy = cy * 32;
        Image? first = Find(textures, primary), second = water ? null : Find(textures, secondary);
        if (first is null && second is null)
        {
            Fill(dst, ox, oy, 32, 32, water ? new Color("#557b83") : darkEdge ? new Color("#465646") : new Color("#788365"));
            return;
        }
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            int px = ox + x, py = oy + y;
            Color color = Sample(first, px, py, water ? new Color("#557b83") : new Color("#788365"));
            if (second != null)
            {
                Color alt = Sample(second, px, py, color);
                // A soft, globally coherent dither transition avoids a visible seam at cell edges.
                float noise = .5f + .25f * MathF.Sin(px * .091f + py * .043f) + .25f * MathF.Cos(py * .071f - px * .037f);
                float woodland = Math.Clamp((terrain - 2.1f) / .8f + (noise - .5f) * .46f, 0f, 1f);
                Color grass = primary == "ground_grass" ? color : alt;
                Color forest = primary == "ground_woodland" ? color : alt;
                color = grass.Lerp(forest, woodland);
            }
            if (darkEdge) color = color.Darkened(.22f);
            dst.SetPixel(px, py, color);
        }
    }
    private static void PaintMaterialCell(Image dst, IReadOnlyDictionary<string, Image> textures, string key, int cx, int cy)
    {
        Image? src = Find(textures, key);
        if (src is null)
        {
            Fill(dst, cx * 32, cy * 32, 32, 32, key == "plaza_stone" ? new Color("#b7a788") : new Color("#788365"));
            return;
        }
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            dst.SetPixel(cx * 32 + x, cy * 32 + y, Sample(src, cx * 32 + x, cy * 32 + y, new Color("#788365")));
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
        var squares = reachable.Where(c => Free(c) && Free(c + Vector2I.Right)
                && Free(c + Vector2I.Down) && Free(c + Vector2I.One))
            .OrderBy(c => ((Vector2)c + Vector2.One - centroid).LengthSquared()).ThenBy(c => c.Y).ThenBy(c => c.X)
            .ToArray();
        if (squares.Length > 0)
        {
            var upperLeft = squares[0];
            return new FountainPlacement(upperLeft + Vector2I.One, 88);
        }

        // The compact basin fits within one assigned plaza tile when a 2x2 court is unavailable.
        var single = reachable.Where(Free).OrderBy(c => ((Vector2)c + Vector2.One * .5f - centroid).LengthSquared())
            .ThenBy(c => c.Y).ThenBy(c => c.X).FirstOrDefault();
        return reachable.Contains(single) && Free(single) ? new FountainPlacement(single, 50) : null;
    }

    private static void DrawEdge(Image canvas, IReadOnlyDictionary<string, Image> textures, Vector2I cell, int side)
    {
        int x = cell.X * 32, y = cell.Y * 32;
        var tex = Find(textures, "city_border") ?? Find(textures, "plaza_stone");
        Color c = tex is null ? new Color("#8d806b") : tex.GetPixel(2, 2);
        if (side == 0) Fill(canvas, x, y, 32, 2, c.Darkened(.22f));
        else if (side == 1) Fill(canvas, x + 30, y, 2, 32, c.Darkened(.22f));
        else if (side == 2) Fill(canvas, x, y + 30, 32, 2, c.Darkened(.22f));
        else Fill(canvas, x, y, 2, 32, c.Darkened(.22f));
    }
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
