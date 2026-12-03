using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AbyssalLegacy.Application;
using Layout = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy;

internal enum TownLabLayer { Terrain, RoadGraph, Blocks, Parcels, Footprints, Districts, Entrances, Collision, FinalRender, PixelArt, Massing }

internal static class ProceduralTownDiagram
{
    private static readonly string[] TerrainColors = ["#cad0ab", "#bdc8a0", "#afb990", "#9ca882", "#8c9977"];
    private static readonly string[] BlockColors = ["#cba785", "#bfc297", "#b9c2b3", "#d3b497", "#c4b1a8"];
    private static readonly string[] DistrictColors = ["#9c5848", "#bd804c", "#6e7f58", "#645e86", "#4d8d7d", "#9e9a68"];
    private static readonly string[] ParcelColors = ["#e3c0ab", "#edd1a7", "#c7d0ad", "#c9c0d4", "#b7d5c7", "#d8d6b1"];
    private static readonly string[] FootprintColors = ["#263e56", "#487365", "#94624e", "#745b7a"];

    public static Image Rasterize(ProceduralTownExperiment town, TownLabLayer layer, int pixelsPerTile = 16)
    {
        var roads = town.Streets;
        var svg = new StringBuilder();
        svg.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{roads.Width * pixelsPerTile}' height='{roads.Height * pixelsPerTile}' viewBox='0 0 {roads.Width} {roads.Height}'>");
        void Background(string color) => svg.Append($"<rect width='{roads.Width}' height='{roads.Height}' fill='{color}'/>");

        bool final = layer == TownLabLayer.FinalRender;
        if (layer == TownLabLayer.Collision) Background("#d6dac2");
        else DrawTerrain(svg, roads, muted: layer != TownLabLayer.Terrain);

        if (layer is TownLabLayer.Blocks or TownLabLayer.Parcels or TownLabLayer.Districts || final)
        {
            foreach (var block in roads.Blocks)
            {
                string tint = layer == TownLabLayer.Blocks ? BlockColors[block.Id % BlockColors.Length] : "#c6bc9e";
                Polygon(svg, block.Polygon, tint, "#6e7764", .13f);
            }
        }

        if (layer is TownLabLayer.Parcels or TownLabLayer.Districts || final)
            foreach (var parcel in town.Layout.Parcels)
            {
                string fill = (layer == TownLabLayer.Districts ? DistrictColors : ParcelColors)[(int)parcel.District];
                if (final && parcel.IsPublicSpace)
                    fill = parcel.PublicUse == "central_plaza" ? "#f0d797" : "#b4ba94";
                DrawCells(svg, parcel.Cells, fill);
                if (layer is TownLabLayer.Parcels or TownLabLayer.Districts)
                    Polygon(svg, parcel.Outline, "none", "#534c48", .12f);
                else if (final && parcel.PublicUse == "central_plaza")
                    Polygon(svg, parcel.Outline, "none", "#a88957", .14f);
            }

        if (layer != TownLabLayer.Terrain)
        {
            var routes = roads.Roads.Where(road => road.Class != TownRoadClass.Boundary)
                .OrderByDescending(road => road.Class).ToArray();
            if (final || layer == TownLabLayer.RoadGraph)
                foreach (var road in routes)
                    Line(svg, road.Points, layer == TownLabLayer.RoadGraph ? "#343e39" : "#817f66", road.Width + .24f);
            foreach (var road in routes)
            {
                string color = (layer, road.Class) switch
                {
                    (TownLabLayer.RoadGraph, TownRoadClass.Arterial) => "#f8e6a5",
                    (TownLabLayer.RoadGraph, TownRoadClass.Secondary) => "#997457",
                    (TownLabLayer.RoadGraph, _) => "#768474",
                    (TownLabLayer.FinalRender, TownRoadClass.Lane) => "#e3d5b4",
                    (TownLabLayer.FinalRender, TownRoadClass.Secondary) => "#ede0c1",
                    _ => "#f4ead1",
                };
                Line(svg, road.Points, color, road.Width);
            }
        }

        if (layer == TownLabLayer.RoadGraph)
        {
            var joints = roads.Roads.Where(road => road.Class != TownRoadClass.Boundary)
                .SelectMany(road => new[] { road.StartNode, road.EndNode }).Distinct();
            foreach (int node in joints) Dot(svg, roads.Nodes[node], .24f, "#314b49", "#fff7df");
        }

        if (layer is TownLabLayer.Footprints or TownLabLayer.Entrances or TownLabLayer.Collision || final)
        {
            foreach (var building in town.Layout.Buildings)
            {
                string fill = final ? DistrictColors[(int)building.District]
                    : layer == TownLabLayer.Footprints ? FootprintColors[(int)building.Shape] : "#a59984";
                DrawCells(svg, building.FootprintCells, fill);
                if (layer == TownLabLayer.Footprints)
                {
                    for (int i = 1; i < building.Rooms.Count; i += 2)
                        DrawCells(svg, building.Rooms[i].Cells, "#baad8c");
                }
                if (final || layer == TownLabLayer.Collision)
                    DrawWalls(svg, building, final ? "#51483e" : "#422f28",
                        final ? .14f : .31f, showDoor: layer == TownLabLayer.Collision);
            }
        }

        if (layer == TownLabLayer.Collision)
        {
            for (int y = 0; y < roads.Height; y++)
            for (int x = 0; x < roads.Width; x++)
                if (roads.TerrainCost[y * roads.Width + x] >= 20f)
                    svg.Append($"<rect x='{x}' y='{y}' width='1' height='1' fill='#557c8a'/>");
        }

        if (layer != TownLabLayer.Terrain)
            foreach (var dock in town.Docks)
            {
                Line(svg, new[] { (Vector2)dock.Approach / 32, (Vector2)dock.Start / 32 }, "#ede0c1", 1.45f);
                var rect = dock.Deck;
                svg.Append(FormattableString.Invariant($"<rect x='{rect.Position.X / 32f}' y='{rect.Position.Y / 32f}' width='{rect.Size.X / 32f}' height='{rect.Size.Y / 32f}' fill='#ad8056'/>"));
            }

        if (layer is TownLabLayer.Entrances or TownLabLayer.Collision || final)
            foreach (var building in town.Layout.Buildings)
            {
                var entry = building.Entrance;
                Vector2 door = (Vector2)entry.DoorCell + Vector2.One * .5f;
                if (layer == TownLabLayer.Entrances)
                    Line(svg, new[] { door }.Concat(entry.RouteToRoad.Select(cell => (Vector2)cell + Vector2.One * .5f)),
                        "#3f634d", .19f);
                Dot(svg, door, final ? .15f : .23f, final ? "#ffedcd" : "#fcf3b4", "#3c5949");
            }

        if (layer is TownLabLayer.Terrain or TownLabLayer.RoadGraph)
            Dot(svg, roads.Center, .65f, "#fbdb82", "#384742");

        svg.Append("</svg>");
        var image = new Image();
        Error loaded = image.LoadSvgFromString(svg.ToString());
        if (loaded != Error.Ok)
        {
            image.Dispose();
            throw new InvalidOperationException($"Town diagram failed to rasterize ({loaded}).");
        }
        return image;
    }

