using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

/// <summary>
/// Deterministic, terrain-aware first stage of town generation. Geometry is expressed in
/// continuous town-grid units (not pixels); consumers can multiply by their build-cell size.
/// This stage intentionally returns a plan rather than placing/rendering buildings.
/// </summary>
public static class ProceduralTownRoads
{
    public static TownPlan Generate(int seed, int width, int height, IReadOnlyList<float>? terrainCost = null)
    {
        width = Math.Max(24, width);
        height = Math.Max(24, height);
        var rng = new Random(seed);
        var costs = BuildCostField(seed, width, height, terrainCost);
        Vector2 center = SelectCenter(width, height, costs);
        var routes = new List<Route>();

        // The primary street is a deliberately irregular closed ring around the civic core.
        // Unlike a planning boundary, this is a real street and every segment is walkable.
        int centerCell = CellIndex((int)MathF.Round(center.X), (int)MathF.Round(center.Y), width, height);
        var ring = TryCreateStreetLoop(center, width, height, costs, rng, 12, 0.40f, 0.10f);
        if (ring.Count == 0)
            ring = TryCreateStreetLoop(center, width, height, costs, rng, 8, 0.27f, 0.08f);
        foreach (var segment in ring) routes.Add(segment);

        // Four offset civic streets reach the outer loop while keeping the center open.
        // Large sectors leave room for building clusters instead of thin triangular lots.
        var outerAnchors = ring.SelectMany(r => r.Points.Take(1)).Select(p => CellIndex((int)p.X, (int)p.Y, width, height)).Distinct().ToArray();
        int spokeCount = Math.Min(4, outerAnchors.Length);
        var spokes = new List<Route>();
        int phaseOffset = rng.Next(Math.Max(1, outerAnchors.Length));
        for (int i = 0; i < spokeCount; i++)
        {
            int index = (phaseOffset + i * outerAnchors.Length / spokeCount) % outerAnchors.Length;
            var route = CreateRoute(FindBentPath(centerCell, outerAnchors[index], width, height, costs, rng), TownRoadClass.Arterial, width);
            if (route != null) { routes.Add(route); spokes.Add(route); }
        }

        // A pair of bent cross-streets joins neighboring spokes at mid-block. This gives
        // the street plan a few secondary links without slicing every sector into triangles.
        for (int i = 0; i + 1 < spokes.Count && i < 3; i += 2)
        {
            Vector2 a = PointAtFraction(spokes[i].Points, 0.58f), b = PointAtFraction(spokes[i + 1].Points, 0.58f);
            // A cross-street must end on an existing street vertex. Rounding an
            // interpolated point can place its endpoint beside the spoke and make
            // a visually plausible, but disconnected, junction.
            int aCell = NearestRouteVertex(spokes[i], a, width, height);
            int bCell = NearestRouteVertex(spokes[i + 1], b, width, height);
            if (Manhattan(aCell, bCell, width) >= 5)
                AddRoute(routes, FindBentPath(aCell, bCell, width, height, costs, rng), i == 0 ? TownRoadClass.Lane : TownRoadClass.Secondary, width);
        }

        // Edge handoffs keep a TownExit record but streets terminate near the district edge,
        // not as long runways that bisect the entire map.
        var exits = new List<TownExit>();
        for (int side = 0; side < 4; side++)
        {
            if (outerAnchors.Length == 0) continue;
            int anchor = outerAnchors.OrderBy(cell => SideDistance(side, cell, width, height)).First();
            int gate = FindGateTerminus(side, anchor, width, height, costs);
            if (gate < 0) continue;
            var gatePath = FindBentPath(anchor, gate, width, height, costs, rng);
            if (gatePath.Count < 2) continue;
            AddRoute(routes, gatePath, TownRoadClass.Secondary, width);
            exits.Add(new TownExit(SideName(side), new Vector2(gate % width, gate / width)));
        }

        SmoothRoutes(routes, costs, width, height);

        var graph = BuildPlanarGraph(routes, width, height);
        var blocks = ExtractFaces(graph, width, height);
        var roads = BuildRoads(graph);
        return new TownPlan(seed, center, width, height, costs, graph.Nodes, roads, blocks, exits);
    }

