# Proposal

## Why

課業諮詢（FR-09）依賴外部 LLM 服務，實測時學校服務太慢，還有同時請求數上限；Gemini Flash 也會長時間沒有回應。品質和速度都不在我們能控制的範圍，展示時風險高，還要另外管理金鑰。使用者決定移除整個課業諮詢功能，系統只保留畢業進度、修課紀錄、全校共同項目與預選排課。

## What Changes

- **BREAKING** 移除全站右下角的「課業諮詢」聊天框，以及 `POST /api/chat`（串流問答）。
- 移除後端問答服務：問題理解、知識段落檢索、LLM 用戶端（OpenAI 相容、Anthropic）、發問次數限制，以及設定區段 `LLM`。
- 移除只給問答檢索用的法規條文資料：`RegulationArticle` 資料表（以新 migration 刪除）、`regulations.json`、`dept-aliases.json`。
- **BREAKING** `GET /api/meta/departments` 拿掉只給聊天框用的 `admissionYears` 欄位，系所清單本身保留（註冊、基本資料、修課紀錄仍會用到）。
- 首頁主視覺由三幕改為兩幕（學分圓環、週課表），功能介紹由三段改為兩段，拿掉「三份法規、89 條」的數字。
- 帳號設定的「清除這台瀏覽器的資料」只清除預排課表。
- 刪除問答相關測試、題庫與評測文件，更新 ARCHITECTURE.md。
- UML：刪除 02-7 活動圖與 04-2 循序圖，修改 01 使用案例、03 類別、05 部署、07 元件圖，並更新製圖說明。
- 需求文件：FR-09、BR-06、QR-04 與測試案例 T-14、T-15 標示「已移除」，保留編號以維持追溯；依賴 BR-06③ 的未知事項改為直接引用學則。
- 放棄未完成的 change `add-openai-compatible-llm`（不封存）；`add-theme-toggle-and-english-ui` 拿掉「英文模式的課業諮詢」。

## Capabilities

### New Capabilities

（無）

### Modified Capabilities

- `academic-advising-chat`：移除全部 9 條需求，這個能力不再存在。
- `landing-page`：首頁介紹兩項功能、主視覺改為兩幕。
- `student-account`：「清除這台瀏覽器的資料」不再提到對話紀錄。

## Impact

- **後端**：`Controllers/ChatController.cs`、`Services/Chat/`（14 個檔案）、`Program.cs`、`MetaController.cs`、`Entities.cs`、`SafinalContext.cs`、`DbSeeder.cs`、`Data/Seed/regulations.json`、`dept-aliases.json`，新增一個 migration。
- **測試**：刪除 6 個問答測試檔、`ChatQuestionBank.cs` 與 `chat-question-bank.json`；`ChatFakes.cs` 的 `FakeTime` 搬到共用檔案；修改 `LocalizationTests`、`SeederTests`、`RealSeedRig`、`MetaDepartmentsTests` 與測試專案檔。
- **前端**：刪除 `src/chat/`、`home/VignetteChat.tsx`；修改 `AppShell`、`SettingsPage`、`api/resources.ts`、`api/types.ts`、`ui/Icons.tsx`、首頁動畫檔、i18n 兩個語言檔與 `check-i18n.mjs`。
- **API**：`POST /api/chat` 消失，`/api/meta/departments` 少一個欄位，`api.429` 的文字改成不提發問。
- **文件**：`ARCHITECTURE.md`，刪除 `chat-llm-eval.md`、`chat-llm-eval-low.md`。
- **UML 與需求文件**：見上方。
- **設定**：使用者自行刪除使用者祕密裡的 `LLM` 區段（含金鑰）。
- **不更動**：W3、W4 學習單與 `HANDOFF.md` 是已繳交或使用者正在編輯的文件，不在這次範圍；封存的歷史 change 不動。
