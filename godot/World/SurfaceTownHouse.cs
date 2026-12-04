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
    private readonly ShaderMaterial _cutaway;
    private PointLight2D? _entryLight;
    private float _lastNight;
    private readonly bool _lit;
    private bool _inside;
    private bool _open;
    private Vector2 _portalLocal;
    private Texture2D? _openFacadeTexture;
    private bool _lastBehind;
    private Vector2 _lastHeadPx = new(-1000, -1000);

    internal SurfaceTownHouse(Node2D parent, ProceduralTownParcels.Building building,
        TownWalkElevation exterior, TownWindowLight.Mask? glazing, bool closed, bool opened)
    {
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
        if (_open)
        {
            _openFacadeTexture = MakeOpenFacadeTexture(placement, exterior.Texture);
            _facade.Texture = _openFacadeTexture;
        }
        SetGateState();
    }

    internal Vector2 Portal { get; }
    internal bool IsOpen => _open;
    internal bool Closed { get; }
    internal bool Inside => _inside;

    internal void Open()
    {
        if (Closed) return;
        _open = true;
        _openFacadeTexture ??= MakeOpenFacadeTexture(placement: _exterior.Placement, _exterior.Texture);
        _facade.Texture = _openFacadeTexture;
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
        }
        if (inFootprint && _open && _interior is null)
        {
            _interior = ProceduralTownInteriors.Build(_building, _exterior.Placement);
            _interior.Root.Position -= _root.Position;
            _interior.Root.ZIndex = 0;
            foreach (var item in _interior.Root.GetChildren())
                if (item is CanvasItem canvasItem && item.Name.ToString().StartsWith("Clean", StringComparison.Ordinal))
                    canvasItem.ZIndex = -1;
            _root.AddChild(_interior.Root);
            AddFurnitureCollisions(_interior);
        }
        if (inFootprint && _open && _interior is not null)
        {
            _inside = true;
            _interior.Root.Show();
            _facade.Hide();
            _entryLight?.Hide();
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
        if (_lit && _lastNight != night)
        {
            _cutaway.SetShaderParameter("night", Mathf.SmoothStep(0, 1, night));
            if (_entryLight != null) _entryLight.Energy = .54f * night;
            _lastNight = night;
        }
        var localHero = projectedHeroFeet - _root.Position;
        Vector2 chest = localHero - Vector2.Down * 29f;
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

    private void AddFurnitureCollisions(ProceduralTownInteriors.RoomView room)
    {
        if (room.BlockedCells.Count == 0) return;
        var furniture = new StaticBody2D { Name = "HomeFurnitureCollision", CollisionLayer = 1, CollisionMask = 0 };
        foreach (var cell in room.BlockedCells)
        {
            var center = TownProjection.Ground(new Vector2((cell.X + .5f) * Cell, (cell.Y + .5f) * Cell));
            furniture.AddChild(new CollisionShape2D
            {
                Position = center - _root.Position,
                Shape = new RectangleShape2D { Size = new Vector2(Cell * .72f, Cell * TownProjection.DepthScale * .65f) },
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

    private Texture2D MakeOpenFacadeTexture(TownElevation placement, Texture2D sourceTexture)
    {
        if (!placement.PortalFacesRoute) return sourceTexture;
        var original = sourceTexture.GetImage();
        using var image = original.GetRegion(new Rect2I(Vector2I.Zero, original.GetSize()));
        int doorCellY = _building.Entrance.DoorCell.Y;
        int startCellX = _building.Entrance.DoorCell.X;
        bool Exposed(Vector2I cell) => !_footprint.Contains(cell + Vector2I.Down);
        int runLeft = startCellX, runRight = startCellX;
        while (_footprint.Contains(new Vector2I(runLeft - 1, doorCellY)) && Exposed(new Vector2I(runLeft - 1, doorCellY))) runLeft--;
        while (_footprint.Contains(new Vector2I(runRight + 1, doorCellY)) && Exposed(new Vector2I(runRight + 1, doorCellY))) runRight++;
        int runX = runLeft * Cell;
        int runWidth = (runRight - runLeft + 1) * Cell;
        bool workshopDouble = _building.Use == ProceduralTownParcels.BuildingUse.Workshop && runWidth >= 2 * Cell;
        int sourceWidth = workshopDouble ? 64 : 40;
        int sourceHeight = workshopDouble ? 64 : 76;
        int clearance = runWidth <= Cell ? 2 : 4;
        int center = Mathf.RoundToInt(_building.Entrance.DoorCell.X * Cell + Cell * .5f);
        var module = ProceduralTownFacades.PortalModuleBounds(center, runX, runWidth, sourceWidth, clearance);
        int requestedDoorHeight = _building.Use is ProceduralTownParcels.BuildingUse.Hall
            or ProceduralTownParcels.BuildingUse.Shrine ? 80 : 70;
        int portalHeight = ProceduralTownFacades.PortalModuleHeight(sourceHeight, sourceWidth, module.Size.X,
            requestedDoorHeight, TownProjection.ScreenHeight(84));
        int localX = module.Position.X - placement.Destination.Position.X;
        int groundY = Mathf.RoundToInt(placement.Portal.Y) - placement.Destination.Position.Y;
        int top = groundY - portalHeight;
        int innerLeft = Math.Clamp(localX + Math.Max(5, module.Size.X / 6), 0, image.GetWidth());
        int innerRight = Math.Clamp(localX + module.Size.X - Math.Max(5, module.Size.X / 6), 0, image.GetWidth());
        int openTop = Math.Clamp(top + portalHeight * 2 / 5, 0, image.GetHeight());
        int openBottom = Math.Clamp(groundY - 2, 0, image.GetHeight());
        if (innerRight <= innerLeft || openBottom <= openTop) return sourceTexture;

        image.FillRect(new Rect2I(innerLeft, openTop, innerRight - innerLeft, openBottom - openTop), new Color("#211b1a"));
        // Leave a narrow strip of the original stained leaf on its hinge so the
        // opening reads as a door swung inward, while retaining the original arch.
        int leafWidth = Math.Max(2, module.Size.X / 12);
        int leafX = Math.Clamp(innerRight - leafWidth, innerLeft, innerRight - leafWidth);
        int sourceLeafX = Math.Clamp(localX + module.Size.X / 2, 0, image.GetWidth() - leafWidth);
        int sourceLeafY = Math.Clamp(openTop, 0, image.GetHeight());
        int leafHeight = Math.Min(openBottom - openTop, image.GetHeight() - sourceLeafY);
        if (leafHeight > 0)
        {
            image.BlitRect(original, new Rect2I(sourceLeafX, sourceLeafY, leafWidth, leafHeight), new Vector2I(leafX, openTop));
        }
        return ImageTexture.CreateFromImage(image);
    }

    private static readonly Vector2I[] Cardinal = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];
}
