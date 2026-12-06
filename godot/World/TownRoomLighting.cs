using System;
using AbyssalLegacy.Application;
using System.Linq;
using Godot;

namespace AbyssalLegacy;

// One low-resolution light field for the visible room. Clip to the projected
// floor and rear walls so an L-shaped footprint never lights the whole yard.
internal sealed class TownRoomLighting
{
    private const int Texel = 4;
    private readonly PointLight2D _light;

    internal TownRoomLighting(ProceduralTownInteriors.RoomView room)
    {
        const int tile = ProceduralTownExperiment.TilePixels;
        int row = Mathf.RoundToInt(tile * TownProjection.DepthScale);
        var cells = room.FloorCells;
        int x0 = cells.Min(c => c.X) * tile, y0 = cells.Min(c => c.Y) * row - 2 * row;
        int w = ((cells.Max(c => c.X) + 1) * tile - x0) / Texel;
        int h = ((cells.Max(c => c.Y) + 1) * row - y0 + Texel - 1) / Texel;
        var lights = room.Root.GetChildren().OfType<Sprite2D>()
            .Where(s => s.Texture.ResourcePath.EndsWith("/lantern.png", StringComparison.Ordinal)
                || s.Texture.ResourcePath.EndsWith("/hearth.png", StringComparison.Ordinal)
                || s.Texture.ResourcePath.EndsWith("/cook_range.png", StringComparison.Ordinal)
                || s.Texture.ResourcePath.EndsWith("/smith_forge.png", StringComparison.Ordinal))
            .Select(s => s.Position + (s.Offset + Vector2.Down * (s.Texture.GetHeight() * .15f)) * s.Scale)
            .ToArray();
        var pixels = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var at = new Vector2(x0 + (x + .5f) * Texel, y0 + (y + .5f) * Texel);
            var cell = new Vector2I((int)at.X / tile, Mathf.FloorToInt(at.Y / row));
            if (!cells.Contains(cell) && !cells.Contains(cell + Vector2I.Down)
                && !cells.Contains(cell + Vector2I.Down * 2)) continue;
            float nearest = float.PositiveInfinity;
            foreach (var source in lights)
                nearest = Math.Min(nearest, at.DistanceSquaredTo(source));
            float value = .24f + .38f / (1 + nearest / 3600f) + .38f / (1 + nearest / 90f);
            int i = (y * w + x) * 4;
            pixels[i] = pixels[i + 1] = pixels[i + 2] = (byte)(255 * value);
            pixels[i + 3] = 255;
        }
        // Soften the cutaway from the inside. Alpha stays unchanged so this
        // pass can read neighbouring coverage without spreading light outdoors.
        bool Covered(int x, int y) => (uint)x < w && (uint)y < h && pixels[(y * w + x) * 4 + 3] != 0;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (!Covered(x, y)) continue;
            int d = 1;
            while (d <= 3 && Covered(x - d, y) && Covered(x + d, y)
                && Covered(x, y - d) && Covered(x, y + d)) d++;
            if (d > 3) continue;
            int i = (y * w + x) * 4;
            float fade = .46f + .54f * Mathf.SmoothStep(0, 1, (d - .5f) / 3);
            pixels[i] = pixels[i + 1] = pixels[i + 2] = (byte)(pixels[i] * fade);
        }
        using var image = Image.CreateFromData(w, h, false, Image.Format.Rgba8, pixels);
        _light = new PointLight2D
        {
            Name = "RoomLamplight",
            Texture = ImageTexture.CreateFromImage(image), TextureScale = Texel,
            Position = new Vector2(x0, y0) + new Vector2(w, h) * (Texel * .5f),
            Color = new Color("#ffba68"), Energy = 0f,
        };
        room.Root.AddChild(_light);
    }

    internal void Update(float night)
    {
        _light.Visible = night > 0;
        if (night <= 0) return;
        float phase = (Time.GetTicksMsec() % 9000) * (Mathf.Tau / 9000f);
        _light.Energy = night * (1.14f + .017f * Mathf.Sin(phase * 4) + .011f * Mathf.Sin(phase * 9));
    }
}