    /// <summary>
    /// Alternative town topology with paired courtyard groups linked by a through-street
    /// and an off-center cross street. Uses the ring network when terrain closes an approach.
    /// </summary>
    public static TownPlan GenerateCourtyardVariant(int seed, int width, int height, IReadOnlyList<float>? terrainCost = null)
    {
        width=Math.Max(24,width); height=Math.Max(24,height);
        var rng=new Random(seed); var costs=BuildCostField(seed,width,height,terrainCost);
        Vector2 center=SelectCenter(width,height,costs);
        var routes=new List<Route>(); var exits=new List<TownExit>();
        float margin = Math.Min(14f, (width - 1) / 2f);
        float offset = (float)(rng.NextDouble() - .5) * height * .12f;
        Vector2 leftCenter = new(Math.Clamp(center.X - width * .19f, margin, width - 1 - margin), center.Y - offset);
        Vector2 rightCenter = new(Math.Clamp(center.X + width * .19f, margin, width - 1 - margin), center.Y + offset);
        var leftLoop = TryCreateStreetLoop(leftCenter, width, height, costs, rng, 10, .23f, .14f);
        var rightLoop = TryCreateStreetLoop(rightCenter, width, height, costs, rng, 10, .22f, .14f);
        if(leftLoop.Count==0||rightLoop.Count==0) return Generate(seed,width,height,terrainCost);
        routes.AddRange(leftLoop); routes.AddRange(rightLoop);

        int throughY=FindNearestBuildable((int)MathF.Round(center.X),(int)MathF.Round(center.Y),width,height,costs,4);
        if(throughY<0)return Generate(seed,width,height,terrainCost);
        int y=throughY/width;
        int westX = Math.Max(2, Mathf.RoundToInt(leftLoop.Min(route => route.Points[0].X)) - 6);
        int eastX = Math.Min(width - 3, Mathf.RoundToInt(rightLoop.Max(route => route.Points[0].X)) + 6);
        // Attach the through-street to actual courtyard vertices. The previous
        // nearest-buildable endpoints could be several cells away from either loop.
        int west=FindNearestRouteCell(leftLoop,CellIndex(westX,y,width,height),width,height);
        int east=FindNearestRouteCell(rightLoop,CellIndex(eastX,y,width,height),width,height);
        if(west<0||east<0)return Generate(seed,width,height,terrainCost);
        var through=FindBentPath(west,east,width,height,costs,rng);
        if(through.Count<2)return Generate(seed,width,height,terrainCost);
        AddRoute(routes,through,TownRoadClass.Arterial,width);
        exits.Add(new TownExit("west",new Vector2(west%width,west/width)));
        exits.Add(new TownExit("east",new Vector2(east%width,east/width)));

        // This cross-street is deliberately offset into the eastern courtyard, so the two
        // precincts do not read as a centered four-way grid intersection.
        int crossX=Math.Clamp((int)MathF.Round(rightCenter.X+2f),3,width-4);
        int northY = Math.Max(2, Mathf.RoundToInt(rightLoop.Min(route => route.Points[0].Y)) - 6);
        int southY = Math.Min(height - 3, Mathf.RoundToInt(rightLoop.Max(route => route.Points[0].Y)) + 6);
        int north=FindNearestRouteCell(rightLoop,CellIndex(crossX,northY,width,height),width,height);
        int south=FindNearestRouteCell(rightLoop,CellIndex(crossX,southY,width,height),width,height);
        if(north>=0&&south>=0)
        {
            var cross=FindBentPath(north,south,width,height,costs,rng);
            if(cross.Count>=2)
            {
                AddRoute(routes,cross,TownRoadClass.Secondary,width);
                exits.Add(new TownExit("north",new Vector2(north%width,north/width)));
                exits.Add(new TownExit("south",new Vector2(south%width,south/width)));
            }
        }

        // A broad courtyard alley through each loop supplies walkable lanes and divides the
        // enclosed court into usable sub-blocks, avoiding narrow perimeter wedges.
        foreach(var loop in new[]{leftLoop,rightLoop})
        {
            var anchors=loop.SelectMany(r=>r.Points.Take(1)).ToArray();
            if(anchors.Length<4)continue;
            Vector2 top=anchors.OrderBy(p=>p.Y).First(),bottom=anchors.OrderByDescending(p=>p.Y).First();
            int a=CellIndex((int)MathF.Round(top.X),(int)MathF.Round(top.Y),width,height);
            int b=CellIndex((int)MathF.Round(bottom.X),(int)MathF.Round(bottom.Y),width,height);
            AddRoute(routes,FindBentPath(a,b,width,height,costs,rng),TownRoadClass.Lane,width);
        }
        // A gate on a loop is a junction. Carry its approach out of the
        // precinct instead of marking a through-traffic corner as an exit.
        foreach (var (side, anchor) in new[] { (0, west), (1, east), (2, north), (3, south) })
        {
            if (anchor < 0 || side >= exits.Count) continue;
            int gate = FindGateTerminus(side, anchor, width, height, costs);
            if (gate < 0 || SideDistance(side, gate, width, height) >= SideDistance(side, anchor, width, height)) continue;
            var path = FindBentPath(anchor, gate, width, height, costs, rng);
            if (path.Count < 2) continue;
            AddRoute(routes, path, TownRoadClass.Secondary, width);
            exits[side] = new TownExit(SideName(side), new Vector2(gate % width, gate / width));
        }
        SmoothRoutes(routes,costs,width,height);
        var graph=BuildPlanarGraph(routes,width,height);
        var blocks=ExtractFaces(graph,width,height);
        if(blocks.Count<5)return Generate(seed,width,height,terrainCost);
        return new TownPlan(seed,center,width,height,costs,graph.Nodes,BuildRoads(graph),blocks,exits) { PairedCourts = true };
    }

