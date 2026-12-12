using Godot;
using System;
using System.Collections.Generic;

namespace AbyssalLegacy.Art;

/// <summary>Native-pixel four-way LPC frames shared by the workshop displays and player.</summary>
public static class WorkshopLpcVisuals
{
    public const int Cell = 192;
    public static readonly Vector2 FootOffset = new(0, -32);
    internal const float ActionCelSeconds = .075f;
    private const string Directory = "res://Assets/Art/WorkshopLpc/";
    private static readonly string[] Directions = ["down", "left", "right", "up"];
    private static readonly Dictionary<string, SpriteFrames> Cache = new(StringComparer.Ordinal);

    public static SpriteFrames LoadFrames(string id)
    {
        if (Cache.TryGetValue(id, out var existing)) return existing;

        var frames = new SpriteFrames();
        frames.RemoveAnimation("default");
        float locomotionFps = (float)(1 / CampVisualBeat.CelSeconds);
        AddSheet(frames, id, "idle", "idle", locomotionFps, true);
        AddSheet(frames, id, "walk", "walk", locomotionFps, true);
        AddSheet(frames, id, "action", "attack", 1 / ActionCelSeconds, false);
        // The original LPC set lacks a tumble for these layers. Use the directional
        // locomotion cels for a quick step during the controller's dodge interval.
        string dodgeSheet = ResourceLoader.Exists($"{Directory}{id}/dodge.png") ? "dodge" : "walk";
        AddSheet(frames, id, dodgeSheet, "dodge", 12f, false);
        if (ResourceLoader.Exists($"{Directory}{id}/guard.png"))
            AddSheet(frames, id, "guard", "guard", 12f, false);
        if (ResourceLoader.Exists($"{Directory}{id}/guard_walk.png"))
            AddSheet(frames, id, "guard_walk", "guardwalk", locomotionFps, true);
        Cache.Add(id, frames);
        return frames;
    }

    private static void AddSheet(SpriteFrames frames, string id, string file, string action, float speed, bool loop)
    {
        string path = $"{Directory}{id}/{file}.png";
        var sheet = GD.Load<Texture2D>(path);
        if (sheet is null || sheet.GetHeight() != Cell * Directions.Length || sheet.GetWidth() < Cell
            || sheet.GetWidth() % Cell != 0)
            throw new InvalidOperationException($"Invalid four-direction LPC workshop sheet: {path}");

        int frameCount = sheet.GetWidth() / Cell;
        for (int row = 0; row < Directions.Length; row++)
        {
            string animation = $"{action}_{Directions[row]}";
            frames.AddAnimation(animation);
            frames.SetAnimationSpeed(animation, speed);
            frames.SetAnimationLoopMode(animation, loop ? SpriteFrames.LoopMode.Linear : SpriteFrames.LoopMode.None);
            for (int col = 0; col < frameCount; col++)
                frames.AddFrame(animation, PixelArtFactory.MakeRegion(sheet, new Vector2I(Cell, Cell), col, row));
        }
    }
}
