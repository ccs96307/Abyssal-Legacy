using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private void DressDungeonEvent(WorldMarker marker)
    {
        if (_worldRoot is null || _dungeon is not { } map) return;
        string suffix = marker.MarkerId[(marker.MarkerId.LastIndexOf('-') + 1)..];
        string kind = suffix switch
        {
            "spring" => "water",
            "ambush" => "lever",
            "cache" => "crate",
            "spores" => "spores",
            _ => "",
        };
        if (kind.Length == 0) return;
        var (width, clearance) = kind switch
        {
            "water" => (0f, 39f), "spores" => (116f, 38f), "crate" => (58f, 26f), _ => (53f, 24f),
        };
        foreach (var shift in new[] { new Vector2(47, -24), new Vector2(-47, -24), new Vector2(0, -54) })
        {
            var foot = marker.GlobalPosition + shift;
            var cell = DungeonWorld.WorldToCell(foot);
            if (!map.IsBuildableRoomFloor(cell) || map.IsDoor(cell)
                || !map.IsBuildableRoomFloor(DungeonWorld.WorldToCell(foot + new Vector2(-clearance, -8)))
                || !map.IsBuildableRoomFloor(DungeonWorld.WorldToCell(foot + new Vector2(clearance, -8)))) continue;
            // Make the prop and its interaction marker share one y-sort/physics foot.
            // Y-sorting only sees WorldMarker at the world root, not its nested children.
            marker.GlobalPosition = foot;
            var prop = WorkshopProp.Create(kind, Vector2.Zero);
            prop.Solid = true;
            prop.DungeonFloor = _floor;
            prop.PresentationWidth = width;
            marker.AttachProp(prop);
            return;
        }
    }
}
