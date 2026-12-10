using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

internal sealed record TownStreetProp(string AssetKey, Rect2I Destination, int Fir = -1);

/// <summary>Pixel-art terrain, paving and street furniture for the procedural town plan.</summary>
internal static class ProceduralTownStreets
{
    private const int PixelsPerCell = 32;
    private static readonly Vector2I[] Neighbors = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

    /// <summary>Paint the land, open spaces and actual routed street surfaces into a 32px/cell canvas.</summary>
    internal static IReadOnlyList<TownPropBody> Render(Image canvas, ProceduralTownExperiment town,
        IReadOnlyDictionary<string, Image> textures, List<TownStreetProp> props,
        IReadOnlyList<TownConstruction> structures, bool audit = false, List<Vector2[]>? approaches = null,
        Func<Vector2, Vector2>? climateAt = null, IEnumerable<Rect2>? bridgeClearances = null,
        IReadOnlySet<int>? occupiedNorth = null)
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
        var alleys = TownCourtPaving.Routes(town, built).ToArray();
        var reserved = town.Layout.ReservedCells.Concat(alleys.SelectMany(a => a)).ToHashSet();
        if (approaches != null)
            foreach (var path in approaches)
            foreach (var point in path)
            {
                var cell = (Vector2I)(point / PixelsPerCell).Floor();
                reserved.Add(cell);
                foreach(var direction in Neighbors) reserved.Add(cell+direction);
            }
        foreach (var dock in town.Docks)
        {
            var zone = dock.Deck.Expand(dock.Approach).Grow(7);
            for (int y = zone.Position.Y / 32; y <= zone.End.Y / 32; y++)
            for (int x = zone.Position.X / 32; x <= zone.End.X / 32; x++)
                reserved.Add(new(x, y));
        }
        var publicCells = town.Layout.Parcels.Where(p => p.IsPublicSpace).SelectMany(p => p.Cells).ToHashSet();
        var solidPropAnchors = new HashSet<Vector2I>();
        var fountainCourtKeepout = new HashSet<Vector2I>();
        Vector2I? fountainSettingCenter = null;
        // The sprite canvas also holds transparent padding for tall chimneys.
        // Test the built volumes separately to avoid reserving empty yards.
        Rect2[] projectedRoofs = structures.SelectMany(b => b.Volumes).Select(volume =>
        {
            var cells = volume.Cells;
            var min = new Vector2(cells.Min(c => c.X), cells.Min(c => c.Y)) * PixelsPerCell;
            var max = new Vector2(cells.Max(c => c.X) + 1, cells.Max(c => c.Y) + 1) * PixelsPerCell;
            float ridge = volume.LowWing ? volume.LowWingRise : Math.Min(max.X - min.X, max.Y - min.Y) * .36f;
            Vector2 top = TownProjection.Ground(min) + Vector2.Up * TownProjection.ScreenHeight(volume.WallHeight + ridge);
            return new Rect2(top, TownProjection.Ground(max) - top).Grow(5);
        }).Concat(bridgeClearances ?? Array.Empty<Rect2>()).ToArray();
        // Sample full material images in map coordinates so their grain continues across cell borders.

        if (approaches == null)
        {
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                PaintGroundCell(canvas, textures, town, new Vector2I(x, y), new Vector2I(x, y));
            PaintShoreline(canvas, town, textures);
        }

        var isPaved = PaintStreetNetwork(canvas, town, textures["civic_stone"], built, alleys, approaches, climateAt, out var includesCurb);
        if (audit) CheckPaving(town, built, alleys, isPaved);

