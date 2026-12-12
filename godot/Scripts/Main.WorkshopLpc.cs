using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private const string WorkshopLpcArt = "res://Assets/Art/WorkshopLpc/";
    private const string WorkshopLpcOriginal = "original";
    private static readonly Rect2 WorkshopLpcRoom = new(2112, 1536, 960, 576);
    private static readonly Vector2 WorkshopLpcGate = new(960, 322);
    private string? _workshopLpcId;
    private AcceptDialog? _workshopLpcCredits;

    private sealed record LpcTrial(string Id, string En, string Zh, string ActionEn, string ActionZh);

    private static readonly LpcTrial[] WorkshopLpcTrials =
    [
        new(WorkshopLpcOriginal, "Original wanderer", "原版旅人", "original controls and loadout", "原版操作與裝備"),
        new("skeleton_guard", "Skeleton swordsman", "骷髏劍盾兵", "sword / shield", "揮劍／舉盾"),
        new("skeleton_archer", "Skeleton archer", "骷髏弓手", "shoot bow", "射箭"),
        new("heavy_knight", "Heavy knight", "重甲騎士", "sword / shield", "揮劍／舉盾"),
        new("blacksmith", "Blacksmith", "鐵匠", "swing hammer", "揮鐵鎚"),
        new("miner", "Miner", "礦工", "swing pickaxe", "揮礦鎬"),
        new("farmer", "Farmer", "農夫", "swing hoe", "揮鋤頭"),
        new("fisher", "Fisher", "漁夫", "cast fishing rod", "拋釣竿"),
    ];

    private void BuildWorkshopLpcTrials()
    {
        var world = _worldRoot!;
        WorkshopRoomArt.Build(world, WorkshopLpcRoom, arena: false, name: "WorkshopLpcRoom");

        var gate = WorkshopProp.Create("door", WorkshopLpcGate);
        gate.Name = "WorkshopLpcGate";
        world.AddChild(gate);
        RegisterWorkshopPoint(gate, WorkshopLpcTitle, TravelToWorkshopLpcTrials, 62f);

        var heading = MakeWorkshopHeading(WorkshopLpcRoom.Position + new Vector2(480, 115), 24);
        heading.Name = "WorkshopLpcHeading";
        var instructions = MakeWorkshopHeading(WorkshopLpcRoom.Position + new Vector2(480, 147), 13);
        instructions.Name = "WorkshopLpcInstructions";

        var rug = GD.Load<Texture2D>("res://Assets/Art/CreativeTown/Furniture/rug.png");
        for (int index = 0; index < WorkshopLpcTrials.Length; index++)
        {
            var trial = WorkshopLpcTrials[index];
            var spot = WorkshopLpcRoom.Position + new Vector2(159 + index % 4 * 214, 238 + index / 4 * 134);
            var preview = trial.Id == WorkshopLpcOriginal
                ? HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("legacy")!, _playerCreatureAnimator!)
                : HumanNpcVisual.CreateWorkshopLpc($"{WorkshopLpcArt}{trial.Id}/", _playerCreatureAnimator!);
            preview.Name = $"WorkshopLpc_{trial.Id}";
            preview.Position = spot;
            world.AddChild(preview);

            world.AddChild(new Sprite2D
            {
                Texture = rug,
                Position = spot + Vector2.Down * 4,
                Scale = new Vector2(2.2f, 1.5f),
                Modulate = index < 4 ? new Color("#bba889") : new Color("#a9bcb4"),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ZIndex = -4,
            });
            RegisterWorkshopPoint(preview, () => Bilingual(trial.En, trial.Zh), () => SelectWorkshopLpc(trial), 67f);
        }

        var exit = WorkshopProp.Create("waystone", WorkshopLpcRoom.Position + new Vector2(480, 503));
        exit.Name = "WorkshopLpcExit";
        world.AddChild(exit);
        RegisterWorkshopPoint(exit, () => Bilingual("Return to the test hall", "返回測試大廳"),
            () => TravelWithinWorkshop(WorkshopArrival, WorkshopHall), 62f);

        var credits = WorkshopProp.Create("sign", WorkshopLpcRoom.Position + new Vector2(754, 503));
        credits.Name = "WorkshopLpcCredits";
        world.AddChild(credits);
        RegisterWorkshopPoint(credits, () => Bilingual("Art credits and licenses", "素材作者與授權"), ShowWorkshopLpcCredits, 67f);
        RefreshWorkshopLpcLanguage();
    }

    private string WorkshopLpcTitle() => Bilingual("LPC character trials", "LPC 角色試玩室");

    private void RefreshWorkshopLpcLanguage()
    {
        if (_worldRoot?.GetNodeOrNull<Label>("WorkshopLpcHeading") is { } heading)
            heading.Text = WorkshopLpcTitle();
        if (_worldRoot?.GetNodeOrNull<Label>("WorkshopLpcInstructions") is { } instructions)
            instructions.Text = Bilingual("E: switch character    ·    LMB: attack or use tool    ·    RMB: shield",
                "E 切換角色    ·    左鍵攻擊或使用工具    ·    右鍵舉盾");
    }

    private void TravelToWorkshopLpcTrials()
    {
        if (!InWorkshop || _workshopChangingRooms || _workshopFight is not null) return;
        if (_settingsOverlay.Visible) CloseSettings();
        _workshopLpcId ??= WorkshopLpcOriginal;
        TravelWithinWorkshop(WorkshopLpcRoom.Position + new Vector2(480, 445), WorkshopLpcRoom);
    }

    private void SelectWorkshopLpc(LpcTrial trial)
    {
        _workshopLpcId = trial.Id;
        ApplyWorkshopLpcSelection();
        ShowMessage(Bilingual($"{trial.En} · {trial.ActionEn}", $"{trial.Zh} · {trial.ActionZh}"));
    }

    private void ApplyWorkshopLpcSelection()
    {
        if (_workshopLpcId is null || _playerCreatureAnimator is not { } animator) return;
        bool original = _workshopLpcId == WorkshopLpcOriginal;
        animator.SetWorkshopLpc(original ? null : _workshopLpcId);
        if (original) animator.SetAppearanceStyle(HeroAppearanceStyle.Original);
        _combat?.SuppressAttackUntilRelease();
        RefreshHeroPortrait();
    }

    private void ShowWorkshopLpcCredits()
    {
        if (_workshopLpcCredits is null)
        {
            var dialog = new AcceptDialog { Name = "WorkshopLpcCreditsDialog", Exclusive = true, Theme = _root.Theme };
            var text = new RichTextLabel
            {
                Text = FileAccess.GetFileAsString(WorkshopLpcArt + "CREDITS.txt"),
                CustomMinimumSize = new Vector2(610, 330),
                SelectionEnabled = true,
            };
            dialog.AddChild(text);
            _root.AddChild(dialog);
            dialog.VisibilityChanged += () =>
            {
                GetTree().Paused = dialog.Visible;
                _combat?.SuppressAttackUntilRelease();
            };
            _workshopLpcCredits = dialog;
        }
        _workshopLpcCredits.Title = Bilingual("LPC artists and licenses", "LPC 素材作者與授權");
        _workshopLpcCredits.OkButtonText = Bilingual("Close", "關閉");
        _workshopLpcCredits.PopupCenteredClamped(new Vector2I(680, 410));
    }
}
