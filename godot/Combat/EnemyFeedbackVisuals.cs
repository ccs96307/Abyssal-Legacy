using Godot;
using AbyssalLegacy.Art;

namespace AbyssalLegacy.Combat;

/// <summary>Compact overhead health and threat cues for an enemy. Keeps HUD information in world space.</summary>
public partial class EnemyFeedbackVisuals : Node2D
{
    [Export] public NodePath CombatantPath { get; set; } = new("..");
    [Export] public NodePath HealthPath { get; set; } = new("../Health");
    [Export] public Vector2 HealthBarOffset { get; set; } = new(0, -28);
    [Export] public Vector2 HealthBarSize { get; set; } = new(28, 4);

    private EnemyCombatant? _enemy;
    private HealthComponent? _health;
    private CreatureAnimationComponent? _creature;
    private float _shownRatio = 1f;
    private bool _alerted;
    private float _alertPulse;
    private CanvasItem? _sprite;
    private Color _spriteBaseColor = Colors.White;
    private float _hitFlash;
    private bool _isGiantRat;
    private float _labelSide = 1;
    private float _healthBarHold;

    public bool IsHealthVisible => Visible && _health is not null && _enemy?.IsBurrowerUnderground != true;
    public bool IsAlertVisible => Visible && _alerted && _enemy?.IsBurrowerUnderground != true;
    public float DisplayedHealthRatio => _shownRatio;

    public override void _Ready()
    {
        _enemy = GetNodeOrNull<EnemyCombatant>(CombatantPath);
        _health = GetNodeOrNull<HealthComponent>(HealthPath);
        _sprite = GetParent()?.GetNodeOrNull<CanvasItem>("CreatureSprite") ?? GetParent()?.GetNodeOrNull<CanvasItem>("Sprite2D");
        _creature = GetParent()?.GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator");
        _isGiantRat = _creature?.AssetId == "giant_rat";
        if (_sprite is not null) _spriteBaseColor = _sprite.Modulate;
        if (_health is not null)
        {
            _shownRatio = _health.Ratio;
            _health.HealthChanged += OnHealthChanged;
            _health.Damaged += OnDamaged;
        }
        if (_enemy is not null)
        {
            _alerted = _enemy.IsAlerted;
            _enemy.AwarenessChanged += OnAwarenessChanged;
            _enemy.EnemyDied += OnEnemyDied;
        }
        ZIndex = 20;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_hitFlash > 0 && _sprite is not null && GodotObject.IsInstanceValid(_sprite))
        {
            _hitFlash = Mathf.Max(0, _hitFlash - (float)delta);
            var strength = _hitFlash / 0.11f;
            _sprite.Modulate = _spriteBaseColor.Lerp(new Color(2.8f, 2.4f, 1.7f), strength);
        }
        if (_isGiantRat && _sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            float alpha = 1;
            if (_enemy?.PursuitTarget is PlayerCombatController hero && GodotObject.IsInstanceValid(hero) && hero.IsDodging)
                alpha = Mathf.Lerp(.34f, 1f, Mathf.SmoothStep(24, 59, GlobalPosition.DistanceTo(hero.GlobalPosition)));
            var ink = _sprite.SelfModulate;
            if (ink.A != alpha)
            {
                ink.A = Mathf.MoveToward(ink.A, alpha, (float)delta * 17);
                _sprite.SelfModulate = ink;
            }
        }
        _healthBarHold = Mathf.Max(0f, _healthBarHold - (float)delta);
        if (!_alerted) return;
        _alertPulse += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_enemy?.IsBurrowerUnderground == true) return;
        var offset = HealthBarOffset;
        if (_enemy is { IsGargoyleAirborne: true } gargoyle) offset.Y -= gargoyle.GargoyleFlightHeight;
        if (_creature is { AssetId: "giant_burrower", CurrentDirection: "east" or "west", CurrentAction: not "recovery" })
            offset.Y += 15f;
        float side = 1f;
        if (_isGiantRat && _alerted && _enemy?.PursuitTarget is { } hero && GodotObject.IsInstanceValid(hero))
        {
            var delta = GlobalPosition - hero.GlobalPosition;
            // Keep recent damage readable. Otherwise give a nearby dodge
            // silhouette priority over both the bar and the alert badge.
            if (hero is PlayerCombatController { IsDodging: true } && delta.LengthSquared() < 88 * 88
                && _healthBarHold <= 0f) return;
            // Hysteresis prevents the icon swapping sides every frame at x = 0.
            if (Mathf.Abs(delta.X) > 5f) _labelSide = Mathf.Sign(delta.X);
            side = _labelSide;
            float top = delta.Y + offset.Y;
            if (top > -96f && top < 4f)
                offset.X += side * Mathf.Max(0, 41f - delta.X * side);
        }
        if (_health is not null)
        {
            var origin = offset - new Vector2(HealthBarSize.X * .5f, 0);
            var size = HealthBarSize;
            var bounds = new Rect2(origin - new Vector2(1, 1), size + new Vector2(2, 2));
            DrawRect(bounds, new Color("#11151b"));
            DrawRect(new Rect2(origin, size), new Color("#39252c"));
            var fill = new Color("#55cf87").Lerp(new Color("#ed585d"), 1f - _shownRatio);
            if (_shownRatio > 0f)
                DrawRect(new Rect2(origin.Round(), new Vector2(Mathf.Max(1, Mathf.Round(size.X * _shownRatio)), size.Y)), fill);
            DrawRect(new Rect2((origin + new Vector2(0, size.Y)).Round(), new Vector2(size.X, 1)), new Color("#8d7356"));
        }

        if (_alerted)
        {
            float bob = Mathf.Sin(_alertPulse * 7f) * 1.4f;
            if (_isGiantRat)
            {
                // The rat is much shorter than the adventurer. An overhead bubble lands on the
                // adventurer's face when they meet, so pin a tiny pixel warning to the rat's flank.
                DrawAlert(new Vector2(offset.X + side * 20, offset.Y + 2 - bob * .25f).Round(), 1);
                return;
            }
            DrawAlert(new Vector2(0, offset.Y - 12 - bob).Round(), 2);
        }
    }

    private void DrawAlert(Vector2 center, int pixel)
    {
        var ink = new Color("#311b21");
        var amber = new Color("#f5a84b");
        Chip(-4, -3, 8, 6, ink);
        Chip(-3, -4, 6, 8, ink);
        Chip(-3, -2, 6, 4, amber);
        Chip(-2, -3, 4, 6, amber);
        Chip(-2, -3, 4, 1, new Color("#ffdc8d"));
        Chip(-1, -2, 2, 3, ink);
        Chip(-1, 2, 2, 1, ink);

        void Chip(int x, int y, int width, int height, Color color) =>
            DrawRect(new Rect2(center + new Vector2(x, y) * pixel, new Vector2(width, height) * pixel), color);
    }

    private void OnHealthChanged(float current, float maximum)
    {
        if (current < maximum) _healthBarHold = 1.25f;
        _shownRatio = maximum <= 0 ? 0 : Mathf.Clamp(current / maximum, 0, 1);
        QueueRedraw();
    }

    private void OnDamaged(float amount, string kind, Node? source, float current)
    {
        if (_sprite is null || !GodotObject.IsInstanceValid(_sprite) || amount <= 0) return;
        _hitFlash = 0.11f;
        _sprite.Modulate = new Color(2.8f, 2.4f, 1.7f);
    }

    private void OnAwarenessChanged(bool alerted)
    {
        _alerted = alerted;
        _alertPulse = 0;
        QueueRedraw();
    }

    private void OnEnemyDied(Node? killer) => QueueFree();
}
