# 同一個視角看完整棟房屋

這組截圖可以用來檢查兩件事。高低屋翼交會時，能否看出哪個屋脊較高、雨水會往哪裡流？站在門前時，第一眼看到的是整棟房子的形狀，還是密集的瓦縫？

## 在遊戲裡比較

執行 `./release/linux/PlayArchitectureStudy.sh`。往東走會依序經過共牆商鋪、紅瓦 L 型旅店和圍著中庭的工坊。WASD 或方向鍵移動，Tab 在同一位置切換量體與完整材質，E 進出門。Esc 回到測試工坊的城鎮實驗室，可選擇其他種子。一般生成城鎮與這條樣本街共用建築組裝器。戰役地表村莊使用另一套生成器。

### 旅店

兩張圖均從匯出遊戲擷取，腳下門檻對齊。人物和門扇可以當比例尺。左翼屋脊前後延伸，低側翼的屋面朝街道落下。瓦片的長軸隨屋脊轉向，兩翼的地面深度和垂直高度始終遵循同一視角。

![L 型旅店，前一版與這一版的同尺度實機畫面](inn-before-after.png)

### 工坊

從街上走進兩翼之間的中庭，可以看到後棟的正面，腳下的鋪面、兩側牆腳及遠端牆腳相互對齊。前後圖在原生解析度裁切，並保留遊戲角色。

![圍合中庭的工坊，前一版與這一版的同尺度實機畫面](workshop-before-after.png)

## 畫面如何生成

建築和碰撞保留 32 × 32 的邏輯格。投影將每格顯示為寬 32、深 22 像素，垂直高度依同一鏡頭的仰角換算。屋翼和門檻、室內和庭院、角色腳底及街道共用世界原點。每個屋面用自己的坡向鋪瓦，整片坡面取一個向光方向。煙囪與屋脊錯開，南向坡面可以有老虎窗，朝街的山牆可以有通風口。

屋瓦、牆面、地板、門窗和煙囪是 14 個獨立可重用的像素構件。每種屋瓦最多六色，灰泥、木牆、石牆與兩種地板各最多八色。牆面的大塊亮色保留材質差異，門窗的深色和檐下的陰影負責勾出輪廓。母圖與重製方式可在[素材目錄](../../../art-v3/procedural-town/README.md)查看。

[三種街面、量體與室內](reference-facades-3x3.png) · [20 個種子的全鎮圖](town-seeds-20.png) · [進出屋實測](reference.json) · [各鎮平面檢查](towns.json)

## Reproduce the captures

Run from the repository root after exporting the Linux game. Use a graphical session for the street photographs. The paired comparison tool also uses captures from the previous architecture release in `release/linux/town-study/reference/`.

```sh
./release/linux/PlayTownLab.sh --safe-windowed --fixed-fps 60 -- \
  --town-study-capture="$PWD/release/linux/town-daylight/reference"
./release/linux/PlayTownLab.sh --headless --fixed-fps 60 -- \
  --town-lab-batch --art --first=1001 --count=20 --out="$PWD/release/linux/town-daylight/towns"
python3 tools/build_town_daylight_comparisons.py
python3 tools/build_town_architecture_contact_sheets.py \
  --town-dir release/linux/town-daylight/towns --reference-dir release/linux/town-daylight/reference \
  --out-dir docs/art/town-daylight --label 'daylight architecture'
```
