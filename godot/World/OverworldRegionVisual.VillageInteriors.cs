using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    /// <summary>Furnishes an intact, roofed village interior while preserving the central route from its door.</summary>
    private void DressVillageInterior(int x, int y, int width, int height, bool hall)
    {
        int doorY = y + height - 1;
        int interiorTop = y + 1;
        int interiorBottom = doorY - 1;
        int centerLeft = x + width / 2 - 1;
        if (width < 5 || interiorBottom < interiorTop) return;

        float artScale = SunlitCamp.PixelScale * (TileSize / (float)CreativeTownCatalog.Cell);
        PlaceInteriorFurniture("rug", centerLeft, interiorBottom, 2, 1, artScale, blocks: false);

        if (hall)
        {
            PlaceInteriorFurniture("chest", x + 1, interiorTop, 1, 1, artScale, blocks: true);
            PlaceInteriorFurniture("table", x + width - 3, interiorTop, 2, 1, artScale, blocks: true);
            PlaceInteriorFurniture("chest", x + 1, interiorBottom, 1, 1, artScale, blocks: true);
            PlaceInteriorFurniture("cabinet", x + width - 2, interiorBottom, 1, 1, artScale, blocks: true);
            PlaceInteriorFurniture("lantern", x + width - 2, interiorTop + 1, 1, 1, artScale, blocks: true);
            return;
        }

        // Back wall furnishings keep the center two columns open as a clear walk-in lane.
        PlaceInteriorFurniture("bed", x + 1, interiorTop, 1, 2, artScale, blocks: true);
        PlaceInteriorFurniture("hearth", x + width - 3, interiorTop, 2, 1, artScale, blocks: true);
        PlaceInteriorFurniture("chest", x + width - 2, interiorTop + 1, 1, 1, artScale, blocks: true);
        PlaceInteriorFurniture("potted_plant", x + 1, interiorBottom, 1, 1, artScale, blocks: true);
        PlaceInteriorFurniture("cabinet", x + width - 2, interiorBottom, 1, 1, artScale, blocks: true);
    }

    private void PlaceInteriorFurniture(string id, int cellX, int cellY, int footprintWidth,
        int footprintHeight, float scale, bool blocks)
    {
        string path = $"res://Assets/Art/CreativeTown/Furniture/{id}.png";
        var texture = Load(path);
        if (texture is null) return;

        // Furniture art is bottom anchored and y-sorted with the house shell and actors.
        var sprite = new Sprite2D
        {
            Name = $"VillageInterior_{id}",
            Texture = texture,
            Position = new Vector2((cellX + footprintWidth * .5f) * TileSize,
                (cellY + footprintHeight) * TileSize),
            Offset = new Vector2(0, -texture.GetHeight() * .5f),
            Scale = Vector2.One * scale,
            ZIndex = id == "rug" ? -1 : 0,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        DepthLayer.AddChild(sprite);
        _depthSprites.Add(sprite);

        if (!blocks) return;
        // Only the actual floor cells under a blocking fixture become non-walkable.
        for (int cy = cellY; cy < cellY + footprintHeight; cy++)
        for (int cx = cellX; cx < cellX + footprintWidth; cx++)
            if (InBounds(new Vector2I(cx, cy))) _walkable[cx, cy] = false;
    }
}
