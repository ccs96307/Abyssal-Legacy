using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private static readonly string[] ArmorySlots = ["weapon", "offhand", "head", "chest", "hands", "feet", "amulet", "ring"];
    private static readonly int[] ArmoryFacingRows = [0, 1, 3, 2];
    private Control? _armoryPanel;
    private TextureRect _armoryPortrait = null!;
    private Label _armoryFacingLabel = null!;
    private int _armoryFacing;
    private VBoxContainer _armoryItems = null!;
    private ScrollContainer _armoryScroll = null!;
    private bool _armoryChinese;
    private readonly Dictionary<string, Button> _armoryTabs = new();
    private string _armorySlot = "weapon";
    private bool _armoryPausedBefore;

    private bool ArmoryOpen => _armoryPanel is { Visible: true };

    private void TravelToWorkshopArmory()
    {
        if (InWorkshop)
        {
            CloseSettings();
            OpenWorkshopArmory();
            return;
        }

        EnterWorkshop();
        _workshopSession?.OpenWorkshopArmory();
    }

    private void BuildWorkshopArmoryStation()
    {
        var station = WorkshopProp.Create("workbench", new Vector2(960, 513));
        station.Name = "WorkshopArmory";
        station.Solid = true;
        _worldRoot!.AddChild(station);
        RegisterWorkshopPoint(station, () => Bilingual("Armory", "武器庫"), () =>
        {
            station.Respond();
            OpenWorkshopArmory();
        }, 72f);
    }

    private void OpenWorkshopArmory()
    {
        if (!InWorkshop || _activeCharacter is null || ArmoryOpen) return;
        _armoryPausedBefore = GetTree().Paused;
        _combat?.SuppressAttackUntilRelease();
        GetTree().Paused = true;
        if (_armoryPanel is null || _armoryChinese != _traditionalChinese)
        {
            if (_armoryPanel is not null)
            {
                _root.RemoveChild(_armoryPanel);
                _armoryPanel.QueueFree();
                _armoryTabs.Clear();
            }
            _armoryChinese = _traditionalChinese;
            BuildWorkshopArmoryPanel();
        }
        _armoryPanel!.Show();
        RefreshWorkshopArmory();
    }

    private void CloseWorkshopArmory()
    {
        _armoryPanel?.Hide();
        _combat?.SuppressAttackUntilRelease();
        GetTree().Paused = _armoryPausedBefore;
    }

    private void BuildWorkshopArmoryPanel()
    {
        var backdrop = new ColorRect
        {
            Name = "ArmoryOverlay", AnchorRight = 1, AnchorBottom = 1, ZIndex = 4,
            Color = new Color("#070a0bc4"), MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _armoryPanel = backdrop;
        _root.AddChild(backdrop);
        var card = new Panel
        {
            AnchorLeft = .5f, AnchorRight = .5f, AnchorTop = .5f, AnchorBottom = .5f,
            OffsetLeft = -347, OffsetRight = 347, OffsetTop = -247, OffsetBottom = 247,
        };
        card.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#18201f"), new Color("#ae925f")));
        backdrop.AddChild(card);
        card.AddChild(new NinePatchRect
        {
            Texture = GD.Load<Texture2D>("res://Assets/Art/Interface/InventoryFramePixel.png"),
            AnchorRight = 1, AnchorBottom = 1, PatchMarginLeft = 14, PatchMarginTop = 14,
            PatchMarginRight = 14, PatchMarginBottom = 14, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var layout = new VBoxContainer
        {
            AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 20, OffsetRight = -20, OffsetTop = 18, OffsetBottom = -18,
        };
        layout.AddThemeConstantOverride("separation", 10);
        card.AddChild(layout);
        var header = new HBoxContainer();
        layout.AddChild(header);
        var title = Txt(Bilingual("WORKSHOP ARMORY", "測試武器庫"), 21, new Color("#f5d998"), true);
        title.Name = "ArmoryTitle";
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(title);
        var close = PixelClose("CloseArmory", CloseWorkshopArmory);
        close.CustomMinimumSize = new Vector2(34, 28);
        header.AddChild(close);
        layout.AddChild(Txt(Bilingual("Choose a slot and equip any item for free. Trial gear stays in the workshop.",
            "選擇部位後可免費試穿任一裝備。試裝只留在測試工坊。"), 12, new Color("#cbc3af")));

        var outfits = new HBoxContainer();
        outfits.AddThemeConstantOverride("separation", 6);
        layout.AddChild(outfits);
        foreach (var outfit in HeroOutfits.Collections)
        {
            var button = SettingsControl($"ArmoryOutfit_{outfit.Id}", Bilingual(outfit.Name, outfit.ChineseName),
                () => EquipWorkshopOutfit(outfit));
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            outfits.AddChild(button);
        }

        var columns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 12);
        layout.AddChild(columns);
        var tabs = new VBoxContainer { CustomMinimumSize = new Vector2(158, 0) };
        tabs.AddThemeConstantOverride("separation", 5);
        columns.AddChild(tabs);
        foreach (string slot in ArmorySlots)
        {
            var tab = SettingsControl($"ArmorySlot_{slot}", SlotTitle(slot), () =>
            {
                if (_armorySlot == slot) return;
                _armorySlot = slot;
                RefreshWorkshopArmory();
                _armoryScroll.ScrollVertical = 0;
            });
            tab.Icon = InventoryArt.SlotGlyph(slot);
            tab.AddThemeConstantOverride("icon_max_width", 24);
            tabs.AddChild(tab);
            _armoryTabs.Add(slot, tab);
        }

        var preview = new PanelContainer { CustomMinimumSize = new Vector2(181, 0) };
        preview.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#111b1b"), new Color("#6b634a"), 12));
        columns.AddChild(preview);
        var previewLayout = new VBoxContainer();
        preview.AddChild(previewLayout);
        var previewTitle = Txt(Bilingual("FITTING MIRROR", "試裝鏡"), 11, new Color("#ddc28a"), true);
        previewTitle.HorizontalAlignment = HorizontalAlignment.Center;
        previewLayout.AddChild(previewTitle);
        _armoryPortrait = new TextureRect
        {
            Name = "ArmoryPortrait", TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        previewLayout.AddChild(_armoryPortrait);
        var turn = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        previewLayout.AddChild(turn);
        var turnLeft = SettingsControl("ArmoryTurnLeft", "‹", () => TurnArmoryPreview(-1));
        turnLeft.CustomMinimumSize = new Vector2(28, 28);
        turn.AddChild(turnLeft);
        _armoryFacingLabel = Txt("", 10, new Color("#cbc3af"));
        _armoryFacingLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _armoryFacingLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        turn.AddChild(_armoryFacingLabel);
        var turnRight = SettingsControl("ArmoryTurnRight", "›", () => TurnArmoryPreview(1));
        turnRight.CustomMinimumSize = turnLeft.CustomMinimumSize;
        turn.AddChild(turnRight);
        _armoryScroll = new ScrollContainer
        {
            Name = "ArmoryStock", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        columns.AddChild(_armoryScroll);
        _armoryItems = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _armoryScroll.AddChild(_armoryItems);
        layout.AddChild(SettingsControl("TryArmoryLoadout", Bilingual("Return to the field with this loadout", "穿著這套裝備回到場地"),
            CloseWorkshopArmory));
    }

    private void RefreshWorkshopArmory()
    {
        if (_activeCharacter is null) return;
        var gear = _activeCharacter.Equipment;
        foreach (var outfit in HeroOutfits.Collections)
        {
            if (_armoryPanel?.FindChild($"ArmoryOutfit_{outfit.Id}", true, false) is not Button preset) continue;
            bool wearing = outfit.Pieces.All(piece => BaseItemName(gear.GetValueOrDefault(piece.Slot, "")) == piece.Name);
            StyleButton(preset, new Color(wearing ? "#315247" : "#272b25"));
        }
        foreach (var (slot, button) in _armoryTabs)
            StyleButton(button, new Color(slot == _armorySlot ? "#6b5132" : gear.ContainsKey(slot) ? "#283e37" : "#272b25"));
        RefreshArmoryPortrait();
        RemoveUiChildren(_armoryItems);
        _armoryItems.AddChild(SettingsControl("ArmoryUnequip", Bilingual("Remove equipped item", "卸下這個部位"),
            () => EquipWorkshopArmoryItem(null)));
        foreach (string item in MerchantStock.Select(entry => entry.Name).Where(item => EquipmentSlotFor(item) == _armorySlot))
        {
            bool equipped = gear.TryGetValue(_armorySlot, out var current) && BaseItemName(current) == item;
            var choice = SettingsControl($"Armory_{item.Replace(" ", "")}", equipped
                ? T(item) + Bilingual("  ·  Equipped", "  ·  已裝備") : T(item), () => EquipWorkshopArmoryItem(item));
            if (equipped) StyleButton(choice, new Color("#315247"));
            choice.Icon = InventoryArt.PackIcon(item);
            if (WeaponAffixes.GetWeaponBase(item)?.Hands == 2)
                choice.TooltipText = Bilingual("Two-handed · frees the off-hand slot", "雙手武器 · 裝備時會卸下副手");
            choice.Alignment = HorizontalAlignment.Left;
            choice.AddThemeConstantOverride("icon_max_width", 25);
            _armoryItems.AddChild(choice);
        }
    }

    private void TurnArmoryPreview(int step)
    {
        _armoryFacing = (_armoryFacing + step + 4) % 4;
        RefreshArmoryPortrait();
    }

    private void RefreshArmoryPortrait()
    {
        if (_playerCreatureAnimator is not { } animator) return;
        int row = ArmoryFacingRows[_armoryFacing];
        _armoryPortrait.Texture = animator.WardrobePortraitFor(row);
        _armoryPortrait.Material = animator.Sprite.Material;
        _armoryFacingLabel.Text = row switch
        {
            1 => Bilingual("Left", "左側"),
            2 => Bilingual("Right", "右側"),
            3 => Bilingual("Back", "背面"),
            _ => Bilingual("Front", "正面"),
        };
    }

    private void EquipWorkshopOutfit(HeroOutfit outfit)
    {
        if (!InWorkshop || _activeCharacter is null) return;
        var gear = _activeCharacter.Equipment;
        foreach (var piece in outfit.Pieces) gear[piece.Slot] = piece.Name;
        gear["weapon"] = outfit.Weapon;
        if (outfit.Offhand is { } offhand) gear["offhand"] = offhand;
        else gear.Remove("offhand");
        RefreshArmoryLoadout();
    }

    private void EquipWorkshopArmoryItem(string? item)
    {
        if (!InWorkshop || _activeCharacter is null) return;
        var gear = _activeCharacter.Equipment;
        if (item is null)
        {
            gear.Remove(_armorySlot);
        }
        else
        {
            if (_armorySlot == "weapon" && WeaponAffixes.GetWeaponBase(item)?.Hands == 2)
                gear.Remove("offhand");
            if (_armorySlot == "offhand" && WeaponAffixes.GetWeaponBase(BaseItemName(gear.GetValueOrDefault("weapon", "")))?.Hands == 2)
                gear.Remove("weapon");
            gear[_armorySlot] = item;
        }
        RefreshArmoryLoadout();
    }

    private void RefreshArmoryLoadout()
    {
        ApplyLoadoutAppearance();
        ApplyCharacterStats();
        RefreshInventoryPanel();
        UpdateHud();
        RefreshWorkshopArmory();
    }
}
