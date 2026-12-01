using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy.Art;

/// <summary>A short translucent trace of the moving steel, retained in world space as the player steps.</summary>
public partial class SwordTrail : Node2D
{
    private readonly List<(Vector2 Inner, Vector2 Outer)> _samples = new(6);

    public void Sample(Vector2 hand, Vector2 tip, bool active)
    {
        if (!active)
        {
            if (_samples.Count == 0) return;
            _samples.Clear();
        }
        else
        {
            // A lost frame or a sudden scene transform should start a fresh trail instead of
            // drawing a long triangle across the hero or cutting a hard seam through the arc.
            if (_samples.Count > 0 && _samples[^1].Outer.DistanceSquaredTo(tip) > 30f * 30f)
                _samples.Clear();
            if (_samples.Count > 0 && _samples[^1].Outer.DistanceSquaredTo(tip) < .01f) return;
            if (_samples.Count == 5) _samples.RemoveAt(0);
            _samples.Add((hand.Lerp(tip, .76f), tip));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 1; i < _samples.Count; i++)
        {
            var (a, b) = _samples[i - 1];
            var (c, d) = _samples[i];
            var shade = new Color(.66f, .88f, .91f, .045f + .19f * i / _samples.Count);
            // Two triangles also handle a change of the painted hand pose during a stroke.
            DrawPrimitive([ToLocal(a), ToLocal(b), ToLocal(d)], [shade, shade, shade], []);
            DrawPrimitive([ToLocal(a), ToLocal(d), ToLocal(c)], [shade, shade, shade], []);
        }
    }
}
