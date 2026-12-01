# 創造模式建造素材

圖塊使用每格 32 × 32 像素的水平、垂直方格。地板沿格線拼接。屋用木牆以 32 × 64 像素圖塊共用一格占地。寬門使用 64 × 64 像素的正面圖塊或 32 × 96 像素的側面圖塊。樹木依樹根定位，樹冠可向上超出足跡。紋理與角色素材都適合最近鄰顯示。

| 素材 | 內容與接合方式 |
| --- | --- |
| 木材圍建 | 木牆和木欄各有 16 種四向鄰格組合，包含獨立柱、端點、直線、轉角、丁字與十字。木門有東西向、南北向和開關畫面。 |
| 鋪面 | 12 種地表，包含兩種木材與各自的橫縱方向、端木地板、石板、草地、土路、耕土、砂地與濕土。草地另有 4 × 4 格循環紋理。 |
| 種樹 | 樹苗、幼樹、成樹和樹樁使用各自的樹根錨點。JSON 列出尺寸、格數和底部中心座標。 |
| 挖池與引水 | 47 種有效鄰格組合，含孤立小池、內外角、島岸、水渠端點、直線與岔路。水岸透明處露出地表。水面有四格循環，可按世界座標平鋪，再使用同區域遮罩限制在水域內。 |

[拼接預覽](preview/construction-grid.png) 由實際出貨圖塊合成。左側展示木牆圈地和不同方向的木板，右側展示池塘、一格寬的引水渠、末端蓄水池及田地。這張圖是用來檢視素材拼接的樣圖。

- [建造圖集與座標](../../godot/Assets/Art/CreativeTown/Building/manifest.json)
- [樹木尺寸及錨點](../../godot/Assets/Art/CreativeTown/Plants/manifest.json)
- [水岸圖集與鄰格規則](../../godot/Assets/Art/CreativeTown/Water/manifest.json)

目前的鋪面、樹木及水面從內建 ImageGen 生產的[共用母圖](source/unified-kit-master.png)分割，並套用同一套木色、葉色與明暗階。[生成提示詞](source/unified-kit-master.prompt.txt)。木牆與木欄沿用地板的木色，岸線使用低對比的橄欖土邊，池塘與水渠保留方格轉角。草地以較小的像素草簇降低重複感。

```sh
python3 art-v3/creative-town/prepare_woodland.py
python3 art-v3/creative-town/prepare_woodland.py --check
python3 art-v3/creative-town/restyle_water_banks.py
python3 art-v3/creative-town/pack_building_tiles.py
python3 art-v3/creative-town/pack_building_tiles.py --check
python3 art-v3/creative-town/preview_tiles.py
```

## 實際試建

從標題畫面的「創造城鎮」進入。建造時可按住右鍵拖動畫面，也可用 WASD 移動。按住左鍵拖曳可連續鋪地或圍牆。切換拆除後，同樣按住左鍵拖曳即可連續拆除。用木牆圈出房間，留兩個相鄰的空格放寬木門，按 R 可轉向。已有的單格門按原占地載入。將滑鼠移進房間，按 F 或「鋪滿房間」。以選取的地板材質補齊未鋪的格子。已鋪好的不同地板保留原樣，地板在畫面上延伸至牆腳。

「室內家具」有木床、長凳、餐桌、椅子、收納箱、書架、矮櫃、工作檯、壁爐、地毯、提燈、盆栽。整個家具占地先鋪好地板即可擺放。按 Tab 切換探索後可用 WASD 行走，靠近木門按 E 開關。走進封閉房間，靠近鏡頭的前牆和同排木門會呈現 28% 不透明度。原本的牆角、木紋和碰撞都會保留。走出房間或切回建造時會恢復原本的不透明度。城鎮配置保存在獨立的 `user://creative-town.json`。

