using Godot;

namespace AbyssalLegacy.Combat;

/// <summary>Brings the equipped shield from the off hand up into a four-way guard.</summary>
internal partial class ShieldGuardVisual : Node2D
{
    private Sprite2D _shield = null!;
    private float _raised;
    private float _impact;
    private Color _edge = new("#ffe2a5");
    public float RaisedProgress => Mathf.SmoothStep(0, 1, _raised);

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        _shield = new Sprite2D
        {
            Name = "GuardShield",
            Texture = GD.Load<Texture2D>("res://Assets/Art/SwordReference/GearModules/shield_aegis_guard.png"),
        };
        AddChild(_shield);
        Hide();
    }

    public void Step(float delta, bool guarding, Vector2 facing, float nativeScale, bool highDetail, bool showShield)
    {
        _raised = Mathf.MoveToward(_raised, guarding ? 1 : 0, delta * (guarding ? 8.5f : 10f));
        _impact = Mathf.Max(0, _impact - delta * 5.4f);
        Visible = _raised > 0;
        if (!Visible) return;
        _shield.Visible = showShield;

        float amount = RaisedProgress;
        string pose = HeroSwordStroke.Facing(facing);
        (Vector2 hand, Vector2 raised, float tilt) = highDetail
            ? pose switch
            {
                "up" => (new Vector2(7.4f, -19), new Vector2(6, -25), -.14f),
                "left" => (new Vector2(-2.5f, -19), new Vector2(-9, -24), -.22f),
                "right" => (new Vector2(2.5f, -19), new Vector2(9, -24), .22f),
                _ => (new Vector2(-7.4f, -19), new Vector2(-6, -24), .10f),
            }
            : pose switch
            {
                "up" => (new Vector2(-13, -22), new Vector2(-8, -27), -.14f),
                "left" => (new Vector2(-10, -21), new Vector2(-13, -25), -.22f),
                "right" => (new Vector2(10, -21), new Vector2(13, -25), .22f),
                _ => (new Vector2(-13, -22), new Vector2(-7, -24), .10f),
            };
        Position = (hand.Lerp(raised, amount) - facing * _impact * 4) * nativeScale;
        ZIndex = pose == "up" ? -1 : 1;
        Rotation = tilt * (1 - amount) - _impact * tilt;
        if (_shield.Texture is { } texture)
        {
            float pitch = 16 * nativeScale / Mathf.Max(texture.GetWidth(), texture.GetHeight());
            _shield.Scale = new Vector2(Mathf.Lerp(.78f, 1, amount), 1) * pitch;
        }
        _shield.SelfModulate = Colors.White.Lerp(_edge, _impact * .72f);
        QueueRedraw();
    }

    public void Impact() => _impact = 1;

    public void Reset()
    {
        _raised = 0;
        _impact = 0;
        Hide();
    }

    public override void _Draw()
    {
        if (_impact <= 0) return;
        var flash = new Color(_edge, _impact);
        for (int i = 0; i < 5; i++)
        {
            var normal = Vector2.Right.Rotated(Mathf.Tau * i / 5f);
            Vector2 spark = (normal * (12 + (1 - _impact) * 13)).Round();
            DrawRect(new Rect2(spark, new Vector2(3, 3)), flash);
        }
    }
}
