using System;
using Godot;

namespace AbyssalLegacy;

/// <summary>A small Godot button that can participate in inventory drag and drop.</summary>
internal partial class InventoryDragButton : Button
{
    public Func<Variant, bool>? AcceptsDrop { get; set; }
    public Action<Variant>? Dropped { get; set; }
    public Func<Variant>? DragData { get; set; }
    public Func<Vector2>? DragIconSize { get; set; }
    public Action? DragStarted { get; set; }

    private Texture2D? _heldIcon;
    private Label? _heldQuantity;

    // The backpack presents item details in its own footer.
    public override string _GetTooltip(Vector2 atPosition) => string.Empty;

    public override Variant _GetDragData(Vector2 atPosition)
    {
        Variant data = DragData?.Invoke() ?? default;
        if (data.VariantType == Variant.Type.Nil || Icon is null) return default;

        // Godot positions the preview root at the cursor; offset its art so the
        // rendered icon, rather than the root's upper-left corner, is centered.
        Vector2 size = DragIconSize?.Invoke() ?? Size;
        var preview = new Control { Name = "InventoryDragPreview", Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        preview.AddChild(new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = Icon,
            Size = size,
            Position = -size * 0.5f,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            // Preserve the exact pixel-art footprint used by the item in its source cell.
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        SetDragPreview(preview);

        _heldIcon = Icon;
        Icon = null;
        _heldQuantity = GetNodeOrNull<Label>("StackQuantity");
        _heldQuantity?.Hide();
        DragStarted?.Invoke();
        return data;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationDragEnd || _heldIcon is null) return;
        Icon = _heldIcon;
        _heldIcon = null;
        _heldQuantity?.Show();
        _heldQuantity = null;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => AcceptsDrop?.Invoke(data) ?? false;
    public override void _DropData(Vector2 atPosition, Variant data) => Dropped?.Invoke(data);
}

internal partial class InventoryDropTarget : Control
{
    public Func<Vector2, Variant, bool>? AcceptsDrop { get; set; }
    public Action<Vector2, Variant>? Dropped { get; set; }
    private Vector2I _previewCell = new(-1, -1);
    private Vector2I _previewFootprint = Vector2I.One;
    private bool _previewValid;
    public Func<Vector2, Variant, (Vector2I Cell, Vector2I Footprint, bool Valid)?>? PreviewDrop { get; set; }
    public Func<Vector2, bool>? IsInsideDropViewport { get; set; }
    public void ClearPreview()
    {
        if (_previewCell.X < 0) return;
        _previewCell = new Vector2I(-1, -1);
        QueueRedraw();
    }
    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        Vector2 globalPoint = GetGlobalTransformWithCanvas() * atPosition;
        if (IsInsideDropViewport?.Invoke(globalPoint) == false)
        {
            ClearPreview();
            return false;
        }
        var preview = PreviewDrop?.Invoke(atPosition, data);
        if (preview is { } p)
        {
            _previewCell = p.Cell; _previewFootprint = p.Footprint; _previewValid = p.Valid;
            QueueRedraw();
        }
        else ClearPreview();
        return AcceptsDrop?.Invoke(atPosition, data) ?? false;
    }
    public override void _Process(double delta)
    {
        if (!GetViewport().GuiIsDragging() || _previewCell.X < 0) return;
        Vector2 point = GetGlobalMousePosition();
        if (!GetGlobalRect().HasPoint(point) || IsInsideDropViewport?.Invoke(point) == false) ClearPreview();
    }
    public override void _DropData(Vector2 atPosition, Variant data) => Dropped?.Invoke(atPosition, data);
    public override void _Notification(int what)
    {
        if (what == NotificationDragEnd) ClearPreview();
    }
    public override void _Draw()
    {
        if (_previewCell.X < 0 || _previewCell.Y < 0) return;
        Color fill = _previewValid ? new Color(0.24f, 0.76f, 0.40f, 0.30f) : new Color(0.84f, 0.24f, 0.23f, 0.34f);
        Color edge = _previewValid ? new Color(0.55f, 1f, 0.64f, 0.9f) : new Color(1f, 0.48f, 0.42f, 0.95f);
        for (int y = 0; y < _previewFootprint.Y; y++)
            for (int x = 0; x < _previewFootprint.X; x++)
            {
                var rect = new Rect2(new Vector2(_previewCell.X + x, _previewCell.Y + y) * 44, Vector2.One * 42);
                DrawRect(rect, fill); DrawRect(rect, edge, false, 2);
            }
    }
}

internal partial class InventoryWorldDropTarget : Control
{
    public Func<Vector2, Variant, bool>? AcceptsDrop { get; set; }
    public Action<Vector2, Variant>? Dropped { get; set; }
    public Func<Vector2, bool>? IsDropRegion { get; set; }
    private bool _trackingDrag;

    public void BeginTracking()
    {
        _trackingDrag = true;
        ZIndex = 100;
        MouseFilter = MouseFilterEnum.Stop;
    }

    private void StopTracking()
    {
        _trackingDrag = false;
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 0;
    }

    public override void _Process(double delta)
    {
        if (!_trackingDrag) return;
        if (!GetViewport().GuiIsDragging())
        {
            StopTracking();
            return;
        }
    }

    public override bool _HasPoint(Vector2 point)
    {
        if (!_trackingDrag) return false;
        Vector2 screenPoint = GetGlobalTransformWithCanvas() * point;
        return IsDropRegion?.Invoke(screenPoint) ?? false;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        Vector2 globalPoint = GetGlobalTransformWithCanvas() * atPosition;
        return AcceptsDrop?.Invoke(globalPoint, data) ?? false;
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        Vector2 globalPoint = GetGlobalTransformWithCanvas() * atPosition;
        Dropped?.Invoke(globalPoint, data);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationDragEnd) StopTracking();
    }
}
