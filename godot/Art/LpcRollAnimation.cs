using System;

namespace AbyssalLegacy.Art;

internal static class LpcRollAnimation
{
    public const string FileName = "lpc_roll.png";
    public const string TexturePath = "res://Assets/Art/SwordReference/" + FileName;

    // On a 60 Hz timeline, the inverted poses pass quickly and the planted
    // recovery reads for two ticks before control returns to locomotion.
    private static ReadOnlySpan<int> StartTicks => [0, 1, 3, 5, 7, 9, 10, 12, 14, 16, 18, 20];
    public static int FrameCount => StartTicks.Length;

    public static int FrameAt(double time)
    {
        double tick = time * 60 + .0001;
        var starts = StartTicks;
        for (int frame = starts.Length - 1; frame > 0; frame--)
            if (tick >= starts[frame]) return frame;
        return 0;
    }
}
