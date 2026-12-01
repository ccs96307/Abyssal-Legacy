using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy.Combat;

/// <summary>One stroke in the hero's native sprite pixels. Both rendering and contact sample this pose.</summary>
public static class HeroSwordStroke
{
    public const int AttackFrameCount = 28;
    public const float AttackFps = 60f;
    public const float Windup = 6f / AttackFps;
    public const float ActiveEnd = 20f / AttackFps;
    public const float TrailStart = 10f / AttackFps;
    public const float TrailEnd = 14f / AttackFps;
    public const float LungeEnd = 19f / AttackFps;
    public const float LungeDistance = 4.4f;
    public const float Duration = AttackFrameCount / AttackFps;
    public const float RollDuration = .36f;
    public const float RollDistance = 210f;
    public const float RollInvulnerableTime = .22f;
    public const float BladeScale = 1.16f;
    public const float BladeLength = 32f * BladeScale;
    private const float GuardLengthScale = .76f;
    public static readonly Vector2 CellCenter = new(24, 24);
    private static readonly Dictionary<string, Vector2[]> GripAnchors = new();
    private static readonly Dictionary<string, CurvePoint[]> BladeCurves = new();
    private static readonly (int Frame, float Scale)[] ProjectionKeys = [(0, .76f), (3, .78f), (7, .84f), (10, .94f), (14, .98f), (19, .90f), (27, .76f)];

    public readonly record struct BladeKey(int Frame, Vector2 Hilt, Vector2 Tip, float Projection = 1f);

    private readonly record struct CurvePoint(int Frame, float Angle, float Projection, float Slope = 0);

    public readonly record struct Pose(int Frame, Vector2 BladeHilt, float Angle, float LengthScale)
    {
        public Vector2 Hilt => BladeHilt - CellCenter;
        public Vector2 Tip(float length) => Hilt + Vector2.FromAngle(Angle) * length;
    }

    public static string Facing(Vector2 aim) =>
        Mathf.Abs(aim.X) > Mathf.Abs(aim.Y) ? (aim.X < 0 ? "left" : "right") : (aim.Y < 0 ? "up" : "down");

    public static Vector2 RestGrip(string facing, int pattern = 1)
    {
        if (pattern == 1 && GripAnchors.TryGetValue(facing, out var anchors) && anchors.Length == AttackFrameCount)
            return anchors[0];
        return facing switch
        {
            "left" => new(21f, 27f),
            "right" => new(pattern == 1 ? 26f : 29f, pattern == 1 ? 28f : 31f),
            "up" => new(31f, 30f),
            _ => new(16f, 31f)
        };
    }

    public static void SetGripAnchors(string facing, Vector2[] anchors)
    {
        if (anchors.Length != AttackFrameCount)
            throw new System.ArgumentException($"Expected {AttackFrameCount} grip anchors for {facing}, got {anchors.Length}.");
        GripAnchors[facing] = anchors;
    }

    public static void SetBladeKeys(string facing, BladeKey[] keys)
    {
        if (keys.Length < 2 || keys[0].Frame != 0 || keys[^1].Frame != AttackFrameCount - 1)
            throw new System.ArgumentException($"Blade keys for {facing} must include frames 0 and {AttackFrameCount - 1}.");

        var curve = new CurvePoint[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            BladeKey key = keys[i];
            if (i > 0 && key.Frame <= keys[i - 1].Frame)
                throw new System.ArgumentException($"Blade keys for {facing} must be in frame order.");
            if (!key.Hilt.IsEqualApprox(GripAnchors[facing][key.Frame]) || key.Projection <= 0)
                throw new System.ArgumentException($"Invalid grip or projection for {facing} at frame {key.Frame}.");
            float heading = (key.Tip - key.Hilt).Angle();
            // Unwrap once so a stroke can travel through the +/-180 degree boundary.
            float angle = i == 0 ? heading : curve[i - 1].Angle + Mathf.AngleDifference(curve[i - 1].Angle, heading);
            curve[i] = new(key.Frame, angle, key.Projection);
        }
        // The actor begins and ends still. The harmonic mean joins the speeds
        // of adjacent segments without overshooting or adding a second swing.
        for (int i = 1; i < curve.Length - 1; i++)
        {
            CurvePoint previous = curve[i - 1], current = curve[i], next = curve[i + 1];
            float before = current.Frame - previous.Frame, after = next.Frame - current.Frame;
            float incoming = (current.Angle - previous.Angle) / before;
            float outgoing = (next.Angle - current.Angle) / after;
            if (incoming * outgoing <= 0) continue;
            float w1 = 2 * after + before, w2 = after + 2 * before;
            curve[i] = current with { Slope = (w1 + w2) / (w1 / incoming + w2 / outgoing) };
        }
        BladeCurves[facing] = curve;
    }

