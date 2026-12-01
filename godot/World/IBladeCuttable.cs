using Godot;

namespace AbyssalLegacy;

/// <summary>Shared live-sword contact contract for small cuttable camp foliage.</summary>
public interface IBladeCuttable
{
    float ContactRadius { get; }
    bool TryCut(Vector2 hand, Vector2 tip);
}
