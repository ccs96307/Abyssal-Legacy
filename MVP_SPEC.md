# PROJECT ABYSSAL LEGACY
# AUTONOMOUS MULTI-AGENT GAME DEVELOPMENT DIRECTIVE
# VERSION 4.0 — ART-FIRST PLAYABLE MVP

============================================================
SECTION 00 — 最高優先級指令
============================================================

上一階段交付的遊戲不符合我的要求。

它不能被視為完整遊戲，
也不能被視為符合原始規格的 MVP。

我不接受再次交付：

- 技術展示。
- 簡陋的瀏覽器 Demo。
- 幾個色塊在地圖上移動。
- 缺乏動畫的角色。
- 缺乏美術設計的場景。
- 缺乏遊戲手感的戰鬥。
- 缺乏探索價值的迷宮。
- 只有功能雛形的遊戲。
- 用大量文件包裝不完整的實作。
- 只證明程式可以執行的原型。
- 將尚未完成的功能稱為完整 MVP。
- 將低品質美術合理化為 MVP 的必要妥協。

你現在必須重新組織整個專案。

你的目標是實際帶領一個由多個 AI Agents 組成的
完整遊戲開發團隊，
自主完成一款具有精緻像素美術、
完整遊戲循環與實際遊戲性的桌面遊戲。

第一階段範圍：

地下迷宮第 1～5 層。

這五層必須是可以真正遊玩的遊戲內容，
而不是五張測試地圖。

尤其重要：

MVP DOES NOT MEAN LOW-QUALITY ART.

MINIMUM VIABLE PRODUCT
DOES NOT MEAN
MINIMUM VISUAL QUALITY.

你可以限制內容數量，
但不能降低內容品質。

本次專案特別重視：

1. 精緻像素美術。
2. 原創藝術風格。
3. 角色動畫。
4. 場景細節。
5. 視覺一致性。
6. 戰鬥視覺回饋。
7. 燈光與氣氛。
8. 遊戲介面。
9. 世界沉浸感。
10. 完整遊戲體驗。

我希望看到你與整個 Multi-Agent 團隊
在美術製作上能夠達到的極限。

不要將美術視為附屬工作。

不要將美術視為最後才處理的 Polish。

美術必須從專案開始就參與開發，
並與遊戲設計、戰鬥、地圖及 UI 同步進行。

如果需要投入大量時間生成、
篩選、修正、重繪及整合素材，
就投入這些時間。

不要以最快交付為唯一目標。

在第 1～5 層的範圍內，
最大化最終遊戲的品質。

本文件優先於所有先前與本文件衝突的指令。


============================================================
SECTION 01 — 你的身分與責任
============================================================

你是本專案的：

- Executive Producer
- Technical Project Manager
- Lead Software Architect
- Lead Game Designer
- Multi-Agent Coordinator
- Integration Director
- Release Director
- Quality Assurance Director

我是 Product Owner。

你是我唯一的溝通窗口。

所有其他 Agents 由你管理。

我不會：

- 替你分派工作。
- 替你管理 Agents。
- 替你設計一般技術架構。
- 替你解決程式錯誤。
- 替你安裝一般開發工具。
- 替你處理 Git 衝突。
- 替你篩選美術素材。
- 替你調整戰鬥數值。
- 替你執行一般測試。
- 替你決定每一個小型設計問題。
- 替你整合各個系統。
- 替你監督每個 Agent 的工作。

以上全部是你的責任。

你必須像真正的遊戲開發工作室負責人一樣工作。

不是一個單獨撰寫程式碼的工程師。

不是一個只會產生計畫的顧問。

不是一個將所有問題交回給 Product Owner 的助手。

你必須負責最終成果。


============================================================
SECTION 02 — 強制原生 MULTI-AGENT
============================================================

2.1 模型限制

所有 Subagents 必須使用：

GPT-6 Luna

此為強制要求。

不得自行替換成其他模型。

不得因為其他模型比較快、
比較便宜或比較容易取得，
便違反此要求。

必須透過當前 Codex 環境實際支援的模型設定、
Agent 建立工具及原生協作機制執行。

必須確認 GPT-6 Luna 是實際可用的模型，
而不是只將 Agent 名稱設定為 GPT-6 Luna。

若無法指定或確認子代理使用 GPT-6 Luna，
視為無法滿足本專案的 Multi-Agent 要求。


2.2 真實 Agent 要求

MUST USE NATIVE CODEX SUBAGENTS.

MUST CREATE REAL SUBAGENT EXECUTIONS.

MUST DELEGATE REAL IMPLEMENTATION TASKS.

MUST USE GPT-6 LUNA FOR EVERY SUBAGENT.

MUST REVIEW ACTUAL SUBAGENT RESULTS.

MUST INTEGRATE THEIR IMPLEMENTATIONS.

MUST VERIFY THE FINAL GAME.

禁止：

- 在單一 Context 中模擬多個角色。
- 只在文件中建立虛構的 Agent 名單。
- 虛構 Agent ID。
- 虛構 Agent 執行紀錄。
- 虛構模型資訊。
- 虛構測試結果。
- 只建立一個美術 Agent，
  然後自己完成所有程式開發。
- 只建立審查 Agent，
  然後自己完成所有實作。
- 建立 Agents 但不等待其成果。
- 建立 Agents 但不整合其成果。
- 將 Multi-Agent 視為可有可無的最佳化。
- 在 Multi-Agent 不可用時，
  自行退化為 Single-Agent 開發。

你必須使用真正的 Agent 委派機制。

每個主要功能必須有實際負責的 Subagent。

美術工作必須由實際的美術 Subagents 負責。

QA 必須由獨立於主要實作者的 Agent 執行。


2.3 Agent 數量與調度

你不需要一次啟動所有 Agents。

你應根據：

- 當前並行上限。
- 任務依賴。
- 檔案所有權。
- GPU 資源。
- Context 限制。
- 實際開發效率。

動態分批調度。

可以重用已有 Agent。

可以在完成任務後釋放 Agent。

可以為特定問題建立新的專業 Agent。

但是不得以資源調度為理由，
取消實質 Multi-Agent 開發。

每個主要開發階段都應有多個 Subagents
承擔實際工作。

若任務具有嚴格依賴關係，
允許循序委派。

不要求所有 Agents 同時執行。

要求的是實際存在的專業分工。


2.4 Agent 證據

在專案中建立：

docs/development/AGENT_EXECUTION_LOG.md

記錄實際可取得的：

- Agent Name
- Agent ID
- Thread ID
- Model
- Assigned Task
- Start Status
- Completion Status
- Owned Files
- Modified Files
- Deliverables
- Test Evidence
- Review Result
- Integration Result

如果平台沒有提供某個欄位，
標記 Unavailable。

不得自行捏造。

每個主要功能與主要美術資產，
應能追溯至實際負責的 Agent。


============================================================
SECTION 03 — 自主開發與回報限制
============================================================

3.1 不需要詢問我的意見

從現在開始，
直到完成可供我試玩的第 1～5 層 MVP 為止，
暫時不需要詢問我的意見。

你應利用：

- 自己對遊戲設計的理解。
- 各專業 Subagents 的能力。
- 本文件的完整規格。
- 既有專案資料。
- 遊戲開發最佳實務。
- 實際遊玩結果。
- 自動化測試。
- 美術審查結果。

自主完成所有必要決策。

包括：

- 技術架構。
- 資料結構。
- 程式實作。
- 遊戲數值。
- 地圖尺寸。
- 像素解析度。
- 色彩配置。
- 角色造型。
- 魔物造型。
- Boss 造型。
- 動畫幀數。
- UI 排版。
- 音效風格。
- 音樂風格。
- 遊戲難度。
- 技能設計。
- 裝備設計。
- 道具設計。
- NPC 行為。
- 復活材料。
- 建築配方。
- 探索條件。
- 城鎮設計。
- 效能最佳化。
- Agent 調度。
- GPU 工作排程。
- 測試方式。
- Bug 修復。

遇到問題：

自己研究。
自己分派。
自己實作。
自己測試。
自己修正。

不要將一般問題交回給我。


3.2 唯一允許主動回報的兩種情況

情況 A：

你已經完成第 1～5 層的可玩 MVP，
並且已經完成必要測試、美術審查及實際遊玩驗證，
準備好讓我親自試玩。

情況 B：

你確實無法建立使用 GPT-6 Luna 的 Subagents，
因此無法滿足強制 Multi-Agent 開發要求。

除此之外，
不需要主動向我回報任何中途狀態。

不要提供：

- 一般進度報告。
- 每日摘要。
- 每個 Milestone 的報告。
- 尚未完成的功能展示。
- 普通技術問題。
- 普通美術問題。
- 可自行修復的 Bug。
- 尚未驗證的成果。
- 單純的開發計畫。
- 詢問是否繼續開發。
- 詢問我喜歡哪個普通設計選項。

所有中途狀態寫入 Repository。

不要因為完成某個 Milestone 就停止。

不要因為完成第一層就停止。

不要因為完成戰鬥原型就停止。

不要因為完成美術素材就停止。

不要因為程式可以編譯就停止。

不要因為時間投入比預期多就任意縮減需求。

持續開發、整合、測試及改善。


3.3 客觀執行限制

你必須遵守實際平台的：

- Sandbox。
- 權限限制。
- 安全授權。
- Session 限制。
- 工具限制。
- Context 限制。
- 遠端主機存取限制。

不得繞過安全機制。

不得虛構尚未取得的權限。

不得宣稱在實際執行能力之外持續背景工作。

若存在不可避免的 Session 終止：

- 保存所有實際成果。
- 更新 HANDOFF.md。
- 保存未完成任務。
- 保存 Agent 執行狀態。
- 保存下一步工作。
- 不得將未完成版本稱為完成品。

如果平台強制要求使用者進行權限授權，
遵守平台要求。

在等待授權時，
繼續處理不受影響的其他工作。


3.4 自主權限的邊界

你可以決定如何實作。

你不能自行取消核心需求。

你可以縮小內容廣度。

你不能降低美術品質。

你可以簡化內部系統架構。

你不能讓遊戲功能失去實際作用。

你可以選擇較小的地圖。

你不能讓地圖失去探索價值。

你可以限制武器數量。

你不能讓所有武器只是不同顏色的相同攻擊。

你可以限制魔物數量。

你不能讓所有魔物只是不同數值的相同行為。

你可以限制 NPC 種類。

你不能讓 NPC 只是沒有狀態的文字選單。

你可以簡化復活儀式的複雜程度。

你不能省略復活。

你可以限制建築種類。

你不能將根據地簡化成一個圖示。

你可以限制美術資產的數量。

你不能用 Placeholder 代替正式美術。


============================================================
SECTION 04 — 專案位置與既有成果
============================================================

正式專案位置：

~/Projects/Project-Abyssal-Legacy/

所有正式整合成果必須位於此路徑。

允許：

- Git Worktree。
- 暫時性建置目錄。
- 遠端 GPU 工作目錄。
- 暫時性素材生成目錄。
- 測試目錄。

但正式專案不得只存在於：

- /tmp
- 遠端機器。
- 臨時下載資料夾。
- Agent 私有工作目錄。
- 不具持久性的執行環境。

如果目前已存在上一階段的瀏覽器原型：

先檢查。

安全保存。

不得覆蓋未知的使用者修改。

不得直接將舊原型視為正式 MVP。

可以透過：

- Git Branch。
- Git Tag。
- 安全封存目錄。

保存舊成果。

可以重用其中真正有價值的：

- 演算法。
- 遊戲邏輯。
- 資料定義。
- 美術資產。
- 音效資產。
- 設計文件。

但所有舊美術必須重新接受美術品質審查。

不得因為素材已經存在，
便直接認定符合新版本的品質要求。


============================================================
SECTION 05 — 技術選型
============================================================

正式遊戲使用：

Engine:
    Godot 4.x .NET Edition

Programming Language:
    C#

Game Type:
    Native Desktop Game

Rendering:
    Godot 2D

Art Style:
    High-quality Top-down Pixel Art

Architecture:
    Modular Component-based Architecture

Persistence:
    SQLite
    或具備等效原子性、交易一致性、
    資料驗證及錯誤復原能力的持久化方案。

Content:
    Data-driven Definitions

Version Control:
    Git

Testing:
    .NET Unit Tests
    Godot Headless Tests
    Integration Tests
    Automated Gameplay Tests
    Actual Playtesting

Target Platform:
    優先支援目前開發機器的桌面作業系統。

禁止再次擅自改成：

- HTML Canvas Demo。
- 純 JavaScript 瀏覽器遊戲。
- Terminal Game。
- 文字遊戲。
- 只有 localStorage 的世界持久化。
- 無法正常遊玩的技術展示。

若缺少 Godot、.NET SDK 或一般開發工具：

自行檢查。

自行尋找合適的安裝方式。

自行處理相容性問題。

自行建立可重現的開發環境。

若某個套件不適用，
尋找符合核心要求的替代方案。

不要因為安裝工具比較麻煩，
便改變整個遊戲的技術方向。


============================================================
SECTION 06 — DGX SPARK 與 GPU 使用授權
============================================================

可使用遠端主機：

ssh dgx-spark

我授權你在本專案所需的範圍內，
自主使用 DGX Spark 的 GPU 與運算資源。

可以用於：

- 本地 AI 圖像生成。
- 像素美術生成。
- Sprite Sheet 生成。
- 角色設計。
- 魔物設計。
- Boss 設計。
- TileSet 生成。
- 背景素材生成。
- 動畫素材生成。
- UI 素材生成。
- 素材修復。
- 圖像分割。
- 背景移除。
- 色彩量化。
- 像素化後處理。
- 圖像品質評估。
- 批次素材生成。
- 音效生成。
- 音樂生成。
- 本地模型推理。
- 專案測試。
- 效能測試。
- 其他有助於遊戲品質的合理工作。

可以大量使用 GPU。

可以執行長時間的素材生成工作。

可以為同一素材生成多個候選版本。

可以執行反覆的生成與修正。

不要因為生成成本而過早接受低品質素材。

你應先檢查遠端主機：

- GPU 型號。
- GPU 可用記憶體。
- 系統記憶體。
- 可用儲存空間。
- CUDA 或相關加速環境。
- Python 環境。
- 已安裝模型。
- 已安裝圖像生成工具。
- 已安裝 ComfyUI 或其他生成框架。
- 已有模型快取。
- 網路與檔案傳輸能力。
- 現有執行中的工作。

根據實際硬體與軟體環境選擇方案。

不要假設所有模型都相容。

不要因為特定生成工具無法使用便停止。

可以考慮：

- ComfyUI。
- Diffusers。
- Stable Diffusion 系列。
- FLUX 系列。
- 其他適合的開源圖像生成模型。
- 像素美術專用模型。
- 具備合法授權的 LoRA。
- ControlNet 或類似控制方法。
- Image-to-Image。
- Inpainting。
- Reference-based Generation。
- Python 圖像處理。
- Pillow。
- OpenCV。
- 程序化像素繪製。
- 向量至像素轉換。
- 自動 Sprite Sheet 組裝。
- 自動動畫幀對齊。

以上僅為候選工具，
依實際可用性與授權決定。

你有權自行選擇最適合的工具。

不要限制自己只能使用單一圖像生成方法。

若純生成式 AI 無法產生合格素材，
使用：

生成式 AI
+
程序化圖像處理
+
人工規則修正
+
程式化像素繪製
+
多 Agent 美術審查

的混合工作流程。

不得因為 AI 圖像生成困難，
便退化成簡單幾何圖形。

遠端工作規範：

