using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private const string CampVariants = "SunlitCamp/Native27/Variants/";
    private const string VergeAssets = "Overworld/Regions/";

    private void ScatterMeadowFlowers(int seed)
    {
        // Sample a continuous world-space field so flowers form loose drifts and
        // retain the same rhythm when a streamed region is rebuilt.
        for (int y = 1; y < RegionSizeCells.Y - 1; y++)
        for (int x = 1; x < RegionSizeCells.X - 1; x++)
        {
            int worldX = _coordinate.X * RegionSizeCells.X + x;
            int worldY = _coordinate.Y * RegionSizeCells.Y + y;
            uint hash = VegetationHash(worldX, worldY, seed, 0xF10A3u);
            float chance = .024f * (.18f + ClusterNoise(worldX, worldY, seed) * 1.8f)
                * BoundaryFade(x, y);
            if (UnitFloat(hash) >= chance) continue;
            var cell = new Vector2I(x, y);
            if (!IsWalkableCell(cell) || IsConnector(cell.X, cell.Y)
                || _ground[x, y] is not (Ground.Meadow or Ground.Damp)) continue;
            if (!SupportsMeadowPlants(cell)) continue;
            string variant = (hash % 4u) == 0u ? "Flowers_46.png" : "Flowers_34.png";
            PlaceNativeProp(CampVariants + variant, cell, Vector2I.One);
            var flower = _depthSprites[^1];
            flower.Position = ((Vector2)cell + Vector2.One * .5f) * TileSize;
            flower.AddToGroup("surface_wildflowers");
        }
    }

    private void DressTerrainVerge(RandomNumberGenerator rng, int seed)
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

        // Small ground accents gather in low frequency patches. Hashing world
        // cells keeps placement deterministic across streaming and chunk seams.
        for (int y = 1; y < RegionSizeCells.Y - 1; y++)
        for (int x = 1; x < RegionSizeCells.X - 1; x++)
        {
            int worldX = _coordinate.X * RegionSizeCells.X + x;
            int worldY = _coordinate.Y * RegionSizeCells.Y + y;
            uint hash = VegetationHash(worldX, worldY, seed, 0xA11CEu);
            float density = _kind switch
            {
                "forest" or "highland" => .022f,
                "marsh" => .014f,
                "coast" => .012f,
                _ => .014f,
            };
            float chance = density * (.2f + ClusterNoise(worldX, worldY, seed) * 2.1f)
                * BoundaryFade(x, y);
            if (UnitFloat(hash) >= chance) continue;
            var cell = new Vector2I(x, y);
            if (!IsWalkableCell(cell) || IsConnector(cell.X, cell.Y)
                || _ground[x, y] is not (Ground.Meadow or Ground.Damp or Ground.Sand)) continue;
            string decoration = _kind switch
            {
                "forest" => (hash & 7u) < 5u ? "ridge_ferns.png" : "ridge_stones.png",
                "highland" => (hash & 3u) == 0u ? "ridge_ferns.png" : "ridge_stones.png",
                "marsh" => "ridge_ferns.png",
                "coast" => (hash & 3u) == 0u ? "ridge_stones.png" : "ridge_ferns.png",
                "snowfield" or "drylands" => "ridge_stones.png",
                _ => (hash & 3u) == 0u ? "ridge_stones.png" : "ridge_ferns.png",
            };
            if (decoration == "ridge_ferns.png" && !SupportsMeadowPlants(cell)) continue;
            string file = VergeAssets + decoration;
            if (!ResourceLoader.Exists("res://Assets/Art/" + file)) continue;
            PlaceNativeProp(file, cell, Vector2I.One, flip: (hash & 0x100u) != 0u);
        }
    }

    private void PlaceBank(string name, Vector2I anchor, int frontage, bool flip = false)
    {
        var footprint = new Vector2I(frontage, 1);
        string file = VergeAssets + name + ".png";
        if (!ResourceLoader.Exists("res://Assets/Art/" + file) || !CanPlaceFeature(anchor, footprint)) return;
        PlaceNativeProp(file, anchor, footprint, flip);
        // Keep the rock face solid across its central span. The raised grass
        // above it can overlap a traveler passing behind the bank.
        ReserveProp(_depthSprites[^1], new Rect2I(anchor + Vector2I.Right, new Vector2I(frontage - 2, 1)), .79f, 14f);
    }

    private void PlaceNativeProp(string file, Vector2I anchor, Vector2I footprint, bool flip = false)
    {
        PlaceTexture(file, anchor, footprint, blocks: false);
        var sprite = _depthSprites[^1];
        sprite.Scale = Vector2.One * SunlitCamp.PixelScale;
        sprite.FlipH = flip;
    }
}