家具母圖由內建 ImageGen 製作，使用相同的方格俯瞰視角。家具以主角及 32 像素地格為共同尺度，木床、桌椅、提燈使用不同的原生尺寸。選單縮圖共用場景中的尺寸關係。[原圖](source/interior-furniture-master.png) · [提示詞](source/interior-furniture-master.prompt.txt) · [實機畫面](../../docs/art/qa_gameplay_screenshots/creative-town-furniture-scale.png)

## 建造資源

新城鎮的木材、石材和金幣各有 1,000,000，舊存檔會補上同樣的初始值。每張素材卡會顯示單格或單件費用。已鋪同樣材質的地格不會重複扣款。F 鋪滿房間會先確認資源足以負擔全部未鋪地格。拆除不退資源。道路直接鄰接木牆或木門時，畫面會將路面接到牆腳。留有一格空地時，草地會正常顯示。

## 農田與廣場

在「農田」鋪耕地或濕土，再選小麥或攀藤豆播種。作物在創造城鎮內依序經過幼苗、生長和成熟。用探索模式靠近成熟作物，按 E 採收。成長時間和累計收成保存在城鎮存檔中。

「庭園」新增花圃和漿果灌木。「廣場」可擺放有微光的路燈、有動態水花的噴泉，以及會自動接合直線、轉角和端點的石邊。三組原創來源由內建 ImageGen 生成，再以同一尺度去背、縮圖及設定錨點。[作物提示詞](source/outdoor-crops.prompt.txt) · [庭園與廣場提示詞](source/outdoor-decor.prompt.txt) · [石邊提示詞](source/outdoor-edging.prompt.txt) · [遊戲素材清單](../../godot/Assets/Art/CreativeTown/Outdoor/manifest.json) · [實機畫面](../../docs/art/qa_gameplay_screenshots/creative-town-plaza-and-farm.png)

## 門牌與住戶

1. 建造模式從「居所」選門牌並放在屋外。
2. 用木牆圍出房屋，把屋內所有房間及走廊鋪滿地板，並在同一個房間擺放木床和室內提燈。屋內隔間仍屬同一棟房屋。要讓住戶進出，請在通往臥室的路線裝上木門。
3. 用滑鼠在門牌上按住左鍵，拖到屋內任一格再放開。先連結房屋，再從門牌面板選擇住戶。每棟房屋使用一個門牌。日後可以點門牌，或在探索時靠近按 E 查看。
4. 城鎮時鐘到 20:00 後，住戶會走到門口、開門並在床上睡覺，06:00 後離開。門牌與住戶指派、城鎮時鐘都會隨城鎮存檔保存。

原創門牌由內建 ImageGen 生成，遊戲圖檔為 21 × 30 像素。[素材](../../godot/Assets/Art/CreativeTown/Outdoor/Decor/house_sign.png) · [生成提示詞](source/house-sign.prompt.txt) · [指派住戶](../../docs/art/qa_gameplay_screenshots/creative-town-resident-assignment.png) · [夜間睡眠](../../docs/art/qa_gameplay_screenshots/creative-town-resident-sleeping.png)

## 職業家具

從建造選單開啟「職業家具」。鐵匠、農夫、藥師、廚師、石匠和製圖師各有三件素材。左鍵放置前，先把家具會占用的一格或兩格全部鋪好地板。家具圖像的高度獨立於地面占格。高櫃和立架的腳座占一格，工作桌和工作站多占兩格，角色會依落地位置在前後遮擋。

兩張透明母圖由內建 ImageGen 生成，再以原生像素尺寸打包。執行 `python3 art-v3/creative-town/pack_profession_furniture.py --check` 可比對 18 件出貨素材。 [鐵匠、農夫和藥師母圖](source/profession-furniture-forge-farm-herbs.png) · [廚師、石匠和製圖師母圖](source/profession-furniture-kitchen-stone-maps.png) · [生成提示](source/profession-furniture.prompt.txt) · [遊戲出貨圖表](../../docs/art/qa_gameplay_screenshots/profession-furniture-sprite-sheet.png)
