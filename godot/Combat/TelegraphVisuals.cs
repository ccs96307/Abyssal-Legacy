using Godot;
using AbyssalLegacy.Art;
namespace AbyssalLegacy.Combat;

/// <summary>Readable wind-up indicator beneath an enemy. Art and audio can bind to the same combat signals.</summary>
public partial class TelegraphVisuals : Node2D
{
    [Export] public NodePath CombatantPath { get; set; } = new("..");
    [Export] public Color WarningColor { get; set; } = new("#f2aa66");
    private EnemyCombatant? _combatant;
    private Vector2 _target;
    private string _pattern = "lunge";
    private float _duration, _remaining;
    private bool _isGiantRat;

    public override void _Ready()
    {
        ZIndex = -1;
        _combatant = GetNodeOrNull<EnemyCombatant>(CombatantPath);
        _isGiantRat = GetParent()?.GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator")?.AssetId == "giant_rat";
        if (_combatant is null) return;
        _combatant.TelegraphStarted += OnTelegraph;
        _combatant.AttackResolved += OnResolved;
        _combatant.Staggered += OnStaggered;
    }
    public override void _Process(double delta)
    {
        if (_remaining <= 0) return;
        _remaining = Mathf.Max(0, _remaining - (float)delta);
        QueueRedraw();
    }
    public override void _Draw()
    {
        if (_remaining <= 0 || _combatant is null) return;
        float progress = 1f - _remaining / Mathf.Max(0.01f, _duration);
        float pulse = 0.65f + 0.35f * Mathf.Sin(progress * Mathf.Pi * 10f);
        var color = WarningColor with { A = 0.4f + 0.45f * progress };
        var targetLocal = ToLocal(_target);
        switch (_pattern)
        {
            case "ground_slam":
                float slamRadius = _combatant is AbyssalGuardian boss ? boss.SlamRadius : 40f;
                DrawPixelDisk(Vector2.Zero, slamRadius, color with { A = color.A * pulse }, 2);
                DrawPixelDisk(Vector2.Zero, slamRadius * progress, color with { A = 0.11f });
                break;
            case "rift_wave":
                var dir = targetLocal.Normalized();
                float len = _combatant is AbyssalGuardian guardian ? guardian.RiftLength : 90f;
                float width = _combatant is AbyssalGuardian g ? g.RiftWidth : 16f;
                var side = dir.Orthogonal() * width * 0.5f;
                var poly = new[] { side, dir * len + side, dir * len - side, -side };
                DrawColoredPolygon(poly, color with { A = 0.13f + progress * 0.15f });
                DrawPolyline(new[] { poly[0], poly[1], poly[2], poly[3], poly[0] }, color with { A = color.A * pulse }, 2f);
                break;
            case EnemyCombatant.HomingArrow:
                DrawHomingWarning(targetLocal, progress, pulse);
                break;
            case EnemyCombatant.ExplosiveArrow:
                DrawAreaWarning(targetLocal, EliteArrowSizes.ExplosionRadius, new Color("#fa9d62"), progress, rain: false);
                break;
            case EnemyCombatant.ArrowRain:
                DrawAreaWarning(targetLocal, EliteArrowSizes.RainRadius, new Color("#aebef5"), progress, rain: true);
                break;
            case EnemyCombatant.BasicArrow:
                var boltDirection = targetLocal.Normalized();
                var boltSide = boltDirection.Orthogonal() * 5f;
                DrawLine(Vector2.Zero, targetLocal.Round(), color with { A = 0.18f }, 10f);
                DrawLine(Vector2.Zero, targetLocal.Round(), new Color("#8cebe0", 0.42f + 0.28f * progress), 2f);
                for (int i = 1; i <= 4; i++)
                {
                    var at = targetLocal * (i / 5f);
                    DrawRect(new Rect2(at.Round() - Vector2.One, Vector2.One * 3), new Color("#c4fff0", 0.55f + 0.35f * pulse));
                }
                DrawColoredPolygon(new[] { targetLocal + boltDirection * 7f, targetLocal - boltDirection * 5f + boltSide, targetLocal - boltDirection * 5f - boltSide }, color with { A = 0.8f });
                break;
            case "charge_line":
                var chargeDirection = targetLocal.Normalized();
                var chargeSide = chargeDirection.Orthogonal() * 10f;
                DrawLine(Vector2.Zero, targetLocal.Round(), new Color("#f3c06e", 0.2f), 18f);
                DrawLine(Vector2.Zero, targetLocal.Round(), color with { A = color.A * pulse }, 3f);
                for (int i = 1; i <= 3; i++)
                {
                    var at = targetLocal * (i / 4f);
                    DrawColoredPolygon(new[] { at + chargeDirection * 5f, at - chargeDirection * 4f + chargeSide, at - chargeDirection * 4f - chargeSide }, new Color("#ffd27f", 0.5f + progress * 0.3f));
                }
                DrawPixelDisk(targetLocal, 11f + progress * 3f, color with { A = color.A * pulse }, 2);
                break;
            default:
                DrawLine(Vector2.Zero, targetLocal.Round(), color with { A = 0.12f }, 12f);
                DrawLine(Vector2.Zero, targetLocal.Round(), color with { A = color.A * pulse }, 2f);
                DrawPixelDisk(targetLocal, 7f + (1f - progress) * 6f, color with { A = color.A * pulse }, 2);
                break;
        }
    }

