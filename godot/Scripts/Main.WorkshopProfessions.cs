using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private static readonly Rect2 WorkshopProfessionRoom = new(2112, 864, 960, 576);
    private static readonly Vector2 ProfessionGate = new(1074, 414);

    private sealed record Profession(string Id, string En, string Zh, string Art, string DetailEn, string DetailZh);

    private static readonly Profession[] WorkshopProfessions =
    [
        new("smith", "Blacksmith", "鐵匠", "CreativeTown/Professions/smith_forge.png", "Leather apron and forged tools.", "皮圍裙與隨身鍛造工具。"),
        new("farmer", "Farmer", "農夫", "CreativeTown/Professions/farmer_seed_table.png", "Straw hat and a sack of grain.", "草帽與裝著穀物的布袋。"),
        new("apothecary", "Apothecary", "藥師", "CreativeTown/Professions/apothecary_bench.png", "Travel coat and glass remedies.", "旅行外套與玻璃藥瓶。"),
        new("cook", "Cook", "廚師", "CreativeTown/Professions/cook_range.png", "Kitchen apron and a ladle.", "廚房圍裙與長柄湯勺。"),
        new("mason", "Stonemason", "石匠", "CreativeTown/Professions/mason_bench.png", "Work clothes and tools for shaping stone.", "工作服與修整石材的工具。"),
        new("cartographer", "Cartographer", "製圖師", "CreativeTown/Professions/cartographer_desk.png", "Travel cape and rolled maps.", "旅行披肩與捲起的地圖。"),
    ];

    private void BuildWorkshopProfessionGallery()
    {
        var world = _worldRoot!;
        WorkshopRoomArt.Build(world, WorkshopProfessionRoom, arena: false, name: "WorkshopProfessionRoom");

        var entrance = WorkshopProp.Create("door", ProfessionGate);
        entrance.Name = "WorkshopProfessionGate";
        world.AddChild(entrance);
        RegisterWorkshopPoint(entrance, () => Bilingual("NPC profession gallery", "職業角色展區"),
            () => TravelWithinWorkshop(WorkshopProfessionRoom.Position + new Vector2(548, 474), WorkshopProfessionRoom), 76);

        var exit = WorkshopProp.Create("waystone", WorkshopProfessionRoom.Position + new Vector2(480, 517));
        exit.Name = "WorkshopProfessionExit";
        world.AddChild(exit);
        RegisterWorkshopPoint(exit, () => Bilingual("Return to the test hall", "返回測試大廳"),
            () => TravelWithinWorkshop(ProfessionGate - new Vector2(55, 0), WorkshopHall), 64);

        var heading = MakeWorkshopHeading(WorkshopProfessionRoom.Position + new Vector2(480, 94), 24);
        heading.Name = "WorkshopProfessionHeading";
        var rug = GD.Load<Texture2D>("res://Assets/Art/CreativeTown/Furniture/rug.png");
        for (int index = 0; index < WorkshopProfessions.Length; index++)
        {
            var profession = WorkshopProfessions[index];
            var spot = WorkshopProfessionRoom.Position + new Vector2(215 + index % 3 * 265, 226 + index / 3 * 152);
            var actor = HumanNpcVisual.Create(HumanNpcVisual.SheetForProfession(profession.Id), _playerCreatureAnimator!);
            actor.Name = $"WorkshopProfession_{profession.Id}";
            actor.Position = spot;
            world.AddChild(actor);
            world.AddChild(new Sprite2D
            {
                Texture = rug,
                Position = spot + new Vector2(-30, -12),
                Scale = Vector2.One * 2,
                Modulate = new Color("#c0ae93"),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ZIndex = -4,
            });

            var fixture = new Sprite2D
            {
                Name = $"WorkshopProfessionStation_{profession.Id}",
                Texture = GD.Load<Texture2D>($"res://Assets/Art/{profession.Art}"),
                Position = spot + new Vector2(-68, -32),
                Scale = Vector2.One * 1.15f,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            };
            world.AddChild(fixture);
            RegisterWorkshopPoint(actor, () => Bilingual(profession.En, profession.Zh),
                () => DemonstrateProfessionGait(actor, spot, profession), 72);
        }
        RefreshWorkshopLanguage();
    }

    private void TravelWithinWorkshop(Vector2 destination, Rect2 room)
    {
        if (_workshopChangingRooms || _workshopFight is not null) return;
        _workshopChangingRooms = true;
        Callable.From(() =>
        {
            CreateWorkshopPlayer(destination, room);
            HideMessage();
            if (room == WorkshopProfessionRoom)
                ShowMessage(Bilingual($"Approach a character and press {Binding("interact")} to see their walk.", $"靠近角色按 {Binding("interact")}，可查看四向步行。"));
            _workshopChangingRooms = false;
        }).CallDeferred();
    }

    private void DemonstrateProfessionGait(HumanNpcVisual actor, Vector2 spot, Profession profession)
    {
        if (actor.HasMeta("showing_gait")) return;
        actor.SetMeta("showing_gait", true);
        ShowMessage(Bilingual(profession.DetailEn, profession.DetailZh));
        var route = actor.CreateTween();
        route.TweenProperty(actor, "position", spot + new Vector2(23, 0), .38);
        route.TweenProperty(actor, "position", spot + new Vector2(23, -26), .42);
        route.TweenProperty(actor, "position", spot + new Vector2(0, -26), .38);
        route.TweenProperty(actor, "position", spot, .42);
        route.TweenCallback(Callable.From(() => actor.RemoveMeta("showing_gait")));
    }
}
