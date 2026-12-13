using Godot;
using System;
using System.Collections.Generic;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;

namespace AbyssalLegacy;

/// <summary>Enemy roster, peaceful previews, and campaign-authentic combatants for the workshop.</summary>
public partial class Main
{
    private sealed record WorkshopEnemyEntry(
        string Id, string NameEn, string NameZh, string DetailEn, string DetailZh, string AssetId, int Floor,
        bool Guardian = false, bool Raider = false, string Elite = "", string Variant = "", string Archery = "");

    private static readonly string[] WorkshopCreatures =
        ["giant_rat", "goblin_archer", "goblin_captain", "cave_spider", "skeleton_warrior", "skeleton_archer", "tomb_guardian"];

    /// <summary>Complete door roster: floor creatures, the Floor 5 boss, raid loadouts, and each elite modifier.</summary>
    private IReadOnlyList<WorkshopEnemyEntry> EnemyWorkshopEntries()
    {
        var entries = new List<WorkshopEnemyEntry>();
        foreach (string asset in WorkshopCreatures)
        {
            int floor = asset switch
            {
                "giant_rat" or "goblin_archer" => 1,
                "goblin_captain" => 2,
                "cave_spider" => 3,
                _ => 4,
            };
            entries.Add(new WorkshopEnemyEntry(asset, WorkshopEnemyName(asset), WorkshopEnemyNameZh(asset), $"Floor {floor} campaign combat", $"第 {floor} 層戰鬥", asset, floor));
        }
        entries.Add(new WorkshopEnemyEntry("abyssal_guardian", "Abyssal Guardian", "深淵守衛者", "Floor 5 · two phase boss", "第五層・雙階段首領", "jade_colossus", 5, Guardian: true));

        string[] raidAssets = ["giant_rat", "goblin_archer", "cave_spider", "skeleton_warrior"];
        for (int i = 0; i < raidAssets.Length; i++)
        {
            string asset = raidAssets[i];
            entries.Add(new WorkshopEnemyEntry($"raid_{asset}", $"Raid · {WorkshopEnemyName(asset)}", $"襲營・{WorkshopEnemyNameZh(asset)}", "Camp raid loadout", "襲擊營地配置", asset, i + 1, Raider: true));
        }

        string[] modifiers = ["frenzied", "armored", "vampiric", "arcane"];
        foreach (string modifier in modifiers)
        {
            string asset = modifier switch { "frenzied" => "giant_rat", "armored" => "skeleton_warrior", "vampiric" => "goblin_captain", _ => "goblin_archer" };
            int floor = asset switch { "giant_rat" => 1, "goblin_captain" => 2, _ => 4 };
            string modZh = modifier switch { "frenzied" => "狂暴", "armored" => "重甲", "vampiric" => "吸血", _ => "奧術" };
            entries.Add(new WorkshopEnemyEntry($"elite_{modifier}", $"Elite · {TitleCase(modifier)}", $"精銳・{modZh}", $"{TitleCase(modifier)} elite modifier", $"{modZh}精銳強化", asset, floor, Elite: modifier));
        }
        entries.Add(new("rat_sweep", "Giant Rat · Heavy Bite", "巨鼠・重咬",
            "A stronger bite at close range", "貼身重咬", "giant_rat", 1, Variant: "rat_sweep"));
        entries.Add(new("goblin_rush", "Goblin Captain · Rush", "哥布林隊長・突進",
            "Long charging attack", "長距離突進", "goblin_captain", 2, Variant: "goblin_rush"));
        entries.Add(new("skeleton_charge", "Skeleton Warrior · Charge", "骷髏戰士・衝鋒",
            "Heavy charge", "重型衝鋒", "skeleton_warrior", 4, Variant: "skeleton_charge"));
        entries.Add(new("contact_spider", "Cave Spider · Contact", "洞穴蜘蛛・接觸傷害",
            "Contact pressure", "接觸傷害", "cave_spider", 3, Variant: "contact"));
        entries.Add(new("elite_homing_arrow", "Skeleton Archer · Homing Arrow", "精銳骷髏弓手・追蹤箭",
            "An arrow that curves toward its target", "會轉向追蹤目標的箭", "skeleton_archer", 4,
            Elite: "arcane", Archery: EnemyCombatant.HomingArrow));
        entries.Add(new("elite_explosive_arrow", "Skeleton Archer · Explosive Arrow", "精銳骷髏弓手・爆炸箭",
            "An arrow that ignites a marked impact zone", "落地後引爆標記區域", "skeleton_archer", 4,
            Elite: "armored", Archery: EnemyCombatant.ExplosiveArrow));
        entries.Add(new("elite_arrow_rain", "Skeleton Archer · Arrow Rain", "精銳骷髏弓手・箭雨",
            "Successive volleys fall into one area", "標記區內分波落箭", "skeleton_archer", 4,
            Elite: "arcane", Archery: EnemyCombatant.ArrowRain));
        entries.Add(new("mimic", "Mimic", "擬態寶箱",
            "A chest ambush with a committed lunge and an exposed maw", "偽裝成寶箱，直線撲擊後露出張開的弱點",
            "mimic", 2));
        entries.Add(new("amber_slime", "Amber Slime", "琥珀史萊姆",
            "Its lit core warns of a spreading ring. Roll inward or take cover.", "核心亮起後會放出擴散震波，可往內翻滾或找牆壁掩護。",
            "amber_slime", 3));
        entries.Add(new("stone_gargoyle", "Stone Gargoyle", "石像鬼",
            "Watch the landing mark, move aside, and strike after the dive.", "看清落地標記，避開俯衝，在牠收翼起身時反擊。",
            "stone_gargoyle", 4));
        entries.Add(new("basilisk", "Basilisk", "石化蜥蜴",
            "Move the mouse to look away when its eyes light up, or break line of sight.",
            "牠雙眼亮起時，移動滑鼠讓角色轉開視線，或躲到牆後。", "basilisk", 2));
        entries.Add(new("cave_troll", "Cave Troll", "洞穴巨魔",
            "Sidestep the club. When it kneels to heal, use F or land two hits to interrupt.",
            "側移避開木棒。牠跪下療傷時，按 F 或連續擊中兩次即可打斷。", "cave_troll", 1));
        entries.Add(new("will_o_wisp", "Will-o'-the-wisp", "引魂鬼火",
            "Break the tether by retreating or getting behind a wall before it flashes.",
            "被繫魂線連上時，繞到牆後或拉開距離，就能扯斷連線。", "will_o_wisp", 3));
        entries.Add(new("harpy", "Harpy", "鷹身女妖",
            "Her feather comes back along the violet curve. Step clear of both trails or use a wall.",
            "羽刃會沿紫色弧線飛回來。避開來回兩條路徑，或躲到牆後。", "harpy", 4));
        entries.Add(new("cave_bat", "Cave Bat", "洞穴蝙蝠",
            "When it folds its wings, step sideways and strike as it pulls up.",
            "牠收翼後會迅速俯衝。向側面閃開，趁牠拉升時反擊。", "cave_bat", 2));
        entries.Add(new("elder_bat", "Elder Bat", "精英巨蝠",
            "Its broad dive stays on the warned line. Dodge across it and punish the long recovery.",
            "巨蝠會沿著預警路線俯衝。往側面翻滾，趁牠收翼喘息時反擊。", "elder_bat", 4));
        entries.Add(new("giant_burrower", "Giant Burrower", "穴居巨蟲",
            "The cracks erupt in order. Step to the side, then strike as the worm resurfaces.",
            "地面裂痕會依序炸開。向側面閃避，等巨蟲破土後再反擊。", "giant_burrower", 2));
        return entries;
    }

