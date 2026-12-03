# 城鎮實驗室的街道與房屋

[圖 1–3 的山牆和共牆](structure.png) · [圖 4–6 的廣場、門和道路](square.png) · [20 座城鎮](town-seeds-20.png) · [主角與室內外比例](reference-facades-3x3.png)

對照圖左側是前版，右側是新版。兩邊都是 Linux 版匯出的同一處街景，保留原始像素。種子 1010 的畫布北側多了一列，裁圖時已補償這 22 像素。廣場用單株花樹、矮花台和座椅留出噴泉的視線。空間不足時省略配件，樹林的隨機配置保留在城外。

在專案根目錄直接試走噴泉與工坊所在的城鎮。靠近門按 E，按 Esc 回到實驗室。

```bash
./release/linux/PlayTownLab.sh -- --seed=1012 --walk
```

## Reproducing the inspection

The lab leaves campaign generation and saves unchanged. The [layout report](towns.json) checks the plan, while the [input replay](reference.json) tests the reference street. Neither measures artistic quality. The six comparison crops use the previous Linux exports in `release/linux/town-daylight/towns` and the current ones in `release/linux/town-civic/towns`.

```bash
./release/linux/PlayTownLab.sh --headless -- --town-lab-batch --art --first=1001 --count=20 --out="$PWD/release/linux/town-civic/towns"
python3 tools/build_town_civic_comparison.py
```
