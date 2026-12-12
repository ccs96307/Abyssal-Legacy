using Godot;
using System;
using System.Collections.Generic;
using AbyssalLegacy.Art;

namespace AbyssalLegacy;

public partial class Main
{
    private static readonly Color InventorySandstone = new("#e6c690");
    private static readonly Color InventoryPatina = new("#85b8a7");
    private static readonly Color InventoryWell = new("#121d22");

    private enum BackpackFilter { All, Gear, Supplies }

    private BackpackFilter _backpackFilter;
    private readonly Dictionary<BackpackFilter, Button> _backpackFilterTabs = new();
    private readonly Dictionary<string, InventoryDragButton> _backpackItemButtons = new(StringComparer.Ordinal);
    private Label _inventoryGold = null!;
    private Button _inventoryDiscard = null!;
    private readonly Dictionary<string, Label> _socketCaptions = new(StringComparer.Ordinal);
    private static readonly string[] LeftSockets = ["head", "chest", "hands", "weapon"];
    private static readonly string[] RightSockets = ["amulet", "ring", "feet", "offhand"];

    private Panel BuildInventoryTopLevel()
    {
        var panel = new Panel
        {
            Name = "InventoryPanel", AnchorLeft = 1, AnchorRight = 1, AnchorBottom = 1,
            OffsetLeft = -538, OffsetTop = 10, OffsetRight = -18, OffsetBottom = -10,
            MouseFilter = Control.MouseFilterEnum.Stop, Theme = PixelTheme(),
        };
        panel.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#1a282c"), new Color("#ad9061"), 5));
        panel.AddChild(new NinePatchRect
        {
            Name = "InventoryOrnament", Texture = GD.Load<Texture2D>("res://Assets/Art/Interface/InventoryFramePixel.png"),
            AnchorRight = 1, AnchorBottom = 1, PatchMarginLeft = 14, PatchMarginTop = 14,
            PatchMarginRight = 14, PatchMarginBottom = 14, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore, SelfModulate = new Color(1, 1, 1, .39f),
        });
        return panel;
    }

