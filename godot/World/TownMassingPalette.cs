using Godot;

namespace AbyssalLegacy;

/// <summary>Neutral, flat colors used for geometry-first building previews.</summary>
internal static class TownMassingPalette
{
    internal static readonly Color Wall = new("#c8c2b5");
    internal static readonly Color RoofLight = new("#a9b6bb");
    internal static readonly Color RoofShade = new("#667984");
    internal static readonly Color Side = RoofShade;
    internal static readonly Color Shadow = RoofShade;
    internal static readonly Color Ridge = Wall;
}
