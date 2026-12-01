using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private Texture2D? VillageFacade(bool hall, string role)
    {
        string material = role is "storehouse" or "shrine" ? "limestone"
            : role is "workshop" or "shop" ? "walnut"
            : (hall, _villageStyle, _villageDistrict) switch
            {
                (true, VillageStyle.Stonecross, _) or (_, VillageStyle.Stonecross, SettlementDistrict.Core) => "limestone",
                (_, _, SettlementDistrict.Trade) or (true, VillageStyle.Riverside, _) => "walnut",
                _ => "oak",
            };
        string path = RegionArt + "village_facade_" + material + ".png";
        return ResourceLoader.Exists(path) ? Load(path) : null;
    }

    private Sprite2D AddVillageBackWall(Texture2D texture, int x, int y, int width)
    {
        var source = (Vector2I)texture.GetSize();
        var wall = AddAtlasSprite(texture, new Rect2I(Vector2I.Zero, source),
            new Vector2((x + width * .5f) * TileSize, (y + 1f) * TileSize), "VillageInteriorBackWall");
        wall.Scale = new Vector2(width * TileSize / (float)source.X, TileSize * 2 * VillageFacadeHeightScale / source.Y);
        wall.Modulate = new Color("#cebaa1");
        return wall;
    }

    private void AddVillageFacade(Texture2D texture, int x, int width, int doorX, int doorY, int doorWidth,
        List<Sprite2D> frontWall)
    {
        Vector2I sourceSize = (Vector2I)texture.GetSize();
        int seam = sourceSize.X / 2;
        float baseline = (doorY + 1f) * TileSize;
        const float facadeHeight = TileSize * 2 * VillageFacadeHeightScale;
        void HangPanel(int start, int end, Rect2I cut)
        {
            float panelWidth = (end - start) * TileSize;
            if (panelWidth <= 0) return;
            var sprite = AddAtlasSprite(texture, cut,
                new Vector2((start + end) * .5f * TileSize, baseline), "VillageFacade");
            sprite.Scale = new Vector2(panelWidth / cut.Size.X, facadeHeight / cut.Size.Y);
            frontWall.Add(sprite);
        }

        HangPanel(x, doorX, new Rect2I(0, 0, seam, sourceSize.Y));
        HangPanel(doorX + doorWidth, x + width,
            new Rect2I(seam, 0, sourceSize.X - seam, sourceSize.Y));

        // Seat the gate underneath the same lintel as the rest of the facade.
        // The translucent perimeter of the old gate otherwise shows grass.
        int beamSourceHeight = sourceSize.Y / 4;
        var lintel = AddAtlasSprite(texture, new Rect2I(sourceSize.X / 8, 0,
            sourceSize.X * 3 / 4, beamSourceHeight),
            new Vector2((doorX + doorWidth * .5f) * TileSize, baseline), "VillageLintel");
        const float lintelHeight = 36f;
        lintel.Scale = new Vector2(doorWidth * TileSize / (float)(sourceSize.X * 3 / 4),
            lintelHeight / beamSourceHeight);
        lintel.Offset -= new Vector2(0, (facadeHeight - lintelHeight) / lintel.Scale.Y);
        frontWall.Add(lintel);
    }
}
