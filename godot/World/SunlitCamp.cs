using Godot;

namespace AbyssalLegacy;

/// <summary>The entrance is an authored meadow on the same 48-pixel grid as the dungeon.</summary>
public static class SunlitCamp
{
    private const string Art = "res://Assets/Art/SunlitCamp";
    private const string NativeArt = $"{Art}/Native27";
    public const float PixelScale = 48f / 27f;
    // The atlas is twenty by twelve map tiles. The south fork meets the east-west trail at spawn.
    public static readonly Vector2 AtlasOrigin = new(-456, -360);
    public static readonly Vector2 AtlasSize = new(960, 576);
    public static readonly Rect2I PlayableCells = new(-9, -2, 19, 7);
    public static readonly Vector2 KeeperOffset = new(-115, 12);

    public static void SetCamera(Camera2D camera, Vector2 spawn)
    {
        var corner = spawn + AtlasOrigin;
        camera.Zoom = Vector2.One * 1.18f;
        camera.Position = new Vector2(0, -48 * Main.SurfaceActorUnit);
        camera.LimitLeft = (int)corner.X;
        camera.LimitTop = (int)corner.Y;
        camera.LimitRight = (int)(corner.X + AtlasSize.X);
        camera.LimitBottom = (int)(corner.Y + AtlasSize.Y);
    }

