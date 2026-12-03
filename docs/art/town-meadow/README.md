# 城鎮工坊 v9 · Town façades and wildflowers

[廣場實景 · Plaza](walk.webp) · [近景 · Close view](near.webp) · [四座城鎮的前後對照 · Four paired towns](seeds.webp) · [逐座紀錄 · Measurements](checks.csv)

在 Linux 試玩包解壓後執行以下指令。Z 切換遠近，WASD 行走，E 開門。把 1010 換成 1001、1007 或 1018 可重現對照圖中的其他城鎮。左欄是 v8，右欄是 v9。廣場實景保留原始像素，對照圖為縮圖。

```sh
./PlayTownLab.sh -- --seed=1010 --plaza
```

街屋按後排可見空間調整高度與屋坡，保留側邊相連的街廓。普通房屋採用鐘樓的雕樑、層疊石基與金屬收邊。草地上的野花可以穿行。鐘樓入口保留成對花箱。光影與戰役存檔未變。

## 遮擋的衡量與限制

逐像素檢查靜態全景的門面和外輪廓。同一批 40 組種子，門面遭遮擋由 147 個降到 0 個，房屋由 686 棟減為 597 棟。100 組樣本中，只有種子 7、8 的房屋外緣分別有 5、3 個像素被遮。此檢查無法判斷單棟建築自身構件是否自然，也不涵蓋每一格動畫。整體風格仍需目視評估。

## Reproduction and limits

From the extracted Linux bundle, use the command above to walk or the following to export a sample with per-building metrics. The comparison board is downsampled. Both plaza views are lossless game captures.

```sh
./PlayTownLab.sh --headless -- --town-lab-batch --art --first=1006 --count=5 --out=/tmp/town-review
```

The CSV pairs seeds 1–20 and 1001–1020 with v8 at e833cb2 using the same visibility measurement. The other 60 rows cover additional v9 seeds including signed integer extremes. Compare totals per town. Individual lots can change between versions.

The art audit counts exterior pixels with alpha at least 128 covered by a later building or prop, including tree crowns, in the static draw order. The gate region includes the frame. Any covered gate pixel or more than 1% coverage of an individual exterior fails the audit. This check runs during export audits and excludes self-occlusion, animated motion and the player. Across 1,447 buildings the largest measured coverage was 0.0151%. These samples do not guarantee every seed or establish visual approval.
