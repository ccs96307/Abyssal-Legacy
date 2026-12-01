using Godot;
using AbyssalLegacy.Art;
using System;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private const float WorkCycle = 22f;
    private const int WorkshopCapacity = 8;

    private BaseRecord FoundCamp()
    {
        var site = _player!.GlobalPosition;
        int room = _dungeon!.GetRoomIdAt(DungeonWorld.WorldToCell(site));
        if (room < 0)
            room = Enumerable.Range(0, _dungeon.GetRoomCount()).MinBy(i => site.DistanceSquaredTo(_dungeon.GetRoomCenter(i)));
        // Keep two tiles of clearance for furnishings and residents, even along a room edge.
        var bounds = _dungeon.GetRoomBounds(room);
        var cell = DungeonWorld.WorldToCell(site) + Vector2I.Right;
        cell = cell.Clamp(bounds.Position + new Vector2I(3, 3), bounds.End - new Vector2I(4, 4));
        site = ((Vector2)cell + Vector2.One * 0.5f) * DungeonWorld.TileSize;
        return new BaseRecord { Id = $"base-{_floor}", Floor = _floor, Position = site, RoomId = room };
    }

    private void AddCampWorkControls(BaseRecord camp)
    {
        if (!camp.Established || camp.Destroyed) return;
        if (_persistentMarkers.Any(x => x.Id == "survivor-encounter" && x.Used)
            && !_bases.Any(b => b.Residents.Contains("Wayfinder")))
            camp.Residents.Add("Wayfinder");
        var resident = camp.Residents.FirstOrDefault(n => n == "Wayfinder" || n == "Sister Mara");
        if (resident is null) return;
        if (camp.RoomId < 0) camp.RoomId = _dungeon!.GetRoomIdAt(DungeonWorld.WorldToCell(camp.Position));
        if (camp.Worker.Length == 0)
        {
            string person = resident == "Wayfinder" ? (_traditionalChinese ? "嚮導" : "Wayfinder") : T("Sister Mara");
            AddOverlayButton(_traditionalChinese ? $"指派{person}至營房採集木材" : $"Assign {person} to gather timber here", () =>
            {
                camp.Worker = resident;
                camp.Trade = "Timber";
                SpawnBaseProjection();
                RequestSnapshot();
                OpenBaseMenu();
            });
            return;
        }
        string product = T(camp.Trade);
        _overlayBody.Text += _traditionalChinese
            ? $"\n營房 {camp.RoomId + 1} · {product} {camp.Stock}/{WorkshopCapacity} · 每 {WorkCycle:0} 秒一份"
            : $"\nRoom {camp.RoomId + 1} · {product} {camp.Stock}/{WorkshopCapacity} · one every {WorkCycle:0}s";
        if (camp.Stock > 0)
        {
            AddOverlayButton(_traditionalChinese ? $"領取 {product} ×{camp.Stock}" : $"Collect {product} ×{camp.Stock}", () =>
            {
                while (camp.Stock > 0 && TryAddItemToBackpack(camp.Trade)) camp.Stock--;
                if (camp.Stock > 0)
                    ShowMessage(Bilingual("Your pack is full. The remaining goods are in storage.", "背包已滿，剩餘物資留在儲藏處。"));
                RequestSnapshot();
                OpenBaseMenu();
            });
        }
        if (camp.Buildings.Contains("Workbench") && camp.Stock == 0)
        {
            string next = camp.Trade == "Timber" ? "Stone" : "Timber";
            AddOverlayButton(_traditionalChinese ? $"改為採集{T(next)}" : $"Produce {next} instead", () =>
            {
                camp.Trade = next;
                camp.WorkSeconds = 0;
                RequestSnapshot();
                OpenBaseMenu();
            });
        }
    }

    private void TickCampProduction(float delta)
    {
        foreach (var camp in _bases)
        {
            if (camp.Worker.Length == 0 || camp.Destroyed || !camp.Established || camp.Stock >= WorkshopCapacity) continue;
            if (!camp.Residents.Contains(camp.Worker)) { camp.Worker = ""; continue; }
            camp.WorkSeconds += delta;
            if (camp.WorkSeconds < WorkCycle) continue;
            camp.Stock++;
            camp.WorkSeconds -= WorkCycle;
        }
    }

    private void RebuildCampFurnishings()
    {
        var worldRoot = _worldRoot!;
        var previous = worldRoot.GetNodeOrNull<Node2D>("CampFurnishings");
        if (previous is not null) { worldRoot.RemoveChild(previous); previous.QueueFree(); }
        foreach (var oldFixture in worldRoot.GetChildren().OfType<Node2D>()
                     .Where(node => node.HasMeta("camp_fixture")).ToArray())
        {
            worldRoot.RemoveChild(oldFixture);
            oldFixture.QueueFree();
        }
        var furniture = new Node2D { Name = "CampFurnishings", YSortEnabled = true };
        worldRoot.AddChild(furniture);
        foreach (var camp in _bases.Where(b => b.Floor == _floor))
        {
            void Place(string building, Texture2D texture, Vector2 offset)
            {
                var center = camp.Position + offset * DungeonWorld.TileSize;
                if (building is "Chest" or "Workbench" or "Bed")
                {
                    float footOffset = building switch { "Chest" => 14f, "Workbench" => 16f, _ => 20f };
                    var sprite = new Sprite2D
                    {
                        Name = $"CampFixture_{building}",
                        Texture = texture,
                        Position = center + Vector2.Down * footOffset,
                        Offset = Vector2.Up * footOffset,
                        TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    };
                    sprite.SetMeta("camp_fixture", true);
                    worldRoot.AddChild(sprite);
                    var body = new StaticBody2D
                    {
                        Name = $"CampFixture_{building}Body",
                        Position = center + Vector2.Down * (footOffset - 7),
                        CollisionLayer = 1,
                        CollisionMask = 0,
                    };
                    body.SetMeta("camp_fixture", true);
                    body.AddChild(new CollisionShape2D
                    {
                        Shape = new RectangleShape2D { Size = new Vector2(building switch { "Chest" => 40, "Workbench" => 48, _ => 52 }, 14) },
                    });
                    worldRoot.AddChild(body);
                    return;
                }
                furniture.AddChild(new Sprite2D
                {
                    Name = $"CampFixture_{building}", Texture = texture, Position = center,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                });
            }
            foreach (var (building, offset) in new[] {
                ("Door", Vector2.Down * 2), ("Chest", Vector2.Left), ("Workbench", Vector2.Right) })
            {
                if (camp.Buildings.Contains(building))
                    Place(building, GD.Load<Texture2D>($"res://Assets/Art/Camp/{building}.png"), offset);
            }
            var wall = new AtlasTexture { Atlas = GD.Load<Texture2D>("res://Assets/Art/DungeonTiles/Abyssal_Dungeon_Atlas_48.png"),
                Region = new Rect2(0, 96, 48, 48) };
            var edges = new[] { new Vector2(-2,-1), new Vector2(-1,-1), new Vector2(0,-1), new Vector2(1,-1) };
            for (int i = 0; i < Math.Min(edges.Length, camp.Buildings.Count(x => x == "Wall")); i++) Place("Wall", wall, edges[i]);
            if (camp.Worker.Length > 0 && !camp.Destroyed)
            {
                var worker = HumanNpcVisual.Create(HumanNpcVisual.SheetForResident(camp.Worker), _playerCreatureAnimator!);
                worker.Position = camp.Position + new Vector2(56, -12);
                furniture.AddChild(worker);
                var shift = worker.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
                shift.TweenProperty(worker, "position:x", worker.Position.X - 22f, 2.0);
                shift.TweenInterval(1.2);
                shift.TweenProperty(worker, "position:x", worker.Position.X, 2.0);
                shift.TweenInterval(1.2);
            }
        }
    }
}
