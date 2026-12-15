using System;
using System.Collections.Generic;
using System.Linq;

namespace AbyssalLegacy.Application;

/// <summary>Small in-game English/Traditional Chinese lexicon for authored UI and common item names.</summary>
public static class GameLanguage
{
    private static readonly Dictionary<string, string> Chinese = new(StringComparer.Ordinal)
    {
        ["CREATIVE TOWN"] = "創造城鎮",
        ["LPC character trials"] = "LPC 角色試玩室",
        ["Larkspur Camp"] = "飛燕草營地", ["East stair · Space       World map · M"] = "東側階梯 · Space　　世界地圖 · M",
        ["East trail · D     World map · M"] = "東側小徑 · D　世界地圖 · M", ["East trail →"] = "東側小徑 →",
        ["Eastern Stair"] = "東側階梯", ["VISIT THE CAMP"] = "營地散步", ["Return to the title screen."] = "回到標題畫面。",
        ["Ilyra: 'The blue pennant marks the eastern stair. Take your time here.'"] = "伊萊拉：「藍旗旁是東側階梯。先在營地歇歇腳吧。」",
        ["Wayfarer Mail"] = "行旅鎖甲", ["A lined mantle. Equip it in the chest slot."] = "內襯鎖甲的斗篷，可裝備於胸部。",
        ["Aegis Buckler"] = "守誓圓盾", ["Ember Band"] = "餘燼指環",
        ["A sealed chest, its contents shaped by this layer. Press Space to open."] = "一只封存的寶箱，藏著此層特有的物資。按 Space 開啟。",
        ["Ember Reliquary"] = "餘燼聖龕", ["Pilgrim’s Spring"] = "行旅之泉",
        ["Offer 8 HP for an Echo Fang. The spring will close."] = "獻出 8 點生命，換取迴聲之牙。泉水將隨之枯竭。",
        ["Recover 22 HP and take a draught. The reliquary will close."] = "回復 22 點生命並取得一瓶藥水。聖龕將隨之封閉。",
        ["The offering requires more than 8 HP."] = "獻祭後必須至少保留 1 點生命。",
        ["The reliquary grants an Echo Fang. Equip it in your pack."] = "取得迴聲之牙。打開背包即可裝備。",
        ["The spring restores you and leaves a healing draught."] = "泉水治癒了你的傷，還留下一瓶治療藥水。",
        ["ABYSSAL LEGACY"] = "深淵傳承", ["A B Y S S A L   L E G A C Y"] = "深 淵 傳 承",
        ["THE CHARACTER MAY DIE.  THE WORLD REMEMBERS."] = "角色可能殞落，世界仍會記得。",
        ["The sealed stair descends beneath a lost civilization.\nEvery life leaves a mark the labyrinth will keep."] = "封印階梯通往失落文明深處。\n每一段生命，都會在迷宮留下痕跡。",
        ["NAME YOUR WANDERER"] = "為旅人命名", ["DESCEND INTO THE MAZE"] = "深入迷宮", ["Wanderer"] = "旅人",
        ["WASD  Move     R  Run     LMB  Strike     RMB  Guard     CTRL  Dodge\nSPACE  Interact     Q  Potion     C  Camp     I  Attributes     B  Backpack     TAB  Map"] = "WASD 移動　R 跑步　滑鼠左鍵攻擊　右鍵防禦　Ctrl 閃避\nSpace 互動　Q 藥水　C 營地　I 角色屬性　B 背包　Tab 地圖",
        ["WASD  Move     LMB  Strike     CTRL  Dodge\nSPACE  Interact     1  Potion     B  Camp     I  Pack"] = "WASD 移動　滑鼠左鍵攻擊　Ctrl 閃避\nSpace 互動　1 藥水　B 營地　I 背包",
        ["WASD  Move     LMB  Strike     CTRL  Dodge\nSPACE  Interact     1  Potion     C  Camp     I  Attributes     B  Backpack     TAB  Map"] = "WASD 移動　滑鼠左鍵攻擊　Ctrl 閃避\nSpace 互動　1 藥水　C 營地　I 角色屬性　B 背包　Tab 地圖",
        ["WASD Move · LMB Strike · Ctrl Dodge · Space Use · B Camp · I Pack"] = "WASD 移動 · 左鍵攻擊 · Ctrl 閃避 · Space 互動 · B 營地 · I 背包",
        ["WASD Move · Shift Run · LMB Strike · Ctrl Dodge · Space Use · C Camp · I Attributes · B Backpack · J Chronicle · Tab Map"] = "WASD 移動 · Shift 奔跑 · 左鍵攻擊 · Ctrl 閃避 · Space 互動 · C 營地 · I 角色屬性 · B 背包 · J 編年史 · Tab 地圖",
        ["FLOOR 00 · ENTRANCE"] = "第 0 層 · 入口", ["ENTRANCE"] = "入口", ["ABANDONED DUNGEON"] = "廢棄地城",
        ["GOBLIN HOLD"] = "哥布林巢穴", ["GLOOM CAVERNS"] = "幽暗洞窟", ["NECROPOLIS"] = "亡者之城", ["ABYSSAL THRESHOLD"] = "深淵門檻",
        ["Keeper"] = "守燈人", ["Wanderer · Lv 1"] = "旅人 · 等級 1",
        ["OBJECTIVE · Speak with Keeper Ilyra and find the descending arch"] = "目標 · 與守燈人伊萊拉交談，尋找下行拱門",
        ["OBJECTIVE · Defeat the Abyssal Guardian"] = "目標 · 擊敗深淵守衛者", ["✦ GUARDIAN DEFEATED · THE FLOOR IS STABLE"] = "✦ 守衛者已擊敗 · 本層已穩定",
        ["A pale lamp burns beside the old arch. Your first steps will write this world's history."] = "古老拱門旁亮起蒼白燈火。你的第一步，將寫下這個世界的歷史。",
        ["Keeper · remembers every descent."] = "守燈人 · 記得每一次深入地城。",
        ["Travel to a discovered layer. Time and combat are paused during transit."] = "前往已探索的樓層。移動期間時間與戰鬥都會暫停。",
        ["Travel to a discovered layer."] = "前往已探索的樓層。",
        ["Sister Mara studies a pale resurrection sigil."] = "瑪拉修女正在研究一道蒼白的復甦符印。",
        ["Awaken this ancient transit rune. It links only places you have reached."] = "喚醒這道古老傳送符文。它只會連結你已抵達的地方。",
        ["A warm fragment of the guardian's heart."] = "守衛者心臟中仍帶著暖意的碎片。",
        ["The survivor trusts you enough to follow. Build a camp and a bed for them."] = "倖存者願意跟隨你。為他們建造營地與床鋪吧。",
        ["You reclaim "] = "你取回了 ",
        ["The maze is unchanged. Somewhere below, your predecessor's grave still waits."] = "迷宮依舊未變。前一段生命的墓塚仍在深處等待。",
        ["A thin gold ring passes across the altar. The restless air grows quiet."] = "一道金色薄環掠過祭壇，躁動的空氣終於平靜。",
        ["Sister Mara joins your camp and teaches the resurrection rite. A built altar and two ash are still required."] = "瑪拉修女加入營地，並教會你復甦儀式。仍需建好祭壇並準備兩份聖灰。",
        ["The survivor is already bound for your camp."] = "倖存者已經準備前往營地。", ["Need 2 Timber."] = "需要 2 份木材。",
        ["Build a chest first."] = "請先建造儲物箱。", ["Build a bed first."] = "請先建造床鋪。", ["No Timber to transfer."] = "沒有可轉移的木材。",
        ["Repair costs 2 Timber."] = "修復需要 2 份木材。", ["Need Sister Mara, a rite altar and two Consecrated Ash."] = "需要瑪拉修女、復甦祭壇與兩份聖灰。",
        ["Rite requires a recovered grave and two ash."] = "儀式需要已取回的墓塚與兩份聖灰。",
        ["A quiet hour passes beneath the lantern. Wounds close, and one draught is brewed."] = "提燈下靜靜度過一小時，傷口癒合，也調製出一瓶藥劑。",
        ["Raiders approach the camp. Defend the hearth!"] = "掠襲者正逼近營地。守住營火！", ["Raiders are attacking the camp! Defeat them for supplies."] = "掠襲者正在攻擊營地！擊敗他們奪回物資。",
        ["The camp was breached. Build repairs will be needed to restore it."] = "營地遭到突破。需要修復工程才能重建。",
        ["The Abyss remains sealed. The world is still yours to explore."] = "深淵依舊封閉。這個世界仍等著你探索。",
        ["Ilyra: 'Follow the gold arch. If you fall, your next life can find the grave.'"] = "伊萊拉：「沿著金色拱門前進。若你殞落，下一段生命仍能尋回墓塚。」",
        ["The Keeper's lamp stirs. 'Follow the gold arch when you are ready. The maze remembers those who fall.'"] = "守燈人的提燈微微搖曳。「準備好後，沿著金色拱門前進。迷宮會記得每一位殞落者。」",
        ["A survivor signals from behind a crude goblin cage."] = "一名倖存者在簡陋的哥布林牢籠後發出求救訊號。",
        ["A thick red medicine sealed with wax."] = "以蠟封存的濃紅藥劑。", ["Healing Draught collected."] = "取得治療藥劑。", ["Healing Draught: +34 HP."] = "治療藥劑：生命值 +34。",
        ["Health is already full."] = "生命值已滿。", ["Insufficient materials."] = "材料不足。", ["That item does not fit this slot."] = "這件物品不適用於此欄位。",
        ["Defeat the Abyssal Guardian before approaching the sealed sixth stair."] = "先擊敗深淵守衛者，才能接近封印的第六道階梯。",
        ["The waystones are already linked to every discovered floor."] = "界石已連結所有探索過的樓層。", ["The ancient network is dormant."] = "古代傳送網絡仍處於沉睡狀態。",
        ["The rune catches a teal flame. The waystones now connect every layer you have reached."] = "符文燃起青綠色火焰。界石如今連結著你抵達過的所有樓層。",
        ["The grave has already been recovered."] = "這座墓塚已經搜尋過了。", ["A trapped adventurer joined the growing settlement."] = "受困的冒險者加入了逐漸成形的聚落。",
        ["Sister Mara needs an established camp and bed to settle."] = "瑪拉修女需要已建好的營地與床鋪才能定居。", ["Sister Mara has already joined the settlement."] = "瑪拉修女已加入聚落。",
        ["Survey Rubbing"] = "探索拓印", ["The world is still yours to explore."] = "這個世界仍等著你繼續探索。",
        ["Rat Fang"] = "鼠牙刃", ["Goblin Hood"] = "哥布林兜帽", ["Chitin Mail"] = "甲殼鎖甲", ["Bone Greaves"] = "骨質護脛",
        ["A salvaged piece of dungeon gear. Click to pick it up, then equip it from your pack."] = "從地城取得的裝備。點擊拾取，再從背包裝備。",
        ["Speak with Keeper Ilyra and find the descending arch"] = "與守燈人伊萊拉交談，尋找下行拱門",
        ["Defeat Abyssal Guardian"] = "擊敗深淵守衛者", ["Defeat goblin defenders"] = "擊敗哥布林守衛", ["Survey hidden rooms"] = "探索隱藏房間",
        ["Gather luminous fungus"] = "採集發光菌菇", ["Purify the reliquaries"] = "淨化聖龕", ["Descending Arch"] = "下行拱門",
        ["Ancient Waystone"] = "古代界石", ["Waystone Network"] = "界石網絡", ["Dormant Waystone"] = "沉睡的界石",
        ["Survey Cache"] = "探索寶箱", ["Luminous Mycena"] = "熒光菌菇", ["Reliquary"] = "聖龕", ["Healing Draught"] = "治療藥劑",
        ["Entrance"] = "入口", ["Abandoned Dungeon"] = "廢棄地城", ["Goblin Hold"] = "哥布林堡壘",
        ["Gloom Caverns"] = "幽暗洞窟", ["Necropolis"] = "亡者之城", ["Abyssal Threshold"] = "深淵門檻",
        ["Recall to Camp"] = "返回營地",
        ["Return to the entrance. Unfinished floors are reshaped when you leave."] = "返回營地入口。再次進入未完成的樓層時，地城會重新生成。",
        ["You return to the entrance. Unfinished rooms shift behind you."] = "你回到營地入口。未完成的房間將重新生成。",
        ["Goblin Token"] = "哥布林信物", ["Abyssal Shard"] = "深淵碎片",
        ["Gold Coins"] = "金幣", ["[Space] Collect"] = "[Space] 拾取",
        ["Ironbound Blade"] = "鐵誓之刃", ["Moonlit Blade"] = "月華之刃",
        ["Ashen Blade"] = "灰燼之刃", ["Wayfarer Blade"] = "行旅之刃",
        ["Deepstone Blade"] = "深岩之刃", ["Stormworn Blade"] = "風蝕之刃",
        ["Ratfang Dagger"] = "鼠牙短匕", ["Wayfarer Staff"] = "行旅法杖", ["Deepstone Greatsword"] = "深岩巨劍",
        ["Larkspur Cap"] = "雲雀便帽", ["Wayfarer Gloves"] = "旅者手套",
        ["Pilgrim Shoes"] = "朝聖者鞋", ["Trail Boots"] = "遠行靴", ["Silver Amulet"] = "銀護符",
        ["A supply dropped by a defeated foe."] = "敵人掉落的補給。",
        ["An armor piece dropped by a defeated foe."] = "敵人掉落的護具。",
        ["A rolled weapon. Inspect its affixes in the backpack."] = "在背包中查看這把武器的詞綴。",
        ["Abyssal Core"] = "深淵核心", ["Timber"] = "木材", ["Stone"] = "石材", ["Consecrated Ash"] = "聖灰",
        ["THE WORLD HOLDS ITS BREATH"] = "世界屏息以待", ["Your journey is recorded automatically. The maze waits without turning its clock."] = "旅程會自動記錄。迷宮停下了時間，靜候你的歸來。",
        ["RETURN TO THE MAZE"] = "返回迷宮", ["CLOSE CAMP"] = "關閉營地", ["CLOSE PACK"] = "關閉背包",
        ["LARKSPUR CAMP · MERCHANT"] = "飛燕草營地 · 商人", ["BUY GOODS"] = "購買物品",
        ["SELL PACK ITEMS"] = "出售背包物品", ["LEAVE MERCHANT"] = "離開商人",
        ["TRAVELER'S PACK"] = "旅人裝備", ["CHARACTER"] = "角色", ["INVENTORY"] = "背包", ["EQUIPMENT"] = "裝備",
        ["ATTACK"] = "攻擊力", ["DAMAGE REDUCTION"] = "傷害減免",
        ["ALL ITEMS"] = "全部", ["SUPPLIES"] = "物資", ["BAG CAPACITY"] = "背包容量",
        ["WEAPON"] = "武器", ["HEAD"] = "頭部", ["CHEST"] = "胸甲", ["HANDS"] = "手部", ["FEET"] = "足部", ["ACCESSORY"] = "飾品", ["OFF HAND"] = "副手",
        ["RING"] = "指環", ["AMULET"] = "護符", ["DISCARD"] = "丟棄", ["DISCARD SELECTED"] = "丟棄選取物品",
        ["EQUIP"] = "裝備", ["UNEQUIP"] = "卸下", ["No item selected"] = "未選擇物品", ["Select an item in your pack, then choose a matching slot."] = "先選擇背包物品，再點選對應裝備欄位。",
        ["RITE ALTAR · 2 STONE + 2 ASH"] = "復甦祭壇 · 2 石材 + 2 聖灰",
        ["WAYFARER'S CAMP"] = "旅人營地", ["Establish a persistent settlement on this floor. Cost: 2 Timber."] = "在本層建立永久營地。花費：2 木材。",
        ["LIGHT THE HEARTH · 2 TIMBER"] = "點燃營火 · 2 木材", ["BED · 2 TIMBER"] = "床鋪 · 2 木材", ["DOOR · 1 TIMBER"] = "木門 · 1 木材",
        ["WALL · 1 TIMBER"] = "木牆 · 1 木材", ["STORAGE CHEST · 2 TIMBER"] = "儲物箱 · 2 木材",
        ["WORKBENCH · 2 TIMBER + 1 STONE"] = "工作臺 · 2 木材 + 1 石材", ["REST AT BED"] = "在床邊休息",
        ["RESURRECTION RITE"] = "復活儀式", ["STORE / WITHDRAW TIMBER"] = "存入／取出木材", ["REPAIR CAMP · 2 TIMBER"] = "修復營地 · 2 木材",
        ["CLOSE"] = "關閉", ["CANCEL"] = "取消", ["SETTLED"] = "已安頓", ["UNFINISHED CAMP"] = "未完成營地",
        ["WORLD CHRONICLE"] = "世界編年史", ["ANCIENT WAYSTONES"] = "古代界石", ["RETURN THE FALLEN"] = "喚回逝者",
        ["THE FIRST DESCENT IS COMPLETE"] = "首次深入已完成", ["BEGIN A NEW LIFE"] = "開始新生命", ["Abyssal Guardian"] = "深淵守衛者",
        ["RUSTBOUND SWORD"] = "鏽鎖長劍", ["RUSTBOUND SWORD · 16 ATK"] = "鏽鎖長劍 · 攻擊 16", ["ECHO FANG"] = "迴聲之牙", ["Echo Fang"] = "迴聲之牙",
        ["Drag items between bag cells and equipment slots."] = "拖曳物品即可調整背包格位或更換裝備。",
        ["Talent"] = "天賦", ["Healing Draughts"] = "治療藥劑", ["Health"] = "生命", ["Strength"] = "力量", ["Vitality"] = "體質", ["ATTRIBUTES"] = "角色屬性", ["BACKPACK"] = "背包", ["STAMINA"] = "體力",
        ["Gain 5 points each level. Press F for Ember Pulse in the dungeon."] = "每升一級獲得 5 點。在地下城按 F 施放餘燼脈衝。",
        ["STRENGTH"] = "力量", ["DEXTERITY"] = "敏捷", ["VITALITY"] = "體質", ["ENERGY"] = "能量",
        ["Melee power"] = "近戰威力", ["Critical chance · Dodge cost"] = "暴擊機率 · 閃避消耗", ["Maximum health · Stamina"] = "生命上限 · 體力", ["Maximum mana · Ember Pulse"] = "法力上限 · 餘燼脈衝",
        ["Increase melee damage."] = "提高近戰傷害。", ["Improve critical chance and reduce dodge cost."] = "提高暴擊機率並降低閃避消耗。", ["Increase maximum health and stamina."] = "提高生命上限與體力。", ["Increase mana and Ember Pulse damage."] = "提高法力上限與餘燼脈衝傷害。", ["Spend one attribute point"] = "分配一點屬性點",
        ["POINTS"] = "可用點數",
        ["Fell on Floor"] = "殞落於第", ["Space: reclaim keepsakes."] = "Space：取回遺物。", ["Press Space to descend. Unfinished floors regenerate on return."] = "按 Space 下行。返回未完成的樓層時，地圖會重新生成。",
        ["[Space]"] = "[Space]", ["Space: take the lead"] = "Space：接任領隊", ["Rest here."] = "在此休息。", ["Use the resurrection rite."] = "使用復活儀式。",
        ["Reach the first stair."] = "前往第一道階梯。",
        ["CONTINUE"] = "繼續旅程", ["No usable save was found."] = "找不到可用的存檔。",
        ["WASD  Move     LMB  Strike     CTRL  Dodge\nSPACE  Interact     1  Potion     B  Camp     I  Pack     TAB  Map"] = "WASD 移動　滑鼠左鍵攻擊　Ctrl 閃避\nSpace 互動　1 藥水　C 營地　I 角色屬性　B 背包　Tab 地圖",
        ["WASD Move · LMB Strike · Ctrl Dodge · Space Use · B Camp · I Pack · J Chronicle · Tab Map"] = "WASD 移動 · 左鍵攻擊 · Ctrl 閃避 · Space 互動 · B 營地 · I 背包 · J 編年史 · Tab 地圖",
        ["HP"] = "HP 生命", ["AP"] = "AP 體力", ["FP"] = "FP 法力", ["EXP"] = "EXP 經驗值",
        ["Click to pick it up, then equip it from your pack."] = "點擊拾取，再從背包裝備。",
        ["added to your pack. Open B to equip it."] = "已放入背包。按 B 裝備。",
        ["Rat Fang added to your pack. Open B to equip it."] = "鼠牙刃已放入背包。按 B 裝備。",
        ["Camp Bed"] = "營地床鋪", ["Rite Altar"] = "儀式祭壇", ["Unfinished"] = "尚未完成", ["Settled"] = "已安頓",
        ["Collect"] = "拾取", ["Interact"] = "互動", ["Chronicle"] = "編年史",
        ["PAUSED"] = "已暫停", ["LANGUAGE"] = "語言",
        ["The recovered grave record and two ash are consumed. The revived wanderer has no belongings."] = "將消耗已尋回的墓塚紀錄與兩份聖灰。復甦的旅人不會帶回任何遺物。",
        ["Your last save recorded this life at its end. The world and grave remain. Begin a new life to continue."] = "最後一次存檔記錄了這段生命的終點。世界與墓塚依然存在。開始新生命以繼續旅程。",
    };

