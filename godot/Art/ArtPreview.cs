using Godot;
using AbyssalLegacy.Art;

namespace AbyssalLegacy;

/// <summary>Standalone look-development board for reviewing runtime-imported art in Godot.</summary>
public partial class ArtPreview : Node2D
{
    private static readonly string[] Floors = ["ENTRANCE", "DUNGEON", "GOBLIN HOLD", "GLOOM CAVERN", "NECROPOLIS", "ABYSS GATE"];
    private readonly Color _background = new("#101824");
    private readonly Color _panel = new("#1b2633");
    private readonly Color _brass = new("#f3cc72");
    private readonly Color _text = new("#d3dfd4");

    public override void _Ready()
    {
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled;
        QueueRedraw();
        BuildFloorBoards();
        BuildCharacterBoard();
        BuildFxAndItemBoard();
        AddLabel("GODOT PIXEL ART REVIEW · 16px TILES / NEAREST FILTER", new Vector2(18, 12), 15, _brass, 610);
        AddLabel("48 PX HUMAN CAST   /   ENVIRONMENT AND FX STUDIES", new Vector2(20, 517), 11, new Color("#91a5b6"), 500);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, new Vector2(960, 540)), _background);
        for (int i = 0; i < 6; i++)
        {
            float y = 42 + i * 68;
            DrawRect(new Rect2(16, y, 580, 62), _panel);
            DrawRect(new Rect2(16, y, 3, 62), i == 5 ? new Color("#e0a9b5") : _brass);
        }
        DrawRect(new Rect2(612, 42, 332, 255), _panel);
        DrawRect(new Rect2(612, 308, 332, 190), _panel);
    }

    private void BuildFloorBoards()
    {
        int[] columns = [0, 1, 2, 3, 5, 7, 8, 9, 10, 11];
        for (int floor = 0; floor < 6; floor++)
        {
            string path = $"res://Assets/Art/Tiles/{floor:00}_{new[] { "entrance", "dungeon", "goblin", "cavern", "crypt", "abyss" }[floor]}_tiles.png";
            var texture = GD.Load<Texture2D>(path);
            if (texture is null) { GD.PushError($"Art preview missing tiles: {path}"); continue; }
            AddLabel(Floors[floor], new Vector2(26, 46 + floor * 68), 12, _text, 115);
            for (int i = 0; i < columns.Length; i++)
            {
                var region = PixelArtFactory.MakeRegion(texture, new Vector2I(16, 16), columns[i], floor % 8);
                var tile = new Sprite2D { Texture = region, Position = new Vector2(171 + i * 39, 71 + floor * 68), Scale = new Vector2(2, 2) };
                PixelArtFactory.ApplyPixelRules(tile);
                AddChild(tile);
            }
        }
    }

    private void BuildCharacterBoard()
    {
        AddLabel("ANIMATED CHARACTERS", new Vector2(628, 48), 12, _brass, 300);
        AddAnimated("res://Assets/Art/SwordReference/lpc_walk.png", new Vector2I(128, 128), 9, 4, 12, "walk_down", new Vector2(667, 93), 1.5f);
        AddLabel("ADVENTURER", new Vector2(636, 147), 10, _text, 90);
        AddCreaturePreview("goblin_archer", new Vector2(754, 138));
        AddLabel("GOBLIN ARCHER", new Vector2(714, 147), 10, _text, 90);
        AddCreaturePreview("goblin_captain", new Vector2(837, 138));
        AddLabel("GOBLIN CAPTAIN", new Vector2(797, 147), 10, _text, 90);
        AddAnimated("res://Assets/Art/Creatures/slime_sheet.png", new Vector2I(32, 24), 4, 1, 6, "idle", new Vector2(910, 120), 1.8f);
        AddLabel("SLIME", new Vector2(894, 147), 10, _text, 45);
        AddAnimated("res://Assets/Art/CharactersRpgMaker/mara_lpc_walk.png", new Vector2I(128, 128), 9, 4, 12, "walk_down", new Vector2(716, 216), 1.5f);
        AddLabel("CLERIC", new Vector2(689, 250), 10, _text, 90);
        AddAnimated("res://Assets/Art/Creatures/abyss_guardian_sheet.png", new Vector2I(64, 64), 4, 1, 5, "idle", new Vector2(838, 218), 1.1f);
        AddLabel("ABYSS GUARDIAN · IDLE LOOP", new Vector2(789, 258), 9, _text, 150);
    }

    private void AddCreaturePreview(string assetId, Vector2 position)
    {
        var actor = new Node2D { Position = position };
        actor.AddChild(new AnimatedSprite2D { Name = "CreatureSprite", Scale = Vector2.One * 1.5f });
        AddChild(actor);
        var animator = new CreatureAnimationComponent
        {
            AssetId = assetId,
            TexturePath = $"res://Assets/Art/CreaturesV3/{assetId}_actions.png",
        };
        actor.AddChild(animator);
        animator.SetMotion(Vector2.Down);
    }

    private void BuildFxAndItemBoard()
    {
        AddLabel("COMBAT FX", new Vector2(628, 314), 12, _brass, 120);
        var fx = GD.Load<Texture2D>("res://Assets/Art/FX/effects_atlas.png");
        if (fx is not null)
        {
            AddLoop(fx, 5, 0, 18, new Vector2(694, 365), 1.5f);
            AddLabel("SLASH", new Vector2(670, 395), 9, _text, 65);
            AddLoop(fx, 4, 1, 18, new Vector2(779, 365), 1.5f);
            AddLabel("IMPACT", new Vector2(755, 395), 9, _text, 65);
            AddLoop(fx, 4, 2, 12, new Vector2(862, 365), 1.5f);
            AddLabel("DODGE", new Vector2(839, 395), 9, _text, 65);
        }
        AddLabel("ITEM ATLAS", new Vector2(628, 431), 11, _brass, 120);
        var icons = GD.Load<Texture2D>("res://Assets/Art/Icons/items_atlas.png");
        if (icons is not null)
        {
            for (int i = 0; i < 7; i++)
            {
                var icon = new Sprite2D { Texture = PixelArtFactory.MakeRegion(icons, new Vector2I(24, 24), i % 4, i / 4), Position = new Vector2(698 + i * 29, 466), Scale = new Vector2(1.3f, 1.3f) };
                PixelArtFactory.ApplyPixelRules(icon);
                AddChild(icon);
            }
        }
    }

    private void AddAnimated(string path, Vector2I cell, int frames, int rows, float fps, string animation, Vector2 position, float scale)
    {
        var texture = GD.Load<Texture2D>(path);
        if (texture is null) { GD.PushError($"Art preview missing sprite sheet: {path}"); return; }
        AnimatedSprite2D sprite;
        if (rows > 1)
            sprite = PixelArtFactory.CreateDirectionalSprite(path, cell, frames, fps, new Vector2(scale, scale));
        else
            sprite = PixelArtFactory.CreateLoopSprite(path, cell, frames, fps, new Vector2(scale, scale));
        sprite.Position = position;
        sprite.Animation = animation;
        sprite.Play();
        AddChild(sprite);
    }

    private void AddLoop(Texture2D texture, int frames, int row, float fps, Vector2 position, float scale)
    {
        var sprite = new AnimatedSprite2D
        {
            SpriteFrames = PixelArtFactory.BuildLoopFrames(texture, new Vector2I(32, 32), frames, fps, row),
            Position = position,
            Scale = new Vector2(scale, scale),
        };
        PixelArtFactory.ApplyPixelRules(sprite);
        sprite.Play("idle");
        AddChild(sprite);
    }

    private void AddLabel(string text, Vector2 position, int size, Color color, int width)
    {
        var label = new Label { Text = text, Position = position, Size = new Vector2(width, 22), MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", size);
        AddChild(label);
    }
}