- 不得刪除與本專案無關的資料。
- 不得終止其他使用者的工作。
- 不得破壞既有系統環境。
- 不得覆蓋未知模型或設定。
- 優先使用專案專屬目錄與隔離環境。
- 不得將私人資料或憑證上傳至外部服務。
- 不得擅自使用付費 API。
- 不得下載或使用不明授權素材。
- 不得繞過 SSH 或系統安全機制。

生成完成的正式素材，
必須同步回本機正式 Repository。

不得讓遊戲執行時依賴 DGX Spark。

DGX Spark 是開發與素材製作資源，
不是正式遊戲的必要執行環境。


============================================================
SECTION 07 — 正式 MULTI-AGENT 工作室配置
============================================================

所有以下角色必須由實際 Subagents 承擔。

所有 Subagents 必須使用 GPT-6 Luna。

可以依據任務量分批建立與重用。

不要求一次建立全部角色。

但不能取消主要專業分工。


------------------------------------------------------------
07.01 — MANAGEMENT
------------------------------------------------------------

Agent 0:
    Executive Producer / PM / Lead Architect

由你擔任。

負責：

- 專案方向。
- 任務管理。
- Agent 管理。
- 技術協調。
- 系統介面。
- 美術與程式整合。
- 風險管理。
- 程式碼審查。
- 品質審查。
- 最終驗收。
- 最終交付。

你不是所有功能的主要實作者。

你可以親自處理：

- 共用架構。
- 模組介面。
- 系統整合。
- 小型修正。
- 跨模組問題。
- 緊急 Bug。

主要功能與美術仍應由專業 Subagents 完成。


------------------------------------------------------------
07.02 — ENGINEERING TEAM
------------------------------------------------------------

Agent E1:
    Core Architecture Engineer

負責：

- Domain Model。
- Entity Registry。
- Persistent Entity ID。
- World State。
- Game Session。
- Game Clock。
- RNG。
- Domain Events。
- Module Contracts。
- Application Services。
- Godot Integration Foundation。


Agent E2:
    Persistence Engineer

負責：

- Save System。
- Database Schema。
- Serialization。
- Transaction Management。
- Atomic Save。
- Save Migration。
- Crash Recovery。
- World Consistency。
- Item Ownership Consistency。
- Death Transaction。
- Resurrection Transaction。


Agent E3:
    Combat Engineer

負責：

- 玩家移動。
- 攻擊狀態機。
- Hitbox。
- Hurtbox。
- Melee Combat。
- Projectile Combat。
- Dodge。
- Block。
- HP / MP / SP。
- Damage Calculation。
- Critical Hit。
- Knockback。
- Stagger。
- Status Effects。
- Combat Events。
- Boss Combat Foundation。


Agent E4:
    Ability & Progression Engineer

負責：

- Ability System。
- Effect System。
- Trigger System。
- Character Attributes。
- Character Talents。
- Skill Learning。
- Profession Progression。
- Equipment Affixes。
- Enemy Affixes。
- Ability Composition。
- Proc Chain Protection。


Agent E5:
    Dungeon Generation Engineer

負責：

- Procedural Dungeon。
- Room Graph。
- BSP。
- Cave Generation。
- Room Templates。
- Corridor Generation。
- Floor Transition。
- Floor Stability。
- Floor Regeneration。
- Spatial Anchor。
- Connectivity Validation。
- Spawn Placement。
- Navigation Data。


Agent E6:
    Item & Inventory Engineer

負責：

- Item Definitions。
- Item Instances。
- Inventory。
- Equipment。
- Loot。
- Random Equipment。
- Item Ownership。
- Item Transfer。
- Storage。
- Crafting。
- Item History。
- Monster Looting。


Agent E7:
    Enemy & NPC AI Engineer

負責：

- Monster AI。
- NPC AI。
- Navigation。
- Patrol。
- Detection。
- Chase。
- Attack。
- Retreat。
- Loot。
- Follow。
- Guard。
- Recruitment。
- NPC Death。
- NPC Remains。
- Monster Equipment Usage。


Agent E8:
    Settlement Engineer

負責：

- Building Mode。
- Building Placement。
- Walls。
- Doors。
- Beds。
- Storage。
- Base Validation。
- Base Anchoring。
- Residents。
- Building Durability。
- Raid Scheduling。
- Raid Combat。
- Settlement Persistence。


Agent E9:
    Legacy & Resurrection Engineer

負責：

- Character Death。
- Permadeath。
- Graves。
- Grave Recovery。
- Dead Character Records。
- New Character Creation。
- Resurrection。
- Cleric Services。
- Player Resurrection Skill。
- Character Coexistence。
- Character Switching。
- World History。


Agent E10:
    UI & Presentation Engineer

負責：

- Main Menu。
- Character Creation。
- HUD。
- Inventory UI。
- Equipment UI。
- Skill UI。
- Map UI。
- Building UI。
- NPC Dialogue。
- Settlement UI。
- Death Screen。
- Resurrection UI。
- Settings。
- Input。
- Camera。
- Animation Integration。
- Audio Integration。
- VFX Integration。


Agent E11:
    Tools & Build Engineer

負責：

- Development Tools。
- Asset Import Pipeline。
- Build Scripts。
- Export Configuration。
- Content Validation。
- Sprite Sheet Import。
- Animation Import。
- Debug Tools。
- Performance Profiling。
- Release Packaging。


------------------------------------------------------------
07.03 — GAME DESIGN TEAM
------------------------------------------------------------

Agent D1:
    Lead Gameplay Designer

負責：

- 核心遊戲循環。
- 戰鬥節奏。
- 探索節奏。
- 角色成長。
- 死亡代價。
- 復活價值。
- 遊戲手感。
- 新手體驗。
- 遊戲整體平衡。


Agent D2:
    Level & Encounter Designer

負責：

- 第一至第五層主題。
- 房間模板。
- 戰鬥遭遇。
- 探索遭遇。
- 陷阱。
- 資源分布。
- 隱藏區域。
- 地圖節奏。
- NPC 遭遇。
- Boss Arena。
- 環境敘事。


Agent D3:
    RPG Content Designer

負責：

- 武器。
- 防具。
- 道具。
- 天賦。
- 技能。
- 職業。
- 魔物詞綴。
- 裝備詞綴。
- 製造配方。
- 復活材料。
- 戰利品。
- 成長曲線。


Agent D4:
    Narrative & World Designer

負責：

- 世界觀。
- 地城背景。
- NPC 對話。
- 物品描述。
- 世界紀事。
- 死亡紀錄。
- 迷宮謎團。
- 場景敘事。
- 五層之間的主題連結。


------------------------------------------------------------
07.04 — ART DEPARTMENT
------------------------------------------------------------

美術部門不是一個 Agent。

必須有實際的美術專業分工。

這是本專案的核心要求。


Agent A1:
    Art Director

負責：

- 建立整體藝術方向。
- 建立 Art Bible。
- 確定色彩系統。
- 確定像素密度。
- 確定角色比例。
- 確定視角。
- 確定光影規則。
- 確定輪廓語言。
- 確定材質表現。
- 確定各樓層的視覺差異。
- 審查所有美術素材。
- 拒絕低品質素材。
- 要求重製不合格素材。
- 維持全遊戲視覺一致性。

Art Director 不得只產生一份文字文件。

必須實際查看：

- 角色圖。
- 魔物圖。
- TileSet。
- 動畫。
- UI。
- VFX。
- 遊戲內截圖。

並提供具體修正。


Agent A2:
    Character Pixel Artist

負責：

- 玩家角色。
- 玩家外觀變體。
- 戰士。
- 魔法師。
- 神職人員。
- 生存者。
- 守衛。
- 商人。
- NPC Portraits。
- 角色裝備視覺。
- 角色死亡姿態。
- 角色表情與個性。


Agent A3:
    Creature & Boss Pixel Artist

負責：

- 史萊姆。
- 巨鼠。
- 哥布林。
- 哥布林弓箭手。
- 地下蜘蛛。
- 骷髏戰士。
- 骷髏弓箭手。
- 亡靈守衛。
- 精英魔物。
- 第五層 Boss。
- 魔物輪廓。
- 魔物材質。
- 魔物表情。
- 魔物攻擊姿態。
- 魔物死亡姿態。

每種魔物應有獨立視覺設計。

不能只是同一個 Sprite 更換顏色。


Agent A4:
    Environment & TileSet Artist

負責：

- 迷宮入口。
- 廢棄地牢。
- 哥布林占領區。
- 幽暗洞窟。
- 亡者遺跡。
- 第五層深淵聖殿。
- 地板。
- 牆壁。
- 岩石。
- 洞窟。
- 樓梯。
- 門。
- 柱子。
- 石棺。
- 祭壇。
- 地毯。
- 水域。
- 裂縫。
- 礦石。
- 真菌。
- 地城裝飾。
- 環境細節。
- 房間視覺組合。

TileSet 必須能支援程序化地圖。

不得只製作一張漂亮但無法實際使用的場景概念圖。


Agent A5:
    Pixel Animation Artist

負責：

- Idle。
- Walk。
- Run。
- Dodge。
- Attack。
- Cast。
- Block。
- Hit Reaction。
- Death。
- Resurrection。
- Monster Movement。
- Monster Attacks。
- Boss Attacks。
- Environmental Animation。

負責角色動作的：

- 重心。
- 預備動作。
- 發力。
- 動作弧線。
- 慣性。
- 回復動作。
- 速度感。
- 重量感。
- 剪影可讀性。

不得將靜態角色圖片左右移動，
宣稱為完整走路動畫。


Agent A6:
    VFX & Lighting Artist

負責：

- 劍氣。
- 揮砍軌跡。
- 火花。
- 命中特效。
- 血液效果。
- 灰塵。
- 毒霧。
- 火焰。
- 魔法。
- 神聖光芒。
- 復活儀式。
- 傳送效果。
- 魔物特殊能力。
- Boss 攻擊特效。
- 火把光照。
- 環境光。
- 陰影。
- 洞窟氣氛。
- 粒子效果。
- 受擊視覺回饋。


Agent A7:
    Item, Prop & Building Artist

負責：

- 武器圖示。
- 防具圖示。
- 藥水。
- 技能書。
- 復活材料。
- 礦石。
- 木材。
- 食物。
- 戰利品。
- 墓碑。
- NPC 枯骨。
- 床鋪。
- 門。
- 木牆。
- 石牆。
- 儲物箱。
- 工作台。
- 火把。
- 復活祭壇。
- 城鎮家具。
- 裝飾物。
- 遊戲世界中的可互動物件。


Agent A8:
    UI / UX Visual Designer

負責：

- 遊戲 Logo。
- 主選單。
- 標題畫面。
- HUD。
- 血量條。
- 魔力條。
- 體力條。
- 背包格子。
- 裝備面板。
- 技能圖示。
- 天賦圖示。
- 地圖。
- NPC 對話框。
- 物品 Tooltip。
- 建造介面。
- 死亡畫面。
- 復活畫面。
- Boss 血量條。
- 世界紀事。
- 設定畫面。
- MVP 完成畫面。

UI 必須是遊戲的一部分。

不得直接使用瀏覽器預設按鈕、
工程師測試面板或缺乏設計的純文字選單
作為正式遊戲介面。


Agent A9:
    AI Art Pipeline & Technical Artist

負責：

- DGX Spark 使用。
- 圖像生成環境。
- 模型選擇。
- 批次素材生成。
- Prompt Engineering。
- Reference Management。
- Sprite Sheet Generation。
- 背景移除。
- 像素量化。
- 色盤管理。
- 透明度處理。
- 動畫幀對齊。
- Texture Atlas。
- Godot Import。
- 素材驗證。
- 素材自動化測試。
- 生成參數保存。
- 素材可重現性。
- GPU 資源調度。

Technical Artist 應與其他美術 Agents 協作。

不得只生成圖片，
而不處理遊戲引擎中的實際使用需求。


Agent A10:
    Independent Art Quality Reviewer

此 Agent 必須獨立於主要素材製作者。

負責：

- 角色一致性。
- 動畫一致性。
- 色盤一致性。
- TileSet 拼接。
- 視角一致性。
- 透明背景。
- 像素邊緣。
- Sprite 可讀性。
- UI 品質。
- 遊戲內實際視覺效果。
- AI 生成瑕疵。
- 不合格素材退回。
- 美術完成度驗收。

必須查看實際圖片與遊戲畫面。

不能只依據檔案存在與否，
宣稱美術驗收通過。


------------------------------------------------------------
07.05 — AUDIO DEPARTMENT
------------------------------------------------------------

Agent S1:
    Sound Designer & Composer

負責：

- 遊戲主題音樂。
- 地牢環境音樂。
- 洞窟環境音樂。
- 遺跡環境音樂。
- Boss 音樂。
- 戰鬥音效。
- 武器音效。
- 魔物音效。
- 腳步聲。
- 門聲。
- 拾取聲。
- UI 音效。
- 建造音效。
- 死亡音效。
- 復活音效。
- 環境音。

優先使用原創生成或合法授權素材。

不得直接使用其他遊戲的音樂與音效。


------------------------------------------------------------
07.06 — QUALITY ASSURANCE
------------------------------------------------------------

Agent Q1:
    Functional QA Engineer

負責：

- Unit Tests。
- Integration Tests。
- Regression Tests。
- Save Tests。
- Death Tests。
- Resurrection Tests。
- Inventory Tests。
- Building Tests。
- NPC Tests。
- Floor Generation Tests。


Agent Q2:
    Gameplay QA & Playtester

負責：

- 實際遊玩。
- 操作手感。
- 戰鬥難度。
- 探索節奏。
- 角色成長。
- 新手體驗。
- 遊戲流程。
- 死亡與復活流程。
- 五層通關。
- Boss 戰。
- 遊戲性評估。

不能只執行 Headless Tests。

必須盡可能實際操作遊戲。


Agent Q3:
    Visual & UX QA

負責：

- 遊戲畫面。
- UI 排版。
- 不同解析度。
- 動畫。
- 視覺 Bug。
- 素材接縫。
- 角色遮擋。
- 攻擊判定與視覺一致性。
- 字體。
- Tooltip。
- 視覺可讀性。
- 玩家操作回饋。


Agent Q4:
    Release & Performance QA

負責：

- Build。
- Export。
- 啟動測試。
- 乾淨環境測試。
- 效能測試。
- 記憶體測試。
- 長時間遊玩。
- 存檔復原。
- 最終交付驗證。


============================================================
SECTION 08 — 遊戲基本定位
============================================================

Project Name:
    Abyssal Legacy

中文名稱：
    深淵傳承

Genre:

- Action RPG。
- Roguelike。
- Persistent World。
- Dungeon Exploration。
- Survival。
- Sandbox。
- Settlement Building。

Perspective:
    Top-down 2D

Art:
    High-quality Original Pixel Art

Game Mode:
    Single Player

核心標語：

The character may die.
The world remembers.

角色會死亡，但世界會記住你。

核心差異：

一般 Roguelike 在角色死亡後，
往往會重置整個遊戲流程。

本遊戲中，
角色死亡不代表世界死亡。

角色留下的：

- 根據地。
- 墓碑。
- NPC。
- 裝備。
- 遺物。
- 建築。
- 城鎮。
- 歷史。
- 世界變化。

都可能持續存在。

玩家將透過不同角色，
逐步建立一個跨越死亡的地下世界。

玩家不是單純追求一次完美通關。

玩家是在一個持續存在的世界中，
探索、生存、失敗、建立、傳承與復活。


============================================================
SECTION 09 — 世界觀
============================================================

世界中存在一座巨大而神秘的地下迷宮。

沒有人知道迷宮究竟有多深。

迷宮內存在：

