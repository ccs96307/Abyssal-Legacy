using Godot;

namespace AbyssalLegacy;

/// <summary>Distinguishes paintable ground tiles from placed town fixtures.</summary>
public enum CreativeTownKind
{
    Surface,
    Fixture,
}

/// <summary>Localized catalog metadata for a creative-town material.</summary>
public sealed record CreativeTownAsset
{
    public string Id { get; init; } = "";
    public string Category { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string NameZh { get; init; } = "";
    public string TexturePath { get; init; } = "";
    public Rect2I? Region { get; init; }
    public Vector2I Size { get; init; } = Vector2I.One;
    public CreativeTownKind Kind { get; init; } = CreativeTownKind.Surface;
    public bool RequiresFloor => Category is "Interiors" or "Professions";
}
