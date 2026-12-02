# 開發紀錄 — 繁體中文

本紀錄依據 repository 的[代理執行紀錄](AGENT_EXECUTION_LOG.md)、[狀態](STATUS.md)與[任務板](TASKS.md)，按來源紀錄順序整理重要完成事項。來源未註明日期時不推測日期，並標為「日期未記錄」。測試敘述是當時留下的證據，不代表本次重新執行。實作與測試細節請參閱連結的來源檔案及測試。瀏覽器原型僅作歷史存檔；正式產品為原生 Godot 專案。


## 日期未記錄 — 歷史 HTML/Canvas 原型

原生重建前，repository 內有早期 Floor 1–5 概念的 HTML/Canvas 可玩原型。程式包含自由移動、樓層生成、耐力與近戰、樓層目標和種子穩定性、墓碑，以及世界持續存在時建立後繼角色。留下的瀏覽器 smoke 腳本斷言角色建立、Floor 0→1 進入，以及重新載入後角色名稱/樓層保存；這代表測試涵蓋，不代表有人從新存檔手動玩完整戰役。原型僅作歷史保存，並非正式產品。詳見 [index.html](../../index.html)、[src/game.js](../../src/game.js)及[tests/smoke.cjs](../../tests/smoke.cjs)。

## 日期未記錄 — 專案重整與原生架構

正式產品定為原生 Godot 4 .NET/C# 桌面遊戲，HTML/Canvas 僅留作歷史原型。初期建置涵蓋 Godot 專案、種子式連通地城、移動、戰鬥、版本化存檔與遊戲循環。早期任務仍有測試/審查中項目；首輪美術評分來源準備度 3/5、發布準備度 1/5，非最終驗收。詳見 [MVP_SPEC.md](../../MVP_SPEC.md)、[GAME_DESIGN.md](../../GAME_DESIGN.md)、[godot/](../../godot/)及[代理紀錄](AGENT_EXECUTION_LOG.md)。

## 2026-11-28 — Expedition 發布整合

