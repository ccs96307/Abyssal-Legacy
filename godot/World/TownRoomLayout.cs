using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;
using Use = AbyssalLegacy.Application.ProceduralTownParcels.BuildingUse;

namespace AbyssalLegacy;

// Floor rectangles are independent of the source atlas. An even-width desk or
// counter straddles a cell edge without reserving a phantom third column.
internal static class TownRoomLayout
{
    internal readonly record struct Item(string Id, Rect2I Area, bool WallBacked);
    internal sealed record Arrangement(List<Item> Items, HashSet<Vector2I> Blocked);
    internal static Arrangement Prepare(ProceduralTownParcels.Building building, HashSet<Vector2I> floor)
    {
        var blocked = new HashSet<Vector2I>();
        return new Arrangement(Plan(building, floor, blocked), blocked);
    }

    private readonly record struct Piece(string Id, int W, int H, bool Rear = false, string Near = "");

    private static Piece[] Program(ProceduralTownParcels.Building building)
    {
        Piece alcove = new("alcove_bed", 3, 2, true);
        Piece bed = new("bed", 1, 2, true), table = new("table", 2, 2);
        Piece chair = new("chair", 1, 2, Near: "table"), chest = new("chest", 1, 1, true, "bed");
        Piece plant = new("potted_plant", 1, 1), hearth = new("hearth", 2, 2);
        Piece bench = new("bench", 2, 1), lamp = new("lantern", 1, 1);
        Piece books = new("bookshelf", 2, 2, true), maps = new("cartographer_map_cabinet", 1, 2, true);
        Piece[] pieces = building.Use switch
        {
            Use.Hall => [new("cartographer_desk", 3, 2), chair with { Near = "cartographer_desk" },
                books, bench, maps, lamp, plant],
            Use.Inn => [bed, alcove, table, chair, bed, new("cook_range", 2, 2), chest, bench, lamp],
            Use.Shop when building.Trade == ShopTrade.Bakery =>
                [new("bakery_counter", 2, 2), new("cook_range", 2, 2, true),
                    new("cook_prep_table", 2, 2, true, "cook_range"), new("cook_dish_rack", 2, 2), chest, lamp],
            Use.Shop when building.Trade == ShopTrade.Grocer =>
                [new("grocer_counter", 2, 2), new("farmer_grain_bin", 2, 2, true),
                    new("farmer_drying_rack", 2, 2), new("barrels", 2, 2, true), plant, chest, lamp],
            Use.Shop when building.Trade == ShopTrade.Chartmaker =>
                [new("cartographer_desk", 3, 2), new("cartographer_chart_stand", 1, 2),
                    maps, books, chair with { Near = "cartographer_desk" }, lamp, chest],
            Use.Shop => [new("apothecary_bench", 2, 2), new("apothecary_cabinet", 1, 2, true),
                new("apothecary_herb_stand", 1, 2), new("barrels", 2, 2, true), chest, plant, lamp],
            Use.Workshop when building.SuggestedNpcProfessions.Contains(ProceduralTownParcels.Profession.Blacksmith)
                => [new("smith_forge", 2, 2), new("smith_anvil", 1, 1, Near: "smith_forge"),
                    new("workbench", 2, 2, true), chest, lamp],
            Use.Workshop => [new("workbench", 2, 2), new("mason_tool_stand", 1, 2, Near: "workbench"),
                new("mason_stone_bin", 1, 1, true), chest, lamp],
            Use.Storehouse => [new("farmer_grain_bin", 2, 2), new("farmer_drying_rack", 2, 2, true),
                new("barrels", 2, 2, Near: "farmer_grain_bin"), maps, chest, lamp, chest],
            Use.Shrine => [table, lamp, bench, plant, books, bench],
            Use.Guardhouse => [bed, alcove, new("cartographer_desk", 2, 2), chest, bed, bench, lamp],
            Use.Farmhouse => [bed, alcove, new("farmer_seed_table", 2, 2), hearth, chest, new("farmer_drying_rack", 2, 2), plant, lamp],
            _ => [bed, alcove, table, chair, hearth, chest, plant, lamp],
        };
        if (building.Use != Use.Shop) return pieces;

        // The counter remains the focus. Give the rest of the space to
        // preparation, storage or consultation, without displacing the oven.
        int style = (int)(building.InteriorKey % 3);
        switch (building.Trade)
        {
            case ShopTrade.Bakery:
                if (style == 1) pieces[3] = new("farmer_grain_bin", 2, 2, true, "cook_range");
                if (style == 2) pieces[3] = bench with { Near = "bakery_counter" };
                break;
            case ShopTrade.Grocer:
                pieces[3] = pieces[3] with { Near = "farmer_grain_bin" };
                if (style == 1) (pieces[2], pieces[3]) = (pieces[3], pieces[2]);
                if (style == 2) (pieces[1], pieces[2]) = (pieces[2], pieces[1]);
                break;
            case ShopTrade.Chartmaker:
                if (style == 1) (pieces[1], pieces[4]) = (pieces[4], pieces[1]);
                if (style == 2) pieces[3] = bench with { Near = "cartographer_chart_stand" };
                break;
            case ShopTrade.Herbalist:
                if (style == 1) (pieces[1], pieces[2]) = (pieces[2], pieces[1]);
                if (style == 2) pieces[3] = books;
                break;
        }
        return pieces;
    }