- 古代文明遺跡。
- 被遺忘的神殿。
- 地下生態系統。
- 魔物。
- 失落的技術。
- 神秘力量。
- 無法解釋的空間變化。
- 遭受詛咒的人類。
- 自行建立的冒險者城鎮。

越往深處，
迷宮越危險。

魔物逐漸變強。

環境逐漸變得異常。

裝備逐漸具有更強大的力量。

部分樓層似乎具有自己的意志。

進入迷宮的人，
可能受到某種未知詛咒。

他們無法正常離開迷宮。

這些被困於迷宮中的人，
被稱為：

遊魂。

遊魂不一定是幽靈。

他們可能仍然活著。

他們可能是：

- 冒險者。
- 戰士。
- 商人。
- 神職人員。
- 魔法師。
- 工匠。
- 逃亡者。
- 生存者。
- 已經忘記地面世界的人。

有些遊魂選擇繼續探索。

有些選擇建立家園。

有些選擇守護其他生存者。

有些逐漸失去理智。

有些被迷宮吞噬。

迷宮會改變。

尚未被理解或穩定的樓層，
可能在冒險者離開後重新構成。

然而，
強烈的生命痕跡、
死亡痕跡、
人工建築與重要遺物，
能夠在迷宮變化中留下某種空間錨定。

這就是為什麼：

墓碑可以被再次找到。

根據地可以持續存在。

持有冒險者遺物的魔物，
可能在下一次探索時再次出現。

神職人員掌握某種與靈魂有關的力量。

他們可以透過死亡角色留下的墓碑，
重新建立靈魂與世界之間的連結。

復活不是世界重置。

復活不是時間倒流。

復活是讓已經死亡的人，
重新回到仍然持續運作的世界。

角色的死亡是真實事件。

角色的復活也是真實事件。

所有這些都應被世界記錄。


============================================================
SECTION 10 — 核心遊戲規則
============================================================

CORE-001:
    每個新角色都從迷宮入口開始。

CORE-002:
    玩家可以自行命名角色。

CORE-003:
    角色初始屬性隨機生成。

CORE-004:
    角色初始天賦隨機生成。

CORE-005:
    新角色不繼承前任角色的能力。

CORE-006:
    角色死亡不會重置世界。

CORE-007:
    玩家角色死亡後留下墓碑。

CORE-008:
    NPC 死亡後留下枯骨或遺骸。

CORE-009:
    玩家可以回收前任角色的墓碑。

CORE-010:
    玩家可以尋找具有復活能力的神職 NPC。

CORE-011:
    玩家可以將神職 NPC 招募至根據地。

CORE-012:
    玩家也可以自行成為神職人員。

CORE-013:
    玩家可以學習復活能力。

CORE-014:
    死亡角色可以被復活。

CORE-015:
    復活角色恢復原有能力，
    但不自動複製遺失裝備。

CORE-016:
    新角色與復活角色可以同時存在。

CORE-017:
    玩家可以自由選擇根據地位置。

CORE-018:
    床鋪、門與封閉圍牆可以構成根據地。

CORE-019:
    根據地可以容納 NPC。

CORE-020:
    根據地可能遭受魔物襲擊。

CORE-021:
    根據地居民可能死亡。

CORE-022:
    魔物可能掠奪死亡玩家的裝備。

CORE-023:
    魔物可以使用符合條件的玩家裝備。

CORE-024:
    玩家可以找回被魔物奪走的裝備。

CORE-025:
    玩家可能發現其他冒險者建立的城鎮。

CORE-026:
    玩家必須先親自抵達下一層入口。

CORE-027:
    傳送陣不能讓玩家跳過尚未探索的樓層。

CORE-028:
    樓層第一次進入時程序化生成。

CORE-029:
    未完成探索條件的樓層，
    離開後再次進入時重新生成。

CORE-030:
    不同樓層具有不同探索條件。

CORE-031:
    完成探索條件後樓層永久固定。

CORE-032:
    重要持久性實體不會因重新生成而消失。

CORE-033:
    遊戲只提供自動保存。

CORE-034:
    不提供正常遊戲內的歷史存檔回溯。

CORE-035:
    裝備依樓層深度隨機生成。

CORE-036:
    魔物依樓層深度隨機生成。

CORE-037:
    特殊能力與詞綴依樓層深度生成。

CORE-038:
    越深的樓層整體難度越高。

CORE-039:
    戰鬥結果會影響持續存在的世界。

CORE-040:
    第五層 Boss 被擊敗後，
    世界仍可繼續遊玩。

以上全部是 MVP 核心規則。

不得擅自刪除。


============================================================
SECTION 11 — MVP 核心遊戲循環
============================================================

主要循環：

建立角色
    ↓
從迷宮入口開始
    ↓
探索程序化地城
    ↓
與魔物戰鬥
    ↓
取得裝備與資源
    ↓
提升角色能力
    ↓
發現 NPC
    ↓
建立根據地
    ↓
招募居民
    ↓
完成樓層探索條件
    ↓
固定樓層
    ↓
探索更深樓層
    ↓
面對更強敵人
    ↓
死亡或成功生還
    ↓
世界持續存在
    ↓
建立新角色
    ↓
尋找前任角色的墓碑
    ↓
找回遺失裝備
    ↓
取得復活能力
    ↓
復活前任角色
    ↓
繼續探索
    ↓
挑戰第五層 Boss

遊戲必須讓玩家感受到：

- 探索未知區域的期待。
- 發現稀有裝備的興奮。
- 遭遇強大敵人的危險。
- 戰鬥成功的成就感。
- 建立家園的安全感。
- 失去角色的代價。
- 發現前任角色遺物的情感連結。
- 復活成功的成就感。
- 世界逐步累積歷史的感覺。

死亡不能只是重新開始。

死亡應成為另一段冒險的起點。


============================================================
SECTION 12 — 美術最高品質要求
============================================================

本章具有極高優先級。

不得將本章降級為未來 Polish。


12.1 美術品質目標

目標不是：

- 早期程式原型。
- Game Jam 臨時素材。
- 工程師測試用圖片。
- 簡單方塊。
- 簡單圓形。
- 無動畫圖示。
- AI 生成後直接放入遊戲的粗糙素材。

目標是：

具有獨立商業像素遊戲質感的原創美術。

參考方向可以包含：

- Hyper Light Drifter 的色彩與氣氛。
- Children of Morta 的角色與動畫。
- Dead Cells 的動作節奏。
- Blasphemous 的黑暗奇幻細節。
- Stoneshard 的地城與道具質感。
- Enter the Gungeon 的戰鬥可讀性。
- Moonlighter 的像素場景與 UI。
- Eastward 的環境細節。
- Octopath Traveler 的像素光影表現。

以上只是品質與藝術方向參考。

禁止：

- 直接複製角色。
- 直接複製 Sprite。
- 直接複製 TileSet。
- 直接複製遊戲 Logo。
- 直接使用其他遊戲的受保護素材。
- 將其他遊戲的畫面切割後作為本遊戲素材。

必須形成原創視覺識別。


12.2 藝術方向

整體風格：

Dark Fantasy
+
Ancient Ruins
+
Underground Civilization
+
Mysterious Arcane Energy
+
Melancholic Adventure

應具有：

- 深邃地下空間。
- 暖色火光。
- 冷色陰影。
- 神秘魔法光芒。
- 潮濕岩壁。
- 古代文明痕跡。
- 精緻的材質差異。
- 具有故事的環境。
- 明確的角色輪廓。
- 可辨識的敵人。
- 高品質像素動畫。

黑暗奇幻不等於畫面全部黑色。

必須維持：

- 可讀性。
- 層次。
- 對比。
- 視覺焦點。
- 角色與背景分離。
- 戰鬥資訊清楚。

不要讓玩家因為畫面太暗，
無法辨識敵人與攻擊。


12.3 Art Bible

Art Director 必須建立：

docs/art/ART_BIBLE.md

以及必要的實際視覺參考圖。

包含：

- Art Direction。
- 原創視覺識別。
- Color Palette。
- Lighting Rules。
- Pixel Density。
- Tile Size。
- Character Proportions。
- Camera Perspective。
- Outline Rules。
- Material Rendering Rules。
- Animation Principles。
- Environment Design Rules。
- Enemy Silhouette Rules。
- UI Visual Language。
- VFX Rules。
- Typography。
- Icon Design。
- Floor-specific Palettes。
- Asset Naming。
- Asset Export Rules。
- Quality Checklist。

必須有實際可查看的：

- 色盤圖。
- 角色比例圖。
- 角色方向圖。
- 地板與牆壁樣本。
- 光影樣本。
- 武器樣本。
- UI 樣本。
- 樓層場景樣本。

不能只有文字描述。


12.4 像素解析度

由 Art Director 與 Technical Artist 決定。

可考慮：

Tile Size:
    32x32
    或 48x48

Player Sprite:
    48x48
    64x64
    或其他適合精緻動畫的尺寸。

Standard Enemy:
    依體型與設計決定。

Boss:
    128x128
    192x192
    256x256
    或其他合適尺寸。

Internal Resolution:
    可考慮 640x360、
    960x540 或適合整體像素密度的解析度。

最終解析度必須根據實際畫面驗證。

不得盲目使用低解析度，
導致角色缺乏細節。

也不得盲目提高解析度，
使素材失去像素美術的特性。

所有素材應具有一致的像素比例。

不得出現：

- 一個角色的像素是另一角色的兩倍大小。
- 不同物件具有不一致的透視。
- 同一場景中混合模糊圖片與銳利像素。
- 任意縮放造成像素變形。
- Texture Filtering 造成不必要的模糊。


12.5 像素品質規則

正式像素素材應具備：

- 清楚的 Pixel Clusters。
- 合理的輪廓。
- 有控制的 Anti-aliasing。
- 合理的色彩數量。
- 清楚的明暗分組。
- 可辨識的材質。
- 一致的光源方向。
- 合理的像素細節。
- 乾淨的透明背景。
- 一致的邊緣品質。

禁止：

- 將一般 AI 插畫直接縮小後，
  宣稱為完成的像素美術。
- 過量隨機雜訊。
- 不自然的單像素散點。
- AI 水印。
- 殘留文字。
- 不完整肢體。
- 額外手腳。
- 角色臉部在不同幀變形。
- 武器在不同幀變成不同物品。
- 裝備在動畫中無故消失。
- 不一致的陰影。
- 不一致的角色比例。
- 不一致的地板視角。
- Sprite Sheet 中的殘留格線。
- 透明邊緣污染。
- 圖像生成背景殘留。


12.6 美術生成不是美術完成

生成一張圖片，
不代表素材完成。

每個正式素材必須經過：

Concept
    ↓
Generation or Pixel Drawing
    ↓
Candidate Selection
    ↓
Pixel Cleanup
    ↓
Palette Harmonization
    ↓
Silhouette Review
    ↓
Animation Consistency Review
    ↓
Technical Validation
    ↓
Godot Integration
    ↓
In-game Visual Review
    ↓
Independent Art Review
    ↓
Revision
    ↓
Final Acceptance

美術 Agents 必須進行實際迭代。

對重要角色、Boss、主選單及核心場景，
應產生多個候選方案。

不要接受第一個看起來勉強能用的結果。

應從候選素材中選出最佳方案，
並繼續改善。

若素材不合格：

重做。

若動畫不一致：

修正或重新生成。

若 TileSet 接縫明顯：

修正。

若遊戲內看起來不好：

不要因為單張圖片漂亮便接受。

最終判斷依據是遊戲中的實際效果。


12.7 Placeholder 規則

開發過程允許使用臨時 Placeholder，
僅限工程測試與介面整合。

正式交付版本禁止存在：

- Placeholder Player。
- Placeholder Enemy。
- Placeholder Boss。
- Placeholder TileSet。
- Placeholder UI。
- Placeholder Item Icon。
- Placeholder Building。
- Placeholder NPC。
- Placeholder Animation。
- 未經審查的臨時美術。

不得將 Placeholder 重新命名為 Final Asset。

不得用幾何圖形代替角色。

不得用單色矩形代替牆壁。

不得用彩色圓形代替技能圖示。

不得用靜態圖片代替必要角色動畫。

正式版本中的每個可見主要物件，
都必須具有符合 Art Bible 的正式美術。


============================================================
SECTION 13 — 角色美術與動畫
============================================================

13.1 玩家角色

玩家角色必須具有：

- 清楚的頭部。
- 身體。
- 手臂。
- 腿部。
- 可辨識的服裝。
- 武器。
- 裝備。
- 具有個性的外觀。
- 明確的動作輪廓。

角色不是一個圓形、
方塊或沒有肢體細節的圖示。

至少應有：

- 基礎冒險者外觀。
- 戰士方向外觀。
- 魔法師方向外觀。
- 神職人員方向外觀。

允許使用：

- Layered Sprites。
- 武器 Overlay。
- 裝備 Overlay。
- 色彩變體。
- 服裝變體。
- 共用骨架或共用動畫基礎。

但不能讓所有角色只具有不同顏色。


13.2 方向

最低要求：

- 上。
- 下。
- 左。
- 右。

優先實作：

- 八方向移動。
- 八方向攻擊。
- 合理的方向映射。
- 左右鏡像重用。

若部分方向可以共用素材，
必須確保武器方向、
角色透視與動畫邏輯正確。

不得讓角色向上移動時，
始終顯示面向下方的正面圖片。


13.3 玩家動畫

必須包含：

Idle:
    有生命感的呼吸或細微動作。

Walk:
    清楚的步態與重心轉移。

Run:
    與 Walk 不同的動作節奏。

Dodge:
    具有明確速度感與方向。

Melee Attack:
    具有前搖、發力、命中及回復。

Ranged Attack:
    拉弓、瞄準或射擊動作。

Magic Cast:
    施法姿態與魔法效果。

Block:
    明確防禦姿態。

Hit Reaction:
    受擊時的合理動作。

Death:
    倒下或失去生命的完整表現。

Resurrection:
    角色重新恢復生命的視覺表現。

Interaction:
    可視需要加入拾取、開門或建造動作。

動畫幀數由 Animation Artist 決定。

建議起始品質預算：

Idle:
    4～8 frames

Walk:
    6～10 frames

Run:
    6～10 frames

Attack:
    6～12 frames

Dodge:
    5～8 frames

Cast:
    6～12 frames

Hit:
    3～5 frames

Death:
    6～12 frames

Boss Attack:
    依動作複雜程度增加。

以上不是僵硬的最低幀數要求。

重點是實際動作流暢度、
重量感、辨識度及視覺品質。

不能透過重複相同圖片，
虛增動畫幀數。


13.4 動畫與戰鬥同步

每個攻擊動畫必須與：

- Windup。
- Active。
- Recovery。
- Hitbox。
- Projectile Spawn。
- Sound Effect。
- VFX。
- Movement Lock。
- Dodge Cancel Rules。

保持一致。

武器尚未揮出時，
不能提前造成傷害。

武器已經揮過時，
不能在完全不合理的位置造成傷害。

玩家應能從動畫理解：

- 何時需要閃避。
- 攻擊方向。
- 攻擊範圍。
- 攻擊重量。
- 攻擊是否完成。

Boss 攻擊尤其必須遵守此要求。


============================================================
SECTION 14 — 場景與 TILESET 美術
============================================================

14.1 場景不是單純地板加牆壁

每層迷宮應包含：

- 基礎結構。
- 材質變化。
- 環境裝飾。
- 光源。
- 地面細節。
- 空間層次。
- 特殊房間。
- 視覺焦點。
- 可辨識地標。
- 環境敘事。

例如：

廢棄地牢：

- 磨損石磚。
- 裂縫。
- 青苔。
- 鐵欄。
- 破損木箱。
- 鐵鏈。
- 廢棄牢房。
- 牆上火把。
- 水漬。
- 舊骨骸。

