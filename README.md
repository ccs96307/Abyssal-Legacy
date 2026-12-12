# Abyssal Legacy · 深淵傳承

A bilingual pixel-art action RPG for Linux, built with Godot 4.7.2 .NET and C#. Begin at Larkspur Camp, explore the seamless surface, and descend through five dungeon floors. The campaign carries the same character, equipment, backpack, and save across the surface and dungeons.

《深淵傳承》是支援繁體中文與英文的像素動作 RPG。從飛燕草營地沿東側小徑探索地表，或在營地東側石階按 **E** 進入地城。角色、裝備、背包與戰役進度會隨你往返地表和地城。

## 試玩與建置 · Play and build

先依 [建置指南](BUILD.md) 準備 Linux x86_64 的 Godot 4.7.2 .NET、.NET 10 SDK 和 Python 3／Pillow。一般開發可直接啟動原生遊戲。匯出需要 Godot 的 Linux 匯出模板。

Set up the Linux x86_64 toolchain in the [build guide](BUILD.md). Run the first pair of commands for local development, or the second pair to export and launch the desktop build.

```sh
./tools/build.sh
./tools/run-game.sh

./tools/export-linux.sh
./release/linux/PlayCampaign.sh
```

可用 `./release/linux/PlayTownRuins.sh` 直接進入廢墟廣場。按 Esc 切換城鎮狀態與魔物攻入方向。[瓦面破損對照 · Roof damage](docs/art/town-roof-damage/README.md) · [襲擊與重建 · Town ruins and repairs](docs/art/town-aftermath/README.md)

試玩程序化城鎮可執行 `./release/linux/PlayTownLab.sh`。輸入種子後選「進入城鎮」，WASD 行走，E 進出房屋。The town laboratory opens seed 1010 by default. [城鎮美術與 69 組種子對照 · Street art review](docs/art/town-atelier/README.md) · [第 9 版街屋與野花 · Town façades and wildflowers](docs/art/town-meadow/README.md) · [第 8 版鐘樓廣場與庭園 · Civic square and gardens](docs/art/town-square/README.md) · [第 7 版巷道與港口 · Alleys and piers](docs/art/town-harbor/README.md) · [第 6 版城鎮審查與試玩 · Town audit and gallery](docs/art/town-audit/README.md)

[南向街屋、環境動畫與效能實測 · Town animation and benchmark](docs/art/town-motion/README.md)

[城鎮廣場與房屋的六處實機對照 · Civic streets and facades](docs/art/town-civic/README.md)

直接試走建築樣本街可執行 `./release/linux/PlayArchitectureStudy.sh`。按 Tab 在像素材質與建築量體之間切換，走到門前按 E 進出。 [日光下的建築與同尺度前後對照 · Daylight architecture](docs/art/town-daylight/README.md) · [前版建築研究 · Earlier study](docs/art/town-architecture-study/README.md)

若全螢幕啟動時看不到視窗，可用 `./release/linux/PlayCampaign.sh --safe-windowed`。Use the same option to start the exported game in windowed mode.

進入「繼續」時會在原本的戰役存檔裡重新生成地表，角色、背包與地下城進度會延續。開發者世界地圖上方可查看本次地表種子。

Continue rerolls the surface in the existing autosave and retains the character, backpack, and dungeon progress. The developer atlas header shows the current surface seed.

## 操作 · Controls

| 操作 / Action | 按鍵 / Input |
| --- | --- |
| 移動、跑步 / Move and run | WASD, Shift (hold), R (toggle) |
| 揮擊、舉盾、翻滾 / Attack, guard, dodge | 左鍵 / Left click, 右鍵（需裝盾） / Right click with shield, Space |
| 互動與拾取 / Interact and pick up loot | E；走過道具 / Walk over loot |
| 喝治療藥水、屬性與背包 / Drink a healing potion, attributes, backpack | Q, I, B |
| 推進六小時 / Advance six hours | N |
| 地圖 / Maps | M 開啟地圖 / Open map, Tab 切換小地圖範圍 / Change minimap scope |
| 暫停與營地日夜 / Pause and camp lighting | Esc, N |

- **測試工坊 / Test Workshop** 從齒輪設定進入，試打敵人、測試場景互動、比較裝備和職業 NPC。Open it from Settings to test encounters, props, gear, and the NPC gallery.
- **LPC 角色試玩室 / LPC Character Trials** 從標題畫面或遊戲設定第一列直達。靠近模特兒按 **E** 切換操控角色。Open from the title or the first row in Settings, then press **E** at a display. [角色配方與素材流程 / Character recipes and art workflow](art-v3/third-party/lpc-workshop/README.md)
- **營地散步 / Camp Preview** 匯出後執行 `./release/linux/VisitCamp.sh`，可用暫時角色探索營地與地表。The preview uses a temporary character and preserves your campaign save.

## 專案與開發紀錄 · Project and development

- [Godot 專案 / Godot project](godot/project.godot)
- [建置、測試及匯出 / Build, test, and export](BUILD.md)
- [繁體中文開發日誌](docs/development/CHANGELOG.zh-TW.md) · [English development log](docs/development/CHANGELOG.en.md)
- [美術方向 / Art direction](docs/art/ART_BIBLE.md) · [素材清單 / Asset manifest](docs/art/ASSET_MANIFEST.md)
- [開發規則 / Development rules](AGENTS.md)

提交前更新兩份開發日誌，讓程式、遊戲需要的素材和紀錄隨同一次提交還原。Git 包含可建置的專案檔與必要素材。大型母檔、發布包和備份另行封存，並標記對應的提交。

Update both development logs in the same Git commit as each verified change. The repository contains the buildable project and required assets. Large masters, release packages, and backups can be archived separately with their matching commit ID.
