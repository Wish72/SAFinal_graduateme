## Context

課業諮詢（FR-09）分散在後端、前端、資料、測試、文件、UML 與需求文件。盤點結果：

- **後端**：`ChatController`、`Services/Chat/` 14 個檔案、`Program.cs` 第 104～119 行的註冊與第 126～128 行的啟動紀錄。沒有任何 LLM 專用的 NuGet 套件。
- **法規條文資料**：`RegulationArticle` 資料表、`regulations.json`，唯一的讀取者是 `KnowledgeIndexProvider`。預選排課的學分上下限（BR-07）寫死在 `schedule.ts`，不讀這份資料。
- **`dept-aliases.json`**：只給問答的系所偵測用；`dept-names-en.json` 是共用的，保留。
- **`GET /api/meta/departments`**：註冊、基本資料、修課紀錄都在用；只有 `admissionYears` 欄位是聊天框專用。
- **首頁**：主視覺第 3 幕（對話泡泡）、第 3 段功能介紹、「89 條法規」數字。
- **測試**：`ChatFakes.cs` 裡的 `FakeTime` 也被帳號與基本資料測試使用。

## Goals / Non-Goals

**Goals:**
- 系統不再有任何課業諮詢入口、API 或 LLM 呼叫，也不需要任何金鑰。
- 移除後建置、測試、lint 全部通過，其他功能行為不變。
- 規格、ARCHITECTURE、UML、需求文件與程式一致。

**Non-Goals:**
- 不改寫已繳交的 W3、W4 學習單與 `HANDOFF.md`。
- 不修改封存的歷史 change 與舊的 migration。
- 不處理 `SAFinal/publish/` 等建置產物；下次發佈時重新建置即可。

## Decisions

### D1. 法規條文資料一併移除，以新 migration 刪表
唯一讀取者是問答服務，留著只會讓資料庫與種子資料多一份沒人用的資料。新增 migration `DropRegulationArticles`，不修改 `InitialCreate`。
- 替代方案：保留資料表以備日後使用。不採用：沒有任何畫面或規則使用，日後需要時再從 git 紀錄恢復即可。

### D2. `/api/meta/departments` 拿掉 `admissionYears`
這個欄位只為聊天框的年度選單而加，保留會讓 API 契約帶著沒有用途的欄位。連同 `MetaDepartmentsTests` 中只測這個欄位的部分一起移除，ARCHITECTURE 同步更新。

### D3. 首頁改為兩幕
主視覺時間軸拿掉第 3 幕，循環長度從 16 秒改為第 2 幕結束的時間點（約 10.1 秒），靜態圖拿掉對話泡泡與條號標籤。功能介紹刪除第 3 段，統計數字拿掉法規條文那一項。版面調整用 `impeccable` 檢查，強調色規則不變。

### D4. 瀏覽器中殘留的對話紀錄
已用過聊天框的瀏覽器裡還會有 `safinal.chat.v1` 等鍵。「清除這台瀏覽器的資料」仍一併清掉這些舊鍵，但畫面文字只說預排課表。這樣不需要另外寫一段一次性的清理程式。

### D5. 需求文件保留編號、標示已移除
FR-09、BR-06、QR-04、T-14、T-15 的位置改為「（已移除）」並寫一句原因。不重新編號，避免 FR-10、FR-11 等既有引用全部錯位。各類數量說明同步改，例如「功能需求 11 條，其中 1 條已移除」。第 126 行未知事項原本「依 BR-06③ 以學則為準」，改為直接寫「以學則為準」。

### D6. UML 保留檔名編號
刪除 02-7 與 04-2 的三種格式檔案。其餘活動圖不改檔名，以免牽動說明文件與報告引用，只把標題的「n / 10」改為「n / 9」。01、03、05、07 移除 LLM 角色、問答使用案例、`RegulationArticle`／`KnowledgeChunk` 類別、聊天元件與 LLM 節點，重新產生 svg 與 png。

### D7. 其他進行中的 change
- `add-openai-compatible-llm`：整個 change 都是問答，直接刪除資料夾，不封存。
- `add-theme-toggle-and-english-ui`：刪除其 delta 裡的「英文模式的課業諮詢」需求、design D5，以及 tasks 中提到課業諮詢的項目，其餘照舊。

## Risks / Trade-offs

- **[刪表無法復原資料]**：法規資料原本就由 `regulations.json` 匯入，可從 git 紀錄恢復，資料庫不會遺失使用者資料。
- **[前端快取舊版]**：舊版前端還在時呼叫 `/api/chat` 會得到 404。部署時前後端同時更新即可。
- **[其他未 commit 的修改]**：工作區還有首頁、i18n、預選排課等其他未 commit 的修改，實作時要在這些檔案上疊加修改，不可整檔覆蓋或還原。

## Migration Plan

1. 先移除前端入口，再移除後端 API 與服務，最後刪資料表與資料檔，每一步都能建置。
2. 部署時執行 migration 刪除 `RegulationArticles` 資料表。
3. 使用者自行刪除使用者祕密中的 `LLM` 區段。
4. 回復方式：還原這個 change 的 commit，並重新執行 migration。
