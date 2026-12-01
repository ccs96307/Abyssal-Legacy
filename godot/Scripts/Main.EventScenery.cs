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
            "spores" => "fungus",
            _ => "",
        };
        if (kind.Length == 0) return;
        foreach (var shift in new[] { new Vector2(47, -24), new Vector2(-47, -24), new Vector2(0, -54) })
        {
            var foot = marker.GlobalPosition + shift;
            var cell = DungeonWorld.WorldToCell(foot);
            if (!map.IsBuildableRoomFloor(cell)) continue;
            // Make the prop and its interaction marker share one y-sort/physics foot.
            // Y-sorting only sees WorldMarker at the world root, not its nested children.
            marker.GlobalPosition = foot;
            var prop = WorkshopProp.Create(kind, Vector2.Zero);
            prop.Solid = true;
            marker.AttachProp(prop);
            return;
        }
    }
}
