using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AbyssalLegacy;

public partial class Main
{
    private sealed record Door(string TownId, string Id, SurfaceTownHouse Home);
    private sealed record BakeJob(int Damage, Task<SurfaceTownBakeResult?> Task, CancellationTokenSource Cancellation);
    private sealed class LiveTown(OverworldTown model, SurfaceTownBakeResult bake, Node2D root)
    {
        internal OverworldTown Model = model;
        internal SurfaceTownBakeResult Bake = bake;
        internal Node2D Root = root;
        internal readonly Dictionary<string, (Node2D Owner, WorldMarker Marker, SurfaceTownHouse Home)> Homes = new();
        internal readonly Dictionary<int, Node2D> Fixtures = new();
        internal readonly List<Node2D> Residents = [];
        internal readonly List<Rect2> Decks = [];
        internal readonly Dictionary<Node2D, PointLight2D> Lamps = new();
        internal readonly Dictionary<int, ShaderMaterial> Effects = new();
        internal Vector2 World(Vector2 p) => Root.Position + p * SurfaceTownPlan.Scale;
        internal Vector2 Local(Vector2 p) => (p - Root.Position) / SurfaceTownPlan.Scale;
        internal bool OnDeck(Vector2 p)
        {
            foreach (var deck in Decks) if (deck.HasPoint(p)) return true;
            return false;
        }
        internal bool Clear(Vector2 p)
        {
            var projected = Local(p);
            foreach (var home in Homes.Values) if (!home.Home.Walkable(projected)) return false;
            var point = TownProjection.UnprojectGround(projected);
            foreach (var prop in Bake.Obstacles) if (prop.Blocks(point, 10)) return false;
            foreach (var npc in Residents) if (npc.Position.DistanceSquaredTo(p) < 24 * 24) return false;
            return true;
        }
    }
    private readonly Dictionary<string, BakeJob> _townJobs = new();
    private readonly Dictionary<string, LiveTown> _worldTowns = new();
    private readonly Dictionary<WorldMarker, Door> _townDoors = new();
    private SurfaceTownBakeResources? _townMaterials;
    private int _townTourIndex;
    private static int DamageOf(OverworldTown town) => town.IsRuined ? 100 : 100 - town.Integrity;

    private LiveTown? LiveTownAt(Vector2I sector)
    {
        foreach (var town in _worldTowns.Values) if (town.Bake.Plan.Territory.HasPoint(sector)) return town;
        return null;
    }

    // A snapshot restore can retire a worker while its image is still being drawn.
    // Let all workers release native Images before the engine shuts down.
    private readonly List<Task> _retiringTowns = new();
    private void DrainTownWorkers()
    {
        foreach (var task in _retiringTowns.Concat(_townJobs.Values.Select(job => (Task)job.Task)))
            try { task.GetAwaiter().GetResult(); }
            catch (Exception e) { GD.PushError($"Town worker: {e}"); }
        _retiringTowns.Clear();
    }

    private void RetireTown(string id, bool keepWarm = false)
    {
        if (_worldTowns.Remove(id, out var live))
        {
            foreach (var home in live.Homes.Values)
            {
                _townDoors.Remove(home.Marker);
                DetachSurfaceNode(home.Marker);
            }
            foreach (var resident in live.Residents) DetachSurfaceNode(resident);
            DetachSurfaceNode(live.Root);
        }
        if (!keepWarm && _townJobs.Remove(id, out var pending))
        {
            pending.Cancellation.Cancel();
            _retiringTowns.RemoveAll(t => t.IsCompletedSuccessfully);
            _retiringTowns.Add(pending.Task.ContinueWith(t =>
            {
                pending.Cancellation.Dispose();
                if (t.IsCompletedSuccessfully) t.Result?.Dispose();
                else if (t.IsFaulted) GD.PushError($"Town {id}: {t.Exception}");
            }));
        }
    }

    private void ClearWorldTowns()
    {
        foreach (var id in _townJobs.Keys.ToArray()) RetireTown(id);
        _townTourIndex = 0;
    }

    // Unfinished bakes beyond the camera remain speculative. Their sectors
    // must not attach a fallback village while the real plan is in flight.
    private readonly List<(Rect2I Area, Task Work)> _waitingTowns = [];

