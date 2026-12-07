using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

/// <summary>A walkable campaign home fitted over one generated town parcel.</summary>
internal sealed class SurfaceTownHouse
{
    private const int Cell = ProceduralTownExperiment.TilePixels;
    private readonly ProceduralTownParcels.Building _building;
    private readonly TownWalkElevation _exterior;
    private readonly Node2D _root;
    private readonly Sprite2D _facade;
    private readonly HashSet<Vector2I> _footprint;
    private ProceduralTownInteriors.RoomView? _interior;
    private TownRoomLighting? _roomLighting;
    private TownRoomLayout.Arrangement? _layout;
    private readonly ShaderMaterial _cutaway;
    private PointLight2D? _entryLight;
    private float _lastNight;
    private readonly bool _lit;
    private bool _inside;
    private bool _open;
    private readonly Vector2 _portalLocal;
    private readonly Rect2I _frame;
    private Sprite2D? _spill;
    private float _swing;
    private static CanvasItemMaterial? _spillMaterial;

    private bool _lastBehind;
    private Vector2 _lastHeadPx = new(-1000, -1000);

    internal SurfaceTownHouse(Node2D parent, ProceduralTownParcels.Building building,
        TownWalkElevation exterior, TownWindowLight.Mask? glazing, bool closed, bool opened, Rect2I frame, bool paired)
    {
        _frame = frame;
        _building = building;
        _exterior = exterior;
        Closed = closed;
        _footprint = building.FootprintCells.ToHashSet();
        var placement = exterior.Placement;
        _root = new Node2D
        {
            Name = $"SurfaceHome_{building.Id}",
            Position = new Vector2(0, placement.GroundY),
            YSortEnabled = true,
        };
        parent.AddChild(_root);

        var shader = GD.Load<Shader>("res://World/TownWalkOcclusion.gdshader");
        _cutaway = new ShaderMaterial { Shader = shader };
        _cutaway.SetShaderParameter("hero_projection", SurfaceTownPlan.Scale);
        if (glazing is not null && !closed)
        {
            using var mask = Image.CreateFromData(glazing.Bounds.Size.X, glazing.Bounds.Size.Y,
                false, Image.Format.R8, glazing.Data);
            _cutaway.SetShaderParameter("glazing", ImageTexture.CreateFromImage(mask));
            _cutaway.SetShaderParameter("light_origin", (Vector2)glazing.Bounds.Position);
            _lit = true;
        }
        _facade = new Sprite2D
        {
            Name = "HomeFacade",
            Texture = exterior.Texture,
            Centered = false,
            Position = new Vector2(placement.Destination.Position.X, 0),
            Offset = new Vector2(0, -placement.Destination.Size.Y),
            Material = _cutaway,
            ZIndex = 0,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _root.AddChild(_facade);

        Portal = placement.Portal;
        _portalLocal = Portal - _root.Position;

        AddWallCollisions(placement);
        _open = opened && !closed;
        _cutaway.SetShaderParameter("door_frame", new Vector4(frame.Position.X, frame.Position.Y, frame.Size.X, frame.Size.Y));
        _cutaway.SetShaderParameter("paired", paired);
        if (_open)
        {
            ShowThreshold();
            Swing(1f);
        }
        SetGateState();
    }

    internal Vector2 Portal { get; }
    internal bool IsOpen => _open;
    internal bool Closed { get; }
    internal bool Inside => _inside;

    private void ShowThreshold()
    {
        _cutaway.SetShaderParameter("entry_floor", ProceduralTownInteriors.EntranceFloor(_building));
        _cutaway.SetShaderParameter("floor_origin", (Vector2)_exterior.Placement.Destination.Position);
        _cutaway.SetShaderParameter("floor_projection", TownProjection.DepthScale);
        _cutaway.SetShaderParameter("gallery_lit", _lit && _building.IsPlazaFront);
    }

    private void Swing(float phase)
    {
        _swing = phase;
        _cutaway.SetShaderParameter("swing", phase);
        ThresholdLight();
    }

    // One soft additive sprite on the paving, sorted below people and walls.
    // A street of open doors needs no additional dynamic light passes.
    private void ThresholdLight()
    {
        float glow = _swing * _lastNight;
        if (glow <= 0 || _inside || _frame.Size.X == 0)
        {
            _spill?.Hide();
            return;
        }
        if (_spill == null)
        {
            _spillMaterial ??= new CanvasItemMaterial
            {
                BlendMode = CanvasItemMaterial.BlendModeEnum.Add,
                LightMode = CanvasItemMaterial.LightModeEnum.Unshaded
            };
            _spill = new Sprite2D
            {
                Name = "ThresholdLight", ZIndex = -1,
                Texture = OverworldRegionVisual.VillageGlowTexture, Material = _spillMaterial,
                Position = _facade.Position + _facade.Offset + new Vector2(_frame.GetCenter().X, _frame.End.Y + 2),
                Scale = new Vector2(_frame.Size.X / 45f, 1.16f),
            };
            _root.AddChild(_spill);
        }
        _spill.Modulate = new Color(1f, .64f, .30f, .30f * glow);
        _spill.Show();
    }

    internal void Open()
    {
        if (Closed || _open) return;
        _open = true;
        ShowThreshold();
        // Node-bound animation stops on unload. Revisited doors start fully open.
        _facade.CreateTween().TweenMethod(Callable.From<float>(Swing),
            0f, 1f, .24).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        SetGateState();
    }

    internal void Update(Vector2 projectedHeroFeet, float night)
    {
        bool inFootprint = _footprint.Contains(ProjectedCell(projectedHeroFeet));
        if (_inside && !inFootprint)
        {
            _inside = false;
            _interior?.Root.Hide();
            _facade.Show();
            ThresholdLight();
        }
        // Pay the first-entry costs in separate frames during the swing.
        // Never warm up all reopened buildings in a streamed town. Keep
        // immediate entry correct when the player rolls across the threshold.
        bool preparing = _open && _swing > .08f && projectedHeroFeet.DistanceSquaredTo(Portal) < 64 * 64;
        if (preparing && !inFootprint && _layout is null && _interior is null)
            _layout = TownRoomLayout.Prepare(_building, _footprint);
        else if (_open && _interior is null && (inFootprint || preparing))
        {
            var layout = _layout ?? TownRoomLayout.Prepare(_building, _footprint);
            _interior = ProceduralTownInteriors.Build(_building, _exterior.Placement, layout);
            _layout = null;
            _interior.Root.Hide();
            _interior.Root.Position -= _root.Position;
            _interior.Root.ZIndex = 0;
            foreach (var item in _interior.Root.GetChildren())
                if (item is CanvasItem canvasItem && item.Name.ToString().StartsWith("Clean", StringComparison.Ordinal))
                    canvasItem.ZIndex = -1;
            _root.AddChild(_interior.Root);
            AddFurnitureCollisions(layout);
        }
        else if (preparing && night > 0 && _interior is not null)
            _roomLighting ??= new TownRoomLighting(_interior);
        if (inFootprint && _open && _interior is not null)
        {
            _inside = true;
            _interior.Root.Show();
            if (night > 0) _roomLighting ??= new TownRoomLighting(_interior);
            _roomLighting?.Update(night);
            _facade.Hide();
            _entryLight?.Hide();
            _spill?.Hide();
            return;
        }

        if (_lit && _building.IsPlazaFront && night > 0 && _entryLight is null)
        {
            _entryLight = new PointLight2D
            {
                Name = "GalleryLight", Position = _portalLocal + Vector2.Up * 9,
                Texture = OverworldRegionVisual.VillageGlowTexture,
                TextureScale = 2.9f, Color = new Color("#ffc584"),
            };
            _root.AddChild(_entryLight);
        }
        if (_entryLight != null && _entryLight.Visible != (night > 0))
            _entryLight.Visible = night > 0;
        if ((_lit || _open) && _lastNight != night)
        {
            _cutaway.SetShaderParameter("night", Mathf.SmoothStep(0, 1, night));
            if (_entryLight != null) _entryLight.Energy = .54f * night;
            _lastNight = night;
            if (_open) ThresholdLight();
        }
        var localHero = projectedHeroFeet - _root.Position;
        Vector2 chest = localHero - Vector2.Down * (21.5f / SurfaceTownPlan.Scale.Y);
        var spriteRect = _facade.GetRect();
        var facadePoint = chest - _facade.Position;
        // Fade only the drawn texels under the traveller. Testing the
        // centre of the chest misses a shoulder or face straddling an eave.
        bool behind = _facade.Visible && _root.Position.Y >= projectedHeroFeet.Y
            && spriteRect.Grow(72).HasPoint(facadePoint);
        Vector2 headPx = behind ? chest - _facade.Position - _facade.Offset : new Vector2(-1000, -1000);
        if (behind != _lastBehind || (behind && headPx != _lastHeadPx))
        {
            _cutaway.SetShaderParameter("head_px", headPx);
            _lastBehind = behind;
            _lastHeadPx = headPx;
        }
    }

    internal string? InteriorSurface(Vector2 projectedPoint)
    {
        if (!_open || _interior == null) return null;
        var cell = ProjectedCell(projectedPoint);
        if (!_interior.FloorCells.Contains(cell)) return null;
        return _interior.StoneCells.Contains(cell) ? "Stone" : "Wood";
    }

    internal bool Walkable(Vector2 projectedPoint)
    {
        var cell = ProjectedCell(projectedPoint);
        if (!_footprint.Contains(cell)) return true;
        if (!_open) return false;
        return _interior is null || (_interior.FloorCells.Contains(cell) && !_interior.BlockedCells.Contains(cell));
    }

    private static Vector2I ProjectedCell(Vector2 projectedPoint)
    {
        var world = TownProjection.UnprojectGround(projectedPoint);
        return new Vector2I(Mathf.FloorToInt(world.X / Cell), Mathf.FloorToInt(world.Y / Cell));
    }

    private void AddWallCollisions(TownElevation placement)
    {
        var walls = new StaticBody2D { Name = "HomeWalls", CollisionLayer = 1, CollisionMask = 0 };
        _root.AddChild(walls);
        Vector2I facing = placement.Facing == Vector2I.Zero ? Vector2I.Down : placement.Facing;
        foreach (var cell in _footprint)
            foreach (var direction in Cardinal)
            {
                if (_footprint.Contains(cell + direction)) continue;
                bool doorway = direction == facing && cell == _building.Entrance.DoorCell;
                if (doorway) continue;
                bool horizontal = direction.Y != 0;
                Vector2I tangent = horizontal ? Vector2I.Right : Vector2I.Down;
                bool SolidEdge(Vector2I c) => _footprint.Contains(c) && !_footprint.Contains(c + direction)
                    && !(direction == facing && c == _building.Entrance.DoorCell);
                if (SolidEdge(cell - tangent)) continue;
                int length = 1;
                while (SolidEdge(cell + tangent * length)) length++;
                var midpoint = (Vector2)cell + Vector2.One * .5f + (Vector2)direction * .5f
                    + (Vector2)tangent * ((length - 1) * .5f);
                var edge = TownProjection.Ground(midpoint * Cell) - _root.Position;
                walls.AddChild(new CollisionShape2D
                {
                    Position = edge,
                    Shape = new RectangleShape2D { Size = horizontal ? new Vector2(Cell * length, 8) : new Vector2(8, Cell * length * TownProjection.DepthScale) },
                });
            }
        var gateBody = new StaticBody2D { Name = "HomeGateBlocker", CollisionLayer = 1, CollisionMask = 0 };
        gateBody.Position = _portalLocal;
        gateBody.AddChild(new CollisionShape2D
        {
            Name = "GateBlocker",
            Shape = new RectangleShape2D
            {
                Size = facing.X == 0
                    ? new Vector2(Math.Max(16, placement.DoorWidth - 8), 8)
                    : new Vector2(8, Math.Max(16, (placement.DoorWidth - 8) * TownProjection.DepthScale)),
            },
        });
        _root.AddChild(gateBody);
        gateBody.SetMeta("surface_home_gate", true);
        gateBody.GetChild<CollisionShape2D>(0).Disabled = _open;
    }

    private void AddFurnitureCollisions(TownRoomLayout.Arrangement layout)
    {
        if (layout.Items.Count == 0) return;
        var furniture = new StaticBody2D { Name = "HomeFurnitureCollision", CollisionLayer = 1, CollisionMask = 0 };
        // One solid per item prevents gaps between the cells of a bed or table.
        foreach (var item in layout.Items)
        {
            var size = TownProjection.Ground(item.Area.Size * Cell);
            var center = TownProjection.Ground(item.Area.Position * Cell) + size * .5f;
            furniture.AddChild(new CollisionShape2D
            {
                Position = center - _root.Position,
                Shape = new RectangleShape2D { Size = size - new Vector2(Cell * .28f, Cell * TownProjection.DepthScale * .35f) },
            });
        }
        _root.AddChild(furniture);
    }

    private void SetGateState()
    {
        var body = _root.GetNodeOrNull<StaticBody2D>("HomeGateBlocker");
        var shape = body?.GetNodeOrNull<CollisionShape2D>("GateBlocker");
        if (shape is not null) shape.SetDeferred(CollisionShape2D.PropertyName.Disabled, _open);
    }

    private static readonly Vector2I[] Cardinal = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
}
