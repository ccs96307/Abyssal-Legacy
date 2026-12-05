using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

public sealed partial class OverworldState
{
    private readonly Dictionary<string, TownSnapshotData> _townPlans = new(StringComparer.Ordinal);
    private readonly HashSet<string> _openTownDoors = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions TownJsonOptions = new()
    {
        Converters = { new Vector2JsonConverter(), new Vector2IJsonConverter(), new TownPlanJsonConverter(),
            new TownRoadJsonConverter(), new TownBlockJsonConverter(), new Vector2ISetJsonConverter(),
            new JsonStringEnumConverter() }
    };

    // Snapshot identity changes only for the town that was republished.
    internal object? StoredPlanToken(string id) => _townPlans.GetValueOrDefault(id);
    internal void RefreshTownChart() => ChartPlanRevision++;

    internal int ChartPlanRevision { get; private set; }

    internal void RememberTown(string id, Vector2I origin, ProceduralTownExperiment plan, byte[]? encoded = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(plan);
        var data = new TownSnapshotData
        {
            Id = id,
            OriginX = origin.X,
            OriginY = origin.Y,
            PlanWidth = plan.Streets.Width,
            PlanHeight = plan.Streets.Height,
            IsReferenceStreet = plan.IsReferenceStreet,
            Payload = encoded ?? EncodeTown(plan)
        };
        _townPlans[id] = data;
        ChartPlanRevision++;
    }

