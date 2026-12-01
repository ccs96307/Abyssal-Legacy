# Diablo II 地城生成：可借鏡的結構

## 結論

D2MOO 是 The Phrozen Keep 以《暗黑破壞神 II》1.10f 為基礎的第三方行為重建。重建程式先以關卡 ID 與起始種子初始化樓層，接著分別呼叫迷宮、預設地圖或野外生成器。以下以墓穴和洞穴使用的迷宮分支為主。各版本的細節仍要分別查證。[D2MOO 關卡生成入口](https://github.com/ThePhrozenKeep/D2MOO/blob/2d432281b95a7ebcb7d96b0ab35e984dbd1ffd08/source/D2Common/src/Drlg/DrlgDrlg.cpp#L561-L583)

## D2MOO 顯示的生成輪廓

`DRLGMAZE_GenerateLevel` 依關卡類型分流。迷宮類地城先建立起始房間，再依資料表中的房間目標數反覆抽取既有房間、抽方向，嘗試新增相鄰房間；例子包括 Act I 洞穴與墓穴。部分關卡會套用額外倍率。新增房間有方向、鄰接與重疊檢查，只接受符合連接條件的候選位置。房間擴張完成後，程式再依關卡需求選擇／替換入口、出口或特殊房間預設，並沿用相容方向的預設版型。

這些結論可直接對照 D2MOO 的 [迷宮生成與特殊預設處理](https://github.com/ThePhrozenKeep/D2MOO/blob/2d432281b95a7ebcb7d96b0ab35e984dbd1ffd08/source/D2Common/src/Drlg/DrlgMaze.cpp#L322-L410)、[起始房間、房數目標與相鄰擴張](https://github.com/ThePhrozenKeep/D2MOO/blob/2d432281b95a7ebcb7d96b0ab35e984dbd1ffd08/source/D2Common/src/Drlg/DrlgMaze.cpp#L498-L583)，以及[相鄰房間與基礎布局函式](https://github.com/ThePhrozenKeep/D2MOO/blob/2d432281b95a7ebcb7d96b0ab35e984dbd1ffd08/source/D2Common/src/Drlg/DrlgMaze.cpp#L947-L1071)。本文以「相鄰房間擴張」概括這段流程。

第一幕地下墓穴（Catacombs）是可直接對照的實例。第一層從四向相連的入口預設開始，再由既有房間往隨機方向擴張到目標房數。完成後換入通往下一層的房間，第二層另安排傳送點。這種安排讓起點和特殊房間具辨識度，同時使兩者之間的走法隨種子改變。[D2MOO Catacombs 分支](https://github.com/ThePhrozenKeep/D2MOO/blob/2d432281b95a7ebcb7d96b0ab35e984dbd1ffd08/source/D2Common/src/Drlg/DrlgMaze.cpp#L632-L681)

## 交叉參照：OpenDiablo2

[OpenDiablo2](https://github.com/OpenDiablo2/OpenDiablo2/tree/7f92c571bf04057a7fbdfb5d25a486f7d775e3c3) 是另一個獨立重實作，不能當成 D2MOO 的驗證或同源移植。檢視該固定提交的 [地圖生成目錄](https://github.com/OpenDiablo2/OpenDiablo2/tree/7f92c571bf04057a7fbdfb5d25a486f7d775e3c3/d2core/d2map/d2mapgen) 可見生成器與 Act I 野外生成檔；地城資料載入另有 [LevelMaze 記錄](https://github.com/OpenDiablo2/OpenDiablo2/tree/7f92c571bf04057a7fbdfb5d25a486f7d775e3c3/d2core/d2records)。因此這份參考只用來說明專案脈絡和資料分層，不拿它作為 D2 隨機地城演算法已完整實作的證據。

## Abyssal Legacy 的適用方式

舊版以固定 4×4 房間候選區建圖，並以種子決定四向連線。新版使用下方的相鄰房間擴張設計，舊存檔以生成版本重建原有布局。[DungeonWorld](../../godot/Scripts/DungeonWorld.cs)

1. 保留固定 spawn、出口、守護者與任務內容等遊戲合約；先建立 spawn 房間，再從已建房清單抽一房及四向方向，嘗試放置新房，直到達到每層可調目標數。
2. 用房間矩形及保留邊界檢查碰撞，並設定重試上限。候選耗盡時改走已知可生成的版型。
3. 在普通房間擴張後，將出口、Boss、寶箱等重要位置指派至符合距離與空間條件的房間。如有指定房型，預留位置或替換相容的房間。
4. 對同一世界／樓層／訪次種子維持穩定輸出，且不得破壞已保存的樓層快照、玩家位置、營地或墓碑持久性。

同一種子與生成版本應逐格一致，種子不同時應出現實際布局差異。所有房間應互不重疊且可到達，入口與出口之間必須有路，任務物件各出現一次。保留舊房間資料中的座標和生成版本，並在套用新生成器前回歸測試舊存檔、重入、營地、墓碑和小地圖。

## 房間模板與美術

本作的模板可以拆成可行走格、連接插槽、道具錨點和可換皮的圖層。每個入口插槽應記錄方向及通道寬度。兩端插槽相容時才相連，石拱覆蓋在接口上。樓梯是可互動的出口，柵門在邏輯上應由門的狀態控制，石柱和木桶則沿牆或避開主要路徑擺放。範例房型可包括雙口前廳、三岔墓室、可繞一圈的柱廊，以及帶寶箱的支路盡頭。

## 實作與驗證

新版樓層從入口往鄰接空間擴張，使用不同大小的轉折房、十字廳和側室。同一層可同時有寬闊的交戰空間、狹長通道和封閉的監牢。封閉區的地磚與牆面參與渲染，怪物、任務道具與寶箱會放在可到達的地形。第一層在正常戰役使用 48×48 石磚和原有的俯視攝影機。[素材與重建方式](../../art-v3/dungeon/catacomb/README.md)

每次從營地、傳送點或標題畫面進入未完成的地城時，換用新的訪次種子。已完成的樓層保留原本的生成版本和種子。有墓碑、營地或永久物件的舊存檔會在必要時找新布局上的可行走位置。
