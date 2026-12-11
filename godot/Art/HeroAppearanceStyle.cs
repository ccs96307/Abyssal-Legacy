using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using FileAccess = Godot.FileAccess;

namespace AbyssalLegacy.Art;

/// <summary>Stable IDs and atlas resolution for player appearance variants.</summary>
public static class HeroAppearanceStyle
{
    public const string Original = "original";
    public const string Ranger = "ranger";
    public const string Knight = "knight";
    public const string CustomBase = "custom_base";
    private const string Art = "res://Assets/Art/SwordReference/";
    private const int NativeCellSize = 128;
    private const int HighDetailCellSize = 1536;
    private static readonly Dictionary<string, Dictionary<string, PackedCel[]>> PackedFrameCache = new(StringComparer.Ordinal);

    public readonly record struct PackedCel(Rect2I Region, Vector2I Margin);

    public static string Normalize(string? id) => id is Ranger or Knight or CustomBase ? id : Original;
    public static bool IsHighDetail(string? id) => Normalize(id) == CustomBase;
    public static int CellSize(string? id) => IsHighDetail(id) ? HighDetailCellSize : NativeCellSize;
    public static int Density(string? id) => CellSize(id) / NativeCellSize;
    public static string VariantDirectory(string? id) => Art + "HeroVariants/" + Normalize(id) + "/";

    public static void EnsureAssetsReady(string? id)
    {
        if (Normalize(id) != CustomBase) return;
        string[] packed = ["lpc_idle", "lpc_walk", "lpc_roll", "lpc_unarmed_attack", "lpc_guard", "slash_attack", "dagger_attack", "greatsword_attack", "staff_attack"];
        foreach (string name in packed)
        {
            string png = VariantDirectory(id) + name + ".png";
            string json = VariantDirectory(id) + name + ".json";
            if (!ResourceLoader.Exists(png) || !FileAccess.FileExists(json))
                throw new InvalidOperationException($"High-detail hero art is incomplete. Expected both {png} and {json}.");
        }
        foreach (string weapon in new[] { "slash", "dagger", "greatsword", "staff" })
        {
            string mask = VariantDirectory(id) + weapon + "_blade_mask.png";
            if (!ResourceLoader.Exists(mask))
                throw new InvalidOperationException($"High-detail hero art is missing its aligned blade mask: {mask}");
        }
        string portrait = VariantDirectory(id) + "portrait.png";
        if (!ResourceLoader.Exists(portrait))
            throw new InvalidOperationException($"High-detail hero art is missing its portrait: {portrait}");
    }

    public static string TexturePath(string? id, string fileName)
    {
        string style = Normalize(id);
        string original = Art + (fileName == "portrait.png" ? "lpc_adventurer_icon.png" : fileName);
        if (style == Original) return original;
        string variant = VariantDirectory(style) + fileName;
        if (style == CustomBase && fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            && fileName != "portrait.png" && !fileName.EndsWith("_blade_mask.png", StringComparison.OrdinalIgnoreCase)
            && !FileAccess.FileExists(VariantDirectory(style) + Path.GetFileNameWithoutExtension(fileName) + ".json"))
            return original;
        return ResourceLoader.Exists(variant) ? variant : original;
    }

    public static string MetadataPath(string? id, string fileName) =>
        VariantDirectory(id) + Path.GetFileNameWithoutExtension(fileName) + ".json";

    public static bool TryGetPackedCel(string? id, string sheetFileName, string animation, int frame, out PackedCel cel)
    {
        cel = default;
        if (!IsHighDetail(id)) return false;
        string metadataPath = MetadataPath(id, sheetFileName);
        if (!ResourceLoader.Exists(TexturePath(id, sheetFileName)) || !FileAccess.FileExists(metadataPath)) return false;
        string cacheKey = Normalize(id) + "/" + sheetFileName;
        if (!PackedFrameCache.TryGetValue(cacheKey, out var animations))
        {
            using var json = new Json();
            Error parse = json.Parse(FileAccess.GetFileAsString(metadataPath));
            if (parse != Error.Ok || json.Data.VariantType != Variant.Type.Dictionary)
                throw new InvalidOperationException($"Invalid high-detail hero atlas metadata: {metadataPath}");
            var root = json.Data.AsGodotDictionary();
            if (!root.ContainsKey("cell_size") || root["cell_size"].AsInt32() != HighDetailCellSize || !root.ContainsKey("animations"))
                throw new InvalidOperationException($"Hero atlas metadata must use {HighDetailCellSize}px virtual cels: {metadataPath}");
            animations = new Dictionary<string, PackedCel[]>(StringComparer.Ordinal);
            var entries = root["animations"].AsGodotDictionary();
            foreach (Variant key in entries.Keys)
            {
                var frameEntries = entries[key].AsGodotArray();
                var regions = new PackedCel[frameEntries.Count];
                for (int i = 0; i < regions.Length; i++)
                {
                    var values = frameEntries[i].AsGodotArray();
                    if (values.Count < 6) throw new InvalidOperationException($"Hero atlas frame must be [x,y,w,h,left,top]: {metadataPath} / {key}");
                    int x = values[0].AsInt32(), y = values[1].AsInt32();
                    int width = values[2].AsInt32(), height = values[3].AsInt32();
                    int left = values[4].AsInt32(), top = values[5].AsInt32();
                    if (x < 0 || y < 0 || width <= 0 || height <= 0 || left < 0 || top < 0
                        || left + width > HighDetailCellSize || top + height > HighDetailCellSize)
                        throw new InvalidOperationException($"Hero atlas frame exceeds its virtual cel: {metadataPath} / {key} / frame {i}");
                    // Store the draw region and normalized offset; atlas bounds are validated by MakePackedFrame.
                    regions[i] = new PackedCel(new Rect2I(x, y, width, height), new Vector2I(left, top));
                }
                animations[key.AsString()] = regions;
            }
            PackedFrameCache[cacheKey] = animations;
        }
        if (!animations.TryGetValue(animation, out var frames) || (uint)frame >= (uint)frames.Length) return false;
        cel = frames[frame];
        return true;
    }

    public static AtlasTexture MakePackedFrame(Texture2D atlas, PackedCel cel)
    {
        var region = cel.Region;
        if (region.Position.X < 0 || region.Position.Y < 0 || region.End.X > atlas.GetWidth() || region.End.Y > atlas.GetHeight())
            throw new InvalidOperationException($"Packed hero cel is outside its texture: {region} / {atlas.GetSize()}");
        return new AtlasTexture
        {
            Atlas = atlas,
            Region = new Rect2(region.Position, region.Size),
            Margin = new Rect2(cel.Margin.X, cel.Margin.Y, HighDetailCellSize - region.Size.X, HighDetailCellSize - region.Size.Y),
            FilterClip = true,
        };
    }

    public static string ReadPreference()
    {
        using var preferences = new ConfigFile();
        preferences.Load("user://settings.cfg");
        return Normalize(preferences.GetValue("game", "hero_style", CustomBase).AsString());
    }
}