    private static readonly (string En, string Zh)[] Fragments =
    [
        ("OBJECTIVE · ", "目標 · "), ("Survey hidden rooms · ", "探索隱藏房間 · "), ("Defeat goblin defenders · ", "擊敗哥布林守衛 · "),
        ("Floor ", "第 "), (" Treasure Chest", " 層寶箱"), ("Chest opened: ", "寶箱已開啟："),
        ("Gather luminous fungus · ", "採集發光菌菇 · "), ("Purify the reliquaries · ", "淨化聖龕 · "), ("FLOOR ", "第 "),
        (" · ENTRANCE", " 層 · 入口"), (" · ABANDONED DUNGEON", " 層 · 廢棄地城"), (" · GOBLIN HOLD", " 層 · 哥布林巢穴"),
        (" · GLOOM CAVERNS", " 層 · 幽暗洞窟"), (" · NECROPOLIS", " 層 · 亡者之城"), (" · ABYSSAL THRESHOLD", " 層 · 深淵門檻"),
        ("Iron Will", "鋼鐵意志"), ("Keen Edge", "銳利鋒芒"), ("Rustbound Sword", "鏽鎖長劍"), ("Healing Draught", "治療藥劑"),
        ("Timber", "木材"), ("Stone", "石材"), ("Consecrated Ash", "聖灰"), ("Sister Mara", "瑪拉修女"), ("Keeper Ilyra", "守燈人伊萊拉"),
        ("Rat Fang", "鼠牙刃"), ("Goblin Hood", "哥布林兜帽"), ("Chitin Mail", "甲殼鎖甲"), ("Bone Greaves", "骨質護脛"),
        ("ATK ", "攻擊 "), ("CRIT ", "暴擊 "), ("DODGE ", "閃避消耗 "), ("HP ", "生命 "), ("STA ", "體力 "), ("MP ", "法力 "), ("EMBER ", "餘燼脈衝 "),
        ("Trapped Survivor", "受困的倖存者"), ("Wayfinder", "引路人"), ("Wanderer", "旅人"), ("Keeper", "守燈人"), ("Ilyra", "伊萊拉"), ("Mara", "瑪拉"), ("Abyssal Guardian", "深淵守衛者"),
        ("Descending Arch", "下行拱門"), ("Ancient Waystone", "古代界石"), ("Waystone Network", "界石網絡"), ("Dormant Waystone", "沉睡的界石"),
        ("Luminous Mycena", "熒光菌菇"), ("Reliquary", "聖龕"), ("Survey Cache", "探索寶箱"), ("Abyssal Core", "深淵核心"),
        ("added to your pack. Open I to equip it.", "已放入背包。按 I 開啟裝備。"),
        ("A hard-won insight settles into your hands. Level ", "歷經艱苦的戰鬥，你獲得新的領悟。等級 "),
        ("The way down settles into stone. ", "下行之路凝固為石。"), (" is fixed.", "已穩定。"),
        ("You descend early (", "你提早深入（"), ("). This floor regenerates on return.", "）。下次返回時，本層地圖會重新生成。"),
        ("Need ", "需要 "), (" returned; two ash and the grave were consumed; belongings stayed with the finder.", "已歸來；消耗兩份聖灰與墓塚，物品留給尋獲者。"),
        (" returns with half health and an empty pack.", "以半數生命與空背包歸來。"), (" secured.", "已收下。"),
        ("A room cache holds a rubbing of the old floor plan.", "房間寶箱裡藏著古老樓層的拓印。"),
        ("Gather a living blue fungus for the cave survey.", "採集藍色活菌，完成洞窟調查。"),
        ("Purify this cracked shrine. The dead are restless nearby.", "淨化這座龜裂聖龕。附近的亡者躁動不安。"),
        ("Space: reclaim keepsakes.", "Space：取回遺物。"), ("Press Space to descend. Unfinished floors regenerate on return.", "按 Space 下行。返回未完成的樓層時，地圖會重新生成。"),
        ("[LMB] Collect", "[左鍵] 拾取"), ("[Space] Interact", "[Space] 互動"), (" · Lv ", " · 等級 "), (" ATK", " 攻擊"),
    ];

