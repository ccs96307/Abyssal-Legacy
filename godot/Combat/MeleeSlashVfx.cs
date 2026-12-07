using Godot;
using AbyssalLegacy.Art;
namespace AbyssalLegacy.Combat;

/// <summary>Contact sparks and camera impulse on impact. The weapon itself draws the swing trail.</summary>
public partial class MeleeSlashVfx : Node2D
{
    [Export] public NodePath ControllerPath { get; set; } = new("..");
    private PlayerCombatController? _controller;
    private Texture2D _spark = null!;
    private Vector2 _direction, _impactWorld;
    private float _impact, _shake;
    private Camera2D? _camera;
    private const float ImpactDuration = .145f;

    public override void _Ready()
    {
        _controller = GetNodeOrNull<PlayerCombatController>(ControllerPath);
        if (_controller is null) return;
        TextureFilter = TextureFilterEnum.Nearest;
        _camera = _controller.GetNodeOrNull<Camera2D>("Camera2D");
        _spark = GD.Load<Texture2D>("res://Assets/Art/FX/impact_sheet.png");
        _controller.AttackStarted += dir => _direction = dir.Normalized();
        var hero = _controller.GetNodeOrNull<RpgMakerCharacterAnimator>("RpgMakerCharacterAnimator");
        _controller.AttackHit += (target, damage, point) => {
            _impactWorld = point + (hero?.StrikePlaneOffset ?? Vector2.Up * 16);
            _impact = ImpactDuration;
            _shake = target is AbyssalGuardian ? 3.1f : 1.9f;
            QueueRedraw();
        };
    }

    public override void _Process(double delta)
    {
        if (_impact <= 0) return;
        float dt = (float)delta;
        _impact = Mathf.Max(0, _impact - dt);
        if (_camera is not null)
        {
            var t = _impact / ImpactDuration;
            _camera.Offset = _direction * (Mathf.Cos((1 - t) * 6.7f) * t * t * _shake * (_controller?.WorldUnit ?? 1));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_impact > 0)
        {
            var frame = Mathf.Min(3, (int)((1 - _impact / ImpactDuration) * 4));
            float unit = _controller?.WorldUnit ?? 1;
            DrawTextureRectRegion(_spark, new Rect2(ToLocal(_impactWorld) - Vector2.One * (26 * unit), Vector2.One * (52 * unit)),
                new Rect2(frame * 32,0,32,32));
        }
    }
}
