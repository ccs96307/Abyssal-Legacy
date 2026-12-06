using System;
using System.Linq;
using AbyssalLegacy;
using Godot;

namespace AbyssalLegacy.Tests;

public partial class LairSurvey : RefCounted
{
    public string Check(int seed)
    {
        var w = OverworldState.Create(seed);
        var p = w.DragonLair.Position;
        int Distance(Rect2I a) => Math.Max(Math.Abs(Math.Clamp(p.X,a.Position.X,a.End.X-1)-p.X),
            Math.Abs(Math.Clamp(p.Y,a.Position.Y,a.End.Y-1)-p.Y));
        var nearest = w.Towns.Select(t => (t.Id, d: Distance(SurfaceRegionPlan.Territory(w,t.Id)
                ?? new Rect2I(t.Position,Vector2I.One))))
            .Append(("camp", Distance(new Rect2I(w.Camp,Vector2I.One)))).OrderBy(x => x.Item2).First();
        GD.Print($"SITE {seed} {p.X} {p.Y} {nearest.Item1} {nearest.Item2} {w.RoadExitsAt(p)}");
        var exit = (int)w.RoadExitsAt(p);
        if (nearest.Item2 < 3 || exit == 0 || (exit & (exit-1)) != 0)
            return $"FAIL: crowded or through road {seed}";
        if (w.MonsterPacks.Any(m => m.Position == w.WatchSector))
            return $"FAIL: pack inside watch sector {seed}";
        string json = w.ToJson();
        if (!OverworldState.TryFromJson(json,out var saved) || saved!.DragonLairLocation != p
            || saved.WatchSector != w.WatchSector || saved.RoadExitsAt(p) != w.RoadExitsAt(p)
            || !saved.Roads.SelectMany(r => r.Points).SequenceEqual(w.Roads.SelectMany(r => r.Points)))
            return $"FAIL: stored lair route changed {seed}";
        if (w.WatchSector is { } old)
        {
            var data = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
            data.Remove("lairSpur");
            if (!OverworldState.TryFromJson(data.ToJsonString(),out var legacy)
                || legacy!.DragonLairLocation != old || legacy.WatchSector != null
                || !legacy.Roads.SelectMany(r => r.Points)
                    .SequenceEqual(w.Roads.Where(r => r.Id != "trail-dragon").SelectMany(r => r.Points))
                || w.Towns.Any(t => SurfaceRegionPlan.Territory(w,t.Id) != SurfaceRegionPlan.Territory(legacy,t.Id)))
                return $"FAIL: legacy terrain anchor or settlement moved {seed}";
        }
        return "PASS";
    }
}
