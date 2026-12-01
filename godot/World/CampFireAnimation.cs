using Godot;

namespace AbyssalLegacy;

/// <summary>Plays authored camp flame cels while its log bed stays anchored.</summary>
public partial class CampFireAnimation : Sprite2D
{
    private const int FrameCount = 8;
    private const double FramesPerSecond = 6.0;
    private Node? _atmosphere;

    public override void _Ready()
    {
        Texture = GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Firepit/flame_cels.png");
        Hframes = FrameCount;
        Frame = 0;
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _atmosphere = GetParent()?.GetNodeOrNull<Node>("CampAtmosphere");
    }

    public override void _Process(double delta)
    {
        _atmosphere ??= GetParent()?.GetNodeOrNull<Node>("CampAtmosphere");
        double elapsed = CampVisualBeat.Read(_atmosphere);
        Frame = (int)(elapsed * FramesPerSecond) % FrameCount;
    }
}
