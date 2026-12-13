using Godot;

namespace AbyssalLegacy.Combat;

/// <summary>Ground-plane contact keys for the release and follow-through of the six-cel LPC slash.</summary>
public static class LpcWarriorStroke
{
    public const float FrameTime = .075f;
    public const float Duration = 6 * FrameTime;
    public const float ContactStart = 3 * FrameTime;
    public const float SlashSoundTime = ContactStart - .025f;
    public const float ContactEnd = 5.7f * FrameTime;

    public readonly record struct Blade(Vector2 Hand, Vector2 Tip)
    {
        public Blade Lerp(Blade to, float weight) => new(Hand.Lerp(to.Hand, weight), Tip.Lerp(to.Tip, weight));
    }

    // Measured from cels 3–5 and projected from the torso plane. The screen's
    // vertical component is foreshortened, so the ground keys retain forward reach.
    private static readonly Blade[] Down = [
        new(new(-5, 2), new(-32, 22)), new(new(13, 0), new(32, 30)), new(new(19, -1), new(38, 17))
    ];
    private static readonly Blade[] Left = [
        new(new(-15, 1), new(-29, 21)), new(new(-20, -5), new(-46, -6)), new(new(-15, -10), new(-34, -30))
    ];
    private static readonly Blade[] Right = [
        new(new(15, 1), new(29, 21)), new(new(20, -5), new(46, -6)), new(new(15, -10), new(34, -30))
    ];
    private static readonly Blade[] Up = [
        new(new(-10, -2), new(-25, -25)), new(new(10, -7), new(22, -41)), new(new(19, -6), new(41, -31))
    ];

    // The rear one-handed release crosses the overhead trail before ending
    // on the same side as the winding arm. Keep the forward point in reach.
    private static readonly Blade[] UpOneHanded = [
        Up[0], new(new(-10, -7), new(0, -41)), new(new(-19, -6), new(-41, -31))
    ];

    public static Blade Sample(Vector2 aim, float time, bool armed, bool oneHanded = false)
    {
        var keys = HeroSwordStroke.Facing(aim) switch
        {
            "left" => Left, "right" => Right, "up" => oneHanded ? UpOneHanded : Up, _ => Down
        };
        float frame = Mathf.Clamp((time - ContactStart) / FrameTime, 0, keys.Length - 1);
        int first = Mathf.Min((int)frame, keys.Length - 2);
        var pose = keys[first].Lerp(keys[first + 1], frame - first);
        if (armed) return pose;
        Vector2 hand = pose.Hand.LimitLength(8);
        return new(hand, hand + aim * 9);
    }
}
