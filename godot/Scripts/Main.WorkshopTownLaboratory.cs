using AbyssalLegacy.Application;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private ProceduralTownLaboratory? _townLaboratory;

    private void OpenWorkshopTownLaboratory()
    {
        if (!InWorkshop || _townLaboratory is not null) return;
        if (_settingsOverlay.Visible) CloseSettings();
        bool wasPaused = GetTree().Paused;
        GetTree().Paused = true;
        _score.Select(MusicCue.Workshop);
        var laboratory = new ProceduralTownLaboratory
        {
            Name = "ProceduralTownLaboratory",
            TraditionalChinese = _traditionalChinese,
            ZIndex = 15,
        };
        _townLaboratory = laboratory;
        laboratory.ExitRequested += () =>
        {
            laboratory.QueueFree();
            _townLaboratory = null;
            _score.Select(_workshopFight is null ? MusicCue.Workshop : MusicCue.Guardian);
            GetTree().Paused = wasPaused;
            _combat?.SuppressAttackUntilRelease();
        };
        _root.AddChild(laboratory);
    }

    private void BuildWorkshopTownLaboratoryStation()
    {
        var station = WorkshopProp.Create("waystone", new Vector2(1555, 871));
        station.Name = "TownLaboratoryStation";
        _worldRoot!.AddChild(station);
        RegisterWorkshopPoint(station, () => Bilingual("Procedural Town Laboratory", "程序化城鎮實驗室"),
            OpenWorkshopTownLaboratory, 88f);
    }
}