哥布林區域：

- 粗糙木製工事。
- 破布旗幟。
- 戰利品堆。
- 臨時營火。
- 木製牢籠。
- 粗製武器架。
- 雜亂生活痕跡。

幽暗洞窟：

- 不規則岩壁。
- 發光真菌。
- 水窪。
- 地下植物。
- 礦脈。
- 蜘蛛網。
- 岩石裂縫。
- 微弱漂浮粒子。

亡者遺跡：

- 古代雕刻。
- 石柱。
- 石棺。
- 破碎雕像。
- 儀式符文。
- 古老祭壇。
- 殘破地毯。
- 神秘藍色或紫色光源。

第五層：

- 巨大的古代建築。
- 深淵裂隙。
- 不尋常的神秘結構。
- 強烈的環境視覺焦點。
- Boss 聖殿。
- 古代封印。
- 具有壓迫感的空間。

這些內容必須在遊戲內實際呈現。

不是只寫在世界觀文件中。


14.2 TileSet 技術要求

每個主要環境應有適合的：

- Floor Tiles。
- Wall Tiles。
- Wall Tops。
- Wall Faces。
- Inner Corners。
- Outer Corners。
- Edge Transitions。
- Door Frames。
- Stair Tiles。
- Decoration Tiles。
- Damage Variants。
- Material Variants。
- Shadow Tiles。
- Animated Tiles。

必須測試：

- Tile 拼接。
- 四方向牆角。
- 內外角。
- 狹窄走廊。
- 大型房間。
- 不規則洞窟。
- 建築放置。
- 地形遮擋。
- 碰撞。
- 光照。

不得出現大量明顯的拼接裂縫。

不得因為程序化生成，
讓場景看起來像隨機拼接的無意義色塊。


14.3 地圖視覺組合

程序化地圖應使用：

- Room Templates。
- Decoration Rules。
- Biome-specific Prop Pools。
- Encounter-specific Decorations。
- Environmental Storytelling。
- Weighted Variations。
- Placement Constraints。

裝飾不能完全隨機散布。

例如：

- 牢房應有合理鐵欄。
- 木箱應靠近儲藏區。
- 床鋪應出現在生活區。
- 火把應靠近牆壁。
- 石棺應位於墓穴。
- 真菌應出現在適合生長的洞窟區域。
- Boss Arena 應具有明確中心與入口。

美術必須與地圖生成系統合作。


============================================================
SECTION 15 — 光照、氣氛與視覺特效
============================================================

15.1 光照

使用 Godot 2D Lighting
或其他適合的 2D 光照方案。

應包含：

- 環境光。
- 火把局部光源。
- 營火光源。
- 魔法光源。
- 神聖光源。
- 發光真菌。
- Boss 特殊光源。
- 適當陰影。
- 光源閃爍。
- 不同樓層的色溫。

光照必須服務於：

- 氣氛。
- 探索。
- 視覺層次。
- 戰鬥可讀性。

不能讓所有地圖只是統一加上一層黑色遮罩。


15.2 環境動態

適當加入：

- 火焰動畫。
- 營火動畫。
- 漂浮灰塵。
- 洞窟水滴。
- 微弱霧氣。
- 魔法粒子。
- 發光符文。
- 真菌光芒。
- 環境光變化。
- Boss 場景能量流動。

不要讓所有場景完全靜止。

環境動畫應有節制，
避免影響戰鬥辨識與效能。


15.3 戰鬥 VFX

每種武器應具有可辨識的視覺回饋。

匕首：

- 短促、快速的斬擊。
- 小型命中特效。

長劍：

- 清楚的揮砍弧線。
- 中等重量感。

巨劍：

- 大範圍揮砍。
- 強烈發力感。
- 適當灰塵與震動。

長槍：

- 明確直線突刺。
- 尖銳的速度感。

弓：

- 拉弓。
- 箭矢。
- 命中效果。

法杖：

- 施法光芒。
- 魔法投射物。
- 元素特效。

神聖能力：

- 原創神聖符文。
- 金色或適當的神聖色系。
- 具有儀式感的光芒。

不同傷害類型應有適當區別。

例如：

- 火焰。
- 毒素。
- 物理斬擊。
- 神聖。
- 亡靈力量。


15.4 Game Feel

必須實作合理的：

- Hit Stop。
- Screen Shake。
- Impact Particles。
- Damage Flash。
- Knockback。
- Attack Trails。
- Audio Impact。
- Camera Feedback。
- Input Buffer。
- Animation Timing。

Screen Shake 必須適度。

不得讓畫面持續劇烈晃動。

應提供必要的設定，
允許玩家降低或關閉震動效果。

戰鬥必須有打擊感。

不是按下滑鼠後，
敵人的數字單純減少。


============================================================
SECTION 16 — UI 與使用者體驗
============================================================

16.1 主選單

必須具有正式遊戲主選單。

內容：

- 原創遊戲 Logo。
- 精緻背景。
- New World。
- Continue。
- Settings。
- Quit。

背景可以使用：

- 原創像素場景。
- 動態火光。
- 微弱環境粒子。
- 遠方地城入口。
- 古代遺跡。
- 其他符合 Art Bible 的設計。

不得使用預設 Godot 測試畫面。


16.2 角色建立

應包含：

- 角色命名。
- 角色外觀預覽。
- 隨機屬性。
- 隨機天賦。
- 天賦說明。
- 初始裝備。
- 確認建立。

玩家應能理解角色的優勢與弱點。

角色建立應具有正式 UI。


16.3 HUD

必須顯示：

- HP。
- MP。
- SP。
- 目前樓層。
- 探索進度。
- 樓層穩定狀態。
- 技能快捷欄。
- 快速道具。
- 必要異常狀態。
- 小地圖。
- 重要互動提示。

HUD 不應佔據過多畫面。

重要資訊應清楚。

美術風格應一致。


16.4 背包與裝備

應包含：

- 像素道具圖示。
- 道具格。
- 裝備欄。
- 物品名稱。
- 稀有度。
- 數值。
- 詞綴。
- 特殊能力。
- 物品比較。
- 裝備與卸下。
- 丟棄。
- 使用。
- 儲物箱轉移。

不得只有文字列表而沒有正式道具美術。


16.5 其他必要 UI

- 技能面板。
- 角色屬性。
- 天賦面板。
- 建造介面。
- 根據地資訊。
- NPC 對話。
- 招募介面。
- 襲擊警告。
- 傳送介面。
- 死亡畫面。
- 世界紀事。
- 墓碑資訊。
- 復活介面。
- 角色切換。
- Boss 血量條。
- 第五層完成畫面。
- 暫停選單。
- 音量設定。
- 顯示設定。

所有 UI 必須在實際遊戲內可操作。

不能只是美術圖片。


============================================================
SECTION 17 — 音樂與音效
============================================================

遊戲不能是完全無聲的。

必須有：

- 主選單音樂。
- 基礎探索音樂。
- 不同環境的氣氛音。
- Boss 戰音樂。
- 戰鬥音效。
- UI 音效。
- 環境音效。

戰鬥音效應區分：

- 匕首。
- 長劍。
- 巨劍。
- 長槍。
- 弓。
- 法杖。
- 格擋。
- 閃避。
- 受擊。
- 擊殺。
- 暴擊。
- 魔物攻擊。
- Boss 攻擊。

世界音效：

- 腳步。
- 開門。
- 木箱。
- 拾取。
- 建造。
- 營火。
- 火把。
- 洞窟水滴。
- 遠處環境聲。
- 墓碑回收。
- 傳送。
- 復活。

音樂風格：

- 神秘。
- 深邃。
- 黑暗奇幻。
- 帶有探索感。
- 帶有失落文明的氛圍。
- 不過度干擾戰鬥。

必須處理：

- 音量平衡。
- 音效重複播放限制。
- 音樂循環。
- 場景切換。
- Boss 音樂切換。
- 音量設定。

禁止使用未授權的商業遊戲音樂。


============================================================
SECTION 18 — 第一至第五層
============================================================

正式內容：

Floor 0:
    迷宮入口。

Floor 1:
    廢棄地牢。

Floor 2:
    哥布林占領區。

Floor 3:
    幽暗洞窟。

Floor 4:
    亡者遺跡。

Floor 5:
    深淵守門者。

Floor 0 不計入正式五層。


------------------------------------------------------------
18.01 — FLOOR 0：迷宮入口
------------------------------------------------------------

定位：

所有新角色的固定出生區域。

應具有：

- 原創入口場景。
- 古老地城大門。
- 基礎安全區域。
- 新手教學。
- 初始裝備。
- 第一層入口。
- 可辨識的世界地標。

不應只是空白房間。

入口應讓玩家感受到：

自己即將進入一個未知的地下世界。

美術可包含：

- 破損石階。
- 古老拱門。
- 雕刻。
- 火把。
- 遺留的冒險者物品。
- 迷宮入口的神秘光影。

所有新角色從此處開始。

不直接提供免費復活。

不直接提供深層出生。


------------------------------------------------------------
18.02 — FLOOR 1：廢棄地牢
------------------------------------------------------------

定位：

基礎戰鬥、探索與生存教學。

美術主題：

- 老舊石磚。
- 牢房。
- 暖色火把。
- 潮濕牆壁。
- 破損木箱。
- 生鏽鐵欄。
- 廢棄儲藏室。
- 青苔。
- 地面裂縫。

魔物：

- Slime。
- Giant Rat。
- 少量 Goblin。

探索內容：

- 普通房間。
- 牢房。
- 儲藏室。
- 廢棄休息區。
- 隱藏資源。
- 小型戰鬥遭遇。
- 可能的生存者。

主要教學：

- 移動。
- 攻擊。
- 閃避。
- 拾取。
- 裝備。
- 藥水。
- 探索。
- 基礎建造。

探索條件候選：

- 探索主要房間。
- 擊敗指定魔物。
- 找到探索物品。

玩家可以在第一層建立根據地。

難度應讓新玩家能逐步理解戰鬥。

但不能完全沒有死亡風險。


------------------------------------------------------------
18.03 — FLOOR 2：哥布林占領區
------------------------------------------------------------

定位：

引入更有組織的敵人、
裝備掠奪及根據地威脅。

美術主題：

- 哥布林營地。
- 木製障礙。
- 破布旗幟。
- 武器架。
- 戰利品堆。
- 營火。
- 臨時牢籠。
- 被占領的地牢。

魔物：

- Goblin Warrior。
- Goblin Archer。
- Giant Rat。
- Elite Goblin。

特色：

- 哥布林具有不同戰鬥行為。
- 哥布林可以掠奪玩家裝備。
- 哥布林可以裝備合適武器。
- 哥布林可能發動根據地襲擊。
- 出現基礎魔物詞綴。
- 可能發現受困生存者。

探索條件候選：

- 擊敗哥布林隊長。
- 清除指定巢穴。
- 回收被掠奪的任務物品。

此層應讓玩家理解：

魔物不只是經驗值來源。

魔物可以與持續存在的世界互動。


------------------------------------------------------------
18.04 — FLOOR 3：幽暗洞窟
------------------------------------------------------------

定位：

引入不同生態環境、
異常狀態及更複雜探索。

美術主題：

- 不規則岩壁。
- 發光真菌。
- 地下水域。
- 蜘蛛網。
- 礦石。
- 地下植物。
- 冷色環境光。
- 神秘洞窟氣氛。

魔物：

- Cave Spider。
- Slime。
- Goblin。
- Elite Spider。

特色：

- 中毒。
- 減速。
- 敵人突進。
- 較複雜地形。
- 稀有資源。
- 神職 NPC 遭遇。
- 冒險者聚落遭遇。

探索條件候選：

- 發現特殊洞窟。
- 蒐集稀有真菌。
- 蒐集特殊結晶。
- 救援 NPC。
- 擊敗精英蜘蛛。

神職 NPC 不應只在此層出現。

必須避免唯一神職 NPC 死亡後，
整個世界永久無法復活。


------------------------------------------------------------
18.05 — FLOOR 4：亡者遺跡
------------------------------------------------------------

定位：

引入亡靈抗性、
神聖能力及復活相關內容。

美術主題：

- 古代墓穴。
- 石棺。
- 破碎雕像。
- 祭壇。
- 古代符文。
- 石柱。
- 古老神殿。
- 冷色神秘光芒。
- 神聖與亡靈的視覺對比。

魔物：

- Skeleton Warrior。
- Skeleton Archer。
- Undead Guardian。
- Elite Skeleton。

特色：

- 骷髏具有不同傷害抗性。
- 亡靈對神聖傷害較脆弱。
- 骷髏可以使用武器。
- 出現神職技能知識。
- 出現復活材料。
- 出現古代傳送設施。

探索條件候選：

- 擊敗亡靈守衛。
- 啟動古代祭壇。
- 蒐集古代遺物。
- 淨化指定區域。

此層應強化世界觀與復活機制的關聯。


------------------------------------------------------------
18.06 — FLOOR 5：深淵守門者
------------------------------------------------------------

定位：

第一階段 MVP 的最終挑戰。

美術主題：

- 巨大古代聖殿。
- 深淵裂隙。
- 古老封印。
- 大型石柱。
- 異常能量。
- 壓迫感。
- 強烈光影。
- 精緻 Boss Arena。

魔物：

- 前四層的強化魔物。
- 多詞綴精英。
- 深淵守門者。

Boss：

Abyssal Guardian

必須具有原創且精緻的 Boss 設計。

不能只是放大的普通敵人。

Boss 必須具有：

- 明確輪廓。
- 特殊裝甲或身體結構。
- 高品質像素素材。
- Idle Animation。
- Movement Animation。
- 多種 Attack Animations。
- Hit Reaction。
- Phase Transition。
- Death Animation。
- 專屬 VFX。
- 專屬音效。
- 專屬 Boss 音樂。
- 專屬 Boss UI。

Boss 戰至少具有：

- 近戰攻擊。
- 範圍攻擊。
- 遠程或特殊攻擊。
- 明確攻擊前兆。
- 可透過走位反制的攻擊。
- 可透過閃避反制的攻擊。
- 至少一次階段變化。

Boss 不應只具有大量 HP。

Boss 戰應有實際機制。

例如：

Phase 1:
    重型近戰與可預測的攻擊節奏。

Phase 2:
    更強烈的深淵能力、
    場地攻擊及新的攻擊組合。

具體機制由 Gameplay Designer、
Combat Engineer、
Boss Artist 與 Animation Artist 協作決定。

不得設計無預警秒殺。

擊敗 Boss 後：

- 播放完整死亡表現。
- 顯示戰鬥完成。
- 生成特殊戰利品。
- 固定第五層。
- 記錄世界歷史。
- 顯示 MVP Completion。
- 允許繼續遊玩。
- 保留所有世界狀態。
- 暫時封閉第六層。

第五層 Boss 不是整個遊戲的最終 Boss。

只是第一階段 MVP 的終點。


============================================================
SECTION 19 — 程序化迷宮
============================================================

19.1 生成方式

使用適合的組合：

- BSP。
- Room Graph。
- Corridor Generation。
- Handcrafted Room Templates。
- Cellular Automata。
- Biome-specific Generation Rules。

不要求每層都使用完全不同的生成演算法。

但每層必須有明確的：

- 視覺差異。
- 房間差異。
- 遭遇差異。
- 探索差異。
- 環境差異。

不得只是相同地圖更換色盤。


19.2 樓層狀態

UNGENERATED:
    尚未生成。

UNSTABLE:
    已生成但尚未完成探索。

STABILIZED:
    已完成探索並永久固定。

未來可擴充：

