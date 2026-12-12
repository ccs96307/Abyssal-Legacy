using Godot;
using System;
using System.Collections.Generic;
using AbyssalLegacy.Art;

namespace AbyssalLegacy;

public partial class Main
{
    private static readonly Color InventorySandstone = InventoryVisuals.Ivory;
    private static readonly Color InventoryPatina = new("#c49c6d");
    private static readonly Color InventoryWell = InventoryVisuals.Recess;

    private enum BackpackFilter { All, Gear, Supplies }

    private BackpackFilter _backpackFilter;
    private readonly Dictionary<BackpackFilter, Button> _backpackFilterTabs = new();
    private readonly Dictionary<string, InventoryDragButton> _backpackItemButtons = new(StringComparer.Ordinal);
    private Label _inventoryGold = null!;
    private Button _inventoryDiscard = null!;
    private Control _equipmentShowcase = null!;
    private Control _portraitStage = null!;
    private Label _inventoryAttack = null!;
    private Label _inventoryDefense = null!;
    private Label _inventoryLife = null!;
    private static readonly string[] LeftSockets = ["head", "chest", "hands"];
    private static readonly string[] RightSockets = ["amulet", "ring", "feet"];

    private Panel BuildInventoryTopLevel()
    {
        var panel = new Panel
        {
            Name = "InventoryPanel", AnchorLeft = 1, AnchorRight = 1, AnchorBottom = 1,
            OffsetLeft = -538, OffsetTop = 10, OffsetRight = -18, OffsetBottom = -10,
            MouseFilter = Control.MouseFilterEnum.Stop, Theme = PixelTheme(),
        };
        panel.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#251f28"), InventoryVisuals.Brass, 5));
        panel.AddChild(new NinePatchRect
        {
            Name = "InventoryOrnament", Texture = GD.Load<Texture2D>("res://Assets/Art/Interface/InventoryFramePixel.png"),
            AnchorRight = 1, AnchorBottom = 1, PatchMarginLeft = 14, PatchMarginTop = 14,
            PatchMarginRight = 14, PatchMarginBottom = 14, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore, SelfModulate = new Color(1, .88f, .75f, .7f),
        });
        return panel;
    }

    private Panel BuildInventoryPanel()
    {
        var panel = BuildInventoryTopLevel();
        var margin = new MarginContainer
        {
            Name = "InventoryMargin", AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 16, OffsetTop = 10,
            OffsetRight = -16, OffsetBottom = -10, MouseFilter = Control.MouseFilterEnum.Stop,
        };
        panel.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        margin.AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 6);
        var heading = InventoryLabel("CHARACTER", 20, InventorySandstone);
        heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(heading);
        _inventoryBackpackTab = new Button { Name = "ShowBackpack", Text = "BACKPACK", TooltipText = "B", FocusMode = Control.FocusModeEnum.None, Icon = InventoryGlyphs.Get("backpack"), IconAlignment = HorizontalAlignment.Left };
        _inventoryBackpackTab.Pressed += () => SetInventoryView(true);
        header.AddChild(_inventoryBackpackTab);
        _inventoryAttributesTab = new Button { Name = "ShowAttributes", Text = "ATTRIBUTES", TooltipText = "I", FocusMode = Control.FocusModeEnum.None, Icon = InventoryGlyphs.Get("attributes"), IconAlignment = HorizontalAlignment.Left };
        _inventoryAttributesTab.Pressed += () => SetInventoryView(false);
        header.AddChild(_inventoryAttributesTab);
        var close = PixelClose("CloseInventory", CloseInventory);
        close.Icon = InventoryGlyphs.Get("close");
        header.AddChild(close);
        column.AddChild(header);

        _inventoryEquipmentView = new VBoxContainer { Name = "EquipmentColumn" };
        _attributePanel = new VBoxContainer { Name = "AttributePanel" };
        _attributePointsLabel = InventoryLabel("", 12, InventorySandstone);
        _attributePointsLabel.CustomMinimumSize = new Vector2(0, 24);
        _attributePanel.AddChild(_attributePointsLabel);
        _attributePanel.AddChild(Txt("Gain 5 points each level. Press F for Ember Pulse in the dungeon.", 9, new Color("#a8a99b")));
        AddAttributeRow("strength", "STRENGTH", "Melee power", "#d98268");
        AddAttributeRow("dexterity", "DEXTERITY", "Critical chance · Dodge cost", "#89c8ae");
        AddAttributeRow("vitality", "VITALITY", "Maximum health · Stamina", "#c98675");
        AddAttributeRow("energy", "ENERGY", "Maximum mana · Ember Pulse", "#82b8d3");
        _inventoryEquipmentView.AddChild(_attributePanel);
        var showcase = new HBoxContainer { Name = "EquipmentShowcase" };
        showcase.AddThemeConstantOverride("separation", 5);
        showcase.AddChild(BuildInventoryStatRail());
        showcase.AddChild(BuildInventoryPaperdoll());
        _equipmentShowcase = showcase;
        _inventoryEquipmentView.AddChild(showcase);
        column.AddChild(_inventoryEquipmentView);
        column.AddChild(BuildBackpackView());

