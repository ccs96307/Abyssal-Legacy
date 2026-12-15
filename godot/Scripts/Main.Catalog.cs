using AbyssalLegacy.Combat;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy;

public partial class Main
{
    private readonly record struct CatalogEntry(string Title, string Id, string Body, string? Icon = null);

    private void BuildDeveloperCatalog()
    {
        var filters = new HBoxContainer();
        _settingsContent.AddChild(filters);
        var category = new OptionButton { Name = "CatalogCategory", FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(163, 32) };
        foreach (string title in new[]
        {
            Bilingual("Weapons", "武器"), Bilingual("Skills & stats", "技能與屬性"), Bilingual("Affixes & curses", "詞綴與詛咒"),
            Bilingual("Items & armor", "物品與護具"), Bilingual("Death & language", "死亡與中英對照"),
        }) category.AddItem(title);
        category.Select(_catalogCategory);
        filters.AddChild(category);
        category.ItemSelected += index => { _catalogCategory = (int)index; RefreshCatalogEntries(); };

        var filter = new LineEdit
        {
            Name = "CatalogSearch", PlaceholderText = Bilingual("Filter by name, text, or ID", "依名稱、說明或 ID 篩選"),
            Text = _catalogQuery, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        filters.AddChild(filter);
        filters.AddChild(SettingsControl("DeveloperWorldMapButton", Bilingual("World map", "完整世界地圖"),
            () => OpenOverworldMap(true)));
        filter.TextChanged += value => { _catalogQuery = value; RefreshCatalogEntries(); };

        var scroller = new ScrollContainer
        {
            Name = "CatalogScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _settingsContent.AddChild(scroller);
        _catalogEntries = new VBoxContainer { Name = "CatalogEntries", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _catalogEntries.AddThemeConstantOverride("separation", 6);
        scroller.AddChild(_catalogEntries);
        RefreshCatalogEntries();
    }

    private void RefreshCatalogEntries()
    {
        RemoveUiChildren(_catalogEntries);
        var entries = CatalogEntries().Where(entry => _catalogQuery.Length == 0
            || entry.Title.Contains(_catalogQuery, StringComparison.OrdinalIgnoreCase)
            || entry.Id.Contains(_catalogQuery, StringComparison.OrdinalIgnoreCase)
            || entry.Body.Contains(_catalogQuery, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (entries.Length == 0)
            _catalogEntries.AddChild(Txt(Bilingual("No matching entries", "查無符合的資料"), 13, new Color("#d5c5a1")));
        foreach (var entry in entries)
        {
            var card = Panel("CatalogRecord", Vector2.Zero, new Vector2(625, 0), new Color("#151714ee"), new Color("#6c5837"));
            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            margin.AddThemeConstantOverride("margin_top", 5);
            margin.AddThemeConstantOverride("margin_bottom", 7);
            card.AddChild(margin);
            var content = new VBoxContainer();
            margin.AddChild(content);
            var heading = new HBoxContainer();
            content.AddChild(heading);
            Texture2D? itemIcon = entry.Icon is { } item ? InventoryArt.PackIcon(item) : null;
            Texture2D? icon = _catalogCategory is 0 or 3
                ? itemIcon
                : IconArt.Lookup(entry.Id) ?? itemIcon;
            if (icon is not null)
                heading.AddChild(new TextureRect
                {
                    Texture = icon, CustomMinimumSize = new Vector2(25, 25), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                });
            var title = Txt(entry.Title, 14, new Color("#f0d29a"));
            title.AutowrapMode = TextServer.AutowrapMode.Off;
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            heading.AddChild(title);
            var id = Txt(entry.Id, 10, new Color("#aeaa92"));
            id.AutowrapMode = TextServer.AutowrapMode.Off;
            heading.AddChild(id);
            var body = Txt("", 12, new Color("#e0dacf"));
            body.Size = new Vector2(600, 0);
            body.CustomMinimumSize = new Vector2(600, 0);
            body.VerticalAlignment = VerticalAlignment.Top;
            body.Text = entry.Body;
            content.AddChild(body);
            _catalogEntries.AddChild(card);
        }
    }

    private IEnumerable<CatalogEntry> CatalogEntries() => _catalogCategory switch
    {
        0 => CatalogWeapons(),
        1 => CatalogSkills(),
        2 => CatalogAffixes(),
        3 => CatalogItems(),
        _ => CatalogDeathMessages(),
    };

    private IEnumerable<CatalogEntry> CatalogWeapons()
    {
        foreach (var (name, id, english, chinese) in new[]
        {
            ("Rustbound Sword", "rustbound_sword", "Starter weapon.", "初始武器。"),
            ("Rat Fang", "rat_fang", "Legacy weapon retained for older saves.", "舊版武器，供既有存檔使用。"),
            ("Echo Fang", "echo_fang", "Floor 1–4 Ember Reliquary. Costs 8 life and closes the Pilgrim’s Spring.", "第 1 至 4 層可向火焰聖匣獻出 8 點生命取得。選擇後旅人之泉會關閉。"),
        })
        {
            yield return new(T(name), id, WeaponCatalogStats(WeaponDamage(name, 1)) + "\n" + Bilingual(english, chinese), name);
        }
        foreach (var definition in WeaponAffixes.BaseDefinitions)
            yield return new(T(definition.Name), definition.Name.ToLowerInvariant().Replace(' ', '_'), WeaponCatalogStats(definition.Damage, definition.Kind, definition.Hands, definition.BackpackWidth, definition.BackpackHeight) + "\n"
                + Bilingual("Random enemy weapon drop. Its ordered affix roll stays with the individual item.",
                    "由敵人隨機掉落。詞綴依抽中的順序記錄在每一把武器上。"), definition.Name);
    }

    private string WeaponCatalogStats(float damage, string kind = "sword", int hands = 1, int width = 1, int height = 2)
    {
        string weapon = kind switch { "dagger" => Bilingual("dagger", "短匕"), "staff" => Bilingual("staff", "法杖"), "greatsword" => Bilingual("greatsword", "巨劍"), _ => Bilingual("sword", "劍") };
        string handed = hands == 2 ? Bilingual("Two-handed", "雙手") : Bilingual("One-handed", "單手");
        return Bilingual(
            $"{handed} {weapon} · {damage:0.#} base damage at level 1 · +2 per level · Pack {width}×{height}.",
            $"{handed}{weapon} · 1 級基礎傷害 {damage:0.#} · 每級 +2 · 背包 {width}×{height} 格。");
    }

    private IEnumerable<CatalogEntry> CatalogSkills()
    {
        yield return new(Bilingual("Sword slash", "單手劍揮砍"), "attack",
            Bilingual($"{Binding("attack")} · Directional melee using the equipped weapon’s attack, critical chance and on-hit effects.",
                 $"{Binding("attack")} · 依方向揮砍，套用裝備武器的攻擊力、暴擊率與命中效果。"), "Rustbound Sword");
        yield return new(Bilingual("Dodge roll", "翻滾"), "dodge",
            Bilingual($"{Binding("dodge")} · {HeroStats.DodgeCost(HeroStats.StartingAttribute):0} base AP at 10 Dexterity. Roll {HeroSwordStroke.RollDistance:0} px in {HeroSwordStroke.RollDuration:0.00} s on clear ground. Evade enemy hits for the first {HeroSwordStroke.RollInvulnerableTime:0.00} s.",
                $"{Binding("dodge")} · 敏捷 10 時基礎消耗 {HeroStats.DodgeCost(HeroStats.StartingAttribute):0} 體力。空地翻滾 {HeroSwordStroke.RollDuration:0.00} 秒、位移 {HeroSwordStroke.RollDistance:0} 像素。前 {HeroSwordStroke.RollInvulnerableTime:0.00} 秒可閃避敵人攻擊。"));
        yield return new(Bilingual("Ember Pulse", "火焰脈衝"), "ember_pulse",
            Bilingual($"{Binding("ember")} · {HeroStats.EmberCost:0} MP · {HeroStats.EmberCooldown:0.00} s cooldown · {HeroStats.EmberRadius:0} px radius. Level 1 base damage {HeroStats.EmberDamage(10, 1):0} at 10 Energy. Walls block the pulse.",
                $"{Binding("ember")} · 消耗 {HeroStats.EmberCost:0} 法力 · 冷卻 {HeroStats.EmberCooldown:0.00} 秒 · 半徑 {HeroStats.EmberRadius:0} 像素。1 級能量 10 時傷害 {HeroStats.EmberDamage(10, 1):0}，會被牆阻擋。"));
        yield return new(Bilingual("Sprint", "跑步"), "sprint",
            Bilingual($"{Binding("toggle_run")} toggles running. Holding {Binding("sprint")} also runs · {PlayerCombatController.SprintMultiplier:0.00}× movement speed.",
                $"{Binding("toggle_run")} 切換跑步，也可按住 {Binding("sprint")} 暫時跑步 · 移動速度 ×{PlayerCombatController.SprintMultiplier:0.00}。"));
        yield return new(Bilingual("Shield guard", "舉盾防禦"), "shield_guard",
            Bilingual($"Hold {Binding("guard")} with a shield equipped. Frontal hits cost AP and deal 22% of their usual damage before armor.",
                $"裝備盾牌後按住 {Binding("guard")}。格擋正面攻擊會消耗體力，護甲減傷前只承受原本 22% 的傷害。"), "Aegis Buckler");
        yield return new(Bilingual("Petrifying gaze", "石化凝視"), "petrified",
            Bilingual("A Basilisk slows movement when it catches you looking back. Turn your aim away, leave the cone, or take cover before the flash.",
                "與石化蜥蜴對視會降低移動速度。閃光出現前可轉開視線、走出凝視範圍，或躲到牆後。"));
        yield return new(Bilingual("Troll mending", "巨魔療傷"), "vitality",
            Bilingual($"A Cave Troll tries to heal once when its life falls to half. Use Ember Pulse ({Binding("ember")}) or land two hits while it kneels to interrupt the heal.",
                 $"洞穴巨魔生命降到一半時會嘗試療傷一次。趁牠跪下時施放火焰脈衝（{Binding("ember")}）或擊中兩次，即可打斷。"));
        yield return new(Bilingual("Soul tether", "繫魂線"), "energy",
            Bilingual($"A Will-o'-the-wisp drains up to {WispManaDrain:0} MP when its tether finishes. Break the line with solid cover or move away before it flashes.",
                $"引魂鬼火的繫魂線完成時，最多汲取 {WispManaDrain:0} 點法力。趁連線閃亮前繞到牆後或拉遠距離即可扯斷。"));
        yield return new(Bilingual("Returning feather", "迴旋羽刃"), "dexterity",
            Bilingual("A Harpy's feather flies along the straight trail and returns along the violet curve. It can hit once during either pass. Solid walls stop the blade.",
                "鷹身女妖的羽刃沿直線去程飛出，再沿紫色弧線回來。來回整趟只會命中一次，遇到實牆就會停下。"));
        yield return new(Bilingual("Earth eruption", "地底破土"), "strength",
            Bilingual("A Giant Burrower marks up to three eruptions in a row. Step sideways as it dives, then strike when it resurfaces. Solid rock stops the tunnel.",
                "穴居巨蟲會標出最多三處連續的破土點。趁牠鑽地時橫向離開，等牠出土再反擊。實牆會截斷鑽地路線。"));
        yield return new(Bilingual("Healing Draught", "治療藥劑"), "potion",
            Bilingual($"1 · Restore up to {HeroStats.DraughtRecovery:0} life by consuming one draught.",
                $"1 · 消耗一瓶藥劑，最多回復 {HeroStats.DraughtRecovery:0} 點生命。"), "Healing Draught");
        yield return new(Bilingual("Strength", "力量"), "strength",
            Bilingual("Adds 0.8 melee attack per point above 10.", "超過 10 點後，每點增加 0.8 近戰攻擊。"));
        yield return new(Bilingual("Dexterity", "敏捷"), "dexterity",
            Bilingual("Each point above 10 raises melee critical chance by 1.8 percentage points and reduces base dodge cost by 0.45 AP, subject to caps.",
                "超過 10 點後，每點增加 1.8 個百分點的近戰暴擊率，並減少 0.45 翻滾基礎體力消耗。兩項皆有數值上限或下限。"));
        yield return new(Bilingual("Vitality", "體質"), "vitality",
            Bilingual($"+{HeroStats.LifePerVitality:0} maximum life and +2 maximum AP for each point spent.",
                $"每投入 1 點增加 {HeroStats.LifePerVitality:0} 最大生命與 2 最大體力。"));
        yield return new(Bilingual("Energy", "能量"), "energy",
            Bilingual("Each point adds 3 maximum MP and 1 Ember Pulse damage.", "每點增加 3 最大法力與 1 火焰脈衝傷害。"));
        yield return new(Bilingual("Level progression", "等級成長"), "level",
            Bilingual($"Leveling grants {HeroStats.PointsPerLevel} attribute points and 8 maximum life.",
                $"每升一級獲得 {HeroStats.PointsPerLevel} 個屬性點，最大生命增加 8。"));
    }

    private IEnumerable<CatalogEntry> CatalogAffixes()
    {
        string perFloor = string.Join("\n", Enumerable.Range(1, MaxFloor).Select(floor => Bilingual(
            $"Floor {floor} · {WeaponAffixes.HelpfulCount(floor)} normal · {WeaponAffixes.CurseChance(floor):0%} chance of one curse.",
            $"第 {floor} 層 · {WeaponAffixes.HelpfulCount(floor)} 個普通詞綴 · {WeaponAffixes.CurseChance(floor):0%} 機率附加一個詛咒。")));
        yield return new(Bilingual("Roll rules", "抽取規則"), "affix_roll", perFloor);
        foreach (string id in WeaponAffixes.AffixIds)
        {
            string category = WeaponAffixes.IsCurse(id) ? Bilingual("Curse", "詛咒") : Bilingual("Affix", "詞綴");
            yield return new($"{WeaponAffixes.Name(id, _traditionalChinese)} · {category}", id, WeaponAffixes.Describe(id, _traditionalChinese));
        }
        string gearRules = string.Join("\n", Enumerable.Range(1, MaxFloor).Select(floor => Bilingual(
            $"Floor {floor} · {Math.Clamp(1 + Math.Max(0, floor - 1) / 2, 1, 3)} class-specific affix(es).",
            $"第 {floor} 層 · 依裝備類別抽取 {Math.Clamp(1 + Math.Max(0, floor - 1) / 2, 1, 3)} 個詞綴。")));
        yield return new(Bilingual("Armor, shield & ring rolls", "護具、盾牌與指環抽取規則"), "gear_affix_roll", gearRules);
        foreach (string id in GearAffixes.AffixIds)
        {
            string title = $"{GearAffixes.Name(id, _traditionalChinese)} · {Bilingual("Gear affix", "裝備詞綴")}";
            string? icon = IconArt.Lookup(id) is null ? null : id;
            yield return new(title, id, GearAffixes.Describe(id, _traditionalChinese), icon);
        }
        yield return new(Bilingual("Monster level and individual values", "怪物等級與個體值"), "monster_level",
            Bilingual("Dungeon floor n rolls levels 5(n − 1) + 1 through 5n. Each monster's seed sets its level and individual values. Species, level and individual values govern life, damage, speed and defense.",
                "地城第 n 層的等級從 5(n − 1) + 1 到 5n。怪物出生時依種子抽取等級與個體值，與種族值一起決定生命、傷害、速度及防禦。"));
        yield return new(Bilingual("Monster kill growth", "怪物擊殺成長"), "monster_effort",
            Bilingual("A confirmed kill of the player, a combat NPC, or a hostile monster grants effort to the killer. Kill history changes its name prefix. Elite affixes can appear alongside the kill prefix.",
                "擊殺主角、可擊殺的 NPC 或敵對怪物後，擊殺者會獲得努力值。前綴會隨擊殺紀錄改變，可與精銳詞綴並存。"));
        yield return new(Bilingual("Skeleton shield defense", "骷髏盾防"), "skeleton_shield",
            Bilingual("A skeleton warrior has a 30% chance to raise its shield against an eligible frontal hit. Its defense increases the extra damage reduction of a successful block.",
                "骷髏戰士有 30% 機率舉盾擋下可格擋的正面攻擊。牠的防禦力越高，成功格擋時的額外減傷越多。"));
        yield return new(Bilingual("Skeleton archery", "骷髏弓術"), "skeleton_archery",
            Bilingual("Skeleton archers can launch normal shots up to 400 world pixels away with a clear shooting lane. An elite skeleton archer has one stable specialty and fires normal shots between uses.",
                "骷髏弓手在射線暢通時能從 400 世界像素外射擊。每隻精銳弓手固定擁有一種絕招，兩次絕招間會射普通箭。"));
        yield return new(Bilingual("Homing Arrow", "追蹤箭"), "homing_arrow",
            Bilingual("The arrow curves toward its target during flight. Moving sharply or taking cover can break its approach.",
                "箭矢會在飛行時轉向目標，可用急轉或利用掩體躲開。"));
        yield return new(Bilingual("Explosive Arrow", "爆炸箭"), "explosive_arrow",
            Bilingual("The archer marks a point. The arrow bursts after a short fuse at its landing or collision point.",
                "弓手先標記落點。箭落地或撞到障礙時點燃引信，短暫延遲後爆炸。"));
        yield return new(Bilingual("Arrow Rain", "箭雨"), "arrow_rain",
            Bilingual("Three waves of arrows fall into the same marked area. Leave the area before the volleys land.",
                "三波箭矢依序落在同一個標記區內，須在箭落下前離開範圍。"));
        yield return new(Bilingual("Elite rolls", "精銳抽取規則"), "elite_roll",
            Bilingual("After the opening enemy, each eligible monster has a 20% chance to spawn with one elite affix.",
                "開場的第一隻魔物之後，每隻符合條件的魔物有 20% 機率成為精銳，並抽取一個詞綴。"), "elite");
        yield return new(Bilingual("Elite · Frenzied", "精銳・狂暴"), "elite_frenzied",
            Bilingual("Moves 32% faster, deals 28% more damage and starts its attack sooner.",
                "移動速度提高 32%，傷害提高 28%，蓄勢時間縮短。"));
        yield return new(Bilingual("Elite · Armored", "精銳・重甲"), "elite_armored",
            Bilingual("Gains 65% maximum life, takes less damage, and resists knockback.",
                "最大生命提高 65%，減輕所受傷害，並免疫擊退。"));
        yield return new(Bilingual("Elite · Vampiric", "精銳・吸血"), "elite_vampiric",
            Bilingual("Deals 14% more damage and regains 4 life plus the floor number on a hit.",
                "傷害提高 14%，打中玩家時恢復 4 點生命，再加上當前樓層數。"));
        yield return new(Bilingual("Elite · Arcane", "精銳・奧術"), "elite_arcane",
            Bilingual("Deals 40% more damage, notices players from farther away and fires faster projectiles.",
                "傷害提高 40%，警戒範圍更廣，投射物速度更快。"));
    }

    private IEnumerable<CatalogEntry> CatalogItems()
    {
        string weaponRates = string.Join("  ·  ", Enumerable.Range(1, MaxFloor).Select(floor =>
            Bilingual($"F{floor} {WeaponDropChance(floor):0.#%}", $"第 {floor} 層 {WeaponDropChance(floor):0.#%}")));
        yield return new(Bilingual("Enemy drop table", "魔物掉落規則"), "enemy_drop",
            Bilingual($"Enemies always drop gold. Supply and weapon rolls are independent. Supply roll {SupplyDropChance:0%}. Weapon rolls by floor\n{weaponRates}. The Abyssal Guardian guarantees a weapon.",
                $"魔物必掉金幣。補給與武器獨立判定。補給機率 {SupplyDropChance:0%}。各層武器掉落率\n{weaponRates}。深淵守衛者必掉一把武器。"));
        foreach (var (name, id, english, chinese) in new[]
        {
            ("Wayfarer Mail", "wayfarer_mail", "Chest · 12% damage reduction.", "胸甲 · 減少 12% 所受傷害。"),
            ("Chitin Mail", "chitin_mail", "Chest · 18% damage reduction.", "胸甲 · 減少 18% 所受傷害。"),
            ("Goblin Hood", "goblin_hood", "Head · 5% damage reduction.", "頭部 · 減少 5% 所受傷害。"),
            ("Bone Greaves", "bone_greaves", "Feet · 4% damage reduction.", "腳部 · 減少 4% 所受傷害。"),
            ("Aegis Buckler", "aegis_buckler", "Off hand · 6% base damage reduction, plus a shield-only affix roll.", "副手 · 基礎傷害減免 6%，並抽取盾牌專屬詞綴。"),
            ("Ember Band", "ember_band", "Ring · +4 maximum mana, plus a ring-only affix roll.", "指環 · 最大法力 +4，並抽取指環專屬詞綴。"),
            ("Healing Draught", "healing_draught", "Consumable · Press 1 to heal.", "消耗品 · 按 1 治療。"),
            ("Timber", "timber", "Camp construction, repairs and storage.", "用於營地建造、修理與存放。"),
            ("Stone", "stone", "Camp building material.", "營地建造材料。"),
            ("Consecrated Ash", "consecrated_ash", "Resurrection reagent · Two ashes per rite.", "復甦材料 · 每次儀式消耗 2 份。"),
            ("Luminous Mycena", "luminous_mycena", "Exploration item from Floor 3.", "第三層的探索道具。"),
            ("Survey Rubbing", "survey_rubbing", "Exploration item from Floor 1.", "第一層的探索道具。"),
            ("Goblin Token", "goblin_token", "Floor 2 treasure chest keepsake.", "第二層寶箱的收藏品。"),
            ("Abyssal Shard", "abyssal_shard", "Floor 5 treasure chest keepsake.", "第五層寶箱的收藏品。"),
            ("Abyssal Core", "abyssal_core", "Relic of the Floor 5 Guardian.", "第五層守衛者的遺物。"),
        }) yield return new(T(name), id, Bilingual(english, chinese), name);
        yield return new(T("Gold Coins"), "gold_coins", Bilingual("Drops from enemies. Walk over a pile to collect it.", "由魔物掉落。走過金幣堆就會自動拾取。"), "Gold Coins");
    }

    private IEnumerable<CatalogEntry> CatalogDeathMessages()
    {
        foreach (var entry in DeathMessages.TextEntries.Concat(DeathMessages.CauseEntries))
        {
            string title = DeathMessages.Example(entry, _traditionalChinese);
            string body = $"繁體中文　{DeathMessages.Example(entry, true)}\nEnglish　{DeathMessages.Example(entry, false)}";
            if (entry.English.Contains("{0}", StringComparison.Ordinal))
                body += $"\n{Bilingual("Templates", "代入前的範本")}　{entry.Chinese}  /  {entry.English}";
            yield return new(title, entry.Id, body);
        }
    }
}
