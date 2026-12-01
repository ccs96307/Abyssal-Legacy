using AbyssalLegacy.Art;
using Godot;

namespace AbyssalLegacy;

/// <summary>World-space hearth animation with independently phased flame and light.</summary>
internal partial class DungeonFlame : AnimatedSprite2D
{
    private const int FrameCount = 8;
    private static SpriteFrames? _frames;
    private PointLight2D _light = null!;
    private float _phase;
    private float _energy;

    public static void Place(Node2D fixture, Vector2 origin, float scale, Texture2D glow, float radius, float energy)
    {
        _frames ??= LoadFrames();
        float variation = Mathf.Abs(fixture.Position.X * .137f + fixture.Position.Y * .223f);
        var flame = new DungeonFlame
        {
            Name = "TorchFlame", Position = origin, Scale = Vector2.One * scale, SpriteFrames = _frames,
            Animation = "burn", TextureFilter = TextureFilterEnum.Nearest,
            _phase = variation % Mathf.Tau, _energy = energy,
        };
        flame._light = new PointLight2D
        {
            Position = origin + new Vector2(0, -3), Texture = glow, TextureScale = radius,
            Color = new Color("#ffb26c"), Energy = energy,
        };
        fixture.AddChild(flame._light);
        fixture.AddChild(flame);
        flame.Play("burn");
        flame.SetFrameAndProgress((int)variation % FrameCount, 0);
    }

    private static SpriteFrames LoadFrames()
    {
        using var sheet = GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Firepit/flame_cels.png");
        var frames = new SpriteFrames();
        frames.AddAnimation("burn");
        frames.SetAnimationSpeed("burn", 7);
        frames.SetAnimationLoopMode("burn", SpriteFrames.LoopMode.Linear);
        Vector2I size = new(sheet.GetWidth() / FrameCount, sheet.GetHeight());
        for (int i = 0; i < FrameCount; i++)
        {
            using var region = PixelArtFactory.MakeRegion(sheet, size, i, 0);
            frames.AddFrame("burn", region);
        }
        return frames;
    }

    public override void _Process(double delta)
    {
        _phase = (_phase + (float)delta * 5.2f) % Mathf.Tau;
        _light.Energy = _energy * (1f + .11f * Mathf.Sin(_phase) + .055f * Mathf.Sin(3 * _phase + .7f));
    }
}
