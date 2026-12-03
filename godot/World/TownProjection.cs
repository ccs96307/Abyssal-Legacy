using Godot;

namespace AbyssalLegacy;

/// <summary>
/// Shared parallel projection for the town. Every object uses the same world
/// origin and basis, so neighboring buildings, props, and thresholds join.
/// </summary>
internal static class TownProjection
{
    internal const float DepthScale = 22f / 32f;
    internal const float HeightScale = .7262f;

    internal static Vector2 Ground(Vector2 worldPoint) => new(worldPoint.X, worldPoint.Y * DepthScale);
    internal static Vector2 Ground(Vector2I worldPoint) => Ground((Vector2)worldPoint);
    internal static Vector2 UnprojectGround(Vector2 screenPoint) =>
        new(screenPoint.X, screenPoint.Y / DepthScale);

    /// <summary>Project a ground point into a local elevation canvas.</summary>
    internal static Vector2 LocalGround(Vector2 worldPoint, Vector2I projectedOrigin) =>
        Ground(worldPoint) - (Vector2)projectedOrigin;

    /// <summary>Project height as vertical screen rise, independent of ground depth.</summary>
    internal static Vector2 LocalSurface(Vector2 worldPoint, Vector2I projectedOrigin, float height) =>
        LocalGround(worldPoint, projectedOrigin) + Vector2.Up * (height * HeightScale);

    internal static int ScreenHeight(float worldHeight) => Mathf.RoundToInt(worldHeight * HeightScale);
}
