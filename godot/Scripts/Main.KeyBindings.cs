using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private readonly Dictionary<string, Button> _bindButtons = new();
    private PanelContainer? _bindingWell;
    private Label? _bindingStatus;
    private Button? _cancelBindingButton;
    private string? _bindingCapture;

    private void BuildKeyBindings()
    {
        _bindButtons.Clear();
        var statusRow = new HBoxContainer();
        _settingsContent.AddChild(statusRow);
        _bindingWell = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 43),
        };
        _bindingWell.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#242927"), new Color("#766044"), 8));
        _bindingStatus = Txt("", 12, new Color("#e6d8bb"));
        _bindingStatus.Name = "BindingStatus";
        _bindingWell.AddChild(_bindingStatus);
        statusRow.AddChild(_bindingWell);
        _cancelBindingButton = SettingsControl("CancelKeyBinding", Bilingual("Cancel", "取消"), EndBindingCapture);
        _cancelBindingButton.CustomMinimumSize = new Vector2(88, 0);
        statusRow.AddChild(_cancelBindingButton);

        var scroll = new ScrollContainer
        {
            Name = "KeyBindingsScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _settingsContent.AddChild(scroll);
        var columns = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(columns);
        var combat = BuildBindingColumn(columns, Bilingual("Movement and combat", "移動與戰鬥"));
        var adventure = BuildBindingColumn(columns, Bilingual("Exploration and menus", "探索與介面"));
        foreach (var action in GameBindings.Definitions.OrderBy(action => action.Id is "dodge" or "interact" ? 0 : 1))
        {
            var group = action.Id is "move_left" or "move_right" or "move_up" or "move_down"
                or "sprint" or "toggle_run" or "attack" or "guard" or "dodge" or "ember" ? combat : adventure;
            var row = new HBoxContainer();
            var title = Txt(Bilingual(action.English, action.Chinese), 13, new Color("#e6d8bb"));
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(title);
            var button = SettingsControl($"Rebind_{action.Id}", GameBindings.KeyLabel(action.Id), () => BeginBindingCapture(action));
            button.CustomMinimumSize = new Vector2(118, 30);
            row.AddChild(button);
            group.AddChild(row);
            _bindButtons.Add(action.Id, button);
        }

        var reset = SettingsControl("ResetKeyBindings", Bilingual("Restore defaults", "恢復預設按鍵"), () =>
        {
            GameBindings.Reset(_preferences);
            SaveSettings();
            EndBindingCapture();
            RefreshBindingNames();
            RefreshBindingHints();
            SetBindingStatus(Bilingual("Default bindings restored.", "已恢復預設按鍵。"));
        });
        reset.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        reset.CustomMinimumSize = new Vector2(160, 30);
        _settingsContent.AddChild(reset);
        RefreshBindingNames();
        ShowBindingInstructions();
    }

    private VBoxContainer BuildBindingColumn(HBoxContainer columns, string title)
    {
        var group = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        group.AddThemeConstantOverride("separation", 3);
        columns.AddChild(group);
        var header = Txt(title, 13, new Color("#d7b579"));
        header.CustomMinimumSize = new Vector2(0, 25);
        group.AddChild(header);
        return group;
    }

    private string BindingActionName(string id)
    {
        foreach (var action in GameBindings.Definitions)
            if (action.Id == id) return Bilingual(action.English, action.Chinese);
        return id;
    }

    private void RefreshBindingNames()
    {
        foreach (var (action, button) in _bindButtons)
        {
            if (!IsInstanceValid(button)) continue;
            bool listening = _bindingCapture == action;
            button.Text = listening ? Bilingual("Press a key…", "等待輸入…") : GameBindings.KeyLabel(action);
            StyleButton(button, new Color(listening ? "#6a4b2d" : "#342c22"));
        }
    }

    private void SetBindingStatus(string text, bool warning = false)
    {
        if (!IsInstanceValid(_bindingStatus)) return;
        _bindingStatus!.Text = text;
        _bindingStatus.AddThemeColorOverride("font_color", new Color(warning ? "#ebb0a5" : "#e6d8bb"));
    }

    private void ShowBindingInstructions()
    {
        if (IsInstanceValid(_cancelBindingButton)) _cancelBindingButton!.Hide();
        SetBindingStatus(Bilingual("Select a binding to change it.", "點選要修改的按鍵。"));
    }

    private void BeginBindingCapture(GameBindings.Definition action)
    {
        _bindingCapture = action.Id;
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        _cancelBindingButton!.Show();
        string name = Bilingual(action.English, action.Chinese);
        SetBindingStatus(action.MouseAllowed
            ? Bilingual($"Press a key or click a mouse button in this box for {name}. Esc cancels.",
                $"為「{name}」按一個鍵，或在此框內按滑鼠鍵。Esc 取消。")
            : Bilingual($"Press a key for {name}. Esc cancels.", $"為「{name}」按一個鍵。Esc 取消。"));
        RefreshBindingNames();
    }

    private void EndBindingCapture()
    {
        if (_bindingCapture is null) return;
        _bindingCapture = null;
        ShowBindingInstructions();
        RefreshBindingNames();
    }

    public override void _Input(InputEvent input)
    {
        if (_bindingCapture is not { } action || !_settingsOverlay.Visible) return;
        switch (input)
        {
            case InputEventKey { Pressed: true } key:
                GetViewport().SetInputAsHandled();
                if (key.Echo) return;
                if (key.PhysicalKeycode == Key.Escape || key.Keycode == Key.Escape)
                {
                    EndBindingCapture();
                    return;
                }
                break;
            case InputEventMouseButton { Pressed: true } mouse
                when _bindingWell!.GetGlobalRect().HasPoint(mouse.Position):
                GetViewport().SetInputAsHandled();
                break;
            default: return;
        }

        if (!GameBindings.TryBind(action, input, _preferences, out string? conflict))
        {
            SetBindingStatus(conflict is { Length: > 0 }
                ? Bilingual($"Already assigned to {BindingActionName(conflict)}. Try another key or press Esc.",
                    $"這個按鍵已用於「{BindingActionName(conflict)}」。請選其他按鍵，或按 Esc。")
                : Bilingual("That input is unavailable for this action. Try another key or press Esc.",
                    "此功能無法使用這個輸入。請選其他按鍵，或按 Esc。"), warning: true);
            return;
        }

        SaveSettings();
        EndBindingCapture();
        RefreshBindingHints();
        SetBindingStatus($"{BindingActionName(action)}  ·  {GameBindings.KeyLabel(action)}");
    }
}
