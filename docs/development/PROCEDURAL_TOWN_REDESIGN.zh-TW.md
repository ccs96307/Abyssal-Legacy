# 程序化城鎮重設計研究與方案

第一階段幾何實驗室已開放評閱。

範圍：俯視角像素遊戲、Godot 4 .NET / C#、32 px 建造格線。

## 目標與設計原則

目前的核心問題是生成順序錯誤：先放置許多相似房屋，再補道路和裝飾，結果像散落的矩形房屋。新流程採用 **道路 → 街區 → 地塊 → 建築**，由城鎮空間結構決定建築的位置與用途。生成品質先以幾何平面圖驗收；未經人工確認街區結構，不進入完整建築美術組裝。

城鎮需要呈現主次道路、街區、內院、巷弄、廣場、功能分區及不同輪廓。密度從中心向外遞減。建築入口必須通到道路。接入地表時，地形、道路、建築和持久化資料使用同一套世界座標。

## 第一階段實作

| 階段 | 目前輸出 |
|---|---|
| 1–2 地形分析與中心 | 80×64 格、每格 32 像素。種子決定海岸與地形成本，依周邊可建地與成本選擇中心。 |
| 3–5 路網、平面圖與街廓 | 先生成地形成本引導的主幹道、次路與巷弄。切分交點與重疊線段，依半邊走訪擷取封閉街廓。 |
| 6–7 功能分區與地塊 | 依距離中心與方位安排市政、商業、住宅、工匠、廣場及外圍。街廓扣除道路保留範圍和水域之後，再切成連通地塊，保留臨街公共廣場。 |
| 8–9 足跡與建築構件資料 | 用 32 像素格線做矩形、L 型、U 型、多室足跡，輸出入口、碰撞輪廓與共牆標記。 |
| 10–11 室內與 NPC | 產生房間範圍、用途與建物對應職業。家具、居民生成及 Creative Town 場景接線排入後續階段。 |
| 12 驗證與渲染 | 九個可切換的純色圖層及 2560×2048 PNG。批次比對相同種子的幾何雜湊、不同種子的配置，以及道路、地塊、建築與入口的合法性。 |

道路採用受地形成本約束的路徑搜尋與平面圖分面。研究表中的完整張量場、OBB 切分和 straight skeleton 是後續選項。目前城鎮地形和建物只在實驗室載入，戰役繼續用既有生成器與存檔格式。評閱用的 [24 張平面圖與驗證報告](../art/procedural-town-phase1/README.md) 由同一套原生生成器輸出。

## 研究方法比較

