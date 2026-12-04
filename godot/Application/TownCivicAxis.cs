using System;
using System.Linq;
using Godot;
using P = AbyssalLegacy.Application.ProceduralTownParcels;

namespace AbyssalLegacy.Application;

/// <summary>Pair a southern threshold with a visible part of the square, in plan pixels.</summary>
internal sealed record TownCivicAxis(Vector2 Door, Vector2 Court, string Hall)
{
    internal static TownCivicAxis? Select(P.Plan plan)
    {
        var plaza = plan.Parcels.SingleOrDefault(p => p.PublicUse == "central_plaza");
        if (plaza is null || plaza.Cells.Count == 0) return null;
        var center = plaza.Cells.Aggregate(Vector2.Zero, (sum, c) => sum + c) / plaza.Cells.Count;
        var walls = plan.Buildings.SelectMany(b => b.FootprintCells).ToHashSet();
        float best = float.PositiveInfinity;
        TownCivicAxis? axis = null;
        foreach (var b in plan.Buildings)
        {
            // Both buttresses need a full bay beside the entrance.
            if (!b.FootprintCells.Contains(b.Entrance.DoorCell + Vector2I.Left)
                || !b.FootprintCells.Contains(b.Entrance.DoorCell + Vector2I.Right)) continue;
            Vector2 door = b.Entrance.DoorCell + new Vector2(.5f, 1);
            // Protect the skyline behind the taller clock bay, as well as
            // the third-storey eaves. This is independent of street access.
            if (plan.Buildings.Where(other => other != b).SelectMany(other => other.FootprintCells)
                .Any(p => p.Y < door.Y && Math.Abs(p.X - b.Entrance.DoorCell.X) <= 1 && door.Y - (p.Y + 1) < 15)) continue;
            foreach (var c in plaza.Cells)
            {
                Vector2 end = c + Vector2.One * .5f;
                var delta = end - door;
                if (delta.Y < 2 || delta.Y > 16 || Math.Abs(delta.X) > Math.Min(delta.Y, 6)) continue;
                float score = Math.Abs(delta.X) * 1.8f + delta.Y * .55f + center.DistanceTo(c)
                    - Math.Min(50, b.FootprintCells.Count) * .04f;
                if (score >= best) continue;
                bool fits = true;
                for (float y = 0; y <= delta.Y && fits; y += .25f)
                {
                    Vector2 at = door + delta * (y / delta.Y);
                    for (int x = -1; x <= 1; x++)
                    {
                        var p = (Vector2I)(at + Vector2.Right * x).Floor();
                        if (walls.Contains(p) || plan.BlockedTerrainCells.Contains(p)) fits = false;
                    }
                }
                if (!fits) continue;
                best = score;
                axis = new(door * 32, end * 32, b.Id);
            }
        }
        return axis;
    }

    internal P.Plan Assign(P.Plan plan)
    {
        var hall = plan.Buildings.Single(b => b.Id == Hall);
        return plan with
        {
            Buildings = plan.Buildings.Select(b => b == hall ? b with
            {
                IsPlazaFront = true,
                Use = P.BuildingUse.Hall,
                District = P.District.Civic,
                SuggestedNpcProfessions = new[] { P.Profession.Steward, P.Profession.Guard },
                Rooms = b.Rooms.Select((r, i) => r with { Function = i == 0 ? "council" : "service" }).ToArray()
            } : b).ToArray(),
            Parcels = plan.Parcels.Select(p => p.Id == hall.ParcelId ? p with { District = P.District.Civic } : p).ToArray()
        };
    }
}
