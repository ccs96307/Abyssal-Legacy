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
        if (id == DragonLair.Id) return new Vector2(.25f, .425f);
        if (id == "camp") return new Vector2(.475f, .5625f);
        if (Towns.Any(town => town.Id == id)) return new Vector2(.5f, .6328125f);
        return Vector2.One * .5f;
    }

    private readonly Dictionary<(Vector2I Owner, bool EastWest), bool> _roadPassages = new();

    private bool IsDrySite(Vector2I position) => Geography?.SupportsSite(position, Vector2.One * .5f) ?? true;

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
        var occupied = Towns.Select(town => town.Position).Concat(BanditSites.Select(site => site.Position))
            .Append(Camp).Append(DragonLair.Position).Append(SurfaceGeography.MainlandLanding)
            .Append(SurfaceGeography.IslandLanding).ToHashSet();

        var sites = new List<OverworldGeographicSite>
        {
            FerrySite(world, "ferry-mainland", "Gullreach Landing", "鷗岸渡口", SurfaceGeography.MainlandLanding, SurfaceGeography.IslandLanding),
            FerrySite(world, "ferry-island", "Skerry Landing", "礁島渡口", SurfaceGeography.IslandLanding, SurfaceGeography.MainlandLanding),
        };
        foreach (var (id, en, zh, asset, target, biome) in new[]
        {
            ("grove-shrine", "Cedar Shrine", "雪松古祠", "forest_shrine", new Vector2(2, 2), OverworldBiome.Forest),
            ("ridge-watch", "Skywatch Beacon", "望天烽臺", "highland_beacon", new Vector2(5, 1), OverworldBiome.Highland),
            ("road-waystone", "Old March Waystone", "古道界碑", "meadow_shrine", new Vector2(5, 4), OverworldBiome.Meadow),
            ("tide-arch", "Windworn Arch", "風蝕石門", "ruin_gate", new Vector2(7, 3), OverworldBiome.Meadow),
        })
        {
            var candidate = _cells.Where(cell => cell.Passable && IsDrySite(cell.Position) && !occupied.Contains(cell.Position))
                .OrderBy(cell => ((Vector2)cell.Position).DistanceSquaredTo(target) + (cell.Biome == biome ? 0 : 2))
                .FirstOrDefault();
            if (candidate is null) continue;
            occupied.Add(candidate.Position);
            sites.Add(new OverworldGeographicSite(id, en, zh, candidate.Position, Vector2.One * .5f, asset));
        }
        GeographicSites = sites;
        Rivers = SurfaceRivers.Build(world, Towns.Select(town => town.Position).Append(DragonLair.Position)
            .Concat(sites.Select(site => site.Position)));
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