    private void StreamWorldTowns(Vector2I center, HashSet<Vector2I> wanted, Rect2? immediate)
    {
        var state = SurfaceState;
        _waitingTowns.Clear();
        var near = new Rect2I(center - Vector2I.One * 2, Vector2I.One * 5);
        // Cancel old work before a teleport can block on its destination.
        foreach (string id in _townJobs.Keys.ToArray())
        {
            if (SurfaceRegionPlan.Territory(state, id) is not { } area) continue;
            if (!area.Intersects(near) || (_worldTowns.ContainsKey(id) && !wanted.Any(area.HasPoint)))
                RetireTown(id, area.Intersects(near.Grow(1)));
        }

        int Priority(Rect2I area)
        {
            if (area.HasPoint(center)) return 0;
            if (!wanted.Any(area.HasPoint)) return 3;
            return immediate is null || immediate.Value.Intersects(SectorBounds(area)) ? 1 : 2;
        }
        var candidates = state.Towns.Select(model => (model, area: SurfaceRegionPlan.Territory(state, model.Id)))
            .Where(t => t.area.HasValue && t.area.Value.Intersects(near))
            .OrderBy(t => Priority(t.area!.Value));
        foreach (var (model, territory) in candidates)
        {
            var area = territory!.Value;
            bool active = wanted.Any(area.HasPoint);
            int damage = DamageOf(model);
            if (_townJobs.TryGetValue(model.Id, out var old) && old.Damage != damage)
            {
                foreach (var key in _surfaceChunks.Keys.Where(area.HasPoint).ToArray())
                {
                    UnloadSurfaceRegion(_surfaceChunks[key]);
                    _surfaceChunks.Remove(key);
                }
                RetireTown(model.Id);
            }
            if (!_townJobs.TryGetValue(model.Id, out var job))
            {
                var resources = _townMaterials ??= SurfaceTownBakeResources.Preload();
                state.TryTownPlan(model.Id, out _, out var saved);
                var gates = SurfaceTownPlan.Gates(state, area);
                var cancellation = new CancellationTokenSource();
                var token = cancellation.Token;
                var work = Task.Run(() =>
                {
                    lock (resources)
                    {
                        token.ThrowIfCancellationRequested();
                        return SurfaceTownBake.Bake(state, model, area, saved, gates, damage, resources, token);
                    }
                }, token);
                job = new(damage, work, cancellation);
                _townJobs[model.Id] = job;
            }
            if (!active) continue;
            if (!_worldTowns.TryGetValue(model.Id, out var town))
            {
                if (immediate is { } viewBounds && !job.Task.IsCompleted
                    && !area.HasPoint(center) && !viewBounds.Intersects(SectorBounds(area)))
                {
                    _waitingTowns.Add((area, job.Task));
                    continue;
                }
                SurfaceTownBakeResult? bake;
                try { bake = job.Task.GetAwaiter().GetResult(); }
                catch (Exception e) { GD.PushError($"Town {model.Id}: {e}"); continue; }
                if (bake == null) continue; // Keep the legacy village on unsuitable terrain.
                if (state.StoredTerritory(model.Id) == null) state.RememberTown(model.Id, bake.Plan.Origin, bake.Plan.Town, bake.EncodedPlan);
                SurfaceAtlasArt.LoadTown(state, model.Id, bake.Plan);
                var root = new Node2D
                {
                    Name = "WorldTown_" + model.Id,
                    Position = RegionOrigin(area.Position),
                    Scale = SurfaceTownPlan.Scale,
                    YSortEnabled = true,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest
                };
                _worldRoot!.AddChild(root);
                root.SetMeta("territory", area);
                root.SetMeta("damage", damage);
                root.SetMeta("buildings", bake.Elevations.Count);
                root.SetMeta("river_crossings", bake.Plan.Bridges.SelectMany(b =>
                    new[] { root.Position + b.Start, root.Position + b.End }).ToArray());
                town = new(model, bake, root);
                _worldTowns.Add(model.Id, town);
                foreach (var bridge in bake.Plan.Bridges)
                {
                    town.Decks.Add(new Rect2(root.Position + bridge.Deck.Position, bridge.Deck.Size));
                    if (!model.IsRuined) LightTownBridge(town, bridge);
                }
                foreach (var dock in bake.Plan.Town.Docks)
                    town.Decks.Add(new Rect2(town.World(TownProjection.Ground(dock.Deck.Position)),
                        TownProjection.Ground(dock.Deck.Size) * SurfaceTownPlan.Scale).Grow(-4));
            }
            var view = new Rect2I((center - Vector2I.One - area.Position) * SurfaceTownPlan.Slice, SurfaceTownPlan.Slice * 3).Grow(48);
            StreamTownObjects(town, view);
        }
    }

