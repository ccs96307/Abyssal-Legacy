# 建築樣本街 · Playable town architecture study

在 Linux 執行 `./release/linux/PlayArchitectureStudy.sh` 即可用原來的冒險者逛這條街。兩間窄面商店共用一面牆，紅瓦旅店的主樓高於門前側廂，木造工坊的兩翼圍出一處直接通向街道的石鋪中庭。WASD 或方向鍵移動，Tab 可在原地切換量體和材質，門前按 E 進屋，走回門邊按 E 出來。Esc 回實驗室後可切回生成城鎮，輸入種子再進城。

![同一鏡位比較商鋪、旅店與工坊的量體、完成外觀及室內](reference-facades-3x3.png)

## 先看比例與接合

| 街面 | 建築格與檢查方式 |
| --- | --- |
| 兩間商鋪 | 各寬 4 格、深 7 格。沿街走過兩扇獨立入口，可看見店面連續，而兩戶室內各自封閉。 |
| L 型旅店 | 外框 8 × 9 格，實際室內占 52 格。從側翼檐口往上可見主樓的窗；進門後可走進平面往後延伸的那一翼。 |
| U 型工坊 | 外框 10 × 10 格，兩翼及後棟占 80 格，前方留出 4 × 5 格中庭。主角可由街上先走進中庭，再回到左翼入口按 E。 |

每格為 32 原生像素。九張原始截圖使用實際遊戲視窗、相同角色與 1.25 倍漫遊鏡頭；每一列的三張使用同一鏡位。表中尺寸指建築占地。格外的排水屋簷、山牆與人物遮擋在外觀組裝時獨立計算。室內樓板、門、家具可用空間和碰撞取自同一棟建築的占地。

## 換種子檢查規則

固定街道用來看建築細節。一般城鎮根據道路與合法地塊挑選建築用途及可容納的平面。種子 **1003** 自然長出兩間 L 型旅店與一座 U 型工坊，**1013** 可以比較雙院街網，**1017** 則有 17 棟建築。二十個連續種子共生成 237 棟建築，單座城鎮有 8 至 17 棟，其中 157 棟至少有一面共牆。樣本中有 161 個矩形平面、35 個 L 型、23 個 U 型、18 個多室型；不同用途及地形可得到不同組合。[二十座城鎮對照圖](town-seeds-20.png) · [逐種子的平面及驗證結果](towns.json)

窄商鋪的長屋頂仍會重複瓦楞與天窗。這一批城鎮裡，19 座使用環街骨架，1 座使用雙院骨架。可用上述種子檢視相同規則如何隨地塊改變。這版的入口在測試工坊；戰役地表村落沿用既有生成器。

## 從研究到組裝

- 建築在占地上分成相連的翼，再從各翼牆高、檐口、方向與坡度生成每個像素的屋面高度。互相伸入的坡面取較高的一面，真正交會的折線才形成屋谷。此處實作的是適合正交建造格的平面與剖面規則。Kelly 與 Wonka 的原研究還能描述曲面和一般多邊形的擠出事件。[Kelly & Wonka，Interactive Architectural Modeling with Procedural Extrusions](https://twak.org/project/procex/)
- 道路提供臨街方向，地塊限制建築深度、側廂、開口和入口路線，窄地塊仍可接受矩形商鋪。地塊合法性、共牆與入口路線可在實驗室圖層分別檢查。[Vanegas et al.，Procedural Generation of Parcels in Urban Modeling](https://www.cs.purdue.edu/cgvlab/www/resources/papers/Vanegas-Eurographics-2012-Procedural_Generation_of_Parcels_in_Urban_Modeling.pdf) · [Watabou 的街坊、巷道與建築實驗](https://watabou.itch.io/medieval-fantasy-city-generator/devlog/34104/053-neighbourhoods-alleys-and-buildings)
- 門、窗台、雙扇工坊門及木山牆來自專案原創的透明構件母圖。打包工具裁切輪廓並縮到原生像素，材質、樓層與門窗則依用途和共牆方向裝配。可比對獨立像素素材經工具打包的工作流程。[本次母圖、提示詞與素材](../../../art-v3/procedural-town/README.md) · [OpenGFX2 素材建置說明](https://github.com/OpenTTD/OpenGFX2/blob/main/docs/building-opengfx2.md)

## Reproducing the evidence

From the repository root on Linux with the exported game present, the following commands reproduce the full-size PNGs and comparison sheets. The reference capture needs a graphical session. Its camera is locked for each set of three pictures, and the automated actor walks using the normal movement and interaction handlers. The capture places the actor at each starting porch. [Input and collision report](reference.json)

```sh
./release/linux/PlayTownLab.sh --headless --fixed-fps 60 -- \
  --town-lab-batch --art --first=1001 --count=20 --out="$PWD/release/linux/town-study/towns"
./release/linux/PlayTownLab.sh --safe-windowed --fixed-fps 60 -- \
  --town-study-capture="$PWD/release/linux/town-study/reference"
python3 tools/build_town_architecture_contact_sheets.py
```

The 20 overhead renders, nine full-resolution screenshots and both JSON reports are also under `release/linux/town-study/`. The game archive includes its native runtime, assets and launchers. The review image archive is separate. Each archive has a companion file recording its Git revision and a SHA-256 checksum.
