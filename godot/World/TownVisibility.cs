using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace AbyssalLegacy;

// Count actual opaque pixels in painter's order. Transparent roof padding
// and unbuilt corners of L/U houses must not count as obstructions.
internal sealed class TownVisibility(Vector2I size, Vector2I origin)
{
    private readonly int[] owner = new int[size.X * size.Y];
    internal sealed record Sample(string Id, int Pixels, int Hidden, int Door, int HiddenDoor);
    private readonly List<TownElevation> drawn = [];
    private readonly List<int[]> totals = [];

    internal void Add(TownElevation e, Image art)
    {
        drawn.Add(e);
        int[] count = new int[4];
        totals.Add(count);
        Vector2I delta = e.Destination.Position - origin;
        byte[] rgba = art.GetData();
        int width = art.GetWidth(), height = art.GetHeight();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (rgba[(y * width + x) * 4 + 3] < 128) continue;
                int i = (delta.Y + y) * size.X + delta.X + x;
                int other = owner[i] - 1;
                Vector2I point = e.Destination.Position + new Vector2I(x, y);
                if (other >= 0)
                {
                    totals[other][1]++;
                    if (InBay(point, drawn[other])) totals[other][3]++;
                }
                count[0]++;
                if (InBay(point, e)) count[2]++;
                owner[i] = drawn.Count;
            }
    }

    internal void AddProp(Rect2I rect, Image art)
    {
        byte[] rgba = art.GetData();
        int w = art.GetWidth(), h = art.GetHeight();
        for (int y = 0; y < rect.Size.Y; y++)
            for (int x = 0; x < rect.Size.X; x++)
            {
                Vector2I point = rect.Position + new Vector2I(x, y);
                int index = (point.Y - origin.Y) * size.X + point.X - origin.X;
                int other = owner[index] - 1;
                if (other < 0 || rgba[(y * h / rect.Size.Y * w + x * w / rect.Size.X) * 4 + 3] < 128) continue;
                totals[other][1]++;
                if (InBay(point, drawn[other])) totals[other][3]++;
                owner[index] = 0;
            }
    }

    private static bool InBay(Vector2I p, TownElevation e) =>
        Math.Abs(p.X - e.Portal.X) < e.DoorWidth / 2 + 7
        && p.Y < e.Portal.Y && p.Y >= e.Portal.Y - e.DoorHeight;

    internal Sample[] Results() => drawn.Select((e, i) =>
        new Sample(e.BuildingId, totals[i][0], totals[i][1], totals[i][2], totals[i][3])).ToArray();
}
