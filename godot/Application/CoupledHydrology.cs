using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

/// <summary>Deterministic sector scale runoff, depression storage, and channel carving.</summary>
internal sealed class CoupledHydrology
{
    private const float SeaLevel = .5f;
    private const float LakeThreshold = .007f;
    private const float LakeRunoffThreshold = 6f;
    private const float RiverThreshold = 12f;
    private static readonly (int X, int Y)[] Neighbors =
        [(0, -1), (1, 0), (0, 1), (-1, 0), (-1, -1), (1, -1), (1, 1), (-1, 1)];
    private static readonly (int X, int Y)[] CardinalNeighbors = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    internal readonly record struct DrainageReach(int[] Cells, float[] Discharges);

    public float[] Elevation { get; }
    public float[] LakeDepth { get; }
    public int[] Receiver { get; }
    public float[] Flow { get; }
    internal IReadOnlyList<DrainageReach> Reaches { get; }

    internal CoupledHydrology(int width, int height, float[] elevation, float[] rainfall,
        float[] drainage, bool[] protectedSectors)
    {
        if (width <= 0 || height <= 0 || (long)width * height > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(width));
        int count = width * height;
        if (elevation is null || rainfall is null || drainage is null || protectedSectors is null ||
            elevation.Length != count || rainfall.Length != count || drainage.Length != count || protectedSectors.Length != count)
            throw new ArgumentException("Hydrology input arrays must match width × height.");

        Elevation = (float[])elevation.Clone();
        LakeDepth = new float[count];
        Receiver = new int[count];
        Flow = new float[count];
        Array.Fill(Receiver, -1);
        var rain = (float[])rainfall.Clone();
        var localDrain = (float[])drainage.Clone();
        var protectedCopy = (bool[])protectedSectors.Clone();
        var ocean = new bool[count];
        var filled = new float[count];
        var popped = new bool[count];
        var queued = new bool[count];
        var rank = new int[count];
        Array.Fill(rank, -1);
        var queue = new PriorityQueue<int, (float Height, int Index)>();

        for (int i = 0; i < count; i++)
        {
            if (!float.IsFinite(Elevation[i])) Elevation[i] = SeaLevel;
            Elevation[i] = Math.Clamp(Elevation[i], 0f, 1f);
            rain[i] = float.IsFinite(rain[i]) ? Math.Max(0f, rain[i]) : 0f;
            localDrain[i] = float.IsFinite(localDrain[i]) ? Math.Clamp(localDrain[i], 0f, 1f) : 0f;
        }
        int Id(int x, int y) => y * width + x;
        // Only ocean connected to the map edge is sea. Enclosed below-sea pits are shallow
        // mainland depressions; lift them above sea level before routing or lake detection.
        var oceanPending = new Queue<int>();
        void SeedOcean(int i)
        {
            if (Elevation[i] > SeaLevel || ocean[i]) return;
            ocean[i] = true;
            oceanPending.Enqueue(i);
        }
        for (int x = 0; x < width; x++) { SeedOcean(Id(x, 0)); SeedOcean(Id(x, height - 1)); }
        for (int y = 0; y < height; y++) { SeedOcean(Id(0, y)); SeedOcean(Id(width - 1, y)); }
        for (int i = 0; i < count; i++)
            if (protectedCopy[i]) SeedOcean(i);
        while (oceanPending.Count > 0)
        {
            int at = oceanPending.Dequeue(), x = at % width, y = at / width;
            foreach (var (dx, dy) in CardinalNeighbors)
            {
                int nx = x + dx, ny = y + dy;
                if ((uint)nx >= (uint)width || (uint)ny >= (uint)height) continue;
                int n = Id(nx, ny);
                if (ocean[n] || Elevation[n] > SeaLevel) continue;
                ocean[n] = true;
                oceanPending.Enqueue(n);
            }
        }
        for (int i = 0; i < count; i++)
        {
            if (Elevation[i] <= SeaLevel && !ocean[i]) Elevation[i] = SeaLevel + .016f;
            if (ocean[i]) { rain[i] = 0f; localDrain[i] = 0f; }
            // Rainfall is the water source; drainage controls how much escapes infiltration.
            Flow[i] = ocean[i] ? 0f : rain[i] * (.25f + .75f * localDrain[i]);
        }

        // Priority flood with relaxations. Receivers are selected among earlier popped cells,
        // preferring the steepest filled descent; rank order guarantees an acyclic graph.
        for (int x = 0; x < width; x++) { Enqueue(Id(x, 0)); Enqueue(Id(x, height - 1)); }
        for (int y = 0; y < height; y++) { Enqueue(Id(0, y)); Enqueue(Id(width - 1, y)); }
        for (int i = 0; i < count; i++) if (ocean[i]) Enqueue(i);
        int nextRank = 0;
        while (queue.TryDequeue(out int at, out var priority))
        {
            if (popped[at] || priority.Height > filled[at]) continue;
            popped[at] = true;
            rank[at] = nextRank++;
            int x = at % width, y = at / width;
            int best = -1;
            float bestDrop = float.NegativeInfinity;
            foreach (var (dx, dy) in Neighbors)
            {
                int nx = x + dx, ny = y + dy;
                if ((uint)nx >= (uint)width || (uint)ny >= (uint)height) continue;
                int n = Id(nx, ny);
                if (popped[n])
                {
                    float distance = dx != 0 && dy != 0 ? 1.41421356f : 1f;
                    float drop = (filled[at] - filled[n]) / distance;
                    if (drop > bestDrop || (drop == bestDrop && n < best)) { bestDrop = drop; best = n; }
                    continue;
                }
                float candidate = Math.Max(Elevation[n], filled[at]);
                if (queued[n] && candidate >= filled[n]) continue;
                filled[n] = candidate;
                queued[n] = true;
                queue.Enqueue(n, (candidate, n));
            }
            if (!ocean[at]) Receiver[at] = best;
        }
        // Route boundary land cells inward when possible; edge cells with no earlier neighbor
        // remain legitimate sinks/outlets. Ocean itself always drains outside the modeled domain.
        for (int i = 0; i < count; i++) if (ocean[i]) Receiver[i] = -1;

        var byRank = new int[count];
        for (int i = 0; i < count; i++) byRank[rank[i]] = i;
        for (int r = count - 1; r >= 0; r--)
        {
            int i = byRank[r], receiver = Receiver[i];
            if (receiver >= 0) Flow[receiver] += Flow[i];
        }

        // Keep only inland, rain-fed depressions with meaningful catchments and a buffer from sea.
        var seaDistance = new int[count];
        Array.Fill(seaDistance, int.MaxValue);
        var distanceQueue = new Queue<int>();
        for (int i = 0; i < count; i++) if (ocean[i]) { seaDistance[i] = 0; distanceQueue.Enqueue(i); }
        while (distanceQueue.Count > 0)
        {
            int at = distanceQueue.Dequeue(), x = at % width, y = at / width;
            foreach (var (dx, dy) in CardinalNeighbors)
            {
                int nx = x + dx, ny = y + dy;
                if ((uint)nx >= (uint)width || (uint)ny >= (uint)height) continue;
                int n = Id(nx, ny);
                if (seaDistance[n] <= seaDistance[at] + 1) continue;
                seaDistance[n] = seaDistance[at] + 1;
                distanceQueue.Enqueue(n);
            }
        }
        var seenLake = new bool[count];
        for (int seed = 0; seed < count; seed++)
        {
            if (seenLake[seed] || ocean[seed] || protectedCopy[seed] ||
                seaDistance[seed] < 3 || Elevation[seed] < SeaLevel + .015f || filled[seed] - Elevation[seed] <= LakeThreshold || Flow[seed] < LakeRunoffThreshold) continue;
            var component = new List<int>();
            var pending = new Queue<int>();
            pending.Enqueue(seed); seenLake[seed] = true;
            while (pending.Count > 0)
            {
                int at = pending.Dequeue(); component.Add(at);
                int x = at % width, y = at / width;
                foreach (var (dx, dy) in Neighbors)
                {
                    int nx = x + dx, ny = y + dy;
                    if ((uint)nx >= (uint)width || (uint)ny >= (uint)height) continue;
                    int n = Id(nx, ny);
                    if (seenLake[n] || ocean[n] || protectedCopy[n] || seaDistance[n] < 3 ||
                        Elevation[n] < SeaLevel + .015f || filled[n] - Elevation[n] <= LakeThreshold
                        || Math.Abs(filled[n] - filled[at]) > .0001f) continue;
                    seenLake[n] = true; pending.Enqueue(n);
                }
            }
            // Very broad flats do not flood to their spill point on a small catchment.
            // Use contributing runoff and local rainfall to bound stored water volume.
            float inflow = 0, baseLevel = filled[seed], localRain = 0;
            foreach (int i in component)
            {
                inflow = Math.Max(inflow, Flow[i]);
                baseLevel = Math.Min(baseLevel, Elevation[i]);
                localRain += rain[i];
            }
            float waterBudget = inflow * (.082f + .10f * localRain / component.Count);
            float top = filled[seed];
            for (int iteration = 0; iteration < 12; iteration++)
            {
                float candidate = (baseLevel + top) * .5f;
                float capacity = 0;
                foreach (int i in component) capacity += Math.Max(0, candidate - Elevation[i]);
                if (capacity > waterBudget) top = candidate;
                else baseLevel = candidate;
            }
            foreach (int i in component)
            {
                float depth = baseLevel - Elevation[i];
                if (depth > .0015f) LakeDepth[i] = depth;
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (Receiver[i] < 0 || ocean[i] || protectedCopy[i] || LakeDepth[i] > 0f || Flow[i] < RiverThreshold) continue;
            float cut = Math.Clamp(.005f + (float)Math.Log(Flow[i] / RiverThreshold) * .008f, .005f, .03f);
            Elevation[i] = Math.Max(SeaLevel + .0001f, Elevation[i] - cut);
        }
        Reaches = BuildReaches(ocean, protectedCopy);

        void Enqueue(int i)
        {
            if (queued[i] || popped[i]) return;
            filled[i] = Elevation[i];
            queued[i] = true;
            queue.Enqueue(i, (filled[i], i));
        }
    }

    private IReadOnlyList<DrainageReach> BuildReaches(bool[] ocean, bool[] protectedSectors)
    {
        int count = Elevation.Length;
        var upstream = new List<int>[count];
        for (int i = 0; i < count; i++) upstream[i] = new List<int>();
        for (int i = 0; i < count; i++)
            if (Receiver[i] >= 0) upstream[Receiver[i]].Add(i);
        bool Channel(int i) => !ocean[i] && !protectedSectors[i] && LakeDepth[i] <= 0f && Flow[i] >= RiverThreshold;
        var usedEdges = new HashSet<long>();
        var reaches = new List<DrainageReach>();
        for (int start = 0; start < count; start++)
        {
            if (!Channel(start)) continue;
            int tributaries = 0;
            foreach (int u in upstream[start]) if (Channel(u)) tributaries++;
            if (tributaries == 1) continue;
            var cells = new List<int> { start };
            int at = start;
            while (Receiver[at] >= 0)
            {
                int next = Receiver[at];
                long edge = ((long)at << 32) | (uint)next;
                if (!usedEdges.Add(edge)) break;
                cells.Add(next); // terminal cell may be a lake, ocean, or outlet
                if (!Channel(next)) break;
                int incoming = 0;
                foreach (int u in upstream[next]) if (Channel(u)) incoming++;
                if (incoming > 1) break; // include the junction; its outgoing path starts there
                at = next;
            }
            AddReach(cells);
        }
        // Safety pass handles channel fragments whose only source was a previously emitted junction.
        for (int start = 0; start < count; start++)
        {
            if (!Channel(start)) continue;
            bool hasUnusedOutgoing = Receiver[start] >= 0 && !usedEdges.Contains(((long)start << 32) | (uint)Receiver[start]);
            if (!hasUnusedOutgoing) continue;
            var cells = new List<int> { start };
            int at = start;
            while (Receiver[at] >= 0)
            {
                int next = Receiver[at];
                long edge = ((long)at << 32) | (uint)next;
                if (!usedEdges.Add(edge)) break;
                cells.Add(next);
                if (!Channel(next)) break;
                at = next;
            }
            AddReach(cells);
        }
        return reaches;

        void AddReach(List<int> cells)
        {
            if (cells.Count < 2) return;
            var route = cells.ToArray();
            var discharges = new float[route.Length];
            for (int i = 0; i < route.Length; i++) discharges[i] = Flow[route[i]];
            reaches.Add(new DrainageReach(route, discharges));
        }
    }
}
