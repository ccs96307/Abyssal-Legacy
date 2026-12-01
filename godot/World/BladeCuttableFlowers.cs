using Godot;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

/// <summary>A wind-swaying authored flower clump that scatters petals when struck.</summary>
public partial class BladeCuttableFlowers : Node2D, IBladeCuttable
{
    public const float ContactRadius = 11f;
    private Sprite2D _sprite = null!;
    private Sprite2D? _shadow;
    private Node? _wind;
    private Vector2? _campPerchOffset;
    private bool _cut;
    private float _burstTime;
    private bool _burstFinished;
    private Vector2[] _petalVelocity = System.Array.Empty<Vector2>();
    private readonly Color[] _petalColors = [new Color(1f, .68f, .72f), new Color(1f, .83f, .52f), new Color(.91f, .74f, .92f), new Color(.98f, .91f, .64f)];

    public bool IsCut => _cut;
    float IBladeCuttable.ContactRadius => ContactRadius;

    public void Configure(Texture2D texture, bool flip)
    {
        _sprite = new Sprite2D {
            Name = "FlowerClump", Texture = texture, Centered = true, FlipH = flip,
            Scale = Vector2.One * SunlitCamp.PixelScale,
            Offset = new Vector2(0, -texture.GetHeight() * .48f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest
        };
        AddChild(_sprite);
    }

    public override void _Ready()
    {
        AddToGroup("blade_cuttable");
        _petalVelocity = new Vector2[7];
        for (int i = 0; i < _petalVelocity.Length; i++)
            _petalVelocity[i] = new Vector2((i - 3) * 19f, -GD.Randf() * 24f - 12f);
    }

    public Sprite2D MotionSprite => _sprite;
    public void SetCampPerchOffset(Vector2? perchOffset) => _campPerchOffset = perchOffset;
    public void SetWindController(Node wind) => _wind = wind;
    public void SetFootprintShadow(Texture2D texture, Vector2 offset, float width, float height)
    {
        _shadow = new Sprite2D {
            Name = "FlowerShadow", Texture = texture, Position = offset,
            Scale = new Vector2(width / 96f, height / 96f), ZIndex = -4,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        AddChild(_shadow);
    }

    public bool TryCut(Vector2 hand, Vector2 tip)
    {
        if (_cut || Geometry2D.GetClosestPointToSegment(GlobalPosition, hand, tip).DistanceSquaredTo(GlobalPosition) > ContactRadius * ContactRadius) return false;
        _cut = true;
        _burstTime = .38f;
        _sprite.Hide();
        if (_shadow is not null) _shadow.Hide();
        _wind?.Call("unregister_prop", _sprite);
        if (_campPerchOffset.HasValue)
            foreach (var node in GetTree().GetNodesInGroup("camp_wildlife")) node.Call("MarkFlowerCut", _campPerchOffset.Value);
        QueueRedraw();
        foreach (var node in GetTree().GetNodesInGroup("expedition_audio"))
            if (node is ExpeditionAudio audio) { audio.Sound("GrassCut"); break; }
        return true;
    }

    public override void _Process(double delta)
    {
        if (!_cut || _burstFinished) return;
        _burstTime -= (float)delta;
        if (_burstTime <= 0) { _burstTime = 0; _burstFinished = true; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_cut || _burstFinished) return;
        float age = .38f - _burstTime;
        for (int i = 0; i < _petalVelocity.Length; i++)
        {
            Vector2 p = _petalVelocity[i] * age;
            p.Y += 48f * age * age;
            float alpha = Mathf.Clamp(_burstTime / .2f, 0, 1);
            Color color = _petalColors[i % _petalColors.Length];
            DrawRect(new Rect2(Mathf.Round(p.X), Mathf.Round(p.Y), 3, 2), new Color(color.R, color.G, color.B, alpha));
        }
    }
}
