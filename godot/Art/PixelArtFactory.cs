using Godot;

namespace AbyssalLegacy.Art;

/// <summary>Builds crisp nearest-filtered sprite animations from authored pixel atlases.</summary>
public static class PixelArtFactory
{
    public static void ApplyPixelRules(CanvasItem item)
    {
        item.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        item.TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled;
    }

    public static AnimatedSprite2D CreateDirectionalSprite(
        string texturePath, Vector2I frameSize, int framesPerDirection = 4,
        float framesPerSecond = 8f, Vector2? scale = null)
    {
        var texture = GD.Load<Texture2D>(texturePath)
            ?? throw new System.InvalidOperationException($"Pixel art texture not found: {texturePath}");
        var sprite = new AnimatedSprite2D { Name = "AnimatedPixelSprite" };
        ApplyPixelRules(sprite);
        if (scale.HasValue) sprite.Scale = scale.Value;
        sprite.SpriteFrames = BuildDirectionalFrames(texture, frameSize, framesPerDirection, framesPerSecond);
        sprite.Animation = "idle_down";
        sprite.Play();
        return sprite;
    }

    public static AnimatedSprite2D CreateLoopSprite(
        string texturePath, Vector2I frameSize, int frameCount,
        float framesPerSecond, Vector2? scale = null)
    {
        var texture = GD.Load<Texture2D>(texturePath)
            ?? throw new System.InvalidOperationException($"Pixel art texture not found: {texturePath}");
        var sprite = new AnimatedSprite2D { Name = "AnimatedPixelSprite" };
        ApplyPixelRules(sprite);
        if (scale.HasValue) sprite.Scale = scale.Value;
        sprite.SpriteFrames = BuildLoopFrames(texture, frameSize, frameCount, framesPerSecond);
        sprite.Animation = "idle";
        sprite.Play();
        return sprite;
    }

    public static SpriteFrames BuildDirectionalFrames(Texture2D texture, Vector2I frameSize, int frameCount, float fps)
    {
        string[] directions = ["down", "left", "right", "up"];
        var frames = new SpriteFrames();
        foreach (string direction in directions)
        {
            int row = System.Array.IndexOf(directions, direction);
            string walk = $"walk_{direction}";
            frames.AddAnimation(walk);
            frames.SetAnimationSpeed(walk, fps);
            frames.SetAnimationLoopMode(walk, SpriteFrames.LoopMode.Linear);
            for (int col = 0; col < frameCount; col++)
                frames.AddFrame(walk, MakeRegion(texture, frameSize, col, row));

            string idle = $"idle_{direction}";
            frames.AddAnimation(idle);
            frames.SetAnimationSpeed(idle, 1f);
            frames.SetAnimationLoopMode(idle, SpriteFrames.LoopMode.Linear);
            frames.AddFrame(idle, MakeRegion(texture, frameSize, 0, row));
        }
        return frames;
    }

    public static SpriteFrames BuildLoopFrames(Texture2D texture, Vector2I frameSize, int frameCount, float fps, int row = 0)
    {
        var frames = new SpriteFrames();
        frames.AddAnimation("idle");
        frames.SetAnimationSpeed("idle", fps);
        frames.SetAnimationLoopMode("idle", SpriteFrames.LoopMode.Linear);
        for (int col = 0; col < frameCount; col++)
            frames.AddFrame("idle", MakeRegion(texture, frameSize, col, row));
        return frames;
    }

    public static AtlasTexture MakeRegion(Texture2D texture, Vector2I frameSize, int column, int row) => new()
    {
        Atlas = texture,
        Region = new Rect2(column * frameSize.X, row * frameSize.Y, frameSize.X, frameSize.Y),
        FilterClip = true,
    };
}
