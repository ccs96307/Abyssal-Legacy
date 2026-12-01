using System;

namespace AbyssalLegacy;

/// <summary>
/// Deterministic, seed-addressable elevation and climate fields for the expedition atlas.
/// Values are row-major; elevation is normalized to [0,1] and SeaLevel separates ocean from land.
/// </summary>
internal sealed class CoupledClimate
{
    public const float SeaLevel = .5f;
    public float[] Elevation { get; }
    public float[] Temperature { get; }
    public float[] Rainfall { get; }
    public float[] Drainage { get; }
    public float[] Windward { get; }
    public int Width { get; }
    public int Height { get; }
    private readonly int _seed;

    public CoupledClimate(int seed, int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        _seed = seed;
        Width = width;
        Height = height;
        int count = checked(width * height);
        Elevation = new float[count];
        Temperature = new float[count];
        Rainfall = new float[count];
        Drainage = new float[count];
        Windward = new float[count];

        // A warped multi-octave field makes connected continents, shelves, islands and inland
        // basins without prescribing their locations or outlines for any particular seed.
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float nx = width == 1 ? 0f : x / (float)(width - 1);
            float ny = height == 1 ? 0f : y / (float)(height - 1);
            float wx = (Noise(nx * 2.35f, ny * 2.35f, seed, 11) - .5f) * .115f;
            float wy = (Noise(nx * 2.35f, ny * 2.35f, seed, 12) - .5f) * .115f;
            float px = nx + wx, py = ny + wy;
            float macro = Noise(px * 3.25f, py * 3.25f, seed, 21);
            float meso = Noise(px * 8.5f, py * 8.5f, seed, 22);
            float fine = Noise(px * 23f, py * 23f, seed, 23);
            float ridges = 1f - MathF.Abs(Noise(px * 13f, py * 13f, seed, 24) * 2f - 1f);
            float continental = (macro - .5f) * .82f + (meso - .5f) * .36f + (fine - .5f) * .13f;
            // Gentle edge tendency avoids a tiled border while allowing seed-specific polar coasts.
            float edge = MathF.Min(MathF.Min(nx, 1f - nx), MathF.Min(ny, 1f - ny));
            float edgeBias = .055f * Smooth(.00f, .12f, edge);
            float landScore = continental + edgeBias;
            float elevation = .5f + landScore * .71f;
            elevation += MathF.Max(0f, landScore) * (ridges * .17f + (meso - .5f) * .09f);
            Elevation[y * width + x] = Clamp(elevation, .015f, .99f);
        }

        RecomputeClimate();
    }

    /// <summary>Rebuilds temperature, precipitation and runoff after callers alter elevation.</summary>
    public void RecomputeClimate()
    {
        // Temperature follows latitude, with a small seed-varying axial tilt and elevation lapse.
        float tilt = (Unit(_seed, 31) - .5f) * .12f;
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            int i = y * Width + x;
            float latitude = Height == 1 ? 0f : MathF.Abs((y / (float)(Height - 1) - .5f) * 2f);
            float tiltedLatitude = Clamp(latitude + tilt * (x / (float)Math.Max(1, Width - 1) - .5f), 0f, 1f);
            float altitude = MathF.Max(0f, Elevation[i] - SeaLevel);
            Temperature[i] = Clamp(.96f - tiltedLatitude * .67f - altitude * .77f, 0f, 1f);
        }

        // Moisture is advected across each row. Rising terrain condenses moisture; descent retains
        // less precipitation, yielding a coherent lee-side rain shadow. Wind direction varies by seed.
        bool eastward = (Hash(_seed, 41) & 1u) != 0;
        for (int y = 0; y < Height; y++)
        {
            float moisture = .66f + Noise(2f, y * .025f, _seed, 42) * .27f;
            for (int step = 0; step < Width; step++)
            {
                int x = eastward ? step : Width - 1 - step;
                int i = y * Width + x;
                int upwindX = x + (eastward ? -1 : 1);
                float rise = 0f;
                if ((uint)upwindX < (uint)Width)
                {
                    float previous = Elevation[y * Width + upwindX];
                    rise = Elevation[i] - previous;
                }
                float orographic = Clamp(rise * 8.5f, -.20f, .34f);
                float coastSource = Elevation[i] < SeaLevel ? .17f : 0f;
                float humidity = Clamp(moisture + coastSource + MathF.Max(0f, orographic) * .62f, 0f, 1f);
                float weather = .39f + Noise(x * .035f, y * .035f, _seed, 49) * .11f;
                float recycled = .035f + Noise(x * .03f, y * .03f, _seed, 48) * .045f;
                float rain = recycled + humidity * (weather + MathF.Max(0f, rise) * 2.6f);
                Rainfall[i] = Clamp(rain, 0f, 1f);
                Windward[i] = Clamp(.5f + orographic * 1.9f, 0f, 1f);
                moisture = Clamp(moisture + coastSource - MathF.Max(0f, orographic) * .53f
                    + MathF.Min(0f, orographic) * .17f - .009f, .04f, .94f);
            }
        }

        // A local downslope/runoff proxy combines rainfall, relief and porous ground. Flat wet
        // terrain stores water; steep, less porous terrain drains rapidly.
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            int i = y * Width + x;
            float slope = 0f;
            for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                if (ox == 0 && oy == 0) continue;
                int xx = x + ox, yy = y + oy;
                if ((uint)xx >= (uint)Width || (uint)yy >= (uint)Height) continue;
                slope = MathF.Max(slope, MathF.Abs(Elevation[i] - Elevation[yy * Width + xx]));
            }
            float porosity = Noise(x * .12f, y * .12f, _seed, 51);
            float infiltration = Rainfall[i] * (.20f + porosity * .38f);
            Drainage[i] = Clamp(.12f + slope * 8.4f + Rainfall[i] * .24f - infiltration, 0f, 1f);
        }
    }

    private static float Noise(float x, float y, int seed, int salt)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = Smooth(0f, 1f, fx); fy = Smooth(0f, 1f, fy);
        float a = Unit(seed ^ salt, ix, iy);
        float b = Unit(seed ^ salt, ix + 1, iy);
        float c = Unit(seed ^ salt, ix, iy + 1);
        float d = Unit(seed ^ salt, ix + 1, iy + 1);
        return Lerp(Lerp(a, b, fx), Lerp(c, d, fx), fy);
    }

    private static uint Hash(int seed, int x, int y = 0)
    {
        uint h = unchecked((uint)seed) ^ unchecked((uint)x * 0x9E3779B9u) ^ unchecked((uint)y * 0x85EBCA6Bu);
        h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
        return h;
    }
    private static float Unit(int seed, int x, int y = 0) => (Hash(seed, x, y) >> 8) * (1f / 16777216f);
    private static float Smooth(float a, float b, float v) { float t = Clamp((v - a) / (b - a), 0f, 1f); return t * t * (3f - 2f * t); }
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static float Clamp(float v, float min, float max) => MathF.Min(max, MathF.Max(min, v));
}
