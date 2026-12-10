using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy;

/// <summary>Original pixel glyphs for attributes, actions, affixes and visible conditions.</summary>
public static class IconArt
{
    private const string Root = "res://Assets/Art/Icons/Runes/";
    private static readonly HashSet<string> Known = new(StringComparer.Ordinal)
    {
        "strength", "dexterity", "vitality", "energy", "attack", "dodge", "sprint", "ember_pulse", "potion", "petrified",
        "keen", "heavy", "vital", "surefoot", "ember", "tempered", "quickened", "leeching", "draining", "balanced",
        "blood_price", "lead_weight", "hollowing", "wayfarer_mail", "chitin_mail", "goblin_hood", "bone_greaves", "elite", "elite_enemy",
        "stout", "warded", "nimble", "of_vigor", "of_guarding", "of_focus", "bastion", "bulwark", "reflecting", "of_deflection", "of_warding", "garnet", "sapphire", "steadfast", "of_precision", "of_endurance",
        "frenzied", "armored", "vampiric", "arcane", "aegis_buckler", "ember_band", "elite_frenzied", "elite_armored", "elite_vampiric", "elite_arcane"
    };
    private static readonly Dictionary<string, Texture2D> Cache = new(StringComparer.Ordinal);

    /// <summary>Returns the small nearest-filtered rune texture for a stable content key, or null if unmapped.</summary>
    public static Texture2D? Lookup(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        string id = key.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        if (!Known.Contains(id)) return null;
        if (Cache.TryGetValue(id, out Texture2D? texture)) return texture;
        texture = GD.Load<Texture2D>(Root + id + ".png");
        if (texture is not null) Cache[id] = texture;
        return texture;
    }
}
