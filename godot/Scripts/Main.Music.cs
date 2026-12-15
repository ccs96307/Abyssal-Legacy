using AbyssalLegacy.Application;
using AbyssalLegacy.Combat;
using Godot;

namespace AbyssalLegacy;

public partial class Main
{
    private AdventureMusic _score = null!;
    private AbyssalGuardian? _scoreGuardian;
    private bool _guardianScoreEngaged;

    private void BuildAdventureMusic()
    {
        if (InWorkshop)
        {
            _score = _workshopOwner!._score;
            return;
        }
        _score = new AdventureMusic { Name = "AdventureMusic", ProcessMode = ProcessModeEnum.Always };
        AddChild(_score);
        _score.SetVolume(_preferences.GetValue("audio", "music_volume", .75f).AsSingle());
    }

    private void UpdateAdventureMusic()
    {
        if (InWorkshop || !_started) return;
        if (_floor == 0)
        {
            _score.Select(SurfaceMusic());
            return;
        }
        var guardian = _scoreGuardian;
        if (_floor == 5 && IsInstanceValid(guardian))
        {
            if (guardian!.State is EnemyCombatant.CombatState.Chase or EnemyCombatant.CombatState.Telegraph
                or EnemyCombatant.CombatState.Recovery)
                _guardianScoreEngaged = true;
            if (_guardianScoreEngaged && guardian.State != EnemyCombatant.CombatState.Dead)
            {
                _score.Select(MusicCue.Guardian);
                return;
            }
        }
        _score.Select(_floor switch
        {
            1 => MusicCue.Catacombs,
            2 => MusicCue.Stronghold,
            3 => MusicCue.Caves,
            4 => MusicCue.Necropolis,
            _ => MusicCue.Threshold,
        });
    }

    private MusicCue SurfaceMusic()
    {
        float hour = _overworldSeconds * (24f / SurfaceDayLength);
        if (hour < 6f || hour >= 20f) return MusicCue.Night;
        if (_surfaceCell is not { } cell || cell == SurfaceState.Camp) return MusicCue.Camp;
        if (_surfaceChunk?.Kind is "town" or "settlement" or "village" || LiveTownAt(cell) is not null)
            return MusicCue.Town;
        return _surfaceChunk?.Kind switch
        {
            "coast" or "ocean" => MusicCue.Coast,
            "dragon_lair" => MusicCue.Threshold,
            "ruin" => MusicCue.Catacombs,
            _ => MusicCue.Wilderness,
        };
    }
}
