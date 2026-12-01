using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private CreativeTownMode? _creativeTown;
    private bool _creativePreviousPause;

    private void OpenCreativeTown()
    {
        if (_creativeTown is not null || _started || InWorkshop) return;
        _creativePreviousPause = GetTree().Paused;
        GetTree().Paused = false;
        _ui.Hide();
        ProcessMode = ProcessModeEnum.Disabled;
        _creativeTown = new CreativeTownMode { Name = "CreativeTown", ProcessMode = ProcessModeEnum.Always };
        AddChild(_creativeTown);
        _creativeTown.Initialize(_traditionalChinese, CloseCreativeTown, null);
    }

    private void CloseCreativeTown()
    {
        if (_creativeTown is null) return;
        _creativeTown.Free();
        _creativeTown = null;
        _ui.Show();
        ProcessMode = ProcessModeEnum.Always;
        GetTree().Paused = _creativePreviousPause;
    }
}
