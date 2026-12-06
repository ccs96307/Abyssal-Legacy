using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using P = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy.Application;

internal enum ShopTrade { Herbalist, Bakery, Chartmaker, Grocer }

internal static class TownShops
{
    internal static (string En, string Zh, string Counter) Details(this ShopTrade trade) => trade switch
    {
        ShopTrade.Bakery => ("Bakery", "麵包坊", "bakery_counter"),
        ShopTrade.Chartmaker => ("Map shop", "地圖舖", "cartographer_desk"),
        ShopTrade.Grocer => ("Greengrocer", "蔬果舖", "grocer_counter"),
        _ => ("Herbalist", "藥草舖", "apothecary_bench")
    };

    // Derive trades once from the whole town, also for pre-existing saves.
    // Empty trades win first. Additional shops favour underserved streets.
    internal static P.Plan Assign(P.Plan plan)
    {
        var shops = plan.Buildings.Where(b => b.Use == P.BuildingUse.Shop)
            .OrderBy(b => b.Id, StringComparer.Ordinal).ToArray();
        if (shops.Length == 0) return plan;
        var sites = new List<(Vector2I Door, ShopTrade Trade)>();
        var trades = new Dictionary<string, ShopTrade>(StringComparer.Ordinal);
        uint hash = unchecked((uint)plan.Seed * 0x9e3779b9u);
        int rotation = (int)((hash ^ (hash >> 16)) & 3);
        foreach (var shop in shops)
        {
            var door = shop.Entrance.DoorCell;
            int best = -1;
            ShopTrade chosen = default;
            for (int i = 0; i < 4; i++)
            {
                var trade = (ShopTrade)((rotation + i) % 4);
                int distance = int.MaxValue;
                foreach (var site in sites)
                    if (site.Trade == trade) distance = Math.Min(distance, (door - site.Door).LengthSquared());
                if (distance <= best) continue;
                best = distance;
                chosen = trade;
            }
            trades[shop.Id] = chosen;
            sites.Add((door, chosen));
        }
        uint Key(string id)
        {
            uint value = hash;
            foreach (char ch in id) value = unchecked((value ^ ch) * 16777619u);
            return value ^ (value >> 16);
        }
        return plan with { Buildings = plan.Buildings.Select(b =>
            trades.TryGetValue(b.Id, out var trade) ? b with { Trade = trade, InteriorKey = Key(b.Id) } : b).ToArray() };
    }
}
