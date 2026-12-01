# Abyssal Legacy · 深淵傳承

The formal game target is a native Godot 4.7.2 .NET / C# desktop project under `godot/`. The earlier HTML/Canvas implementation at the repository root is preserved as a historical prototype; it is not the product build.

- Product directive: [`MVP_SPEC.md`](MVP_SPEC.md)
- Current native project: [`godot/project.godot`](godot/project.godot)
- Art direction and manifest: [`docs/art/ART_BIBLE.md`](docs/art/ART_BIBLE.md), [`docs/art/ASSET_MANIFEST.md`](docs/art/ASSET_MANIFEST.md)
- Current status: [`docs/development/STATUS.md`](docs/development/STATUS.md)
- Development history: [English](docs/development/CHANGELOG.en.md) · [繁體中文](docs/development/CHANGELOG.zh-TW.md)

The project uses project-scoped Godot and .NET tools in ignored `tools/`. See [`BUILD.md`](BUILD.md) for build, run, test and export commands. The playable Linux x86_64 build is in `release/linux/`. Current gameplay includes a bilingual interface, free movement on a 48px tile-built randomized four-way dungeon, fog minimap, RPG Maker-format player walk/attack charsets, enemy combat feedback and attacks, touch pickup, and a right-side equipment/backpack panel.

## 開始試玩

Linux x86_64 版可執行 `./release/linux/PlayCampaign.sh` 開始或繼續冒險。營地和地下城共用角色與背包。初次進入時輸入冒險者的名字，從飛燕草營地向右走到藍旗旁的石階，按 E 進入第一層。走過地上的行旅鎖甲就會拾取，再按 B 打開右側背包，把鎖甲拖到身體裝備欄。第一至四層的泉水與聖物龕只能擇一使用。泉水回復生命並送一瓶藥，聖物龕可用生命交換迴聲之牙。

| 操作 | 按鍵 |
| --- | --- |
| 移動、跑步、朝游標揮擊、舉盾、翻滾 | WASD、R（或按住 Shift）、滑鼠左鍵、裝盾後按住右鍵、空白鍵 |
| 拾取地上的物品、與場景互動 | 走過物品、E |
| 喝藥、查看屬性、開背包、切換地圖 | 1–4、I、B、Tab |
| 紮營、查看編年史、暫停、靜音 | C、J、Esc、M |
| 營地切換白晝與夜晚 | N |

主選單與冒險中都能切換繁體中文及英文。下次啟動可從「繼續」返回同一個世界。

若啟動時全螢幕視窗沒有出現，可用 `./release/linux/PlayCampaign.sh --safe-windowed` 以視窗模式開啟本次遊戲，之後仍可在設定中切換顯示模式。

### 測試工坊

主選單與戰役內都可從「設定」選擇「傳送到測試工坊」。北側有敵人戰鬥門，每扇門旁都有待機展示，靠近門按 E 即可開戰。南側的互動展區可檢查寶箱、泉水、復甦祭壇、伏擊等場景，花叢可用劍斬斷。可在設定重置展品、重開目前的戰鬥，或返回進入工坊前的位置。已有角色時，工坊會帶入他的等級與已裝備物品，另配測試用背包與金幣。工坊內的死亡、掉落與消耗只在當次測試生效。


### 飛燕草營地

`./release/linux/VisitCamp.sh` 可直接進營地散步。這次造訪使用獨立的暫時角色；到東側階梯按 E 便回到標題，原有旅程留在原本的位置。已有存檔時，標題畫面的「營地散步」也是同一個入口。營地使用 48 像素地圖格，角色沿實際方向自由移動。站在叉路口能看到風掠過橘色帳布、樹冠、藍旗、晾衣與花叢，兩隻蝶在花朵之間起落。Tab 可查看營地地圖。
