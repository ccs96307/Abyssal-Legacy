using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AbyssalLegacy.Art;
using AbyssalLegacy.Combat;

namespace AbyssalLegacy;

/// <summary>
/// Authoritative showcase roster for the campaign's distinct map interactions.
/// Item-name variants are represented by one salvage/loot exhibit; every other
/// interaction family has a physical point with its own idle and used state.
/// </summary>
public partial class Main
{
    private bool _workshopMockGraveRecovered;
    private int _workshopMockAsh;
    private bool _workshopMockRiteKnown;
    private bool _workshopMockMaraRecruited;
    private bool _workshopNight;
    private bool _workshopWaystonesAwake;
    private bool _workshopAmbushSpawned;
    private WorkshopProp? _workshopNightLight;
    private readonly HashSet<string> _workshopMockBuildings = new(StringComparer.Ordinal);

    private sealed record WorkshopExhibit(string Id, string PropKind, string English, string Chinese, string ActionEnglish, string ActionChinese);

    private static readonly WorkshopExhibit[] WorkshopExhibits =
    [
        new("keeper", "brazier", "Keeper / guide", "守燈人／引路者", "The keeper's lamp answers with a steady flame. The eastern stair is ready when you are.", "守燈人的提燈穩穩燃起。準備好時，東側階梯就在前方。"),
        new("merchant", "workbench", "Camp merchant", "營地商人", "The trader lays out portable goods and barter prices.", "商人擺出行旅用品與交換價格。"),
        new("travel", "door", "Stairs / portal / recall", "階梯／傳送門／歸返", "The arch opens onto a map of reached layers; this exhibit keeps the workshop safely in place.", "拱門展開已抵達樓層的地圖；展示期間不會離開工坊。"),
        new("waystones", "waystone", "Waystone network", "界石網絡", "A teal rune links the waystones you have awakened.", "青綠符文連起已喚醒的界石。"),
        new("waystone_awake", "waystone", "Dormant waystone", "沉睡的界石", "The dormant rune catches a teal flame and opens the safe route preview.", "沉睡符文燃起青綠火光，並開啟安全路線預覽。"),
        new("recruitment", "door", "Rescue / recruit", "救援／招募", "A signal answers from behind the opened gate. Recruits can later join a settled camp.", "開啟的牢門後傳來回應。獲救者日後可加入已建成的營地。"),
        new("cleric", "altar", "Sister Mara / cleric", "瑪拉修女／祭司", "Mara teaches the resurrection rite once she joins a settled camp.", "瑪拉加入聚落後，會教導復甦儀式。"),
        new("chest", "chest", "Treasure chest", "寶箱", "The lid opens and stays open after the cache is claimed.", "寶箱開啟後會保持敞開。"),
        new("loot", "loot", "Loose loot", "散落戰利品", "The tray spills actual pickups onto the floor.", "托盤會把可拾取的物品灑到地面。"),
        new("grave", "grave", "Fixture: recovered grave", "展示樣本：已回收墓塚", "Mock persistent record: recovery keeps the grave and carried-item list attached to the fallen character until the rite consumes them.", "持久紀錄樣本：墓塚與攜帶物清單會保留在殞落角色名下，直到儀式消耗紀錄。"),
        new("objective_cache", "crate", "Objective: survey cache", "目標：探索寶藏", "The survey rubbing is logged in the local exhibit inventory.", "探索拓印已記錄在展示用背包中。"),
        new("objective_fungus", "spores", "Objective: luminous fungus", "目標：發光菌菇", "The luminous sample is logged in the local exhibit inventory.", "發光樣本已記錄在展示用背包中。"),
        new("trail", "sign", "Trail marker / inscription", "路徑標記／碑文", "The trail marker records a clue in place; it does not consume or alter campaign progress.", "路徑標記留下線索，不會消耗或改變戰役進度。"),
        new("reliquary", "altar", "Reliquary / purification altar", "聖龕／淨化祭壇", "A ring of light passes over the offering. The relic settles into silence.", "一道光環掠過供品，聖物終於歸於平靜。"),
        new("event_cache", "crate", "Event: survey cache", "事件：探索寶藏", "The crate opens; a survey rubbing is added to the pack.", "木箱開啟，探索拓印已放入背包。"),
        new("event_spring", "water", "Event: healing spring", "事件：療癒泉水", "The spring restores health, ripples once, then falls still.", "泉水恢復生命，漣漪蕩開後歸於平靜。"),
        new("event_ambush", "door", "Event: ambush", "事件：伏擊", "The warning standard drops. The room's ambush is resolved and its passage clears.", "警示旗倒下，房間伏擊解除，通道恢復暢通。"),
        new("event_spores", "spores", "Event: spores", "事件：孢子", "The mycelium releases a faint cloud. A luminous sample is gathered.", "菌絲釋出淡淡霧氣，並採得發光樣本。"),
        new("expedition_spring", "water", "Expedition spring", "遠征泉水", "Drink from the spring to restore health and collect a healing draught; the pool dries up.", "飲用泉水可恢復生命並取得藥劑；池水隨後枯竭。"),
        new("expedition_ember", "brazier", "Ember reliquary", "餘燼聖龕", "The ember closes after granting its expedition gift.", "聖龕授予遠征贈禮後便會封閉。"),
        new("settlement", "workbench", "Settlement / camp hearth", "聚落／營地爐火", "The hearth gives the settlement menu: build, repair, and prepare the camp.", "爐火開啟聚落選單：建造、修復並整備營地。"),
        new("bed", "bed", "Camp bed", "營地床鋪", "A quiet rest restores the wanderer and prepares one healing draught.", "靜心休息能恢復旅人，並準備一瓶治療藥劑。"),
        new("rite", "altar", "Fixture: resurrection rite", "展示樣本：復甦儀式", "Mock requirements: Sister Mara, a built rite altar, two ash, and a recovered grave. The sample consumes its grave and ash only when all are ready.", "需求樣本：瑪拉修女、已建祭壇、兩份聖灰與已回收墓塚。條件齊備後，樣本才會消耗墓塚與聖灰。"),
        new("legacy", "workbench", "Legacy handoff", "傳承交棒", "A living resident can take the lead; the lineage and world record remain.", "由一位仍在世的居民接任領隊；傳承與世界紀錄仍會保留。"),
        new("foliage", "flora", "Blade-cut grass / flowers", "可斬斷的草叢／花叢", "The foliage parts in a short burst of leaves and petals.", "草葉與花瓣隨斬擊迸散。"),
        new("night", "brazier", "Camp day / night", "營地晝夜", "The brazier's flame brightens as the camp settles into evening.", "火盆火光轉亮，營地漸入夜色。"),
    ];

