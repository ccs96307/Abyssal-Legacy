using Godot;

namespace AbyssalLegacy.Art;

/// <summary>Human residents use the same 128px LPC animation cells and foot plane as the active hero.</summary>
public partial class HumanNpcVisual : Node2D
{
    private const string Directory = "res://Assets/Art/CharactersRpgMaker/";
    private const string StandardIdle = "res://Assets/Art/SwordReference/lpc_idle.png";
    private const string StandardWalk = "res://Assets/Art/SwordReference/lpc_walk.png";
    private const int Cell = 128;
    private static readonly string[] DirectionNames = ["down", "left", "right", "up"];

    private Sprite2D _body = null!;
    private Node2D _player = null!;
    private string _sheet = "";
    private bool _camp;
    private Texture2D? _idle;
    private Texture2D? _walk;
    private Node? _campAtmosphere;
    private float _nativeScale, _time;
    private Vector2 _bodyOffset, _lastFoot;
    private int _row;
    private float _responseAge;
    public float NameplateHeight => -52 * _nativeScale;

    public static string? SheetForMarker(string kind) => kind switch
    {
        "guide" => Directory + "ilyra_lpc_idle.png",
        "merchant" => Directory + "merchant_lpc_idle.png",
        "cleric" => Directory + "mara_lpc_idle.png",
        "survivor" => Directory + "survivor_lpc_idle.png",
        "legacy" => StandardIdle,
        _ => null,
    };

    public static string SheetForResident(string name) => name switch
    {
        "Sister Mara" => Directory + "mara_lpc_idle.png",
        "Wayfinder" => Directory + "survivor_lpc_idle.png",
        _ => StandardIdle,
    };

    public static HumanNpcVisual Create(string sheet, RpgMakerCharacterAnimator hero) => new()
    {
        Name = "HumanVisual", _sheet = sheet, _player = hero.GetParent<Node2D>(),
        _camp = hero.UseCampRhythm,
        _nativeScale = hero.NativeScale,
        // The hero's LPC Sprite2D cancels its scene position in Offset, then
        // places the 96px foot line at actor origin. A centered LPC cell has no
        // internal Offset, so give it the same -32px cell correction ourselves.
        _bodyOffset = Vector2.Up * (32 * hero.NativeScale),
    };

    public void FollowPlayer(Node2D player)
    {
        _player = player;
        _campAtmosphere = null;
    }

    public void Respond()
    {
        if (GodotObject.IsInstanceValid(_player)) Face(_player.GlobalPosition - GlobalPosition);
        _responseAge = .55f;
    }

    public override void _Ready()
    {
        _idle = GD.Load<Texture2D>(_sheet);
        string walkPath = _sheet == StandardIdle
            ? StandardWalk
            : _sheet.Replace("_lpc_idle.png", "_lpc_walk.png");
        _walk = GD.Load<Texture2D>(walkPath);
        ValidateSheet(_idle, "idle");
        ValidateSheet(_walk, "walk");
        _body = new Sprite2D
        {
            Name = "Body", Texture = _idle,
            Hframes = _idle.GetWidth() / Cell, Vframes = DirectionNames.Length,
            Position = _bodyOffset, Scale = Vector2.One * _nativeScale,
            TextureFilter = TextureFilterEnum.Nearest,
            TextureRepeat = TextureRepeatEnum.Disabled,
        };
        AddChild(_body);
        var solid = new StaticBody2D
        {
            Name = "SolidFootprint",
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        solid.AddChild(new CollisionShape2D
        {
            Name = "BodyShape",
            Position = Vector2.Up * 9f,
            Shape = new CapsuleShape2D { Radius = 6f, Height = 18f },
        });
        AddChild(solid);
        _body.FrameCoords = new Vector2I(0, 0);
        _lastFoot = GlobalPosition;
        _time = Mathf.PosMod(GlobalPosition.X * .07f + GlobalPosition.Y * .11f, Mathf.Tau);
    }

    public override void _Process(double delta)
    {
        var step = GlobalPosition - _lastFoot;
        _lastFoot = GlobalPosition;
        bool walking = step.LengthSquared() > .0001f;
        if (walking)
            Face(step);
        else if (GodotObject.IsInstanceValid(_player))
        {
            var towardPlayer = _player.GlobalPosition - GlobalPosition;
            if (towardPlayer.LengthSquared() is > 9 and < 3600) Face(towardPlayer);
            else if (towardPlayer.LengthSquared() >= 3600) _row = 0;
        }

        _time += (float)delta;
        RenderLpcGait(walking);
        ApplyResponse(delta);
    }

    private void RenderLpcGait(bool walking)
    {
        var texture = walking ? _walk! : _idle!;
        if (_body.Texture != texture)
        {
            _body.Texture = texture;
            _body.Hframes = texture.GetWidth() / Cell;
        }

        if (_camp && GodotObject.IsInstanceValid(_player))
            _campAtmosphere ??= _player.GetParent()?.GetNodeOrNull<Node>("CampAtmosphere");
        double elapsed = _camp ? CampVisualBeat.Read(_campAtmosphere) : _time;
        int frame = walking ? CampVisualBeat.FrameAt(elapsed, _body.Hframes) : 0;
        _body.FrameCoords = new Vector2I(frame, _row);
        // Idle uses one clean authored cel; cycling the sparse LPC cels makes
        // attached details appear frozen while only a few torso pixels blink.
        // A slow full-silhouette breath carries the outfit and accessories
        // together, with each NPC's stable position-derived phase.
        float breath = walking ? 0 : .024f * Mathf.Sin(_time * 2.15f);
        _body.Scale = new Vector2(_nativeScale, _nativeScale * (1 + breath));
        _body.Position = _bodyOffset + Vector2.Up * (32 * _nativeScale * breath);
    }

    private static void ValidateSheet(Texture2D? texture, string action)
    {
        if (texture is null || texture.GetHeight() != Cell * DirectionNames.Length || texture.GetWidth() % Cell != 0)
            throw new System.InvalidOperationException($"Invalid 128px four-direction LPC {action} sheet.");
    }

    private void ApplyResponse(double delta)
    {
        if (_responseAge <= 0) return;
        _responseAge = Mathf.Max(0, _responseAge - (float)delta);
        float strength = Mathf.Sin(_responseAge / .55f * Mathf.Pi);
        _body.SelfModulate = Colors.White.Lerp(new Color("#ffe1ac"), strength * .44f);
        _body.Position -= Vector2.Down * Mathf.Round(strength * 2);
    }

    private void Face(Vector2 direction)
    {
        _row = Mathf.Abs(direction.X) > Mathf.Abs(direction.Y)
            ? (direction.X < 0 ? 1 : 2)
            : (direction.Y < 0 ? 3 : 0);
    }
}