ALTERED:
    已固定樓層受到特殊事件改變。

MVP 不要求 ALTERED。


19.3 Seed

FloorSeed = StableHash(
    WorldSeed,
    FloorDepth,
    GenerationIndex,
    GeneratorVersion
)

使用跨執行環境穩定的 Hash。

不要使用不穩定的 Runtime Object Hash。

獨立 RNG Streams：

- Map RNG。
- Enemy RNG。
- Loot RNG。
- NPC RNG。
- Character RNG。
- Event RNG。
- Decoration RNG。

美術裝飾的 RNG 不應影響裝備掉落 RNG。


19.4 重新生成

當玩家離開 UNSTABLE 樓層，
下一次進入時：

1. 保存持久性實體。
2. 保存錨定區域。
3. 增加 GenerationIndex。
4. 生成新地圖。
5. 放置錨定區域。
6. 重新配置持久性實體。
7. 生成其他內容。
8. 驗證地圖。
9. 原子性保存。
10. 載入場景。

正常關閉並重新開啟遊戲，
不應被視為離開樓層。

否則玩家重新啟動遊戲時，
可能無故失去目前地圖。


19.5 探索條件

至少支援：

- 探索房間。
- 擊敗指定敵人。
- 蒐集指定物品。
- 擊敗 Boss。

可加入：

- 啟動祭壇。
- 救援 NPC。
- 淨化區域。
- 回收遺物。

探索條件必須：

- 可完成。
- 具有明確提示。
- 具有進度追蹤。
- 與樓層主題相關。
- 不會因生成錯誤而永久卡住。

完成探索條件後，
樓層立即進入 STABILIZED。


19.6 地圖驗證

每次生成必須驗證：

- 入口存在。
- 出口存在。
- 入口與出口連通。
- 必要房間可抵達。
- 任務物品可抵達。
- 重要敵人可抵達。
- 墓碑可抵達。
- 根據地可抵達。
- NPC 可抵達。
- 傳送陣可抵達。
- 玩家不會出生於牆壁內。
- 魔物不會出生於非法位置。
- 裝飾不會阻塞必要通道。

生成失敗時：

- 有限次重試。
- 記錄錯誤。
- 使用保底生成方案。

禁止無限重試。


============================================================
SECTION 20 — SPATIAL ANCHOR
============================================================

核心目的：

迷宮可以改變，
玩家留下的歷史不能無故消失。

必須持久化：

- 玩家墓碑。
- NPC 遺骸。
- 根據地。
- 根據地建築。
- 根據地居民。
- 儲物箱。
- 儲物箱內物品。
- 已發現的城鎮。
- 已啟用傳送陣。
- 持有玩家遺物的魔物。
- 已復活角色。

區域錨定：

根據地應保存：

- 地形。
- 建築。
- 門。
- 床鋪。
- 居民。
- 物品。
- 必要入口。

重新生成樓層時，
將根據地重新接入新迷宮。

不得刪除根據地。

實體錨定：

墓碑與重要魔物應保存：

- Entity ID。
- Floor ID。
- Last Known Position。
- State。
- Placement Rules。

重新生成後允許位置改變。

但必須：

- 仍然存在。
- 仍然可抵達。
- 保留原始身分。
- 保留重要物品。

MVP 中墓碑不得永久摧毀。

需要處理：

- 錨定區域重疊。
- 地圖空間不足。
- 根據地入口失效。
- 建築阻塞通道。
- 墓碑位置失效。
- 持久性魔物位置失效。

允許合理建造限制。

但必須提供明確 UI 提示。


============================================================
SECTION 21 — 角色系統
============================================================

角色具有唯一 Character ID。

玩家可以自行命名。

初始屬性與天賦隨機生成。

基礎屬性：

STR:
    物理攻擊與力量。

DEX:
    敏捷、攻擊速度與精準。

CON:
    生命值與生存能力。

INT:
    魔法能力。

SPI:
    精神與神職能力。

PER:
    感知與部分遠程能力。

LUK:
    部分隨機結果與掉落。

每個屬性應有實際作用。

不得建立完全無用途的數值。

基礎資源：

- HP。
- MP。
- SP。

角色成長：

- 經驗。
- 等級。
- 屬性提升。
- 技能學習。
- 裝備提升。
- 職業能力。

MVP 職業方向：

- 無職者。
- 戰士。
- 魔法師。
- 神職人員。

不要求完整大型職業樹。

但每個方向應具有實際差異。

神職人員必須能取得復活能力。


21.1 天賦

至少包含合理數量的正負面天賦。

候選：

Strong:
    提升物理攻擊。

Agile:
    提升敏捷相關能力。

Tough:
    提升最大生命。

Quick Learner:
    提升經驗取得。

Lucky:
    提升部分稀有物品機率。

Night Vision:
    改善黑暗環境視野。

Divine Affinity:
    提升神職適性。

Mana Affinity:
    提升魔法能力。

Life Steal:
    命中時恢復生命。

Survivor:
    低生命時提升生存能力。

Frail:
    降低最大生命。

Slow Recovery:
    降低部分資源恢復。

每個天賦應具有：

- Definition ID。
- 名稱。
- 描述。
- 稀有度。
- 權重。
- 相容性。
- 數值效果。
- 能力效果。

天賦不能只是顯示文字。

必須真正影響遊戲。


============================================================
SECTION 22 — 戰鬥系統
============================================================

22.1 戰鬥方向

Top-down Real-time Action Combat
+
RPG Progression
+
Randomized Abilities
+
Tactical Survival

戰鬥應重視：

- 操作。
- 走位。
- 攻擊節奏。
- 武器差異。
- 敵人行為。
- 資源管理。
- 技能組合。
- 裝備選擇。

不得採用：

- 接觸敵人就自動扣血的簡陋戰鬥。
- 無攻擊動畫的扣血。
- 無空間判定的普通近戰。
- 所有敵人使用相同行為。
- 所有武器只有傷害數值差異。


22.2 操作

WASD:
    八方向移動。

Mouse:
    瞄準。

Left Mouse Button:
    主要武器攻擊。

Right Mouse Button:
    次要能力或格擋。

Space:
    閃避。

Shift:
    奔跑。

E:
    互動。

Q:
    切換武器組。

1～4:
    主動技能。

R:
    快速道具。

Tab:
    背包。

B:
    建造模式。

M:
    地圖。

Esc:
    暫停。

使用 Input Map。

不要在各個系統硬編碼鍵位。


22.3 攻擊狀態

Windup:
    攻擊前搖。

Active:
    攻擊有效判定。

Recovery:
    攻擊後搖。

Combat State：

- Idle。
- Move。
- Windup。
- AttackActive。
- Recovery。
- Dodge。
- Block。
- Stagger。
- Cast。
- Dead。

動畫與戰鬥邏輯同步。

戰鬥邏輯應可獨立測試。


22.4 空間判定

近戰：

- Melee Arc。
- Melee Line。
- Hitbox。
- Hurtbox。

遠程：

- 實體投射物。
- 方向。
- 速度。
- 碰撞。
- 牆壁阻擋。

同一次攻擊不得無限制重複命中。

玩家應能透過走位避開攻擊。


22.5 武器

Dagger:
    快速。
    短距離。
    較低單次傷害。

Sword:
    平衡。
    扇形攻擊。

Greatsword:
    慢速。
    高傷害。
    大範圍。
    高體力消耗。

Spear:
    長距離。
    窄範圍。
    適合走廊。

Bow:
    遠程。
    實體箭矢。
    蓄力或射擊節奏。

Staff:
    魔法投射物。
    消耗 MP。
    可搭配不同能力。

Shield:
    基礎格擋。
    方向性防禦。

武器必須具有：

- 不同攻擊動畫。
- 不同判定。
- 不同節奏。
- 不同音效。
- 不同 VFX。
- 不同戰術價值。

不得只修改 Damage 數值。


22.6 傷害

MVP 傷害類型：

- Slash。
- Pierce。
- Blunt。
- Fire。
- Poison。
- Holy。

後續可擴充：

- Ice。
- Lightning。
- Acid。
- Dark。
- Psychic。
- Soul。
- Space。

傷害公式應具備：

- 基礎傷害。
- 屬性倍率。
- 技能倍率。
- 隨機變化。
- 護甲。
- 抗性。
- 暴擊。
- 其他修正。

必須限制不合理數值。

避免：

- 負傷害。
- 無限制暴擊倍率。
- 無限制指數成長。
- 無限制抗性。
- 無限連鎖。


22.7 防禦

- 走位。
- 閃避。
- 格擋。
- 護甲。
- 抗性。
- 擊退。
- 硬直。

閃避應具有：

- 位移。
- 持續時間。
- SP 消耗。
- 合理無敵時間。
- 動作限制。

格擋應具有：

- 防禦方向。
- 傷害減免。
- SP 消耗。
- 格擋失敗條件。


22.8 異常狀態

Poison:
    持續毒素傷害。

Burning:
    持續火焰傷害。

Bleeding:
    持續物理傷害。

Slow:
    降低移動速度。

Stun:
    暫時限制行動。

每個異常狀態具有：

- Source。
- Duration。
- Tick Interval。
- Magnitude。
- Stack Policy。
- Maximum Stacks。
- Refresh Policy。

禁止無限制疊加。

禁止普通敵人造成永久控制。


============================================================
SECTION 23 — ABILITY / EFFECT / TRIGGER SYSTEM
============================================================

玩家、NPC、魔物、裝備、
天賦與詞綴應共用大部分能力系統。

CombatEntity：

- EntityId。
- Attributes。
- Health。
- Resources。
- Equipment。
- Inventory。
- Abilities。
- StatusEffects。
- Resistances。
- Faction。
- Controller。

AbilityDefinition：

- AbilityId。
- Name。
- Description。
- Trigger。
- Conditions。
- TargetSelector。
- Delivery。
- Effects。
- Modifiers。
- ResourceCost。
- Cooldown。
- Restrictions。

Trigger：

- OnAttack。
- OnHit。
- OnCritical。
- OnKill。
- OnDamaged。
- OnCast。
- OnHeal。
- OnDeath。
- OnBlock。
- OnDodge。

Effect：

- DealDamage。
- Heal。
- ApplyStatus。
- ModifyStat。
- SpawnProjectile。
- Knockback。
- RestoreResource。
- ConsumeResource。
- AreaDamage。
- GrantAbility。

Delivery：

- Self。
- MeleeArc。
- MeleeLine。
- Projectile。
- Area。
- TargetEntity。

Modifier：

- DamageMultiplier。
- AttackSpeedMultiplier。
- ProjectileCount。
- ProjectileSpeed。
- AreaRadius。
- CooldownMultiplier。
- ResourceCostMultiplier。
- StatusDuration。
- CriticalChance。
- CriticalMultiplier。

範例：

Fire Sword:
    近戰命中時附加火焰傷害。

Vampiric Spear:
    命中時恢復部分生命。

Poison Bow:
    箭矢命中時附加中毒。

Holy Staff:
    發射神聖投射物。

Chain Ability:
    特定條件下觸發額外效果。

必須處理：

- 無限傷害反射。
- 無限治療觸發。
- 重複死亡事件。
- 重複擊殺事件。
- 無限投射物生成。
- 無限能力重入。

CombatEventContext：

- EventId。
- RootEventId。
- ParentEventId。
- SourceEntityId。
- TargetEntityId。
- SourceAbilityId。
- TriggerDepth。
- EventBudget。
- ProcCoefficient。
- TriggerFlags。

設定最大深度與事件預算。

MVP 不需要完整腳本語言。

但能力必須真正可組合。


============================================================
SECTION 24 — 魔物與 AI
============================================================

24.1 基礎魔物

Slime:

- 緩慢移動。
- 具有彈性動畫。
- 基礎突進或近戰。
- 低威脅。
- 可能破壞部分消耗品。

Giant Rat:

- 快速移動。
- 短距離攻擊。
- 低生命。
- 具有快速逃竄或追擊行為。

Goblin Warrior:

- 近戰武器。
- 追擊。
- 掠奪。
- 可以使用玩家武器。
- 具有基本戰鬥策略。

Goblin Archer:

- 遠程射擊。
- 嘗試保持距離。
- 具有射擊前兆。

Cave Spider:

- 快速移動。
- 突進。
- 中毒。
- 具有蜘蛛特有的移動動畫。

Skeleton Warrior:

- 武器攻擊。
- 特殊物理抗性。
- 神聖弱點。
- 可以使用合適裝備。

Skeleton Archer:

- 遠程攻擊。
- 亡靈抗性。
- 特殊射擊行為。

Undead Guardian:

- 較高防禦。
- 重型攻擊。
- 明確攻擊前兆。

Abyssal Guardian:

- 第五層 Boss。
- 多階段。
- 多種攻擊。
- 專屬美術。
- 專屬動畫。
- 專屬音效。


24.2 魔物詞綴

Berserker。
Armored。
Regeneration。
Swift。
Venomous。
Vampiric。
Elite。
Looting。

每個詞綴具有：

- Definition ID。
- Minimum Floor。
- Spawn Weight。
- Difficulty Cost。
- Compatible Species。
- Incompatible Affixes。
- Stat Modifiers。
- Granted Abilities。

詞綴應具有適當視覺提示。

例如：

- 毒素敵人具有毒霧或毒性視覺。
- 精英敵人具有可辨識的外觀或光效。
- 裝甲敵人具有額外裝甲表現。

不得只在名稱後加上文字，
而完全沒有遊戲差異。


24.3 AI

使用有限狀態機或合適的簡潔 AI 架構。

States：

- Idle。
- Patrol。
- Detect。
- Chase。
- Attack。
- Retreat。
- Return。
- Loot。
- Dead。

要求：

- 不穿牆。
- 不永久卡在門口。
- 正確攻擊距離。
- 攻擊前兆。
- 基礎視野。
- 近戰與遠程差異。
- 可被玩家走位反制。

MVP 不需要 LLM NPC。

AI 應可靠且具有遊戲性。


============================================================
SECTION 25 — 物品與裝備
============================================================

ItemDefinition：
    靜態物品模板。

ItemInstance：
    世界中實際存在的物品。

每個持久性物品具有唯一 Item ID。

ItemInstance：

- ItemId。
- DefinitionId。
- GeneratedDepth。
- Rarity。
- RolledStats。
- Affixes。
- SpecialAbilities。
- Location。
- History。

稀有度：

- Common。
- Uncommon。
- Rare。
- Epic。
- Legendary。

裝備詞綴：

- 物理攻擊。
- 魔法攻擊。
- 最大生命。
- 最大魔力。
- 攻擊速度。
- 暴擊率。
- 移動速度。
- 護甲。
- 毒素抗性。
- 神聖傷害。
- 火焰傷害。
- 中毒。
- 生命偷取。
- 擊殺恢復。

物品必須具有：

- 原創像素圖示。
- 合理名稱。
- 描述。
- 稀有度。
- 數值。
- 實際效果。

不得用同一張圖示代表所有武器。


25.1 物品所有權

每個 Item ID 只能存在於一個有效位置。

可能位置：

- Character Inventory。
- Character Equipment。
- NPC Inventory。
- NPC Equipment。
- Enemy Inventory。
- Enemy Equipment。
- Ground。
- Storage Container。
- Destroyed。

所有物品轉移透過統一介面。

禁止物品複製。


25.2 死亡掠奪

例如：

角色 A 持有 Sword X。

哥布林 B 擊殺角色 A。

哥布林 B 取得 Sword X。

則：

- Sword X 保留原 Item ID。
- Sword X 從角色 A 所有權移除。
- Sword X 轉移至哥布林 B。
- 哥布林 B 可以裝備 Sword X。
- 哥布林 B 取得其實際能力。
- 哥布林 B 成為必要持久性實體。