        BuildWeaponCard(panel);
        SetInventoryView(_backpackView);
        return panel;
    }

    private Control BuildInventoryStatRail()
    {
        var panel = new PanelContainer
        {
            Name = "EquipmentStatsRail", CustomMinimumSize = new Vector2(119, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        panel.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#27212a"), InventoryVisuals.Brass.Darkened(.34f), 6));
        var list = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        list.AddThemeConstantOverride("separation", 4);
        panel.AddChild(list);
        _inventorySummary = InventoryLabel("", 12, InventorySandstone);
        _inventorySummary.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        list.AddChild(_inventorySummary);
        _inventoryAttack = AddInventoryStat(list, "ATTACK", "attack");
        _inventoryDefense = AddInventoryStat(list, "DAMAGE REDUCTION", "armor");
        _inventoryLife = AddInventoryStat(list, "Health", "life");
        _inventoryAttributes = InventoryLabel("", 9, new Color("#c1aba0"));
        list.AddChild(_inventoryAttributes);
        return panel;
    }

    private Label AddInventoryStat(VBoxContainer list, string caption, string icon)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 38) };
        row.AddThemeConstantOverride("separation", 5);
        list.AddChild(row);
        row.AddChild(new TextureRect
        {
            Texture = InventoryGlyphs.Get(icon), CustomMinimumSize = new Vector2(19, 19),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Modulate = new Color("#ddba83"),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var stat = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        stat.AddThemeConstantOverride("separation", 0);
        row.AddChild(stat);
        var label = Txt(caption, 9, new Color("#d0aaa1"));
        stat.AddChild(label);
        var value = InventoryLabel("", 15, new Color("#f6ecd8"));
        stat.AddChild(value);
        return value;
    }

    private static TextureRect GlyphStamp(string name, float size) => new()
    {
        Texture = InventoryGlyphs.Get(name), CustomMinimumSize = new Vector2(size, size),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private Control BuildInventoryPaperdoll()
    {
        _paperdoll = new Control { Name = "Paperdoll", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _paperdoll.AddChild(new TextureRect
        {
            Name = "ArmoryBackdrop", Texture = InventoryVisuals.Armory(),
            AnchorRight = 1, AnchorBottom = 1, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        _portraitStage = new Control
        {
            Name = "PortraitStage", AnchorLeft = .5f, AnchorRight = .5f, AnchorBottom = 1,
            OffsetLeft = -81, OffsetRight = 81, OffsetTop = 3, OffsetBottom = -48,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _paperdoll.AddChild(_portraitStage);
        var lpcIdle = GD.Load<Texture2D>("res://Assets/Art/SwordReference/lpc_idle.png");
        _portraitStage.AddChild(new TextureRect
        {
            Name = "HeroPaperdoll", Texture = new AtlasTexture { Atlas = lpcIdle, Region = new Rect2(49, 47, 30, 47), FilterClip = true },
            AnchorRight = 1, AnchorBottom = 1,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore,
        });

        foreach (string slot in LeftSockets) AddPaperdollSocket(slot);
        foreach (string slot in RightSockets) AddPaperdollSocket(slot);
        AddPaperdollSocket("weapon");
        AddPaperdollSocket("offhand");
        LayoutPaperdoll(compact: true);
        return _paperdoll;
    }

    private void AddPaperdollSocket(string slot)
    {
        var socket = new InventoryDragButton
        {
            Name = "Slot_" + slot, ClipText = true, Icon = InventoryArt.SlotGlyph(slot), ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Center,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, TooltipText = SlotTitle(slot),
            FocusMode = Control.FocusModeEnum.None,
        };
        StyleInventoryItem(socket, Colors.Transparent);
        socket.Pressed += () => ClickEquipmentSlot(slot);
        socket.AcceptsDrop = data => data.VariantType == Variant.Type.String && EquipmentSlotFor((string)data) == slot;
        socket.Dropped = data => EquipDraggedItem((string)data, slot);
        socket.DragData = () => _activeCharacter?.Equipment.ContainsKey(slot) == true ? Variant.From("equipment:" + slot) : default;
        socket.DragIconSize = () => socket.Size - Vector2.One * 6;
        WatchInventoryHover(socket, () => _activeCharacter?.Equipment.GetValueOrDefault(slot));
        _equipmentButtons.Add(slot, socket);
        _paperdoll.AddChild(socket);

    }

    private Control BuildBackpackView()
    {
        var bag = new VBoxContainer { Name = "BackpackColumn", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        bag.AddThemeConstantOverride("separation", 4);
        _inventoryBackpackView = bag;
        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 4);
        var title = InventoryLabel("INVENTORY", 15, InventorySandstone);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        heading.AddChild(title);
        AddBackpackFilter(heading, BackpackFilter.All, "ALL ITEMS", "all");
        AddBackpackFilter(heading, BackpackFilter.Gear, "EQUIPMENT", "gear");
        AddBackpackFilter(heading, BackpackFilter.Supplies, "SUPPLIES", "supplies");
        bag.AddChild(heading);

        var board = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        board.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#140f16"), InventoryVisuals.Brass.Darkened(.25f), 4));
        var scroll = new ScrollContainer
        {
            Name = "InventoryScroll", CustomMinimumSize = new Vector2(446, 174),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _inventoryGrid = new InventoryDropTarget
        {
            Name = "InventoryGrid", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ProcessMode = Node.ProcessModeEnum.Always,
            AcceptsDrop = (point, data) => FindBackpackDrop(point, data).HasValue, Dropped = DropOnBackpack,
            PreviewDrop = PreviewBackpackDrop, IsInsideDropViewport = point => scroll.GetGlobalRect().HasPoint(point),
        };
        _inventoryGrid.MouseExited += _inventoryGrid.ClearPreview;
        scroll.MouseExited += _inventoryGrid.ClearPreview;
        scroll.AddChild(_inventoryGrid);
        board.AddChild(scroll);
        bag.AddChild(board);

        var footer = new HBoxContainer { CustomMinimumSize = new Vector2(0, 24) };
        footer.AddThemeConstantOverride("separation", 12);
        _inventoryGold = InventoryLabel("", 12, InventorySandstone);
        _inventoryGold.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        footer.AddChild(GlyphStamp("currency", 15));
        footer.AddChild(_inventoryGold);
        _inventoryCapacityLabel = InventoryLabel("0 / 40", 10, InventorySandstone);
        _inventoryCapacityLabel.TooltipText = T("BAG CAPACITY");
        footer.AddChild(GlyphStamp("capacity", 13));
        footer.AddChild(_inventoryCapacityLabel);
        _inventoryDiscard = new Button
        {
            Name = "DiscardItem", Text = "DISCARD", FocusMode = Control.FocusModeEnum.None,
            TooltipText = T("DISCARD SELECTED"), CustomMinimumSize = new Vector2(76, 23),
            Icon = InventoryGlyphs.Get("discard"), IconAlignment = HorizontalAlignment.Left,
        };
        StyleButton(_inventoryDiscard, new Color("#493333"));
        _inventoryDiscard.AddThemeFontSizeOverride("font_size", 10);
        _inventoryDiscard.Pressed += DiscardSelectedItem;
        footer.AddChild(_inventoryDiscard);
        bag.AddChild(footer);

        _inventorySelection = InventoryLabel("", 10, new Color("#b2bdb5"));
        _inventorySelection.Name = "SelectionInfo";
        _inventorySelection.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _inventorySelection.CustomMinimumSize = new Vector2(0, 14);
        bag.AddChild(_inventorySelection);
        UpdateInventoryHint();
        return bag;
    }

    private Label InventoryLabel(string text, int fontSize, Color color)
    {
        var label = Txt(text, fontSize, color);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        return label;
    }

    private void AddBackpackFilter(HBoxContainer heading, BackpackFilter category, string text, string glyph)
    {
        var button = new Button
        {
            Name = "BackpackFilter" + category, Text = text, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(71, 22),
            Icon = InventoryGlyphs.Get(glyph), IconAlignment = HorizontalAlignment.Left,
        };
        _backpackFilterTabs.Add(category, button);
        StyleInventoryTab(button, category == _backpackFilter);
        button.Pressed += () =>
        {
            if (_backpackFilter == category) return;
            if (GetViewport().GuiIsDragging()) GetViewport().GuiCancelDrag();
            _backpackFilter = category;
            if (_selectedPackItem is { } item && !MatchesBackpackFilter(item)) _selectedPackItem = null;
            UpdateBackpackFilter();
            UpdateInventoryHint();
            ShowWeaponCard(_selectedPackItem);
        };
        heading.AddChild(button);
    }

    private bool MatchesBackpackFilter(string item) =>
        _backpackFilter == BackpackFilter.All || (_backpackFilter == BackpackFilter.Gear) == (EquipmentSlotFor(item) is not null);

    private void UpdateBackpackFilter()
    {
        foreach (var (filter, button) in _backpackFilterTabs) StyleInventoryTab(button, filter == _backpackFilter);
        foreach (var (item, button) in _backpackItemButtons)
        {
            bool matches = MatchesBackpackFilter(item);
            StyleInventoryItem(button, RarityColorForItem(item), item == _selectedPackItem);
            button.TooltipText = $"{ItemLabel(item)} ×{CountItem(item)} · {ItemRarityLabel(item)}";
            // Leave a ghost of filtered items so reserved cells still read as occupied.
            button.Modulate = matches ? Colors.White : new Color(1, 1, 1, .24f);
            button.MouseFilter = matches ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore;
        }
        _inventoryDiscard.Disabled = _selectedPackItem is null || _activeCharacter?.Inventory.Contains(_selectedPackItem) != true;
    }

    private void StyleInventoryTab(Button button, bool active)
    {
        button.Text = T(button.Text);
        button.AddThemeFontSizeOverride("font_size", 10);
        button.AddThemeColorOverride("font_color", active ? InventorySandstone : new Color("#c7b1a9"));
        StyleInventorySocket(button, active ? new Color("#52372d") : InventoryWell, active ? InventoryPatina : new Color("#615049"));
    }

    private void SetInventoryRarityMark(Button button, string item)
    {
        int rank = ItemRarityRank(item);
        var marks = button.GetNodeOrNull<HBoxContainer>("RarityMarks");
        if (marks is not null) { button.RemoveChild(marks); marks.QueueFree(); }
        if (rank == 0) return;
        marks = new HBoxContainer
        {
            Name = "RarityMarks", Position = new Vector2(5, 4),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        marks.AddThemeConstantOverride("separation", 2);
        for (int mark = 0; mark < rank; mark++)
            marks.AddChild(new ColorRect
            {
                Color = RarityColorForItem(item), CustomMinimumSize = new Vector2(3, 5),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        button.AddChild(marks);
    }

    private static void StyleInventoryItem(Button button, Color rarity, bool selected = false)
    {
        button.AddThemeStyleboxOverride("normal", InventoryVisuals.Well(rarity, selected));
        button.AddThemeStyleboxOverride("hover", InventoryVisuals.Well(rarity, emphasized: true));
        button.AddThemeStyleboxOverride("pressed", InventoryVisuals.Well(rarity, emphasized: true));
        button.AddThemeStyleboxOverride("hover_pressed", InventoryVisuals.Well(rarity, emphasized: true));
    }

    private void LayoutPaperdoll(bool compact)
    {
        int height = compact ? 198 : 234;
        int side = compact ? 43 : 49;
        int stride = side + 4;
        _paperdoll.CustomMinimumSize = new Vector2(0, height);
        _portraitStage.OffsetBottom = -side - 8;
        for (int row = 0; row < LeftSockets.Length; row++)
        {
            PlaceSocket(LeftSockets[row], .15f, 0, 9 + row * stride, side);
            PlaceSocket(RightSockets[row], .85f, 0, 9 + row * stride, side);
        }
        PlaceSocket("weapon", .5f, -side / 2f - 3, height - side - 5, side);
        PlaceSocket("offhand", .5f, side / 2f + 3, height - side - 5, side);
    }

    private void PlaceSocket(string slot, float anchor, float x, int y, int side)
    {
        var button = _equipmentButtons[slot];
        button.AnchorLeft = anchor;
        button.AnchorRight = anchor;
        button.OffsetLeft = x - side / 2f;
        button.OffsetRight = x + side / 2f;
        button.OffsetTop = y;
        button.OffsetBottom = y + side;
    }

    private void ResizeInventoryPanel()
    {
        if (_inventoryPanel is null || !IsInstanceValid(_inventoryPanel)) return;
        if (_campaignCamera is { } camera && IsInstanceValid(camera))
            ApplyCampaignCameraBounds(camera, _campaignCameraBounds);
        Vector2 viewport = GetViewportRect().Size;
        _inventoryPanel.OffsetLeft = -Math.Min(538f, viewport.X - 12f);
        LayoutPaperdoll(viewport.Y < 610);
        if (_weaponCard?.Visible == true) CallDeferred(MethodName.FitWeaponCard);
    }
}