    // Encoding an immutable plan can run on the town bake worker. Publishing
    // the snapshot and advancing the chart revision remain on the scene thread.
    internal static byte[] EncodeTown(ProceduralTownExperiment plan)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new TownPlanPayload
        {
            Streets = plan.Streets,
            Layout = plan.Layout,
            Axis = plan.Axis is { } axis ? new AxisData(axis.Door, axis.Court, axis.Hall) : null,
            Docks = plan.Docks.Select(d => new DockData(d.Approach, d.Start, d.End, d.Width)).ToList()
        }, TownJsonOptions);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(bytes);
        return output.ToArray();
    }

    internal bool TryTownPlan(string id, out Vector2I origin, out ProceduralTownExperiment plan)
    {
        origin = Vector2I.Zero;
        plan = null!;
        if (!_townPlans.TryGetValue(id, out var data)) return false;
        try
        {
            using var input = new MemoryStream(data.Payload);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var raw = new MemoryStream();
            var buffer = new byte[8192];
            int count;
            while ((count = gzip.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (raw.Length + count > MaximumExpandedBytes) return false;
                raw.Write(buffer, 0, count);
            }
            var payload = JsonSerializer.Deserialize<TownPlanPayload>(raw.ToArray(), TownJsonOptions);
            if (payload is null) return false;
            if (payload.Streets is null || payload.Layout is null) return false;
            var experiment = new ProceduralTownExperiment(payload.Streets, payload.Layout)
            {
                IsReferenceStreet = data.IsReferenceStreet,
                Axis = payload.Axis is { } axis ? new TownCivicAxis(axis.Door, axis.Court, axis.Hall) : null,
                Docks = payload.Docks.Select(d => new TownDock(d.Approach, d.Start, d.End, d.Width)).ToArray(),
            };
            origin = new Vector2I(data.OriginX, data.OriginY);
            plan = experiment.Docks.Length > 0 && Towns.Any(t => t.Id == id)
                ? SurfaceHarbor.Fit(this, origin, experiment, saved: true) : experiment;
            return true;
        }
        catch (Exception e) when (e is JsonException or IOException or ArgumentException
            or InvalidOperationException or NullReferenceException)
        { return false; }
    }

    private const int MaximumExpandedBytes = 16 * 1024 * 1024;
    internal Rect2I? StoredTerritory(string id)
    {
        if (!_townPlans.TryGetValue(id, out var data) || data.PlanWidth <= 0 || data.PlanHeight <= 0) return null;
        var sectorOrigin = new Vector2I(Mathf.FloorToInt(data.OriginX / (float)OverworldRegionVisual.RegionPixelSize.X),
            Mathf.FloorToInt(data.OriginY / (float)OverworldRegionVisual.RegionPixelSize.Y));
        return new Rect2I(sectorOrigin,
            new Vector2I((data.PlanWidth + 25) / 26, (data.PlanHeight + 24) / 25));
    }

    internal bool IsTownDoorOpen(string town, string building) => _openTownDoors.Contains(DoorKey(town, building));
    internal void OpenTownDoor(string town, string building) => _openTownDoors.Add(DoorKey(town, building));
    private static string DoorKey(string town, string building) => town + "\u001f" + building;

    private List<TownSnapshotData> TownStorageData => _townPlans.Values.OrderBy(item => item.Id, StringComparer.Ordinal).ToList();
    private List<string> TownDoorData => _openTownDoors.OrderBy(key => key, StringComparer.Ordinal).ToList();

    private void RestoreTownStorage(List<TownSnapshotData>? plans, List<string>? doors)
    {
        if (plans is not null)
        {
            foreach (var item in plans)
                if (!string.IsNullOrWhiteSpace(item.Id) && item.Payload is { Length: > 0 and <= 2_000_000 })
                    _townPlans[item.Id] = item;
        }
        if (doors is not null)
            foreach (var key in doors)
                if (!string.IsNullOrWhiteSpace(key) && key.Contains("\u001f", StringComparison.Ordinal)) _openTownDoors.Add(key);
    }

    private sealed class TownPlanPayload
    {
        public TownPlanPayload() { }
        public TownPlan Streets { get; set; } = null!;
        public ProceduralTownParcels.Plan Layout { get; set; } = null!;
        public AxisData? Axis { get; set; }
        public List<DockData> Docks { get; set; } = new();
    }
    private sealed class AxisData
    {
        public AxisData() { }
        public AxisData(Vector2 door, Vector2 court, string hall) { Door = door; Court = court; Hall = hall; }
        public Vector2 Door { get; set; }
        public Vector2 Court { get; set; }
        public string Hall { get; set; } = "";
    }
    private sealed class DockData
    {
        public DockData() { }
        public DockData(Vector2I approach, Vector2I start, Vector2I end, int width)
        { Approach = approach; Start = start; End = end; Width = width; }
        public Vector2I Approach { get; set; }
        public Vector2I Start { get; set; }
        public Vector2I End { get; set; }
        public int Width { get; set; }
    }
    private sealed class TownSnapshotData
    {
        public TownSnapshotData() { }
        public string Id { get; set; } = "";
        public int OriginX { get; set; }
        public int OriginY { get; set; }
        public int PlanWidth { get; set; }
        public int PlanHeight { get; set; }
        public bool IsReferenceStreet { get; set; }
        public byte[] Payload { get; set; } = Array.Empty<byte>();
    }

    private sealed class TownPlanJsonConverter : JsonConverter<TownPlan>
    {
        public override TownPlan Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var doc = JsonDocument.ParseValue(ref reader);
            var e = doc.RootElement;
            return new TownPlan(e.GetProperty("Seed").GetInt32(), Deserialize<Vector2>(e, "Center", options),
                e.GetProperty("Width").GetInt32(), e.GetProperty("Height").GetInt32(),
                Deserialize<List<float>>(e, "TerrainCost", options)!, Deserialize<List<Vector2>>(e, "Nodes", options)!,
                Deserialize<List<TownRoad>>(e, "Roads", options)!, Deserialize<List<TownBlock>>(e, "Blocks", options)!,
                Deserialize<List<TownExit>>(e, "Exits", options)!)
            { PairedCourts = e.GetProperty("PairedCourts").GetBoolean() };
        }
        public override void Write(Utf8JsonWriter writer, TownPlan value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("Seed", value.Seed); writer.WritePropertyName("Center"); JsonSerializer.Serialize(writer, value.Center, options);
            writer.WriteNumber("Width", value.Width); writer.WriteNumber("Height", value.Height);
            writer.WritePropertyName("TerrainCost"); JsonSerializer.Serialize(writer, value.TerrainCost, options);
            writer.WritePropertyName("Nodes"); JsonSerializer.Serialize(writer, value.Nodes, options);
            writer.WritePropertyName("Roads"); JsonSerializer.Serialize(writer, value.Roads, options);
            writer.WritePropertyName("Blocks"); JsonSerializer.Serialize(writer, value.Blocks, options);
            writer.WritePropertyName("Exits"); JsonSerializer.Serialize(writer, value.Exits, options);
            writer.WriteBoolean("PairedCourts", value.PairedCourts); writer.WriteEndObject();
        }
    }
    private sealed class TownRoadJsonConverter : JsonConverter<TownRoad>
    {
        public override TownRoad Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var doc = JsonDocument.ParseValue(ref reader); var e = doc.RootElement;
            return new TownRoad(e.GetProperty("Class").Deserialize<TownRoadClass>(options),
                e.GetProperty("StartNode").GetInt32(), e.GetProperty("EndNode").GetInt32(),
                Deserialize<List<Vector2>>(e, "Points", options)!);
        }
        public override void Write(Utf8JsonWriter w, TownRoad v, JsonSerializerOptions o)
        {
            w.WriteStartObject(); w.WritePropertyName("Class"); JsonSerializer.Serialize(w, v.Class, o);
            w.WriteNumber("StartNode", v.StartNode); w.WriteNumber("EndNode", v.EndNode);
            w.WritePropertyName("Points"); JsonSerializer.Serialize(w, v.Points, o); w.WriteEndObject();
        }
    }
    private sealed class TownBlockJsonConverter : JsonConverter<TownBlock>
    {
        public override TownBlock Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var doc = JsonDocument.ParseValue(ref reader); var e = doc.RootElement;
            return new TownBlock(e.GetProperty("Id").GetInt32(), Deserialize<List<Vector2>>(e, "Polygon", options)!,
                e.GetProperty("Area").GetSingle());
        }
        public override void Write(Utf8JsonWriter w, TownBlock v, JsonSerializerOptions o)
        {
            w.WriteStartObject(); w.WriteNumber("Id", v.Id); w.WritePropertyName("Polygon");
            JsonSerializer.Serialize(w, v.Polygon, o); w.WriteNumber("Area", v.Area); w.WriteEndObject();
        }
    }
    private static T? Deserialize<T>(JsonElement element, string property, JsonSerializerOptions options) =>
        element.GetProperty(property).Deserialize<T>(options);

    private sealed class Vector2JsonConverter : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) { r.Read(); float x = r.GetSingle(); r.Read(); float y = r.GetSingle(); r.Read(); return new Vector2(x, y); }
        public override void Write(Utf8JsonWriter w, Vector2 v, JsonSerializerOptions o) { w.WriteStartArray(); w.WriteNumberValue(v.X); w.WriteNumberValue(v.Y); w.WriteEndArray(); }
    }
    private sealed class Vector2IJsonConverter : JsonConverter<Vector2I>
    {
        public override Vector2I Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) { r.Read(); int x = r.GetInt32(); r.Read(); int y = r.GetInt32(); r.Read(); return new Vector2I(x, y); }
        public override void Write(Utf8JsonWriter w, Vector2I v, JsonSerializerOptions o) { w.WriteStartArray(); w.WriteNumberValue(v.X); w.WriteNumberValue(v.Y); w.WriteEndArray(); }
    }
    private sealed class Vector2ISetJsonConverter : JsonConverter<IReadOnlySet<Vector2I>>
    {
        public override IReadOnlySet<Vector2I> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            JsonSerializer.Deserialize<HashSet<Vector2I>>(ref reader, options) ?? new HashSet<Vector2I>();
        public override void Write(Utf8JsonWriter writer, IReadOnlySet<Vector2I> value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value.OrderBy(point => point.Y).ThenBy(point => point.X), options);
    }
}
