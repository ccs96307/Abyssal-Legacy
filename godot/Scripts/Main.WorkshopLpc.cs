using AbyssalLegacy.Art;
using Godot;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AbyssalLegacy;

public partial class Main
{
    private const string WorkshopLpcArt = "res://Assets/Art/WorkshopLpc/";
    private const string WorkshopLpcOriginal = "original";
    private const int WorkshopLpcColumns = 4;
    private static readonly Vector2 WorkshopLpcGate = new(960, 322);
    private int _workshopLpcExtraHeight;
    private Rect2 WorkshopLpcRoom => new(2112, 1536, 960, 576 + _workshopLpcExtraHeight);
    private LpcTrial? _workshopLpcTrial;
    private AcceptDialog? _workshopLpcCredits;

    private sealed record LpcTrial(string Id, string NameEn, string NameZh, string ActionEn, string ActionZh, WorkshopLpcBehavior Behavior);
    private sealed record LpcRoster(LpcTrial[] Roles);

    private static readonly LpcTrial OriginalLpcTrial = new(WorkshopLpcOriginal,
        "Original wanderer", "原版旅人", "original controls and loadout", "原版操作與裝備", default);

    private static readonly JsonSerializerOptions WorkshopLpcJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter<WorkshopLpcBehavior>(allowIntegerValues: false) },
    };

    private static LpcTrial[] LoadWorkshopLpcTrials()
    {
        const string path = WorkshopLpcArt + "roles.json";
        try
        {
            var roster = JsonSerializer.Deserialize<LpcRoster>(FileAccess.GetFileAsString(path), WorkshopLpcJsonOptions);
            return [OriginalLpcTrial, .. (roster?.Roles ?? [])];
        }
        catch (JsonException error)
        {
            GD.PushError($"Unable to read LPC workshop roles from {path}: {error.Message}");
            return [OriginalLpcTrial];
        }
    }

    private void BuildWorkshopLpcTrials()
    {
        var trials = LoadWorkshopLpcTrials();
        int rows = (trials.Length + WorkshopLpcColumns - 1) / WorkshopLpcColumns;
        _workshopLpcExtraHeight = System.Math.Max(0, rows - 2) * 144;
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
        for (int index = 0; index < trials.Length; index++)
        {
            var trial = trials[index];
            var spot = WorkshopLpcRoom.Position + new Vector2(159 + index % WorkshopLpcColumns * 214,
                238 + index / WorkshopLpcColumns * 134);
            var preview = trial.Id == WorkshopLpcOriginal
                ? HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("legacy")!, _playerCreatureAnimator!)
                : HumanNpcVisual.CreateLpcAtlas($"{WorkshopLpcArt}{trial.Id}/", _playerCreatureAnimator!);
            preview.Name = $"WorkshopLpc_{trial.Id}";
            preview.Position = spot;
            world.AddChild(preview);

            world.AddChild(new Sprite2D
            {
                Texture = rug,
                Position = spot + Vector2.Down * 4,
                Scale = new Vector2(2.2f, 1.5f),
                Modulate = index / WorkshopLpcColumns % 2 == 0 ? new Color("#bba889") : new Color("#a9bcb4"),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ZIndex = -4,
            });
            RegisterWorkshopPoint(preview, () => Bilingual(trial.NameEn, trial.NameZh), () => SelectWorkshopLpc(trial), 67f);
        }

        var exit = WorkshopProp.Create("waystone", WorkshopLpcRoom.Position + new Vector2(480, 503 + _workshopLpcExtraHeight));
        exit.Name = "WorkshopLpcExit";
        world.AddChild(exit);
        RegisterWorkshopPoint(exit, () => Bilingual("Return to the test hall", "返回測試大廳"),
            () => TravelWithinWorkshop(WorkshopArrival, WorkshopHall), 62f);

        var credits = WorkshopProp.Create("sign", WorkshopLpcRoom.Position + new Vector2(754, 503 + _workshopLpcExtraHeight));
        credits.Name = "WorkshopLpcCredits";
        world.AddChild(credits);
        RegisterWorkshopPoint(credits, () => Bilingual("Art credits and licenses", "素材作者與授權"), ShowWorkshopLpcCredits, 67f);
        RefreshWorkshopLpcLanguage();
    }

    private string WorkshopLpcTitle() => T("LPC character trials");

    private void RefreshWorkshopLpcLanguage()
    {
        if (_worldRoot?.GetNodeOrNull<Label>("WorkshopLpcHeading") is { } heading)
            heading.Text = WorkshopLpcTitle();
        if (_worldRoot?.GetNodeOrNull<Label>("WorkshopLpcInstructions") is { } instructions)
            instructions.Text = Bilingual($"{Binding("interact")}: switch character    ·    {Binding("attack")}: attack or use tool    ·    {Binding("guard")}: shield",
                $"{Binding("interact")} 切換角色    ·    {Binding("attack")} 攻擊或使用工具    ·    {Binding("guard")} 舉盾");
    }

    private void TravelToWorkshopLpcTrials()
    {
        if (!InWorkshop || _workshopChangingRooms || _workshopFight is not null) return;
        if (_settingsOverlay.Visible) CloseSettings();
        _workshopLpcTrial ??= OriginalLpcTrial;
        TravelWithinWorkshop(WorkshopLpcRoom.Position + new Vector2(480, 445 + _workshopLpcExtraHeight), WorkshopLpcRoom);
    }

    private void OpenWorkshopLpcTrials()
    {
        if (InWorkshop)
        {
            TravelToWorkshopLpcTrials();
            return;
        }

        EnterWorkshop();
        _workshopSession?.TravelToWorkshopLpcTrials();
    }

    private void SelectWorkshopLpc(LpcTrial trial)
    {
        _workshopLpcTrial = trial;
        ApplyWorkshopLpcSelection();
        ShowMessage(Bilingual($"{trial.NameEn} · {trial.ActionEn}", $"{trial.NameZh} · {trial.ActionZh}"));
    }

    private void ApplyWorkshopLpcSelection()
    {
        if (_workshopLpcTrial is not { } trial || _playerCreatureAnimator is not { } animator) return;
        bool original = trial.Id == WorkshopLpcOriginal;
        animator.SetWorkshopLpc(original ? null : trial.Id, trial.Behavior);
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
