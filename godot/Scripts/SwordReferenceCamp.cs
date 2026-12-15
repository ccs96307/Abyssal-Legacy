using Godot;
using AbyssalLegacy.Combat;
using AbyssalLegacy.Application;
using AbyssalLegacy.Art;
using System.Linq;

namespace AbyssalLegacy;

/// <summary>Try two weapons on one warrior in a standalone camp.</summary>
public partial class SwordReferenceCamp : Node2D
{
    public static bool Requested => OS.GetCmdlineUserArgs().Contains("--sword-reference");

    private const string Art = "res://Assets/Art/SwordReference/";
    private const int Cell = 128;
    private const int Baseline = 96;
    private const float ActorScale = 1.9f;
    private const double GaitFrameTime = .125;

    private sealed record Weapon(Texture2D Attack, double AttackFrameTime);

    private Sprite2D _actor = null!;
    private Node2D _player = null!;
    private Texture2D _idle = null!;
    private Texture2D _walk = null!;
    private Texture2D _roll = null!;
    private Weapon _slash = null!;
    private Weapon _thrust = null!;
    private Weapon _equipped = null!;
    private Button _slashButton = null!;
    private Button _thrustButton = null!;
    private int _direction;
    private double _clock;
    private bool _walking;
    private bool _attacking;
    private bool _rolling;
    private float _footstepTimer;
    private ExpeditionAudio _audio = null!;
    private Image? _ridgeGroundImage;
    private Vector2 _rollDirection;
    private Vector2 _rollStart;

    public override void _Ready()
    {
        _audio = new ExpeditionAudio { Name = "Sound" };
        AddChild(_audio);
        DrawCamp();
        _slash = new Weapon(GD.Load<Texture2D>(Art + "slash_attack.png"), .075);
        _thrust = new Weapon(GD.Load<Texture2D>(Art + "lpc_thrust_attack.png"), .075);
        _idle = GD.Load<Texture2D>(Art + "lpc_idle.png");
        _walk = GD.Load<Texture2D>(Art + "lpc_walk.png");
        _roll = GD.Load<Texture2D>(LpcRollAnimation.TexturePath);
        _player = new Node2D { Name = "ReferencePlayer", Position = new Vector2(480, 368), ZIndex = 1 };
        AddChild(_player);
        _actor = new Sprite2D
        {
            Name = "AuthoredWarrior", Centered = false, RegionEnabled = true,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Scale = Vector2.One * ActorScale,
            Position = new Vector2(-Cell * .5f, -Baseline) * ActorScale
        };
        _player.AddChild(_actor);
        AddControls();
        Select(_slash);
        SetFrame(_idle, 0);
    }