    private static readonly Dictionary<string, string> English = Chinese.GroupBy(pair => pair.Value)
        .ToDictionary(group => group.Key, group => group.First().Key, StringComparer.Ordinal);
    private static readonly (string En, string Zh)[] ToChinese = Fragments.OrderByDescending(x => x.En.Length).ToArray();
    private static readonly (string En, string Zh)[] ToEnglish = Fragments.OrderByDescending(x => x.Zh.Length).ToArray();

    public static string Translate(string text, bool traditionalChinese)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (traditionalChinese)
        {
            if (HeroOutfits.Find(text) is { } wearable) return wearable.ChineseName;
            if (Chinese.TryGetValue(text, out var exact)) return exact;
            string translated = text.Replace("  ·  ", " · ", StringComparison.Ordinal);
            foreach (var pair in ToChinese) translated = translated.Replace(pair.En, pair.Zh, StringComparison.Ordinal);
            return translated;
        }
        if (HeroOutfits.EnglishName(text) is { } wearableName) return wearableName;
        if (English.TryGetValue(text, out var reverse)) return reverse;
        string english = text;
        foreach (var pair in ToEnglish) english = english.Replace(pair.Zh, pair.En, StringComparison.Ordinal);
        return english.Replace("  ·  ", " · ", StringComparison.Ordinal);
    }
}
