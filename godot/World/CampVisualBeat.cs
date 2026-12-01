using Godot;

namespace AbyssalLegacy;

/// <summary>Phase of the camp's two-cel idle cycle, shared by its actors and scenery.</summary>
internal static class CampVisualBeat
{
    public const double CelSeconds = .125;
    public const double IdleCycle = CelSeconds * 2;
    private static readonly StringName ElapsedProperty = new("elapsed");
    private static readonly StringName FireElapsedProperty = new("fire_elapsed");

    public static double Read(Node? atmosphere) => atmosphere?.Get(ElapsedProperty).AsDouble() ?? 0;

    public static double ReadFire(Node? atmosphere) => atmosphere?.Get(FireElapsedProperty).AsDouble() ?? 0;

    public static int FrameAt(double elapsed, int frameCount) =>
        (int)((elapsed + 1e-7) / CelSeconds) % frameCount;
}
