using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

/// <summary>Compact, pixel-styled catalog and tool rail for creative town editing.</summary>
public partial class CreativeTownHud : Control
{
    public event Action<string>? AssetPicked;
    public event Action? ModeToggled;
    public event Action? RotateRequested;
    public event Action? RemoveRequested;
    public event Action? FillRoomRequested;
    public event Action? ExitRequested;
    public event Action<float>? ZoomRequested;
    public event Action<string?>? ResidentRequested;
    public event Action? UnlinkResidenceRequested;
    public event Action? CloseResidenceRequested;

    private static readonly string[] CategoryOrder =
        ["Roads", "Homes", "Interiors", "Professions", "Plaza", "Farms", "Garden", "Walls"];

    private static readonly Color Brass = new("#bd9a60");
    private static readonly Color Focus = new("#f0ce8b");
    private static readonly Color Slate = new("#121a1e");
    private static readonly Color SlateRaised = new("#202a2e");

    private readonly List<CreativeTownAsset> _assets = new();
    private readonly Dictionary<string, Button> _categoryButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Button> _assetButtons = new(StringComparer.Ordinal);
    private readonly List<Node> _ownedNodes = new();

    private PanelContainer? _dock;
    private PanelContainer? _residence;
    private PanelContainer? _budgetFrame;
    private Label? _budgetLabel;
    private Label? _townClock;
    private Control? _categoryStrip;
    private Control? _workspace;
    private Button? _buildButton;
    private Control? _catalogContent;
    private Label? _statusLabel;
    private Label? _selectedLabel;
    private Label? _zoomLabel;
    private Button? _modeButton;
    private Button? _removeButton;
    private string _activeCategory = "Roads";
    private string? _selectedAssetId;
    private string _selectedTitle = "";
    private bool _chinese;
    private bool _building = true;
    private bool _removing;
    private float _zoom = 1f;