    private static void LightTownBridge(LiveTown town, TownSpan bridge)
    {
        // Mount lanterns upright on the two rear rail posts. Their inset
        // follows the fixed caps in DrawRiverDecks, even for short spans.
        var texture = GD.Load<Texture2D>("res://Assets/Art/ProceduralTown/Modular/civic_lamp.png");
        var axis = bridge.Start.DirectionTo(bridge.End);
        float inset = .58f * Math.Min(41.5f, bridge.Start.DistanceTo(bridge.End) * .24f);
        foreach (var end in new[] { bridge.Start + axis * inset, bridge.End - axis * inset })
        {
            Vector2 post = end + (bridge.Horizontal ? Vector2.Up : Vector2.Left) * 27;
            var top = new Sprite2D
            {
                Position = post / SurfaceTownPlan.Scale, Texture = texture, RegionEnabled = true,
                RegionRect = new Rect2(0, 0, texture.GetWidth(), 33),
                Scale = Vector2.One * .72f, Offset = Vector2.Up * 16
            };
            var light = new PointLight2D
            {
                Position = Vector2.Up * 15, Texture = OverworldRegionVisual.VillageGlowTexture,
                TextureScale = 2.5f, Color = new Color("#ffcf88"), Visible = false
            };
            top.AddChild(light);
            town.Root.AddChild(top);
            town.Lamps.Add(top, light);
        }
    }

    private static void AddTownSlice(LiveTown town, OverworldRegionVisual chunk, Vector2I region)
    {
        foreach (var bridge in town.Bake.Plan.Bridges)
            chunk.AddTownBridge(bridge, chunk.Position - town.Root.Position);
        var start = (region - town.Bake.Plan.Territory.Position) * SurfaceTownPlan.Slice - town.Bake.GroundOrigin;
        using var image = town.Bake.Ground.GetRegion(new Rect2I(start, SurfaceTownPlan.Slice));
        chunk.AddChild(new Sprite2D
        {
            Name = "TownStreet",
            Centered = false,
            Texture = ImageTexture.CreateFromImage(image),
            Scale = SurfaceTownPlan.Scale,
            ZIndex = -2,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest
        });
    }

