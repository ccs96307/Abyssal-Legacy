using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

/// <summary>Breathing firelight with campaign-clock or standalone preview ambience.</summary>
public partial class CampFireLighting : Node2D
{
    [Export] public Vector2 HintPosition { get; set; } = new(16, 48);
    [Export] public bool AnchorHintRight { get; set; } = true;
    public bool UseWorldAmbient { get; init; }
    public float NightAmount => _nightAmount;
    private PointLight2D _firelight = null!;
    private Label _hint = null!;
    private ShaderMaterial? _nightOverlay;
    private CanvasModulate? _worldAmbient;
    private Node? _atmosphere;
    private bool _night;
    private float _nightAmount;
    private float? _worldNightTarget;
    private bool _chinese = true;

    public void SetWorldNightAmount(float amount)
    {
        if (_worldNightTarget is null) _nightAmount = amount;
        _worldNightTarget = amount;
    }

    private PointLight2D? _travelLight;
    private float _openSky = 1;

    internal void FollowTraveler(Vector2 feet, float skyFill, float delta)
    {
        if (!UseWorldAmbient) return;
        float fire = Mathf.SmoothStep(45, 170, feet.DistanceTo(_firelight.GlobalPosition));
        skyFill = Mathf.Min(skyFill, Mathf.Lerp(.25f, 1f, fire));
        _openSky = Mathf.MoveToward(_openSky, skyFill, delta * 4f);
        float amount = Mathf.SmoothStep(0, 1, NightAmount) * _openSky;
        if (amount < .01f)
        {
            if (_travelLight != null) _travelLight.Visible = false;
            return;
        }
        if (_travelLight == null)
        {
            // A broad, soft fill for silhouette and footing. Leave the
            // outskirts dark and preserve the amber pools under street lamps.
            var falloff = new GradientTexture2D
            {
                Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1f,.5f),
                Gradient = new Gradient
                {
                    Offsets = new[] { 0f,.15f,.40f,.72f,1f },
                    Colors = new[] { Colors.White,new Color(.95f,.95f,.95f),
                        new Color(.58f,.58f,.58f),new Color(.13f,.13f,.13f),Colors.Black }
                }
            };
            _travelLight = new PointLight2D { Name = "TravelerFill", Texture = falloff,
                TextureScale = 4.75f, Color = new Color("#ffe8ce"), ShadowEnabled = false };
            AddChild(_travelLight);
        }
        _travelLight.Visible = true;
        _travelLight.GlobalPosition = feet + Vector2.Up * 28;
        _travelLight.Energy = .30f * amount;
    }

    private string HintText
    {
        get
        {
            string key = GameBindings.KeyLabel("advance_time");
            return UseWorldAmbient
                ? (_chinese ? $"{key}　時間 +6 小時" : $"{key}  Advance 6 hours")
                : (_chinese ? $"{key}　白晝 / 夜晚" : $"{key}  Day / Night");
        }
    }

    public void SetLanguage(bool traditionalChinese)
    {
        _chinese = traditionalChinese;
        if (GodotObject.IsInstanceValid(_hint))
            _hint.Text = HintText;
    }

    public override void _Ready()
    {
        // CampFireLighting is installed beside CampAtmosphere in both camp scenes.
        // Reading its public clock keeps the glow phase-locked with the animated fire.
        _atmosphere = GetParent()?.GetNodeOrNull<Node>("CampAtmosphere");
        if (UseWorldAmbient)
        {
            _worldAmbient = new CanvasModulate { Name = "SurfaceAmbient", Color = Colors.White };
            AddChild(_worldAmbient);
        }
        else
        {
            var overlayLayer = new CanvasLayer { Name = "NightAmbient", Layer = 2 };
            var overlay = new ColorRect
            {
                Name = "BlueHourOverlay", AnchorRight = 1f, AnchorBottom = 1f,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _nightOverlay = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/CampNightOverlay.gdshader") };
            overlay.Material = _nightOverlay;
            overlayLayer.AddChild(overlay);
            AddChild(overlayLayer);
        }

        var gradient = new Gradient
        {
            Offsets = new[] { 0f, .18f, .48f, .78f, 1f },
            Colors = new[]
            {
                new Color(1f, .86f, .56f, .48f), new Color(1f, .72f, .36f, .38f),
                new Color(1f, .55f, .22f, .20f), new Color(.9f, .38f, .16f, .055f),
                new Color(.8f, .28f, .12f, 0f)
            }
        };
        var glowTexture = new GradientTexture2D
        {
            Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1f, .5f), Gradient = gradient
        };
        _firelight = new PointLight2D
        {
            Name = "BreathingFirelight", Texture = glowTexture, TextureScale = 2.45f,
            Color = new Color(1f, .69f, .34f), Energy = .78f, ZIndex = 2,
            ShadowEnabled = false
        };
        AddChild(_firelight);

        using var prefs = new ConfigFile();
        _chinese = prefs.Load("user://settings.cfg") != Error.Ok
            || prefs.GetValue("game", "language", "zh-TW").AsString() == "zh-TW";
        var layer = new CanvasLayer { Name = "DayNightHint", Layer = 8 };
        _hint = new Label
        {
            Name = "Hint", Text = HintText,
            Position = HintPosition, MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, .91f, .72f, .83f)
        };
        if (AnchorHintRight)
        {
            _hint.AnchorLeft = 1f;
            _hint.AnchorRight = 1f;
            _hint.OffsetLeft = -178f;
            _hint.OffsetRight = -16f;
            _hint.OffsetTop = 48f;
            _hint.OffsetBottom = 72f;
            _hint.HorizontalAlignment = HorizontalAlignment.Right;
        }
        _hint.AddThemeFontOverride("font", AbyssalLegacy.Art.PixelUi.Font);
        _hint.AddThemeFontSizeOverride("font_size", 12);
        _hint.AddThemeColorOverride("font_outline_color", new Color("#172019"));
        _hint.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(_hint);
        AddChild(layer);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (UseWorldAmbient || @event is not InputEventKey { Pressed: true, Echo: false }
            || !GameBindings.Matches(@event, "advance_time")) return;
        _night = !_night;
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        float fireTime = (float)CampVisualBeat.ReadFire(_atmosphere);
        _nightAmount = Mathf.MoveToward(_nightAmount, _worldNightTarget ?? (_night ? 1f : 0f), (float)delta * 1.8f);
        float night = Mathf.SmoothStep(0f, 1f, _nightAmount);
        if (_worldAmbient is not null)
            _worldAmbient.Color = Colors.White.Lerp(new Color("#586987"), night);
        _nightOverlay?.SetShaderParameter("night_amount", night);
        // Match the flame's fundamental and second harmonic without pulsing the entire scene.
        float phase = fireTime * Mathf.Tau / (float)CampVisualBeat.IdleCycle;
        float breath = .91f + .065f * Mathf.Sin(phase)
            + .035f * Mathf.Sin(phase * 2f + 1.2f);
        _firelight.Energy = Mathf.Lerp(.72f, 1.22f, _nightAmount) * breath;
        _firelight.TextureScale = 2.38f + .06f * Mathf.Sin(fireTime * Mathf.Tau * .5f + .4f);
        var viewportSize = GetViewportRect().Size;
        if (_nightOverlay is not null && viewportSize.X > 0 && viewportSize.Y > 0)
        {
            _nightOverlay.SetShaderParameter("viewport_size", viewportSize);
            _nightOverlay.SetShaderParameter("fire_screen_uv", _firelight.GetGlobalTransformWithCanvas().Origin / viewportSize);
        }
    }
}