    private void Select(Weapon weapon)
    {
        if (!_rolling && !_attacking)
            _equipped = weapon;
        _slashButton.SetPressedNoSignal(_equipped == _slash);
        _thrustButton.SetPressedNoSignal(_equipped == _thrust);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (GameBindings.Matches(@event, "dodge") && !_rolling)
            {
                _rollDirection = Input.GetVector("move_left", "move_right", "move_up", "move_down");
                if (_rollDirection.LengthSquared() < .01f)
                    _rollDirection = _direction switch { 1 => Vector2.Left, 2 => Vector2.Right, 3 => Vector2.Up, _ => Vector2.Down };
                _direction = Facing(_rollDirection);
                _rollDirection = _rollDirection.Normalized();
                _rollStart = _player.Position;
                _rolling = true; _attacking = false; _walking = false; _clock = 0;
                SetFrame(_roll, 0);
                GetViewport().SetInputAsHandled();
                return;
            }
            switch (key.Keycode)
            {
                case Key.Escape: GetTree().Quit(); return;
                case Key.Key1: Select(_slash); return;
                case Key.Key2: Select(_thrust); return;
            }
        }
        if (_attacking || _rolling || !GameBindings.Matches(@event, "attack")
            || @event is not (InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true }))
            return;
        Vector2 pointer = @event is InputEventMouseButton click
            ? GetCanvasTransform().AffineInverse() * click.Position : GetGlobalMousePosition();
        var aim = pointer - _player.GlobalPosition;
        if (aim.LengthSquared() > 1)
            _direction = Facing(aim);
        _attacking = true;
        _clock = 0;
        SetFrame(_equipped.Attack, 0);
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        if (_rolling)
        {
            const double rollDuration = HeroSwordStroke.RollDuration;
            if (_clock + 1e-7 < rollDuration)
            {
                float t = Mathf.Min((float)(_clock / rollDuration), 1f);
                float progress = 1.4f * t - .4f * t * t;
                _player.Position = (_rollStart + _rollDirection * (HeroSwordStroke.RollDistance * progress)).Clamp(new Vector2(82, 269), new Vector2(878, 508));
                SetFrame(_roll, LpcRollAnimation.FrameAt(_clock));
                return;
            }
            _player.Position = (_rollStart + _rollDirection * HeroSwordStroke.RollDistance).Clamp(new Vector2(82, 269), new Vector2(878, 508));
            _rolling = false;
            _clock = 0;
            SetFrame(_idle, 0);
            return;
        }
        if (_attacking)
        {
            double soundTime = _equipped == _thrust ? .225 : LpcWarriorStroke.SlashSoundTime;
            if (_clock - delta < soundTime && _clock >= soundTime)
                _audio.Attack(_equipped == _thrust);
            int frames = _equipped.Attack.GetWidth() / Cell;
            if (_clock + 1e-7 < _equipped.AttackFrameTime * frames)
            {
                SetFrame(_equipped.Attack, Mathf.Clamp((int)((_clock + 1e-7) / _equipped.AttackFrameTime), 0, frames - 1));
                return;
            }
            _attacking = false;
            _clock = 0;
        }

        var input = Input.GetVector("move_left", "move_right", "move_up", "move_down");
        bool moving = input.LengthSquared() > 0.01f;
        if (_walking != moving)
        {
            _walking = moving;
            _clock = 0;
        }
        if (moving)
        {
            _direction = Facing(input);
            bool running = Input.IsActionPressed("sprint");
            Vector2 previousPosition = _player.Position;
            float speed = running ? 150f * PlayerCombatController.SprintMultiplier : 150f;
            if (running) _clock += delta * (PlayerCombatController.SprintMultiplier - 1);
            Vector2 next = _player.Position + input * (speed * (float)delta);
            _player.Position = next.Clamp(new Vector2(82, 269), new Vector2(878, 508));
            if (_player.Position.DistanceSquaredTo(previousPosition) > .1f)
            {
                _footstepTimer -= (float)delta;
                if (_footstepTimer <= 0f)
                {
                    _audio.Footstep(FootstepSurface(), running);
                    _footstepTimer = running ? .34f : .52f;
                }
            }
        }
        else _footstepTimer = 0f;
        Texture2D texture = moving ? _walk : _idle;
        int frame = (int)(_clock / GaitFrameTime) % (texture.GetWidth() / Cell);
        SetFrame(texture, frame);
    }

    private string FootstepSurface()
    {
        _ridgeGroundImage ??= GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Ground/Ridge.png").GetImage();
        return ExpeditionAudio.RidgeSurfaceAt(_ridgeGroundImage, _player.Position);
    }

    private void SetFrame(Texture2D texture, int frame)
    {
        _actor.Texture = texture;
        _actor.RegionRect = new Rect2(frame * Cell, _direction * Cell, Cell, Cell);
    }

    private static int Facing(Vector2 input)
    {
        if (Mathf.Abs(input.X) > Mathf.Abs(input.Y)) return input.X < 0 ? 1 : 2;
        return input.Y < 0 ? 3 : 0;
    }

    private void AddControls()
    {
        using var prefs = new ConfigFile();
        bool chinese = prefs.Load("user://settings.cfg") != Error.Ok
            || prefs.GetValue("game", "language", "zh-TW").AsString() == "zh-TW";
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        var font = PixelUi.Font;
        AddLabel(layer, font, chinese ? "原版劍術試玩" : "Original sword animations", new Vector2(24, 18), 23);
        AddLabel(layer, font, chinese ? $"WASD 移動　Shift 跑步　{GameBindings.KeyLabel("attack")} 朝游標攻擊　{GameBindings.KeyLabel("dodge")} 翻滾　Esc 結束"
            : $"WASD to move    Shift to run    {GameBindings.KeyLabel("attack")} to attack    {GameBindings.KeyLabel("dodge")} to roll    Esc to quit", new Vector2(25, 84), 13);
        _slashButton = AddChoice(layer, font, chinese ? "1  單手劍" : "1  Arming Sword", 24, () => Select(_slash));
        _thrustButton = AddChoice(layer, font, chinese ? "2  刺劍" : "2  Thrusting Sword", 186, () => Select(_thrust));
        AddLabel(layer, font, chinese ? "Liberated Pixel Cup · 揮砍與刺擊"
            : "Liberated Pixel Cup · Slash and Thrust", new Vector2(24, 511), 12);
    }

    private static Button AddChoice(CanvasLayer layer, Font font, string text, float x, System.Action onPressed)
    {
        var button = new Button
        {
            Text = text, Position = new Vector2(x, 49), Size = new Vector2(154, 28),
            ToggleMode = true, FocusMode = Control.FocusModeEnum.None
        };
        button.AddThemeFontOverride("font", font);
        button.AddThemeFontSizeOverride("font_size", 15);
        button.AddThemeStyleboxOverride("normal", PixelUi.Frame(new Color("#252c30"), new Color("#93744e"), 4));
        button.AddThemeStyleboxOverride("hover", PixelUi.Frame(new Color("#344343"), new Color("#c0a26d"), 4));
        button.AddThemeStyleboxOverride("pressed", PixelUi.Frame(new Color("#3c4942"), new Color("#deb878"), 4));
        button.Pressed += onPressed;
        layer.AddChild(button);
        return button;
    }

    private static Label AddLabel(CanvasLayer layer, Font font, string text, Vector2 position, int size)
    {
        var label = new Label { Text = text, Position = position, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color("#fff2cf"));
        label.AddThemeColorOverride("font_outline_color", new Color("#172019"));
        label.AddThemeConstantOverride("outline_size", 7);
        layer.AddChild(label);
        return label;
    }

    private void DrawCamp()
    {
        const string camp = "res://Assets/Art/SunlitCamp/";
        AddChild(new Sprite2D
        {
            Texture = GD.Load<Texture2D>(camp + "Ground/Ridge.png"), Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ZIndex = -2,
        });
        Prop(camp + "Tent/tent.png", new Vector2(186, 312), 0.86f);
        var fire = new Sprite2D
        {
            Texture = GD.Load<Texture2D>(camp + "Firepit/firepit_base.png"), Position = new Vector2(299, 419),
            Scale = Vector2.One * (95f / 24f * .55f), TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ZIndex = -1
        };
        AddChild(fire);
        AddChild(new CampFireAnimation
        {
            Name = "CampfireFlame", Position = fire.Position, Scale = fire.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ZIndex = fire.ZIndex
        });
        var atmosphere = GD.Load<GDScript>("res://Art/CampAtmosphere.gd").New().As<Node2D>();
        atmosphere.Name = "CampAtmosphere";
        AddChild(atmosphere);
        AddChild(new CampFireLighting
        {
            Name = "CampFireLighting", Position = new Vector2(299, 408), HintPosition = new Vector2(690, 18), AnchorHintRight = false
        });
        Prop(camp + "Gate/gate.png", new Vector2(740, 323), 0.78f);
    }

    private void Prop(string asset, Vector2 position, float scale)
    {
        AddChild(new Sprite2D
        {
            Texture = GD.Load<Texture2D>(asset), Position = position, Scale = Vector2.One * scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, ZIndex = -1
        });
    }
}