    internal static List<Item> Plan(ProceduralTownParcels.Building building,
        HashSet<Vector2I> floor, HashSet<Vector2I> blocked)
    {
        var result = new List<Item>();
        var door = building.Entrance.InteriorCell;
        var owner = new Dictionary<Vector2I, int>();
        for (int i = 0; i < building.Rooms.Count; i++)
            foreach (var c in building.Rooms[i].Cells) owner[c] = i;
        var ordered = floor.OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();
        // Break equal-cost ties consistently toward one wing of this shop.
        if (building.Use == Use.Shop && (building.InteriorKey & 1) != 0)
            ordered = floor.OrderBy(c => c.Y).ThenByDescending(c => c.X).ToArray();
        var candidates = new List<(Rect2I Area, int Score)>();
        var occupied = new HashSet<Vector2I>();
        foreach (var piece in Program(building))
        {
            bool primary = result.Count == 0;
            if (piece.Id == "alcove_bed" && !primary) continue;
            var companion = result.Find(item => item.Id == piece.Near
                || piece.Near == "bed" && item.Id == "alcove_bed");
            candidates.Clear();
            // Only the largest desk offers a compact two-bay form.
            for (int h = piece.H; h >= (primary ? piece.H - 1 : piece.H) && h > 0; h--)
            for (int w = piece.W; w >= (piece.Id == "cartographer_desk" ? 2 : piece.W); w--)
            foreach (var start in ordered)
            {
                if (!primary && blocked.Count + w * piece.H > floor.Count * .53f) continue;
                int room = owner.GetValueOrDefault(start);
                var area = new Rect2I(start, new Vector2I(w, h));
                bool valid = true, divided = false, axis = false;
                for (int y = start.Y; valid && y < area.End.Y; y++)
                for (int x = start.X; valid && x < area.End.X; x++)
                {
                    var cell = new Vector2I(x, y);
                    valid = floor.Contains(cell) && !blocked.Contains(cell)
                        && (x != door.X || y < door.Y - 2);
                    // Leave room to turn directly inside a street shop.
                    if (!primary && building.Use == Use.Shop && Math.Abs(x-door.X) <= 1
                        && Math.Abs(y-door.Y) <= 1) valid = false;
                    divided |= owner.GetValueOrDefault(cell) != room;
                    axis |= x == door.X;
                }
                // Reclaim one row of vertical projection against a continuous
                // rear wall. Keep the visible size and clear its wall accents.
                if (h < piece.H)
                    for (int x = start.X; x < area.End.X; x++)
                        valid &= !floor.Contains(new Vector2I(x, start.Y - 1));
                if (!valid || (!primary && (divided || axis))) continue;
                // Prefer a whole room and clear sightline. A small inn can
                // borrow space across a decorative floor seam for its bed.
                int score = (h < piece.H ? 90 : 0) + (axis ? 500 : 0) + (divided ? 200 : 0)
                    + (piece.W - w) * 70 + (piece.Rear != (room > 0) ? 30 : 0);
                if (!floor.Contains(start + Vector2I.Up)) score -= 12;
                if (!floor.Contains(start + Vector2I.Left) || !floor.Contains(start + Vector2I.Right * w)) score -= 8;
                // Leave projecting pieces clear of the translucent front wall.
                if (!floor.Contains(new Vector2I(start.X, area.End.Y))) score += 14;
                if (piece.Id is "hearth" or "cook_range" && result.Any(item =>
                    item.Id is "bed" or "alcove_bed" && item.Area.Grow(1).Intersects(area))) continue;
                if (piece.Id == "lantern" && result.Any(item =>
                    (item.Id is "hearth" or "smith_forge" or "cook_range" && item.Area.Grow(1).HasPoint(start))
                    || item.Area.HasPoint(start + Vector2I.Up))) continue;
                if (piece.Id == "chair" && companion.Id == null) continue;
                if (companion.Id != null)
                {
                    var other = companion.Area;
                    int dx = Math.Max(0, Math.Max(start.X - other.End.X, other.Position.X - area.End.X));
                    int dy = Math.Max(0, Math.Max(start.Y - other.End.Y, other.Position.Y - area.End.Y));
                    if (piece.Id == "chair" && (dx + dy > 0 || (other.Position.X < door.X) != (start.X < door.X))) continue;
                    // Put a bedside chest in the sleeping wing, leaving the
                    // through route across a narrow U free of obstacles.
                    if (companion.Id == "alcove_bed" && start.Y >= other.End.Y
                        && start.X >= other.Position.X && start.X < other.End.X)
                        score -= 88;
                    score += 45 * (dx + dy) + (Math.Abs(start.Y - other.Position.Y) > 0 ? 8 : 0);
                }
                candidates.Add((area, score));
            }
            foreach (var (area, _) in candidates.OrderBy(c => c.Score))
            {
                occupied.Clear();
                for (int y = area.Position.Y; y < area.End.Y; y++)
                for (int x = area.Position.X; x < area.End.X; x++)
                    occupied.Add(new Vector2I(x, y));
                blocked.UnionWith(occupied);
                if (HasApproach(area, floor, blocked) && result.All(item => HasApproach(item.Area, floor, blocked))
                    && ProceduralTownInteriors.ReachableCells(floor, blocked, door).Count == floor.Count - blocked.Count)
                {
                    result.Add(new Item(piece.Id, area, area.Size.Y < piece.H));
                    break;
                }
                blocked.ExceptWith(occupied);
            }
        }
        return result;
    }

    // Every item needs a usable front or side. A connected empty corridor
    // alone is insufficient if a second item has sealed the first in a corner.
    internal static bool HasApproach(Rect2I rect, HashSet<Vector2I> floor, HashSet<Vector2I> blocked)
    {
        bool Free(int x, int y)
        {
            var c = new Vector2I(x, y);
            return floor.Contains(c) && !blocked.Contains(c);
        }
        for (int x = rect.Position.X; x < rect.End.X; x++)
            if (Free(x, rect.End.Y)) return true;
        for (int y = rect.Position.Y; y < rect.End.Y; y++)
            if (Free(rect.Position.X - 1, y) || Free(rect.End.X, y)) return true;
        return false;
    }
}