    private void DrawHomingWarning(Vector2 target, float progress, float pulse)
    {
        var lilac = new Color("#cea4fa", .48f + progress * .42f);
        int dots = Mathf.Clamp(Mathf.FloorToInt(target.Length() / 32f), 1, 14);
        for (int i = 1; i <= dots; i++)
        {
            var at = (target * (i / (dots + 1f))).Round();
            DrawRect(new Rect2(at - Vector2.One, new Vector2(3, 3)), lilac with { A = lilac.A * pulse });
        }
        float radius = 12f + 6f * (1f - progress);
        target = target.Round();
        Vector2[] diamond = [target + Vector2.Up * radius, target + Vector2.Right * radius,
            target + Vector2.Down * radius, target + Vector2.Left * radius, target + Vector2.Up * radius];
        DrawPolyline(diamond, lilac, 2f);
    }

    private void DrawAreaWarning(Vector2 center, float radius, Color color, float progress, bool rain)
    {
        center = center.Round();
        DrawCircle(center, radius, color with { A = .08f + progress * .08f });
        DrawPixelDisk(center, radius, color with { A = .55f + progress * .37f }, 2);
        float movingRim = Mathf.Lerp(radius, radius * .31f, progress);
        DrawPixelDisk(center, movingRim, color with { A = .43f }, 2);

        var ink = color with { A = .78f };
        if (rain)
        {
            for (int i = -1; i <= 1; i++)
            {
                var tail = center + new Vector2(i * 18 - 4, -9);
                var tip = tail + new Vector2(8, 15);
                DrawLine(tail, tip, ink, 2);
                DrawLine(tip, tip + new Vector2(-7, -3), ink, 2);
                DrawLine(tip, tip + new Vector2(1, -7), ink, 2);
            }
        }
        else
        {
            DrawLine(center - Vector2.Right * 6, center + Vector2.Right * 6, ink, 2);
            DrawLine(center - Vector2.Down * 6, center + Vector2.Down * 6, ink, 2);
        }
    }

    private void DrawPixelDisk(Vector2 center, float radius, Color color, int rim = 0)
    {
        const int step = 2;
        center = center.Round();
        int outer = Mathf.RoundToInt(radius / step);
        if (outer == 0) return;
        int inner = Mathf.Max(0, outer - rim / step);
        for (int row = -outer; row <= outer; row++)
        {
            int extent = Mathf.FloorToInt(Mathf.Sqrt(outer * outer - row * row));
            if (rim == 0 || Mathf.Abs(row) >= inner)
            {
                Span(-extent, row, 2 * extent + 1);
                continue;
            }
            int gap = Mathf.FloorToInt(Mathf.Sqrt(inner * inner - row * row));
            Span(-extent, row, extent - gap);
            Span(gap + 1, row, extent - gap);
        }

        void Span(int x, int y, int width)
        {
            if (width > 0) DrawRect(new Rect2(center + new Vector2(x * step - 1, y * step - 1), new Vector2(width * step, step)), color);
        }
    }

    private void OnTelegraph(Vector2 target, float duration, string pattern)
    {
        if (_isGiantRat) return;
        _target = target; _pattern = pattern; _duration = duration; _remaining = duration; QueueRedraw();
    }
    private void OnResolved(bool hit, Vector2 point, string pattern) { _remaining = 0; QueueRedraw(); }
    private void OnStaggered(float duration) { _remaining = 0; QueueRedraw(); }
}