    private void StreamTownObjects(LiveTown town, Rect2I view)
    {
        foreach (var part in town.Bake.Elevations)
        {
            var id = part.Building.Id;
            if (!view.Intersects(part.Placement.Destination))
            {
                if (town.Homes.Remove(id, out var previous))
                {
                    _townDoors.Remove(previous.Marker);
                    DetachSurfaceNode(previous.Marker);
                    DetachSurfaceNode(previous.Owner);
                }
                continue;
            }
            if (town.Homes.ContainsKey(id)) continue;
            var owner = new Node2D { YSortEnabled = true };
            town.Root.AddChild(owner);
            var tex = ImageTexture.CreateFromImage(part.Art);
            var house = new SurfaceTownHouse(owner, part.Building, new(part.Placement, tex, new(() => tex)), part.Glazing, part.Closed,
                SurfaceState.IsTownDoorOpen(town.Model.Id, id), part.DoorFrame, part.Paired);
            string en = part.Building.Use.ToString();
            string zh = en switch
            {
                "Hall" => "議事廳",
                "Inn" => "旅店",
                "Shop" => "商鋪",
                "Workshop" => "工坊",
                "Storehouse" => "倉庫",
                "Shrine" => "神殿",
                "Guardhouse" => "衛所",
                "Farmhouse" => "農舍",
                _ => "民宅"
            };
            var marker = SpawnMarker($"door-{town.Model.Id}-{id}", "house_door", en, "", town.World(house.Portal), "");
            if (part.Building.Use == ProceduralTownParcels.BuildingUse.Shop)
            {
                (en, zh, _) = part.Building.Trade.Details();
                marker.SetMeta("shop_trade", part.Building.Trade.ToString());
            }
            marker.SetLocalizedText(chinese => chinese ? (zh, house.Closed ? "暫停使用" : "開門") : (en, house.Closed ? "Unsafe" : "Open door"));
            marker.SetLanguage(_traditionalChinese);
            marker.DrawRing = false;
            marker.SetMeta("town_id", town.Model.Id);
            marker.SetMeta("building_id", id);
            marker.SetMeta("unsafe", part.Closed);
            _townDoors[marker] = new(town.Model.Id, id, house);
            town.Homes[id] = (owner, marker, house);
        }
        for (int i = 0; i < town.Bake.Props.Count; i++)
        {
            var prop = town.Bake.Props[i];
            if (!view.Intersects(prop.Destination))
            {
                if (town.Fixtures.Remove(i, out var node)) { town.Lamps.Remove(node); DetachSurfaceNode(node); }
            }
            else if (!town.Fixtures.ContainsKey(i)) town.Fixtures.Add(i, PlaceTownProp(town, prop));
        }
        var docks = town.Bake.Plan.Town.Docks;
        for (int i = 0; i < docks.Length; i++)
        {
            int id = -1 - i;
            if (TownDockArt.LampBulb(docks[i], town.Bake.Ground.GetSize()) is not { } bulb
                || !view.Grow(96).HasPoint(bulb))
            {
                if (town.Fixtures.Remove(id, out var old)) { town.Lamps.Remove(old); DetachSurfaceNode(old); }
                continue;
            }
            if (town.Fixtures.ContainsKey(id)) continue;
            var lamp = new PointLight2D
            {
                Name = $"PierLight_{i}", Position = bulb,
                Texture = OverworldRegionVisual.VillageGlowTexture, TextureScale = 2.4f,
                Color = new Color("#ffd394"), Visible = false
            };
            town.Root.AddChild(lamp);
            town.Fixtures.Add(id, lamp);
            town.Lamps.Add(lamp, lamp);
        }
        if (town.Residents.Count == 0) PlaceWorldResidents(town);
    }

    private Node2D PlaceTownProp(LiveTown town, TownStreetProp prop)
    {
        var rect = prop.Destination;
        string key = prop.AssetKey;
        var tex = key == "civic_linden" && prop.Fir >= 0
            ? NorthernFir.Texture(prop.Fir) : ProceduralTownPixelArt.SpriteTexture(key, rect);
        var foot = new Vector2(rect.GetCenter().X, rect.End.Y);
        var node = new Node2D { Position = foot };
        var sprite = new Sprite2D
        {
            Texture = tex,
            Centered = false,
            Position = (Vector2)rect.Position - foot,
            Scale = (Vector2)rect.Size / tex.GetSize()
        };
        int kind = key switch
        {
            "civic_linden" or "civic_cherry" => 0,
            "civic_flowers" => 1,
            "civic_stall" => 2,
            "civic_lamp" => 3,
            "civic_basin" => 4,
            _ => -1
        };
        if (kind >= 0)
        {
            if (!town.Effects.TryGetValue(kind, out var material))
            {
                material = new ShaderMaterial
                {
                    Shader = GD.Load<Shader>(kind == 4 ?
                    "res://World/TownFountainWater.gdshader" : "res://World/TownBreeze.gdshader")
                };
                if (kind != 4) material.SetShaderParameter("kind", kind);
                town.Effects.Add(kind, material);
            }
            sprite.Material = material;
            if (kind == 0 || kind == 1)
            {
                Vector2 worldFoot = (Vector2)town.Bake.Plan.Origin + foot * SurfaceTownPlan.Scale;
                float cold = SurfaceState.Geography!.ClimateSurfaceBlend(worldFoot).Y;
                sprite.SetInstanceShaderParameter("snow", (prop.Fir >= 0 ? .88f : 1f) * Mathf.SmoothStep(.20f, .92f, cold));
            }
            if (kind != 4) sprite.SetInstanceShaderParameter("phase", foot.X * .012f + foot.Y * .007f);
        }
        else if (rect.Size.Y >= 40)
        {
            // Ruined civic fixtures are static. Keep the same image rect
            // but place the shader's depth origin at the base of the prop.
            sprite.Position = Vector2.Zero;
            sprite.Offset = new Vector2(-tex.GetWidth() * .5f, -tex.GetHeight());
            sprite.Material = OverworldRegionVisual.TravelerMaterial;
        }
        node.AddChild(sprite);
        if (kind == 3)
        {
            var light = new PointLight2D
            {
                Position = Vector2.Up * rect.Size.Y * .77f,
                Texture = OverworldRegionVisual.VillageGlowTexture,
                TextureScale = 2.65f,
                Color = new Color("#ffd394"),
                Visible = false
            };
            node.AddChild(light);
            town.Lamps.Add(node, light);
        }
        var body = TownPropBody.From(key.Replace("ruined_", ""), rect);
        var size = TownProjection.Ground(body.Bounds.Size);
        var solid = new StaticBody2D { Position = Vector2.Up * size.Y / 2, CollisionMask = 0 };
        Shape2D shape = body.Round ? new ConvexPolygonShape2D
        {
            Points = Enumerable.Range(0, 16)
            .Select(i => Vector2.FromAngle(Mathf.Tau * i / 16) * size / 2).ToArray()
        } : new RectangleShape2D { Size = size };
        solid.AddChild(new CollisionShape2D { Shape = shape });
        node.AddChild(solid);
        town.Root.AddChild(node);
        return node;
    }

