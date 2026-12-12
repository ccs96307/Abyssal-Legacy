using AbyssalLegacy.Application;
using Godot;
using System;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private static Texture2D? _dungeonWebTexture;
    private static Texture2D? _dungeonCrystalTexture;

    /// <summary>
    /// Adds quiet traces of the room's ecology along its perimeter. The center and the broad
    /// cross-room routes stay visually open; these props are deliberately non-solid.
    /// </summary>
    private void DressDungeonHabitats(DungeonHabitat[] habitats)
    {
        if (_worldRoot is null || _dungeon is not { } dungeon || habitats is null) return;

        for (int roomId = 0; roomId < Math.Min(habitats.Length, dungeon.GetRoomCount()); roomId++)
        {
            var bounds = dungeon.GetRoomBounds(roomId);
            if (bounds.Size.X < 8 || bounds.Size.Y < 8) continue;

            // Room-specific seed keeps ecology stable if unrelated generation rolls change.
            var rng = new Random(unchecked(_floorSeed ^ (roomId * 0x45D9F3B) ^ 0x2A71C9));
            var habitat = habitats[roomId];
            string[] palette = habitat switch
            {
                DungeonHabitat.Threshold => ["grave", "lever"],
                DungeonHabitat.RatWarren => ["crate", "lever"],
                DungeonHabitat.GoblinDen => ["crate", "brazier"],
                DungeonHabitat.Ossuary => ["grave", "grave", "lever"],
                DungeonHabitat.FungalGrotto => ["fungus", "spores", "fungus"],
                DungeonHabitat.WebbedCavern => ["grave", "lever"],
                DungeonHabitat.CrystalVault => ["lever", "grave"],
                DungeonHabitat.GuardianSanctum => ["grave", "brazier", "waystone"],
                _ => Array.Empty<string>(),
            };
            if (palette.Length == 0) continue;

            // Place a few asymmetric edge clusters, varying their count slightly by room.
            int clusterCount = habitat is DungeonHabitat.GuardianSanctum or DungeonHabitat.CrystalVault ? 3 : 2;
            for (int cluster = 0; cluster < clusterCount; cluster++)
            {
                // Keep the threshold room welcoming and the sanctum's central approach clear.
                int margin = habitat == DungeonHabitat.Threshold || habitat == DungeonHabitat.GuardianSanctum ? 3 : 2;
                int x = cluster % 2 == 0
                    ? bounds.Position.X + margin + rng.Next(0, 2)
                    : bounds.End.X - margin - 1 - rng.Next(0, 2);
                int y = cluster == 2
                    ? bounds.Position.Y + margin + rng.Next(0, 2)
                    : bounds.End.Y - margin - 1 - rng.Next(0, 2);
                var cell = new Vector2I(x, y);
                if (!dungeon.IsBuildableRoomFloor(cell) || dungeon.IsDoor(cell)) continue;

                Vector2 foot = DungeonWorld.CellCenter(cell);
                // Existing events, persistent markers, and carved furnishing accents retain priority.
                if (dungeon.FurnishingSites.Any(site => DungeonWorld.CellCenter(site).DistanceSquaredTo(foot) < 44 * 44)) continue;
                if (_worldMarkers.Any(marker => marker.GlobalPosition.DistanceSquaredTo(foot) < 62 * 62)) continue;

                string kind = palette[rng.Next(palette.Length)];
                if (kind == "crate")
                {
                    // WorkshopProp crates intentionally have a footprint; use the small dungeon
                    // barrel art directly for noninteractive, collision-free salvage instead.
                    _worldRoot.AddChild(new Sprite2D
                    {
                        Name = "HabitatSalvage",
                        Texture = GD.Load<Texture2D>("res://Assets/Art/DungeonTiles/Catacomb/Barrel.png"),
                        Position = foot + new Vector2(0, -8), Scale = Vector2.One * 0.38f,
                        TextureFilter = TextureFilterEnum.Nearest,
                    });
                }
                else
                {
                    var prop = WorkshopProp.Create(kind, foot);
                    prop.Solid = false;
                    prop.Scale = Vector2.One * (0.88f + (float)rng.NextDouble() * 0.18f);
                    prop.ZIndex = 0;
                    _worldRoot.AddChild(prop);
                }

                if (habitat == DungeonHabitat.WebbedCavern && cluster == 0)
                    AddHabitatAccent(_dungeonWebTexture ??= MakePixelWeb(), foot + new Vector2(-18, -6), 0.9f);
                else if (habitat == DungeonHabitat.CrystalVault && cluster == 0)
                    AddHabitatAccent(_dungeonCrystalTexture ??= MakePixelCrystalCluster(), foot + new Vector2(-14, -7), 1.05f);
            }
        }
    }

    private void AddHabitatAccent(Texture2D texture, Vector2 position, float scale)
    {
        if (_worldRoot is null) return;
        _worldRoot.AddChild(new Sprite2D
        {
            Name = "HabitatTrace",
            Texture = texture,
            Position = position,
            Scale = Vector2.One * scale,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = -1,
        });
    }

    // Fine, low-contrast strands read as an old corner web without becoming a bright decal.
    private static Texture2D MakePixelWeb()
    {
        using var image = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        var ink = new Color(0.55f, 0.65f, 0.68f, 0.78f);
        for (int y = 1; y < 31; y++)
        for (int x = 1; x < 31; x++)
        {
            double radius = Math.Sqrt(x * x + y * y);
            double angle = Math.Atan2(y, x);
            double spokes = Math.Abs(Math.Sin(angle * 8));
            bool radial = spokes < 0.055 && radius < 30;
            double ring = radius / 7.0;
            bool strand = Math.Abs(ring - Math.Round(ring)) < 0.09;
            if ((radial || strand) && radius > 2) image.SetPixel(x, y, ink);
        }
        return ImageTexture.CreateFromImage(image);
    }

    // Small cool quartz chips sit on the floor like a mineral seam, not a second shrine prop.
    private static Texture2D MakePixelCrystalCluster()
    {
        string[] rows =
        [
            "........................",
            "...........b............",
            "..........bb............",
            "..........cb.....b......",
            ".........cbb....bb......",
            ".........cbb...cbb......",
            "........cbbb..cbbb......",
            "........cbbb.ccbbb......",
            ".......cbbbbccbbbb......",
            ".......cbbbbcbbbb.......",
            "......cbbbbbcbbb........",
            "......cbbbbbcbb.........",
            ".....cbbbbbbc...........",
            ".....ccbbbbcc...........",
            "....ccccbbccc...........",
            "...cccccccccc...........",
            "..ccccccccccc...........",
            ".ddddddddddddd..........",
            "........................",
            "........................",
        ];
        using var image = Image.CreateEmpty(24, 20, false, Image.Format.Rgba8);
        var colors = new System.Collections.Generic.Dictionary<char, Color>
        {
            ['b'] = new Color("#a5e7ef"), ['c'] = new Color("#4da9bd"), ['d'] = new Color("#263f58"),
        };
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (colors.TryGetValue(rows[y][x], out var color)) image.SetPixel(x, y, color);
        return ImageTexture.CreateFromImage(image);
    }
}
