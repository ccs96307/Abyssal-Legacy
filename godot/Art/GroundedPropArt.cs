using System;
using System.Collections.Generic;
using Godot;

namespace AbyssalLegacy.Art;

/// <summary>Grounds pixel props by their opaque contact edge rather than their padded texture rectangle.</summary>
internal static class GroundedPropArt
{
    // Atlas textures used here are horizontal strips. Keep the first cell's metrics stable across animation
    // frames so a prop does not bob when later frames have a different silhouette.
    private static readonly Dictionary<(ulong TextureId, int Frames), Metrics> MetricsByTexture = new();
    private static ImageTexture? _shadowTexture;

    private readonly record struct Metrics(int FrameHeight, int MinX, int MaxX, int MinY, int ContactEdgeY);

    /// <summary>
    /// Returns the contact edge in centered Sprite2D local pixels. Subtract this from the desired foot
    /// position after scaling to place the visible base exactly on that foot.
    /// </summary>
    internal static Vector2 Offset(Texture2D texture, int horizontalFrames = 1)
    {
        Metrics metrics = GetMetrics(texture, horizontalFrames);
        return new Vector2(0f, metrics.ContactEdgeY - metrics.FrameHeight * .5f);
    }

    /// <summary>Width of the first frame's opaque silhouette in source pixels.</summary>
    internal static float VisibleWidth(Texture2D texture, int horizontalFrames = 1)
    {
        Metrics metrics = GetMetrics(texture, horizontalFrames);
        return Math.Max(1, metrics.MaxX - metrics.MinX + 1);
    }

    internal static Vector2 VisibleSize(Texture2D texture)
    {
        Metrics metrics = GetMetrics(texture, 1);
        return new Vector2(metrics.MaxX - metrics.MinX + 1, metrics.ContactEdgeY - metrics.MinY);
    }

    internal static Sprite2D CreateSprite(Texture2D texture, Vector2 foot, float width, Color tint, int horizontalFrames = 1)
    {
        ArgumentNullException.ThrowIfNull(texture);
        float visibleWidth = VisibleWidth(texture, horizontalFrames);
        float scale = Math.Max(.001f, width / visibleWidth);
        Vector2 offset = Offset(texture, horizontalFrames);
        return new Sprite2D
        {
            Name = "GroundedProp",
            Texture = texture,
            Centered = true,
            Position = foot,
            Offset = -offset,
            Hframes = horizontalFrames,
            Scale = Vector2.One * scale,
            Modulate = tint,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled,
        };
    }

    /// <summary>Creates a compact, soft-edged pixel contact patch centered on the parent's ground foot.</summary>
    internal static Sprite2D CreateShadow(Vector2 size, float opacity = .38f)
    {
        ImageTexture texture = GetShadowTexture();
        Vector2 textureSize = new(texture.GetWidth(), texture.GetHeight());
        return new Sprite2D
        {
            Name = "ContactShadow",
            Texture = texture,
            Centered = true,
            // The node origin is the fixed ground foot; the tiny downward bias keeps the patch tucked under the prop.
            Position = new Vector2(0f, Math.Max(0f, size.Y) * .04f),
            Scale = new Vector2(Math.Max(1f, size.X) / textureSize.X, Math.Max(1f, size.Y) / textureSize.Y),
            Modulate = new Color(.018f, .024f, .035f, Mathf.Clamp(opacity, 0f, 1f)),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled,
            ShowBehindParent = true,
            ZIndex = -1,
            ZAsRelative = true,
        };
    }

    private static Metrics GetMetrics(Texture2D texture, int horizontalFrames)
    {
        ArgumentNullException.ThrowIfNull(texture);
        horizontalFrames = Math.Max(1, horizontalFrames);
        var key = (texture.GetInstanceId(), horizontalFrames);
        if (MetricsByTexture.TryGetValue(key, out Metrics cached)) return cached;

        using Image image = texture.GetImage();
        int frameWidth = Math.Max(1, image.GetWidth() / horizontalFrames);
        int frameHeight = Math.Max(1, image.GetHeight());
        int minX = frameWidth;
        int maxX = -1;
        int minY = frameHeight;
        int maxY = -1;

        // Nearly opaque pixels define the silhouette; this excludes transparent padding and antialias/halo pixels.
        const float OpaqueAlpha = .90f;
        for (int y = 0; y < frameHeight; y++)
        for (int x = 0; x < frameWidth; x++)
        {
            if (image.GetPixel(x, y).A < OpaqueAlpha) continue;
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }

        if (maxX < minX)
        {
            // Fully transparent assets still get a deterministic centered fallback.
            minX = 0;
            maxX = frameWidth - 1;
            minY = 0;
            maxY = frameHeight - 1;
        }

        // Alpha threshold above removes soft halos; the remaining lowest opaque row is the actual contact edge.
        var metrics = new Metrics(frameHeight, minX, maxX, minY, maxY + 1);
        MetricsByTexture[key] = metrics;
        return metrics;
    }

    private static ImageTexture GetShadowTexture()
    {
        if (_shadowTexture is not null) return _shadowTexture;

        const int width = 40;
        const int height = 14;
        Image image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        // A single connected, stepped ellipse fades toward its rim. It has no detached cast-shadow component.
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float nx = (x + .5f - width * .5f) / (width * .5f);
            float ny = (y + .5f - height * .5f) / (height * .5f);
            float d = nx * nx + ny * ny;
            float alpha = d switch
            {
                <= .22f => .72f,
                <= .48f => .53f,
                <= .72f => .32f,
                <= .90f => .15f,
                <= 1f => .06f,
                _ => 0f,
            };
            if (alpha > 0f) image.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
        }

        _shadowTexture = ImageTexture.CreateFromImage(image);
        image.Dispose();
        return _shadowTexture;
    }
}