    private const float TownArrivalOffset = 46;

    private string CivicProfession(OverworldTown town) => town.Id switch
    {
        "town-reedhaven" or "town-saltreach" => "fisher",
        "town-stonehearth" => "mason",
        "town-willowstead" => "farmer",
        "town-ashcross" => "smith",
        _ => SurfaceState.CellAt(town.Position)?.Biome switch
        {
            OverworldBiome.Marsh => "fisher",
            OverworldBiome.Highland or OverworldBiome.Snowfield => "mason",
            OverworldBiome.Meadow => "farmer",
            _ => "cartographer",
        },
    };

    private HumanNpcVisual CreateCivicResident(OverworldTown town, string? marketProfession = null)
    {
        string profession = CivicProfession(town);
        if (profession == marketProfession) profession = "mason";
        return profession == "fisher"
            ? HumanNpcVisual.CreateLpcAtlas(WorkshopLpcArt + "fisher/", _playerCreatureAnimator!)
            : HumanNpcVisual.Create(HumanNpcVisual.SheetForProfession(profession), _playerCreatureAnimator!, syncCampIdle: false);
    }

    private static string MarketProfession(ShopTrade? trade) => trade switch
    {
        ShopTrade.Bakery => "cook",
        ShopTrade.Chartmaker => "cartographer",
        ShopTrade.Grocer => "farmer",
        _ => "apothecary",
    };

