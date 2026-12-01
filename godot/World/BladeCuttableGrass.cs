using Godot;
using System;
using AbyssalLegacy.Application;

namespace AbyssalLegacy;

/// <summary>A small meadow tuft that can be severed once by a live sword sweep.</summary>
public partial class BladeCuttableGrass : Node2D, IBladeCuttable
{
    public const float ContactRadius = 10f;
    private bool _cut;
    private bool _burstFinished;
    private float _burstTime;
    private Texture2D _tuft = null!;
    private readonly Vector2[] _leafVelocity = new Vector2[7];
    public bool IsCut => _cut;
    float IBladeCuttable.ContactRadius => ContactRadius;

    public override void _Ready()
    {
        AddToGroup("blade_cuttable");
        TextureFilter = TextureFilterEnum.Nearest;
        _tuft = GD.Load<Texture2D>("res://Assets/Art/SunlitCamp/Native27/CuttableGrass.png");
        for (int i = 0; i < _leafVelocity.Length; i++)
        {
            _leafVelocity[i] = new Vector2((i - 3) * 17f, -GD.Randf() * 26f - 13f);
        }
        QueueRedraw();
    }

    public bool TryCut(Vector2 hand, Vector2 tip)
    {
        if (_cut || Geometry2D.GetClosestPointToSegment(GlobalPosition, hand, tip).DistanceSquaredTo(GlobalPosition) > ContactRadius * ContactRadius)
            return false;
        _cut = true;
        _burstTime = 0.34f;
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
        if (!_cut)
        {
            var size = _tuft.GetSize() * SunlitCamp.PixelScale;
            DrawTextureRect(_tuft, new Rect2(-size.X * .5f, -size.Y + 1, size.X, size.Y), false);
            return;
        }

        var native = _tuft.GetSize();
        const int stumpRows = 3;
        float stumpWidth = native.X * SunlitCamp.PixelScale;
        float stumpHeight = stumpRows * SunlitCamp.PixelScale;
        DrawTextureRectRegion(_tuft,
            new Rect2(-stumpWidth * .5f, -stumpHeight + 1, stumpWidth, stumpHeight),
            new Rect2(0, native.Y - stumpRows, native.X, stumpRows));
        if (_burstFinished) return;

        float age = .34f - _burstTime;
        for (int i = 0; i < _leafVelocity.Length; i++)
        {
            Vector2 p = _leafVelocity[i] * age;
            p.Y += 42f * age * age;
            float alpha = Mathf.Clamp(_burstTime / .18f, 0, 1);
            DrawRect(new Rect2(Mathf.Round(p.X), Mathf.Round(p.Y), 2, 2), new Color(.57f, .68f, .31f, alpha));
        }
    }
}