    private static Vector2 FacingVector(string facing) => facing switch
    {
        "left" => Vector2.Left, "right" => Vector2.Right, "up" => Vector2.Up, _ => Vector2.Down
    };

    private static float InterpolateAngle(CurvePoint from, CurvePoint to, float t, float span)
    {
        float u = 1 - t;
        return u * u * (1 + 2 * t) * from.Angle + t * t * (3 - 2 * t) * to.Angle
            + span * u * t * (u * from.Slope - t * to.Slope);
    }

    public static float ProjectionForFrame(int frame)
    {
        frame = Mathf.Clamp(frame, 0, AttackFrameCount - 1);
        for (int i = 1; i < ProjectionKeys.Length; i++)
        {
            if (frame > ProjectionKeys[i].Frame) continue;
            float t = (float)(frame - ProjectionKeys[i - 1].Frame) / (ProjectionKeys[i].Frame - ProjectionKeys[i - 1].Frame);
            return Mathf.Lerp(ProjectionKeys[i - 1].Scale, ProjectionKeys[i].Scale, t);
        }
        return ProjectionKeys[^1].Scale;
    }

    public static float ContactStart(Vector2 aim) =>
        Mathf.Abs(aim.Y) >= Mathf.Abs(aim.X) ? 9f / AttackFps : Windup;

    public static float LungeSpeed(float time)
    {
        float duration = LungeEnd - Windup;
        float t = Mathf.Clamp((time - Windup) / duration, 0, 1);
        float weight = Mathf.Sin(Mathf.Pi * t);
        return LungeDistance * 2f / duration * weight * weight;
    }

    public static Pose Sample(Vector2 aim, float time) => SampleInternal(aim, time, false);
    public static Pose SampleContinuous(Vector2 aim, float time) => SampleInternal(aim, time, true);

    private static Pose SampleInternal(Vector2 aim, float time, bool interpolateHand)
    {
        if (aim.LengthSquared() < .0001f) aim = Vector2.Down;
        string facing = Facing(aim);
        if (!BladeCurves.TryGetValue(facing, out var curve)) return RestPose(facing);

        float frameTime = Mathf.Clamp(time * AttackFps, 0, AttackFrameCount - 1);
        int displayedFrame = Mathf.RoundToInt(frameTime);
        Vector2[] grips = GripAnchors[facing];
        Vector2 grip = grips[displayedFrame];
        if (interpolateHand)
        {
            // Physics also visits instants between displayed poses to catch the swept blade.
            int index = Mathf.FloorToInt(frameTime);
            grip = grips[index].Lerp(grips[Mathf.Min(index + 1, grips.Length - 1)], frameTime - index);
        }

        int upper = 1;
        while (upper < curve.Length - 1 && curve[upper].Frame < frameTime) upper++;
        CurvePoint a = curve[upper - 1], b = curve[upper];
        float span = b.Frame - a.Frame;
        float t = (frameTime - a.Frame) / span;
        float angle = InterpolateAngle(a, b, t, span);
        // Diagonal clicks steer the cutting pass. Both endpoints meet the same idle glove and blade.
        float aimWeight = Mathf.SmoothStep(0, 1, frameTime / (Windup * AttackFps))
            * (1 - Mathf.SmoothStep(0, 1, (frameTime - ActiveEnd * AttackFps) / (AttackFrameCount - 1 - ActiveEnd * AttackFps)));
        angle += Mathf.AngleDifference(FacingVector(facing).Angle(), aim.Angle()) * aimWeight;
        return new(displayedFrame, grip, angle, Mathf.Lerp(a.Projection, b.Projection, t));
    }

    public static Pose RestPose(string facing)
    {
        if (BladeCurves.TryGetValue(facing, out var curve))
            return new(0, RestGrip(facing), curve[0].Angle, curve[0].Projection);
        return new(0, RestGrip(facing), FacingVector(facing).Angle(), GuardLengthScale);
    }
}