六層加入原創 EXPEDITION 美術，並整合守護者姿勢、主角裝備、營地、鏡頭、音效與輸入回饋。修復存檔路徑相容及倒下角色復原；雙語 UI 經審查並修正劍色、角色重疊與 HUD 間距。固定步進路線收集第一層三個寶箱後到第二層（該種子不需戰鬥）；另測雙階段守護者及 Linux 解包啟動。這不是未輔助的完整戰役通關。詳見[來源紀錄](AGENT_EXECUTION_LOG.md#2026-11-28-expedition-and-release-pass)。

## 日期未記錄 — Larkspur 營地

加入圖塊營地造訪、手繪山脊、管理者、圍欄、道具、蝴蝶、風效、營地 UI 與草地音景；主角有方向步態、呼吸及手部錨定劍弧。發布檢查比對營地造訪前後存檔雜湊，並檢查即時播放及 Movie Maker 音訊關閉。詳見 [SunlitCamp.cs](../../godot/World/SunlitCamp.cs)及[紀錄](AGENT_EXECUTION_LOG.md#larkspur-camp)。

## 日期未記錄 — 主角動作修復

重整主角姿勢且保留走路像素，逐方向檢查待機並保持腳底穩定。整合 24 姿勢翻滾及含手腕錨點的 28 幀劍術圖集，視覺握點與接觸判定共用姿勢。測試涵蓋八方向攻擊、第一層近戰、守護者及動畫擷取；Linux VisitCamp 解包版接受滑鼠、D、空白鍵操作。建置紀錄為零警告/錯誤。詳見[紀錄](AGENT_EXECUTION_LOG.md#hero-motion-repair)。

## 日期未記錄 — 人類角色共用系統、即時狀態列與劍術動作

Ilyra、Mara 修女與倖存者依核准冒險者參考圖製作四向素材；共用繪製器與 112 格攻擊圖取代舊管理者/居民圖像。恢復營地 HP/AP 及耐力顯示，雙語檢查並修正浮空劍柄、不連續姿勢。全套件、守護者戰鬥、四種攻擊/翻滾及新解包 Linux 版均經驗證，另錄 12.4 秒 1280×720 片段。詳見[角色指南](../../art-v3/creatures/rpgmaker/cast/ART_GUIDE_zh-TW.md)及[紀錄](AGENT_EXECUTION_LOG.md#unified-human-cast-live-vitals-and-sword-motion)。

## 日期未記錄 — 營地劍術演出與方向判定

製作四方向劍術動作和手部資料，刀身投影與接觸判定共用姿勢。審查確認面向、握持和收招；測試涵蓋八方向、牆面遮擋、超距目標、實際敵人及守護者。解包 Linux 版以滑鼠及閃避操作。詳見[紀錄](AGENT_EXECUTION_LOG.md#camp-sword-acting-and-directional-contact)。

## 日期未記錄 — 上下斬、地城移動與背包

整合原創石板黃銅介面框及戰利品圖示，按存檔 ID 對應物品。地城移動測得 180 px/s、空曠翻滾 105 px、貼牆翻滾 18 px；方向素材比對確認左右雜湊未變。戰鬥測試涵蓋直線/斜向目標與雙階段守護者。詳見[介面素材](../../godot/Assets/Art/Interface/)及[紀錄](AGENT_EXECUTION_LOG.md#vertical-cuts-dungeon-movement-and-inventory)。

## 日期未記錄 — 上下斬方向修正

修正上下斬刀路與身體姿勢；左右方向素材與前次發布版雜湊一致。關節/接觸回歸測試通過，並在實際視窗啟動解包版。詳見[紀錄](AGENT_EXECUTION_LOG.md#vertical-stroke-direction-correction)。

## 日期未記錄 — 劍手、手腕與前臂對位

修正握拳圖層、手肘標記及袖口/前臂方向，特別處理背向交叉手臂。八種攻擊瞄準的握點/軸向有斷言檢查；審查確認下斬預備姿勢改善。詳見[紀錄](AGENT_EXECUTION_LOG.md#sword-hand-wrist-and-forearm-alignment)。

## 日期未記錄 — 上下斬動畫時序

調整正面/背面蓄勢、出刀及收勢，接觸從出刀幀開始。側向來源素材逐位元比對未變；審查比較影片與逐幀回歸範圍。詳見[紀錄](AGENT_EXECUTION_LOG.md#vertical-sword-animation-timing)。

## 日期未記錄 — 重繪正面與背面劍術姿勢

參照 LPC Revised Halfslash/Backslash 製作十張正面/背面新姿勢，替換舊身體與手肘姿勢並調整蓄勢。探測涵蓋防禦、劍柄連續性與八方向。詳見[紀錄](AGENT_EXECUTION_LOG.md#rebuilt-front-and-rear-sword-action-poses)。

## 日期未記錄 — 冒險者全面重製

青綠圍巾冒險者新增 20 張原創劍術姿勢及四向攻擊、48px 移動、翻滾與圖示。整合執行期配色、相位與匯出資料；美術 QA 指出的底色和下斬路徑問題已修正。詳見[紀錄](AGENT_EXECUTION_LOG.md#full-adventurer-redesign)。

## 日期未記錄 — 原始劍術動畫直接試玩

獨立參考場景播放有授權標註的 Calciumtrice LPC 原素材，不接入世界/存檔。測試涵蓋移動及四方向六幀攻擊，並測試 Linux 啟動器。這是參考場景，不是戰役戰鬥實作。詳見[紀錄](AGENT_EXECUTION_LOG.md#direct-original-sword-animation-playtest)。

## 日期未記錄 — 原始揮斬與刺擊比較

獨立預覽整合有標註的 Universal LPC 揮斬與 Calciumtrice 刺擊素材，檢查來源雜湊/授權，測試移動、切換、四方向和攻擊格。詳見[紀錄](AGENT_EXECUTION_LOG.md#original-slash-and-thrust-comparison)。

## 日期未記錄 — 參考營地武器與翻滾

參考戰士加入單手劍、刺劍各自節奏及四向翻滾；翻滾格維持投影尺寸/錨點。輸入探測涵蓋兩武器及解包 Linux 啟動。詳見[紀錄](AGENT_EXECUTION_LOG.md#reference-camp-weapons-and-rolls)。

## 日期未記錄 — 同一戰士使用兩種武器

同一戰士共用走路、防禦、比例和翻滾，使用揮斬與長劍刺擊素材。檢查攻擊辨識、武器切換、收招及匯出輸入。詳見[紀錄](AGENT_EXECUTION_LOG.md#one-warrior-with-two-weapons)。

## 日期未記錄 — 刺劍待機呼吸

長劍圖層配合四向呼吸待機；像素比較確認刀尖有動態而攻擊/走路圖集未變。測試涵蓋待機、切換、攻擊、翻滾及營地。詳見[紀錄](AGENT_EXECUTION_LOG.md#thrusting-sword-idle-breathing)。

## 日期未記錄 — 僅在攻擊時顯示武器

待機/走路素材改為空手，攻擊狀態才顯示武器專屬動作。美術檢查確認四向與翻滾無武器；素材打包、60Hz 輸入、營地及 Linux 版均有檢查。詳見[紀錄](AGENT_EXECUTION_LOG.md#weapons-shown-only-during-attacks)。

## 日期未記錄 — 營火與晝夜光照

加入營地晝夜切換與呼吸火光，夜景冷色、火焰周圍保留暖光且 HUD 清晰。建置、營地/參考場景測試及日夜畫面檢視通過。詳見 [CampFireLighting.cs](../../godot/World/CampFireLighting.cs)、[shader](../../godot/Art/CampNightOverlay.gdshader)及[紀錄](AGENT_EXECUTION_LOG.md#camp-flame-and-daynight-lighting)。

## 日期未記錄 — 衝刺、屬性、拖曳背包與戰鬥音效

加入衝刺、屬性/背包操作、拖曳裝備及原創步行/攻擊/受傷音效；背包位置隨角色快照保存。完整無視窗套件與重點背包/營地測試通過，匯出啟動器接受操作檢查。詳見[紀錄](AGENT_EXECUTION_LOG.md#sprint-attributes-draggable-inventory-and-combat-audio)。

## 日期未記錄 — 起始營地暫用 LPC 主角

Floor 0 暫用無武器 LPC 圖集，保留控制器、碰撞、屬性、裝備、HUD；地城外觀不變。營地檢查四向、攻擊、翻滾和待機，Floor 1 檢查裝備繪製。詳見[紀錄](AGENT_EXECUTION_LOG.md#temporary-lpc-hero-in-the-starting-camp)。

## 日期未記錄 — 營地共用像素比例與動態節奏

營地地形、道具、野生物及動態遮罩對齊共用像素網格；Ilyra 等人類共用 LPC 比例與腳底基準。布料、植物、影、水、火及光共享動態節奏；測試檢查對位與相位。詳見[紀錄](AGENT_EXECUTION_LOG.md#common-camp-pixel-scale-and-rhythm)。

## 日期未記錄 — 戰役整合、Ilyra 與近戰音效

細修 Ilyra 服裝及方向圖，加入草地/植物接觸音效；LPC 主角素材延伸戰役。透過階梯/傳送石檢查背包、返程與保存；解包 Linux 版存至第一層。詳見[紀錄](AGENT_EXECUTION_LOG.md#connected-campaign-ilyra-and-melee-foley)。

## 日期未記錄 — Ilyra 方向圖、可斬花叢與營地動態

整合 Ilyra 四向圖、可斬花叢/花瓣及固定支架的帳篷旗幟動態。修正列序、側面可見度和脫落像素；全套件及 Linux 匯出通過，實際輸入可斬花並移除影子。詳見[紀錄](AGENT_EXECUTION_LOG.md#ilyra-facings-cuttable-flowers-and-camp-motion)。

## 日期未記錄 — Ilyra 角色重繪

Ilyra 重繪為完整四向角色，強化鈴杖、臉髮和服裝。獨立審查指出鈴色對比不足並修訂；確定性重建、角色測試、畫面檢視及匯出通過。詳見[紀錄](AGENT_EXECUTION_LOG.md#ilyra-character-redraw)。

## 日期未記錄 — 原創營火動畫格

營地與參考場景加入原創八格火焰及固定火盆。建置與 60fps 畫面檢視確認火焰變化而火盆固定。詳見[紀錄](AGENT_EXECUTION_LOG.md#authored-campfire-cels)。

## 2026-11-29 — 地城敵人變化追加

新增樓層專屬攻擊及第四層墓園守衛重擊。測試觀察第一層鼠怪命中、第四層守衛命中並確認其生命值；建置及重點測試零警告。詳見[dungeon_enemy_variety_smoke.gd](../../godot/tests/dungeon_enemy_variety_smoke.gd)及[紀錄](AGENT_EXECUTION_LOG.md#dungeon-enemy-variety-follow-up-2026-11-29)。

## 日期未記錄 — 營地比例、風與野生動物

對齊 Ilyra 與主角比例/腳底，加入陣風帳篷旗幟及花被斬後蝴蝶起飛。審查移除脫落像素、檢查支撐穩定；測試包含無視窗、60fps、地城入口與 Linux 版。詳見[紀錄](AGENT_EXECUTION_LOG.md#camp-scale-wind-and-wildlife)。

## 日期未記錄 — 跨地城共用背包與拖曳操作

修正拖曳預覽、占格檢查、取消及營地/地城持久性。X11 檢查拒放、重載、傳送石返程與重新裝備；完整套件和 Linux 解包版通過。詳見[紀錄](AGENT_EXECUTION_LOG.md#shared-dungeon-backpack-and-inventory-drag)。

## 日期未記錄 — 地城戰利品與角色成長

新增種子式永久寶箱、雙語屬性面板、屬性點、法力、Ember Pulse 及敵人招式。探測實際取得/分配點數、施法並還原存檔；Linux 版進入第一層並保存屬性。詳見[紀錄](AGENT_EXECUTION_LOG.md#dungeon-loot-and-character-progression)。

## 日期未記錄 — 地城重返、金幣與詛咒武器詞綴

整合訪次種子、已完成樓層快照、金幣、六種武器、十種詞綴與三種詛咒。測試檢查磁碟還原、效果、物品移轉和未完成樓層重生清理；套件與 Linux 操作測試通過。詳見 [WeaponAffixes.cs](../../godot/Application/WeaponAffixes.cs)及[紀錄](AGENT_EXECUTION_LOG.md#dungeon-re-entry-coins-and-cursed-weapon-affixes)。

## 日期未記錄 — D2 地城研究與地下墓穴美術預覽

研究固定版 D2MOO 與 OpenDiablo2，作為設計參考而非本作演算法已實作證據。原創地下墓穴素材以預覽模式接入既有拓樸/碰撞/存檔。建置和素材重建通過；一次合成拖曳無法啟動，原生 X11 同測試通過。詳見 [D2_DUNGEON_GENERATION.md](D2_DUNGEON_GENERATION.md)及[紀錄](AGENT_EXECUTION_LOG.md#d2-dungeon-research-and-catacomb-art-preview)。

## 日期未記錄 — 地城生成、設定與裝備回饋

加入鄰接擴張、牢房/房型、混合遭遇、提早返回、生成版號存檔、物品預覽/比較、鼠怪提示、設定、資料庫與死亡紀錄。80 種子連通檢查及 UI/存檔測試通過；拖曳需 X11 並已通過。詳見 [DungeonWorld.cs](../../godot/Scripts/DungeonWorld.cs)及[紀錄](AGENT_EXECUTION_LOG.md#dungeon-generation-settings-and-equipment-feedback)。

## 2026-11-30 — 地城深度、菁英遭遇與接觸拾取

生成方案 4 加入東側階梯、道具深度、房間輪廓；新樓層採混合遭遇，已完成層保留種子/版號。整合職業裝備、稀有度、菁英詞綴、像素圖示、藥水帶、接觸拾取、寶箱音效及火把動畫。全套件/畫面探測與 Linux 啟動通過，重載檢查裝備 ID/資源。詳見[紀錄](AGENT_EXECUTION_LOG.md#dungeon-depth-elite-encounters-and-touch-loot-2026-11-30)。

## 2026-11-30 — 舊版第一層布局升級

唯讀存檔複本顯示第一層 3/3 完成、使用舊固定網格。首次進入會遷移一次、清除舊調查並移至新入口，同時保留角色、世界錨點、墓碑及完成樓層。跨程序/解包測試使用複本，未修改原存檔。詳見[紀錄](AGENT_EXECUTION_LOG.md#legacy-floor-1-layout-upgrade)。

## 2026-11-30 — 起始營地商人與裝備圖示路由

新增 Larkspur 商人、雙語買賣、定價、裝備隨機資料、半價出售及容量檢查交易，並製作原創圖示。畫面顯示商人/UI；實際買藥水花 12 金幣，售四瓶得 24 金幣。建置/匯入零警告錯誤。詳見 [Main.Merchant.cs](../../godot/Scripts/Main.Merchant.cs)及[紀錄](AGENT_EXECUTION_LOG.md#starting-camp-merchant-and-gear-icon-routing-2026-11-30)。

## 2026-11-30 — 地城事件與接觸威脅

第一至四層新增泉水、伏擊、補給箱、孢子事件；提高敵人規模/數量/追擊/傷害並加入接觸傷害，寶箱交易檢查容量。測試涵蓋事件、存檔、滿包重試、敵人、寶箱及千張地圖連通。Floor 2 存檔複本正常顯示，測試路徑未重現黑畫面。詳見[紀錄](AGENT_EXECUTION_LOG.md#dungeon-content-and-contact-threats-2026-11-30)。

## 2026-11-30 — 背包容量、裝備欄位與武器種類

固定 10×4 背包管理拾取、交易、寶箱、墓穴和交換；舊超量物品可檢視移除，新物品受限，失敗交易回復。戒指/護符分欄，舊 accessory 遷移；匕首/法杖/巨劍加入尺寸與手持規則。X11 檢查容量、超量、遷移、非法交換和丟棄拾回；重點無視窗測試通過。詳見[紀錄](AGENT_EXECUTION_LOG.md#inventory-capacity-equipment-slots-and-weapon-types-2026-11-30)。

## 2026-11-30 — Expedition HUD、操作與發布整合

HUD 加入經驗值、目標生命、升級快捷鍵、迷霧地圖、防禦與盾牌規則/音效；營地旅行可選層，重置需確認。Linux 有 X11 時優先採用；舊存檔複本全螢幕正常，未重現黑畫面。執行存檔、地城、營地、戰鬥、背包、商人及守護者檢查；一項 loot 測試遇引擎 wrapper 收尾問題，加入測試專用延後回收後完成。詳見[紀錄](AGENT_EXECUTION_LOG.md#expedition-hud-controls-and-release-integration)。

## 2026-11-30 — Linux 啟動修復與中英文開發紀錄

發現卡住的遊戲程序在 Wayland 工作階段經由 X11 等待 GPU 同步。重建後的 Linux 啟動器在此環境優先使用原生 Wayland，並可加上 `--safe-windowed`，本次以視窗模式啟動。以 RTX 5070 Ti 與既有存檔的複本驗證 Wayland 全螢幕、Wayland 視窗和 X11 視窗三種啟動方式。原生視窗擷取確認繁體中文主畫面與「繼續旅程」按鈕有正常顯示。視窗測試結束後，Godot 回報仍有資源在使用。設定與從主畫面進入地城的自動測試通過。繁體中文和英文日誌已分開建立，整理現存開發紀錄，並由專案指引要求同步更新。 [執行紀錄](AGENT_EXECUTION_LOG.md#linux-startup-recovery-and-bilingual-development-history-2026-11-30) · [專案指引](../../AGENTS.md)

## 2026-11-30 — 戰役像素美術統一

人物裝備、屬性、背包與裝備比較改用戰役共用的像素介面。裝備頁立繪取自實際 LPC 主角的正面待機影格。十六件原為插畫風的裝備及戰利品改用清楚的像素色塊，背包、商店與地面標記共用對應素材。新標題背景以 480 × 270 像素呈現，並使用同一套主角圖集。設定、資料庫、對話視窗、資源條、小地圖標記與敵人攻擊預警統一為清晰的像素邊緣，中英文改用俐方體 11 號。五套地城地磚、十件場景道具和六件可建造家具調整為有限色階的像素材質。夜間光照與接地陰影保留柔和衰減。 [素材清單](../art/ASSET_MANIFEST.md) · [執行紀錄](AGENT_EXECUTION_LOG.md#campaign-pixel-art-alignment-2026-11-30)

以實機畫面檢查裝備、屬性、物品比較、商店、設定與戰鬥 HUD。背包往返與後續無視窗回歸測試通過，Linux 戰役版已重新匯出。 [裝備畫面](../art/inventory-equipment-pixel-review.png) · [屬性畫面](../art/inventory-attributes-pixel-review.png)

## 2026-11-30 — 從設定進入測試工坊

主選單與戰役中的設定都能前往工坊。北側有 20 扇戰鬥門，包含深淵守衛者、襲營敵人、精銳詞綴及不同攻擊型態。每扇門旁都有不會攻擊玩家的待機展示。南側有 26 個互動站，可看到寶箱開蓋、泉水退去、戰利品散落後可實際拾取、花瓣飛散及伏擊放出兩名敵人。工坊沿用已裝備物品和屬性，另外提供測試背包。路線、建造與復甦展品使用工坊自己的前置樣本，可重置展品或返回原本的戰役位置。

正式戰役的地城事件、目標道具、墓塚、界石與遠征聖壇也改用實體場景素材。已使用的目標和聖壇在重返時會顯示改變後的狀態。已測試命名戰鬥、敵人實際攻擊、道具變化與存檔隔離，並檢視實機擷取畫面。 [戰鬥門大廳](../art/qa_gameplay_screenshots/workshop-combat-hall.png) · [寶箱開啟](../art/qa_gameplay_screenshots/workshop-open-chest.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#settings-accessible-test-workshop-2026-11-30)

## 2026-11-30 — 敵人像素重繪與攻擊接觸

骷髏戰士、骷髏弓手、墓穴守衛、哥布林弓手、哥布林隊長、巨鼠、洞穴蜘蛛和翡翠巨像換上新的四向像素動畫。人形敵人和冒險者採用相同的像素倍率與腳底基準。地城戰鬥及測試工坊的和平預覽共用圖集。揮劍在接觸影格扣血並小幅擊退，弓手在放箭影格射出實體箭，衝撞敵人實際移動至身體接觸才命中。敵人偵測更敏銳，可在越過初始察覺範圍後繼續繞過地城轉角追擊。

工坊重播驗證了像素比例、揮劍、放箭、衝撞的影格與實際傷害，並確認近戰擊退與箭矢飛行。全套無視窗測試通過，重建的 Linux 戰役版本也在 RTX 5070 Ti 上以原生 Wayland 成功啟動。 [戰鬥截圖](../art/qa_gameplay_screenshots/enemy-redraw-combat.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#enemy-sprite-redraw-and-committed-attacks-2026-11-30)

## 2026-11-30 — 玩家與敵人的貼身分離

玩家和敵人在畫面上下貼身時，舊的碰撞模式會把另一方當成會移動的平台，連帶繼承移動速度。玩家、一般敵人及守護者改採俯視角碰撞，停用平台帶動。一般移動、揮劍位移和受擊擊退都採用玩家與敵人的雙向實體碰撞。翻滾期間雙方都可穿過對方的身體，結束後恢復實體碰撞。牆壁全程維持碰撞，傷害與無敵時間沿用原本的判定。一般近戰敵人會在冷卻期間保持出手距離。受擊時仍可往側邊移動、後退或立即翻滾脫身。

回歸測試涵蓋貼身走位、側向脫離、受擊走位、穿過敵人的翻滾，以及在牆邊與敵人落在同一位置時分開。工坊實機連續三次通過哥布林隊長的貼身受擊與側向撤離測試。全套無視窗測試也通過，重建的 Linux 版以原生 Wayland 成功啟動。 [執行紀錄](AGENT_EXECUTION_LOG.md#player-and-enemy-contact-separation-2026-11-30)

## 2026-11-30 — 主角四向翻滾重繪

光頭主角每個方向新增為 12 張翻滾影格。參考完整翻滾動畫整理蹬地、縮肩、翻至倒立、腳跟翻過、踏地和起身，並與主角的待機影格、像素配色和落地基準對齊。營地、地城、測試工坊和武器試玩共用新圖集與播放節奏。翻滾維持 0.36 秒，無障礙位移 105 像素。已在工坊實機擷取四向翻滾，無視窗測試分兩輪完成並通過，Linux 新版也以原生 Wayland 成功啟動。 [慢動作對照](../art/qa_gameplay_screenshots/hero-roll-motion.gif) [美術來源](../../art-v3/reference-rolls/README.md) · [執行紀錄](AGENT_EXECUTION_LOG.md#directional-adventurer-roll-redraw-2026-11-30)

## 2026-11-30 — 翻滾距離與換層畫面

空地翻滾在 0.36 秒內移動 210 世界像素。前 0.22 秒可閃避敵人攻擊，60 Hz 下約 13 個物理影格。翻滾尾段會受傷，孢子陷阱依自身規則扣血。中英文技能資料庫已標示距離與無敵時間。

換層時舊世界先退出場景，資源在該影格結束後釋放。新地圖組裝後，相機立即接管並對準新入口，存檔寫入新樓層的落點。使用原生 Wayland 以 E 逐層通過第 1 至第 5 層的畫面檢查。另用現有存檔和全螢幕設定的複本實測，第 2 至第 4 層均正常繪製。上述重播未重現先前回報的持續黑屏。 [換層畫面](../art/qa_gameplay_screenshots/floor-transition-view.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#longer-dodge-and-visible-floor-arrival-2026-11-30)

## 2026-11-30 — 右手揮劍、木箱碰撞、像素裝備與固定地城刷新

向右揮劍改由靠近鏡頭側的右臂握住原劍柄，配合原有的劍刃弧線與命中判定。木箱依地面輪廓阻擋角色，並按腳底位置排列前後遮擋。裝備圖示統一為 RPG 像素風格，裝上胸甲後，主角實際角色和裝備紙娃娃的衣料配色會同步。

離開已固定的第 1 至第 4 層地城並重返時，每隻已擊敗的普通怪物有 35% 機率在原本的生成位置回來。地圖種子及寶箱位置會保留。回來的敵人會掉落具獨立識別的戰利品，先前掉落和一次性遭遇維持原有狀態。繼續存檔會恢復當次的怪物分布。實測現有存檔的複本重返原本已清空的第一層後，出現 16 隻普通敵人。全套無視窗測試與重建 Linux 版的全螢幕啟動均通過。 [實機揮劍與裝備](../art/qa_gameplay_screenshots/hero-gear-and-east-slash.png) [執行紀錄](AGENT_EXECUTION_LOG.md#right-hand-slash-solid-crates-rpg-equipment-and-settled-encounters-2026-11-30)

## 2026-11-30 — 還原揮劍、模組化裝備與測試武器庫

普通單手劍和徒手攻擊還原成原本的四向 LPC 動作。短匕、巨劍和法杖各有同樣對準握點的攻擊圖。主角會依裝備切換武器、兜帽或頭盔、胸甲、手套、鞋靴、盾牌、戒指與護符。防具與配件跟著走路、攻擊及翻滾的動作變化。背包人偶與試裝鏡也會顯示目前的搭配。

可從標題畫面或戰役的齒輪選單前往武器庫，也能在測試工坊與武器工作檯互動。現有裝備可免費試穿和試戰，雙手武器會占用副手，試裝配置由工坊獨立管理。按 B 開啟重製的背包。上方是大型武器槽、裝備與即時人偶，下方是固定 10 × 4 格，支援拖曳、丟棄和裝備比較。按 I 查看人物屬性。

完整自動測試通過。以新版 Linux 成品實際操作開啟武器庫、試穿並按 B 開啟背包。NVIDIA Wayland 啟動使用存檔副本驗證，原始存檔與設定檔校驗值均相同。[試裝鏡](../art/qa_gameplay_screenshots/armory-fitting-mirror.png) · [背包](../art/qa_gameplay_screenshots/armory-equipped-pack.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#original-sword-motion-modular-gear-and-the-workshop-armory-2026-11-30)

## 2026-11-30 — 重繪貼合主角身形的裝備

胸甲和鞋靴依主角每格的姿勢重繪。行旅外衣沿用肩部摺痕與腰帶位置，甲殼鎖甲以弧面高光和分段甲片表現厚度。鞋靴從腳踝一路接到腳掌，保留原本的腳底線。頭盔與兜帽貼合頭型並保留可見的臉部，縮小的首飾與四向盾牌依頸線與手腕的位置繪製。格擋也使用同材質與比例的圓盾。

四種持武器攻擊各自使用裝備圖組，保留可見的劍刃、握柄與杖身。測試工坊、戰役、試裝鏡與背包共用相同外觀。

完整自動測試通過。已檢視五個實機動作畫面，並用新版 Linux 成品開啟武器庫及點選換裝。[實機動作](../art/qa_gameplay_screenshots/fitted-wardrobe-in-game.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#fitted-adventurer-wardrobe-2026-11-30)

## 2026-11-30 — 統一頭部裝備版型與揮劍手套

鐵盔和皮兜帽以同一版頭型、下顎與頸口重畫。鐵盔採用閉面面甲，皮兜帽則留出眉眼和臉頰。兩種材質共用逐格定位，翻滾起手與收尾接回原本站姿的貼合位置。

揮劍時手套跟隨可見的指節。手指可以包住握柄，劍刃仍清楚可見。戒指和護符保留裝備欄位、屬性與圖示，並從場上主角、試裝鏡與背包人偶隱藏。

完整自動測試通過。已擷取兩種頭部裝備和四種武器各自的四向實機畫面，並在 Linux 成品以滑鼠試穿。 [頭部與握柄驗證](AGENT_EXECUTION_LOG.md#shared-helmet-fit-and-visible-gloves-2026-11-30)

## 2026-11-30 — 創造模式建造素材

建造素材使用 32 像素的俯瞰方格。首批包含 12 種鋪面、橫縱木板、各 16 種木牆及木欄接合、4 格木門、4 種樹木階段，以及 47 種水岸與引水渠圖塊和四格水面。圖集座標與樹根錨點放在素材旁。已檢查方格拼接，Godot 成功載入 12 張材質和 3 份索引。[拼接範例](../../art-v3/creative-town/preview/construction-grid.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#creative-town-construction-art-2026-11-30)

## 2026-11-30 — 統一創造模式像素畫風

鋪面、草地、水面及四種植栽改由同一張 ImageGen 母圖製作。樹幹與木件共用木色，小草簇降低地表重複感，池塘和水渠改用低對比的橄欖色岸線及稀疏水紋。保留 32 像素的格線和階梯狀水岸。已驗證圖集、樹根錨點及 Godot 讀取。[拼接預覽](../../art-v3/creative-town/preview/construction-grid.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#unified-creative-town-pixel-art-2026-11-30)

## 2026-11-30 — 可試建的創造城鎮與室內家具

標題畫面可進入獨立的 160 × 112 格草原。放木牆與木門圍住房間，再手動鋪地或按 F／「鋪滿房間」。室內材質延伸至牆腳。探索模式可操作主角走路和開關門。城鎮使用獨立的 JSON 存檔。

室內分類新增 12 件原創 ImageGen 家具。家具占用的每格都須鋪地並留出空間。輸入測試圍成房間、鋪滿 98 格、擺放 12 件家具、穿過打開的門並重新載入。也在 960 × 540 實機畫面檢查四邊牆腳與家具選單捲動。[家具房間實機](../art/qa_gameplay_screenshots/creative-town-furnished.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#playable-creative-rooms-and-furniture-2026-11-30)

## 2026-11-30 — 創造模式家具比例

12 件家具統一以主角和 32 像素地格為尺度。成人木床調為 38 × 59 像素，提燈調為 10 × 19 像素，桌椅、收納和其他家具也一起校正。選單預覽以同一原生比例顯示。已擺好的家具會隨存檔載入更新後的圖像。實機輸入測試檢查房間、場景和選單比例、木門及存檔。 [實機房間](../art/qa_gameplay_screenshots/creative-town-furniture-scale.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#creative-furniture-scale-2026-11-30)

## 2026-11-30 — 創造城鎮高牆與室內遮擋

木牆與兩種方向的木門採用 32 × 64 像素圖塊，木板與收邊沿相鄰牆格連接。探索時走進封閉房間，朝向鏡頭的前牆與同排木門會隱藏，兩側牆角也會換成對應的收邊。走出室內或切回建造時恢復完整牆面。隱藏的牆和關上的門仍有碰撞。探索工具列縮小，靠近門時會提示互動按鍵。

實機輸入測試涵蓋進出房間、兩種門向、牆角恢復、牆體碰撞、相鄰房間、室內隔牆及存檔重載。 [室外](../art/qa_gameplay_screenshots/creative-town-tall-walls-outside.png) · [室內](../art/qa_gameplay_screenshots/creative-town-tall-walls-inside.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#tall-creative-town-walls-and-indoor-cutaway-2026-11-30)

## 2026-12-01 — 城鎮牆角接合與雙格寬門

牆頂和底座沿同一條側牆軸線轉角。新擺放的木門佔兩格，也可旋轉成南北向。正面門的淨開口為 45 像素，室內地板延伸至兩格門檻。既有的單格木門保留存檔中的占地並使用相符的圖像。

實機輸入測試涵蓋兩種門向、第二格門檻、防止關門夾住角色、前牆隱藏及舊存檔相容性。 [完整牆角](../art/qa_gameplay_screenshots/creative-town-joined-walls-outside.png) · [通過寬門](../art/qa_gameplay_screenshots/creative-town-wide-door-crossing.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#seamless-town-wall-corners-and-wide-doors-2026-12-01)

## 2026-12-01 — 室內前牆半透明

探索時進入封閉房間，朝向鏡頭的前牆和木門改為 28% 不透明度。保留接合的木牆圖案以及開門和關門圖像，側牆和後牆保持原樣。離開房間或切回建造時恢復不透明。

實機輸入測試檢查原圖集區域、半透明時開關門、碰撞、房間隔牆判定及不透明度恢復。 [室內畫面](../art/qa_gameplay_screenshots/creative-town-translucent-front-wall.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#translucent-indoor-foreground-walls-2026-12-01)

## 2026-12-01 — 創造城鎮農田、庭園與廣場

可在耕地或濕土種植小麥與攀藤豆。每種作物都有幼苗、生長、成熟三階段。作物在創造城鎮中累計成長 15 秒後可按 E 採收，作物年齡和累計收成會寫入城鎮存檔。

庭園和廣場新增花圃、漿果灌木、帶微光的路燈、動態噴泉及具 16 種自動接合形狀的石邊。實機測試已擺放全套素材，確認石邊轉角、水花動畫、未成熟作物保護與存檔重載。 [農田與廣場實機](../art/qa_gameplay_screenshots/creative-town-plaza-and-farm.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#creative-farms-gardens-and-plazas-2026-12-01)

## 2026-12-01 — 門牌連結與住戶就寢

在「居所」放置門牌，於建造模式從門牌拖線到屋內。四面圍起並擺了木床和室內提燈的房間會被判定為臥室，有可通行的木門才可進入。可在門牌面板指定守望者伊莉拉或瑪拉修女，一個門牌連結一間臥室與一名住戶。

創造城鎮新增可保存的時鐘。指定的住戶在 20:00 後走到臥室、開門並上床睡覺，清晨會離開。住戶使用專案既有角色美術。實機驗證涵蓋門牌拉線、臥室判定、夜間入房、睡眠、清晨離房及存檔重載。 [指定住戶](../art/qa_gameplay_screenshots/creative-town-resident-assignment.png) · [夜間睡覺](../art/qa_gameplay_screenshots/creative-town-resident-sleeping.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#house-signs-and-resident-bedtime-2026-12-01)

## 2026-12-01 — 完整房屋與建造操作

房屋會把隔牆內的各個室內房間視為同一棟。登記需要所有室內格子都鋪好地板，並在同一個房間放置木床和室內提燈；可將門牌拉線至走廊，屋內各房間共用一個門牌。

創造城鎮初始有木材、石材、金幣各 1,000,000。面板顯示費用和餘額，只扣除成功建造的花費，鋪滿房間會先檢查整筆資源。建造模式可按住右鍵拖動畫面，拆除模式可按住左鍵連續拆除。貼著木牆或木門的道路會延伸到牆腳，保留刻意留設的草地。 [多房間的房屋](../art/qa_gameplay_screenshots/creative-town-multi-room-house.png) · [道路與資源](../art/qa_gameplay_screenshots/creative-town-road-and-budget.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#complete-houses-and-construction-controls-2026-12-01)

## 2026-12-01 — 動態地表與探索迷霧

戰役第 0 層新增依種子生成的 9 × 7 地表，包含海岸、森林、沼澤、高地、兩個勢力和三座聚落。走到小徑路標按 E 可前往鄰近區域。盜匪會劫掠，怪群會移動，遷徙巨獸也可能重創聚落。遊戲時間在地表與地下都會推進，廢墟、探索進度與威脅狀態納入戰役存檔。場景只載入主角所在的地表區域。

第 0 層按 M 可查看主角親自進入過的區域。設定 → 開發資料庫 → 完整世界地圖會顯示全圖及目前世界狀態，探索進度維持原樣。 [玩家迷霧](../art/qa_gameplay_screenshots/overworld-player-fog.png) · [開發者全圖](../art/qa_gameplay_screenshots/overworld-developer-full.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#living-surface-world-and-exploration-fog-2026-12-01)

## 2026-12-01 — 世界地圖像素圖示與統一的人物比例

世界地圖新增 18 枚像素圖示，涵蓋地形、道路、地標、怪群、目前位置、索引說明，以及燈盟與燼境旗幟。聚落和右側索引會顯示對應的勢力旗幟。道路與地標依探索迷霧顯示。營地操作提示標示以 M 開啟世界地圖。

守燈人伊萊拉、瑪拉修女、倖存者和商人都沿用主角的原生四向待機與步行姿勢，各自重畫髮型和服裝，統一頭身比、動作骨架、顯示倍率和落腳位置。新版角色圖涵蓋營地、地表聚落、地下城、房屋工作、測試工坊和創造城鎮，居民睡覺時也使用各自的面容。

實機輸入測試確認圖例、旗幟和探索迷霧。人物測試涵蓋營地、地表聚落、地下城的比例與動作，也檢查了指定居民的睡眠外觀。 [完整地圖](../art/qa_gameplay_screenshots/world-atlas-pixel-developer.png) · [探索地圖](../art/qa_gameplay_screenshots/world-atlas-pixel-explored.png) · [營地人物同框](../art/qa_gameplay_screenshots/lpc-cast-camp-comparison.png) · [四向對照](../art/qa_gameplay_screenshots/lpc-cast-four-facings.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#pixel-world-atlas-and-shared-human-proportions-2026-12-01)

## 2026-12-01 — NPC 專屬臉型與伊萊拉的白髮

伊萊拉、瑪拉、倖存者和商人分別重畫五官、膚色、衣飾與鞋靴。伊萊拉的白髮改成斜分，一側髮束垂到臉旁，背面看得到束起的長髮。瑪拉以柔和眉眼和象牙白面紗搭配赤褐髮。倖存者有較低的眉眼、鬍渣與鐵鏽紅圍巾，商人則有較寬的眉形、暖色膚色與鬍鬚。四人沿用主角的骨架和頭身比例。

人物測試新增五官區域比對，並檢查實際待機時的尺寸和落腳點。以正常遊玩倍率擷取 NPC 與主角同框畫面。 [四向對照](../art/qa_gameplay_screenshots/npc-identity-four-facings.png) · [營地](../art/qa_gameplay_screenshots/npc-identity-ilyra-camp.png) · [地下城](../art/qa_gameplay_screenshots/npc-identity-mara-dungeon.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#individual-npc-faces-and-ilyras-white-hair-2026-12-01)

## 2026-12-01 — 六種職業 NPC 與工坊展區

新增六種職業角色，沿用主角的像素倍率與落腳姿勢。鐵匠有錘子和皮圍裙，農夫有寬草帽與穀袋，藥師腰間帶玻璃藥瓶，廚師拿湯勺並戴白帽，石匠帶鑿子和工作手套，製圖師則帶著捲起的地圖。每名角色有獨立五官和服裝，以及上下左右的待機與步行圖。

從測試工坊的起點前往右側「職業角色展區」拱門，按 E 入場。靠近角色按 E 可查看四向步行。展區的歸返界石可回到工坊大廳。 [職業四向對照](../art/qa_gameplay_screenshots/npc-professions-four-facings.png) · [展區實機畫面](../art/qa_gameplay_screenshots/npc-profession-gallery.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#six-profession-npcs-and-a-workshop-gallery-2026-12-01)

## 2026-12-01 — 六種職業的可擺放室內家具

創造城鎮的「職業家具」新增 18 件素材，每種職業三件。可布置鐵匠爐與鐵砧、穀物與種子區、藥劑工作區、廚房、石匠工作區或地圖室。每件家具占一格或兩格，選單保留原生尺寸，有各自的建造費用，並檢查地板和占地。家具及其扣款會保存。測試工坊的職業展區也換上對應工作站。

實機輸入測試擺齊 18 件家具，確認地板未鋪滿或占地重疊時會拒絕，角色無法穿過鐵匠爐，點另一半可拆除整件，並驗證重開後復原。 [家具對照](../art/qa_gameplay_screenshots/profession-furniture-sprite-sheet.png) · [實際擺放](../art/qa_gameplay_screenshots/creative-town-profession-furniture.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#placeable-furniture-for-six-professions-2026-12-01)

## 2026-12-01 — 無縫地表區域與龍之巢穴

第 0 層把既有世界地圖接上可行走的實景。沿道路可走到草原、森林、沼澤、高地、海岸、聚落、廢墟和盜匪出沒地。龍穴新增洞口、蛋窩、寶藏和骸骨的像素圖。開發者世界地圖可查找龍穴，玩家的 M 地圖則在造訪後才顯示。各地點的位置由世界種子決定。

每個地表區塊為 960 × 640，串流保留目前區域與周圍八格。遠離後會回收地面、場景物件、碰撞和居民節點。地表敵人只在目前區域載入，手工配置的起始營地在第 0 層保持常駐。世界演變獨立於畫面的載入範圍。新舊地表存檔會還原到連續座標，並保留原本的探索進度。[美術生成提示](../../art-v3/overworld/source/region-art-prompts.md) · [龍穴實機圖](../art/qa_gameplay_screenshots/seamless-overworld-dragon-lair.png) · [海岸實機圖](../art/qa_gameplay_screenshots/seamless-overworld-coastline.png) · [執行紀錄](AGENT_EXECUTION_LOG.md#seamless-surface-regions-and-the-dragon-lair-2026-12-01)

Linux 打包版以鍵盤從營地跨區，確認 M 地圖揭開了踏入的區域。原生路線另驗證遠區回收、進入龍穴洞口、海岸碰撞和存檔還原。營地遠景與周圍地形仍可看出美術交界。

## 2026-12-01 — 從營地直接走到地表

「營地散步」和戰役現在都接上連續地表。地城階梯移到東側小徑北面，從營地出生點按住 D 可走到相鄰區域。營地資訊、路牌與伊萊拉都會指引方向。兩個 Linux 啟動器均已測試從出生點跨區並按 M 開啟地圖。「營地散步」使用獨立的暫存世界，保留戰役存檔。[執行紀錄](AGENT_EXECUTION_LOG.md#walk-straight-out-of-camp-2026-12-01)

## 2026-12-01 — 營地比例的地表美術與戰後地形穩定

新增草地、道路、水面和濕土四種依營地畫風製作的像素材質。材質以世界座標取樣，像素尺寸與營地一致。道路會隨地形彎曲，跨區對齊同一條中心線。沼澤水池和海岸以更細的圖形邊緣呈現，碰撞仍依遊戲格線。林地使用營地同套樹木，依世界種子自然分布，碰撞集中在樹幹。[生成提示](../../art-v3/overworld/source/surface-materials-prompt.md) · [營地出口實機圖](../art/qa_gameplay_screenshots/overworld-materials-camp-crossing.png) · [沼澤實機圖](../art/qa_gameplay_screenshots/overworld-materials-marsh.png)

擊敗盜匪或游蕩巨像時，玩家腳下的地形會保留。游蕩巨像獨立於場景配置移動。區塊在離開串流範圍前保留原有地形與碰撞，受損城鎮仍可在區塊重新載入後呈現廢墟。[執行紀錄](AGENT_EXECUTION_LOG.md#camp-scale-surface-art-and-stable-encounter-terrain-2026-12-01)

## 2026-12-01 — 營地林緣、自然小徑與共用戰役介面

營地外圍用同色系砂岩矮坡、蕨類和草地接到原野。串流地表移除原本的畫片式遠景。世界種子決定地標間較疏的路網，每條小徑沿曲線對齊相鄰區塊，離開道路也能探索陸地。原野的小花圃換成營地比例的可穿越野花。樹冠會隨風吹動，遮住角色時會局部淡出。[營地跨區實機圖](../art/qa_gameplay_screenshots/overworld-verge-crossing.png) · [美術生成提示](../../art-v3/overworld/source/verge-props-prompt.md)

地表與地城使用同一套資訊列、背包、裝備、拖曳和地圖操作。地表角落小地圖顯示已探索的地形與道路，Tab 切換範圍，M 開啟世界地圖。在地城按 M 可查看當層地圖。往返測試涵蓋下樓、回營地與讀檔後的物品裝備和操作。[執行紀錄](AGENT_EXECUTION_LOG.md#connected-camp-verge-quieter-trails-and-shared-campaign-hud-2026-12-01)

## 2026-12-01 — 連續海岸、海浪動畫與分級盜匪營地

海岸區塊共用同一條世界岸線，轉角順滑，海上有移動的波紋，近岸有白沫。龍穴玄武岩經由碎石與草地銜接。左下角小地圖換上像素地形、地標和探索迷霧，下方顯示即時 FPS。

小、中、大型盜匪營地分別有 7、12、18 名守軍，混合近戰、遠程與重裝敵人。營帳、營火、補給、木柵與大型瞭望塔隨規模配置，碰撞只覆蓋物件底部。舊戰役保留原中型營地的攻略狀態，並加入另外兩座據點。[美術生成提示](../../art-v3/overworld/source/bandit-camp-props-prompt.md)

## 2026-12-01 — Git 基準版本與備份流程

建立第一個 Git 版本，收錄遊戲程式、執行素材、素材建置所需來源與開發紀錄。排除本機 Godot 使用者資料與 Python 快取。開發規則加入每次完成驗證後提交，以及為封存的發布版與素材母檔記錄對應的 Git 版本。

## 2026-12-01 — GitHub 專案首頁與建置說明

更新雙語 README 與建置指南，補上目前的 Linux 工具、試玩與匯出指令、地表和地城操作，以及兩份開發日誌連結。每次改動驗證後，程式與對應的中英日誌一併提交 Git。

## 2026-12-01 — 村屋室內、夜間路燈與淡水游魚

生成的村屋有石板屋頂、可開啟的木門及可行走的室內。角色踏進室內時屋頂隱藏、前牆半透明，離開後恢復。沿海村屋選擇乾燥地面建造。放大門牌與路燈至營地的像素比例，夜間路燈會在附近投下暖光。

淡水改為偏綠的細波，海洋保留移動浪峰與岸邊白沫。沼澤的大型湖泊有小、中、大三種魚影在水下游動。[素材與生成提示](../../art-v3/overworld/source/village-lake-prompts.md)

## 2026-12-01 — 營地草地素材與統一道路寬度

生成地表改用從飛燕草營地原圖擷取的兩款無縫草地，沿用原本的像素尺寸、草叢與小花。濕地和盜匪營地的磨損地面仍保有草地細節。小徑標準寬度約為 50 世界像素，多向岔路的入口略為收束。原生測試量測了營地接縫兩側的路寬。

## 2026-12-01 — 野外移動、背包丟棄與世界時鐘

營地與村莊居民會在腳邊阻擋玩家，營地路牌與村莊門牌也有實體底座。創造模式自由移動時也會檢查居民的站位。設定內的鏡頭縮放會保留到下次開啟，地表和地城共用。站著按 Space 會朝角色畫面上的面向翻滾，移動中則朝移動方向翻滾。

把背包物品拖到外面的場景放手即可丟到地上，之後可以撿回。治療藥劑在背包占一格，畫面上以一格顯示庫存，按 Q 喝一瓶。野外草叢沿用營地的可砍素材、葉片碎屑和音效。

新戰役從 08:00 開始，未暫停的遊戲每八分鐘推進一天。介面會顯示「第 X 天」和當前時間，地表光線會跟著時間變化。按 N 推進六個遊戲小時，過午夜時會增加天數。創造模式保有獨立時鐘，現在也會顯示、保存天數，並支援 N 快轉。

個別遊戲測試涵蓋原地翻滾、實體碰撞、鏡頭取景與偏好保存、掉落物存檔、藥劑使用、揮劍判定與天數累計。另以 Linux 匯出版啟動遊戲並檢查鍵盤操作與設定介面。[測試細節](AGENT_EXECUTION_LOG.md#2026-12-01-field-controls-and-world-clock)

## 2026-12-02 — 連續像素地圖與獨立淡水湖

世界地圖和地表小地圖共用連續的像素地形，畫出樹冠、山峰明暗與海岸淺灘，並沿用實際場景的道路曲線。小地圖會追蹤角色在區域內的位置。探索紀錄沿用區域存檔，未探索地形和地標由帶有圓弧與點描的迷霧遮蔽。地城小地圖在已知牆緣加上像素明暗。

原野加入連續的草地明暗、道路邊緣過渡，以及依地形聚集的野花、蕨類與碎石。設計參考多尺度地形雜訊與生態區繪製方法。[Red Blob Games](https://www.redblobgames.com/maps/terrain-from-noise/)

淡水湖和海洋之間保留乾地，湖泊也會避開道路。世界地圖與實際場景共用湖形，淡水保有偏綠的細波、魚影與岸邊蘆葦，海洋則是藍色湧浪與白沫。原生畫面檢查與遊戲測試涵蓋迷霧、串流接縫、水體碰撞、湖海間隔與魚群動畫。

## 2026-12-02 — 種子生成的大陸、河流與離島交通

新戰役會生成帶有海灣、岬角、山稜和離岸島的連續地形，兩座渡口可往返大陸與離島。世界地圖、小地圖和串流場景共用海岸與河流資料。河流優先順坡流向海岸，沿途彎折並有可步行的橋樑，村屋與水邊保留乾地間隔。

大陸有七座聚落與四處新增的沿路地標。道路經過可通行的陸地接縫，地圖和實際場景使用相同的地形與渡越位置。舊存檔沿用原地形，可透過獨立的「造訪營地」模式預覽新版地表。

用 39 組種子檢查聚落道路、出海河口、橋樑與地形存檔。原生遊戲測試涵蓋河水碰撞、渡船往返與離島存檔重開。[測試細節](AGENT_EXECUTION_LOG.md#2026-12-02-seeded-world-geography)

## 2026-12-02 — 大陸尺度地表世界

新戰役會生成 257 × 257、共 66,049 個區域的地表。原本 9 × 7 的營地周邊接上大陸海岸、山脈、入海河流與遠方地標，相隔的主要陸地可搭渡船往返。角色附近最多載入九個實際遊戲區塊。存檔以種子重建地形，另儲存已探索的區域與戰役狀態。

開發者地圖預設顯示全世界，玩家地圖仍有探索迷霧。兩種地圖可用滾輪縮放、拖曳平移，小地圖可切換附近地區與區域巡覽。舊戰役保留各自的地形版本，Linux 的 PlayLargeWorld.sh 可在獨立存檔欄開始或繼續戰役。

以八組種子檢查營地南方的陸路、渡船配對、河流生成與存讀檔。原生視窗及無視窗測試驗證地圖操作與迷霧、遠方串流、搭渡船及重開遠方海岸存檔。也驗證了匯出版本可透過獨立啟動器開啟並寫入專用存檔欄。[整合驗證紀錄](AGENT_EXECUTION_LOG.md#2026-12-02-continental-scale-surface-world)

## 2026-12-02 — 氣候塑造的大陸與水系

新戰役由種子決定大陸輪廓。高度、緯度、風帶來的水氣與排水條件共同決定森林、濕地、乾燥地和雪原。濕潤氣流沿山坡上升時降雨較多，背風側的地形較乾。

降雨與排水形成有方向的集水網。支流向下游匯合，侵蝕步驟會削低流量高的河床。內陸低窪地依集水量蓄成湖泊，與海水保有距離。世界地圖、小地圖、實際場景共用地形與水體資料，並以水邊的取樣結果決定碰撞。開發者地圖可懸停查看高度、溫度、降雨及排水指數。起始地區保留原有地形，外圍接上該種子的海岸和大陸。

原有戰役沿用各自的地形版本。PlayClimateWorld.sh 可開啟新的獨立存檔欄。以十組種子檢查大陸差異、迎風面與背風面降雨、海水和淡水分離、營地外陸路及存讀檔。原生和無視窗測試涵蓋迷霧、開發者地圖檢視、遠方渡船、湖水碰撞及不同地形版本的讀檔。[整合驗證紀錄](AGENT_EXECUTION_LOG.md#2026-12-02-climate-shaped-continents-and-drainage)

## 2026-12-02 — 原戰役存檔每次繼續都重抽地表

PlayCampaign 使用原本的自動存檔。在標題選擇「繼續」，會在同一個戰役裡以新種子生成 257 × 257 地表。地表探索、遭遇和時間從頭開始。存於地表的角色回到營地，原野的墓碑、基地和持久地面物件移到起始區。角色身分、背包、裝備、地下城種子與已完成樓層的進度會保留。開發者世界地圖顯示每次抽到的地表種子。

已移除個別啟動器與切換存檔欄的參數，既有存檔資料保留。以同一份自動存檔在 X11 啟動 Linux 版三次，確認戰役身分與地下城種子相同，地表種子各不相同。[整合驗證紀錄](AGENT_EXECUTION_LOG.md#2026-12-02-campaign-autosave-surface-reroll)

## 2026-12-02 — 村落建築比例與手動開門

生成村莊依主角比例加高門框與牆面，並沿廣場和道路在乾地安放尺度更大的村屋和可進入的會堂。會堂有更寬的大門與木地板，民居內放有床和壁爐。屋頂在戶外遮住室內，踩進室內才顯示家具並淡化前牆。地毯繪製於人物下方。

靠近或往門上走，門仍維持關閉並擋住角色。在互動範圍按 E 才會開門。站在門檻外時屋頂仍可見，離開後屋頂恢復。門的提示依遊戲語言顯示 E 操作。已在 Godot 驗證抵住閉門、按 E 開門、進出後再次擋住角色，並走進會堂。[整合驗證紀錄](AGENT_EXECUTION_LOG.md#2026-12-02-village-building-scale-and-manual-doors)

## 2026-12-02 — 跨區戰鬥與盜匪圍營

地表會先載入相鄰區域的敵人。跨過區域邊界會保留同一批敵人、剩餘血量及進行中的戰鬥。追到已載入地形的敵人，在原據點卸載後仍會留在場上。撤離後於同一次地表遊戲中折返，受傷的敵人保留撤離前的血量。

第 5 版地表在乾燥荒野配置盜匪據點，距離村莊至少四個上下左右的區域步距。小、中、大型營地都有相連且有碰撞的木柵、可通行入口，帳篷與守衛設於圍牆內。村屋和會堂的橡木地板只在走進室內時顯示，戶外保留門前石階。

在 Godot 驗證三種營地、入口碰撞及帶傷敵人跨區；另以十組種子測試營地與村莊的距離及存讀檔。[整合驗證紀錄](AGENT_EXECUTION_LOG.md#2026-12-02-continuous-surface-encounters-and-stockades)

## 2026-12-02 — 村莊廣場與局部探索地圖

生成村莊拉開建築間距，在道路旁保留一處較小的廣場。會堂用紅陶瓦，民居用藍灰石板瓦，立面加上暖色木框窗。地勢允許時配置噴泉、座椅、花圃與菜園。仍以 E 開門，走進室內後才揭開屋頂並顯示家具。

左下角的地表小地圖跟隨角色移動。迷霧沿走過的路線散開，地標圖示在接近實際位置後出現。M 大地圖延用戰役的探索規則。

以原生 Godot 操作測試杉灣驛及預設生成城鎮，驗證走路、E 開門、屋頂切換與夜間照明。無頭測試另驗證舊版村莊進出、世界地圖迷霧與地表戰鬥跨區。[整合驗證](AGENT_EXECUTION_LOG.md#2026-12-02-village-greens-and-local-exploration-map)

## 2026-12-02 — 三種聚落與連續地形

生成聚落分為三種。旅人驛站保留草地和泥土徑，河岸街村用暖色磚街並預留第二處小廣場，石板鎮有石板街和較明確的公共廣場。生成先檢查乾地與建地尺寸，再用 A* 將門前支路接到主要街道。磚石鋪面在聚落外圍逐漸接回原野道路。

屋頂和室內依同一個房屋投影外框繪製。苔瓦、石板瓦及紅陶瓦保留，河岸街村的窄建地增加雪松山牆屋頂。野外路肩保留草地紋理，河橋換成有欄杆和石端座的木橋，海岸增加乾沙、濕沙和淺水的過渡。

以固定種子驗證三類共七處聚落，對照實際屋頂和室內外框，測試 E 開門、入屋及人物碰撞跨橋。[原生實機截圖](../art/village-generation/README.md)與[驗證紀錄](AGENT_EXECUTION_LOG.md#2026-12-02-settlement-patterns-and-connected-terrain)

## 2026-12-02 — 多街區城鎮與房屋室內

聚落從鎮中心向鄰近乾地生成市集工坊區、民居區及公共庭院。生成依乾地與舊路選址，再安排街道、廣場與有明確用途的建物。同一座鎮跨區時保持鋪面接續，河道經過街口時由兩區共用橋面。鎮史、公告與建物用途皆有繁中及英文。

一般民居為 8×7 格，室內實際木地板為 6×5 格，受限地形仍保留至少 5×4 格的室內地板。木地板只繪製在進入的房屋牆內。新石砌和木構立面依屋頂及建物用途搭配，也與室內後牆使用相同材質。市集增加蔬菜、布匹及麵包攤。

以三組種子驗證城鎮規模變化、街區銜接及實際穿越；以原生輸入測試 E 開門、進屋、地板可見範圍及離開後關門。[實機圖與生成規則](../art/town-districts/README.md) · [整合紀錄](AGENT_EXECUTION_LOG.md#2026-12-02-multi-district-settlements-and-fitted-interiors)

## 2026-12-02 — 程序化城鎮實驗室第一階段

測試工坊加入可輸入種子的城鎮實驗室。先依地形建立主幹道、次要道路與巷弄的平面路網，再從封閉道路擷取街廓，切出地塊並生成建築足跡、臨街入口、共牆、房間和職業配置。同一套 32 像素格線支援環街鎮與雙院街鎮。實驗室有九個幾何圖層、種子輸入與全尺寸 PNG 匯出。

總覽收錄連續 24 組種子，每組有 5–13 個街廓及 9–25 棟建物。這批與另外 24 組含負值的種子都通過拓樸、地塊、碰撞、入口及確定性檢查。原生測試涵蓋工坊石碑、圖層切換、鍵盤種子輸入與可重現的全尺寸匯出。Linux 可直接啟動實驗室，從工坊進出後戰役存檔雜湊一致。城鎮美術與創造模式構件整合等待街廓評閱。[圖集與試玩方式](../art/procedural-town-phase1/README.md) · [研究文件](PROCEDURAL_TOWN_REDESIGN.zh-TW.md)

## 2026-12-02 — 程序化城鎮像素美術預覽

實驗室以每格 32 像素的原創素材組裝同一批種子的平面圖。屋脊、立面及共牆依建築足跡繪製，依街區與用途搭配石板瓦、赤陶瓦、木瓦、石砌與木構立面，以及交叉山牆、店面和塔樓。石板街、門前小徑、樹蔭、庭院與公共噴泉採用統一的配色。

實驗室預設開啟像素材質，可匯出 2560×2048 的完整 PNG。「進城漫遊」可用主角查看街道、外觀與雙語門牌，建物、水域及街道道具會阻擋移動。幾何檢視和戰役存檔仍可照常使用。[實機圖與試玩方式](../art/procedural-town-pixel/README.md) · [ImageGen 素材與提示詞](../../art-v3/procedural-town/README.md)

## 2026-12-02 — 多層城鎮立面與主角尺度

城鎮實驗室改用 12 組原創完整立面組裝二至三層街屋。石板折屋頂、赤陶交叉山牆、店鋪、工匠館和鐘樓各有輪廓。重新配置臨街窄地塊與後院，讓建築沿正面牆線落地。廣場加入三款鋪面和四組公共地景素材。

逐張標註門框，按主角約 39×25 像素的站姿校準。民居與店屋的門淨高約 45 像素，市政建築約 51 像素，門淨寬大於主角肩寬。漫遊時，建築、樹木與公共道具依落地位置和主角排序，走到後方時會自然遮擋。[實機圖與安裝](../art/crafted-town/README.md) · [美術來源與打包](../../art-v3/procedural-town/CRAFTED_TOWN.md)

## 2026-12-03 — 模組化奇幻城鎮建築

城鎮實驗室第 3 版加深、加寬地基。道路與地形允許時，公共建築可以使用 7 至 12 格寬、6 至 10 格深的平面。外觀按照地基拼接牆面、木構、轉角石、門框、凸窗、遮棚與屋頂。石鋪面沿連續區域過渡。

靠近門口按 E 可走入有家具的同一棟屋子，回到門口再按 E 會返回外側通路。24 組一般種子加 4 組整數邊界種子通過道路連通、占地重疊、入口可達性及可重現性檢查。已驗證原生工坊流程及 Linux 匯出啟動。[實機截圖、構件表與城鎮平面圖](../art/modular-town/README.md)

## 2026-12-03 — 程序化城鎮街景與美術審查

- 城鎮實驗室新增 30 件原創像素構件。各用途建築會依街面寬度與樓層組裝不同開間，分翼屋頂支援四坡頂、封閉山牆、老虎窗、鐘樓、鐘亭與煙囪。建築沿用 32 像素建造格線。
- 廣場新增與主角等比例的路燈、攤位、花台與座椅。噴泉環形鋪面保留淨空，泥石路肩沿街道連續鋪設。室內地板紋理跨格銜接，房間交界採用低矮收邊。側牆與南牆對齊室內邊界，倉房家具依用途擺放並檢查通路。
- 匯出完整俯視圖時會預留屋脊、鐘塔與樹冠所需的邊界。附種子 1010 的街景、門檻、室內及改版對照圖，另保留九座城鎮的實際生成圖、24 組幾何驗證與可獨立執行的 Linux 版本。[實機審查、比較圖與驗證](../art/town-streetcraft/README.md)

## 目前範圍與驗證界線

狀態文件記錄 Linux 原生戰役可玩至 Floor 0–5，並有自動化、固定狀態輔助、輸入、視覺、存檔及匯出測試。但尚未從新存檔以全人工方式玩到結局；五層驗收使用受控狀態。美術審查亦記錄歷史限制及特定機器觀察。詳見[STATUS.md](STATUS.md)與[INDEPENDENT_REVIEW.md](../art/INDEPENDENT_REVIEW.md)。