    private void PlaceWorldResidents(LiveTown town)
    {
        var model = town.Model;
        var axis = town.Bake.Plan.Town.Axis!;
        var plan = town.Bake.Plan.Town.Layout;
        var blocked = plan.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
        // A walkable foot position can still put a resident inside the
        // silhouette of a basin, tree or roof. Rank the whole sprite against
        // the full bake, independent of which sectors are currently loaded.
        float Occlusion(Vector2 p)
        {
            var feet = TownProjection.Ground(p);
            var body = new Rect2(feet - new Vector2(24, 61), new Vector2(48, 64));
            float score = 0;
            foreach (var fixture in town.Bake.Props)
                score += body.Intersection((Rect2)fixture.Destination).Area;
            foreach (var building in town.Bake.Elevations)
                if (building.Placement.Destination.End.Y >= feet.Y)
                    score += body.Intersection((Rect2)building.Placement.Destination).Area;
            return score;
        }
        // Keep the shore approach and the first few steps onto the
        // square clear, even when a narrow coastal plaza faces the pier.
        bool NearBerth(Vector2 at)
        {
            var here = TownProjection.Ground(at);
            foreach (var dock in town.Bake.Plan.Town.Docks)
            {
                var from = TownProjection.Ground(dock.Approach - dock.Axis * 42);
                var end = TownProjection.Ground(dock.Start);
                if (here.DistanceTo(Geometry2D.GetClosestPointToSegment(here, from, end)) < 88)
                    return true;
            }
            return false;
        }
        var cells = plan.Parcels.First(p => p.PublicUse == "central_plaza").Cells
            .Where(c => !blocked.Contains(c)).Select(c => ((Vector2)c + Vector2.One * .5f) * 32)
            .Where(p => p.DistanceTo(axis.Door) > 64 && !town.Bake.Obstacles.Any(o => o.Blocks(p, 17)))
            .OrderBy(p => (TownProjection.Ground(p - axis.Door) * SurfaceTownPlan.Scale)
                .DistanceTo(Vector2.Down * TownArrivalOffset) < 72)
            .ThenBy(Occlusion)
            .ThenBy(NearBerth)
            .ThenBy(p => Mathf.Abs(p.X - axis.Door.X) < 55f)
            .ThenBy(p => p.DistanceTo(axis.Court))
            .ThenBy(p => p.X).ThenBy(p => p.Y).ToList();
        if (cells.Count == 0) cells.Add(axis.Door + Vector2.Down * 64);
        var notice = SpawnMarker(model.Id, "surface_town", model.NameEn, "", town.World(TownProjection.Ground(cells[0])), "");
        notice.SetLocalizedText(zh => zh ? (model.NameZh, "查看聚落公告") : (model.NameEn, "Settlement notice"));
        notice.SetLanguage(_traditionalChinese);
        town.Residents.Add(notice);
        if (model.IsRuined || _playerCreatureAnimator == null) return;
        notice.DrawRing = false;
        notice.ZIndex = 0;
        var shop = plan.Buildings.Where(b => b.Use == ProceduralTownParcels.BuildingUse.Shop)
            .MinBy(b => (((Vector2)b.Entrance.DoorCell + Vector2.One * .5f) * 32).DistanceSquaredTo(axis.Court));
        string marketProfession = MarketProfession(shop?.Trade);
        var keeper = CreateCivicResident(model, marketProfession);
        notice.AddChild(keeper);
        notice.LabelOffsetY = keeper.NameplateHeight;
        foreach (var cell in cells.Skip(1))
        {
            var p = town.World(TownProjection.Ground(cell));
            if (p.DistanceTo(notice.Position) < 100) continue;
            var merchant = SpawnMarker(model.Id + "-trader", "merchant", "Merchant", "Trade", p, "",
                HumanNpcVisual.SheetForProfession(marketProfession), syncCampIdle: false);
            merchant.SetLocalizedText(zh => zh ? ("商人", "買賣物品") : ("Merchant", "Trade"));
            merchant.SetLanguage(_traditionalChinese);
            town.Residents.Add(merchant);
            break;
        }
    }

    private float UpdateWorldHomes(float night)
    {
        bool indoors = false;
        float nearestDoor = 200f*200f, nearestLamp = 140f*140f;
        foreach (var live in _worldTowns.Values)
        {
            foreach (var lamp in live.Lamps.Values)
            {
                lamp.Visible = night > .01f;
                if (lamp.Visible)
                {
                    lamp.Energy = .9f * night;
                    nearestLamp = Math.Min(nearestLamp, _player!.GlobalPosition.DistanceSquaredTo(lamp.GlobalPosition));
                }
            }
            foreach (var (kind, material) in live.Effects)
                if (kind is 0 or 2 or 3 or 4) material.SetShaderParameter("hero_feet", _player!.GlobalPosition);
            var feet = live.Local(_player!.Position);
            foreach (var entry in live.Homes.Values)
            {
                entry.Home.Update(feet, night);
                indoors |= entry.Home.Inside;
                if (night > 0)
                    nearestDoor = Math.Min(nearestDoor, feet.DistanceSquaredTo(entry.Home.Portal));
            }
        }
        // Street lamps and lit windows already light the frontage.
        if (indoors) return 0;
        float door = Mathf.SmoothStep(64, 200, Mathf.Sqrt(nearestDoor));
        float street = Mathf.SmoothStep(40, 140, Mathf.Sqrt(nearestLamp));
        return Mathf.Lerp(.32f, 1f, Math.Min(door, street));
    }

    private void RefreshTownDamage()
    {
        if (!OnSurface || _surfaceCell is not { } sector || _player == null ||
            !_worldTowns.Values.Any(t => DamageOf(t.Model) != _townJobs[t.Model.Id].Damage)) return;
        var position = _player.Position;
        foreach (var t in _worldTowns.Values)
            if (DamageOf(t.Model) != _townJobs[t.Model.Id].Damage)
                foreach (var h in t.Homes.Values)
                    if (h.Home.Inside) position = h.Marker.Position + Vector2.Down * 22;
        _streamedAround = null;
        EnterSurfaceRegion(RemoteSurfaceRegion(position) ?? sector, position, true);
    }

