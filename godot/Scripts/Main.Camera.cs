using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    // Preserve saved region coordinates. A 32-unit cell projects to 60 actor
    // units, matching the town workshop's ~0.82 LPC scale in town coordinates.
    internal const float SurfaceSceneScale = 60f / 32f;
    internal const float SurfaceActorUnit = 1f / SurfaceSceneScale;
    private float ActorUnit => _combat?.WorldUnit ?? 1f;

    private const float MinimumCameraZoomScale = .5f;
    private const float MaximumCameraZoomScale = 2f;
    private float _cameraZoomScale = 1f;
    private Camera2D? _campaignCamera;
    private Rect2 _campaignCameraBounds;
    private float _campaignCameraBaseZoom = 1f;

    private void ApplyCampaignCameraZoom(Camera2D camera, float baseZoom, Rect2 worldBounds)
    {
        _campaignCamera = camera;
        _campaignCameraBounds = worldBounds;
        float sceneScale = 1f / ActorUnit;
        camera.SetMeta("scene_scale", sceneScale);
        baseZoom *= sceneScale;
        _campaignCameraBaseZoom = baseZoom;
        camera.Zoom = Vector2.One * (baseZoom * _cameraZoomScale);
        ApplyCampaignCameraBounds(camera, worldBounds);
    }

    private void ApplyCampaignCameraBounds(Camera2D camera, Rect2 worldBounds)
    {
        if (camera.Zoom.X <= 0 || camera.Zoom.Y <= 0 || worldBounds.Size.X <= 0 || worldBounds.Size.Y <= 0) return;
        camera.SetMeta("campaign_world_bounds", worldBounds);
        // Dungeon walls already bound movement. Keep the camera centered even
        // when part of the view extends into the darkness beyond the map.
        camera.LimitEnabled = _floor == 0;
        if (camera.LimitEnabled)
        {
            // Surface streaming uses the world edges. The standalone camp
            // preview keeps its tighter framing around the authored atlas.
            Vector2 halfView = OnSurface ? Vector2.Zero : GetViewportRect().Size / camera.Zoom * .5f;
            int left = Mathf.CeilToInt(worldBounds.Position.X + halfView.X);
            int right = Mathf.FloorToInt(worldBounds.End.X - halfView.X);
            int top = Mathf.CeilToInt(worldBounds.Position.Y + halfView.Y);
            int bottom = Mathf.FloorToInt(worldBounds.End.Y - halfView.Y);
            if (left > right) left = right = Mathf.RoundToInt(worldBounds.GetCenter().X);
            if (top > bottom) top = bottom = Mathf.RoundToInt(worldBounds.GetCenter().Y);
            camera.LimitLeft = left;
            camera.LimitRight = right;
            camera.LimitTop = top;
            camera.LimitBottom = bottom;
        }
        camera.ResetSmoothing();
        camera.ForceUpdateScroll();
    }

    private void SetCameraZoomScale(float scale)
    {
        _cameraZoomScale = Mathf.Clamp(scale, MinimumCameraZoomScale, MaximumCameraZoomScale);
        _preferences.SetValue("video", "camera_zoom", _cameraZoomScale);
        SaveSettings();
        if (InWorkshop || _campaignCamera is null || !GodotObject.IsInstanceValid(_campaignCamera)) return;
        _campaignCamera.Zoom = Vector2.One * (_campaignCameraBaseZoom * _cameraZoomScale);
        ApplyCampaignCameraBounds(_campaignCamera, _campaignCameraBounds);
        // The settings panel pauses normal streaming. Fill the camera's new
        // view immediately so zooming out can reveal a neighboring town.
        if (OnSurface && _pendingRegions.Count > 0)
        {
            int residentCount = _surfaceChunks.Count;
            PopulateSurfaceRing(0);
            if (_surfaceChunks.Count != residentCount) RefreshSurfaceEnemies();
        }
    }

}