    private static float[] BuildCostField(int seed, int width, int height, IReadOnlyList<float>? supplied)
    {
        var result = new float[width * height];
        bool valid = supplied != null && supplied.Count == result.Length;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            float baseCost = valid ? supplied![i] : 0.8f + Noise(seed, x, y) * 1.4f;
            if (!float.IsFinite(baseCost) || baseCost < 0) baseCost = 10000f;
            // Town center favors broad, buildable terrain without forcing a perfect center.
            float dx = (x - width * 0.5f) / width, dy = (y - height * 0.5f) / height;
            float centerPenalty = (dx * dx + dy * dy) * 2.2f;
            result[i] = baseCost >= 20f ? baseCost : Math.Min(19.999f, baseCost + centerPenalty);
        }
        return result;
    }

    private static Vector2 SelectCenter(int width, int height, float[] costs)
    {
        int best = -1; float bestCost = float.PositiveInfinity;
        int stride = width + 1;
        var hardPrefix = new int[(width + 1) * (height + 1)];
        var costPrefix = new double[hardPrefix.Length];
        var hardDistance = Enumerable.Repeat(int.MaxValue, costs.Length).ToArray();
        var queue = new Queue<int>();
        for (int i = 0; i < costs.Length; i++) if (costs[i] >= 20f) { hardDistance[i] = 0; queue.Enqueue(i); }
        ReadOnlySpan<(int x, int y)> directions = new (int, int)[] { (1,0),(-1,0),(0,1),(0,-1) };
        while (queue.Count > 0)
        {
            int at = queue.Dequeue(), x = at % width, y = at / width;
            foreach (var direction in directions)
            {
                int nx = x + direction.x, ny = y + direction.y;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                int next = CellIndex(nx, ny, width, height);
                if (hardDistance[next] <= hardDistance[at] + 1) continue;
                hardDistance[next] = hardDistance[at] + 1; queue.Enqueue(next);
            }
        }
        for (int y = 1; y <= height; y++)
        for (int x = 1; x <= width; x++)
        {
            int source = CellIndex(x - 1, y - 1, width, height), at = y * stride + x;
            hardPrefix[at] = (costs[source] >= 20f ? 1 : 0) + hardPrefix[at - 1] + hardPrefix[at - stride] - hardPrefix[at - stride - 1];
            costPrefix[at] = costs[source] + costPrefix[at - 1] + costPrefix[at - stride] - costPrefix[at - stride - 1];
        }
        int minX = width / 5, maxX = width * 4 / 5, minY = height / 5, maxY = height * 4 / 5;
        int clearance = Math.Min(24, Math.Min(width, height) / 3);
        for (int y = minY; y < maxY; y++)
        for (int x = minX; x < maxX; x++)
        {
            int i = CellIndex(x, y, width, height);
            if (costs[i] >= 20f) continue;
            int x0 = Math.Max(0, x - clearance), x1 = Math.Min(width, x + clearance + 1);
            int y0 = Math.Max(0, y - clearance), y1 = Math.Min(height, y + clearance + 1);
            int hardCount = hardPrefix[y1 * stride + x1] - hardPrefix[y0 * stride + x1] - hardPrefix[y1 * stride + x0] + hardPrefix[y0 * stride + x0];
            double localCosts = costPrefix[y1 * stride + x1] - costPrefix[y0 * stride + x1] - costPrefix[y1 * stride + x0] + costPrefix[y0 * stride + x0];
            int clearanceDistance = Math.Min(clearance, hardDistance[i]);
            float hardBufferPenalty = (clearance - clearanceDistance) * 0.2f;
            // Compare means, not sums. A clipped survey window at the map
            // edge used to win simply because it contained fewer cells.
            float mean = (float)localCosts / ((x1 - x0) * (y1 - y0));
            float dx = (x + .5f) / width - .5f, dy = (y + .5f) / height - .5f;
            float neighborhood = costs[i] + hardCount * 2.5f + mean + hardBufferPenalty
                + 24f * (dx * dx + dy * dy);
            if (neighborhood < bestCost) { bestCost = neighborhood; best = i; }
        }
        if (best < 0)
        {
            int fallback = CellIndex(width / 2, height / 2, width, height);
            return new Vector2(fallback % width, fallback / width);
        }
        return new Vector2(best % width, best / width);
    }

    private static List<Route> TryCreateStreetLoop(Vector2 center, int width, int height, float[] costs, Random rng,
        int vertexCount, float radiusScale, float jitterScale)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            var anchors = new List<int>();
            float phase = (float)(rng.NextDouble() * Math.PI * 2.0);
            // When cliffs/water split the terrain, contract the loop toward its chosen
            // buildable center until it fits inside that connected component.
            float contraction = MathF.Pow(0.88f, Math.Max(0, attempt - 5));
            float rx = Math.Max(2.5f, (vertexCount == 12 ? (width + height) * .5f : Math.Min(width, height)) * radiusScale * contraction);
            float ry = Math.Max(2.5f, Math.Min(width, height) * radiusScale * contraction);
            bool valid = true;
            for (int i = 0; i < vertexCount; i++)
            {
                float angle = phase + MathF.Tau * i / vertexCount;
                float radial = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitterScale * contraction;
                int x = Math.Clamp((int)MathF.Round(center.X + MathF.Cos(angle) * rx * radial), 2, width - 3);
                int y = Math.Clamp((int)MathF.Round(center.Y + MathF.Sin(angle) * ry * radial), 2, height - 3);
                int cell = FindNearestBuildable(x, y, width, height, costs, 5);
                if (cell < 0 || anchors.Contains(cell)) { valid = false; break; }
                anchors.Add(cell);
            }
            if (!valid || anchors.Count < 5) continue;
            var paths = new List<List<int>>();
            for (int i = 0; i < anchors.Count; i++)
            {
                var path = FindPath(anchors[i], anchors[(i + 1) % anchors.Count], width, height, costs, rng);
                if (path.Count < 2) { valid = false; break; }
                paths.Add(path);
            }
            if (!valid) continue;
            return paths.Select(path => ToRoute(path, TownRoadClass.Secondary, width)).Where(route => route != null).Cast<Route>().ToList();
        }
        return new List<Route>();
    }

    private static Route? ToRoute(List<int> path, TownRoadClass roadClass, int width)
    {
        if (path.Count < 2) return null;
        var points = new List<Vector2>();
        foreach (int cell in path) points.Add(new Vector2(cell % width, cell / width));
        var simplified = new List<Vector2>();
        foreach (var p in points)
        {
            if (simplified.Count >= 2)
            {
                Vector2 a = simplified[^2], b = simplified[^1];
                if (Mathf.Abs((b - a).Cross(p - b)) < 0.01f && (b - a).Dot(p - b) >= 0f)
                { simplified[^1] = p; continue; }
            }
            simplified.Add(p);
        }
        return simplified.Count >= 2 ? new Route(roadClass, simplified) : null;
    }

    private static int FindNearestBuildable(int x, int y, int width, int height, float[] costs, int radius)
    {
        int best = -1, bestDistance = int.MaxValue;
        for (int r = 0; r <= radius; r++)
        for (int oy = -r; oy <= r; oy++)
        for (int ox = -r; ox <= r; ox++)
        {
            if (Math.Abs(ox) + Math.Abs(oy) != r) continue;
            int nx = x + ox, ny = y + oy;
            if (nx < 1 || ny < 1 || nx >= width - 1 || ny >= height - 1) continue;
            int index = CellIndex(nx, ny, width, height);
            if (costs[index] >= 20f) continue;
            if (r < bestDistance) { best = index; bestDistance = r; }
        }
        return best;
    }

    private static int FindBuildableGateway(int side, Vector2 center, int width, int height, float[] costs)
    {
        int best = -1, bestDistance = int.MaxValue;
        int count = side < 2 ? height : width;
        for (int n = 2; n < count - 2; n++)
        {
            int x = side switch { 0 => 1, 1 => width - 2, _ => n };
            int y = side switch { 2 => 1, 3 => height - 2, _ => n };
            int cell = CellIndex(x, y, width, height);
            if (costs[cell] >= 20f) continue;
            int distance = side < 2 ? Math.Abs(y - (int)center.Y) : Math.Abs(x - (int)center.X);
            if (distance < bestDistance) { best = cell; bestDistance = distance; }
        }
        return best;
    }

    private static void AddRoute(List<Route> routes, List<int> path, TownRoadClass roadClass, int width)
    {
        var route = CreateRoute(path, roadClass, width);
        if (route != null) routes.Add(route);
    }

    private static Route? CreateRoute(List<int> path, TownRoadClass roadClass, int width) => ToRoute(path, roadClass, width);

    private static List<int> FindBentPath(int start, int goal, int width, int height, float[] costs, Random rng)
    {
        if (start < 0 || goal < 0 || start >= costs.Length || goal >= costs.Length) return new List<int>();
        int sx=start%width, sy=start/width, gx=goal%width, gy=goal/width;
        Vector2 delta = new(gx-sx, gy-sy);
        float length = delta.Length();
        if (length < 6f) return FindPath(start, goal, width, height, costs, rng);
        Vector2 normal = new Vector2(-delta.Y, delta.X).Normalized();
        float bendDistance = Math.Min(5f, Math.Max(2f, length * 0.16f));
        float sign = rng.Next(2) == 0 ? -1f : 1f;
        Vector2 waypoint = new Vector2(sx,sy).Lerp(new Vector2(gx,gy), 0.5f) + normal * bendDistance * sign;
        int bend = FindNearestBuildable((int)MathF.Round(waypoint.X), (int)MathF.Round(waypoint.Y), width, height, costs, 4);
        if (bend < 0 || bend == start || bend == goal) return FindPath(start, goal, width, height, costs, rng);
        var first = FindPath(start, bend, width, height, costs, rng);
        var second = FindPath(bend, goal, width, height, costs, rng);
        if (first.Count < 2 || second.Count < 2) return FindPath(start, goal, width, height, costs, rng);
        first.AddRange(second.Skip(1));
        return first;
    }

    private static Vector2 PointAtFraction(IReadOnlyList<Vector2> points, float fraction)
    {
        if (points.Count == 0) return Vector2.Zero;
        float total = 0f;
        for (int i = 1; i < points.Count; i++) total += points[i - 1].DistanceTo(points[i]);
        float remaining = total * Math.Clamp(fraction, 0f, 1f);
        for (int i = 1; i < points.Count; i++)
        {
            float segment = points[i - 1].DistanceTo(points[i]);
            if (remaining <= segment) return points[i - 1].Lerp(points[i], segment <= 0.001f ? 0f : remaining / segment);
            remaining -= segment;
        }
        return points[^1];
    }

    private static void SmoothRoutes(List<Route> routes, float[] costs, int width, int height)
    {
        var shared = new Dictionary<PointKey, int>();
        foreach (var route in routes)
        foreach (var point in route.Points)
        {
            var key = new PointKey(point);
            shared.TryGetValue(key, out int count); shared[key] = count + 1;
        }
        for (int r = 0; r < routes.Count; r++)
        {
            var source = routes[r].Points;
            if (source.Count < 3) continue;
            var smoothed = new List<Vector2> { source[0] };
            for (int i = 1; i < source.Count - 1; i++)
            {
                Vector2 a=source[i-1], b=source[i], c=source[i+1];
                if (shared.GetValueOrDefault(new PointKey(b)) > 1) { smoothed.Add(b); continue; }
                Vector2 incoming=(b-a), outgoing=(c-b);
                float inLength=incoming.Length(), outLength=outgoing.Length();
                if (inLength < 2f || outLength < 2f || Mathf.Abs(incoming.Normalized().Cross(outgoing.Normalized())) < 0.08f)
                { smoothed.Add(b); continue; }
                float radius=Math.Min(1.6f, Math.Min(inLength,outLength)*0.32f);
                Vector2 before=b-incoming.Normalized()*radius, after=b+outgoing.Normalized()*radius;
                var curve=new List<Vector2> { before };
                for (int sample=1;sample<=3;sample++)
                {
                    float t=sample/4f, inv=1f-t;
                    curve.Add(before*(inv*inv)+b*(2f*inv*t)+after*(t*t));
                }
                curve.Add(after);
                if (curve.Any(p => !IsBuildableSample(p,costs,width,height))) smoothed.Add(b);
                else smoothed.AddRange(curve);
            }
            smoothed.Add(source[^1]);
            routes[r] = new Route(routes[r].Class, smoothed);
        }
    }

    private static bool IsBuildableSample(Vector2 point,float[] costs,int width,int height)
    {
        int x=(int)MathF.Round(point.X),y=(int)MathF.Round(point.Y);
        if(x<0||y<0||x>=width||y>=height)return false;
        return costs[CellIndex(x,y,width,height)]<20f;
    }

    private static int SideDistance(int side,int cell,int width,int height)
    {
        int x=cell%width,y=cell/width;
        return side switch { 0=>x, 1=>width-1-x, 2=>y, _=>height-1-y };
    }

    private static int FindGateTerminus(int side,int anchor,int width,int height,float[] costs)
    {
        int x=anchor%width,y=anchor/width;
        (x,y)=side switch {
            0=>(Math.Max(2,x-8),y), 1=>(Math.Min(width-3,x+8),y),
            2=>(x,Math.Max(2,y-8)), _=>(x,Math.Min(height-3,y+8))
        };
        return FindNearestBuildable(x,y,width,height,costs,3);
    }

    private static string SideName(int side)=>side switch {0=>"west",1=>"east",2=>"north",_=>"south"};

    private static List<int> FindPath(int start, int goal, int width, int height, float[] costs, Random rng)
    {
        if (start < 0 || goal < 0 || start >= costs.Length || goal >= costs.Length || costs[start] >= 20f || costs[goal] >= 20f)
            return new List<int>();
        if (start == goal) return new List<int> { start };
        int total = width * height;
        var g = Enumerable.Repeat(float.PositiveInfinity, total).ToArray();
        var came = Enumerable.Repeat(-1, total).ToArray();
        var closed = new bool[total];
        var open = new PriorityQueue<int, float>();
        g[start] = 0;
        open.Enqueue(start, Heuristic(start, goal, width));
        ReadOnlySpan<(int x, int y, float cost)> dirs = new (int, int, float)[]
        { (-1,0,1), (1,0,1), (0,-1,1), (0,1,1), (-1,-1,1.4142f), (1,-1,1.4142f), (-1,1,1.4142f), (1,1,1.4142f) };
        while (open.TryDequeue(out int current, out _))
        {
            if (closed[current]) continue;
            if (current == goal) break;
            closed[current] = true;
            int cx = current % width, cy = current / width;
            for (int d = 0; d < dirs.Length; d++)
            {
                var dir = dirs[d]; int nx = cx + dir.x, ny = cy + dir.y;
                if (nx < 1 || ny < 1 || nx >= width - 1 || ny >= height - 1) continue;
                int next = CellIndex(nx, ny, width, height);
                if (closed[next]) continue;
                if (costs[next] >= 20f) continue;
                // Do not diagonally clip a hard-terrain corner.
                if (dir.x != 0 && dir.y != 0 &&
                    (costs[CellIndex(cx + dir.x, cy, width, height)] >= 20f || costs[CellIndex(cx, cy + dir.y, width, height)] >= 20f)) continue;
                float terrain = costs[next];
                float diagonalPenalty = dir.x != 0 && dir.y != 0 ? 0.06f : 0;
                float candidate = g[current] + dir.cost * (1f + terrain * 0.32f) + diagonalPenalty;
                if (candidate >= g[next]) continue;
                came[next] = current; g[next] = candidate;
                // tiny stable tie-break keeps equal-cost routes visually varied per seed
                open.Enqueue(next, candidate + Heuristic(next, goal, width) + rng.NextSingle() * 0.0005f);
            }
        }
        if (came[goal] < 0) return new List<int>();
        var path = new List<int>();
        for (int at = goal; at != -1; at = came[at]) { path.Add(at); if (at == start) break; }
        path.Reverse(); return path;
    }

    private static int FindNearestRouteCell(List<Route> routes, int target, int width, int height)
    {
        if (routes.Count == 0) return target;
        int tx = target % width, ty = target / width, best = target, bestD = int.MaxValue;
        foreach (var route in routes)
        foreach (var p in route.Points)
        {
            int x = (int)p.X, y = (int)p.Y, d = Math.Abs(x - tx) + Math.Abs(y - ty);
            if (d < bestD) { bestD = d; best = CellIndex(x, y, width, height); }
        }
        return best;
    }

    private static int NearestRouteVertex(Route route, Vector2 target, int width, int height)
    {
        if (route.Points.Count == 0) return -1;
        Vector2 nearest = route.Points.OrderBy(point => point.DistanceSquaredTo(target)).First();
        return CellIndex(Mathf.RoundToInt(nearest.X), Mathf.RoundToInt(nearest.Y), width, height);
    }

    private static PlanarGraph BuildPlanarGraph(List<Route> routes, int width, int height)
    {
        var segments = new List<Segment>();
        foreach (var route in routes)
            for (int i = 1; i < route.Points.Count; i++)
                if (route.Points[i - 1].DistanceSquaredTo(route.Points[i]) > 0.01f)
                    segments.Add(new Segment(route.Points[i - 1], route.Points[i], route.Class));
        var cuts = segments.Select(_ => new List<(float t, Vector2 p)>()).ToArray();
        for (int i = 0; i < segments.Count; i++) { cuts[i].Add((0, segments[i].A)); cuts[i].Add((1, segments[i].B)); }
        for (int i = 0; i < segments.Count; i++)
        for (int j = i + 1; j < segments.Count; j++)
            AddIntersections(segments[i], segments[j], cuts[i], cuts[j]);

        var nodeMap = new Dictionary<PointKey, int>();
        var nodes = new List<Vector2>();
        int GetNode(Vector2 p)
        {
            var key = new PointKey(p);
            if (nodeMap.TryGetValue(key, out int n)) return n;
            n = nodes.Count; nodes.Add(key.ToVector()); nodeMap.Add(key, n); return n;
        }
        var edgeClasses = new Dictionary<EdgeKey, TownRoadClass>();
        for (int i = 0; i < segments.Count; i++)
        {
            var ordered = cuts[i].OrderBy(c => c.t).ToList();
            for (int k = 1; k < ordered.Count; k++)
            {
                int a = GetNode(ordered[k - 1].p), b = GetNode(ordered[k].p);
                if (a == b) continue;
                var key = new EdgeKey(a, b);
                if (!edgeClasses.TryGetValue(key, out var old) || Rank(segments[i].Class) < Rank(old)) edgeClasses[key] = segments[i].Class;
            }
        }
        return new PlanarGraph(nodes, edgeClasses.Select(e => new GraphEdge(e.Key.A, e.Key.B, e.Value)).ToList());
    }

    private static void AddIntersections(Segment a, Segment b, List<(float t, Vector2 p)> ac, List<(float t, Vector2 p)> bc)
    {
        Vector2 r = a.B - a.A, s = b.B - b.A;
        float cross = r.Cross(s), qpxr = (b.A - a.A).Cross(r);
        if (Mathf.Abs(cross) < 0.0001f)
        {
            if (Mathf.Abs(qpxr) > 0.0001f) return;
            AddIfOn(a.A, b, bc); AddIfOn(a.B, b, bc); AddIfOn(b.A, a, ac); AddIfOn(b.B, a, ac); return;
        }
        Vector2 q = b.A - a.A;
        float t = q.Cross(s) / cross, u = q.Cross(r) / cross;
        if (t < -0.0001f || t > 1.0001f || u < -0.0001f || u > 1.0001f) return;
        Vector2 p = a.A + r * t;
        ac.Add((Math.Clamp(t, 0f, 1f), p)); bc.Add((Math.Clamp(u, 0f, 1f), p));
    }

    private static void AddIfOn(Vector2 p, Segment s, List<(float t, Vector2 p)> cuts)
    {
        Vector2 d = s.B - s.A;
        float len = d.LengthSquared(); if (len < 0.0001f) return;
        float t = (p - s.A).Dot(d) / len;
        if (t < -0.0001f || t > 1.0001f || MathF.Abs((p - s.A).Cross(d)) > 0.001f) return;
        cuts.Add((Math.Clamp(t, 0f, 1f), p));
    }

    private static List<TownBlock> ExtractFaces(PlanarGraph graph, int width, int height)
    {
        var nonBridgeEdges = RemoveBridgeEdges(graph);
        var adjacent = new List<int>[graph.Nodes.Count];
        for (int i = 0; i < adjacent.Length; i++) adjacent[i] = new List<int>();
        foreach (int edgeIndex in nonBridgeEdges)
        {
            var e = graph.Edges[edgeIndex];
            adjacent[e.A].Add(e.B); adjacent[e.B].Add(e.A);
        }
        for (int i = 0; i < adjacent.Length; i++)
        {
            int at = i;
            adjacent[i].Sort((a,b) => MathF.Atan2(graph.Nodes[a].Y-graph.Nodes[at].Y, graph.Nodes[a].X-graph.Nodes[at].X)
                .CompareTo(MathF.Atan2(graph.Nodes[b].Y-graph.Nodes[at].Y, graph.Nodes[b].X-graph.Nodes[at].X)));
        }
        var visited = new HashSet<DirectedEdge>(); var faces = new List<TownBlock>();
        for (int a = 0; a < graph.Nodes.Count; a++)
        foreach (int b in adjacent[a])
        {
            var start = new DirectedEdge(a,b); if (visited.Contains(start)) continue;
            var face = new List<Vector2>(); int u=a,v=b; int guard=0; bool closed = false;
            var local = new HashSet<DirectedEdge>();
            while (guard++ < nonBridgeEdges.Count * 2 + 4)
            {
                var edge = new DirectedEdge(u,v);
                if (local.Count > 0 && edge.Equals(start)) { closed = true; break; }
                if (!local.Add(edge) || visited.Contains(edge)) break;
                face.Add(graph.Nodes[u]);
                var around = adjacent[v]; int reverse = around.IndexOf(u);
                if (reverse < 0 || around.Count < 2) break;
                int next = around[(reverse - 1 + around.Count) % around.Count];
                u = v; v = next;
            }
            foreach (var edge in local) visited.Add(edge);
            float area = SignedArea(face);
            // Keep only closed, simple CCW bounded faces. Bridge-only spurs were removed above.
            if (closed && face.Count >= 3 && IsSimplePolygon(face) && area > 5f && area < width * height * 0.82f)
                faces.Add(new TownBlock(faces.Count, face, area));
        }
        return faces;
    }

    private static List<TownRoad> BuildRoads(PlanarGraph graph)
    {
        var result = new List<TownRoad>();
        foreach (var edge in graph.Edges)
        {
            result.Add(new TownRoad(edge.Class, edge.A, edge.B, new[] { graph.Nodes[edge.A], graph.Nodes[edge.B] }));
        }
        return result;
    }

    private static List<int> RemoveBridgeEdges(PlanarGraph graph)
    {
        var adjacency = new List<(int node, int edge)>[graph.Nodes.Count];
        for (int i = 0; i < adjacency.Length; i++) adjacency[i] = new List<(int, int)>();
        for (int i = 0; i < graph.Edges.Count; i++)
        {
            var e = graph.Edges[i]; adjacency[e.A].Add((e.B, i)); adjacency[e.B].Add((e.A, i));
        }
        int clock = 0;
        var entered = new int[graph.Nodes.Count]; var low = new int[graph.Nodes.Count]; var bridges = new HashSet<int>();
        void Visit(int node, int parentEdge)
        {
            entered[node] = low[node] = ++clock;
            foreach (var (next, edge) in adjacency[node])
            {
                if (edge == parentEdge) continue;
                if (entered[next] != 0) low[node] = Math.Min(low[node], entered[next]);
                else
                {
                    Visit(next, edge); low[node] = Math.Min(low[node], low[next]);
                    if (low[next] > entered[node]) bridges.Add(edge);
                }
            }
        }
        for (int i = 0; i < graph.Nodes.Count; i++) if (entered[i] == 0) Visit(i, -1);
        return Enumerable.Range(0, graph.Edges.Count).Where(i => !bridges.Contains(i)).ToList();
    }

    private static bool IsSimplePolygon(IReadOnlyList<Vector2> polygon)
    {
        if (polygon.Distinct().Count() != polygon.Count) return false;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            for (int j = i + 1; j < polygon.Count; j++)
            {
                if (j == i || j == (i + 1) % polygon.Count || (j + 1) % polygon.Count == i) continue;
                Vector2 c = polygon[j], d = polygon[(j + 1) % polygon.Count];
                if (SegmentsProperlyIntersect(a, b, c, d)) return false;
            }
        }
        return true;
    }

    private static bool SegmentsProperlyIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float ab1 = (b-a).Cross(c-a), ab2 = (b-a).Cross(d-a);
        float cd1 = (d-c).Cross(a-c), cd2 = (d-c).Cross(b-c);
        return ab1 * ab2 < -0.0001f && cd1 * cd2 < -0.0001f;
    }

    private static int Rank(TownRoadClass c) => c switch { TownRoadClass.Arterial => 0, TownRoadClass.Secondary => 1, TownRoadClass.Lane => 2, _ => 3 };
    private static int CellIndex(int x,int y,int width,int height) => Math.Clamp(y,0,height-1)*width + Math.Clamp(x,0,width-1);
    private static int Manhattan(int a,int b,int width) => Math.Abs(a%width-b%width)+Math.Abs(a/width-b/width);
    private static float Heuristic(int a,int b,int width) { int dx=Math.Abs(a%width-b%width),dy=Math.Abs(a/width-b/width); return Math.Max(dx,dy)+0.4142f*Math.Min(dx,dy); }
    private static float Noise(int seed,int x,int y) { unchecked { uint n=(uint)(seed*747796405+x*2891336453+y*1181783497); n=(n^(n>>16))*2246822519; n=(n^(n>>13))*3266489917; n^=n>>16; return (n&0x00ffffff)/16777215f; } }
    private static float SignedArea(IReadOnlyList<Vector2> points) { float a=0; for(int i=0;i<points.Count;i++){var p=points[i];var q=points[(i+1)%points.Count];a+=p.X*q.Y-q.X*p.Y;}return a*0.5f; }

    private sealed record Route(TownRoadClass Class, List<Vector2> Points);
    private readonly record struct Segment(Vector2 A, Vector2 B, TownRoadClass Class);
    private readonly record struct GraphEdge(int A, int B, TownRoadClass Class);
    private sealed record PlanarGraph(List<Vector2> Nodes, List<GraphEdge> Edges);
    private readonly record struct DirectedEdge(int A, int B);
    private readonly record struct EdgeKey { public int A {get;} public int B {get;} public EdgeKey(int a,int b){A=Math.Min(a,b);B=Math.Max(a,b);} }
    private readonly record struct PointKey
    {
        private readonly int X; private readonly int Y;
        public PointKey(Vector2 p) { X=(int)MathF.Round(p.X*1000f); Y=(int)MathF.Round(p.Y*1000f); }
        public Vector2 ToVector() => new(X/1000f,Y/1000f);
    }
}

