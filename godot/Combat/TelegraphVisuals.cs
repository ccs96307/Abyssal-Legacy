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
    private const int AmberRingSegments = 48;
    private float _amberWaveProgress = -1f;
    private readonly float[] _amberVisibleRadius = new float[AmberRingSegments];
    private readonly Vector2[] _basiliskFan = new Vector2[EnemyCombatant.BasiliskOcclusionRays + 1];
    private bool _basiliskPulse;
    private const int HarpyGuideSegments = 20;
    private bool _harpyFlightVisual;
    private readonly Vector2[] _harpyOutboundGuide = new Vector2[HarpyGuideSegments + 1];
    private readonly Vector2[] _harpyReturnGuide = new Vector2[HarpyGuideSegments + 1];
    private bool _burrowerCommitted;
    private float _burrowerBurstTimer;
    private int _burrowerBurstIndex = -1;
    private Vector2 _burrowerBurstCenter;

    public override void _Ready()
    {
        ZIndex = -1;
        _combatant = GetNodeOrNull<EnemyCombatant>(CombatantPath);
        _isGiantRat = GetParent()?.GetNodeOrNull<CreatureAnimationComponent>("CreatureAnimator")?.AssetId == "giant_rat";
        if (_combatant is null) return;
        _combatant.TelegraphStarted += OnTelegraph;
        _combatant.AttackCommitted += OnCommitted;
        _combatant.AttackResolved += OnResolved;
        _combatant.Staggered += OnStaggered;
        _combatant.EnemyDied += OnEnemyDied;
        _combatant.BurrowerErupted += OnBurrowerErupted;
    }
    public override void _Process(double delta)
    {
        bool changed = false;
        if (_remaining > 0)
        {
            _remaining = Mathf.Max(0, _remaining - (float)delta);
            changed = true;
        }
        if (_combatant?.IsAmberRippleActive == true)
        {
            _amberWaveProgress = _combatant.AmberRippleProgress;
            changed = true;
        }
        if (_burrowerBurstTimer > 0f)
        {
            _burrowerBurstTimer = Mathf.Max(0f, _burrowerBurstTimer - (float)delta);
            changed = true;
        }
        if (changed || _harpyFlightVisual || _burrowerCommitted || _combatant?.IsBatDiving == true) QueueRedraw();
    }
    public override void _Draw()
    {
        if (_combatant is null) return;
        bool batDiving = _combatant.IsBatDiving;
        if (_remaining <= 0 && _amberWaveProgress < 0f && !_harpyFlightVisual && !_burrowerCommitted
            && _burrowerBurstTimer <= 0f && !batDiving) return;
        float progress = 1f - _remaining / Mathf.Max(0.01f, _duration);
        float pulse = 0.65f + 0.35f * Mathf.Sin(progress * Mathf.Pi * 10f);
        var color = WarningColor with { A = 0.4f + 0.45f * progress };
        var targetLocal = ToLocal(_target);
        if (_combatant.IsGargoyleAirborne)
        {
            // Small, muted ground shadow follows the airborne body while the landing mark stays fixed.
            float lift = Mathf.Clamp(_combatant.GargoyleFlightHeight / EnemyCombatant.GargoyleMaximumFlightHeight, 0, 1);
            var shadowCenter = new Vector2(0, 2f + lift * 8f);
            DrawCircle(shadowCenter, 7f - lift * 2f, new Color("#17151a", .16f + (1f - lift) * .12f));
            DrawRect(new Rect2(shadowCenter + new Vector2(-5, -1), new Vector2(10, 2)), new Color("#17151a", .24f + (1f - lift) * .18f));
        }
        if (_remaining > 0 || batDiving) switch (_pattern)
        {
            case EnemyCombatant.BurrowerPattern:
                DrawBurrowerLane(progress, pulse);
                break;
            case EnemyCombatant.HarpyFeatherPattern:
                DrawHarpyFeatherTell(progress, pulse);
                break;
            case EnemyCombatant.GargoyleDivePattern:
                DrawGargoyleLanding(targetLocal, color, pulse);
                break;
            case EnemyCombatant.BatDivePattern or EnemyCombatant.ElderBatDivePattern:
                DrawBatDiveTell(targetLocal, _combatant.AttackRadius, _combatant.IsEliteBat, batDiving, progress);
                break;
            case EnemyCombatant.AmberRipplePattern:
                DrawAmberRippleTell(progress, pulse, color);
                break;
            case EnemyCombatant.BasiliskGazePattern:
                DrawBasiliskGaze(progress, pulse);
                break;
            case EnemyCombatant.TrollClubPattern:
                DrawCaveTrollClub(color, pulse);
                break;
            case EnemyCombatant.TrollMendPattern:
                DrawCaveTrollMend(_combatant.CaveTrollMendProgress, pulse);
                break;
            case EnemyCombatant.WispSiphonPattern:
                DrawWispTether(_combatant);
                break;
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

        if (_burrowerCommitted) DrawBurrowerLane(1f, pulse);
        if (_burrowerBurstTimer > 0f) DrawBurrowerBurst();

        if (_harpyFlightVisual) DrawHarpyFeatherFlight();

        if (_amberWaveProgress >= 0f)
        {
            float radius = Mathf.Lerp(EnemyCombatant.AmberRippleStartRadius, EnemyCombatant.AmberRippleEndRadius, _amberWaveProgress);
            var waveInk = new Color("#ffd46e", .95f * (1f - _amberWaveProgress * .28f));
            DrawAmberRing(radius - 6f, waveInk with { A = waveInk.A * .28f }, 2f, dashed: false);
            DrawAmberRing(radius, waveInk, 3f, dashed: false);
        }
    }

    private void DrawBatDiveTell(Vector2 end, float radius, bool elite, bool launched, float progress)
    {
        // Only the marked landing zone deals damage. The narrow center trace shows the flight direction.
        Color ink = elite ? new Color("#ffb298") : new Color("#ecbd88");
        float opacity = launched ? .48f : Mathf.Lerp(.42f, .88f, progress);
        Vector2 side = end.Normalized().Orthogonal();
        DrawLine(Vector2.Zero, end.Round(), ink with { A = opacity * .35f }, elite ? 3f : 1f);
        if (elite)
        {
            var edge = side * 8f;
            DrawLine(edge, (end + edge).Round(), ink with { A = opacity * .30f }, 1f);
            DrawLine(-edge, (end - edge).Round(), ink with { A = opacity * .30f }, 1f);
        }
        DrawPixelDisk(end.Round(), radius, ink with { A = opacity * .12f });
        DrawPixelDisk(end.Round(), radius, ink with { A = opacity }, 2);
    }

    private void DrawAmberRippleTell(float progress, float pulse, Color color)
    {
        DrawCircle(Vector2.Zero, 8f + progress * 5f, new Color("#f5a52f", .08f + progress * .13f));
        DrawAmberRing(EnemyCombatant.AmberRippleEndRadius,
            new Color("#ffd477", .17f + pulse * .12f), 1.5f);
        DrawLine(new Vector2(-5, 0), new Vector2(5, 0), color with { A = .75f }, 2f);
    }

    private void DrawBasiliskGaze(float progress, float pulse)
    {
        float fill = _basiliskPulse ? .48f - .32f * progress : .08f + .1f * progress;
        var edge = new Color("#c4ff9c", _basiliskPulse ? 1f - .45f * progress : .52f + .28f * pulse);
        DrawColoredPolygon(_basiliskFan, new Color("#92ef8d", fill));
        DrawPolyline(_basiliskFan, edge, 2f, true);
        DrawLine(_basiliskFan[^1], _basiliskFan[0], edge, 2f, true);
    }

    private void DrawWispTether(EnemyCombatant wisp)
    {
        if (!wisp.IsWispTetherActive) return;
        float progress = wisp.WispTetherProgress;
        Vector2 source = Vector2.Up * 34f * wisp.WorldUnit;
        Vector2 end = ToLocal(wisp.WispTetherPoint) + Vector2.Up * 31f * wisp.WorldUnit;
        Vector2 side = source.DirectionTo(end).Orthogonal();
        float tension = Mathf.Clamp(source.DistanceTo(end) / (EnemyCombatant.WispTetherReach * wisp.WorldUnit), 0, 1);
        Vector2 joint = source.Lerp(end, .48f) + side * Mathf.Sin(progress * Mathf.Tau * 2) * (1f - tension) * 8f;
        Color wire = new Color("#55adc6", .72f).Lerp(new Color("#d6fcff"), progress);
        Color halo = new Color("#488ac0", .22f + progress * .19f);
        DrawLine(source, joint, halo, 7f, true);
        DrawLine(joint, end, halo, 7f, true);
        DrawLine(source, joint, wire, 2f, true);
        DrawLine(joint, end, wire, 2f, true);
        for (int i = 0; i < 3; i++)
        {
            float along = (progress * 2f + i / 3f) % 1f;
            Vector2 mote = along < .48f ? source.Lerp(joint, along / .48f) : joint.Lerp(end, (along - .48f) / .52f);
            DrawRect(new Rect2(mote.Round() - Vector2.One, new Vector2(3, 3)), new Color("#d6fcff"));
        }
    }

    private void DrawCaveTrollClub(Color color, float pulse)
    {
        Vector2 forward = _combatant!.CaveTrollLockedDirection.Normalized();
        Vector2 side = forward.Orthogonal();
        float reach = EnemyCombatant.TrollClubRange * _combatant.WorldUnit;
        float halfWidth = EnemyCombatant.TrollClubRange * .52f * _combatant.WorldUnit;
        var nearLeft = -side * halfWidth;
        var nearRight = side * halfWidth;
        var farRight = forward * reach + side * halfWidth;
        var farLeft = forward * reach - side * halfWidth;
        var vertices = new[] { nearLeft, nearRight, farRight, farLeft };
        DrawColoredPolygon(vertices, new Color("#d89b54", .10f + .08f * pulse));
        var edge = new Color("#ffd990", .48f + .42f * pulse);
        DrawPolyline(vertices, edge, 2f, true);
        // Emphasize the far edge of the locked strike.
        DrawLine(farLeft, farRight, new Color("#f3c077", .75f + .2f * pulse), 3f, true);
        DrawPixelDisk(forward * reach, 3f, color with { A = .75f }, 2);
    }

    private void DrawCaveTrollMend(float progress, float pulse)
    {
        const int segments = 12;
        const float radius = 19f;
        var muted = new Color("#83a75a", .32f + .12f * pulse);
        var bright = new Color("#b6e17b", .88f);
        for (int i = 0; i < segments; i++)
        {
            float start = Mathf.Tau * i / segments;
            float end = Mathf.Tau * (i + .68f) / segments;
            var a = new Vector2(Mathf.Cos(start), Mathf.Sin(start)) * radius;
            var b = new Vector2(Mathf.Cos(end), Mathf.Sin(end)) * radius;
            DrawLine(a, b, i < Mathf.RoundToInt(progress * segments) ? bright : muted, 3f, true);
        }
        DrawLine(new Vector2(-5, 0), new Vector2(5, 0), new Color("#b6e17b", .62f), 2f);
        DrawLine(new Vector2(0, -5), new Vector2(0, 5), new Color("#d4f59b", .75f), 2f);
    }

    private void DrawGargoyleLanding(Vector2 center, Color color, float pulse)
    {
        center = center.Round();
        float radius = EnemyCombatant.GargoyleLandingRadius;
        // Static stepped boundary and central cross communicate a committed landing area.
        DrawCircle(center, radius, new Color("#e99e83", .09f));
        DrawPixelDisk(center, radius, color with { A = .72f * pulse }, 2);
        DrawLine(center + Vector2.Left * 5, center + Vector2.Right * 5,
            new Color("#ffd6b7", .78f), 2f);
        DrawLine(center + Vector2.Up * 5, center + Vector2.Down * 5,
            new Color("#ffd6b7", .78f), 2f);
    }

    private void DrawAmberRing(float radius, Color color, float width, bool dashed = true)
    {
        // Pixel-styled short dashes retain a clear ground-ring silhouette at game zoom.
        for (int i = 0; i < AmberRingSegments; i += dashed ? 2 : 1)
        {
            if (radius > _amberVisibleRadius[i] || radius > _amberVisibleRadius[(i + 1) % AmberRingSegments]) continue;
            float a = Mathf.Tau * i / AmberRingSegments;
            float b = Mathf.Tau * (i + 1) / AmberRingSegments;
            DrawLine(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, color, width, true);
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
        _target = target; _pattern = pattern; _duration = duration; _remaining = duration; _amberWaveProgress = -1f;
        if (pattern == EnemyCombatant.BurrowerPattern)
        {
            _burrowerCommitted = false;
            _burrowerBurstTimer = 0f;
            _burrowerBurstIndex = -1;
        }
        if (pattern == EnemyCombatant.HarpyFeatherPattern) CacheHarpyGuides();
        if (pattern == EnemyCombatant.AmberRipplePattern) CacheAmberWallOcclusion();
        if (pattern == EnemyCombatant.BasiliskGazePattern)
        {
            _basiliskPulse = false;
            CacheBasiliskFan();
        }
        QueueRedraw();
    }
    private void OnCommitted(Vector2 direction, string pattern)
    {
        if (pattern == EnemyCombatant.BurrowerPattern)
        {
            _burrowerCommitted = true;
            _remaining = 0f;
            QueueRedraw();
            return;
        }
        if (pattern == EnemyCombatant.HarpyFeatherPattern)
        {
            _harpyFlightVisual = true;
            _remaining = 0;
            QueueRedraw();
            return;
        }
        if (pattern == EnemyCombatant.BasiliskGazePattern)
        {
            _duration = _remaining = EnemyCombatant.BasiliskGazePulseDuration;
            _pattern = pattern;
            _basiliskPulse = true;
            CacheBasiliskFan();
            QueueRedraw();
            return;
        }
        if (pattern == EnemyCombatant.GargoyleDivePattern)
        {
            _remaining = EnemyCombatant.GargoyleFlightDuration;
            _duration = EnemyCombatant.GargoyleFlightDuration;
            QueueRedraw();
            return;
        }
        if (pattern != EnemyCombatant.AmberRipplePattern) return;
        _amberWaveProgress = 0f;
        _remaining = 0f;
        _duration = EnemyCombatant.AmberRippleDuration;
        CacheAmberWallOcclusion();
        SetProcess(true);
        QueueRedraw();
    }
    private void OnResolved(bool hit, Vector2 point, string pattern)
    {
        if (pattern == EnemyCombatant.BurrowerPattern) _burrowerCommitted = false;
        if (pattern == EnemyCombatant.HarpyFeatherPattern) _harpyFlightVisual = false;
        if (pattern == EnemyCombatant.BasiliskGazePattern && _basiliskPulse) return;
        _remaining = 0;
        if (pattern == EnemyCombatant.AmberRipplePattern) _amberWaveProgress = -1f;
        QueueRedraw();
    }
    private void OnStaggered(float duration) { _remaining = 0; _burrowerCommitted = false; QueueRedraw(); }

    private void DrawBurrowerLane(float progress, float pulse)
    {
        if (_combatant is null || _combatant.BurrowerLaneCount <= 0) return;
        Vector2 previous = ToLocal(_combatant.BurrowerLaneOrigin).Round();
        Color lane = new("#db9a62", .26f + progress * .18f);
        for (int i = 0; i < _combatant.BurrowerLaneCount; i++)
        {
            Vector2 center = ToLocal(_combatant.GetBurrowerLanePoint(i)).Round();
            DrawLine(previous, center, new Color("#c17b4b", .18f), 2f, true);
            bool released = _burrowerCommitted && i <= _combatant.BurrowerPulseIndex;
            Color ink = released ? new Color("#f27e52", .62f) : lane;
            DrawCircle(center, EnemyCombatant.BurrowerEruptionRadius * .65f * _combatant.WorldUnit,
                new Color("#cb784a", released ? .08f : .05f + progress * .08f));
            float radius = EnemyCombatant.BurrowerEruptionRadius * _combatant.WorldUnit;
            // High-contrast pixel keyline and warm inner edge stay readable over orange brick.
            DrawPixelDisk(center, radius, new Color("#292631", .96f), 5);
            DrawPixelDisk(center, radius - 2f * _combatant.WorldUnit,
                new Color("#ffe0a3", .98f), 2);
            DrawPixelDisk(center, radius - 4f * _combatant.WorldUnit,
                ink with { A = ink.A * (released ? 1f : pulse) }, 2);
            // A small center crack and four ticks give the tell a distinct buried-impact read.
            DrawLine(center + new Vector2(-3f, 0f), center + new Vector2(1f, 1f),
                new Color("#332a31", .9f), 2f, true);
            DrawLine(center + new Vector2(1f, 1f), center + new Vector2(4f, -2f),
                new Color("#332a31", .9f), 2f, true);
            float tick = 4f * _combatant.WorldUnit;
            DrawLine(center - Vector2.Right * tick, center + Vector2.Right * tick, ink with { A = ink.A * .86f }, 2f, true);
            DrawLine(center - Vector2.Up * tick, center + Vector2.Up * tick, ink with { A = ink.A * .86f }, 2f, true);
            previous = center;
        }
    }

    private void DrawBurrowerBurst()
    {
        float progress = 1f - _burrowerBurstTimer / .28f;
        float radius = Mathf.Lerp(EnemyCombatant.BurrowerEruptionRadius * .38f,
            EnemyCombatant.BurrowerEruptionRadius * 1.08f, progress) * (_combatant?.WorldUnit ?? 1f);
        Color glow = new("#ffba66", .78f * (1f - progress));
        DrawPixelDisk(ToLocal(_burrowerBurstCenter).Round(), radius, glow, 2);
        Vector2 center = ToLocal(_burrowerBurstCenter).Round();
        for (int i = 0; i < 8; i++)
        {
            float angle = Mathf.Tau * i / 8f;
            float distance = (8f + progress * 16f) * (_combatant?.WorldUnit ?? 1f);
            Vector2 dust = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            DrawRect(new Rect2(dust.Round() - Vector2.One * 2f, new Vector2(4f, 3f)),
                new Color("#d99a5e", .75f * (1f - progress)));
        }
    }

    private void OnBurrowerErupted(Vector2 center, int index)
    {
        _burrowerBurstCenter = center;
        _burrowerBurstIndex = index;
        _burrowerBurstTimer = .28f;
        QueueRedraw();
    }

    private void DrawHarpyFeatherTell(float progress, float pulse)
    {
        if (_combatant is null) return;
        Color warm = new Color("#ffd28a", .45f + .48f * pulse);
        Color violet = new Color("#c6a4ef", .52f + .42f * pulse);
        float featherWidth = EnemyCombatant.HarpyFeatherHitRadius * 2f;
        float bandAlpha = .14f + .09f * progress;
        DrawPolyline(_harpyOutboundGuide, new Color("#f7b75e", bandAlpha), featherWidth, true);
        DrawPolyline(_harpyOutboundGuide, warm, 2.5f, true);
        DrawPolyline(_harpyReturnGuide, new Color("#9270c7", bandAlpha), featherWidth, true);
        DrawPolyline(_harpyReturnGuide, violet, 2f, true);
        Vector2 outboundEnd = _harpyOutboundGuide[^1];
        DrawLine(outboundEnd - Vector2.One * 5f, outboundEnd + Vector2.One * 5f, warm, 2f, true);
    }

    private void DrawHarpyFeatherFlight()
    {
        if (_combatant is null) return;
        // Continue showing the exact same locked two-lane geometry after release.
        DrawPolyline(_harpyOutboundGuide, new Color("#f4bd68", .32f), 1f, true);
        DrawPolyline(_harpyReturnGuide, new Color("#c6a4ef", .34f), 1f, true);
        if (_combatant.ActiveHarpyFeather is not { } feather) return;
        Vector2 at = ToLocal(feather.GlobalPosition + Vector2.Up * (24f * feather.WorldUnit));
        Color ink = feather.Leg == HarpyFeather.FlightLeg.Outbound
            ? new Color("#ffe2a6") : new Color("#d9c4ff");
        DrawCircle(at, 6f, ink with { A = .24f });
        DrawRect(new Rect2(at.Round() - Vector2.One * 2f, Vector2.One * 4f), ink);
    }

    private void CacheHarpyGuides()
    {
        if (_combatant is null) return;
        Vector2 origin = _combatant.HarpyFeatherOrigin;
        Vector2 direction = _combatant.HarpyFeatherDirection;
        float length = _combatant.HarpyFeatherWorldLength;
        float sideOffset = _combatant.HarpyFeatherWorldSideOffset;
        for (int i = 0; i <= HarpyGuideSegments; i++)
        {
            float progress = i / (float)HarpyGuideSegments;
            _harpyOutboundGuide[i] = ToLocal(HarpyFeather.EvalPath(origin,
                direction, length, false, progress, sideOffset));
            _harpyReturnGuide[i] = ToLocal(HarpyFeather.EvalPath(origin,
                direction, length, true, progress, sideOffset));
        }
    }

    private void CacheAmberWallOcclusion()
    {
        if (_combatant is null) return;
        float worldUnit = Mathf.Max(.001f, _combatant.WorldUnit);
        const float maxRadius = EnemyCombatant.AmberRippleEndRadius;
        for (int i = 0; i < AmberRingSegments; i++)
        {
            float angle = Mathf.Tau * i / AmberRingSegments;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var end = _combatant.GlobalPosition + direction * (maxRadius * worldUnit);
            using var ray = PhysicsRayQueryParameters2D.Create(_combatant.GlobalPosition, end, 1);
            ray.Exclude = [_combatant.GetRid()];
            var hit = _combatant.GetWorld2D().DirectSpaceState.IntersectRay(ray);
            _amberVisibleRadius[i] = hit.Count == 0 ? maxRadius
                : Mathf.Clamp(_combatant.GlobalPosition.DistanceTo((Vector2)hit["position"]) / worldUnit, 0f, maxRadius);
        }
    }

    private void CacheBasiliskFan()
    {
        if (_combatant is null) return;
        float worldUnit = Mathf.Max(.001f, _combatant.WorldUnit);
        Vector2 direction = _combatant.BasiliskGazeDirection;
        _basiliskFan[0] = ToLocal(_combatant.GlobalPosition);
        float range = EnemyCombatant.BasiliskGazeRange * worldUnit;
        for (int i = 0; i < EnemyCombatant.BasiliskOcclusionRays; i++)
        {
            float angle = Mathf.Lerp(-EnemyCombatant.BasiliskGazeHalfAngle, EnemyCombatant.BasiliskGazeHalfAngle,
                i / (EnemyCombatant.BasiliskOcclusionRays - 1f));
            var rayDirection = direction.Rotated(angle);
            var end = _combatant.GlobalPosition + rayDirection * range;
            using var ray = PhysicsRayQueryParameters2D.Create(_combatant.GlobalPosition, end, 1);
            ray.Exclude = [_combatant.GetRid()];
            var hit = _combatant.GetWorld2D().DirectSpaceState.IntersectRay(ray);
            var stop = hit.Count == 0 ? end : (Vector2)hit["position"];
            _basiliskFan[i + 1] = ToLocal(stop);
        }
    }

    private void OnEnemyDied(Node? killer)
    {
        _amberWaveProgress = -1f;
        _remaining = 0f;
        _harpyFlightVisual = false;
        _burrowerCommitted = false;
        _burrowerBurstTimer = 0f;
        QueueRedraw();
    }
}
