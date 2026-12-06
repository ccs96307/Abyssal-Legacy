using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy.Tests;

public partial class TownRoofBreachProbe : RefCounted
{
    // Force equal damage so variation cannot come only from severity. Hash
    // cropped binary masks, ignoring position, roof color and exposed wood.
    public string Check()
    {
        var outlines = new HashSet<string>();
        foreach (ShopTrade trade in Enum.GetValues<ShopTrade>())
        {
            using var cap = TownRoofLantern.Draw(trade, 0);
            using var frosted = TownRoofLantern.Draw(trade, 1);
            for (int x=2; x<49; x++)
            {
                bool solid = false;
                for (int y=15; y<cap.GetHeight()-36; y++)
                {
                    bool painted = cap.GetPixel(x,y).A > .99f;
                    if (solid && !painted) return $"Open cap facet {trade} at {x},{y}";
                    solid |= painted;
                }
            }
            var dry = cap.GetData();
            var wet = frosted.GetData();
            byte[] Mask(byte[] pixels) => pixels.Where((_, i) => i % 4 == 3).ToArray();
            if (dry.SequenceEqual(wet) || !Mask(dry).SequenceEqual(Mask(wet))
                || !outlines.Add(Convert.ToHexString(SHA256.HashData(Mask(dry)))))
                return $"Indistinct or unstable shop silhouette for {trade}";
        }

        var template = ProceduralTownArchitecture.Plan(ProceduralTownExperiment.Generate(1001)).First().Structure;
        var lofts = new HashSet<string>();
        foreach (var use in new[] { ProceduralTownParcels.BuildingUse.Home, ProceduralTownParcels.BuildingUse.Inn,
            ProceduralTownParcels.BuildingUse.Workshop })
        {
            var windows = new TownWindowLight();
            var house = template with { Style=1, WallMaterial="plaster", Windows=windows,
                Building=template.Building with { Use=use } };
            using var face = Image.CreateEmpty(100,80,false,Image.Format.Rgba8);
            face.Fill(Colors.White);
            bool Draw() => TownLoftFront.Draw(face,house,50,65,46,dx=>24-Math.Abs(dx)/2,1);
            face.SetPixel(49,55,Colors.Transparent);
            if (Draw()) return "Loft crossed a gap between wings";
            face.SetPixel(49,55,Colors.White);
            if (!Draw() || !lofts.Add(Convert.ToHexString(SHA256.HashData(face.GetData()))))
                return "Lost loft variant";
            if ((windows.Finish(face) != null) != (use != ProceduralTownParcels.BuildingUse.Workshop))
                return "Glazed loft or closed loading shutter lit incorrectly";
        }

        // A snow lip can change material outside the breach, never the
        // shape of the opening or alpha of the standing roof.
        var size = new Vector2I(116, 98);
        var plain = new TownRoofBreach(size);
        var winter = new TownRoofBreach(size);
        var frost = new Color("c3daeb");
        uint tile = new Color("ad5741").ToRgba32();
        using var patch = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8);
        patch.Fill(frost);
        for (int y = 0; y < size.Y; y++)
        for (int x = 0; x < size.X; x++)
        {
            plain.Record(x, y, 1, x, y, frost);
            winter.Record(x, y, 1, x, y, frost, tile);
        }
        var impact = new TownLoss(36, 19371, BuildingCondition.Damaged);
        var source = patch.GetData();
        var a = (byte[])source.Clone();
        var b = (byte[])source.Clone();
        var holes = plain.Paint(source, a, "terracotta", impact);
        if (!holes.SequenceEqual(winter.Paint(source, b, "terracotta", impact)) || a.SequenceEqual(b))
            return "Snow rim missing or breach moved";
        for (int i=0; i<b.Length; i++)
            if ((i % 4 == 3 || holes[i/4] != 0) && a[i] != b[i])
                return "Snow rim changed opacity or breach interior";

        int count = 0;
        var shapes = new HashSet<string>();
        var materials = new TownBuildingMaterials();
        foreach (int seed in new[] { 1001, 1007, 1010, 1018 })
        {
            var town = ProceduralTownExperiment.Generate(seed);
            var state = new TownAftermath(town, 55, 0, AttackSide.West);
            foreach (var house in ProceduralTownArchitecture.Plan(town))
            {
                string id = house.Elevation.BuildingId;
                var damage = new TownLoss(56, state.Buildings[id].Salt, BuildingCondition.Damaged);
                var surface = new TownRoofBreach(house.Elevation.Destination.Size);
                using var image = ProceduralTownArchitecture.Assemble(house, materials, roof: surface);
                byte[] src = image.GetData();
                byte[] Draw(TownLoss loss) => surface.Paint(src, (byte[])src.Clone(), house.Structure.RoofMaterial, loss);
                var mask = Draw(damage);
                var smaller = Draw(damage with { Damage = 31, Condition = BuildingCondition.Rebuilding });
                if (!mask.SequenceEqual(Draw(damage with { Condition = BuildingCondition.Rebuilding })))
                    return $"Repair site changed for {seed}/{id}";
                var coords = new List<Vector2I>();
                int width = image.GetWidth();
                for (int i = 0; i < mask.Length; i++)
                {
                    if (smaller[i] != 0 && mask[i] == 0) return $"Repair expanded the breach for {seed}/{id}";
                    if (mask[i] == 0) continue;
                    if (src[i * 4 + 3] != 255) return $"Breach outside elevation for {seed}/{id}";
                    coords.Add(new(i % width, i / width));
                }
                if (coords.Count < 50) return $"Missing breach for {seed}/{id}";
                int x = coords.Min(c => c.X), y = coords.Min(c => c.Y);
                int stride = coords.Max(c => c.X) - x + 1;
                var cropped = new byte[stride * (coords.Max(c => c.Y) - y + 1)];
                foreach (var p in coords) cropped[(p.Y - y) * stride + p.X - x] = 1;
                shapes.Add(stride + "/" + Convert.ToHexString(SHA256.HashData(cropped)));
                count++;
            }
        }
        GD.Print($"ROOF_MASKS lots={count} different={shapes.Count}");
        return shapes.Count == count ? "" : "Duplicate cropped breach masks";
    }
}