        foreach (var parcel in town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza"))
        {
            var cells = parcel.Cells.ToHashSet();
            const string fountainKey = "civic_basin";
            Image fountainImage = Find(textures, fountainKey)!;
            var placement = FindFountainPlacement(cells, roadCells, reserved,
                built, width, height, fountainImage.GetWidth(), fountainImage.GetHeight(), projectedRoofs, town.Axis);
            if (placement is { } fountain)
            {
                int pixelX = fountain.Anchor.X * PixelsPerCell + fountain.Footprint.X * PixelsPerCell / 2;
                int baseY = (fountain.Anchor.Y + fountain.Footprint.Y) * PixelsPerCell;
                // The new basin artwork is tightly alpha-cropped. Use its fitted native
                // dimensions directly so the sprite and its walking clearance share scale.
                int drawWidth = fountain.Width;
                int drawHeight = fountain.Height;
                int topY = baseY - drawHeight;
                if (town.Axis is { } front && Math.Abs(front.Door.X - pixelX) <= 48)
                {
                    int aligned = (int)front.Door.X;
                    var sprite = new Rect2I(aligned - drawWidth/2,topY,drawWidth,drawHeight);
                    var body = TownPropBody.From("civic_basin",sprite);
                    var view = ProjectedPropRect(sprite.Position.X,topY,drawWidth,drawHeight);
                    bool clear = !projectedRoofs.Any(r => r.Intersects(view));
                    // The sculpture can project over a street, but the basin
                    // must sit entirely on stone and leave road centers clear.
                    var bounds = body.Bounds.Grow(10);
                    for (int y=(int)bounds.Position.Y; y<=bounds.End.Y && clear; y+=4)
                    for (int x=(int)bounds.Position.X; x<=bounds.End.X && clear; x+=4)
                    {
                        Vector2I c = new(x/32,y/32);
                        if (!body.Blocks(new(x,y),8)) continue;
                        clear = Inside(c,width,height) && isPaved(x,y) && !reserved.Contains(c)
                            && !(roadCells.Contains(c) && body.Blocks(CellCenter(c),11));
                    }
                    if (clear) pixelX = aligned;
                }
                // Basin water sits low in the module; the apron follows the visible bowl,
                // while the upper fountain sculpture stays clear against the square.
                var settingCenter = new Vector2I(pixelX, baseY - Mathf.RoundToInt(drawHeight * .215f / TownProjection.DepthScale));
                fountainSettingCenter = settingCenter;
                int apronRadiusX = drawWidth / 2 + 19;
                int apronRadiusY = Mathf.RoundToInt(drawHeight * .32f) + 19;
                if (town.Axis is { } avenue)
                    TownForecourt.Paint(canvas,avenue.Door,settingCenter,Math.Max(apronRadiusX,Mathf.RoundToInt(drawHeight * .87f / TownProjection.DepthScale)),isPaved);
                DrawFountainSetting(canvas, settingCenter, isPaved,
                    apronRadiusX, apronRadiusY);
                TownForecourt.PaintFountainApron(canvas, settingCenter, apronRadiusX, apronRadiusY, isPaved);
                // Keep trees, planters and furniture out of the fountain's visible setting.
                // This reservation affects decoration placement, not walk collision.
                foreach (var cell in cells)
                {
                    Vector2 cellCenter = ((Vector2)cell + Vector2.One * .5f) * PixelsPerCell;
                    float nx = (cellCenter.X - settingCenter.X) / (float)(apronRadiusX + 20);
                    float ny = (cellCenter.Y - settingCenter.Y) / (float)(apronRadiusY + 20);
                    if (nx * nx + ny * ny <= 1f)
                        fountainCourtKeepout.Add(cell);
                }
                // Keep a clear, generous walk from the nearest street frontage to the basin.
                // The plaza is paved as one surface, so this reserved corridor stays legible
                // without introducing a separate path texture or crossing the fountain sprite.
                var approach = cells.Where(c => Neighbors.Any(n => roadCells.Contains(c + n)))
                    .OrderBy(c => (((Vector2)c + Vector2.One * .5f) * PixelsPerCell
                        - (Vector2)settingCenter).LengthSquared()).ThenBy(c => c.Y).ThenBy(c => c.X)
                    .FirstOrDefault();
                if (cells.Contains(approach))
                {
                    Vector2 approachEnd = ((Vector2)approach + Vector2.One * .5f) * PixelsPerCell;
                    Vector2 direction = (approachEnd - (Vector2)settingCenter).Normalized();
                    float ellipseScale = MathF.Sqrt(
                        direction.X * direction.X / (apronRadiusX * apronRadiusX)
                        + direction.Y * direction.Y / (apronRadiusY * apronRadiusY));
                    Vector2 walkStart = (Vector2)settingCenter + direction / Math.Max(.001f, ellipseScale);
                    foreach (var cell in cells)
                    {
                        Vector2 point = ((Vector2)cell + Vector2.One * .5f) * PixelsPerCell;
                        if (Geometry2D.GetClosestPointToSegment(point, walkStart, approachEnd)
                                .DistanceTo(point) <= 42f)
                        {
                            fountainCourtKeepout.Add(cell);
                        }
                    }
                }
                AddProp(textures, canvas, props, fountainKey, pixelX - drawWidth / 2,
                    topY, drawWidth, drawHeight);
            }
        }

        if (town.Axis is { } frontage && fountainSettingCenter is { } basin)
        {
            // A matched pair of planters frames the civic entrance. Require
            // clearance on both sides before placing either one.
            var pot = textures["civic_flowers"].GetSize();
            var pair = new[] { -1,1 }.Select(sign =>
                new Rect2I((Vector2I)frontage.Door + new Vector2I(sign*58-pot.X/2,44-pot.Y),pot)).ToArray();
            bool Fits(Rect2I sprite)
            {
                var bounds = TownPropBody.From("civic_flowers",sprite).Bounds.Grow(7);
                if (props.Any(p => TownPropBody.From(p.AssetKey,p.Destination).Bounds.Grow(24).Intersects(bounds))) return false;
                for (int y=(int)bounds.Position.Y/32;y<=bounds.End.Y/32;y++)
                for (int x=(int)bounds.Position.X/32;x<=bounds.End.X/32;x++)
                {
                    Vector2I c = new(x,y);
                    if (!Inside(c,width,height) || built.Contains(c) || town.Layout.BlockedTerrainCells.Contains(c)
                        || ((reserved.Contains(c) || roadCells.Contains(c)) && bounds.HasPoint(CellCenter(c)))) return false;
                }
                return true;
            }
            if (pair.All(Fits))
                foreach (var p in pair) props.Add(new("civic_flowers",p));
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Vector2 point = CellCenter(new(x,y));
                if (Geometry2D.GetClosestPointToSegment(point, frontage.Door, basin).DistanceTo(point) < 62)
                    fountainCourtKeepout.Add(new(x,y));
            }
        }
        PlaceStreetProps(canvas, town, textures, built, roadCells, reserved, publicCells,
            fountainCourtKeepout, solidPropAnchors, fountainSettingCenter, props, rng, projectedRoofs,
            includesCurb, approaches, occupiedNorth, climateAt);
        var plazaCells = town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza")
            .SelectMany(p => p.Cells).ToHashSet();
        int lamps = 0, benches = 0;
        foreach (var prop in props.Where(p => p.AssetKey is "civic_lamp" or "oak_bench"))
        {
            if (!FurnitureFits(prop.AssetKey, prop.Destination, town, includesCurb, plazaCells))
                throw new InvalidOperationException($"Street furniture crosses pavement in seed {town.Streets.Seed}.");
            if (prop.AssetKey == "civic_lamp") lamps++; else benches++;
        }
        GD.Print($"TOWN_FURNITURE seed={town.Streets.Seed} lamps={lamps} benches={benches}");
        var bodies = props.Select(p => TownPropBody.From(p.AssetKey, p.Destination)).ToList();
        reserved.UnionWith(built);
        TownWinterSeats.Paint(canvas, textures["civic_stone"], town, props, bodies, reserved, includesCurb, climateAt);
        TownTreeWells.Plant(canvas, town, publicCells, props, bodies, reserved, includesCurb, climateAt);
        var silhouettes = props.Select(prop => prop.Destination)
            .Select(d => ProjectedPropRect(d.Position.X,d.Position.Y,d.Size.X,d.Size.Y))
            .Concat(projectedRoofs).ToArray();
        TownGardens.Plant(canvas, town, includesCurb, reserved, bodies, silhouettes, climateAt);
        return bodies;
    }

    private static HashSet<Vector2I> PavedCourts(ProceduralTownExperiment town, HashSet<Vector2I> buildings)
    {
        var pavedFrontages = town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza")
            .SelectMany(p => p.Cells).ToHashSet();
        var roads = town.Layout.RoadCells;
        // Finish the public square up to the adjacent street, including diagonal
        // street edges that would otherwise leave isolated islands of turf.
        foreach (var c in pavedFrontages.ToArray())
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                var neighbor = c + new Vector2I(x, y);
                if (roads.Contains(neighbor)) pavedFrontages.Add(neighbor);
            }
        // Where the front of a market building faces a nearby street, shoppers
        // share one paved apron across the run of doors and display windows.
        // Only complete, unobstructed strips that actually meet the road qualify.
        foreach (var building in town.Layout.Buildings.Where(b => b.IsPlazaFront || b.Use is Layout.BuildingUse.Shop
                     or Layout.BuildingUse.Inn or Layout.BuildingUse.Workshop))
        {
            var access = building.Entrance;
            if (access.RouteToRoad.Count == 0) continue;
            var outward = access.RouteToRoad[0] - access.DoorCell;
            var across = new Vector2I(-outward.Y, outward.X);
            var footprint = building.FootprintCells.ToHashSet();
            var front = access.DoorCell;
            while (footprint.Contains(front - across) && !footprint.Contains(front - across + outward))
                front -= across;
            for (; footprint.Contains(front) && !footprint.Contains(front + outward); front += across)
            {
                var strip = new List<Vector2I>(5);
                for (int step = 1; step <= 6; step++)
                {
                    var cell = front + outward * step;
                    if (!Inside(cell, town.Streets.Width, town.Streets.Height) || buildings.Contains(cell)
                        || town.Streets.TerrainCost[cell.Y * town.Streets.Width + cell.X] >= 20f) break;
                    if (roads.Contains(cell))
                    {
                        strip.Add(cell);
                        pavedFrontages.UnionWith(strip);
                        break;
                    }
                    strip.Add(cell);
                }
            }


        }

        return pavedFrontages;
    }

    // Collect every public walk in one binary mask. A summed-area table gives
    // each edge a rounded curb, including bends, without drawing seams through
    // intersections or repeating the curb across a door or a plaza.
    private static Func<int, int, bool> PaintStreetNetwork(Image canvas, ProceduralTownExperiment town, Image stone,
        HashSet<Vector2I> buildings, Vector2I[][] alleys, List<Vector2[]>? approaches,
        Func<Vector2, Vector2>? climateAt, out Func<int, int, bool> includesCurb)
    {
        int width = canvas.GetWidth(), height = canvas.GetHeight(), stride = width + 1;
        var area = new int[stride * (height + 1)];
        // The campaign's no-build setback includes dry sand. Only spurs fitted
        // to an actual berth may cross it. Keep the rest of the street mask dry.
        var berthCells = new HashSet<int>();
        bool Permitted(int index) => town.Streets.TerrainCost[index] < 20f || berthCells.Contains(index);
        void Mark(int x, int y, bool toBerth = false)
        {
            int index = y / PixelsPerCell * town.Streets.Width + x / PixelsPerCell;
            if (toBerth) berthCells.Add(index);
            if (toBerth || town.Streets.TerrainCost[index] < 20f)
                area[(y + 1) * stride + x + 1] = 1;
        }
        void Segment(Vector2 a, Vector2 b, float radius, bool toBerth = false)
        {
            int left = Math.Max(0, Mathf.FloorToInt(Math.Min(a.X, b.X) - radius));
            int right = Math.Min(width, Mathf.CeilToInt(Math.Max(a.X, b.X) + radius));
            int top = Math.Max(0, Mathf.FloorToInt(Math.Min(a.Y, b.Y) - radius));
            int bottom = Math.Min(height, Mathf.CeilToInt(Math.Max(a.Y, b.Y) + radius));
            Vector2 ab = b - a;
            float length2 = Math.Max(.001f, ab.LengthSquared());
            for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
            {
                int cellIndex = y / PixelsPerCell * town.Streets.Width + x / PixelsPerCell;
                if (!toBerth && town.Streets.TerrainCost[cellIndex] >= 20f) continue;
                float dx = x + .5f - a.X, dy = y + .5f - a.Y;
                float along = Math.Clamp((dx * ab.X + dy * ab.Y) / length2, 0f, 1f);
                float offsetX = dx - ab.X * along, offsetY = dy - ab.Y * along;
                if (offsetX * offsetX + offsetY * offsetY <= radius * radius)
                {
                    if (toBerth) berthCells.Add(cellIndex);
                    area[(y + 1) * stride + x + 1] = 1;
                }
            }
        }

        if(approaches != null)
            foreach(var path in approaches)
            for(int i=1;i<path.Length;i++)
                Segment(path[i-1],path[i],24);

        foreach (var cell in PavedCourts(town, buildings))
            for (int y = 0; y < PixelsPerCell; y++)
            for (int x = 0; x < PixelsPerCell; x++)
                Mark(cell.X * PixelsPerCell + x, cell.Y * PixelsPerCell + y);

        foreach (var road in town.Streets.Roads.Where(r => r.Class != TownRoadClass.Boundary))
            for (int i = 1; i < road.Points.Count; i++)
                Segment(road.Points[i - 1] * PixelsPerCell, road.Points[i] * PixelsPerCell,
                    road.Width * PixelsPerCell * .5f);

        foreach (var building in town.Layout.Buildings)
        {
            if (building.Entrance.RouteToRoad.Count == 0) continue;
            Vector2 previous = CellCenter(building.Entrance.DoorCell);
            foreach (var cell in building.Entrance.RouteToRoad)
            {
                Vector2 next = CellCenter(cell);
                Segment(previous, next, 18f);
                previous = next;
            }
            Segment(previous, NearestRoadPoint(previous, town.Streets.Roads), 18f);
        }

        foreach (var alley in alleys)
        {
            Vector2 previous = CellCenter(alley[0]);
            foreach (var c in alley)
            {
                Vector2 center = CellCenter(c);
                Segment(previous, center, 20f);
                previous = center;
            }
            Segment(previous, NearestRoadPoint(previous, town.Streets.Roads), 20f);
        }
        foreach (var dock in town.Docks)
            Segment(dock.Approach, dock.Start + dock.Axis * 8, Math.Min(28, dock.Width / 2), approaches != null);
        if (town.Axis is { } axis) Segment(axis.Door, axis.Court, 56f);
        var pattern = TownCourtPaving.Fill(area, town, buildings);
        for (int y = 1; y <= height; y++)
        {
            int rowTotal = 0;
            for (int i = y * stride + 1; i < (y + 1) * stride; i++)
            {
                rowTotal += area[i];
                area[i] = rowTotal + area[i - stride];
            }
        }

        // Clipping the sample window at the map edge used to treat a cut
        // through solid paving as 100% paved. Continue only the real exits.
        // Else reserve room for the same stone rim, rounded corner and shadow
        // as elsewhere. This acts on the town outline, never streamed slices.
        var mouths = approaches?.Where(path => path.Length > 0).Select(path => path[^1])
            .Concat(town.Docks.Select(dock => (Vector2)dock.Start)).ToArray() ?? Array.Empty<Vector2>();
        float[] Border(int length, Vector2 start, Vector2 along)
        {
            var weights = new float[length];
            foreach (var mouth in mouths)
            {
                var delta = mouth - start;
                if (Math.Abs(delta.Cross(along)) > 16) continue;
                int center = Mathf.RoundToInt(delta.Dot(along));
                for (int i = Math.Max(0, center - 52); i <= Math.Min(length - 1, center + 52); i++)
                    weights[i] = Math.Max(weights[i], 1 - Mathf.SmoothStep(28, 52, Math.Abs(i - center)));
            }
            return weights;
        }
        var east = Border(height, new(width, 0), Vector2.Down);
        var west = Border(height, Vector2.Zero, Vector2.Down);
        var north = Border(width, Vector2.Zero, Vector2.Right);
        var south = Border(width, new(0, height), Vector2.Right);
        static float Fade(int d, float mouth) => Mathf.Lerp(Math.Clamp((d + 4f) / 23f, 0f, 1f), 1f, mouth);

        float Coverage(int x, int y)
        {
            const int radius = 11;
            int left = Math.Max(0, x - radius), right = Math.Min(width, x + radius + 1);
            int top = Math.Max(0, y - radius), bottom = Math.Min(height, y + radius + 1);
            int count = area[bottom * stride + right] - area[bottom * stride + left]
                - area[top * stride + right] + area[top * stride + left];
            float amount = count / (float)((right - left) * (bottom - top));
            if (approaches == null || amount == 0) return amount;
            if (x < 19 || x >= width - 19)
                amount *= Fade(Math.Min(x, width - 1 - x), (x < 19 ? west : east)[Math.Clamp(y, 0, height - 1)]);
            if (y < 19 || y >= height - 19)
                amount *= Fade(Math.Min(y, height - 1 - y), (y < 19 ? north : south)[Math.Clamp(x, 0, width - 1)]);
            return amount;
        }

        // Read the small stone tile once and write the RGBA8 canvas in one
        // upload. Avoid crossing the native image boundary for every pixel.
        int stoneWidth = stone.GetWidth(), stoneHeight = stone.GetHeight();
        var stoneColors = new Color[stoneWidth * stoneHeight];
        for (int y = 0; y < stoneHeight; y++)
        for (int x = 0; x < stoneWidth; x++)
            stoneColors[y * stoneWidth + x] = stone.GetPixel(x, y);
        // Climate changes slowly. Sample only the cells that meet the
        // curb, once per cell, during the town bake.
        float[]? frost = climateAt == null ? null : new float[town.Streets.Width * town.Streets.Height];
        if (frost != null) Array.Fill(frost,-1f);
        Color shadow = new("#3d4445"), curbShade = new("#877566"), curbFace = new("#d6bf9e"),
            curbLight = new("#f5dec2");
        if (canvas.GetFormat() != Image.Format.Rgba8 || canvas.HasMipmaps())
            throw new ArgumentException("Street canvas must be unmipped RGBA8.");
        byte[] pixels = canvas.GetData();
        int cellsWide = (width + PixelsPerCell - 1) / PixelsPerCell;
        int cellsHigh = (height + PixelsPerCell - 1) / PixelsPerCell;
        for (int cellY = 0; cellY < cellsHigh; cellY++)
        for (int cellX = 0; cellX < cellsWide; cellX++)
        {
            // No pixel in this 32px cell can have street coverage unless the
            // paved mask reaches within the 11px coverage radius of the cell.
            int left = Math.Max(0, cellX * PixelsPerCell - 11);
            int right = Math.Min(width, (cellX + 1) * PixelsPerCell + 11);
            int top = Math.Max(0, cellY * PixelsPerCell - 11);
            int bottom = Math.Min(height, (cellY + 1) * PixelsPerCell + 11);
            if (area[bottom * stride + right] - area[bottom * stride + left]
                - area[top * stride + right] + area[top * stride + left] == 0) continue;
            for (int y = cellY * PixelsPerCell; y < Math.Min((cellY + 1) * PixelsPerCell, height); y++)
            for (int x = cellX * PixelsPerCell; x < Math.Min((cellX + 1) * PixelsPerCell, width); x++)
            {
                float amount = Coverage(x, y);
                if (amount < .18f) continue;
                int index = y / PixelsPerCell * town.Streets.Width + x / PixelsPerCell;
                if (!Permitted(index)) continue;
                Color color;
                if (amount < .35f)
                {
                    int pixel = (y * width + x) * 4;
                    Color original = new(pixels[pixel] / 255f, pixels[pixel + 1] / 255f,
                        pixels[pixel + 2] / 255f, pixels[pixel + 3] / 255f);
                    color = original.Lerp(shadow, (amount - .18f) * 2.3f);
                }
                else if (amount < .57f)
                {
                    float dx = Coverage(x + 2, y) - amount, dy = Coverage(x, y + 2) - amount;
                    int along = Math.Abs(dx) > Math.Abs(dy) ? y : x;
                    color = amount < .40f || amount > .53f || along % 18 == 0
                        ? curbShade : amount < .45f ? curbLight : curbFace;
                }
                else
                {
                    color = TownCourtPaving.Finish(stoneColors, stoneWidth, stoneHeight, pattern, width / TownCourtPaving.Step, x, y);
                    if (amount < .67f) color = color.Lerp(shadow, (.67f - amount) * 1.6f);
                }
                if (amount < .96f && frost != null)
                {
                    ref float snow = ref frost[index];
                    if (snow < 0)
                    {
                        Vector2 center = new((x/PixelsPerCell+.5f)*PixelsPerCell,(y/PixelsPerCell+.5f)*PixelsPerCell);
                        snow = Mathf.SmoothStep(.45f,.92f,climateAt!(center).Y);
                    }
                    if (snow > .01f)
                    {
                        // Small banks at the street edge. Keep the lane, plaza
                        // and every door clear. Break the banks into windrows.
                        float wave = MathF.Sin(x*.039f+y*.031f)+.45f*MathF.Cos(y*.082f-x*.062f);
                        float lip = .48f + wave*.265f - amount;
                        if (lip > -.08f)
                        {
                            Color ice = lip < 0 ? new Color(.42f,.52f,.62f) :
                                lip < .085f ? new Color(.68f,.78f,.86f) : new Color(.94f,.97f,.96f);
                            color = color.Lerp(ice,snow*(lip < 0 ? .41f : .93f));
                        }
                    }
                }
                int offset = (y * width + x) * 4;
                pixels[offset] = (byte)(Math.Clamp(color.R, 0f, 1f) * 255f);
                pixels[offset + 1] = (byte)(Math.Clamp(color.G, 0f, 1f) * 255f);
                pixels[offset + 2] = (byte)(Math.Clamp(color.B, 0f, 1f) * 255f);
                pixels[offset + 3] = (byte)(Math.Clamp(color.A, 0f, 1f) * 255f);
            }
        }
        canvas.SetData(width, height, false, Image.Format.Rgba8, pixels);
        includesCurb = (x, y) => (uint)x < (uint)width && (uint)y < (uint)height
            && Permitted(y / PixelsPerCell * town.Streets.Width + x / PixelsPerCell)
            && Coverage(x, y) >= .35f;
        return (x, y) => (uint)x < (uint)width && (uint)y < (uint)height
            && Permitted(y / PixelsPerCell * town.Streets.Width + x / PixelsPerCell)
            && Coverage(x, y) >= .58f;
    }

    // Check the final rounded stone, excluding walls and grass. Unlike the
    // walk audit this flood cannot take a shortcut through a lawn.
    private static void CheckPaving(ProceduralTownExperiment town, HashSet<Vector2I> built,
        Vector2I[][] alleys, Func<int, int, bool> paved)
    {
        const int step = 4;
        int w = town.Streets.Width * PixelsPerCell / step, h = town.Streets.Height * PixelsPerCell / step;
        var seen = new bool[w * h];
        var queue = new Queue<int>();
        void Reach(int x, int y)
        {
            if ((uint)x >= w || (uint)y >= h || seen[y * w + x]) return;
            var point = new Vector2I(x * step, y * step);
            if (built.Contains(point / PixelsPerCell)
                || (!paved(point.X, point.Y) && !town.OnDeck(point))) return;
            seen[y * w + x] = true;
            queue.Enqueue(y * w + x);
        }
        var gates = town.Layout.Buildings.Select(b => (Vector2I)CellCenter(b.Entrance.RouteToRoad[0]))
            .Concat(alleys.Select(a => (Vector2I)CellCenter(a[0])))
            .Concat(town.Docks.Select(d => d.End - d.Axis * 16)).ToArray();
        Reach(gates[0].X / step, gates[0].Y / step);
        while (queue.TryDequeue(out int i))
        {
            int x = i % w, y = i / w;
            Reach(x-1, y); Reach(x+1, y); Reach(x, y-1); Reach(x, y+1);
        }
        foreach (var p in gates)
            if (!seen[p.Y / step * w + p.X / step])
                throw new InvalidOperationException($"Unpaved approach at {p} in seed {town.Streets.Seed}.");
        GD.Print($"TOWN_PAVING seed={town.Streets.Seed} court_cells={alleys.Length} docks={town.Docks.Length} checked={gates.Length}");
    }

    private static void DrawFountainSetting(Image canvas, Vector2I center, Func<int, int, bool> isPaved,
        int radiusX, int radiusY)
    {
        for (int angle = 0; angle < 360; angle++)
        {
            float radians = Mathf.DegToRad(angle);
            var point = new Vector2(center.X + (radiusX + 6) * MathF.Cos(radians),
                center.Y + (radiusY + 6) * MathF.Sin(radians));
            if (!isPaved((int)point.X, (int)point.Y)) return;
        }
        for (int y = -radiusY; y <= radiusY; y++)
        for (int x = -radiusX; x <= radiusX; x++)
        {
            float distance = (1f - new Vector2(x / (float)radiusX, y / (float)radiusY).Length()) * radiusX;
            if (distance < 0 || distance > 12) continue;
            float a = MathF.Atan2(y/(float)radiusY,x/(float)radiusX) * (24 / MathF.PI);
            Color inset = distance < 1.6f || distance > 10.6f ? new("#997858")
                : distance < 3.5f || distance > 8.5f ? new("#f8dda0")
                : Math.Abs(a - MathF.Round(a)) < .12f ? new("#ebbc6b") : new("#54757c");
            canvas.SetPixel(center.X + x, center.Y + y, inset);
        }
    }

    private static Vector2 CellCenter(Vector2I cell) =>
        ((Vector2)cell + Vector2.One * .5f) * PixelsPerCell;

    private static Vector2 NearestRoadPoint(Vector2 position, IReadOnlyList<TownRoad> roads)
    {
        Vector2 nearest = position;
        float nearestDistance = float.PositiveInfinity;
        foreach (var road in roads.Where(road => road.Class != TownRoadClass.Boundary))
        for (int i = 1; i < road.Points.Count; i++)
        {
            Vector2 point = Geometry2D.GetClosestPointToSegment(position,
                road.Points[i - 1] * PixelsPerCell, road.Points[i] * PixelsPerCell);
            float distance = position.DistanceSquaredTo(point);
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = point;
        }
        return nearest;
    }

    private static void PlaceStreetProps(Image canvas, ProceduralTownExperiment town, IReadOnlyDictionary<string, Image> textures,
        HashSet<Vector2I> buildings, IReadOnlySet<Vector2I> roads, IReadOnlySet<Vector2I> reserved,
        HashSet<Vector2I> publicCells, HashSet<Vector2I> fountainCourtKeepout, HashSet<Vector2I> solidPropAnchors,
        Vector2I? settingCenter, List<TownStreetProp> props, Random rng, IReadOnlyList<Rect2> projectedRoofs,
        Func<int, int, bool> includesCurb, List<Vector2[]>? approaches, IReadOnlySet<int>? occupiedNorth, Func<Vector2,Vector2>? climateAt)
    {
        // At the dirt/stone handoff, a trunk can clear the street while its
        // crown still hides the turn. Reserve the projected approach for trees.
        var gates = (approaches ?? []).SelectMany(path => path.TakeLast(4))
            .Select(p => new Rect2(TownProjection.Ground(p) - new Vector2(32,44), new Vector2(64,70))).ToArray();
        int width = town.Streets.Width, height = town.Streets.Height;
        var dedicatedPlaza = town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza")
            .SelectMany(p => p.Cells).ToHashSet();
        bool Available(Vector2I c) => Inside(c, width, height) && !buildings.Contains(c) && !roads.Contains(c)
            && !reserved.Contains(c) && !solidPropAnchors.Contains(c) && !fountainCourtKeepout.Contains(c)
            && town.Streets.TerrainCost[c.Y * width + c.X] < 20f;

        // Check full projected crowns, signs and canopies as well as their
        // footprints. Apply the same sightline rule to every district.
        bool Place(string key, Vector2I cell, int clearance = 12, Vector2I? lampBase = null,
            bool preview = false, bool cachedLand = false)
        {
            // Woodland candidates were filtered through Available when the
            // list was built. Only the placed-anchor set can change afterward.
            if (cachedLand ? solidPropAnchors.Contains(cell) : !Available(cell)) return false;
            var size = textures[key].GetSize();
            if (key == "civic_linden")
            {
                uint variation = unchecked((uint)(cell.X * 73856093 ^ cell.Y * 19349663 ^ town.Layout.Seed));
                size = (Vector2I)((Vector2)size * (1f + (variation % 9) * .08f));
            }
            int x = cell.X * PixelsPerCell + (PixelsPerCell - size.X) / 2;
            int y = (cell.Y + 1) * PixelsPerCell - size.Y - 3;
            if (lampBase is { } point)
            {
                x = point.X - size.X / 2;
                y = point.Y + 10 - size.Y;
            }
            var sprite = new Rect2I(x, y, size.X, size.Y);
            var body = TownPropBody.From(key, sprite);
            Vector2I first = (Vector2I)(body.Bounds.Position / PixelsPerCell).Floor();
            Vector2I last = (Vector2I)(body.Bounds.End / PixelsPerCell).Floor();
            for (int cy = first.Y; cy <= last.Y; cy++)
            for (int cx = first.X; cx <= last.X; cx++)
            {
                var c = new Vector2I(cx, cy);
                if (body.Blocks(CellCenter(c), PixelsPerCell / 2f) && !Available(c)) return false;
            }
            if (key is "civic_lamp" or "oak_bench"
                && !FurnitureFits(key, sprite, town, includesCurb, dedicatedPlaza)) return false;
            var projected = ProjectedPropRect(x, y, size.X, size.Y);
            // Adjacent plazas can reach our boundary. Include wind sway and
            // protect their sightlines independently of streaming order.
            if (key is "civic_linden" or "civic_cherry" && occupiedNorth is not null && projected.Position.Y < 6)
                for (int col = Mathf.FloorToInt((projected.Position.X - 6) / PixelsPerCell);
                     col <= Mathf.FloorToInt((projected.End.X + 6) / PixelsPerCell); col++)
                    if (occupiedNorth.Contains(col)) return false;
            if (projectedRoofs.Any(roof => projected.Intersects(roof))) return false;
            if (key is "civic_linden" or "civic_cherry" && town.Axis is { } hall)
            {
                // Trunk clearance alone misses a crown leaning across the
                // clock tower entrance. Reserve a short head-height view.
                if (gates.Any(gate => gate.Intersects(projected))) return false;
                var door = TownProjection.Ground(hall.Door);
                if (new Rect2(door - new Vector2(48,20), new Vector2(96,144)).Intersects(projected))
                    return false;
            }
            foreach (var dock in town.Docks)
            {
                var keepout = new Rect2(TownProjection.Ground(dock.Deck.Position),
                    TownProjection.Ground(dock.Deck.Size)).Grow(12);
                if (projected.Intersects(keepout)) return false;
            }
            foreach (var other in props)
            {
                var d = other.Destination;
                var rect = ProjectedPropRect(d.Position.X, d.Position.Y, d.Size.X, d.Size.Y);
                int gap = other.AssetKey == "civic_basin" ? 28 : clearance;
                // Only crowns may overlap. Protect the trunks and every street furnishing.
                if (key == "civic_linden" && other.AssetKey == key)
                    gap = -(int)Math.Min(projected.Size.X, rect.Size.X) / 3;
                if (projected.Grow(gap).Intersects(rect)) return false;
                if (key == other.AssetKey)
                {
                    int spacing = key switch
                    {
                        "civic_lamp" => 150, "civic_stall" => 224, "civic_cherry" => 210,
                        "oak_bench" => 94, _ => 0
                    };
                    if (projected.GetCenter().DistanceTo(rect.GetCenter()) < spacing) return false;
                }
            }
            if (preview) return true;
            int fir = key == "civic_linden" && climateAt != null
                ? NorthernFir.Choose(unchecked((uint)(town.Layout.Seed ^ cell.X*72043 ^ cell.Y*54787)),
                    climateAt(new Vector2(x+size.X/2,y+size.Y)).Y) : -1;
            if (!AddProp(textures, canvas, props, key, x, y, size.X, size.Y, fir)) return false;
            solidPropAnchors.Add(cell);
            return true;
        }

        // Select candidates close to a design anchor. If a bay is too tight,
        // leave it empty instead of scattering the prop elsewhere.
        bool PlaceNear(string key, IEnumerable<Vector2I> cells, Vector2 target, float radius)
        {
            var sites = cells.Where(Available).Where(c => CellCenter(c).DistanceTo(target) <= radius)
                .OrderBy(c => CellCenter(c).DistanceSquaredTo(target)).ThenBy(c => c.Y).ThenBy(c => c.X);
            return sites.Any(c => Place(key, c));
        }

        foreach (var plaza in town.Layout.Parcels.Where(p => p.PublicUse == "central_plaza"))
        {
            if (settingCenter is not { } focus) continue;
            var center = (Vector2)focus;
            var edges = plaza.Cells.Where(c => Neighbors.Any(n => !publicCells.Contains(c + n))).ToArray();
            // A single flowering tree shades a side of the square. The matching
            // low beds and seats follow its perimeter, leaving the axis open.
            if (!PlaceNear("civic_cherry", edges, center + new Vector2(-162, 12), 95))
                PlaceNear("civic_cherry", edges, center + new Vector2(162, 12), 95);
            foreach (int side in new[] { -1, 1 })
            {
                PlaceNear("oak_bench", plaza.Cells, center + new Vector2(side * 124, -55), 100);
                PlaceNear("civic_flowers", edges, center + new Vector2(side * 110, 88), 64);
            }
        }

        foreach (var lot in town.Layout.Parcels.Where(p => p.PublicUse != "central_plaza"))
        {
            if (lot.Cells.Count == 0) continue;
            Vector2 center = lot.Cells.Aggregate(Vector2.Zero, (v, c) => v + CellCenter(c)) / lot.Cells.Count;
            if (lot.IsPublicSpace)
            {
                // Preserve small lawns for low wildflowers.
                if (lot.Cells.Count >= 10 && PlaceNear("civic_linden", lot.Cells, center, 56))
                    PlaceNear("oak_bench", lot.Cells, center + Vector2.Down * 76, 48);
                continue;
            }
            var frontage = lot.Cells.Where(c => Neighbors.Any(n => roads.Contains(c + n))).ToArray();
            if (lot.District == Layout.District.Market)
                PlaceNear("civic_stall", frontage, center, 200);
            if (lot.District == Layout.District.Craft)
                PlaceNear("barrels", frontage, center, 130);
        }

        // If the basin took the only seating bay, use an unpaved public court.
        if (!props.Any(p => p.AssetKey == "oak_bench"))
        {
            Vector2 center = town.Streets.Center * PixelsPerCell;
            if (!PlaceNear("oak_bench", publicCells, center, 900))
            {
                var verge = roads.SelectMany(c => Neighbors.Select(n => c + 2 * n)).Distinct();
                PlaceNear("oak_bench", verge, center, 1200);
            }
        }

        PlaceRegularStreetLamps(town, (point, preview) =>
            Place("civic_lamp", point / PixelsPerCell, 12, point, preview));

        // The settlement has tended gardens. Woodland beyond the surveyed
        // parcels grows in irregular clumps, with broad breaks between them
        // and occasional trees standing alone. Keep all candidates on the same
        // outer/wooded ground as before; Place still enforces every footprint,
        // road, roof and prop clearance rule.
        var lots = town.Layout.Parcels.SelectMany(p => p.Cells).ToHashSet();
        var woodlandCells = new List<Vector2I>();
        for (int y = 1; y < height - 1; y++)
        for (int x = 1; x < width - 1; x++)
        {
            var c = new Vector2I(x, y);
            if (lots.Contains(c) || !Available(c)) continue;
            bool woodland = town.Streets.TerrainCost[y * width + x] > 2.35f;
            bool nearEdge = x < 6 || y < 6 || x >= width - 6 || y >= height - 6;
                if (woodland || nearEdge || Neighbors.All(n => !roads.Contains(c + n))) woodlandCells.Add(c);
        }

        if (woodlandCells.Count == 0) return;
        int groveCount = Math.Clamp((width * height + 449) / 450, 3, 16);
        var groveCenters = new List<Vector2I>();
        for (int grove = 0; grove < groveCount; grove++)
        {
            var center = woodlandCells[rng.Next(woodlandCells.Count)];
            if (groveCenters.Any(c => (center - c).LengthSquared() < 100)) continue;
            groveCenters.Add(center);
            int radiusX = rng.Next(5, 11), radiusY = rng.Next(6, 14);
            float aspect = .68f + (float)rng.NextDouble() * .64f;
            int targetTrees = rng.Next(4, 9);
            // A skipped wedge opens a view through each grove. Varying its
            // direction and width keeps the edges from reading as circles.
            float vistaAngle = (float)rng.NextDouble() * Mathf.Tau;
            float vistaHalfWidth = .18f + (float)rng.NextDouble() * .22f;
            var sites = woodlandCells
                .Select(c =>
                {
                    float dx = c.X - center.X, dy = (c.Y - center.Y) * aspect;
                    float angle = Mathf.Atan2(dy, dx);
                    float angleDelta = Mathf.Abs(Mathf.Wrap(angle - vistaAngle, -Mathf.Pi, Mathf.Pi));
                    float distance = dx * dx / (radiusX * radiusX) + dy * dy / (radiusY * radiusY);
                    return (Cell: c, Distance: distance, AngleDelta: angleDelta);
                })
                .Where(s => s.Distance <= 1f && (s.AngleDelta > vistaHalfWidth || rng.NextDouble() > .82))
                .OrderBy(s => s.Distance + (float)rng.NextDouble() * .24f)
                .ToArray();
            int planted = 0;
            foreach (var site in sites)
            {
                if (rng.NextDouble() < .16) continue;
                if (!Place("civic_linden", site.Cell, 9, cachedLand: true)) continue;
                if (++planted >= targetTrees) break;
            }
        }

        // A small number of independent trees soften the open ground between
        // groves without restoring a uniform scatter.
        foreach (var cell in woodlandCells.OrderBy(_ => rng.Next()).Take(woodlandCells.Count / 34))
            if (rng.NextDouble() < .42) Place("civic_linden", cell, 9, cachedLand: true);
    }

    // Graph edges split at every bend and junction. Join shallow turns before
    // measuring stations so a tiny edge cannot reset spacing or swap verges.
    private static IEnumerable<TownRoad> LampRuns(TownPlan streets)
    {
        var edges = streets.Roads.Where(r => r.Class != TownRoadClass.Boundary)
            .OrderBy(r => r.Class).ThenByDescending(r => r.Points[0].DistanceSquaredTo(r.Points[^1])).ToArray();
        var used = new HashSet<TownRoad>();
        foreach (var road in edges)
        {
            if (!used.Add(road)) continue;
            var points = road.Points.ToList();
            int Extend(int node)
            {
                while (true)
                {
                    Vector2 tangent = (points[^1] - points[^2]).Normalized();
                    TownRoad? next = null;
                    int to = -1;
                    float alignment = .74f;
                    foreach (var edge in edges)
                    {
                        if (edge.Class != road.Class || used.Contains(edge)) continue;
                        int neighbor = edge.StartNode == node ? edge.EndNode : edge.EndNode == node ? edge.StartNode : -1;
                        if (neighbor < 0) continue;
                        float dot = tangent.Dot((streets.Nodes[neighbor] - points[^1]).Normalized());
                        if (dot <= alignment) continue;
                        alignment = dot;
                        next = edge;
                        to = neighbor;
                    }
                    if (next is null) return node;
                    used.Add(next);
                    points.Add(streets.Nodes[to]);
                    node = to;
                }
            }
            int end = Extend(road.EndNode);
            points.Reverse();
            int start = Extend(road.StartNode);
            points.Reverse();
            yield return new TownRoad(road.Class, start, end, points);
        }
    }

    // Place lamps at regular arc-length stations on a consistent road side.
    // Their entire projected ground foot stays on the verge beyond curb paving.
    private static void PlaceRegularStreetLamps(ProceduralTownExperiment town, Func<Vector2I, bool, bool> place)
    {
        const float spacing = 9 * PixelsPerCell;
        foreach (var road in LampRuns(town.Streets))
        {
            if (road.Class == TownRoadClass.Boundary) continue;
            var segments = new List<(Vector2 A, Vector2 Tangent, float Start)>();
            float length = 0;
            for (int i = 1; i < road.Points.Count; i++)
            {
                Vector2 a = road.Points[i - 1] * PixelsPerCell;
                Vector2 ab = road.Points[i] * PixelsPerCell - a;
                if (ab.Length() < .01f) continue;
                segments.Add((a, ab.Normalized(), length));
                length += ab.Length();
            }
            if (length < 120) continue;
            // Move the whole row, never individual poles. Score both verges and
            // four phases so doors and street corners leave fewer missing lamps.
            var best = new List<Vector2I>();
            foreach (int side in new[] { 1, -1 })
            for (int phase = 0; phase < 4; phase++)
            {
                var row = new List<Vector2I>();
                float start = length < spacing ? length / 2 : 52 + phase * spacing / 4;
                for (float station = start; station <= length - 40; station += spacing)
                {
                    var segment = segments.Last(s => s.Start <= station);
                    Vector2 normal = new(-segment.Tangent.Y, segment.Tangent.X);
                    var target = segment.A + segment.Tangent * (station - segment.Start)
                        + side * normal * (road.Width * PixelsPerCell * .5f + 27f);
                    var point = (Vector2I)target.Round();
                    if (place(point, true)) row.Add(point);
                }
                if (row.Count > best.Count) best = row;
            }
            foreach (var point in best) place(point, false);
        }
    }

    private static bool FurnitureFits(string key, Rect2I d, ProceduralTownExperiment town,
        Func<int, int, bool> includesCurb, IReadOnlySet<Vector2I> plaza)
    {
        // Back-project the entire bench (including backrest and both ends) or
        // the stone plinth of a lamp onto the road mask. Add 3 px for rounding.
        bool bench = key == "oak_bench";
        int top = d.End.Y - Mathf.CeilToInt((bench ? d.Size.Y : 15) / TownProjection.DepthScale);
        bool plazaSeat = bench && plaza.Contains(new Vector2I(d.GetCenter().X, d.End.Y - 1) / PixelsPerCell);
        for (int y = top - 3; y < d.End.Y + 3; y++)
        for (int x = d.Position.X - 3; x < d.End.X + 3; x++)
        {
            if ((uint)x >= (uint)(town.Streets.Width * PixelsPerCell)
                || (uint)y >= (uint)(town.Streets.Height * PixelsPerCell)) return false;
            var cell = new Vector2I(x, y) / PixelsPerCell;
            if (town.Streets.TerrainCost[cell.Y * town.Streets.Width + cell.X] >= 20f
                || town.Layout.ReservedCells.Contains(cell)) return false;
            if (plazaSeat ? !plaza.Contains(cell) || town.Layout.RoadCells.Contains(cell)
                : includesCurb(x, y)) return false;
        }
        return true;
    }

    private static Image? Find(IReadOnlyDictionary<string, Image> textures, string key) =>
        textures.TryGetValue(key, out var image) && image is not null && !image.IsEmpty() ? image : null;

    internal static void PaintGroundCell(Image dst, IReadOnlyDictionary<string, Image> textures,
        ProceduralTownExperiment town, Vector2I cell, Vector2I destination)
    {
        int width = town.Streets.Width, height = town.Streets.Height;
        int mappedX = Math.Clamp(cell.X, 0, width - 1), mappedY = Math.Clamp(cell.Y, 0, height - 1);
        float terrain = town.Streets.TerrainCost[mappedY * width + mappedX];
        bool water = terrain >= 20f;
        Image grass = textures["civic_lawn"], lake = textures["water"];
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
                float treeCover = Math.Clamp((terrain - 2.1f) / .8f + grove * .12f, 0, 1);
                color = baseGrass.Lerp(new Color(.13f, .31f, .29f), .40f * treeCover);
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
        Image? grassTexture = Find(textures, "civic_lawn");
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
    private static Rect2 ProjectedPropRect(int x, int y, int width, int height)
    {
        int baseline = Mathf.RoundToInt((y + height) * TownProjection.DepthScale);
        return new Rect2(x, baseline - height, width, height);
    }

    private readonly record struct FountainPlacement(Vector2I Anchor, Vector2I Footprint, int Width, int Height);

    private static FountainPlacement? FindFountainPlacement(HashSet<Vector2I> plaza, IReadOnlySet<Vector2I> roads,
        IReadOnlySet<Vector2I> reserved, HashSet<Vector2I> buildings, int width, int height,
        int imageWidth, int imageHeight, IReadOnlyList<Rect2> projectedRoofs, TownCivicAxis? axis)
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
        // Search the largest footprint that actually fits the open square. At 4x4 cells
        // the new 142px basin still renders at 128px wide, over 40% larger than the old
        // player-level fountain, while a 5x4 court can preserve its full native artwork.
        var candidates = new List<(Vector2I Cell, Vector2I Footprint, float Scale, float Distance, float RoofOverlap)>();
        int maxCellsX = Math.Min(7, Math.Max(2, Mathf.CeilToInt(imageWidth / (float)PixelsPerCell)));
        int maxCellsY = Math.Min(7, Math.Max(2, Mathf.CeilToInt(imageHeight / (float)PixelsPerCell)));
        for (int cellsY = maxCellsY; cellsY >= 2; cellsY--)
        for (int cellsX = maxCellsX; cellsX >= 2; cellsX--)
        {
            float scale = Math.Min(1f, Math.Min(cellsX * PixelsPerCell / (float)imageWidth,
                cellsY * PixelsPerCell / (float)imageHeight));
            if (scale < .55f) continue;
            var footprint = new Vector2I(cellsX, cellsY);
            foreach (var cell in reachable)
            {
                bool fits = true;
                for (int y = 0; y < cellsY && fits; y++)
                for (int x = 0; x < cellsX; x++)
                    if (!Free(cell + new Vector2I(x, y))) { fits = false; break; }
                if (!fits) continue;
                int drawWidth = Math.Max(1, Mathf.RoundToInt(imageWidth * scale));
                int drawHeight = Math.Max(1, Mathf.RoundToInt(imageHeight * scale));
                int baseX = cell.X * PixelsPerCell + cellsX * PixelsPerCell / 2;
                int baseY = (cell.Y + cellsY) * PixelsPerCell;
                Rect2 basinRect = ProjectedPropRect(baseX - drawWidth / 2, baseY - drawHeight,
                    drawWidth, drawHeight).Grow(10f);
                float roofOverlap = projectedRoofs.Sum(roof =>
                {
                    Rect2 intersection = basinRect.Intersection(roof);
                    return intersection.Size.X > 0 && intersection.Size.Y > 0
                        ? intersection.Size.X * intersection.Size.Y : 0f;
                });
                Vector2 center = (Vector2)cell + new Vector2(cellsX * .5f, cellsY * .5f);
                float score = center.DistanceSquaredTo(centroid);
                if (axis != null)
                {
                    float separation = (baseY - axis.Door.Y) * TownProjection.DepthScale - drawHeight;
                    score += 6 * Math.Abs(baseX - axis.Door.X) / PixelsPerCell
                        + 1.5f * Math.Max(0, 44 - separation);
                }
                candidates.Add((cell, footprint, scale, score, roofOverlap));
            }
        }
        if (candidates.Count == 0) return null;
        // Prefer a slightly smaller basin with a clean skyline. If every footprint
        // touches a projected roof, retain the least-occluded fitting option.
        var best = candidates.OrderBy(c => c.RoofOverlap).ThenByDescending(c => c.Scale).ThenBy(c => c.Distance)
            .ThenBy(c => c.Cell.Y).ThenBy(c => c.Cell.X).First();
        return new FountainPlacement(best.Cell, best.Footprint,
            Math.Max(1, Mathf.RoundToInt(imageWidth * best.Scale)),
            Math.Max(1, Mathf.RoundToInt(imageHeight * best.Scale)));
    }

    internal static void PaintProp(Image canvas, Rect2I dest, Image source)
    {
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

    private static bool AddProp(IReadOnlyDictionary<string, Image> textures, Image canvas,
        List<TownStreetProp> props, string key, int x, int y, int width, int height, int fir = -1)
    {
        Image? source = Find(textures, key); if (source is null) return false;
        int sw = source.GetWidth(), sh = source.GetHeight();
        float scale = Math.Min(width / (float)sw, height / (float)sh);
        int drawWidth = Math.Max(1, (int)MathF.Round(sw * scale));
        int drawHeight = Math.Max(1, (int)MathF.Round(sh * scale));
        int drawX = x + (width - drawWidth) / 2;
        int drawY = y + height - drawHeight; // bottom-center anchor preserves natural sprite proportions
        if (key is "civic_linden" or "civic_cherry" or "civic_basin" or "civic_lamp" or "civic_stall")
            PaintCastShadow(canvas, fir >= 0 ? NorthernFir.Art(fir) : source, drawX, drawY + drawHeight, drawWidth, drawHeight);
        DrawPropShadow(canvas, drawX, drawY, drawWidth, drawHeight);
        props.Add(new TownStreetProp(key, new Rect2I(drawX, drawY, drawWidth, drawHeight), fir));
        return true;
    }

    private static void PaintCastShadow(Image ground, Image cutout, int x, int foot, int width, int height)
    {
        // Cast the actual leaf/stone/iron silhouette across the paving in the
        // same down-right light as the architecture. Holes in foliage pass light.
        int length = Math.Max(3, height / 4);
        var ink = new Color("#302c42");
        for (int row = 0; row < length; row++)
        {
            float elevation = (row + .5f) / length;
            int py = foot + row - Math.Max(2, height / 14);
            if ((uint)py >= (uint)ground.GetHeight()) continue;
            int sy = Math.Clamp((int)((1f - elevation) * cutout.GetHeight()), 0, cutout.GetHeight() - 1);
            int drift = (int)(elevation * height * .34f);
            for (int column = 0; column < width; column++)
            {
                int px = x + drift + column;
                if ((uint)px >= (uint)ground.GetWidth()) continue;
                int sx = column * cutout.GetWidth() / width;
                float coverage = cutout.GetPixel(sx, sy).A;
                coverage += cutout.GetPixel(Math.Min(cutout.GetWidth() - 1, sx + 1), sy).A;
                Color baseColor = ground.GetPixel(px, py);
                ground.SetPixel(px, py, baseColor.Lerp(ink, coverage * (.17f - .044f * elevation)));
            }
        }
    }

    private static void DrawPropShadow(Image canvas, int x, int y, int width, int height)
    {
        // A small, soft shadow falls down-right from the base; keep it independent of sprite height.
        float rx = Math.Max(5f, width * .38f), ry = Math.Max(2.5f, Math.Min(7f, width * .085f));
        float cx = x + width * .5f + 4f, cy = y + height - 2f;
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
            float opacity = .36f * (1f - distance) * Math.Clamp((1f - distance) * 2.5f, 0f, 1f);
            Color ground = canvas.GetPixel(px, py);
            canvas.SetPixel(px, py, ground.Lerp(new Color("#403c39"), opacity));
        }
    }
}