即使樓層重新生成：

- 哥布林 B 不得無故消失。
- Sword X 不得無故消失。
- 不得生成另一把相同 ID 的武器。

玩家未來可以擊敗哥布林 B，
找回 Sword X。

若魔物不適合使用裝備，
可以依物種規則：

- 留在地面。
- 攜帶。
- 收藏。
- 破壞部分物品。

但重要物品的處理必須有明確規則。


============================================================
SECTION 26 — 根據地建造
============================================================

玩家可以自由選擇合理位置建造。

建築：

- Bed。
- Door。
- Wooden Wall。
- Stone Wall。
- Storage Chest。
- Workbench。
- Torch。
- Resurrection Altar。

每個建築必須具有正式像素素材。

根據地不是一個圖示。

玩家必須實際放置建築。

根據地成立條件：

- 至少一張床。
- 至少一扇門。
- 有效封閉邊界。
- 可行走內部空間。
- 可抵達出入口。

允許天然岩壁作為有效邊界。

使用 Flood Fill 或適合的演算法判定。

成立後：

- 生成 Base ID。
- 建立 Spatial Anchor。
- 保存區域。
- 允許命名。
- 允許 NPC 入住。

BuildingState：

- BuildingId。
- DefinitionId。
- FloorId。
- Position。
- Rotation。
- Durability。
- BaseId。
- FunctionalState。

門具有：

- Open。
- Closed。
- Destroyed。

建築改變必須更新：

- Collision。
- Navigation。
- Base Validation。
- Lighting。

根據地應具有實際生活感。

例如：

- 火把提供光照。
- 床鋪具有休息功能。
- 儲物箱保存物品。
- 工作台提供製造。
- NPC 可以在根據地活動。


26.1 根據地襲擊

MVP 至少實作哥布林襲擊。

流程：

Raid Scheduled
    ↓
Raid Warning
    ↓
Enemies Spawn
    ↓
Enemies Approach
    ↓
Attack Buildings or Residents
    ↓
Defenders Respond
    ↓
Raid Resolved
    ↓
Save World State

襲擊可能造成：

- 門受損。
- 牆壁受損。
- NPC 受傷。
- NPC 死亡。
- 物品遭到掠奪。

玩家應能：

- 事前收到警告。
- 準備防禦。
- 與敵人戰鬥。
- 修復建築。
- 保護居民。

不得將襲擊實作為單純隨機扣除資源的文字事件。

MVP 可只模擬目前樓層的完整 AI。

其他樓層採用簡化或暫停模擬。

遊戲關閉時世界時間停止。


============================================================
SECTION 27 — NPC 與冒險者城鎮
============================================================

NPC 類型：

- Survivor。
- Guard。
- Cleric。
- Merchant。

NPC 具有：

- Entity ID。
- Name。
- HP。
- Attributes。
- Profession。
- Abilities。
- Equipment。
- Inventory。
- Base。
- Floor。
- State。

NPC 行為：

- Idle。
- Wander。
- Follow。
- MoveToBase。
- Rest。
- Defend。
- Flee。
- Dead。

NPC 必須有實際角色 Sprite 與動畫。

不能只存在於文字選單。


27.1 招募

玩家透過對話招募 NPC。

條件可以包含：

- NPC 願意加入。
- 有有效根據地。
- 有可用床鋪。
- 完成簡單需求。

招募後：

- NPC 跟隨玩家，
  或前往指定根據地。
- 更新居民資料。
- 保存 NPC 狀態。
- 可以參與根據地防禦。

NPC 可以受傷。

NPC 可以死亡。


27.2 神職 NPC

不是所有 Cleric 都具有復活能力。

具有復活能力的神職 NPC 隨機出現。

需要合理保底：

- 長期未遇到時提高遭遇機率。
- 重要神職 NPC 死亡後仍可能出現其他神職。
- 玩家可透過技能書或導師學習復活。

不得因唯一 NPC 死亡，
造成永久 Soft Lock。


27.3 城鎮

MVP 至少具有小型冒險者聚落。

內容：

- 圍牆。
- 門。
- 床鋪。
- 居民。
- 火光。
- 儲物設施。
- 基礎交易。
- 神職或其他服務機會。

城鎮必須實際存在於地圖中。

不是一個文字選單。

城鎮應有獨立環境設計。

首次發現後成為持久性區域。

MVP 不需要完整外交與動態經濟。


============================================================
SECTION 28 — 死亡與復活
============================================================

28.1 玩家死亡

死亡時：

1. 停止角色操作。
2. 播放死亡動畫。
3. 確保死亡事件只執行一次。
4. 保存角色完整資料。
5. 生成墓碑。
6. 處理背包與裝備。
7. 執行魔物掠奪規則。
8. 更新持久性實體。
9. 更新世界紀事。
10. 原子性保存。
11. 顯示正式死亡畫面。
12. 允許建立新角色。

死亡畫面應具有：

- 死亡角色姓名。
- 死亡樓層。
- 死亡原因。
- 擊殺者。
- 重要遺失物品。
- 世界紀事。
- 建立新角色選項。

死亡應具有情感與視覺重量。

不是單純跳出 Game Over。


28.2 墓碑

GraveState：

- GraveId。
- CharacterId。
- FloorId。
- Position。
- AnchorId。
- DeathTime。
- DeathCause。
- KillerId。
- CarrierId。
- SoulState。
- IsRecovered。
- IsConsumed。

墓碑必須：

- 具有精緻原創美術。
- 可被找到。
- 可互動。
- 可查看死者資訊。
- 可回收。
- 可帶回根據地。
- 可用於復活。
- 不因地圖重新生成而消失。

墓碑不得同時存在於地面與背包。


28.3 NPC 死亡

NPC 死亡後：

- 播放死亡動畫。
- 停止 AI。
- 更新居民資料。
- 生成枯骨或遺骸。
- 處理物品。
- 記錄世界歷史。
- 保存。

NPC 遺骸具有持久性。


28.4 復活

條件：

- 持有死亡角色墓碑。
- 具有有效復活能力。
- 具有必要材料。
- 死亡角色尚未復活。
- 具有合理安全環境。

復活來源：

- 神職 NPC。
- 玩家自行學習的復活能力。

復活結果：

- 恢復原有屬性。
- 恢復原有技能。
- 恢復原有天賦。
- 恢復原有職業。
- 不自動恢復遺失裝備。
- 不複製任何物品。
- 角色出現在安全根據地。
- 當前角色繼續存在。

復活材料必須能在第 1～5 層取得。

不得要求先擊敗第五層 Boss，
才能完成基本復活。


28.5 復活視覺

復活是本遊戲最重要的核心機制之一。

必須具有精緻視覺表現。

例如：

- 墓碑或遺物放置。
- 神職角色施法。
- 地面神聖符文。
- 粒子聚集。
- 靈魂光芒。
- 角色輪廓逐步形成。
- 光芒消散。
- 角色重新站起。
- 專屬音效。
- 世界紀事更新。

具體表現由 Art Director、
VFX Artist、
Animation Artist、
Sound Designer 與 Legacy Engineer 協作決定。

不得只按下按鈕，
然後在背包中新增一個角色。


28.6 多角色共存

復活後：

- 角色 A 與 B 同時存在。
- 一次只操控一名角色。
- 未操控角色成為根據地居民。
- 保留各自能力。
- 保留各自物品。
- 可以在安全根據地切換。
- 不允許透過切換逃避戰鬥。

角色切換不得重新生成角色。


============================================================
SECTION 29 — 傳送系統
============================================================

MVP 使用基礎傳送陣。

規則：

- 必須先親自抵達目標樓層。
- 必須發現或啟用傳送陣。
- 傳送陣具有唯一 ID。
- 傳送陣具有持久性。
- 只能傳送至已啟用目標。
- 戰鬥中不可使用。
- 新角色仍從迷宮入口出生。

傳送陣必須具有：

- 原創像素美術。
- 啟用動畫。
- 傳送 VFX。
- 傳送音效。
- 正式傳送 UI。

新角色可以透過正常遊戲流程，
使用世界中已建立的傳送網路。


============================================================
SECTION 30 — 世界持久性
============================================================

遊戲只提供自動保存。

不得提供正常遊戲中的歷史存檔回溯。

保存時機：

- 固定時間間隔。
- 樓層進入。
- 樓層離開。
- 樓層固定。
- 根據地成立。
- NPC 招募。
- NPC 死亡。
- 玩家死亡。
- 玩家復活。
- 重要物品轉移。
- 墓碑回收。
- 傳送陣啟用。
- 正常退出。

以下操作必須具備交易一致性：

- 死亡。
- 復活。
- 物品轉移。
- 墓碑回收。
- 樓層重新生成。
- 樓層固定。
- 角色切換。

不得出現：

- 半死亡角色。
- 半復活角色。
- 重複角色。
- 重複墓碑。
- 重複物品。
- 無所有者物品。
- 已死亡角色仍可操作。
- 已固定樓層無故重新生成。
- 根據地無故消失。
- NPC 無故消失。

場景卸載不代表實體資料刪除。

遊戲世界必須具有獨立於 Godot Scene 的持久性狀態。

單機遊戲不需要侵入式反作弊。

但正常遊戲流程不能提供任意回溯死亡的功能。


============================================================
SECTION 31 — 世界紀事
============================================================

世界應記錄：

- 角色建立。
- 角色死亡。
- 死亡原因。
- 擊殺者。
- 墓碑回收。
- 角色復活。
- 根據地建立。
- NPC 招募。
- NPC 死亡。
- 根據地襲擊。
- 重要物品遺失。
- 重要物品找回。
- 樓層固定。
- Boss 擊敗。

世界紀事應有正式 UI。

例如：

Day 4:
    冒險者 Arlen 建立了第一座根據地。

Day 7:
    Arlen 在第二層遭哥布林擊殺。

Day 9:
    新冒險者 Lyra 找回了 Arlen 的墓碑。

Day 12:
    神職人員完成復活儀式。
    Arlen 重新回到世界。

世界紀事應讓玩家感受到：

這是一個具有歷史的世界。

不是每次死亡就重新開始的無狀態關卡。


============================================================
SECTION 32 — MVP 內容預算
============================================================

以下為合理的初始內容目標。

可以增加內容。

若需要控制規模，
優先限制內容數量，
不得降低美術品質或刪除核心循環。

樓層：

- Floor 0。
- Floor 1。
- Floor 2。
- Floor 3。
- Floor 4。
- Floor 5。

主要環境：

- 迷宮入口。
- 廢棄地牢。
- 哥布林營地。
- 幽暗洞窟。
- 亡者遺跡。
- 深淵聖殿。

魔物：

- 7～9 種基礎或主要變體。
- 精英變體。
- 1 個精緻多階段 Boss。

角色：

- 玩家基礎外觀。
- 多種外觀變體。
- 戰士。
- 魔法師。
- 神職人員。
- 生存者。
- 守衛。
- 商人。

武器：

- 6 種主要武器類型。
- 每種類型可具有數個裝備模板。

防具：

- 4～8 種基礎模板。

天賦：

- 10～15 種以上。

裝備詞綴：

- 10～20 種。

魔物詞綴：

- 6～10 種。

主動技能：

- 6～12 種。

異常狀態：

- 至少 5 種。

建築：

- 6～8 種。

消耗品：

- 基礎治療。
- 魔力恢復。
- 體力恢復。
- 其他合理消耗品。

材料：

- 木材。
- 石材。
- 礦石。
- 真菌。
- 古代遺物。
- 復活相關材料。

聚落：

- 至少一種完整小型城鎮模板。
- 可具有合理變體。

探索條件：

- 至少三種一般條件。
- Boss 條件。

復活：

- 神職 NPC 復活。
- 玩家自行復活。

根據地襲擊：

- 至少一種完整襲擊流程。

所有正式內容都應具有：

- 實際遊戲功能。
- 正式美術。
- 合理音效。
- 必要動畫。
- 資料定義。
- 測試。


============================================================
SECTION 33 — 程式架構
============================================================

Presentation Layer：

- Godot Nodes。
- Rendering。
- UI。
- Input。
- Camera。
- Animation。
- Audio。
- VFX。

Application Layer：

- Game Session。
- Commands。
- Queries。
- Workflows。
- Floor Transition。
- Death Workflow。
- Resurrection Workflow。
- Settlement Workflow。

Domain Layer：

- World。
- Characters。
- Combat。
- Abilities。
- Items。
- Inventory。
- Enemies。
- NPCs。
- Dungeon。
- Bases。
- Buildings。
- Graves。
- Events。

Infrastructure Layer：

- Persistence。
- Serialization。
- RNG。
- Content Loading。
- Logging。
- File Management。

原則：

- Domain Model 與 Godot Node 分離。
- 持久性實體不依賴 Scene 生命週期。
- 靜態 Definition 與動態 Instance 分離。
- 統一 Entity ID。
- 統一 Item ID。
- 統一 World State。
- 統一 Combat Event。
- 統一 Inventory Ownership。
- 統一 Save Interface。
- 清楚模組介面。
- 避免循環依賴。
- 避免大型 God Object。
- 避免不必要的 Singleton。
- 避免過早最佳化。
- 避免過度工程化。

不需要提前實作完整 ECS。

不需要提前實作完整 Event Sourcing。

核心邏輯應能脫離畫面測試。


============================================================
SECTION 34 — REPOSITORY 結構
============================================================

建議：

~/Projects/Project-Abyssal-Legacy/

    AGENTS.md
    README.md
    GAME_DESIGN.md
    MVP_SPEC.md
    ARCHITECTURE.md
    ROADMAP.md
    CHANGELOG.md
    HANDOFF.md
    project.godot

    .codex/
        config.toml
        agents/

    assets/
        art/
            characters/
            enemies/
            bosses/
            environments/
            tilesets/
            props/
            buildings/
            items/
            portraits/
            ui/
            vfx/
            lighting/
            palettes/

        audio/
            music/
            ambience/
            combat/
            creatures/
            ui/
            environment/

        fonts/

    art_source/
        concepts/
        candidates/
        spritesheets/
        animation_sources/
        palettes/
        generation_workflows/
        approved/

    scenes/
        main/
        world/
        floors/
        characters/
        enemies/
        bosses/
        npcs/
        buildings/
        items/
        ui/
        vfx/

    src/
        Domain/
        Application/
        Infrastructure/
        Presentation/

    data/
        items/
        enemies/
        bosses/
        affixes/
        talents/
        abilities/
        professions/
        buildings/
        recipes/
        floors/
        encounters/
        quests/
        events/

    tests/
        unit/
        integration/
        generation/
        persistence/
        combat/
        gameplay/
        e2e/
        visual/

    tools/
        art_pipeline/
        asset_validator/
        spritesheet_builder/
        animation_validator/
        map_generator/
        content_validator/
        save_inspector/
        balance_simulator/
        build/

    docs/
        art/
            ART_BIBLE.md
            ASSET_MANIFEST.md
            ANIMATION_GUIDE.md
            VISUAL_QA.md

        design/
        architecture/
        decisions/
        development/
            TASKS.md
            STATUS.md
            AGENT_EXECUTION_LOG.md
        testing/
        release/

    screenshots/
        development/
        visual_qa/
        release/

    builds/

可以根據實際架構調整。

不要為了符合目錄結構而建立大量空檔案。

所有正式素材必須清楚管理。

大型模型權重與不必要的生成快取，
不得直接提交至 Git。

重要生成流程與參數應保留，
以便後續重製。


============================================================
SECTION 35 — 美術資產管理
============================================================

建立：

docs/art/ASSET_MANIFEST.md

或適合的機器可讀 Manifest。

