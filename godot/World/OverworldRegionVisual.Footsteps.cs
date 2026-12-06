using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    // Share the CPU masks uploaded with the ground, including on cache hits.
    // Testing tile centers instead would turn grass beside a bend into a trail.
    private byte[]? _stepTrail;
    private byte[]? _stepPaving;

    internal string FootstepSurfaceAt(Vector2 worldPosition)
    {
        var local = ToLocal(worldPosition);
        var cell = (Vector2I)(local / TileSize).Floor();
        if (!InBounds(cell)) return "Grass";
        foreach (var deck in _riverDecks)
            if (deck.Covers(local)) return "Wood";
        var ground = _ground[cell.X, cell.Y];
        if (_bridge[cell.X, cell.Y] || ground == Ground.Wood) return "Wood";
        if (_kind == "dragon_lair" && (LairCoverage(local) >= .57f ||
            new Rect2(192,192,64,96).HasPoint(local))) return "Stone";
        int i = (int)local.Y / MaskStep * ((int)RegionPixelSize.X / MaskStep) + (int)local.X / MaskStep;
        if (ground == Ground.Stone || _stepPaving?[i] >= 128) return "Stone";
        if (ground is Ground.Sand or Ground.Tilled || _stepTrail?[i] >= 128) return "Dirt";
        if (ground == Ground.Dirt && _trail.Count == 0) return "Dirt";
        if (_geography?.IsCoupled == true)
        {
            var climate = ClimateAtFoot(local);
            if (climate.X > .53f && climate.Y < .54f) return "Dirt";
        }
        return "Grass";
    }
}