    /// <summary>Places the complete, compact interaction catalog in the isolated workshop lobby.</summary>
    private void BuildWorkshopObjects(Node2D worldRoot, Rect2 bounds)
    {
        if (worldRoot is null || WorkshopExhibits.Length == 0) return;
        ResetWorkshopObjectFixtures();
        const int columns = 6;
        float cellWidth = bounds.Size.X / columns;
        int rows = Mathf.CeilToInt(WorkshopExhibits.Length / (float)columns);
        float cellHeight = bounds.Size.Y / rows;
        for (int i = 0; i < WorkshopExhibits.Length; i++)
        {
            var exhibit = WorkshopExhibits[i];
            int column = i % columns;
            int row = i / columns;
            var position = new Vector2(
                bounds.Position.X + cellWidth * (column + .5f),
                bounds.Position.Y + cellHeight * (row + .54f));
            var prop = WorkshopProp.Create(exhibit.PropKind, position);
            prop.Name = $"Workshop_{exhibit.Id}";
            prop.Solid = exhibit.PropKind is "chest" or "crate" or "workbench" or "bed";
            if (exhibit.Id == "night") _workshopNightLight = prop;
            if (exhibit.Id == "foliage") prop.BladeCut = () => ActivateWorkshopExhibit(prop, exhibit);
            worldRoot.AddChild(prop);
            if (exhibit.Id == "keeper" && _playerCreatureAnimator is not null)
            {
                var keeper = HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("guide")!, _playerCreatureAnimator);
                keeper.Position = new Vector2(40, -3);
                prop.AddChild(keeper);
            }
            if (exhibit.Id == "merchant" && _playerCreatureAnimator is not null)
            {
                var trader = HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("merchant")!, _playerCreatureAnimator);
                trader.Position = new Vector2(46, -3);
                prop.AddChild(trader);
            }
            if (exhibit.Id == "legacy" && _playerCreatureAnimator is not null)
            {
                var heir = HumanNpcVisual.Create(HumanNpcVisual.SheetForResident("Wayfinder"), _playerCreatureAnimator);
                heir.Position = new Vector2(0, -12);
                prop.AddChild(heir);
            }
            if (exhibit.Id == "recruitment" && _playerCreatureAnimator is not null)
            {
                var survivor = HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("survivor")!, _playerCreatureAnimator);
                survivor.Position = new Vector2(0, -12);
                prop.AddChild(survivor);
            }
            if (exhibit.Id == "cleric" && _playerCreatureAnimator is not null)
            {
                var healer = HumanNpcVisual.Create(HumanNpcVisual.SheetForMarker("cleric")!, _playerCreatureAnimator);
                healer.Position = new Vector2(0, -12);
                prop.AddChild(healer);
            }
            RegisterWorkshopPoint(prop,
                () => _traditionalChinese ? exhibit.Chinese : exhibit.English,
                () => ActivateWorkshopExhibit(prop, exhibit), 72f);
        }
    }

    private void ResetWorkshopObjectFixtures()
    {
        _workshopMockGraveRecovered = false;
        _workshopMockAsh = 0;
        _workshopMockRiteKnown = false;
        _workshopMockMaraRecruited = false;
        _workshopNight = false;
        _workshopWaystonesAwake = false;
        _workshopAmbushSpawned = false;
        if (_workshopNightLight is not null && GodotObject.IsInstanceValid(_workshopNightLight))
            _workshopNightLight.Modulate = Colors.White;
        _workshopNightLight = null;
        _workshopMockBuildings.Clear();
    }

    private void ActivateWorkshopExhibit(WorkshopProp prop, WorkshopExhibit exhibit)
    {
        if (!GodotObject.IsInstanceValid(prop)) return;
        prop.GetNodeOrNull<HumanNpcVisual>("HumanVisual")?.Respond();
        if (prop.IsUsed && exhibit.Id is not ("merchant" or "bed" or "settlement" or "travel" or "waystones" or "waystone_awake" or "night" or "rite")) return;

        // The workshop has no dungeon or campaign records. Use safe camp
        // workflows when they do not require a DungeonWorld; keep other samples local.
        if (exhibit.Id == "merchant" && _activeCharacter is not null)
        {
            prop.SetUsed();
            OpenCampMerchant();
            return;
        }
        if (exhibit.Id == "travel")
        {
            prop.SetUsed();
            OpenWorkshopRouteMap();
            return;
        }
        if (exhibit.Id == "waystones")
        {
            _workshopWaystonesAwake = true;
            prop.SetUsed();
            OpenWorkshopRouteMap();
            return;
        }
        if (exhibit.Id == "waystone_awake")
        {
            _workshopWaystonesAwake = true;
            prop.SetUsed();
            OpenWorkshopRouteMap();
            return;
        }
        if (exhibit.Id == "cleric")
        {
            _workshopMockMaraRecruited = true;
            _workshopMockRiteKnown = true;
            prop.SetUsed();
            ShowMessage(_traditionalChinese ? "瑪拉加入展示聚落，並教會你復甦儀式。" : "Mara joins the exhibit settlement and teaches the resurrection rite.");
            return;
        }
        if (exhibit.Id == "bed" && _playerHealth is not null && _activeCharacter is not null)
        {
            prop.SetUsed();
            RestAtCamp();
            return;
        }
        if (exhibit.Id == "event_spring")
        {
            float healed = _playerHealth?.Heal(28) ?? 0;
            _combat?.RecoverStamina(24);
            prop.SetUsed();
            ShowMessage(Bilingual($"Spring: +{healed:0} health and up to 24 stamina.", $"泉水：生命 +{healed:0}，體力最多 +24。"));
            return;
        }
        if (exhibit.Id == "expedition_spring")
        {
            if (!GrantWorkshopItem("Healing Draught")) return;
            prop.SetUsed();
            if (_playerHealth is not null) _playerHealth.Heal(_playerHealth.MaxHealth);
            ShowMessage(_traditionalChinese ? "泉水恢復生命，並留下一瓶治療藥劑。" : "The spring restores health and leaves a healing draught.");
            return;
        }
        if (exhibit.Id == "event_cache")
        {
            if (!GrantWorkshopItem("Survey Rubbing")) return;
            prop.SetUsed();
            ShowMessage(_traditionalChinese ? "木箱開啟，探索拓印已放入背包。" : "The cache opens and a survey rubbing goes into your pack.");
            return;
        }
        if (exhibit.Id == "objective_cache")
        {
            if (!GrantWorkshopItem("Survey Rubbing")) return;
            prop.SetUsed();
            ShowMessage(_traditionalChinese ? "探索拓印已放入展示用背包。" : "Survey rubbing logged in the exhibit pack.");
            return;
        }
        if (exhibit.Id == "objective_fungus")
        {
            if (!GrantWorkshopItem("Luminous Mycena")) return;
            prop.SetUsed();
            ShowMessage(_traditionalChinese ? "熒光菌菇樣本已放入展示用背包。" : "Luminous mycena logged in the exhibit pack.");
            return;
        }
        if (exhibit.Id == "event_spores")
        {
            float available = Math.Max(0, (_playerHealth?.CurrentHealth ?? 1) - 1);
            if (available >= 1) _playerHealth?.ApplyDamage(new DamageInfo(null, Math.Min(9, available), "spores"));
            if (_activeCharacter is not null) _activeCharacter.Coins += 15;
            prop.SetUsed();
            ShowMessage(Bilingual("Spores sting as the bloom bursts. You recover 15 gold.", "孢子爆散並灼傷你。你找回了 15 枚金幣。"));
            return;
        }
        if (exhibit.Id == "event_ambush")
        {
            if (!_workshopAmbushSpawned)
            {
                _workshopAmbushSpawned = true;
                var rat = SpawnWorkshopEnemyActor(new WorkshopEnemyEntry(
                    "ambush_rat", "Ambush Rat", "伏擊巨鼠", "Workshop ambush", "工坊伏擊", "giant_rat", 1, Variant: "rat_sweep"),
                    prop.Position + new Vector2(-74, -34));
                var archer = SpawnWorkshopEnemyActor(new WorkshopEnemyEntry(
                    "ambush_archer", "Ambush Archer", "伏擊哥布林弓手", "Workshop ambush", "工坊伏擊", "goblin_archer", 1),
                    prop.Position + new Vector2(74, -34));
                rat.GetNode<HealthComponent>("Health").Died += _ => _creatureAnimators.Remove(rat);
                archer.GetNode<HealthComponent>("Health").Died += _ => _creatureAnimators.Remove(archer);
            }
            prop.SetUsed();
            ShowMessage(_traditionalChinese
                ? "伏擊觸發：巨鼠與哥布林弓手從兩側逼近。這是工坊遭遇，不會發放戰役獎勵。"
                : "Ambush triggered: a giant rat and goblin archer close in from both sides. This workshop encounter grants no campaign rewards.");
            return;
        }
        if (exhibit.Id == "grave")
        {
            _workshopMockGraveRecovered = true;
            prop.SetUsed();
            ShowMessage(_traditionalChinese
                ? "樣本墓塚已回收。紀錄與物品清單仍附屬於殞落旅人。"
                : "The sample grave is recovered. Its record and item list stay with the fallen wanderer.");
            return;
        }
        if (exhibit.Id == "rite")
        {
            bool ready = _workshopMockMaraRecruited && _workshopMockRiteKnown
                && _workshopMockBuildings.Contains("Resurrection Altar")
                && _workshopMockAsh >= 2 && _workshopMockGraveRecovered;
            if (ready)
            {
                prop.SetUsed();
                _workshopMockAsh -= 2;
                _workshopMockGraveRecovered = false;
                ShowMessage(_traditionalChinese
                    ? "展示儀式消耗兩份聖灰與墓塚紀錄。復甦預覽：旅人將以半數生命歸來，物品留在尋回者手中。"
                    : "The mock rite consumes two ash and the grave record. Revival preview: the wanderer would return at half health; belongings stay with the finder.");
            }
            else
                ShowMessage(_traditionalChinese
                    ? "條件不足：需要招募瑪拉、建造復甦祭壇、準備兩份聖灰，並先回收墓塚。"
                    : "Requirements are missing: recruit Mara, build a rite altar, stock two ash, and recover a grave first.");
            return;
        }
        if (exhibit.Id == "expedition_ember")
        {
            if (!GrantWorkshopItem("Echo Fang")) return;
            prop.SetUsed();
            ShowMessage(_traditionalChinese ? "餘燼聖龕授予迴聲之牙，隨後閉合。" : "The ember grants an Echo Fang, then closes.");
            return;
        }
        if (exhibit.Id == "loot")
        {
            prop.SetUsed();
            var origin = prop.Position + Vector2.Down * 58;
            SpawnMarker("workshop-sample-coins", "coins", "Gold", "12", origin + Vector2.Left * 92, CoinArt);
            SpawnMarker("workshop-sample-potion", "potion", "Healing Draught", "", origin + Vector2.Left * 46, PotionIcon);
            SpawnMarker("workshop-sample-timber", "supply", "Timber", "", origin, InventoryArt.Icon("Timber")!.ResourcePath);
            SpawnMarker("workshop-sample-buckler", "gear", "Aegis Buckler", "", origin + Vector2.Right * 46,
                InventoryArt.Icon("Aegis Buckler")!.ResourcePath);
            SpawnMarker("workshop-sample-relic", "relic", "Abyssal Shard", "", origin + Vector2.Right * 92, RelicIcon);
            ShowMessage(Bilingual("Walk over the samples to pick them up.", "走過樣本即可拾起。"));
            return;
        }
        if (exhibit.Id == "night")
        {
            _workshopNight = !_workshopNight;
            prop.Modulate = _workshopNight ? new Color(1f, .60f, .34f) : Colors.White;
            if (_worldRoot?.GetNodeOrNull<CanvasModulate>("WorkshopAmbient") is { } ambient)
                CreateTween().TweenProperty(ambient, "color", _workshopNight ? new Color("#657487") : Colors.White, .45f);
            ShowMessage(_traditionalChinese
                ? (_workshopNight ? "營地色調切換為夜間火光。" : "營地色調回到日間。")
                : (_workshopNight ? "The camp shifts into warm firelit night." : "The camp returns to daylight."));
            return;
        }
        if (exhibit.Id == "settlement")
        {
            prop.SetUsed();
            OpenWorkshopSettlementMenu();
            return;
        }

        prop.SetUsed();
        ShowMessage(_traditionalChinese ? exhibit.ActionChinese : exhibit.ActionEnglish);
    }

    private bool GrantWorkshopItem(string item)
    {
        if (_activeCharacter is null) return false;
        if (!TryAddItemToBackpack(item))
        {
            ShowMessage(_traditionalChinese ? "背包已滿。" : "Your pack is full.");
            return false;
        }
        UpdateHud();
        return true;
    }

    private void OpenWorkshopSettlementMenu()
    {
        _overlayTitle.Text = _traditionalChinese ? "工坊聚落展示" : "WORKSHOP SETTLEMENT";
        _overlayBody.Text = _traditionalChinese
            ? $"展示用隔離聚落。聖灰 {_workshopMockAsh}。已建造：{(_workshopMockBuildings.Count == 0 ? "無" : string.Join("、", _workshopMockBuildings))}。不會寫入戰役營地。"
            : $"Isolated settlement exhibit. Ash: {_workshopMockAsh}. Built: {(_workshopMockBuildings.Count == 0 ? "none" : string.Join(", ", _workshopMockBuildings))}. Campaign camps are untouched.";
        _overlayBody.Visible = true;
        _overlayList.Visible = true;
        ClearOverlayList();
        AddOverlayButton(_traditionalChinese ? "補充 2 木材" : "STOCK 2 TIMBER", () => StockWorkshopSupplies("Timber", 2));
        AddOverlayButton(_traditionalChinese ? "補充 1 石材" : "STOCK 1 STONE", () => StockWorkshopSupplies("Stone", 1));
        AddOverlayButton(_traditionalChinese ? "補充 2 聖灰" : "STOCK 2 CONSECRATED ASH", () => StockWorkshopSupplies("Consecrated Ash", 2));
        AddOverlayButton(_traditionalChinese ? "建造床鋪 · 2 木材" : "BUILD BED · 2 TIMBER", () => BuildWorkshopFixture("Bed", ("Timber", 2)));
        AddOverlayButton(_traditionalChinese ? "建造門 · 1 木材" : "BUILD DOOR · 1 TIMBER", () => BuildWorkshopFixture("Door", ("Timber", 1)));
        AddOverlayButton(_traditionalChinese ? "建造工作台 · 2 木材 + 1 石材" : "BUILD WORKBENCH · 2 TIMBER + 1 STONE", () => BuildWorkshopFixture("Workbench", ("Timber", 2), ("Stone", 1)));
        AddOverlayButton(_traditionalChinese ? "建造復甦祭壇 · 2 石材 + 2 聖灰" : "BUILD RITE ALTAR · 2 STONE + 2 ASH", () => BuildWorkshopFixture("Resurrection Altar", ("Stone", 2), ("Consecrated Ash", 2)));
        AddOverlayButton(_traditionalChinese ? "檢視聚落需求" : "VIEW BUILD REQUIREMENTS", () => ShowMessage(_traditionalChinese
            ? "床鋪需 2 木材；門需 1 木材；工作台需 2 木材與 1 石材；復甦祭壇需 2 石材與 2 聖灰。"
            : "Bed: 2 Timber. Door: 1 Timber. Workbench: 2 Timber + 1 Stone. Resurrection altar: 2 Stone + 2 Consecrated Ash."));
        _overlayAction.Text = _traditionalChinese ? "關閉" : "CLOSE";
        _overlay.Visible = true;
        GetTree().Paused = true;
    }

    private void StockWorkshopSupplies(string item, int count)
    {
        if (item == "Consecrated Ash")
        {
            _workshopMockAsh += count;
            OpenWorkshopSettlementMenu();
            return;
        }
        for (int i = 0; i < count; i++)
            if (!GrantWorkshopItem(item)) break;
        OpenWorkshopSettlementMenu();
    }

    private void BuildWorkshopFixture(string name, params (string Item, int Count)[] costs)
    {
        if (costs.Any(cost => cost.Item == "Consecrated Ash"
            ? _workshopMockAsh < cost.Count
            : CountItem(cost.Item) < cost.Count))
        {
            ShowMessage(_traditionalChinese ? "展示物資不足。" : "Not enough exhibit supplies.");
            return;
        }
        foreach (var cost in costs)
        {
            if (cost.Item == "Consecrated Ash") _workshopMockAsh -= cost.Count;
            else for (int i = 0; i < cost.Count; i++) ConsumeItem(cost.Item, 1);
        }
        _workshopMockBuildings.Add(name);
        UpdateHud();
        OpenWorkshopSettlementMenu();
    }

    private void OpenWorkshopRouteMap()
    {
        _overlayTitle.Text = _traditionalChinese ? "展示路線圖" : "EXHIBIT ROUTE MAP";
        _overlayBody.Text = _traditionalChinese
            ? (_workshopWaystonesAwake ? "界石已喚醒。選擇已抵達樓層預覽路線；此展示不會離開工坊。" : "路線標記只顯示已抵達樓層；此展示不會離開工坊。")
            : (_workshopWaystonesAwake ? "Waystones are awake. Choose a reached floor to preview the route; this exhibit stays in the workshop." : "Route markers show reached floors; this exhibit stays in the workshop.");
        _overlayBody.Visible = true;
        _overlayList.Visible = true;
        ClearOverlayList();
        int highest = Mathf.Clamp(_highestFloor, 0, 5);
        for (int floor = 0; floor <= highest; floor++)
        {
            int destination = floor;
            string name = FloorTheme.For(destination).Name;
            AddOverlayButton($"FLOOR {destination:00} · {T(name)}", () => ShowMessage(_traditionalChinese
                ? $"路線預覽：第 {destination:00} 層 · {T(name)}。"
                : $"Route preview: Floor {destination:00} · {T(name)}."));
        }
        _overlayAction.Text = _traditionalChinese ? "關閉" : "CLOSE";
        _overlay.Visible = true;
        GetTree().Paused = true;
    }
}
