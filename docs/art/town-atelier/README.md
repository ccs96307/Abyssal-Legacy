# 街屋與廣場 · Streets and squares

2026-12-04 · Town Laboratory · 32 px grid · v9

[遊戲畫面 / Walk](walk.webp) · [1010 廣場 / Square](square.webp) · [3722 巷弄 / Lane](lane.webp) · [23009 屋坡 / Wings](wings.webp) · [完整種子表 / Audit](seeds.csv)

左舊右新。1010 左圖取自 v9 野花版，3722 取自本次修改前，23009 取自第三輪。左、右圖為同座標的引擎輸出。完整 PNG、驗證紀錄與三張總覽另存於本機 `release/linux/town-atelier/`。桌面版可在工坊輸入種子，按 E 進屋、Z 調整鏡頭。

## 逐輪檢查

| 比較 | 畫面中發現的問題 | 修正 |
|---|---|---|
| 16 個原始種子，第一輪 8 個 | 屋頂材質重複、樹林等距、廣場輪廓弱 | 連棟沿用主要共牆的瓦材，區分釉色。調整樹群、噴泉外圈石紋與巷道收邊 |
| 第二輪 17 個 | 門板平、旅店招牌擠掉窗、兩側攤面重複 | 保留拱門與金屬細節，依用途和淨寬選窗，分配招牌空間 |
| 第三輪 21 個 | 23009 複合屋坡截斷、2 樓層間留白、屋腳陰影過硬 | 重排橫翼屋脊，按坡度容納閣窗，補柱與高窗，陰影漸淡 |
| 37 個開發種子加 32 個新種子 | 480038 碼頭岸端只有中心點安全 | 檢查整個落腳範圍並嘗試另一方向，重跑全部 69 組 |

69 張完整城鎮全景與抽樣近景已檢視。942 棟房屋、1,926 間房與 19 座碼頭通過檢查。像素遮擋檢查只量測靜態全景的建築與入口，不能判斷同色連棟是否容易辨識。部分密集街區在遠景仍容易看成同一棟。此次沒有更動戰役存檔、房屋平面或動態照明。

## Reproduction

The left crops show the v9 meadow snapshot (1010), the prior revision (3722), and the third iteration (23009). The right crops show the same coordinates after the final pass. The gallery contains game renders. The 16 baseline plans retained their layout fingerprints. Static pixel checks do not measure perceived separation between attached houses or every animation frame.

Run from the repository after exporting Linux. Use a new absolute output directory. The last eight batches were unseen during initial tuning.

```bash
set -e
out=$(mktemp -d)
for first in 23009 1006 -84716 240608 3721 95584 2 65001 8820 \
             -551728 1016 21876 913016 560203 -2310 1420841 480035; do
    count=4
    if [ "$first" = 1006 ]; then count=5; fi
    XDG_DATA_HOME="$out/profile" ./release/linux/PlayTownLab.sh --headless -- \
        --town-lab-batch --art --first="$first" --count="$count" --out="$out/$first"
done
python3 tools/audit_town_art.py "$out" 69 > "$out/seeds.csv"
diff docs/art/town-atelier/seeds.csv "$out/seeds.csv"
```
