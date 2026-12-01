using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private Rect2I? _villageGarden;

    /// <summary>
    /// Places a compact settlement around its shared plaza. The two cottages
    /// sit on opposite sides of the green, with extra footprint clearance so
    /// their deep projected roofs and facades do not crowd one another.
    /// </summary>
    private void PlanVillageLayout()
    {
        // Let the civic hall anchor one edge of the green, away from the trail hub.
        if (!AddDryVillageHouse(new Vector2I(4, 11), new Vector2I(10, 6), hall: true))
            AddDryVillageHouse(new Vector2I(4, 11), new Vector2I(9, 6), hall: true);

        // A cottage on each side gives the hall room to read as the landmark.
        // Each cottage keeps a traversable, furnished interior.
        AddDryVillageHouse(new Vector2I(2, 2), new Vector2I(7, 5));
        AddDryVillageHouse(new Vector2I(21, 4), new Vector2I(6, 5));

        // Step the courtyard inward where it meets the grass and keep the
        // travel lane between the hall, houses and resident clear.
        for (int y = 6; y <= 11; y++)
        for (int x = y is 6 or 11 ? 13 : 12; x <= (y is 6 or 11 ? 17 : 18); x++)
        {
            Vector2I cell = new(x, y);
            if (!IsDryBuildingFootprint(cell, Vector2I.One) || !_walkable[x, y]) continue;
            if (_generatedVillageHouses.Exists(h => new Rect2I(h.X, h.Y, h.Width, h.Height).HasPoint(cell)))
                continue;
            SetGround(x, y, "stone");
        }

        // A little cultivated patch gives the settlement an inhabited edge.
        // Leave it meadow where the connector or projected water crosses.
        Vector2I field = new(23, 12);
        Vector2I fieldSize = new(4, 3);
        if (IsDryBuildingFootprint(field, fieldSize))
        {
            bool clear = true;
            for (int y = field.Y; y < field.Y + fieldSize.Y && clear; y++)
            for (int x = field.X; x < field.X + fieldSize.X; x++)
            {
                if (IsConnector(x, y)) { clear = false; break; }
                foreach (var house in _generatedVillageHouses)
                    if (x >= house.X - 2 && x < house.X + house.Width + 2
                        && y >= house.Y - 2 && y < house.Y + house.Height + 2)
                    { clear = false; break; }
                if (!clear) break;
            }
            if (clear)
            {
                _villageGarden = new Rect2I(field, fieldSize);
                for (int y = field.Y; y < field.Y + fieldSize.Y; y++)
                for (int x = field.X; x < field.X + fieldSize.X; x++)
                    SetGround(x, y, "tilled");
            }
        }
    }
}
