using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private const string CampVariants = "SunlitCamp/Native27/Variants/";
    private const string VergeAssets = "Overworld/Regions/";

    private void ScatterMeadowFlowers(RandomNumberGenerator rng, int count)
    {
        for (int index = 0; index < count; index++)
        {
            var cell = new Vector2I(rng.RandiRange(2, 27), rng.RandiRange(2, 17));
            if (!IsWalkableCell(cell) || IsConnector(cell.X, cell.Y)) continue;
            string variant = index % 3 == 0 ? "Flowers_46.png" : "Flowers_34.png";
            PlaceNativeProp(CampVariants + variant, cell, Vector2I.One);
            var flower = _depthSprites[^1];
            flower.Position = ((Vector2)cell + Vector2.One * .5f) * TileSize;
            flower.AddToGroup("surface_wildflowers");
        }
    }

    private void DressTerrainVerge(RandomNumberGenerator rng)
    {
        if (_kind == "camp")
        {
            PlaceBank("ridge_long", new Vector2I(1, 4), 5);
            PlaceBank("ridge_bend", new Vector2I(7, 5), 4, flip: true);
            PlaceBank("ridge_bend", new Vector2I(18, 4), 4);
            PlaceBank("ridge_long", new Vector2I(24, 5), 5, flip: true);
            return;
        }

        if (_kind is not ("plains" or "forest" or "highland" or "coast" or "marsh")) return;
        if (_kind is "highland" or "forest")
        {
            for (int index = 0; index < 5; index++)
            {
                var cell = new Vector2I(rng.RandiRange(1, 24), rng.RandiRange(2, 15));
                bool bend = rng.Randf() < .5f;
                PlaceBank(bend ? "ridge_bend" : "ridge_long", cell, bend ? 4 : 5, index % 2 == 0);
            }
        }

        for (int index = 0; index < 9; index++)
        {
            var cell = new Vector2I(rng.RandiRange(1, 27), rng.RandiRange(1, 18));
            if (!IsWalkableCell(cell) || IsConnector(cell.X, cell.Y)) continue;
            string file = VergeAssets + (index % 4 == 0 ? "ridge_stones.png" : "ridge_ferns.png");
            if (ResourceLoader.Exists("res://Assets/Art/" + file))
                PlaceNativeProp(file, cell, Vector2I.One, flip: index % 2 == 0);
        }
    }

    private void PlaceBank(string name, Vector2I anchor, int frontage, bool flip = false)
    {
        var footprint = new Vector2I(frontage, 1);
        string file = VergeAssets + name + ".png";
        if (!ResourceLoader.Exists("res://Assets/Art/" + file) || !CanPlaceFeature(anchor, footprint)) return;
        PlaceNativeProp(file, anchor, footprint, flip);
        // Reserve only the exposed rock face. Its narrow grassy crest stays scenery.
        for (int x = anchor.X + 1; x < anchor.X + frontage - 1; x++)
            _walkable[x, anchor.Y] = false;
    }

    private void PlaceNativeProp(string file, Vector2I anchor, Vector2I footprint, bool flip = false)
    {
        PlaceTexture(file, anchor, footprint, blocks: false);
        var sprite = _depthSprites[^1];
        sprite.Scale = Vector2.One * SunlitCamp.PixelScale;
        sprite.FlipH = flip;
    }
}