| 方法 | 核心做法 | 優點 | 對本專案的限制 | 採用方式 |
|---|---|---|---|---|
| [Procedural Modeling of Cities (2001)](https://people.eecs.berkeley.edu/~sequin/CS285/PAPERS/Parish_Muller01.pdf) | 以 L-system / 規則生長街道，受全域目標和局部條件約束，再由街道圍出的區域產生地塊與建築。 | 生成速度快；街道可有層級與整體方向；把道路和建築放入連續流程。 | 規則若過於簡單，會生出重複的平行街道或格網；原研究偏大型城市及 3D，不直接解決遊戲通行和 32 px 對齊。 | 參考「規則生長道路」概念，建立主幹道、次道、巷道三層，但所有道路最後需平面化並驗證。 |
| [Interactive Procedural Street Modeling (2008)](https://peterwonka.net/Publications/pdfs/2008.SG.Chen.InteractiveProceduralStreetModeling.pdf) | 使用可編輯的方向場／張量場，沿場追蹤道路流線，結合地形和使用者控制，生成大範圍街道網。 | 可形成彎曲、匯聚、分散的道路組織；比硬編碼格網自然；支援地形引導與互動調整。 | 真正的場線追蹤、交叉處合併及道路清理較複雜；本作需可預測的可走性與 seed 穩定，完整張量編輯器超出第一階段必要範圍。 | 先採低成本方向場：地形坡度／水域成本加中心吸引與既有道路端點；生成主路時以方向場提供偏向，之後以穩定圖算法修正交點。 |
| [Procedural Modeling of Buildings (2006)](https://doi.org/10.1145/1141911.1141931) | CGA shape grammar 將抽象建築形狀依規則拆解成牆、樓層、屋頂等構件。 | 建築可有風格一致性、規則可重用，適合模組化組裝和大量變體。 | 它解決的是建築形體，不會替城鎮規劃街道、街區或地塊；若提早使用只會把錯誤佈局裝飾得更漂亮。 | 留在第二階段；地塊先輸出尺寸、朝向、用途和入口，之後交給建築文法組裝。 |
| Tensor Field Road Generation | 在平面每點配置偏好道路方向的二階對稱張量，追蹤其主方向生成路線；方向可由中心、地形或手繪線索組合。 | 能自然混合放射、平行、格網和彎曲道路；很適合把地形及城鎮中心意圖編碼成道路趨勢。 | 不保證得到乾淨的平面圖；流線可能過密、死路或相交未合併；張量場不是完整城鎮生成器。 | 作為主幹路的「方向提示」而非唯一生成方法。第一階段可用格點方向場近似，確保實作可除錯。 |
| Planar Graph Face Extraction（平面嵌入／半邊結構） | 將道路化為不交叉的平面圖；建立頂點、雙向半邊、面關聯，沿半邊繞行以列舉封閉街區。DCEL/half-edge 是常用表示法。 | 街區由道路拓樸直接推導；可檢查封閉面、相鄰街區、入口接路；拓樸可以確定性保存。 | 要正確處理共線、近重合交點、外部無界面和自交；量化到 32 px 時需明確的吸附與退化規則。 | 必採。以整數像素／建造格座標做道路交點分割和半邊面遍歷；剔除外部面及面積過小退化區。 |
| Recursive Parcel Subdivision（遞迴地塊切分） | 對街區多邊形依面積、長寬、道路接觸等規則，遞迴切成有入口的地塊。Vanegas 等人的 OBB 空間分割研究可作依據。 | 簡單、快速、容易限制地塊尺寸；與街區面直接銜接；適合大量 seed。 | 純二分容易產生同質矩形、鋸齒窄地塊或無道路入口；不應把每個地塊都切成相同長方形。 | 採「道路邊界先切臨街地塊，再對剩餘街區內部做受限 OBB／遞迴切分」，加入寬度、面積、臨街長度與方向變化限制；保留內院或公共空地。 |
| Straight Skeleton（直線骨架） | 多邊形邊界以等速向內偏移，邊事件相遇後形成骨架樹；可描述屋頂脊線、等距內縮或地塊分帶。 | 保留直線邊界；適合從建築足跡推導屋頂、退縮和邊界層次。 | 對街道網和街區分面不是必要工具；凹多邊形退化、拓樸事件處理增加成本。 | 第一階段不採用。未來可用於建築屋頂脊線或地塊退縮，不拿它取代道路/地塊生成。 |
| Shape Grammar / CGA | 以有條件的形狀重寫規則，將 footprint 逐步拆成建築構件；CGA 是建築語法的一種形式。 | 可按地塊型別、職業或城鎮風格產生一致但不完全相同的建築。 | 規則庫與美術模組量大；與街道拓樸無關；目前直接使用會遮掩城市佈局問題。 | 第二階段建築組裝採用；第一階段僅輸出簡單顏色 footprint，不使用正式屋頂/牆面素材。 |

### 研究取捨

推薦混合方案：**低複雜度方向場 + 分層道路生長 + 平面圖交點整理 + 半邊街區抽取 + 適應式地塊切分**。這比完整 tensor-field 編輯器更符合 C# / Godot 的迭代成本；又比單純隨機放房子、規則格網或單獨 L-system 更能保障空間結構與可通行性。道路方向場提供「城鎮如何順地形」的偏好，拓樸和整數格線負責可重現、無交叉、可驗證。

參考補充：[Procedural Generation of Parcels in Urban Modeling (Vanegas et al., 2012)](https://www.cs.purdue.edu/cgvlab/www/resources/papers/Vanegas-Eurographics-2012-Procedural_Generation_of_Parcels_in_Urban_Modeling.pdf) 將街區以適應式空間分割成地塊，並討論 OBB 分割與臨街可達性；[A Novel Type of Skeleton for Polygons (Aichholzer et al., 1995)](https://www.jucs.org/jucs_1_12/a_novel_type_of/Aichholzer_O.pdf) 說明 straight skeleton 的多邊形內部骨架特性。這些補充用於方法邊界，不取代上述指定研究。

## 推薦生成流程

所有幾何運算使用穩定 seed 與量化整數座標。32 px 是建造/渲染基準，不代表道路只能沿格線筆直；路線可在格點圖上走曲線，最後道路寬度、建築 footprint 和碰撞皆以整數像素或固定子格量化。每個階段保留輸入、輸出和診斷資訊。

1. **Terrain Analysis**：讀取地表高度、水域、坡度、地貌區、既有世界道路與禁建區，轉成通行成本和可建遮罩；不可讓陸路穿過海洋或不可通行陡坡。
2. **Settlement Center Selection**：按地形可達性、河流/港口/資源、現有道路、世界勢力需求選中心與一至數個次中心；保存中心原因以便除錯。
3. **Hierarchical Road Network Generation**：先連接地圖接入點、中心、廣場/市場等重要節點生成主幹道；再長出連接住宅/工匠分區的次路；最後生成短巷和內院入口。邊長、曲率、坡度與道路密度均有上限/下限。
4. **Planar Road Graph Construction**：以整數格點吸附交會點；所有線段在相交處切分成圖邊，合併近重頂點、移除極短邊並明確處理橋樑/隧道層級。不同高度跨越不形成平面交點。
5. **Block Extraction**：建立 half-edge/DCEL；依頂點周圍邊的角度排序設定 next/previous，繞行每個有向半邊列舉面；剔除外部面、細長退化面、道路保護區及無效環。
6. **District Assignment**：以中心、主路、河岸/地形、街區面積、噪音/污染等成本將面分配為廣場/市政、商業、住宅、工匠、外圍。中心高密度，沿主路商業，工匠朝外圍或資源側，住宅形成較安靜的內街。
7. **Parcel Subdivision**：優先從可建街區邊界取得具有道路 frontage 的地塊；不足大面積街區再遞迴 OBB 分割。控制地塊面積、短邊長度、形狀比、入口 frontage、內院比例；允許不規則地塊和共用庭院，避免每個街區都切成相同格子。
8. **Building Footprint Generation**：階段一只產生純色矩形/L/U/多房間 footprint 幾何，按用途和地塊大小選型；檢查建築邊界距道路/地塊界、相鄰建築、內院、入口朝向。入口落在 footprint 臨街邊上，接到可通行道路。
9. **Interior and Furniture Generation**：第二階段才依房屋尺度及功能生成房間、門、牆體、家具。沿用 Creative Town 現有房間辨識、牆、門、家具及遮擋系統，並為房屋外觀和室內建立同一 footprint 對應，避免進門後房間突然變大或地板露出。
10. **NPC and Profession Assignment**：第二階段依 district 和建築用途安置居民/職業；NPC 房屋、工作場所、道路入口都必須可達並寫入世界持久化資料。
11. **Validation and Rendering**：第一階段呈現可切換純色圖層；產生種子總覽與自動驗證報告。只有用戶確認平面結構後才進入模組化建築和完整美術。

### 第一階段幾何配置建議

- 以城鎮中心為局部原點，初期測試範圍約 80×80 至 128×128 個 32 px 建造格；依當前地形/相鄰城鎮調整，不把城鎮限制成固定正方形。
- 先以道路寬度、區塊面積與街區密度參數化：主路約 3–4 格寬、次路 2 格、巷道 1 格；街區可約 8–24 格邊長，實際由 seed 和地形調整。這些是幾何測試初值，不是已驗收的美術尺寸。
- 廣場是道路網和功能分區的節點面，而非最後額外塞入的裝飾；例如中心廣場接市場、行政/公共建築和放射/環狀次路。
- 城鎮外輪廓由河岸、坡地、海岸、城牆/道路入口約束，不使用固定矩形邊界。以平滑距離場或曲線邊界控制建成區收束，避免棋盤邊界。

## Godot 4 .NET / C# 實作形狀

採用純 C# 的確定性生成核心，避免生成結果依賴 SceneTree 節點建立順序、幀率或 Godot 全域 RNG。`TownSeed` 初始化多條可重現子序列（道路、街區、地塊、分區），每一階段只讀上一階段不可變輸出。

建議核心資料：`TownTerrainCostMap`、`RoadNode`、`RoadEdge`、`TownBlock`、`Parcel`、`BuildingFootprint`、`TownDistrict`。座標用整數建造格或固定 1/4 格整數，幾何交點與 edge split 使用固定 epsilon/整數有理數策略；渲染時轉為 `Vector2`。生成器只產生資料，Godot Node2D 負責分層繪製、碰撞及 UI。

Road graph 可用 dictionary/list adjacency；面提取用 half-edge 結構，以整數頂點 ID 和固定順/逆時針角度排序；地塊剪裁優先限制為簡單多邊形，必要時再引入專用多邊形庫。第一階段不要在 `_Process` 每幀重建，seed/參數改變或按下重新生成才計算。

## Procedural Town Laboratory

測試工坊需提供 seed 輸入、Generate/Regenerate、seed 清單快速瀏覽、圖層切換與俯視圖匯出。獨立圖層至少為：Terrain、Road Graph、Blocks、Parcels、Districts、Building Footprints、Entrances、Collision、Final Render。碰撞層應以可走/阻擋色塊表達，不依賴最終素材。

最低交付是 **20 組不同 seed 的幾何平面圖**。每張圖使用同一畫布比例、圖例、seed 和診斷指標，另提供 contact sheet，人工比較可讀性、變化度、建築密度、道路邏輯及城鎮故事感。單一漂亮 seed 不代表生成器合格。

## 自動驗證與驗收門檻

每個 seed 執行下列檢查並輸出機器可讀報告：

1. **連通性**：所有主要道路節點與必要出入口屬於同一可達分量；孤立巷道/孤立街區列出；城市至少有一條從外部入口到中心公共區的路徑。
2. **道路幾何**：平面層道路交點已切分並共享頂點；沒有未處理交叉、零長邊或小於設定下限的邊；水域/禁建區只可由明確橋樑/隧道跨越。
3. **街區合法性**：半邊遍歷閉合；外部面唯一；面積、周長和形狀比在界限內；無自交環、重複面或道路以外的開口縫隙。
4. **地塊合法性**：每 parcel 位於一個 block 內，不互相重疊，面積/寬度達最低值；除明確公共地塊外都具有道路 frontage。
5. **建築合法性**：footprint 位於地塊內，不重疊道路或其他建築；入口端點位於 footprint 邊界且到道路網的路徑可達。
6. **種子確定性**：相同 seed、版本和參數序列化輸出相同；更換 seed 有空間結構差異；資料檔含 generator version，便於舊世界存檔相容與版本遷移。
7. **分區與密度**：中心區建築/地塊密度高於外圍；每類有最低比例/最低數量；各分區連續性與主路關係符合規則，避免把用途隨機撒成斑點。
8. **20-seed 批次**：所有 seed 有 summary 指標（道路總長、街區數、地塊數、footprint 數、有效率、連通分量、重疊數、平均 frontage）；每次生成不得以美術裝飾掩蓋結構缺陷。

程式驗證通過只表示拓樸和幾何條件成立，不表示城鎮美術品質驗收通過。第一階段的接受點必須是使用者檢視 20 組平面圖後認可街區生成特徵；獲得確認後才進入第二階段建築模組、美術與室內整合。

## 階段與持久化

- **Phase 1 — 結構實驗**：地形成本、道路分層、平面圖、block/parcel/district/footprint 純色圖層、Laboratory、20 seeds、驗證報告及俯視圖匯出。沒有正式房屋美術。
- **Phase 2 — 模組化建築**：只在平面圖品質確認後，接入既有 Creative Town 的牆、門、房間辨識、遮擋與家具系統；CGA/shape grammar 用於有限且統一的建築家族。
- **Phase 3 — 世界整合**：接入地表地形、國家/城鎮持久化、居民職業/房屋歸屬、出入口和玩家通行。保留現有舊存檔欄位並以 generator version 做遷移；已探索城鎮以 seed + 版本保存，不重置使用者建立內容。
- **每階段交付**：更新中英文 CHANGELOG、建立 Git checkpoint、輸出可獨立啟動的 Linux 版本。不得把本研究文件或自動化測試當作已完成遊戲交付。

## 參考文獻（原始研究）

1. Parish, Y. I. H. & Müller, P. (2001). *Procedural Modeling of Cities*. SIGGRAPH 2001. [PDF](https://people.eecs.berkeley.edu/~sequin/CS285/PAPERS/Parish_Muller01.pdf)
2. Chen, G., Esch, G., Wonka, P., Müller, P. & Zhang, E. (2008). *Interactive Procedural Street Modeling*. ACM TOG 27(3), Article 103. [PDF](https://peterwonka.net/Publications/pdfs/2008.SG.Chen.InteractiveProceduralStreetModeling.pdf) · [DOI](https://doi.org/10.1145/1360612.1360702)
3. Müller, P., Wonka, P., Haegler, S., Ulmer, A. & Van Gool, L. (2006). *Procedural Modeling of Buildings*. ACM TOG 25(3), 614–623. [DOI](https://doi.org/10.1145/1141911.1141931)
4. Vanegas, C. A. et al. (2012). *Procedural Generation of Parcels in Urban Modeling*. Eurographics. [PDF](https://www.cs.purdue.edu/cgvlab/www/resources/papers/Vanegas-Eurographics-2012-Procedural_Generation_of_Parcels_in_Urban_Modeling.pdf)
5. Aichholzer, O. et al. (1995). *A Novel Type of Skeleton for Polygons*. Journal of Universal Computer Science 1(12), 752–761. [PDF](https://www.jucs.org/jucs_1_12/a_novel_type_of/Aichholzer_O.pdf)