    public static void Dress(Node2D world, DungeonWorld map, Node2D hero, Node2D keeper)
    {
        Vector2 origin = map.GetSpawnPosition();
        bool campaignReveal = map.UseOverworldSurface;
        var wind = GD.Load<GDScript>("res://Art/CampAtmosphere.gd").New().As<Node2D>();
        wind.Name = "CampAtmosphere";
        world.AddChild(wind);

        var tiles = new TileSet { TileSize = new Vector2I(27, 27) };
        string ridgePath = map.UseOverworldSurface
            ? "res://Assets/Art/Overworld/Regions/camp_ridge_join.png"
            : $"{NativeArt}/Ground/Ridge.png";
        var atlas = new TileSetAtlasSource {
            Texture = GD.Load<Texture2D>(ridgePath),
            TextureRegionSize = tiles.TileSize
        };
        int id = tiles.AddSource(atlas);
        var ground = new TileMapLayer {
            Name = "RidgeMeadow", TileSet = tiles, Position = origin + AtlasOrigin,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ZIndex = -9,
            Scale = Vector2.One * PixelScale,
            CollisionEnabled = false, NavigationEnabled = false
        };
        for (int y = 0; y < 12; y++)
        for (int x = 0; x < 20; x++)
        {
            var cell = new Vector2I(x, y);
            atlas.CreateTile(cell);
            ground.SetCell(cell, id, cell);
        }
        world.AddChild(ground);
        wind.Call("register_dapple", ground, .68f);

        var shadowGradient = new Gradient {
            Offsets = new[] { 0f, .60f, 1f },
            Colors = new[] { new Color(.12f,.16f,.17f,.38f), new Color(.12f,.18f,.17f,.27f), new Color(.12f,.18f,.17f,0) }
        };
        var shadow = new GradientTexture2D {
            Width = 96, Height = 96, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1,.5f), Gradient = shadowGradient
        };
        void Shade(Node2D parent, Vector2 at, float width, float height, bool follow = false)
        {
            parent.AddChild(new Sprite2D {
                Texture = shadow, Position = at, Scale = new Vector2(width/96, height/96),
                ZIndex = follow ? -1 : -4, TextureFilter = CanvasItem.TextureFilterEnum.Linear
            });
        }
        void Place(string name, string piece, float x, float y, float scale, string? motion, float windStrength, float solidWidth = 0, bool flip = false)
        {
            string suffix = Mathf.RoundToInt(scale * 100).ToString();
            string variant = piece == "Pennant"
                ? $"{NativeArt}/Variants/Pennant_{suffix}_Base.png"
                : $"{NativeArt}/Variants/{piece}_{suffix}.png";
            Texture2D texture = GD.Load<Texture2D>(variant);
            float renderScale = PixelScale;
            float h = texture.GetHeight() * renderScale;
            float w = texture.GetWidth() * renderScale;
            var at = origin + new Vector2(x,y);
            var prop = new Sprite2D {
                Name = name, Texture = texture, Position = at, Centered = true, FlipH = flip,
                Scale = Vector2.One * renderScale, Offset = new Vector2(0, -texture.GetHeight() * .48f),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest
            };
            world.AddChild(prop);
            if (campaignReveal && (motion is null || piece == "Pennant"))
                prop.Material = OverworldRegionVisual.TravelerMaterial;
            if (piece == "Pennant")
            {
                var cloth = new Sprite2D {
                    Name = "PennantCloth", Texture = GD.Load<Texture2D>($"{NativeArt}/Variants/Pennant_{suffix}_Cloth.png"),
                    Position = Vector2.Zero, Centered = true, Offset = prop.Offset,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ZIndex = prop.ZIndex + 1
                };
                prop.AddChild(cloth);
                wind.Call("register_prop", cloth, "banner", windStrength, default(Variant), campaignReveal);
            }
            Shade(world, at + new Vector2(w * .055f, -1), w * .90f, Mathf.Max(6, h * .18f));
            if (motion is not null && piece != "Pennant")
            {
                if (piece is "Clothesline" or "Tent")
                    wind.Call("register_prop", prop, motion, windStrength, GD.Load<Texture2D>($"{NativeArt}/Variants/{piece}_{Mathf.RoundToInt(scale * 100)}_Motion.png"), campaignReveal);
                else wind.Call("register_prop", prop, motion, windStrength, default(Variant), campaignReveal);
            }
            if (piece == "Tree")
                wind.Call("add_canopy_shadow", at + new Vector2(w * .19f, -h * .09f), new Vector2(w * .69f, h * .26f), .79f);
            if (solidWidth <= 0) return;
            var collision = new StaticBody2D { Name = $"{name}Footprint", CollisionLayer = 1, CollisionMask = 0, Position = at + new Vector2(0,-6) };
            collision.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(solidWidth, piece == "Tent" ? 32 : 14) } });
            world.AddChild(collision);
        }
        void PlaceFlowers(string name, float x, float y, float scale, float windStrength, bool flip = false, Vector2? perchOffset = null)
        {
            var texture = GD.Load<Texture2D>($"{NativeArt}/Variants/Flowers_{Mathf.RoundToInt(scale * 100)}.png");
            var clump = new BladeCuttableFlowers { Name = name, Position = origin + new Vector2(x, y), ZIndex = -2 };
            clump.Configure(texture, flip);
            clump.SetWindController(wind);
            clump.SetCampPerchOffset(perchOffset);
            world.AddChild(clump);
            float w = texture.GetWidth() * PixelScale;
            float h = texture.GetHeight() * PixelScale;
            clump.SetFootprintShadow(shadow, new Vector2(w * .055f, -1), w * .90f, Mathf.Max(6, h * .18f));
            wind.Call("register_prop", clump.MotionSprite, "flowers", windStrength);
        }

        for (int i = 0; i < 12; i++)
            Place($"SouthFence{i}", "Fence", -440 + 79 * i, 211, 1f, null, 0, 75);
        // Sparse, grounded grass tufts on the open trail verge. These are live
        // sword contacts, so each one disappears with a brief leaf scatter.
        foreach (var tuft in new[] {
            new Vector2(-223, 126), new Vector2(-190, 147), new Vector2(-36, 144),
            new Vector2(38, 122), new Vector2(132, 92), new Vector2(184, 61),
            new Vector2(224, 131), new Vector2(-259, 73), new Vector2(265, 56),
            new Vector2(-105, 177), new Vector2(78, 183), new Vector2(343, 173)
        })
            world.AddChild(new BladeCuttableGrass { Name = "CuttableGrass", Position = origin + tuft, ZIndex = -2 });
        Place("RidgeTent", "Tent", -165, -21, 1.22f, "tent", 1.15f, 116);
        var firePosition = origin + new Vector2(-75, 28);
        var fireBase = GD.Load<Texture2D>($"{Art}/Firepit/firepit_base.png");
        var firepit = new Sprite2D {
            Name = "Campfire", Texture = fireBase, Position = firePosition, Centered = true,
            Scale = Vector2.One * PixelScale, Offset = new Vector2(0, -fireBase.GetHeight() * .48f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ZIndex = 0
        };
        world.AddChild(firepit);
        var fireCollision = new StaticBody2D {
            CollisionLayer = 1, CollisionMask = 0, Position = firePosition + new Vector2(0, -6)
        };
        fireCollision.AddChild(new CollisionShape2D {
            Shape = new RectangleShape2D { Size = new Vector2(24, 14) }
        });
        world.AddChild(fireCollision);
        world.AddChild(new CampFireAnimation {
            Name = "CampfireFlame", Position = firepit.Position, Scale = firepit.Scale,
            Offset = firepit.Offset, ZIndex = firepit.ZIndex
        });
        Shade(world, firePosition + new Vector2(fireBase.GetWidth() * PixelScale * .055f, -1),
            fireBase.GetWidth() * PixelScale * .90f, Mathf.Max(6, fireBase.GetHeight() * PixelScale * .18f));
        // Keep the fire glow in world space and render the campaign clock's day/night ambience.
        world.AddChild(new CampFireLighting { Name = "CampFireLighting", Position = origin + new Vector2(-75, 18), UseWorldAmbient = map.UseOverworldSurface });
        Place("WestSupplies", "Crates", -213, 32, .54f, null, 0, 30);
        var stairOffset = map.GetDescentPosition() - origin;
        Place("DescentShelter", "Gate", stairOffset.X, stairOffset.Y - 8, 1.17f, null, 0, 72);
        Place("TrailPennant", "Pennant", 154, -36, .77f, "banner", 1.0f, 6);
        Place("OldOak", "Tree", -302, 115, 1.32f, "tree", 1.12f, 38);
        Place("EastOak", "Tree", 344, 108, 1.16f, "tree", .91f, 38, true);
        Place("WestHazel", "Tree", -412, -46, .71f, "tree", .80f, 19, true);
        Place("FarHazel", "Tree", 412, -94, .82f, "tree", .89f, 21);
        Place("LowerOak", "Tree", 294, 263, 1.18f, "tree", .98f, 40);
        Place("LowerHazel", "Tree", -307, 269, 1.32f, "tree", 1.05f, 37, true);
        PlaceFlowers("WesternFlowers", -72, 94, .46f, 1.0f, perchOffset: new Vector2(-73, 72));
        PlaceFlowers("EasternFlowers", 82, 63, .38f, .90f, true, new Vector2(83, 47));
        PlaceFlowers("HillsideFlowers", 89, -83, .27f, .82f, perchOffset: new Vector2(89, -95));
        PlaceFlowers("TentFlowers", -271, -35, .34f, .85f, perchOffset: new Vector2(-265, -48));
        PlaceFlowers("WaysideFlowers", 310, -20, .38f, .98f);
        Place("DryingLine", "Clothesline", -152, 134, .79f, "clothesline", 1.32f);
        world.AddChild(new CampWildlife { Name = "CampWildlife", Position = origin, ShowValley = !map.UseOverworldSurface });
        Shade(hero, new Vector2(2,-2) * Main.SurfaceActorUnit, 43 * Main.SurfaceActorUnit, 13 * Main.SurfaceActorUnit, true);
        Shade(keeper, new Vector2(2,-2) * Main.SurfaceActorUnit, 43 * Main.SurfaceActorUnit, 13 * Main.SurfaceActorUnit, true);
    }
}