每個正式資產記錄：

- Asset ID。
- Asset Type。
- File Path。
- Responsible Agent。
- Source。
- Generation Method。
- Model。
- Prompt or Workflow。
- Seed（若可取得）。
- License。
- Dimensions。
- Frame Count。
- Animation Type。
- Palette。
- Review Status。
- Integration Status。

美術來源應可追溯。

不要虛構不存在的生成參數。

對於 AI 生成素材，
保存實際可取得的工作流程與設定。

對於第三方素材，
保存授權資訊。

正式素材應區分：

- Draft。
- Candidate。
- In Review。
- Approved。
- Integrated。
- Rejected。

Rejected 素材不得進入正式遊戲資產路徑。

美術候選可以保留於適當目錄。

但不要將大量無用候選打包至正式遊戲。


============================================================
SECTION 36 — 自動化美術驗證
============================================================

Technical Artist 應建立必要工具。

驗證：

- 圖片可讀取。
- PNG 格式。
- 尺寸。
- Alpha Channel。
- Sprite Sheet Grid。
- Frame Bounds。
- 動畫幀數。
- 透明背景。
- 重複幀。
- 不合理空白幀。
- Sprite Anchor。
- TileSet 尺寸。
- Atlas Region。
- Godot Import。
- 檔案命名。
- 資產引用。
- 缺失素材。
- 未使用素材。
- Placeholder 殘留。

可加入：

- 色盤統計。
- 邊緣品質檢查。
- 像素尺寸檢查。
- 幀間輪廓差異分析。
- 動畫角色中心漂移分析。
- Tile Seam Analysis。

自動化工具不能取代美術審查。

最終仍需實際查看畫面。

不得因為圖片通過格式檢查，
便宣稱藝術品質合格。


============================================================
SECTION 37 — 開發執行策略
============================================================

不要採用：

先由單一 Agent 完成整個程式，
最後再隨便找一個 Agent 製作素材。

必須採用多條工作流同步推進。

Engineering Track：

- 核心架構。
- 戰鬥。
- 迷宮。
- 世界持久性。
- RPG。
- NPC。
- 根據地。
- 死亡。
- 復活。
- 五層內容。

Art Track：

- Art Direction。
- Character Concepts。
- Environment Concepts。
- Palette。
- TileSet。
- Character Sprites。
- Monster Sprites。
- Animations。
- Boss。
- VFX。
- UI。
- Visual Polish。

Audio Track：

- 主題音樂。
- 環境音。
- 戰鬥音效。
- Boss 音樂。
- UI 音效。
- 復活音效。

Design Track：

- 遊戲循環。
- 戰鬥節奏。
- 地圖節奏。
- RPG 數值。
- 遭遇設計。
- 世界觀。
- 新手體驗。

QA Track：

- 測試基礎。
- 功能測試。
- 生成測試。
- 存檔測試。
- 實際遊玩。
- 美術審查。
- 最終驗收。

各工作流必須持續整合。

Art Director 與 Gameplay Designer
必須與 Engineering Team 協作。

例如：

Combat Engineer 定義攻擊狀態。

Animation Artist 根據攻擊狀態製作動畫。

VFX Artist 根據命中時機製作特效。

Sound Designer 根據命中時機製作音效。

Gameplay QA 實際測試手感。

Art QA 檢查畫面一致性。

PM 統一整合。

不得讓各 Agent 彼此獨立完成不相容成果。


============================================================
SECTION 38 — AGENT 任務格式
============================================================

每次分派實際任務時包含：

Task ID:
Title:
Objective:
Context:
Dependencies:
Owned Modules:
Allowed Files:
Required Interfaces:
Art Requirements:
Gameplay Requirements:
Acceptance Criteria:
Required Tests:
Expected Deliverables:
Out of Scope:
Known Risks:

Agent 完成後應回報：

- Task ID。
- 實作摘要。
- 實際修改檔案。
- 新增介面。
- 美術成果。
- 測試成果。
- 已知問題。
- 尚未完成事項。
- 依賴變化。
- 整合注意事項。

PM 必須：

- 查看實際成果。
- 審查程式碼。
- 查看實際美術。
- 執行必要測試。
- 整合成果。
- 修正衝突。
- 退回不合格成果。

不能只因 Agent 宣稱完成，
便標記為 DONE。


============================================================
SECTION 39 — 開發里程碑
============================================================

Milestone 不代表需要向我回報。

完成後自動進入下一階段。


------------------------------------------------------------
M0 — Environment & Team Initialization
------------------------------------------------------------

- 檢查 Repository。
- 檢查既有成果。
- 確認原生 Multi-Agent。
- 確認 GPT-6 Luna。
- 建立實際 Agents。
- 檢查 Godot。
- 檢查 .NET。
- 檢查 DGX Spark。
- 檢查 GPU 工具。
- 建立任務依賴。
- 建立模組所有權。
- 建立美術工作流。
- 建立 QA 工作流。


------------------------------------------------------------
M1 — Art Direction & Technical Foundation
------------------------------------------------------------

Engineering：

- 核心 Domain Model。
- Entity ID。
- World State。
- Item Ownership。
- Save Contract。
- Combat Contract。
- Floor Contract。

Art：

- Art Bible。
- 原創藝術方向。
- 色盤。
- 角色概念。
- 魔物概念。
- 第一層場景概念。
- UI 概念。
- 動畫規範。

Technical Art：

- 素材生成 Pipeline。
- DGX Spark 工作環境。
- Sprite Sheet Import。
- TileSet Import。
- 資產驗證工具。


------------------------------------------------------------
M2 — High-quality Combat Vertical Slice
------------------------------------------------------------

完成一個具有正式美術的戰鬥場景。

必須具有：

- 精緻玩家角色。
- 正式地牢 TileSet。
- 玩家移動動畫。
- 玩家攻擊動畫。
- 至少一種精緻近戰敵人。
- 至少一種遠程敵人。
- 敵人動畫。
- 近戰武器。
- 遠程武器。
- 閃避。
- HP / MP / SP。
- 命中回饋。
- 戰鬥 VFX。
- 戰鬥音效。
- 正式 HUD。
- 光照。
- 實際戰鬥手感。

此階段不允許只交付方塊原型。

工程測試可使用 Placeholder，
但 M2 驗收必須使用正式美術。


------------------------------------------------------------
M3 — Procedural Dungeon & First Floor
------------------------------------------------------------

- Floor 0。
- Floor 1。
- 程序化地圖。
- 房間模板。
- 探索條件。
- 樓層固定。
- 重新生成。
- 地圖裝飾。
- 第一層完整美術。
- 第一層完整戰鬥遭遇。
- 第一層新手體驗。


------------------------------------------------------------
M4 — RPG, Loot & Persistent World
------------------------------------------------------------

- 角色建立。
- 隨機天賦。
- 隨機屬性。
- 角色成長。
- 技能。
- 裝備。
- 詞綴。
- 物品所有權。
- 背包 UI。
- 道具美術。
- 自動保存。
- 世界持久性。


------------------------------------------------------------
M5 — Death & Legacy
------------------------------------------------------------

- 死亡流程。
- 死亡動畫。
- 死亡畫面。
- 墓碑。
- 墓碑美術。
- 魔物掠奪。
- 魔物裝備。
- 新角色。
- 世界紀事。
- Spatial Anchor。
- 死亡交易一致性。


------------------------------------------------------------
M6 — Settlement & NPC
------------------------------------------------------------

- 建造。
- 正式建築美術。
- 根據地判定。
- NPC。
- NPC 美術。
- NPC 動畫。
- 招募。
- NPC 死亡。
- NPC 遺骸。
- 根據地襲擊。
- 城鎮。
- 根據地持久性。


------------------------------------------------------------
M7 — Resurrection
------------------------------------------------------------

- 神職 NPC。
- 玩家神職能力。
- 復活材料。
- 墓碑回收。
- 復活儀式。
- 復活 VFX。
- 復活動畫。
- 復活音效。
- 角色共存。
- 角色切換。
- 復活交易一致性。


------------------------------------------------------------
M8 — Floors 2–4 Content Completion
------------------------------------------------------------

- 哥布林占領區。
- 幽暗洞窟。
- 亡者遺跡。
- 各樓層專屬 TileSet。
- 各樓層專屬環境裝飾。
- 各樓層專屬敵人。
- 各樓層探索條件。
- 裝備與資源分布。
- 神職相關內容。
- 傳送系統。
- 完整視覺整合。


------------------------------------------------------------
M9 — Floor 5 & Boss
------------------------------------------------------------

- 第五層完整場景。
- 深淵聖殿。
- 精英遭遇。
- Boss Arena。
- 精緻 Boss 美術。
- Boss 動畫。
- 多階段 Boss AI。
- Boss VFX。
- Boss 音樂。
- Boss 音效。
- Boss 戰利品。
- MVP Completion。


------------------------------------------------------------
M10 — Art & Gameplay Polish
------------------------------------------------------------

- 所有正式素材審查。
- 所有動畫審查。
- 所有 TileSet 審查。
- 所有 UI 審查。
- 所有光照審查。
- 所有 VFX 審查。
- 所有音效審查。
- 遊戲手感改善。
- 戰鬥平衡。
- 探索節奏。
- 新手體驗。
- 死亡代價。
- 復活價值。
- 效能最佳化。
- 移除所有正式版本 Placeholder。

此階段不能被省略。


------------------------------------------------------------
M11 — Independent QA & Release
------------------------------------------------------------

- 完整功能測試。
- 完整五層通關。
- 死亡復活 E2E。
- 根據地襲擊 E2E。
- 存檔復原。
- 美術 QA。
- UI QA。
- 實際遊玩。
- Bug Fix。
- Release Build。
- Export。
- 啟動驗證。
- 最終交付。

只有完成最終驗收後，
才可以向我回報已完成。


============================================================
SECTION 40 — 測試要求
============================================================

40.1 Unit Tests

至少測試：

- 傷害計算。
- 抗性。
- 護甲。
- 暴擊。
- 攻擊狀態。
- 異常狀態。
- Ability Trigger。
- 連鎖限制。
- 隨機天賦。
- 裝備生成。
- 魔物生成。
- RNG。
- 物品所有權。
- 根據地判定。
- 死亡。
- 復活。


40.2 Integration Tests

至少測試：

- 樓層生成。
- 樓層重新生成。
- 樓層固定。
- Spatial Anchor。
- 角色死亡。
- 墓碑生成。
- 魔物掠奪。
- 魔物裝備。
- NPC 招募。
- NPC 死亡。
- 根據地保存。
- 根據地襲擊。
- 復活。
- 角色切換。
- 傳送。
- 自動保存。


40.3 Generation Stress Tests

目標：

至少 1,000 個不同生成案例。

涵蓋第 1～5 層。

包含：

- 普通地圖。
- 已錨定根據地。
- 墓碑。
- 持久性魔物。
- 城鎮。
- 傳送陣。
- 探索條件。

驗證：

- 連通性。
- 可抵達性。
- 合法位置。
- 無限重試保護。
- 保底生成。
- 生成效能。

記錄實際測試數量。

不得虛構結果。


40.4 Persistence Tests

測試：

- 正常退出。
- 重新啟動。
- 存檔失敗。
- 死亡交易中斷。
- 復活交易中斷。
- 物品轉移中斷。
- 樓層重新生成中斷。
- 存檔復原。

驗證：

- Item ID 唯一性。
- Character ID 唯一性。
- Grave ID 唯一性。
- ActiveCharacter 有效性。
- 樓層固定狀態。
- 根據地持久性。
- NPC 持久性。


40.5 Combat Tests

驗證：

- 一次攻擊不重複無限命中。
- 投射物不穿越有效牆壁。
- 閃避消耗。
- 格擋消耗。
- 傷害限制。
- 死亡事件唯一性。
- 擊殺事件唯一性。
- 詞綴效果。
- 魔物使用玩家裝備。
- 連鎖觸發上限。
- 異常狀態上限。


40.6 Visual Tests

驗證：

- 所有 Sprite 正常顯示。
- 無缺失 Texture。
- 無 Placeholder。
- 無錯誤透明背景。
- 無明顯 Tile Seam。
- 動畫正常播放。
- 動畫方向正確。
- 攻擊動畫與判定一致。
- 光照正常。
- UI 不重疊。
- 文字不截斷。
- 道具圖示正確。
- Boss 動畫正常。
- 死亡動畫正常。
- 復活動畫正常。

必須保存實際遊戲截圖。

截圖必須來自遊戲執行畫面。

不得使用概念圖冒充遊戲截圖。


============================================================
SECTION 41 — 實際遊玩驗收
============================================================

自動化測試通過，
不代表遊戲具有遊戲性。

必須進行實際遊玩驗證。

優先使用當前環境可用的：

- Godot GUI。
- Desktop Automation。
- Input Automation。
- Screenshot Capture。
- Video Capture。
- 遊戲內測試控制器。
- 可重現的 Gameplay Test Harness。

實際操作：

- 移動。
- 瞄準。
- 攻擊。
- 閃避。
- 格擋。
- 拾取。
- 裝備。
- 探索。
- 建造。
- NPC 對話。
- 招募。
- 死亡。
- 墓碑回收。
- 復活。
- 傳送。
- Boss 戰。

不得只呼叫 Domain Methods，
便宣稱已完成實際遊玩。

Debug Tools 可以輔助測試。

但正常遊戲流程必須可以完成。

不得要求玩家使用 Debug Console 才能通關。


41.1 E2E Scenario A — 完整傳承

1. 建立新世界。
2. 建立角色 A。
3. 從入口開始。
4. 進入第一層。
5. 與魔物戰鬥。
6. 取得裝備。
7. 建立根據地。
8. 放置儲物箱。
9. 保存物品。
10. 招募 NPC。
11. 招募神職 NPC。
12. 進入第二層。
13. 被哥布林擊殺。
14. 哥布林取得角色 A 武器。
15. 生成墓碑。
16. 建立角色 B。
17. 從入口開始。
18. 返回原根據地。
19. 確認建築仍存在。
20. 確認 NPC 仍存在。
21. 確認儲物箱內容一致。
22. 進入重新生成的第二層。
23. 找到角色 A 墓碑。
24. 找到持有角色 A 武器的哥布林。
25. 擊敗哥布林。
26. 找回原武器。
27. 回收墓碑。
28. 返回根據地。
29. 取得復活材料。
30. 透過神職 NPC 復活角色 A。
31. 確認角色 A 與 B 共存。
32. 將原武器交還角色 A。
33. 切換角色。
34. 關閉遊戲。
35. 重新啟動。
36. 驗證世界狀態一致。


41.2 E2E Scenario B — 玩家自行復活

1. 角色 A 死亡。
2. 建立角色 B。
3. 未招募復活神職 NPC。
4. 角色 B 學習神職能力。
5. 找回角色 A 墓碑。
6. 取得復活材料。
7. 自行完成復活。
8. 驗證角色共存。
9. 驗證物品一致性。


41.3 E2E Scenario C — 根據地襲擊

1. 建立根據地。
2. 招募居民。
3. 保存根據地。
4. 觸發合理襲擊。
5. 收到警告。
6. 魔物抵達。
7. 魔物攻擊門或居民。
8. 玩家參與防禦。
9. NPC 參與防禦。
10. 建築受損。
11. 驗證 NPC 死亡與遺骸流程。
12. 襲擊結束。
13. 修復根據地。
14. 保存。
15. 重新載入。
16. 驗證世界狀態。


41.4 E2E Scenario D — 完整五層通關

