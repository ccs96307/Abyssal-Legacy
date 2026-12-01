using Godot;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    /// <summary>Furnishes a large village interior by room role, always leaving a clear route from the door.</summary>
    private void DressVillageInterior(int x, int y, int width, int height, bool hall, string role = "home")
    {
        int doorY = y + height - 1;
        int interiorTop = y + 1;
        int interiorBottom = doorY - 1;
        int interiorWidth = width - 2;
        int interiorHeight = interiorBottom - interiorTop + 1;
        if (interiorWidth < 4 || interiorHeight < 3) return;

        // The middle two columns form the walk-in aisle. All solid furnishings stay in
        // side bays so the doorway never opens onto an unwalkable pile of props.
        int aisleLeft = x + width / 2 - 1;
        int leftBay = x + 1;
        int rightBay = x + width - 3;
        float artScale = SunlitCamp.PixelScale * (TileSize / (float)CreativeTownCatalog.Cell);

        string normalizedRole = hall ? "hall" : (role ?? "home").Trim().ToLowerInvariant();
        if (interiorWidth < 6)
        {
            // Emergency narrow lots are kept sparse rather than blocking their only aisle.
            PlaceInteriorFurniture("chest", leftBay, interiorTop, 1, 1, artScale, blocks: true);
            PlaceInteriorFurniture("lantern", rightBay + 1, interiorTop, 1, 1, artScale, blocks: true);
            PlaceInteriorFurniture("rug", aisleLeft, interiorBottom, 2, 1, artScale, blocks: false);
            return;
        }
        if (normalizedRole is "hall" or "town_hall")
        {
            PlaceInteriorFurniture("rug", aisleLeft, interiorBottom, 2, 1, artScale, blocks: false);
            PlaceInteriorFurniture("table", leftBay + 1, interiorTop, 2, 1, artScale, blocks: true);
            PlaceInteriorFurniture("cabinet", rightBay + 1, interiorTop, 1, 1, artScale, blocks: true);
            PlaceInteriorFurniture("chest", leftBay, interiorBottom - 1, 1, 1, artScale, blocks: true);
            PlaceInteriorFurniture("lantern", rightBay + 1, interiorBottom - 1, 1, 1, artScale, blocks: true);
            return;
        }

        switch (normalizedRole)
        {
            case "inn":
                PlaceInteriorFurniture("bed", leftBay, interiorTop, 2, 2, artScale, blocks: true);
                PlaceInteriorFurniture("bed", rightBay, interiorTop, 2, 2, artScale, blocks: true);
                PlaceInteriorFurniture("hearth", leftBay, interiorBottom - 1, 2, 1, artScale, blocks: true);
                PlaceInteriorFurniture("rug", aisleLeft, interiorBottom, 2, 1, artScale, blocks: false);
                break;

            case "shop":
                PlaceInteriorFurniture("cabinet", leftBay, interiorTop, 1, 2, artScale, blocks: true);
                PlaceInteriorFurniture("cabinet", rightBay + 1, interiorTop, 1, 2, artScale, blocks: true);
                PlaceInteriorFurniture("table", leftBay, interiorBottom - 1, 2, 1, artScale, blocks: true);
                PlaceInteriorFurniture("chest", rightBay, interiorBottom - 1, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("rug", aisleLeft, interiorBottom, 2, 1, artScale, blocks: false);
                break;

            case "workshop":
                PlaceInteriorFurniture("workbench", leftBay, interiorTop, 2, 1, artScale, blocks: true);
                PlaceInteriorFurniture("chest", rightBay, interiorTop, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("hearth", rightBay, interiorTop + 1, 2, 1, artScale, blocks: true);
                PlaceInteriorFurniture("cabinet", leftBay, interiorBottom - 1, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("rug", aisleLeft, interiorBottom, 2, 1, artScale, blocks: false);
                break;

            case "storehouse":
                PlaceInteriorFurniture("chest", leftBay, interiorTop, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("cabinet", leftBay + 1, interiorTop, 1, 2, artScale, blocks: true);
                PlaceInteriorFurniture("chest", rightBay + 1, interiorTop, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("cabinet", rightBay, interiorTop + 1, 1, 2, artScale, blocks: true);
                PlaceInteriorFurniture("chest", leftBay, interiorBottom - 1, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("rug", aisleLeft, interiorBottom, 2, 1, artScale, blocks: false);
                break;

            case "shrine":
                PlaceInteriorFurniture("cabinet", leftBay, interiorTop, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("cabinet", rightBay + 1, interiorTop, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("table", leftBay, interiorBottom - 1, 2, 1, artScale, blocks: true);
                PlaceInteriorFurniture("table", rightBay, interiorBottom - 1, 2, 1, artScale, blocks: true);
                PlaceInteriorFurniture("rug", aisleLeft, interiorTop + 1, 2, 1, artScale, blocks: false);
                break;

            default: // home
                PlaceInteriorFurniture("bed", leftBay, interiorTop, 2, 2, artScale, blocks: true);
                PlaceInteriorFurniture("hearth", rightBay, interiorTop, 2, 1, artScale, blocks: true);
                PlaceInteriorFurniture("chest", rightBay, interiorTop + 1, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("potted_plant", leftBay, interiorBottom - 1, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("cabinet", rightBay + 1, interiorBottom - 1, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("table", leftBay + 1, interiorBottom - 1, 1, 1, artScale, blocks: true);
                PlaceInteriorFurniture("rug", aisleLeft, interiorBottom, 2, 1, artScale, blocks: false);
                break;
        }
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
        // Only the fixture's real floor footprint becomes non-walkable.
        for (int cy = cellY; cy < cellY + footprintHeight; cy++)
        for (int cx = cellX; cx < cellX + footprintWidth; cx++)
            if (InBounds(new Vector2I(cx, cy))) _walkable[cx, cy] = false;
    }
}