    private static void DrawTerrain(StringBuilder svg, TownPlan plan, bool muted)
    {
        for (int y = 0; y < plan.Height; y++)
        {
            string ColorAt(int x)
            {
                float cost = plan.TerrainCost[y * plan.Width + x];
                if (cost >= 20f) return muted ? "#85a7ad" : "#6d9aa9";
                return muted ? "#d0d3b6" : TerrainColors[Math.Clamp((int)((cost - .9f) * 2.4f), 0, TerrainColors.Length - 1)];
            }

            int left = 0;
            while (left < plan.Width)
            {
                string color = ColorAt(left);
                int end = left + 1;
                while (end < plan.Width && ColorAt(end) == color) end++;
                svg.Append($"<rect x='{left}' y='{y}' width='{end - left}' height='1' fill='{color}'/>");
                left = end;
            }
        }
    }

    private static void DrawWalls(StringBuilder svg, Layout.Building building, string stroke, float width, bool showDoor)
    {
        var footprint = building.FootprintCells.ToHashSet();
        var door = building.Entrance.DoorCell;
        var outside = building.Entrance.RouteToRoad.Count > 0 ? building.Entrance.RouteToRoad[0] : door;
        (Vector2I Neighbor, Vector2 Start, Vector2 End)[] sides =
        [
            (Vector2I.Up, new(0, 0), new(1, 0)), (Vector2I.Right, new(1, 0), new(1, 1)),
            (Vector2I.Down, new(1, 1), new(0, 1)), (Vector2I.Left, new(0, 1), new(0, 0)),
        ];
        var path = new StringBuilder();
        foreach (var cell in building.FootprintCells)
        foreach (var (neighbor, start, end) in sides)
        {
            Vector2I next = cell + neighbor;
            if (footprint.Contains(next) || (showDoor && cell == door && next == outside)) continue;
            path.Append("M").Append(Point((Vector2)cell + start)).Append("L").Append(Point((Vector2)cell + end));
        }
        svg.Append($"<path d='{path}' fill='none' stroke='{stroke}' stroke-width='{Number(width)}'/>");
    }

    private static void DrawCells(StringBuilder svg, IReadOnlyList<Vector2I> cells, string fill)
    {
        var path = new StringBuilder();
        foreach (var row in cells.GroupBy(cell => cell.Y).OrderBy(row => row.Key))
        {
            var xs = row.Select(cell => cell.X).Order().ToArray();
            for (int i = 0; i < xs.Length;)
            {
                int start = xs[i], end = start;
                i++;
                while (i < xs.Length && xs[i] == end + 1) end = xs[i++];
                path.Append($"M{start},{row.Key}h{end - start + 1}v1H{start}Z");
            }
        }
        svg.Append($"<path d='{path}' fill='{fill}'/>");
    }

    private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    private static string Point(Vector2 p) => $"{Number(p.X)},{Number(p.Y)}";
    private static void Polygon(StringBuilder svg, IEnumerable<Vector2> points, string fill, string stroke, float width) =>
        svg.Append($"<polygon points='{string.Join(" ", points.Select(Point))}' fill='{fill}' stroke='{stroke}' stroke-width='{Number(width)}' stroke-linejoin='round'/>");
    private static void Line(StringBuilder svg, IEnumerable<Vector2> points, string stroke, float width) =>
        svg.Append($"<polyline points='{string.Join(" ", points.Select(Point))}' fill='none' stroke='{stroke}' stroke-width='{Number(width)}' stroke-linecap='round' stroke-linejoin='round'/>");
    private static void Dot(StringBuilder svg, Vector2 point, float radius, string fill, string stroke) =>
        svg.Append($"<circle cx='{Number(point.X)}' cy='{Number(point.Y)}' r='{Number(radius)}' fill='{fill}' stroke='{stroke}' stroke-width='.09'/>");
}
