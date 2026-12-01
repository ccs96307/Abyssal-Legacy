using Godot;

namespace AbyssalLegacy.Art;

public partial class CampKeeper : Sprite2D
{
    private ShaderMaterial _cloth = null!;
    private double _time;

    public override void _Ready()
    {
        Texture = GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Keeper/Ilyra.png");
        Offset = new Vector2(0,-Texture.GetHeight() * .48f);
        TextureFilter = TextureFilterEnum.Nearest;
        _cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/CampKeeper.gdshader") };
        Material = _cloth;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        _cloth.SetShaderParameter("camp_time", (float)_time);
    }
}
