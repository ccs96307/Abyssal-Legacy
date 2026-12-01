using Godot;

namespace AbyssalLegacy;

/// <summary>Two resident butterflies fly between authored flower heads.</summary>
public partial class CampWildlife : Node2D
{
    public bool ShowValley { get; init; } = true;
    private readonly Sprite2D[] _wings = new Sprite2D[2];
    private static readonly Vector2[] Flowers = [new(-73, 72), new(83, 47), new(89, -95), new(-265, -48)];
    private readonly bool[] _cutFlowers = new bool[Flowers.Length];
    private readonly bool[] _fleeing = new bool[2];
    private readonly bool[] _departed = new bool[2];
    private readonly Vector2[] _flightStart = new Vector2[2];
    private readonly float[] _flightTime = new float[2];
    private readonly float[] _flightDirection = new float[2];
    private Node? _atmosphere;
    private Sprite2D? _valley;
    private ShaderMaterial? _river;

    public override void _Ready()
    {
        AddToGroup("camp_wildlife");
        _atmosphere = GetParent().GetNodeOrNull<Node>("CampAtmosphere");
        var sheet = GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Native27/Butterfly.png");
        for (int i = 0; i < _wings.Length; i++)
        {
            _wings[i] = new Sprite2D {
                Name = $"Butterfly{i+1}", Texture = sheet, Hframes = 5, ZIndex = 2,
                Scale = Vector2.One * SunlitCamp.PixelScale, TextureFilter = TextureFilterEnum.Nearest
            };
            AddChild(_wings[i]);
        }
        if (!ShowValley) return;
        _river = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/ValleyWater.gdshader") };
        _valley = new Sprite2D {
            Texture = GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Native27/Ground/Valley.png"),
            Scale = Vector2.One * SunlitCamp.PixelScale,
            Name = "FarValley", Centered = false, Position = SunlitCamp.AtlasOrigin,
            Material = _river, TextureFilter = TextureFilterEnum.Nearest, ZIndex = -8
        };
        AddChild(_valley);
    }

    public void MarkFlowerCut(Vector2 perchOffset)
    {
        for (int i = 0; i < Flowers.Length; i++)
            if (Flowers[i] == perchOffset)
            {
                _cutFlowers[i] = true;
                return;
            }
    }

    public override void _Process(double delta)
    {
        float t = (float)CampVisualBeat.Read(_atmosphere);
        var camera = GetViewport().GetCamera2D();
        if (_valley is not null && camera is not null)
        {
            var displacement = camera.GetScreenCenterPosition() - GlobalPosition;
            float shift = Mathf.Clamp(displacement.X * .08f, -16, 16);
            _valley.Position = SunlitCamp.AtlasOrigin + Vector2.Right * Mathf.Snapped(shift, SunlitCamp.PixelScale);
        }
        _river?.SetShaderParameter("daylight_time", t);
        for (int i = 0; i < _wings.Length; i++)
        {
            if (_departed[i]) continue;
            if (_fleeing[i])
            {
                AnimateFlee(i, (float)delta);
                continue;
            }

            float clock = t + (i == 0 ? 4.5f : 10.5f);
            const float leg = (float)(34 * CampVisualBeat.IdleCycle);
            const float rest = (float)(9 * CampVisualBeat.IdleCycle);
            int waypoint = (Mathf.FloorToInt(clock / leg) + i * 2) % Flowers.Length;
            float phase = Mathf.PosMod(clock, leg);
            var start = Flowers[waypoint];
            var finish = Flowers[(waypoint + 1) % Flowers.Length];
            float progress = Mathf.SmoothStep(0, 1, Mathf.Clamp((phase - rest) / (leg - rest), 0, 1));
            float height = Mathf.Sin(progress * Mathf.Pi);
            _wings[i].Position = start.Lerp(finish, progress) + height * new Vector2(
                7 * Mathf.Sin(clock * Mathf.Tau / 2.5f), -28 + 6 * Mathf.Sin(clock * Mathf.Tau / 1.5f));
            float flap = phase <= rest ? Mathf.Clamp((phase - (rest - .5f)) * 2, 0, 1) : 1f;
            _wings[i].Frame = Mathf.RoundToInt((.5f-.5f*Mathf.Cos(clock * Mathf.Tau / (float)CampVisualBeat.IdleCycle)) * 4 * flap);
            _wings[i].FlipH = finish.X < start.X;

            // A perched butterfly, or one already flying toward the cut flower, reacts immediately.
            int destination = (waypoint + 1) % Flowers.Length;
            bool affected = (phase <= rest && _cutFlowers[waypoint]) || (phase > rest && _cutFlowers[destination]);
            if (affected) BeginFlee(i, destination, waypoint, phase <= rest);
        }
    }

    private void BeginFlee(int butterfly, int destination, int current, bool perched)
    {
        _fleeing[butterfly] = true;
        _flightTime[butterfly] = 0;
        _flightStart[butterfly] = _wings[butterfly].Position;
        int flower = perched ? current : destination;
        // Fly out across the field, away from the flower, with a small deterministic variation.
        float away = _flightStart[butterfly].X >= Flowers[flower].X ? 1f : -1f;
        _flightDirection[butterfly] = away * (butterfly == 0 ? 1f : .78f);
    }

    private void AnimateFlee(int butterfly, float delta)
    {
        const float duration = 2.4f;
        _flightTime[butterfly] += delta;
        float p = Mathf.Clamp(_flightTime[butterfly] / duration, 0f, 1f);
        float rise = Mathf.SmoothStep(0f, 1f, p);
        float bob = Mathf.Sin(_flightTime[butterfly] * 13f) * (1f - p) * 2f;
        var pos = _flightStart[butterfly] + new Vector2(
            _flightDirection[butterfly] * 82f * rise,
            -68f * rise - 24f * Mathf.Sin(Mathf.Pi * p) + bob);
        _wings[butterfly].Position = new Vector2(Mathf.Round(pos.X), Mathf.Round(pos.Y));
        _wings[butterfly].FlipH = _flightDirection[butterfly] < 0;
        float fade = 1f - Mathf.Clamp((p - .68f) / .32f, 0f, 1f);
        _wings[butterfly].Modulate = new Color(1, 1, 1, fade);
        _wings[butterfly].Frame = Mathf.RoundToInt((.5f - .5f * Mathf.Cos(_flightTime[butterfly] * Mathf.Tau / (float)CampVisualBeat.IdleCycle)) * 4);
        if (p >= 1f)
        {
            _wings[butterfly].Hide();
            _fleeing[butterfly] = false;
            _departed[butterfly] = true;
        }
    }
}