    /// <summary>Rebuild the self-contained HUD from the creative-town catalog.</summary>
    public void Build(IReadOnlyList<CreativeTownAsset> assets, bool chinese)
    {
        _chinese = chinese;
        _assets.Clear();
        _assets.AddRange(assets);
        _activeCategory = CategoryOrder.FirstOrDefault(category => HasCategory(category)) ?? "Roads";
        _selectedAssetId = null;
        _selectedTitle = "";

        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        _categoryButtons.Clear();
        _assetButtons.Clear();
        _ownedNodes.Clear();

        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Pass;
        ProcessMode = ProcessModeEnum.Always;

        var dock = _dock = new PanelContainer
        {
            Name = "CreativeTownDock",
            AnchorLeft = 0.018f,
            AnchorTop = 1,
            AnchorRight = 0.982f,
            AnchorBottom = 1,
            OffsetTop = -264,
            OffsetBottom = -14,
            MouseFilter = MouseFilterEnum.Stop,
            Theme = HudTheme(),
        };
        dock.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#11171a"), Brass, 5));
        AddChild(dock);
        _ownedNodes.Add(dock);

        var margin = new MarginContainer
        {
            Name = "DockMargin",
            AnchorRight = 1,
            AnchorBottom = 1,
            OffsetLeft = 12,
            OffsetTop = 8,
            OffsetRight = -12,
            OffsetBottom = -8,
            MouseFilter = MouseFilterEnum.Stop,
        };
        dock.AddChild(margin);

        var root = new VBoxContainer
        {
            Name = "DockContent",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Theme = HudTheme(),
        };
        margin.AddChild(root);

        var header = new HBoxContainer { Name = "TownHeader", CustomMinimumSize = new Vector2(0, 30) };
        var title = MakeLabel(_chinese ? "聚落設計台" : "TOWN DESIGNER", 15, Focus, true);
        title.CustomMinimumSize = new Vector2(172, 0);
        header.AddChild(title);
        _statusLabel = MakeLabel(_chinese ? "選擇建造項目" : "Choose a piece to place", 10, new Color("#bac5c3"));
        _statusLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _statusLabel.ClipText = true;
        header.AddChild(_statusLabel);
        _buildButton = MakeButton(_chinese ? "建造 · TAB" : "BUILD · TAB", new Vector2(118, 28), new Color("#39452f"));
        _buildButton.Name = "ReturnToBuild";
        _buildButton.Pressed += () => ModeToggled?.Invoke();
        header.AddChild(_buildButton);
        var exit = MakeButton(_chinese ? "返回" : "RETURN", new Vector2(94, 28), new Color("#45362d"));
        exit.Name = "ReturnToTown";
        exit.Pressed += () => ExitRequested?.Invoke();
        header.AddChild(exit);
        root.AddChild(header);

        var categoryStrip = new HBoxContainer { Name = "CreativeTownCategories", CustomMinimumSize = new Vector2(0, 32) };
        foreach (string category in CategoryOrder.Where(HasCategory))
        {
            var categoryButton = MakeButton(CategoryName(category), new Vector2(94, 29), new Color("#202a2e"));
            categoryButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            categoryButton.Name = "Category_" + category;
            categoryButton.Pressed += () => SelectCategory(category);
            categoryStrip.AddChild(categoryButton);
            _categoryButtons[category] = categoryButton;
        }
        root.AddChild(categoryStrip);
        _categoryStrip = categoryStrip;

        var workspace = new HBoxContainer
        {
            Name = "CatalogWorkspace",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        root.AddChild(workspace);
        _workspace = workspace;

        var scroll = new ScrollContainer
        {
            Name = "CreativeTownCatalogScroll",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            Theme = HudTheme(),
            MouseFilter = MouseFilterEnum.Stop,
        };
        workspace.AddChild(scroll);

        _catalogContent = new HFlowContainer
        {
            Name = "CreativeTownCatalog",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            Theme = HudTheme(),
        };
        scroll.AddChild(_catalogContent);

        var divider = new ColorRect
        {
            Color = new Color("#65553a"),
            CustomMinimumSize = new Vector2(1, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        workspace.AddChild(divider);

        var toolRail = new VBoxContainer
        {
            Name = "CreativeTownTools",
            CustomMinimumSize = new Vector2(208, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Theme = HudTheme(),
        };
        workspace.AddChild(toolRail);
        AddToolRail(toolRail);

        AddTownClock();
        AddBudget();
        RefreshCategoryButtons();
        RefreshCatalog();
        SetZoom(_zoom);
        UpdateStatus(_chinese ? "選擇建造項目" : "Choose a piece to place", _selectedTitle, true, false);
    }

    private void AddBudget()
    {
        _budgetFrame = new PanelContainer
        {
            Name = "CreativeTownBudget", OffsetLeft = 18, OffsetRight = 343,
            OffsetTop = 12, OffsetBottom = 43, MouseFilter = MouseFilterEnum.Ignore,
        };
        _budgetFrame.AddThemeStyleboxOverride("panel", PixelUi.Frame(Slate, Brass, 3));
        _budgetLabel = MakeLabel("", 11, Focus, true);
        _budgetLabel.Name = "BudgetBalance";
        _budgetFrame.AddChild(_budgetLabel);
        AddChild(_budgetFrame);
    }

    internal void SetBudget(CreativeTownBuildCost amount)
    {
        if (_budgetLabel is null) return;
        string caption = _chinese
            ? $"木材 {amount.Wood:N0}   石材 {amount.Stone:N0}   金幣 {amount.Gold:N0}"
            : $"Wood {amount.Wood:N0}   Stone {amount.Stone:N0}   Gold {amount.Gold:N0}";
        if (_budgetLabel.Text != caption) _budgetLabel.Text = caption;
    }

    private string PriceLabel(CreativeTownBuildCost cost)
    {
        var parts = new List<string>(3);
        if (cost.Wood > 0) parts.Add(_chinese ? $"木{cost.Wood}" : $"W{cost.Wood}");
        if (cost.Stone > 0) parts.Add(_chinese ? $"石{cost.Stone}" : $"S{cost.Stone}");
        if (cost.Gold > 0) parts.Add(_chinese ? $"金{cost.Gold}" : $"G{cost.Gold}");
        return parts.Count == 0 ? (_chinese ? "免費" : "FREE") : string.Join(" ", parts);
    }

    private void AddTownClock()
    {
        var frame = new PanelContainer
        {
            Name = "CreativeTownClock", AnchorLeft = 1, AnchorRight = 1,
            OffsetLeft = -202, OffsetRight = -18, OffsetTop = 12, OffsetBottom = 43,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddThemeStyleboxOverride("panel", PixelUi.Frame(Slate, Brass, 3));
        _townClock = MakeLabel("", 12, Focus, true);
        frame.AddChild(_townClock);
        AddChild(frame);
    }

    internal void SetTownClock(int day, double hours, bool night)
    {
        if (_townClock is null) return;
        int minutes = (int)(hours * 60);
        string period = night ? (_chinese ? "夜晚" : "Night") : (_chinese ? "白晝" : "Day");
        string date = _chinese ? $"第 {day} 天" : $"Day {day}";
        string caption = $"{date}  ·  {minutes / 60:00}:{minutes % 60:00}  ·  {period}";
        if (_townClock.Text != caption) _townClock.Text = caption;
    }

    internal void ShowResidence(string status, string? selectedId, bool assignable, bool linked,
        IReadOnlyList<(string Id, string English, string Chinese)> residents)
    {
        CloseResidence();
        _residence = new PanelContainer
        {
            Name = "TownResidencePanel", AnchorLeft = 1, AnchorRight = 1,
            OffsetLeft = -265, OffsetRight = -18, OffsetTop = 48,
            MouseFilter = MouseFilterEnum.Stop,
            Theme = HudTheme(),
        };
        _residence.AddThemeStyleboxOverride("panel", PixelUi.Frame(Slate, Brass, 5));

        var column = new VBoxContainer();
        _residence.AddChild(column);
        var header = new HBoxContainer();
        var heading = MakeLabel(_chinese ? "門牌與住戶" : "HOUSE SIGN", 14, Focus);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(heading);
        var close = MakeButton("×", new Vector2(28, 25), SlateRaised);
        close.Name = "ResidenceClose";
        close.Pressed += () => CloseResidenceRequested?.Invoke();
        header.AddChild(close);
        column.AddChild(header);

        var detail = MakeLabel(status, 10, new Color("#d3d7cb"));
        detail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        detail.CustomMinimumSize = new Vector2(0, 25);
        column.AddChild(detail);

        if (assignable)
        {
            foreach (var (id, english, chinese) in residents)
            {
                bool selected = id == selectedId;
                string label = _chinese ? chinese : english;
                var resident = MakeButton(selected ? label + (_chinese ? " · 已入住" : " · Assigned") : label,
                    new Vector2(0, 27), selected ? new Color("#3c583e") : SlateRaised);
                resident.Name = "Assign_" + id;
                resident.Disabled = selected;
                resident.Pressed += () => ResidentRequested?.Invoke(id);
                column.AddChild(resident);
            }
        }
        if (linked)
        {
            var actions = new HBoxContainer();
            if (selectedId is not null)
            {
                var vacate = MakeButton(_chinese ? "清除住戶" : "VACATE", new Vector2(93, 25), SlateRaised);
                vacate.Name = "VacateResidence";
                vacate.Pressed += () => ResidentRequested?.Invoke(null);
                actions.AddChild(vacate);
            }
            var unlink = MakeButton(_chinese ? "解除連結" : "UNLINK", new Vector2(93, 25), SlateRaised);
            unlink.Name = "UnlinkResidence";
            unlink.Pressed += () => UnlinkResidenceRequested?.Invoke();
            actions.AddChild(unlink);
            column.AddChild(actions);
        }
        AddChild(_residence);
    }

    internal bool IsOverBuilderPanel(Vector2 point) =>
        (_dock is { Visible: true } && _dock.GetGlobalRect().HasPoint(point))
        || (_residence is { Visible: true } && _residence.GetGlobalRect().HasPoint(point));

    internal void CloseResidence()
    {
        if (_residence is null) return;
        RemoveChild(_residence);
        _residence.QueueFree();
        _residence = null;
    }

    public void UpdateStatus(string message, string selectedTitle, bool building, bool removing)
    {
        if (_dock is not null && _categoryStrip is not null && _workspace is not null && _buildButton is not null)
        {
            _categoryStrip.Visible = building;
            _workspace.Visible = building;
            _buildButton.Visible = !building;
            _dock.OffsetTop = building ? -264 : -62;
        }
        if (_budgetFrame is not null) _budgetFrame.Visible = building;
        _building = building;
        _removing = removing;
        _selectedTitle = selectedTitle ?? "";
        if (_statusLabel is not null)
            _statusLabel.Text = message ?? "";
        if (_selectedLabel is not null)
            _selectedLabel.Text = string.IsNullOrWhiteSpace(_selectedTitle)
                ? (_chinese ? "尚未選取" : "Nothing selected")
                : _selectedTitle;
        if (_modeButton is not null)
        {
            _modeButton.Text = building
                ? (_chinese ? "建造中 · 切換探索" : "BUILDING · EXPLORE")
                : (_chinese ? "探索中 · 切換建造" : "EXPLORE · BUILD");
            StyleButton(_modeButton, building ? new Color("#39452f") : new Color("#26383e"), building ? new Color("#91a56f") : new Color("#719ba1"));
        }
        if (_removeButton is not null)
        {
            _removeButton.Text = removing
                ? (_chinese ? "拆除中" : "REMOVE MODE")
                : (_chinese ? "拆除建築" : "REMOVE PIECE");
            StyleButton(_removeButton, removing ? new Color("#5a3530") : new Color("#392b28"), removing ? new Color("#d17d67") : new Color("#876352"));
        }
    }

    public void SetZoom(float zoom)
    {
        _zoom = Mathf.Clamp(zoom, 0.25f, 4f);
        if (_zoomLabel is not null)
            _zoomLabel.Text = $"{_zoom * 100:0}%";
    }

    private void AddToolRail(VBoxContainer rail)
    {
        _selectedLabel = MakeLabel(_chinese ? "尚未選取" : "Nothing selected", 11, Focus, true);
        _selectedLabel.CustomMinimumSize = new Vector2(0, 24);
        _selectedLabel.ClipText = true;
        rail.AddChild(_selectedLabel);

        _modeButton = MakeButton("", new Vector2(0, 30), new Color("#39452f"));
        _modeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _modeButton.Pressed += () => ModeToggled?.Invoke();
        rail.AddChild(_modeButton);

        var fillRoom = MakeButton(_chinese ? "鋪滿房間" : "FILL ROOM", new Vector2(0, 28), new Color("#344434"));
        fillRoom.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        fillRoom.TooltipText = _chinese
            ? "以目前選取的地表鋪滿封閉房間"
            : "Fill the enclosed room with the selected surface";
        fillRoom.Pressed += () => FillRoomRequested?.Invoke();
        rail.AddChild(fillRoom);

        var actionRow = new HBoxContainer { CustomMinimumSize = new Vector2(0, 32) };
        var rotate = MakeButton(_chinese ? "旋轉" : "ROTATE", new Vector2(92, 29), new Color("#403929"));
        rotate.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        rotate.Pressed += () => RotateRequested?.Invoke();
        actionRow.AddChild(rotate);
        _removeButton = MakeButton("", new Vector2(104, 29), new Color("#392b28"));
        _removeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _removeButton.Pressed += () => RemoveRequested?.Invoke();
        actionRow.AddChild(_removeButton);
        rail.AddChild(actionRow);

        var zoomRow = new HBoxContainer { CustomMinimumSize = new Vector2(0, 30) };
        var zoomCaption = MakeLabel(_chinese ? "縮放" : "ZOOM", 9, new Color("#9ca9a8"));
        zoomCaption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        zoomRow.AddChild(zoomCaption);
        var zoomOut = MakeButton("−", new Vector2(34, 28), new Color("#202a2e"));
        zoomOut.Pressed += () => ZoomRequested?.Invoke(Mathf.Max(.25f, _zoom / 1.15f));
        zoomRow.AddChild(zoomOut);
        _zoomLabel = MakeLabel("100%", 10, Focus, true);
        _zoomLabel.CustomMinimumSize = new Vector2(45, 0);
        zoomRow.AddChild(_zoomLabel);
        var zoomIn = MakeButton("+", new Vector2(34, 28), new Color("#202a2e"));
        zoomIn.Pressed += () => ZoomRequested?.Invoke(Mathf.Min(4f, _zoom * 1.15f));
        zoomRow.AddChild(zoomIn);
        rail.AddChild(zoomRow);

    }

    private void SelectCategory(string category)
    {
        if (!HasCategory(category)) return;
        _activeCategory = category;
        RefreshCategoryButtons();
        RefreshCatalog();
    }

    private void RefreshCategoryButtons()
    {
        foreach (var (category, button) in _categoryButtons)
            StyleButton(button,
                category.Equals(_activeCategory, StringComparison.OrdinalIgnoreCase) ? new Color("#584a32") : new Color("#202a2e"),
                category.Equals(_activeCategory, StringComparison.OrdinalIgnoreCase) ? Focus : new Color("#59686a"));
    }

    private void RefreshCatalog()
    {
        if (_catalogContent is null) return;
        foreach (var child in _catalogContent.GetChildren())
        {
            _catalogContent.RemoveChild(child);
            child.QueueFree();
        }
        _assetButtons.Clear();

        var categoryAssets = _assets.Where(asset => asset.Category.Equals(_activeCategory, StringComparison.OrdinalIgnoreCase));
        var visibleAssets = (_activeCategory == "Professions"
            ? categoryAssets
            : categoryAssets.OrderBy(asset => _chinese ? asset.NameZh : asset.NameEn, StringComparer.Ordinal)
                .ThenBy(asset => asset.Id, StringComparer.Ordinal)).ToArray();
        foreach (var asset in visibleAssets)
        {
            var card = MakeAssetCard(asset);
            _catalogContent.AddChild(card);
            _assetButtons[asset.Id] = card;
        }
        if (visibleAssets.Length == 0)
        {
            var empty = MakeLabel(_chinese ? "此分類目前沒有可用項目" : "No pieces in this category yet", 10, new Color("#9ca9a8"), true);
            empty.CustomMinimumSize = new Vector2(260, 92);
            _catalogContent.AddChild(empty);
        }
        RefreshAssetButtons();
    }

    private Button MakeAssetCard(CreativeTownAsset asset)
    {
        string price = PriceLabel(CreativeTownPrices.ForAssetId(asset.Id));
        var button = new Button
        {
            Name = "Asset_" + SafeName(asset.Id),
            CustomMinimumSize = new Vector2(102, 112),
            Size = new Vector2(102, 112),
            FocusMode = FocusModeEnum.None,
            TooltipText = $"{AssetName(asset)} · {price}",
            ClipText = true,
            Theme = HudTheme(),
        };
        StyleButton(button,
            asset.Id == _selectedAssetId ? new Color("#3b473f") : new Color("#202a2e"),
            asset.Id == _selectedAssetId ? Focus : new Color("#59686a"));
        button.Pressed += () =>
        {
            _selectedAssetId = asset.Id;
            _selectedTitle = AssetName(asset);
            RefreshAssetButtons();
            if (_selectedLabel is not null) _selectedLabel.Text = _selectedTitle;
            AssetPicked?.Invoke(asset.Id);
        };

        var contents = new VBoxContainer
        {
            Name = "CardContents",
            AnchorRight = 1,
            AnchorBottom = 1,
            OffsetLeft = 4,
            OffsetTop = 4,
            OffsetRight = -4,
            OffsetBottom = -4,
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        var thumbnailWell = new PanelContainer
        {
            Name = "ThumbnailWell",
            CustomMinimumSize = new Vector2(0, 66),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        thumbnailWell.AddThemeStyleboxOverride("panel", PixelUi.Frame(new Color("#11181b"), new Color("#514633"), 2));
        Texture2D? texture = string.IsNullOrWhiteSpace(asset.TexturePath) ? null : GD.Load<Texture2D>(asset.TexturePath);
        if (texture is not null && asset.Region is { } region)
        {
            texture = new AtlasTexture
            {
                Atlas = texture,
                Region = new Rect2(region.Position.X, region.Position.Y, region.Size.X, region.Size.Y),
                FilterClip = true,
            };
        }
        if (texture is not null)
        {
            thumbnailWell.AddChild(new TextureRect
            {
                Name = "AssetThumbnail",
                Texture = texture,
                AnchorLeft = .12f,
                AnchorTop = .08f,
                AnchorRight = .88f,
                AnchorBottom = .92f,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = asset.RequiresFloor
                    ? TextureRect.StretchModeEnum.KeepCentered
                    : TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        contents.AddChild(thumbnailWell);

        var name = MakeLabel(AssetName(asset), 9, new Color("#e9dfc8"), true);
        name.CustomMinimumSize = new Vector2(0, 23);
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.ClipText = true;
        contents.AddChild(name);

        string size = $"{asset.Size.X}×{asset.Size.Y}";
        contents.AddChild(MakeLabel($"{size} · {price}", 8, new Color("#e5cc96"), true));
        button.AddChild(contents);
        return button;
    }

    private void RefreshAssetButtons()
    {
        foreach (var (id, button) in _assetButtons)
        {
            bool selected = id == _selectedAssetId;
            StyleButton(button, selected ? new Color("#3b473f") : new Color("#202a2e"), selected ? Focus : new Color("#59686a"));
        }
    }

    private bool HasCategory(string category) =>
        _assets.Any(asset => asset.Category.Equals(category, StringComparison.OrdinalIgnoreCase));

    private string CategoryName(string category) => _chinese ? category switch
    {
        "Roads" => "道路",
        "Homes" => "居所",
        "Interiors" => "室內家具",
        "Professions" => "職業家具",
        "Plaza" => "廣場",
        "Farms" => "農田",
        "Garden" => "庭園",
        "Walls" => "圍牆",
        _ => category,
    } : category.ToUpperInvariant();

    private string AssetName(CreativeTownAsset asset) => _chinese ? asset.NameZh : asset.NameEn;

    private Label MakeLabel(string text, int size, Color color, bool centered = false)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = centered ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private Button MakeButton(string text, Vector2 size, Color fill)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = size,
            FocusMode = FocusModeEnum.None,
            Theme = HudTheme(),
        };
        StyleButton(button, fill, new Color("#8e734a"));
        return button;
    }

    private void StyleButton(Button button, Color fill, Color border)
    {
        button.AddThemeColorOverride("font_color", new Color("#efe2c5"));
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeFontSizeOverride("font_size", 9);
        button.AddThemeStyleboxOverride("normal", PixelUi.Frame(fill, border, 2));
        button.AddThemeStyleboxOverride("hover", PixelUi.Frame(fill.Lightened(.14f), border.Lightened(.2f), 2));
        button.AddThemeStyleboxOverride("pressed", PixelUi.Frame(fill.Darkened(.16f), Focus, 2));
        button.AddThemeStyleboxOverride("disabled", PixelUi.Frame(fill.Darkened(.18f), new Color("#3f4441"), 2));
        button.AddThemeStyleboxOverride("focus", PixelUi.Frame(fill, Focus, 2));
    }

    private Theme HudTheme()
    {
        var theme = new Theme { DefaultFont = PixelUi.Font, DefaultFontSize = 10 };
        theme.SetStylebox("panel", "TooltipPanel", PixelUi.Frame(Slate, Brass, 3));
        theme.SetStylebox("scroll", "VScrollBar", PixelUi.Frame(new Color("#101619"), new Color("#554a34"), 2));
        theme.SetStylebox("grabber", "VScrollBar", PixelUi.Frame(new Color("#3c4748"), Brass, 2));
        theme.SetStylebox("grabber_highlight", "VScrollBar", PixelUi.Frame(new Color("#53605f"), Focus, 2));
        return theme;
    }

    private static string SafeName(string id)
    {
        var chars = id.Select(character => char.IsLetterOrDigit(character) ? character : '_').ToArray();
        return new string(chars);
    }
}