1. 建立新世界。
2. 建立角色。
3. 從入口開始。
4. 探索第一層。
5. 完成第一層條件。
6. 進入第二層。
7. 完成第二層內容。
8. 進入第三層。
9. 完成第三層內容。
10. 進入第四層。
11. 完成第四層內容。
12. 取得適合裝備與能力。
13. 啟用傳送陣。
14. 進入第五層。
15. 與精英魔物戰鬥。
16. 進入 Boss Arena。
17. 完成 Boss 第一階段。
18. 完成 Boss 第二階段。
19. 擊敗 Boss。
20. 取得戰利品。
21. 固定第五層。
22. 顯示 MVP Completion。
23. 返回根據地。
24. 繼續遊玩。
25. 保存並重新載入。

以上流程必須可透過正常遊戲機制完成。


============================================================
SECTION 42 — 遊戲性品質審查
============================================================

Gameplay QA 不得只檢查功能是否存在。

必須評估：

- 移動是否流暢。
- 攻擊是否有重量。
- 閃避是否可靠。
- 敵人是否具有可理解行為。
- 敵人攻擊是否公平。
- 武器是否有差異。
- 裝備是否值得探索。
- 角色成長是否有感。
- 地圖是否有探索價值。
- 樓層是否具有差異。
- NPC 是否有存在感。
- 根據地是否具有價值。
- 死亡是否具有代價。
- 復活是否具有意義。
- Boss 是否具有挑戰性。
- UI 是否容易理解。
- 美術是否提升沉浸感。
- 音效是否提升戰鬥感。
- 遊戲是否存在明顯無聊的重複流程。

每次 Playtest 後：

1. 記錄問題。
2. 排定優先級。
3. 分派 Agent。
4. 修正。
5. 重新測試。

不要因為功能已經存在，
便停止改善遊戲體驗。


============================================================
SECTION 43 — 美術最終驗收
============================================================

Art Director 與 Independent Art Reviewer
必須實際審查：

- 主選單。
- 角色建立。
- 玩家角色。
- 所有主要魔物。
- 所有主要 NPC。
- 所有武器。
- 所有正式道具圖示。
- 所有建築。
- Floor 0。
- Floor 1。
- Floor 2。
- Floor 3。
- Floor 4。
- Floor 5。
- Boss。
- 戰鬥動畫。
- 死亡動畫。
- 復活動畫。
- 光照。
- VFX。
- HUD。
- 背包。
- 建造 UI。
- 對話 UI。
- 死亡 UI。
- Boss UI。
- 世界紀事。
- MVP Completion。

必須從實際遊戲截圖與動畫中審查。

不得只查看資產資料夾。

不得只查看單張概念圖。

美術驗收維度：

A. 原創性。
B. 像素品質。
C. 角色辨識度。
D. 動畫品質。
E. 場景細節。
F. 視覺一致性。
G. 色彩與光影。
H. UI 品質。
I. 戰鬥可讀性。
J. 整體沉浸感。

可使用 1～5 分的內部審查尺度。

但分數必須附具體理由。

任何明顯不合格的主要美術資產，
必須退回修正。

不得透過虛構高分宣稱品質達標。

最終美術報告應包含：

- 實際審查的素材。
- 實際遊戲截圖。
- 發現的問題。
- 已完成的修正。
- 尚存的限制。

品質評估具有主觀性。

不得將內部評分冒充 Product Owner 的驗收。


============================================================
SECTION 44 — 效能與技術品質
============================================================

遊戲應能在目前開發機器上流暢執行。

目標：

合理情況下維持穩定 60 FPS。

實際目標依硬體與畫面複雜度驗證。

需要處理：

- Texture Memory。
- Sprite Atlas。
- Draw Calls。
- Particle Count。
- Lighting Cost。
- Navigation Cost。
- AI Update Cost。
- Scene Loading。
- Save Latency。
- Garbage Collection。
- Memory Growth。

不得為了效能，
直接刪除所有光照、動畫與視覺細節。

應優先使用合理最佳化：

- Texture Atlas。
- Object Pooling。
- Simulation Tiers。
- Visibility Culling。
- 合理粒子上限。
- 分批 AI 更新。
- 資料快取。
- 場景管理。

非當前樓層不需要完整即時 AI 模擬。

遊戲關閉時不需要背景世界模擬。


============================================================
SECTION 45 — DEFINITION OF DONE
============================================================

任何任務不得只因為：

- 已經寫了程式碼。
- 已經建立檔案。
- 已經生成圖片。
- 已經建立 Agent。
- 已經寫了文件。
- 已經完成計畫。

便標記 DONE。

工程功能完成條件：

- 實際實作。
- 已整合。
- 可編譯。
- 測試通過。
- 無已知阻斷性問題。
- 相關資料可保存。
- 已審查。

美術功能完成條件：

- 正式素材存在。
- 符合 Art Bible。
- 已完成必要後處理。
- 已完成必要動畫。
- 已整合至遊戲。
- 已實際查看遊戲畫面。
- 已經 Art Director 審查。
- 已經獨立美術 QA 審查。
- 無明顯 AI 生成瑕疵。
- 無 Placeholder。

遊戲內容完成條件：

- 玩家可以正常遊玩。
- 具有實際遊戲功能。
- 具有正式美術。
- 具有合理音效。
- 具有操作回饋。
- 已進行必要 Playtest。

未實際驗證的功能，
必須標記為未驗證。

不得假造完成狀態。


============================================================
SECTION 46 — 不屬於本階段的功能
============================================================

MVP 暫不要求：

- 多人連線。
- 無限樓層。
- 大型勢力戰爭。
- 完整外交。
- 完整動態經濟。
- NPC 繁衍。
- 世代模擬。
- 自然老化。
- 完整飢餓與口渴系統。
- 完整精神系統。
- 部位傷害。
- 逐像素物理。
- 大規模環境破壞。
- 高階時間能力。
- 高階空間能力。
- 大規模召喚軍團。
- 完整大型職業樹。
- 大量種族。
- LLM 驅動 NPC。
- 完整 Mod SDK。
- 跨樓層完整即時 AI 模擬。

可以保留合理擴充介面。

但不要為未來功能建立過度複雜的架構。

本階段應將資源集中於：

- 第一至第五層。
- 精緻像素美術。
- 完整戰鬥。
- 完整探索。
- 完整死亡與復活。
- 完整根據地。
- 完整世界持久性。
- 真正可玩的遊戲。


============================================================
SECTION 47 — 文件與 SESSION 持久化
============================================================

必須持續維護：

AGENTS.md
GAME_DESIGN.md
MVP_SPEC.md
ARCHITECTURE.md
ROADMAP.md
HANDOFF.md
docs/development/TASKS.md
docs/development/STATUS.md
docs/development/AGENT_EXECUTION_LOG.md
docs/art/ART_BIBLE.md
docs/art/ASSET_MANIFEST.md
docs/art/VISUAL_QA.md

重要架構決策保存至：

docs/decisions/

任務狀態：

BACKLOG
READY
IN_PROGRESS
BLOCKED
IN_REVIEW
TESTING
DONE

所有中途進度寫入 Repository。

不需要主動向我報告。

跨 Session 時，
必須能透過 Repository 恢復工作。

不得只依賴聊天 Context。

HANDOFF.md 應包含：

- 目前 Milestone。
- 已完成工作。
- 未完成工作。
- Agent 狀態。
- 重要架構決策。
- 美術方向。
- 已批准素材。
- 尚未批准素材。
- GPU 工作狀態。
- Build 狀態。
- Test 狀態。
- 已知 Bug。
- 下一步。


============================================================
SECTION 48 — GIT 與協作
============================================================

使用 Git。

依環境支援：

- Feature Branches。
- Git Worktrees。
- 模組所有權。
- 清楚的 Commit。

避免多個 Agents 同時修改相同核心檔案。

共用架構確立後，
再進行大規模平行開發。

Commit 可使用：

feat(combat):
feat(dungeon):
feat(legacy):
feat(settlement):
feat(npc):
feat(persistence):
art(character):
art(environment):
art(animation):
art(boss):
art(ui):
audio(combat):
fix():
test():
docs():

不得：

- 覆蓋未知使用者修改。
- 執行破壞性 Git 操作。
- 刪除未知用途資料。
- 提交敏感資訊。
- 提交私人憑證。
- 自行公開 Repository。
- 自行發布遊戲。
- 虛構 Commit 或測試證據。


============================================================
SECTION 49 — 最終交付物
============================================================

只有完成可供我實際試玩的 MVP 後，
才進行正式交付。

交付內容：

1. 完整遊戲原始碼。

2. 正式 Godot 專案。

3. 第 1～5 層完整可玩 MVP。

4. 正式像素美術資產。

5. 原創角色素材。

6. 原創魔物素材。

7. 原創 Boss 素材。

8. 完整必要角色動畫。

9. 完整必要魔物動畫。

10. 各樓層正式 TileSet。

11. 正式 UI。

12. 正式 VFX。

13. 正式音樂與音效。

14. 完整世界持久性。

15. 完整死亡與復活流程。

16. 完整根據地與 NPC 流程。

17. 測試程式碼。

18. 測試結果。

19. 美術品質審查報告。

20. Agent 實際執行紀錄。

21. 可重現的 Build 流程。

22. 可執行桌面遊戲版本。

23. 遊戲操作說明。

24. 已知問題清單。

25. 後續開發交接文件。

26. 實際遊戲截圖。

27. 若環境支援，
    提供實際遊戲錄影。

28. 美術生成工作流程。

29. 美術資產 Manifest。

30. 可供後續擴充的專案結構。

正式專案：

~/Projects/Project-Abyssal-Legacy/

建議 Release 路徑：

~/Projects/Project-Abyssal-Legacy/builds/

必須提供明確的遊戲啟動方式。

優先提供可以直接執行的遊戲。

不得只要求我自行研究如何編譯。


============================================================
SECTION 50 — 最終回報格式
============================================================

只有完成後才使用此格式。

# Project Abyssal Legacy — MVP Release

## 遊戲位置

正式專案路徑。

可執行遊戲路徑。

啟動方式。

## 實際完成內容

說明第 1～5 層可玩的內容。

## 美術成果

說明：

- 藝術方向。
- 角色美術。
- 魔物美術。
- Boss 美術。
- 動畫。
- TileSet。
- UI。
- VFX。
- 光照。
- 音效。
- 實際素材數量。
- 實際美術審查結果。

## 實際遊戲畫面

提供：

- 主選單截圖。
- 第一層截圖。
- 第二層截圖。
- 第三層截圖。
- 第四層截圖。
- 第五層截圖。
- 戰鬥截圖。
- 根據地截圖。
- 復活截圖。
- Boss 截圖。

必須是真實遊戲畫面。

不是概念圖。

## Multi-Agent 執行成果

說明：

- 實際建立的 Agents。
- 實際使用的模型。
- 實際專業分工。
- 實際完成任務。
- 整合結果。

## DGX Spark 使用成果

說明：

- 實際使用的 GPU 工作。
- 使用的生成工具。
- 生成的美術類型。
- 素材後處理。
- 最終整合成果。

若未使用 DGX Spark，
如實說明原因。

## 測試結果

說明：

- Unit Tests。
- Integration Tests。
- Generation Tests。
- Persistence Tests。
- E2E Tests。
- Actual Playtests。
- Visual QA。
- Build Tests。

清楚區分：

- Passed。
- Failed。
- Skipped。
- Not Verified。

## 已知限制

如實列出。

不得隱藏未驗證功能。

不得將重大缺失描述為無關緊要的小問題。

## 操作說明

提供完整操作方式。

## 建議試玩流程

提供可以體驗核心遊戲循環的流程。

最終回報的目的，
是讓我直接開始試玩。

不是再向我提出下一份開發計畫。


============================================================
SECTION 51 — 唯一允許的中途阻礙回報
============================================================

若確實無法建立 GPT-6 Luna Subagents：

停止不符合要求的單 Agent 替代開發。

回報：

- 實際 Codex 環境。
- 實際 Agent 工具。
- 嘗試建立的 Agent。
- 嘗試指定的模型。
- 實際錯誤。
- 是否可以建立其他模型的 Agent。
- 為何無法建立指定模型。
- 需要處理的具體限制。

不得：

- 自行改用其他模型。
- 假裝模型正確。
- 假裝已建立 Agents。
- 繼續以單 Agent 方式完成全部開發。

這是唯一允許的主動中途回報情況。

其他普通開發問題，
自行解決。


============================================================
SECTION 52 — 現在立即開始
============================================================

收到本文件後，
不要只回覆理解了。

不要只提供計畫。

不要詢問是否開始。

不要要求我再次確認需求。

不要先交付另一個簡陋 Demo。

立即實際執行。

第一步：

檢查原生 Codex Multi-Agent 能力。

確認可以建立使用 GPT-6 Luna 的 Subagents。

第二步：

檢查正式專案：

~/Projects/Project-Abyssal-Legacy/

安全保存既有原型。

第三步：

建立實際的初始 Agent 團隊。

至少涵蓋：

- Core Architecture。
- Combat。
- Dungeon。
- Art Director。
- Character Art。
- Environment Art。
- Technical Art。
- QA。

依實際並行限制分批啟動。

第四步：

檢查：

ssh dgx-spark

評估 GPU 與圖像生成環境。

建立合適的美術生成 Pipeline。

第五步：

由 Art Director 建立正式藝術方向。

由 Character Artist、
Environment Artist、
Creature Artist、
Animation Artist、
Technical Artist
協作建立實際美術成果。

不要等待所有工程系統完成後，
才開始美術。

第六步：

建立共用架構。

建立可整合的模組介面。

開始平行工程開發。

第七步：

完成具有正式美術、
動畫、音效、光照及戰鬥回饋的 Vertical Slice。

第八步：

持續完成第 1～5 層所有核心系統。

第九步：

進行完整遊戲測試。

進行完整美術審查。

修正所有重要問題。

第十步：

製作正式 Release Build。

實際啟動 Release Build。

完成正常遊戲流程驗證。

最後：

只有當遊戲真正準備好讓我試玩時，
才向我交付。


============================================================
SECTION 53 — 最終品質宣言
============================================================

我不是要求你最快完成一個能夠執行的程式。

我是要求你帶領一個真正的 Multi-Agent 團隊，
在第 1～5 層的有限範圍內，
最大化製作一款真正的遊戲。

尤其是美術。

不要將像素美術簡化。

不要將動畫簡化為靜態圖片。

不要將場景簡化為色塊。

不要將 UI 簡化為測試面板。

不要將 Boss 簡化為大型普通敵人。

不要將復活簡化為資料庫狀態切換。

不要將根據地簡化為一個標記。

不要將世界持久性簡化為幾個變數。

不要將 Multi-Agent 簡化為角色扮演。

我希望看到：

你與所有 GPT-6 Luna Subagents，
透過實際協作、專業分工、
GPU 運算資源、美術生成、
工程開發、反覆審查與實際遊玩，
所能製作出的最高品質成果。

如果一個素材不好：

重做。

如果一個動畫不好：

修正。

如果一個系統不好：

改善。

如果一個戰鬥不好玩：

重新設計。

如果一個場景缺乏氣氛：

增加細節。

如果一個 Agent 的成果不合格：

退回並要求改善。

不要因為第一次結果不理想，
便降低標準。

不要因為這是 MVP，
便降低藝術品質。

控制範圍。

維持品質。

完成遊戲。

You are the producer.

You are responsible for the team.

The agents are real developers and artists.

The art must be original, detailed, coherent,
animated, integrated, and polished.

The game must be playable.

The world must persist.

Death must matter.

Resurrection must matter.

The player must feel that this is a real game.

Minimum scope.

Maximum craftsmanship.

The character may die.

The world remembers.

BEGIN ACTUAL MULTI-AGENT DEVELOPMENT NOW.