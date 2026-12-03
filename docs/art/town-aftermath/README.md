# 城鎮工坊 · 襲擊與重建

[種子 1010 四階段](stages.webp) · [四座廢墟](seeds.webp) · [漫遊實景](Ruined.webp) · [重建實景](Rebuilding.webp) · [逐座檢查](checks.csv)

在專案目錄執行 `./release/linux/PlayTownRuins.sh`，或在 Linux 獨立包解壓後執行 `./PlayTownRuins.sh`。預設從 1010 的廢墟廣場出發。Esc 返回工坊，頂部選單可換情境與攻入方向。可匯出完整像素圖或再次進城。幾何圖與量體維持原貌，方便核對地塊。

## 規則與範圍

同一種子固定街廓、房屋編號、入口、碼頭與內部格局。攻勢從選定的一側往城內遞減，房屋各有固定的耐受差異，鐘樓有額外保護。修復優先從背向攻勢的一側開始。破城後修復和全毀後重建是兩種不同的情境。

仍站立的破損房屋可以進入，內裝暫時維持原樣。施工與倒塌的建築封閉，地基本身仍阻擋移動。街道碎石不擋路。全毀時保留鐘面、部分山牆和瓦片，碼頭與水域不受損。這是可切換的外觀預覽，沒有即時攻城、修復計時、氣象、災害或戰役存檔變更。

## Reproduce

```sh
./PlayTownRuins.sh --seed=1018
./PlayTownLab.sh -- --seed=1010 --plaza --state=siege --from=west
./PlayTownLab.sh --headless -- --town-lab-batch --audit-damage --art --state=rebuild --from=east --first=1001 --count=20 --out=/tmp/east-rebuild
```

Use separate batch output folders per scenario. Interactive exports include the scenario and direction. Geometry stays at version 9. TownAftermath consumes the existing layout, assault and repair indices from 0 to 100 and a compass direction. It calculates each building's damage and closure independently of rendering. The snapshots are reversible and do not simulate elapsed time or write to the campaign save.

| CLI | 情境 | Assault | Repair |
|---|---|---:|---:|
| intact | 完好 | 0 | 0 |
| raid | 邊區受襲 | 32 | 0 |
| siege | 魔物破城 | 55 | 0 |
| mend | 破城後修復 | 55 | 47 |
| ruin | 全城廢墟 | 100 | 0 |
| rebuild | 廢墟重建 | 100 | 48 |
| restore | 修復尾聲 | 100 | 70 |

Damage under 25 leaves a house visually sound. At 25–74 it shows exposed rafters or active repairs. At 75 and above its walls collapse. Ruins and construction sites remain solid, with closed entrances. At repair index 100 the original town returns. Use intact for this endpoint in the UI.

## Evidence

Tested all four directions on 320 seeds, including both signed integer limits. Checked 20 seeds each for siege, ruin and reconstruction, plus the other four scenarios for 1010. CSV rows record the original geometry fingerprints. Intact 1010 matches the v9 PNG byte for byte. X11 input replay covered closed thresholds and entry after restoration. The comparison panels are resized. The two walking views retain native pixels. These checks do not certify every seed or aesthetic quality.
