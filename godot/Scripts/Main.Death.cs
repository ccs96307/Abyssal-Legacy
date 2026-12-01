using AbyssalLegacy.Application;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private bool _deathRestoredFromSave;

    private void RenderDeathOverlay()
    {
        if (_activeCharacter is not { } hero) return;
        var grave = _graves.LastOrDefault(x => x.CharacterId == hero.Id);
        bool zh = _traditionalChinese;
        string floor = DeathMessages.Say("death.floor", zh, _floor, T(FloorTheme.For(_floor).Name));
        string cause = DeathMessages.Say("death.cause", zh, DeathMessages.Cause(grave?.DeathCause, zh));
        string aftermath = DeathMessages.Say("death.continuity", zh);
        if (_deathRestoredFromSave) aftermath = DeathMessages.Say("death.resume", zh) + "\n" + aftermath;
        ShowOverlay(DeathMessages.Say("death.title", zh, hero.Name), $"{floor}\n{cause}\n{aftermath}",
            DeathMessages.Say("death.new_life", zh));
    }

    private void SpawnGrave(GraveRecord grave)
    {
        var marker = SpawnMarker(grave.Id, "grave", grave.CharacterName, "", grave.Position, GraveIcon);
        marker.SetLocalizedText(zh => (
            DeathMessages.Say("death.grave", zh, grave.CharacterName),
            DeathMessages.Say("death.grave_detail", zh, grave.Floor, DeathMessages.Cause(grave.DeathCause, zh))));
        marker.SetLanguage(_traditionalChinese);
    }
}