    /// <summary>A non-combatant preview using the same action-sheet animator as campaign enemies.</summary>
    private Node2D BuildWorkshopEnemyPreview(string assetId, Vector2 position)
    {
        bool guardian = assetId == "jade_colossus";
        var preview = new Node2D { Name = $"WorkshopPreview-{assetId}", Position = position };
        AddCreatureVisual(preview, assetId, guardian ? 1.20f : 1.5f);
        return preview;
    }

    /// <summary>Builds an actual campaign enemy/boss scene with its campaign animation and tuning.</summary>
    private EnemyCombatant SpawnWorkshopEnemyActor(WorkshopEnemyEntry entry, Vector2 position)
    {
        string scenePath = entry.Guardian ? "res://Scenes/CombatGuardian.tscn" : "res://Scenes/CombatEnemy.tscn";
        var actor = GD.Load<PackedScene>(scenePath)?.Instantiate<CharacterBody2D>()
            ?? throw new InvalidOperationException($"Workshop enemy scene not found: {scenePath}");
        actor.Name = $"WorkshopEnemy-{entry.Id}";
        actor.Position = position;
        bool isCryptGuardian = entry.AssetId == "tomb_guardian";
        AddCreatureVisual(actor, entry.AssetId);
        if (actor is EnemyCombatant enemy)
        {
            int floor = entry.Floor;
            enemy.MoveSpeed = 58 + floor * 4;
            enemy.AttackDamage = 8 + floor * 2.5f;
            enemy.NoticeRange = EnemyNoticeRange(floor);
            enemy.TelegraphDuration = Math.Max(.32f, .54f - floor * .035f);
            enemy.Cooldown = Math.Max(.18f, .30f - floor * .018f);
            if (entry.Raider)
            {
                enemy.AttackRange = 26; enemy.AttackRadius = 28; enemy.AttackDamage = 12;
            }
            var health = actor.GetNodeOrNull<HealthComponent>("Health");
            if (health is not null)
            {
                health.MaxHealth = entry.AssetId == "mimic" ? BaseMimicHealth(floor)
                    : entry.Guardian ? 330 : entry.Raider ? 28 : DungeonEnemyBaseHealth(floor);
                health.CurrentHealth = health.MaxHealth;
            }
        }
        _worldRoot!.AddChild(actor);
        var combatant = (EnemyCombatant)actor;
        if (entry.Raider)
        {
            combatant.AttackRange = 26;
            combatant.AttackRadius = 28;
        }
        ConfigureEnemyVariant(combatant, actor.GetNode<HealthComponent>("Health"),
            isCryptGuardian ? "crypt_sweep" : entry.Variant);
        if (entry.Elite.Length != 0)
            ApplyEliteModifier(combatant, combatant.Name.ToString(), entry.Floor, entry.Elite,
                archeryPattern: entry.Archery.Length == 0 ? null : entry.Archery);
        RegisterMonster(combatant, combatant.Name.ToString(), entry.AssetId, entry.Floor, WorldSeed);
        if (entry.AssetId != "giant_rat" && entry.Variant == "contact")
            combatant.ConfigureContactDamage(combatant.AttackDamage * .52f, .9f);
        return combatant;
    }

