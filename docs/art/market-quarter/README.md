# 市集街區 · Market quarter

從 `release/linux/PlayTownLab.sh` 啟動，輸入種子 **1010**，選「進城漫遊」。用 WASD 或方向鍵移動，門前按 E 進出，Esc 返回實驗室。這套建築組裝用於測試工坊的城鎮實驗室。戰役地表聚落有自己的渲染器。

[同種子、同鏡位的前後對照](comparison.jpg) · [原尺寸廣場](street.png) · [巷內店門與遮擋](shop-entrance.png) · [倉庫門前](warehouse.png) · [同一倉庫的室內](warehouse-interior.png) · [五個種子的俯視圖](towns.jpg)

## 從街上看得到的變化

- 當大地塊能沿承重牆分出足夠寬的相連空間時，生成器會把同一棟房子的平面拆成高主樓和一層側廂。兩個體量各有屋簷高度，斜屋面抬高到與主樓接合的位置。可走的室內和對外的門仍然來自同一份地塊資料。
- 每面外牆先鋪材料，再依樓層、用途、開間和門位安放花窗、木架、簷廊、凸窗及櫃台。共新增 26 件可重組構件和材質，包括六種屋面、六種牆面。側門的雨棚與燈朝向實際巷道。從前排建築後方接近店門時，屋頂會淡出，讓玩家看得到門階。
- 市集噴泉按廣場可用面積配置。環形鋪面、行道樹和花台為出入口留出通路。樹冠、路燈和噴泉在石板上投下各自外形的影子。漫遊時流水與池面反光會動。全圖 PNG 保存靜態構圖。

## Reproducing the review

The 1280 × 720 street photographs use the default laboratory seed 1010, the ordinary adventurer, and the existing walking camera. The left side of the comparison comes from checkpoint `e75916d`. The shop threshold and the warehouse doorway are separate locations. The five native overhead renders cover seeds 1009, 1010, 1011, 1012 and 4103, with 57 buildings between them. Seed 1012 has seven buildings, and 4103 has two linked courts. The gallery includes the full town framing, including open land. [Five render reports](renders.json)

The geometry audit covered 274 buildings on seeds 4100–4123. It checked street connectivity, entrances, parcels, building overlaps and deterministic regeneration. Seeds 4102 and 4119 raised the existing small-settlement review flag. In five towns the regression probe found 16 compound buildings. Their wings cover the planned floor exactly once and each retains one street entrance. The probe scans native alpha values under four directional lean-tos. The workshop test exercises a real doorway behind another building, the interior and return, seed browsing, PNG export, and campaign-save isolation. [Geometry audit](geometry.json)

The five source sheets (`master.png`, `joinery.png`, `roof-materials.png`, `wall-materials.png`, `side-passages.png`) are original ImageGen artwork. The local source archive and native render PNGs are under `release/art/market-quarter/`. The packed runtime PNGs, Godot imports, and packing script are versioned. With the five masters present, run the following command from the repository root.

```sh
python3 art-v3/procedural-town/pack_market_fronts.py release/art/market-quarter
```

Large roof planes still show repeating courses. Some streets open onto wide lawns, particularly southwest of the market in seed 1010. The art review covers the pictured seeds and views.