    private Panel BuildInventoryPanel()
    {
        var panel = BuildInventoryTopLevel();
        var margin = new MarginContainer
        {
            Name = "InventoryMargin", AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 17, OffsetTop = 10,
            OffsetRight = -17, OffsetBottom = -10, MouseFilter = Control.MouseFilterEnum.Stop,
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
        _inventoryBackpackTab = new Button { Name = "ShowBackpack", Text = "BACKPACK", TooltipText = "B", FocusMode = Control.FocusModeEnum.None };
        _inventoryBackpackTab.Pressed += () => SetInventoryView(true);
        header.AddChild(_inventoryBackpackTab);
        _inventoryAttributesTab = new Button { Name = "ShowAttributes", Text = "ATTRIBUTES", TooltipText = "I", FocusMode = Control.FocusModeEnum.None };
        _inventoryAttributesTab.Pressed += () => SetInventoryView(false);
        header.AddChild(_inventoryAttributesTab);
        header.AddChild(PixelClose("CloseInventory", CloseInventory));
        column.AddChild(header);

        var identity = new HBoxContainer { CustomMinimumSize = new Vector2(0, 24) };
        _inventorySummary = InventoryLabel("", 13, new Color("#f3ead6"));
        _inventorySummary.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _inventorySummary.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        identity.AddChild(_inventorySummary);
        _inventoryAttributes = InventoryLabel("", 10, InventoryPatina);
        identity.AddChild(_inventoryAttributes);
        column.AddChild(identity);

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
        _inventoryEquipmentView.AddChild(BuildInventoryPaperdoll());
        column.AddChild(_inventoryEquipmentView);
        column.AddChild(BuildBackpackView());

        BuildWeaponCard(panel);
        SetInventoryView(_backpackView);
        return panel;
    }

    private Control BuildInventoryPaperdoll()
    {
        _paperdoll = new Control { Name = "Paperdoll", CustomMinimumSize = new Vector2(0, 146) };
        var equipmentCanvas = new Panel
        {
            Name = "EquipmentCanvas", AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        equipmentCanvas.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#202d30"), new Color("#657669")));
        _paperdoll.AddChild(equipmentCanvas);
        var portraitWell = new Panel
        {
            Name = "DollSilhouette", AnchorLeft = .5f, AnchorRight = .5f, AnchorBottom = 1,
            OffsetLeft = -73, OffsetRight = 73, OffsetTop = 6, OffsetBottom = -6, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        portraitWell.AddThemeStyleboxOverride("panel", PixelUi.Frame(InventoryWell, new Color("#657466")));
        portraitWell.ClipContents = true;
        var portraitStone = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Assets/Art/Interface/InventoryStone.png"),
            AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 2, OffsetRight = -2, OffsetTop = 2, OffsetBottom = -2,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = new Color(.61f, .77f, .71f, .44f), MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        portraitWell.AddChild(portraitStone);
        var baseRule = new ColorRect
        {
            Color = InventoryPatina.Darkened(.56f), AnchorLeft = .12f, AnchorRight = .88f,
            AnchorTop = 1, AnchorBottom = 1, OffsetTop = -14, OffsetBottom = -13,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        portraitWell.AddChild(baseRule);
        _paperdoll.AddChild(portraitWell);

        var lpcIdle = GD.Load<Texture2D>("res://Assets/Art/SwordReference/lpc_idle.png");
        _paperdoll.AddChild(new TextureRect
        {
            Name = "HeroPaperdoll", Texture = new AtlasTexture { Atlas = lpcIdle, Region = new Rect2(49, 47, 30, 47), FilterClip = true },
            AnchorLeft = .5f, AnchorRight = .5f, AnchorBottom = 1,
            OffsetLeft = -64, OffsetRight = 64, OffsetTop = 8, OffsetBottom = -8,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore,
        });

        foreach (string slot in LeftSockets) AddPaperdollSocket(slot);
        foreach (string slot in RightSockets) AddPaperdollSocket(slot);
        LayoutPaperdoll(compact: true);
        return _paperdoll;
    }

    private void AddPaperdollSocket(string slot)
    {
        var socket = new InventoryDragButton
        {
            Name = "Slot_" + slot, ClipText = true, Icon = InventoryArt.Slot(slot), ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Center,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, TooltipText = SlotTitle(slot),
            FocusMode = Control.FocusModeEnum.None,
        };
        StyleInventorySocket(socket, InventoryWell, InventoryPatina.Darkened(.48f));
        socket.Pressed += () => ClickEquipmentSlot(slot);
        socket.AcceptsDrop = data => data.VariantType == Variant.Type.String && EquipmentSlotFor((string)data) == slot;
        socket.Dropped = data => EquipDraggedItem((string)data, slot);
        socket.DragData = () => _activeCharacter?.Equipment.ContainsKey(slot) == true ? Variant.From("equipment:" + slot) : default;
        socket.DragIconSize = () => socket.Size - Vector2.One * 6;
        WatchInventoryHover(socket, () => _activeCharacter?.Equipment.GetValueOrDefault(slot));
        _equipmentButtons.Add(slot, socket);
        _paperdoll.AddChild(socket);
        var caption = InventoryLabel(SlotTitle(slot), 11, new Color("#d1d8c8"));
        _socketCaptions.Add(slot, caption);
        _paperdoll.AddChild(caption);
    }

    private Control BuildBackpackView()
    {
        var bag = new VBoxContainer { Name = "BackpackColumn", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        bag.AddThemeConstantOverride("separation", 4);
        _inventoryBackpackView = bag;
        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 4);
        var title = InventoryLabel("INVENTORY", 13, InventorySandstone);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        heading.AddChild(title);
        AddBackpackFilter(heading, BackpackFilter.All, "ALL ITEMS");
        AddBackpackFilter(heading, BackpackFilter.Gear, "EQUIPMENT");
        AddBackpackFilter(heading, BackpackFilter.Supplies, "SUPPLIES");
        bag.AddChild(heading);

        var board = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        board.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#162227"), new Color("#657669"), 4));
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
        _inventoryGold = InventoryLabel("", 11, InventorySandstone);
        _inventoryGold.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        footer.AddChild(_inventoryGold);
        _inventoryCapacityLabel = InventoryLabel("0 / 40", 10, InventorySandstone);
        _inventoryCapacityLabel.TooltipText = T("BAG CAPACITY");
        footer.AddChild(_inventoryCapacityLabel);
        _inventoryDiscard = new Button
        {
            Name = "DiscardItem", Text = "DISCARD", FocusMode = Control.FocusModeEnum.None,
            TooltipText = T("DISCARD SELECTED"), CustomMinimumSize = new Vector2(76, 23),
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

    private void AddBackpackFilter(HBoxContainer heading, BackpackFilter category, string text)
    {
        var button = new Button
        {
            Name = "BackpackFilter" + category, Text = text, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(71, 22),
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
            Color rarity = RarityColorForItem(item);
            StyleInventorySocket(button, InventoryWell.Lerp(rarity, .18f), item == _selectedPackItem ? InventorySandstone : rarity);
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
        button.AddThemeColorOverride("font_color", active ? new Color("#dbefdd") : new Color("#b4c3bb"));
        StyleInventorySocket(button, active ? new Color("#304b48") : InventoryWell, active ? InventoryPatina : new Color("#53625a"));
    }

    private void LayoutPaperdoll(bool compact)
    {
        int stride = compact ? 40 : 48;
        int socketHeight = compact ? 36 : 42;
        int socketWidth = compact ? 48 : 54;
        int top = compact ? 7 : 10;
        _paperdoll.CustomMinimumSize = new Vector2(0, top * 2 + stride * 3 + socketHeight);
        for (int row = 0; row < LeftSockets.Length; row++)
        {
            PlaceSocket(LeftSockets[row], .28f, true, top + row * stride, socketWidth, socketHeight);
            PlaceSocket(RightSockets[row], .72f, false, top + row * stride, socketWidth, socketHeight);
        }
    }

    private void PlaceSocket(string slot, float anchor, bool left, int y, int width, int height)
    {
        var button = _equipmentButtons[slot];
        button.AnchorLeft = anchor;
        button.AnchorRight = anchor;
        button.OffsetLeft = -width / 2f;
        button.OffsetRight = width / 2f;
        button.OffsetTop = y;
        button.OffsetBottom = y + height;
        var caption = _socketCaptions[slot];
        caption.AnchorLeft = left ? 0 : anchor;
        caption.AnchorRight = left ? anchor : 1;
        caption.OffsetLeft = left ? 8 : width / 2f + 8;
        caption.OffsetRight = left ? -width / 2f - 8 : -8;
        caption.OffsetTop = y;
        caption.OffsetBottom = y + height;
        caption.HorizontalAlignment = left ? HorizontalAlignment.Right : HorizontalAlignment.Left;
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