    // Subtract only the pier deck from ordinary campaign water collision.
    private static void CutTownDecks(LiveTown town, Vector2 origin, Rect2 water, Action<Vector2, Vector2> block)
    {
        void Split(Rect2 rect, int i)
        {
            if (!rect.HasArea()) return;
            if (i == town.Decks.Count) { block(rect.GetCenter(), rect.Size); return; }
            var deck = town.Decks[i];
            var cut = rect.Intersection(new Rect2(deck.Position - origin, deck.Size));
            if (!cut.HasArea()) { Split(rect, i + 1); return; }
            Split(new(rect.Position, new(rect.Size.X, cut.Position.Y - rect.Position.Y)), i + 1);
            Split(new(rect.Position.X, cut.End.Y, rect.Size.X, rect.End.Y - cut.End.Y), i + 1);
            Split(new(rect.Position.X, cut.Position.Y, cut.Position.X - rect.Position.X, cut.Size.Y), i + 1);
            Split(new(cut.End.X, cut.Position.Y, rect.End.X - cut.End.X, cut.Size.Y), i + 1);
        }
        Split(water, 0);
    }

    // Optional export smoke through the regular read-only camp visit.
    private void CheckPackagedTown()
    {
        TourWorldTowns(false, false);
        if (_surfaceCell is {} cell && LiveTownAt(cell) is {} town)
            GD.Print($"CAMPAIGN_TOWN_READY {town.Model.Id} houses={town.Homes.Count}");
        else GetTree().Quit(1);
    }

    private void TourWorldTowns(bool camp, bool attacked)
    {
        if (camp)
        {
            EnterSurfaceRegion(SurfaceState.Camp, _dungeon!.GetSpawnPosition(), true);
            return;
        }
        if (attacked)
        {
            foreach (var hit in SurfaceState.EventLog.Reverse().Where(e => e.Kind == OverworldEventKind.BeastAttack ||
                e.Kind == OverworldEventKind.BanditRaid || e.Kind == OverworldEventKind.TownRuined))
                if (VisitCampaignTown(hit.EntityId)) return;
            ShowMessage(Bilingual("No recent attacks on workshop towns. N advances six hours.",
                "尚無工坊城鎮遇襲紀錄。按 N 推進六小時。"));
            return;
        }
        var towns = SurfaceState.Towns.OrderBy(t => t.Position.DistanceSquaredTo(SurfaceState.Camp))
            .Where(t => SurfaceRegionPlan.Territory(SurfaceState, t.Id) != null).ToArray();
        for (int n = 0; n < towns.Length; n++)
        {
            int i = _townTourIndex++ % towns.Length;
            var model = towns[(i % 2 == 0) ? i / 2 : towns.Length - 1 - i / 2];
            if (VisitCampaignTown(model.Id)) return;
        }
        ShowMessage(Bilingual("No workshop towns in this world.", "這個世界沒有工坊城鎮。"));
    }

    public bool VisitCampaignTown(string id)
    {
        if (!OnSurface || SurfaceRegionPlan.Territory(SurfaceState, id) is not { } area) return false;
        var sector = area.GetCenter();
        EnsureSurfaceNeighborhood(sector, arrival: RegionOrigin(sector) + OverworldRegionVisual.RegionPixelSize / 2);
        if (!_worldTowns.TryGetValue(id, out var town))
        {
            EnsureSurfaceNeighborhood(_surfaceCell!.Value, arrival: _player!.Position);
            _surfaceChunk = _surfaceCell == SurfaceState.Camp ? null : _surfaceChunks[_surfaceCell.Value].Visual;
            return false;
        }
        var p = town.World(TownProjection.Ground(town.Bake.Plan.Town.Axis!.Door)) + Vector2.Down * TownArrivalOffset;
        sector = (Vector2I)SurfaceChartPosition(p).Floor();
        EnterSurfaceRegion(sector, p, true);
        ShowMessage(Bilingual($"{town.Model.NameEn} · F6 next town · Shift+F6 camp",
            $"{town.Model.NameZh} · F6 下一座城鎮 · Shift+F6 返回營地"));
        return true;
    }
}
