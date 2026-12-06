using AbyssalLegacy.Application;
using Godot;
using System;
using System.Runtime.CompilerServices;

namespace AbyssalLegacy;

/// <summary>Shared terrain and exploration mask for the atlas and field minimap.</summary>
internal sealed class SurfaceChart
{
    private static readonly ConditionalWeakTable<OverworldState, SurfaceChart> Cache = new();
    private readonly OverworldState _state;
    private int _knownSectors = -1;
    private ImageTexture? _fog;

    public Texture2D Terrain { get; }
    public Vector2 PixelsPerSector => Terrain.GetSize() / (Vector2)_state.GridSize;

    private SurfaceChart(OverworldState state)
    {
        _state = state;
        Terrain = SurfaceAtlasArt.CreateTerrainTexture(state);
    }

    public static SurfaceChart For(OverworldState state) => Cache.GetValue(state, world => new SurfaceChart(world));

    public ImageTexture GetFog()
    {
        int known = _state.VisitedCount;
        if (_knownSectors == known && _fog is not null) return _fog;

        int width = Terrain.GetWidth();
        int height = Terrain.GetHeight();
        Vector2 resolution = PixelsPerSector;
        var image = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int offset = (y * width + x) * 4;
            var point = new Vector2((x + .5f) / resolution.X, (y + .5f) / resolution.Y);
            var sector = (Vector2I)point.Floor();
            uint grain = Grain(x, y);
            byte grainInk = (byte)(!_state.IsLargeWorld && grain % 61 < 9 ? 5 : 0);
            image[offset] = (byte)(16 + grainInk);
            image[offset + 1] = (byte)(26 + grainInk);
            image[offset + 2] = (byte)(30 + grainInk);
            image[offset + 3] = _state.IsVisited(sector)
                ? (byte)((1f-Reveal(_state,sector,point,x,y,grain))*255f) : (byte)255;
        }
        using var mask = Image.CreateFromData(width, height, false, Image.Format.Rgba8, image);
        if (_fog is null) _fog = ImageTexture.CreateFromImage(mask);
        else _fog.Update(mask);
        _knownSectors = known;
        return _fog;
    }

    // A continental overview has only one texel per sector. Reuse this
    // boundary at detail resolution so explored areas have an inked contour.
    private static float Reveal(OverworldState state, Vector2I sector, Vector2 point, int x, int y, uint grain)
    {
        float distance = 1;
        var local = point - (Vector2)sector;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var step = new Vector2I(dx, dy);
            if (!state.IsInBounds(sector + step) || state.IsVisited(sector + step)) continue;
            var corner = (Vector2)step;
            float edge = local.DistanceTo(local.Clamp(corner, corner + Vector2.One));
            distance = Math.Min(distance, edge);
        }
        // Round the corners of newly mapped territory and roughen the ink
        // line in atlas space, so the discovery mask never traces a grid.
        for (int dy = -1; dy <= 1; dy += 2)
        for (int dx = -1; dx <= 1; dx += 2)
        {
            var horizontal = sector + new Vector2I(dx, 0);
            var vertical = sector + new Vector2I(0, dy);
            if (!state.IsInBounds(horizontal) || !state.IsInBounds(vertical)
                || state.IsVisited(horizontal) || state.IsVisited(vertical)) continue;
            float edgeX = dx < 0 ? local.X : 1f - local.X;
            float edgeY = dy < 0 ? local.Y : 1f - local.Y;
            const float radius = .32f;
            if (edgeX < radius && edgeY < radius)
                distance = Math.Min(distance, radius - new Vector2(radius - edgeX, radius - edgeY).Length());
        }
        float ripple = .036f * Mathf.Sin(x * .18f - y * .24f) + .025f * Mathf.Sin(x * .41f + y * .11f);
        float cutoff = .103f + ripple + (grain & 3) * .015f;
        return Mathf.SmoothStep(0f,1f,(distance-cutoff)*7f);
    }

    internal static void FeatherDetail(Image image, OverworldState state, Vector2 origin, Vector2 extent)
    {
        var ink = new Color("#101a1e");
        int width = image.GetWidth(), height = image.GetHeight();
        for (int y=0; y<height; y++)
        for (int x=0; x<width; x++)
        {
            var point = origin + new Vector2((x+.5f)*extent.X/width, (y+.5f)*extent.Y/height);
            var sector = (Vector2I)point.Floor();
            // Fractional zoom can leave a one-pixel gap under the coarse fog.
            if (!state.IsVisited(sector)) { image.SetPixel(x,y,ink); continue; }
            // World-aligned grain must not swim as the map is panned.
            var texel = (Vector2I)(point*16f).Floor();
            float reveal = Reveal(state,sector,point,texel.X,texel.Y,Grain(texel.X,texel.Y));
            if (reveal < 1f) image.SetPixel(x,y,ink.Lerp(image.GetPixel(x,y),reveal));
        }
    }

    private static uint Grain(int x, int y)
    {
        uint value = unchecked((uint)(x * 73856093 ^ y * 19349663));
        value = unchecked((value ^ (value >> 15)) * 2246822519u);
        return value ^ (value >> 13);
    }
}
