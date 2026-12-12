using Godot;

namespace AbyssalLegacy.Art;

/// <summary>Stable IDs and atlas resolution for player appearance variants.</summary>
public static class HeroAppearanceStyle
{
    public const string Original = "original";
    public const string Ranger = "ranger";
    public const string Knight = "knight";
    private const string Art = "res://Assets/Art/SwordReference/";

    // Legacy custom_base preferences now select the Original LPC adventurer.
    public static string Normalize(string? id) => id is Ranger or Knight ? id : Original;

    public static string TexturePath(string? id, string fileName)
    {
        string style = Normalize(id);
        string original = Art + (fileName == "portrait.png" ? "lpc_adventurer_icon.png" : fileName);
        if (style == Original) return original;
        string variant = Art + "HeroVariants/" + style + "/" + fileName;
        return ResourceLoader.Exists(variant) ? variant : original;
    }

    public static string ReadPreference()
    {
        using var preferences = new ConfigFile();
        preferences.Load("user://settings.cfg");
        return Normalize(preferences.GetValue("game", "hero_style", Original).AsString());
    }
}
