using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public sealed partial class OverworldState
{
    public int GeographyVersion { get; private set; }
    public SurfaceGeography? Geography { get; private set; }
    public SurfaceRivers? Rivers { get; private set; }
    public IReadOnlyList<OverworldGeographicSite> GeographicSites { get; private set; } = Array.Empty<OverworldGeographicSite>();

    public Vector2 MarkerOffset(string id)
    {
        if (Geography is null) return Vector2.One * .5f;
        if (GeographicSites.FirstOrDefault(site => site.Id == id) is { } site) return site.Offset;
        if (id == DragonLair.Id) return new Vector2(224f / 960, .425f);
        if (id == "camp") return new Vector2(.475f, .5625f);
        if (Towns.Any(town => town.Id == id)) return new Vector2(.5f, .6328125f);
        return Vector2.One * .5f;
    }

    private readonly Dictionary<(Vector2I Owner, bool EastWest), bool> _roadPassages = new();

    // Settlements, landmarks and road searches all sample the same immutable
    // cell centers. Zero means untested, so sea and land both get cached.
    private byte[]? _siteSuitability;

    private bool IsDrySite(Vector2I position)
    {
        if (Geography is not { } geography) return true;
        if (!IsInBounds(position)) return geography.SupportsSite(position, Vector2.One * .5f);
        _siteSuitability ??= new byte[GridSize.X * GridSize.Y];
        ref byte result = ref _siteSuitability[position.Y * GridSize.X + position.X];
        if (result == 0) result = geography.SupportsSite(position, Vector2.One * .5f) ? (byte)2 : (byte)1;
        return result == 2;
    }

    private bool HasDryPassage(Vector2I first, Vector2I second)
    {
        if (Geography is not { } geography) return true;
        bool horizontal = first.X != second.X;
        var owner = new Vector2I(Math.Min(first.X, second.X), Math.Min(first.Y, second.Y));
        if (!_roadPassages.TryGetValue((owner, horizontal), out bool dry))
        {
            dry = float.IsFinite(geography.TrailCrossing(owner, horizontal, .5f));
            _roadPassages[(owner, horizontal)] = dry;
        }
        return dry;
    }

    private void InitializeGeographicSites()
    {
        if (Geography is not { } world) return;
        Vector2I P(Vector2I point) => point + CampaignOffset;
        var occupied = Towns.Select(town => town.Position).Concat(BanditSites.Select(site => site.Position))
            .Append(Camp).Append(DragonLair.Position).Append(P(SurfaceGeography.MainlandLanding))
            .Append(P(SurfaceGeography.IslandLanding)).ToHashSet();

        var sites = new List<OverworldGeographicSite>
        {
            FerrySite(world, "ferry-mainland", "Gullreach Landing", "鷗岸渡口", P(SurfaceGeography.MainlandLanding), P(SurfaceGeography.IslandLanding)),
            FerrySite(world, "ferry-island", "Skerry Landing", "礁島渡口", P(SurfaceGeography.IslandLanding), P(SurfaceGeography.MainlandLanding)),
        };
        foreach (var (id, en, zh, asset, target, biome) in new[]
        {
            ("grove-shrine", "Cedar Shrine", "雪松古祠", "forest_shrine", new Vector2(2, 2), OverworldBiome.Forest),
            ("ridge-watch", "Skywatch Beacon", "望天烽臺", "highland_beacon", new Vector2(5, 1), OverworldBiome.Highland),
            ("road-waystone", "Old March Waystone", "古道界碑", "meadow_shrine", new Vector2(5, 4), OverworldBiome.Meadow),
            ("tide-arch", "Windworn Arch", "風蝕石門", "ruin_gate", new Vector2(7, 3), OverworldBiome.Meadow),
        })
        {
            Vector2 adjustedTarget = target + (Vector2)CampaignOffset;
            var candidate = _cells.Where(cell => cell.Passable && IsDrySite(cell.Position) && !occupied.Contains(cell.Position)
                    && (!IsLargeWorld || (cell.Position.X >= CampaignOffset.X && cell.Position.X < CampaignOffset.X + 9
                        && cell.Position.Y >= CampaignOffset.Y && cell.Position.Y < CampaignOffset.Y + 7)))
                .MinBy(cell => ((Vector2)cell.Position).DistanceSquaredTo(adjustedTarget) + (cell.Biome == biome ? 0 : 2));
            if (candidate is null) continue;
            occupied.Add(candidate.Position);
            sites.Add(new OverworldGeographicSite(id, en, zh, candidate.Position, Vector2.One * .5f, asset));
        }
        if (IsLargeWorld) AddExpeditionSites(world, sites, occupied);
        GeographicSites = sites;
        Rivers = SurfaceRivers.Build(world, Towns.Select(town => town.Position).Append(DragonLair.Position)
            .Concat(sites.Select(site => site.Position)));
    }

    private void AddExpeditionSites(SurfaceGeography geography, List<OverworldGeographicSite> sites, HashSet<Vector2I> occupied)
    {
        Vector2I[] directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
        bool[] assigned = new bool[_cells.Count];
        var islands = new List<List<Vector2I>>();
        List<Vector2I>? home = null;
        var pending = new Queue<Vector2I>();
        foreach (var cell in _cells)
        {
            int index = cell.Position.Y * GridSize.X + cell.Position.X;
            if (!cell.Passable || assigned[index]) continue;
            assigned[index] = true;
            pending.Enqueue(cell.Position);
            var landmass = new List<Vector2I>();
            while (pending.TryDequeue(out var position))
            {
                landmass.Add(position);
                foreach (var direction in directions)
                {
                    var neighbor = position + direction;
                    if (!IsInBounds(neighbor)) continue;
                    int next = neighbor.Y * GridSize.X + neighbor.X;
                    if (assigned[next] || !_cells[next].Passable) continue;
                    assigned[next] = true;
                    pending.Enqueue(neighbor);
                }
            }
            if (landmass.Contains(Camp)) home = landmass;
            else if (landmass.Count >= 120) islands.Add(landmass);
        }

        if (home is not null)
        {
            bool Landing(Vector2I point)
            {
                if (occupied.Contains(point) || !IsDrySite(point)) return false;
                foreach (var direction in directions)
                for (int step = 1; step <= 7; step++)
                    if (CellAt(point + direction * step) is not { Passable: true }) return true;
                return false;
            }
            var homeCoast = home.Where(Landing).ToArray();
            int route = 0;
            foreach (var island in islands.OrderByDescending(component => component.Count).Take(5))
            {
                Vector2 center = island.Aggregate(Vector2.Zero, (sum, point) => sum + (Vector2)point) / island.Count;
                var departure = homeCoast.Where(point => !occupied.Contains(point)).Select(point => (Vector2I?)point)
                    .MinBy(point => ((Vector2)point!.Value).DistanceSquaredTo(center));
                if (departure is not { } from) break;
                var arrival = island.Where(Landing).Select(point => (Vector2I?)point)
                    .MinBy(point => ((Vector2)(point!.Value - from)).LengthSquared());
                if (arrival is not { } to) continue;
                occupied.Add(from);
                occupied.Add(to);
                route++;
                sites.Add(FerrySite(geography, $"expedition-ferry-{route}-home", $"Expedition Pier {route}", $"遠征渡口 {route}", from, to));
                sites.Add(FerrySite(geography, $"expedition-ferry-{route}-outer", $"Outer Coast Landing {route}", $"外海渡口 {route}", to, from));
            }
        }

        // Match a landmark to the local biome and keep its terrain coordinate seed-stable.
        const int districtWidth = 35;
        for (int top = 0; top < GridSize.Y; top += districtWidth)
        for (int left = 0; left < GridSize.X; left += districtWidth)
        {
            int district = (top / districtWidth) * 10 + left / districtWidth;
            uint hash = unchecked((uint)(Seed ^ district * 16777619)) * 0x9E3779B9u;
            var target = new Vector2I(left + 7 + (int)(hash % 21), top + 7 + (int)((hash >> 16) % 21));
            Vector2I? best = null;
            float score = 16 * 16;
            for (int y = top; y < Math.Min(GridSize.Y, top + districtWidth); y++)
            for (int x = left; x < Math.Min(GridSize.X, left + districtWidth); x++)
            {
                var point = new Vector2I(x, y);
                float distance = ((Vector2)(point - target)).LengthSquared();
                if (distance >= score || Manhattan(Camp, point) < 14 || occupied.Contains(point)
                    || _cells[y * GridSize.X + x] is not { Passable: true } || !IsDrySite(point)) continue;
                best = point;
                score = distance;
            }
            if (best is not { } landmark) continue;
            occupied.Add(landmark);
            var (en, zh, asset) = _cells[landmark.Y * GridSize.X + landmark.X].Biome switch
            {
                OverworldBiome.Forest => ("Woodland Shrine", "林間祠堂", "forest_shrine"),
                OverworldBiome.Highland => ("Ridge Beacon", "山脊烽臺", "highland_beacon"),
                OverworldBiome.Marsh => ("Fen Arch", "沼澤石門", "ruin_gate"),
                _ => ("Survey Waystone", "測繪界碑", "meadow_shrine"),
            };
            sites.Add(new OverworldGeographicSite($"expedition-site-{district}", $"{en} {landmark.X + 1}",
                $"{zh} {landmark.X + 1}", landmark, Vector2.One * .5f, asset));
        }
    }

    private static OverworldGeographicSite FerrySite(SurfaceGeography world, string id, string en, string zh,
        Vector2I from, Vector2I to)
    {
        var size = new Vector2(SurfaceGeography.SectorWidth, SurfaceGeography.SectorHeight);
        Vector2 local = size * .5f;
        Vector2 direction = ((Vector2)(to - from) * size).Normalized();
        Vector2 origin = (Vector2)from * size;
        // Prefer the side facing the other landing, with room for the player and signage.
        for (int step = 0; step < 12; step++)
        {
            Vector2 next = local + direction * 20;
            if (!new Rect2(Vector2.One * 78, size - Vector2.One * 156).HasPoint(next)
                || world.OceanCoverage(origin + next + direction * 42) > .24f) break;
            local = next;
        }
        return new OverworldGeographicSite(id, en, zh, from, local / size, "village_sign", to);
    }
}

public sealed record OverworldGeographicSite(string Id, string NameEn, string NameZh, Vector2I Position,
    Vector2 Offset, string Asset, Vector2I? FerryDestination = null)
{
    public string Kind => FerryDestination.HasValue ? "ferry" : "landmark";
}