    private static void ConfigureEnemyVariant(EnemyCombatant foe, HealthComponent? health, string variant)
    {
        switch (variant)
        {
            case "crypt_sweep":
                foe.AttackPattern = "sweeping_strike";
                foe.AttackRange = 46;
                foe.AttackRadius = 47;
                foe.MoveSpeed = 36;
                foe.AttackDamage *= 1.2f;
                foe.TelegraphDuration = Math.Max(.82f, foe.TelegraphDuration + .28f);
                foe.RecoveryDuration += .2f;
                foe.CanBeKnockedBack = false;
                if (health is not null) health.CurrentHealth = health.MaxHealth = 62;
                break;
            case "rat_sweep":
                foe.AttackDamage *= 1.12f;
                foe.RecoveryDuration += .08f;
                if (health is not null) health.CurrentHealth = health.MaxHealth = Mathf.RoundToInt(health.MaxHealth * 1.12f);
                break;
            case "goblin_rush" or "skeleton_charge":
                bool goblin = variant == "goblin_rush";
                foe.ConfigureAttackArchetype(EnemyCombatant.AttackArchetype.Charger);
                foe.AttackRange = goblin ? 78 : 70;
                foe.AttackRadius = goblin ? 22 : 24;
                foe.ChargeSpeed = goblin ? 178 : 168;
                foe.TelegraphDuration += .14f;
                foe.RecoveryDuration += .12f;
                foe.AttackDamage *= goblin ? 1.12f : 1.08f;
                foe.CanBeKnockedBack = goblin;
                if (health is not null)
                    health.CurrentHealth = health.MaxHealth = Mathf.RoundToInt(health.MaxHealth * (goblin ? 1.2f : 1.16f));
                break;
        }
    }

    private static string WorkshopEnemyName(string asset) => asset switch
    {
        "giant_rat" => "Giant Rat", "goblin_archer" => "Goblin Archer", "goblin_captain" => "Goblin Captain",
        "cave_spider" => "Cave Spider", "skeleton_warrior" => "Skeleton Warrior",
        "skeleton_archer" => "Skeleton Archer", "tomb_guardian" => "Tomb Guardian", _ => asset,
    };

    private static string WorkshopEnemyNameZh(string asset) => asset switch
    {
        "giant_rat" => "巨鼠", "goblin_archer" => "哥布林弓手", "goblin_captain" => "哥布林隊長",
        "cave_spider" => "洞穴蜘蛛", "skeleton_warrior" => "骷髏戰士",
        "skeleton_archer" => "骷髏弓手", "tomb_guardian" => "墓穴守衛", _ => asset,
    };

    private static string TitleCase(string value) => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value);
}
