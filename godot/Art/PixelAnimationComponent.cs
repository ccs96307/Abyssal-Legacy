using Godot;

namespace AbyssalLegacy.Art;

/// <summary>Small reusable direction/state adapter for an AnimatedSprite2D child.</summary>
public partial class PixelAnimationComponent : Node
{
    [Export] public NodePath SpritePath { get; set; } = new("..");
    [Export] public float DirectionDeadZone { get; set; } = 0.12f;
    private AnimatedSprite2D? _sprite;
    private string _facing = "down";
    private bool _moving;

    public override void _Ready()
    {
        _sprite = GetNodeOrNull<AnimatedSprite2D>(SpritePath);
        if (_sprite is null) GD.PushWarning($"{Name}: no AnimatedSprite2D at '{SpritePath}'.");
        else { PixelArtFactory.ApplyPixelRules(_sprite); PlayCurrent(); }
    }

    public void SetMotion(Vector2 velocity)
    {
        _moving = velocity.LengthSquared() > DirectionDeadZone * DirectionDeadZone;
        if (_moving)
            _facing = Mathf.Abs(velocity.X) > Mathf.Abs(velocity.Y)
                ? (velocity.X < 0 ? "left" : "right")
                : (velocity.Y < 0 ? "up" : "down");
        PlayCurrent();
    }

    public void Face(Vector2 direction)
    {
        if (direction.LengthSquared() <= DirectionDeadZone * DirectionDeadZone) return;
        _facing = Mathf.Abs(direction.X) > Mathf.Abs(direction.Y)
            ? (direction.X < 0 ? "left" : "right")
            : (direction.Y < 0 ? "up" : "down");
        PlayCurrent();
    }

    private void PlayCurrent()
    {
        if (_sprite?.SpriteFrames is null) return;
        string animation = $"{(_moving ? "walk" : "idle")}_{_facing}";
        if (_sprite.SpriteFrames.HasAnimation(animation) && _sprite.Animation != animation)
            _sprite.Play(animation);
    }
}