/// <summary>Boundary is reserved for future non-walkable clipping frames; it is never emitted as a street.</summary>
public enum TownRoadClass { Arterial, Secondary, Lane, Boundary }

/// <summary>Short in-map road terminus with its intended continuation direction; no assumption that the edge is dry.</summary>
public sealed record TownExit(string Side, Vector2 ApproachPoint);

public sealed class TownPlan
{
    public int Seed { get; }
    public Vector2 Center { get; }
    public int Width { get; }
    public int Height { get; }
    /// <summary>Row-major terrain suitability/cost field used during road routing.</summary>
    public IReadOnlyList<float> TerrainCost { get; }
    public IReadOnlyList<Vector2> Nodes { get; }
    public IReadOnlyList<TownRoad> Roads { get; }
    public IReadOnlyList<TownBlock> Blocks { get; }
    public IReadOnlyList<TownExit> Exits { get; }
    public bool PairedCourts { get; init; }
    internal TownPlan(int seed, Vector2 center, int width, int height, IReadOnlyList<float> terrainCost, IReadOnlyList<Vector2> nodes, IReadOnlyList<TownRoad> roads, IReadOnlyList<TownBlock> blocks, IReadOnlyList<TownExit> exits)
    { Seed=seed; Center=center; Width=width; Height=height; TerrainCost=terrainCost; Nodes=nodes; Roads=roads; Blocks=blocks; Exits=exits; }
}

public sealed class TownRoad
{
    public TownRoadClass Class { get; }
    public int StartNode { get; }
    public int EndNode { get; }
    public IReadOnlyList<Vector2> Points { get; }
    public float Width => Class switch { TownRoadClass.Arterial => 2.2f, TownRoadClass.Secondary => 1.45f, TownRoadClass.Lane => 0.8f, _ => 0f };
    internal TownRoad(TownRoadClass roadClass,int start,int end,IReadOnlyList<Vector2> points)
    { Class=roadClass; StartNode=start; EndNode=end; Points=points; }
}

public sealed class TownBlock
{
    public int Id { get; }
    public IReadOnlyList<Vector2> Polygon { get; }
    public float Area { get; }
    internal TownBlock(int id,IReadOnlyList<Vector2> polygon,float area) { Id=id; Polygon=polygon; Area=area; }
}
