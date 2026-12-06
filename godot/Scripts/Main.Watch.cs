using AbyssalLegacy.Application;
using Godot;
using System;

namespace AbyssalLegacy;

public partial class Main
{
    private Vector2? WatchFocus(Vector2I region)
    {
        var state = SurfaceState;
        if (state.GeographyVersion < 6 || region != (state.WatchSector ?? state.DragonLairLocation))
            return null;
        Vector2I nearest = state.Camp;
        foreach (var town in state.Towns)
        {
            var area = SurfaceRegionPlan.Territory(state, town.Id) ?? new Rect2I(town.Position, Vector2I.One);
            var p = region.Clamp(area.Position, area.End - Vector2I.One);
            if ((p-region).LengthSquared() < (nearest-region).LengthSquared()) nearest = p;
        }
        if (state.WatchSector == null && (nearest-region).LengthSquared() > 8) return null;
        Vector2 focus = OverworldRegionVisual.RegionPixelSize *
            (Vector2.One*.5f + ((Vector2)(nearest-region)).Normalized() * .4f);
        return focus;
    }

    private void AddWatchMarker(SurfaceRegionRuntime runtime, Sprite2D bell)
    {
        var marker = SpawnMarker("watch-bell", "surface_bell", Bilingual("Watch bell", "守望警鐘"),
            "", bell.Position + Vector2.Down*13, "");
        marker.DrawRing = false;
        marker.SetMeta("bell",bell);
        marker.SetLocalizedText(zh => (zh ? "守望警鐘" : "Watch bell", ""));
        runtime.OwnedNodes.Add(marker);
    }

    private void RingWatchBell(WorldMarker marker)
    {
        var bell = marker.GetMeta("bell").As<Sprite2D>();
        var mat = (ShaderMaterial)bell.Material;
        if (mat.GetShaderParameter("strike").AsSingle() > .01f) return;
        mat.SetShaderParameter("strike",1f);
        bell.CreateTween().TweenProperty(mat, "shader_parameter/strike", 0f, 1.8);
        _audio.Sound("WatchBell");
        Vector2 target = RegionOrigin(SurfaceState.DragonLairLocation) + new Vector2(224,272);
        int direction = (Mathf.RoundToInt((target-marker.Position).Angle() / (Mathf.Pi/4)) + 8) % 8;
        string[] en = ["east","southeast","south","southwest","west","northwest","north","northeast"];
        string[] zh = ["東","東南","南","西南","西","西北","北","東北"];
        ShowMessage(Bilingual($"The watch bell rings. The dragon's lair lies to the {en[direction]}.",
            $"警鐘響起。龍穴在{zh[direction]}方。"));
    }
}
