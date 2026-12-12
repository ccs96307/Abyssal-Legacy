using Godot;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class CreativeTownMode
{
    private const double SecondsPerTownHour = 8d;
    private CreativeTownResidents _residents = null!;
    private CanvasModulate _townLight = null!;
    private Node2D _residenceLines = null!;
    private Vector2I? _activeSign;
    private Vector2I? _dragSign;
    private Vector2 _dragEnd;
    private bool _linkedBedroomValid;
    private readonly Dictionary<Vector2I, PointLight2D> _bedroomLamps = new();
    private GradientTexture2D? _lanternGlow;
    private float _lanternBrightness;

    private void InitializeResidences()
    {
        _residenceLines = new Node2D { Name = "ResidenceLinks", ZIndex = 6 };
        _residenceLines.Draw += DrawResidenceLines;
        AddChild(_residenceLines);
        _townLight = new CanvasModulate { Name = "TownDaylight" };
        AddChild(_townLight);

        _residents = new CreativeTownResidents(_layout, _ground, _actors, _animator, Blocked, SetNpcDoorOpen);
        _hud.ResidentRequested += AssignResident;
        _hud.UnlinkResidenceRequested += UnlinkResidence;
        _hud.CloseResidenceRequested += CloseResidence;
        UpdateTownDaylight(_layout.TownClockHours);
    }

    private void AdvanceTown(double delta)
    {
        AdvanceTownClock(delta / SecondsPerTownHour);
        _residents.Tick(delta, _layout.TownClockHours);
        if (_saveTimer < 0) _saveTimer = 5f;
    }

    private void AdvanceTownClock(double hours)
    {
        _layout.AdvanceTownClock(hours);
        UpdateTownDaylight(_layout.TownClockHours);
    }

    private void UpdateTownDaylight(double hours)
    {
        bool night = hours >= 20d || hours < 6d;
        float blend = hours switch
        {
            < 6d or >= 20d => 1f,
            < 7d => (float)(7d - hours),
            >= 19d => (float)(hours - 19d),
            _ => 0f,
        };
        var color = Colors.White.Lerp(new Color("#91a2c7"), blend);
        if (_townLight.Color != color) _townLight.Color = color;
        float brightness = blend * .43f;
        if (_lanternBrightness != brightness)
        {
            _lanternBrightness = brightness;
            foreach (var lamp in _bedroomLamps.Values) lamp.Energy = brightness;
        }
        _hud.SetTownClock(_layout.TownDay, hours, night);
    }

    private void AddBedroomLamp(Vector2I anchor, Sprite2D sprite)
    {
        if (_bedroomLamps.ContainsKey(anchor)) return;
        _lanternGlow ??= new GradientTexture2D
        {
            Width = 96, Height = 96, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1f, .5f),
            Gradient = new Gradient
            {
                Offsets = [0f, .3f, .7f, 1f],
                Colors = [Colors.White, new Color(1f, 1f, 1f, .55f),
                    new Color(1f, 1f, 1f, .14f), Colors.Transparent],
            },
        };
        var lamp = new PointLight2D
        {
            Name = "LanternGlow", Texture = _lanternGlow, TextureScale = 1.2f,
            Position = new Vector2(0, -10), Color = new Color("#ffcb77"),
            Energy = _lanternBrightness,
        };
        sprite.AddChild(lamp);
        _bedroomLamps.Add(anchor, lamp);
    }

    private void SetNpcDoorOpen(CreativeTownPlacement door, bool open)
    {
        if (!open && InDoorway(_player.Position, door)) return;
        if (open ? _openDoors.Add(door.Anchor) : _openDoors.Remove(door.Anchor))
            RefreshFixture(door.Anchor);
    }

    private static bool InDoorway(Vector2 position, CreativeTownPlacement door)
    {
        var rect = new Rect2((Vector2)door.Anchor * Cell, (Vector2)Extent(door) * Cell);
        return rect.Grow(PlayerClearance).HasPoint(position);
    }

    private bool StartResidenceDrag(Vector2 world)
    {
        if (_removing || _layout.At(CellAt(world))?.Fixture is not { Id: "house_sign" } sign) return false;
        EndBrush();
        _dragSign = sign.Anchor;
        _dragEnd = world;
        OpenResidence(sign.Anchor);
        return true;
    }

    public override void _Input(InputEvent input)
    {
        if (!_ready || _closing) return;
        if (HandleBuildPointer(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_dragSign is not { } sign) return;
        if (input is InputEventMouseMotion motion)
        {
            _dragEnd = GetCanvasTransform().AffineInverse() * motion.Position;
            _residenceLines.QueueRedraw();
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release)
        {
            _dragSign = null;
            var target = CellAt(GetCanvasTransform().AffineInverse() * release.Position);
            if (!_hud.IsOverBuilderPanel(release.Position) && target != sign)
            {
                if (_layout.TryLinkSign(sign, target))
                    Changed(Text("House linked · Choose its resident", "已連結房屋 · 請選擇住戶"));
                else
                    Status(Text("Choose an unclaimed, fully floored house with a bed and indoor lantern.",
                        "請拉到完整鋪地、有木床和提燈，且未被其他門牌連結的房屋。"));
            }
            OpenResidence(sign);
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    private bool HandleBuildPointer(InputEvent input)
    {
        if (!_building) return false;
        if (_panning)
        {
            if (input is InputEventMouseMotion mouse)
            {
                MoveCamera(GetCanvasTransform().AffineInverse().BasisXform(-mouse.Relative));
                _camera.ForceUpdateScroll();
                SetCursor(CellAt(GetCanvasTransform().AffineInverse() * mouse.Position));
                return true;
            }
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false })
            {
                _panning = false;
                return true;
            }
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left }) return true;
        }

        if (_held && input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            EndBrush();
            return true;
        }
        if (_held && input is InputEventMouseMotion motion && _hud.IsOverBuilderPanel(motion.Position))
            _lastBrush = null;
        return false;
    }

    private void DrawResidenceLines()
    {
        if (_dragSign is { } dragging)
            DrawResidenceLine(Center(dragging), _dragEnd, new Color("#ffe398"));
        else if (_activeSign is { } sign && _layout.GetResidenceLink(sign) is { } link)
            DrawResidenceLine(Center(sign), Center(link.InteriorTarget),
                new Color(_linkedBedroomValid ? "#a1e6bc" : "#e99682"));
    }

    private void DrawResidenceLine(Vector2 from, Vector2 to, Color color)
    {
        _residenceLines.DrawLine(from, to, new Color("#352e29"), 4);
        _residenceLines.DrawLine(from, to, color, 2);
        _residenceLines.DrawRect(new Rect2(to - Vector2.One * 3, Vector2.One * 6), color);
    }

    private void OpenResidence(Vector2I sign)
    {
        _activeSign = sign;
        RefreshResidencePanel();
    }

    private void CloseResidence()
    {
        _activeSign = null;
        _dragSign = null;
        _hud.CloseResidence();
        _residenceLines.QueueRedraw();
    }

    private void RefreshResidencePanel()
    {
        if (_activeSign is not { } sign) return;
        if (_layout.At(sign)?.Fixture is not { Id: "house_sign" })
        {
            CloseResidence();
            return;
        }

        var link = _layout.GetResidenceLink(sign);
        var valid = _layout.GetValidResidence(sign);
        var house = link is null ? null : _layout.FindHouse(link.InteriorTarget);
        _linkedBedroomValid = valid is not null;
        string caption;
        if (link is null)
            caption = Text("In Build mode, drag from this sign into a house.", "在建造模式，從門牌拉線到房屋內。");
        else if (valid is null)
            caption = house is { Unfloored.Count: > 0 }
                ? Text($"House unavailable · {house.Unfloored.Count} floor tiles missing",
                    $"房屋暫不可用 · 尚有 {house.Unfloored.Count} 格未鋪地")
                : Text("House unavailable. Check the walls, bed and lantern.", "房屋暫不可用。請檢查圍牆、木床與提燈。");
        else if (house is { Entries.Count: 0 } || _layout.FindBedroomForResidence(valid.InteriorTarget) is { Doors.Count: 0 })
            caption = Text("House linked. Add doors along the route to the bedroom.",
                "已連結房屋。請在通往臥室的路線裝上木門。");
        else
            caption = Text("House linked · Residents go to bed at 20:00", "已連結房屋 · 住戶 20:00 就寢");

        _hud.ShowResidence(caption, link?.NpcId, valid is not null, link is not null, CreativeTownResidents.Options);
        _residenceLines.QueueRedraw();
    }

    private void AssignResident(string? id)
    {
        if (_activeSign is not { } sign) return;
        if (id is not null && !CreativeTownResidents.Options.Any(resident => resident.Id == id)) return;
        if (!_layout.TryAssignResident(sign, id))
        {
            Status(Text("This resident already has another home, or the bedroom is unavailable.",
                "住戶已有其他房間，或本臥室暫時無法使用。"));
            return;
        }
        Changed(id is null ? Text("Bedroom vacated.", "已清除住戶。") : Text("Resident assigned.", "已指定此房的住戶。"));
    }

    private void UnlinkResidence()
    {
        if (_activeSign is { } sign && _layout.TryLinkSign(sign, null))
            Changed(Text("Sign unlinked.", "已解除門牌連結。"));
    }
}
