using Godot;

namespace AbyssalLegacy;

// Small animated highlights anchored to painted details in the sprite atlas.
internal partial class CreativeTownOutdoorMotion(bool isFountain) : Node2D
{
    private float _time;

    public override void _Process(double delta)
    {
        _time = (_time + (float)delta) % 24f;
        var screen = GetGlobalTransformWithCanvas().Origin;
        if (GetViewportRect().Grow(96).HasPoint(screen)) QueueRedraw();
    }

    public override void _Draw()
    {
        if (!isFountain)
        {
            float opacity = .20f + Mathf.Sin(_time * Mathf.Pi * 3f) * .07f;
            DrawRect(new Rect2(-1, -2, 2, 4), new Color(1f, .87f, .53f, opacity));
            return;
        }

        for (int i = 0; i < 6; i++)
        {
            float progress = ((_time * 1.25f) + i / 6f) % 1f;
            float direction = i % 2 == 0 ? 1f : -1f;
            float x = Mathf.Round(direction * (2f + progress * 5f));
            float y = Mathf.Round(-3f - Mathf.Sin(progress * Mathf.Pi) * 4f + progress * 12f);
            DrawRect(new Rect2(x, y, 1, progress < .4f ? 2 : 1),
                new Color(.75f, .95f, .92f, Mathf.Sin(progress * Mathf.Pi) * .85f));
        }
    }
}
