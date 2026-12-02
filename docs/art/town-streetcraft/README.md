# 城鎮街景美術實機審查

從 `release/linux/PlayTownLab.sh` 啟動，在實驗室輸入種子並選「進入城鎮」。WASD 移動，在門前按 E 進出，Esc 返回實驗室。預設種子是 1010。這個版本供工坊的程序化城鎮使用。戰役地表聚落使用原有的生成器。

[同種子街景前後對照](comparison.jpg) · [原尺寸街景](street.png) · [門口與主角](threshold.png) · [打開同一間屋子](interior.png) · [九個種子的完整構圖](seeds.jpg) · [本次新增構件](parts.png)

| 實機觀察 | 修改與複查 |
| --- | --- |
| 凹形建築的屋頂下露草，整片屋瓦轉成直條。 | 按佔地拆成可接合的屋翼，沿屋坡接合屋脊、斜脊與簷口。面向街道的山牆補上封板。依職能與可用寬度安放鐘亭、採光窗、橫向山牆或煙囪。 |
| 商店與住宅反覆使用同一對窗。左右側牆蓋住門窗收邊。 | 以八種獨立開間，加上原有單窗、門框、地基與棚架，分樓層組裝。門以生成的入口為中心。側牆先畫，街面與裝飾依序覆上。 |
| 燈、噴泉基座及臨街的人行空間缺乏尺度。 | 以主角身高校準燈與門，新噴泉鋪面留出環形空間。花台與座椅避開入口路徑，泥石路肩沿道路中心線延伸。 |
| 室內石板在格線上斷開，分房線像直立粗樑。 | 每一格從連續材質的對應位置取樣。房間交界降為地面接縫。東西側使用窄立柱，南牆從牆腳往上淡出。倉房依用途配置糧箱、置物架和工作櫃，每件實體家具放下後會重新檢查室內通路。 |
| 地圖北緣會裁去高屋頂和樹冠。 | PNG 依實際城鎮的構件範圍向外補足整格畫布。畫布邊緣延伸地表材質。人物、入口和道路仍共用世界座標。 |

## Verification

The workshop captures use the normal player, door and camera on seed 1010 at 1280 × 720. The previous capture comes from checkpoint `9e45a3e`. The gallery uses nine native exports, seeds 1009–1016 and 4103. Seed 4103 includes two linked courtyards. Together the nine towns contain 114 buildings. The renderer keeps one native pixel grid and extends the image bounds when artwork projects outside a study cell.

The 24-plan geometry audit covers seeds 4100–4123, including 274 buildings. All passed connectivity, footprint overlap, entrance routing, parcel and determinism checks. Seeds 4102 and 4119 flagged fewer than eight buildings. The nine visual exports include one more small plan at seed 1012. See [geometry results](geometry.json) and [render results](renders.json). Large roofs still use repeating tile courses at close range. Visual inspection covers these examples.

The source pack builds 30 native PNG components from four original ImageGen sheets. It preserves the scale of doors and windows, removes studio mattes from freestanding props, and packs each roof feature separately. Runtime images are in `godot/Assets/Art/ProceduralTown/Modular/`. The large source sheets and full-resolution seed exports are archived locally under `release/art/town-streetcraft/`.

```sh
python3 art-v3/procedural-town/pack_streetcraft.py \
  release/art/town-streetcraft/bays.png release/art/town-streetcraft/props.png \
  release/art/town-streetcraft/ground.png release/art/town-streetcraft/crowns.png
```
