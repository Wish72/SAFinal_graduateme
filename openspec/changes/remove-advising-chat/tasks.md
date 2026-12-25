## 1. 前端

- [x] 1.1 刪除 `src/chat/`（ChatWidget、chat.css、chatStore），移除 `layout/AppShell.tsx` 的掛載。驗證：全站右下角不再有「課業諮詢」按鈕
- [x] 1.2 `api/resources.ts` 移除 `chatApi` 與 `parseSse`；`api/types.ts` 移除 Chat 相關型別與 `DepartmentMeta.admissionYears`；`ui/Icons.tsx` 移除 `IconChat`、`IconSend`
- [x] 1.3 `SettingsPage.tsx` 改為只說清除預排課表，但仍一併清掉舊的 `safinal.chat.*` 鍵（design D4）；更新 `settings.clearBody`、`settings.clearedMsg`
- [x] 1.4 首頁改兩幕：刪除 `VignetteChat.tsx` 與第 3 段介紹；`heroTimeline.ts`、`HeroSvg.tsx`、`HeroStatic.tsx`、`HeroStage.tsx`、`heroGeo.ts` 拿掉第 3 幕並調整循環長度；拿掉「89 條」統計；清理 `home.css` 的 `.home-feat-c`（landing-page；design D3）。在工作區現有的未 commit 修改上疊加，不覆蓋
- [x] 1.5 i18n：刪除 `chat.*`、`home.f3.*`、`hero.s3.*`、`hero.cite`、`hero.q`、`vig.*`、`home.stat.articles.*`，更新 `hero.alt`、`home.stats.src`，`api.429` 改為不提發問的通用文字；`scripts/check-i18n.mjs` 拿掉 ChatWidget 的例外
- [x] 1.6 驗證：`npm run build`、`npm run lint` 通過；用 `impeccable` 檢查首頁淺色、深色與手機寬度；開啟減少動態時靜態圖沒有對話泡泡

## 2. 後端

- [x] 2.1 刪除 `Controllers/ChatController.cs` 與 `Services/Chat/` 全部檔案；移除 `Program.cs` 的 using、註冊區塊與啟動紀錄
- [x] 2.2 `MetaController` 拿掉 `admissionYears` 與相關查詢（design D2）
- [x] 2.3 移除 `RegulationArticle` 實體、DbSet 與設定、`DbSeeder.SeedRegulationsAsync`，刪除 `Data/Seed/regulations.json` 與 `dept-aliases.json`；新增 migration `DropRegulationArticles`（design D1）
- [x] 2.4 驗證：`dotnet build` 通過；啟動後 `POST /api/chat` 回 404、`GET /api/meta/departments` 沒有 `admissionYears`；資料庫沒有 `RegulationArticles` 表

## 3. 測試

- [x] 3.1 `FakeTime` 從 `ChatFakes.cs` 搬到共用的 `Support` 檔案，再刪除 `ChatFakes.cs` 其餘內容
- [x] 3.2 刪除 `ChatApiHttpTests`、`ChatFlowTests`、`ChatLlmEvalTests`、`ChatQuestionBankTests`、`ChatTests`、`KnowledgeTests`、`Support/ChatQuestionBank.cs`、`Data/chat-question-bank.json`
- [x] 3.3 修改 `LocalizationTests`（刪除課業諮詢英文模式區塊；共用驗證錯誤的測試改用非問答的錯誤）、`SeederTests` 的資料表計數、`RealSeedRig`、`MetaDepartmentsTests`、`SAFinal.Tests.csproj` 的連結與複製項目
- [x] 3.4 驗證：`dotnet test SAFinal/SAFinal.Tests` 全部通過

## 4. 文件與規格

- [x] 4.1 `ARCHITECTURE.md`：刪除 3.6 節、`POST /api/chat` 與 `LLM` 設定說明、資料檔表中的 `regulations.json`、啟動順序中的法規條文、元件說明的聊天框；`/api/meta/departments` 拿掉 `admissionYears`；「課業諮詢與開課資料（公開）」改名為「開課資料（公開）」並保留 `GET /api/courses`
- [x] 4.2 刪除 `SAFinal/docs/chat-llm-eval.md` 與 `chat-llm-eval-low.md`
- [x] 4.3 刪除 `openspec/changes/add-openai-compatible-llm/`；修改 `add-theme-toggle-and-english-ui` 的 proposal、design、delta spec 與 tasks，拿掉課業諮詢相關內容（design D7）
- [ ] 4.4 封存後手動更新 `openspec/specs/landing-page/spec.md` 的 Purpose，改為介紹兩項功能

## 5. UML

- [x] 5.1 刪除 `02-7_活動圖_課業諮詢問答` 與 `04-2_循序圖_課業諮詢問答` 的 png、mmd、svg 及 `diagrams.json` 條目；其餘活動圖標題改為「n / 9」（design D6）
- [x] 5.2 修改 01 使用案例圖（移除 LLM 角色與問答使用案例）、03 類別圖（移除 `RegulationArticle`、`KnowledgeChunk`、相關關聯與限制 C12，更新類別數）、05 部署圖（移除聊天框、問答 API、regulations.json、LLM 節點）、07 元件圖（移除聊天框、/api/chat、ChatService、ILlmClient、LLM 節點）；同步 `diagrams.json` 的副標與頁尾
- [x] 5.3 更新 `圖稿說明.md`（圖表清單、慣例 13、課業諮詢相關段落），重新產生 svg 與 png。驗證：render-report 沒有文字警告；人工確認 01、03、05、07 與需求文件一致

## 6. 需求文件

- [x] 6.1 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md`：FR-09、BR-06、QR-04、T-14、T-15 標示「（已移除）」並附原因；更新各類數量說明、追溯表、修訂摘要與里程碑中的 `POST /api/chat`；第 126 行未知事項改為直接以學則為準（design D5）
- [x] 6.2 告知使用者：`.docx`、`.pdf` 版本需要另外重新產生；使用者祕密的 `LLM` 區段要自行刪除

## 7. 整合檢查

- [x] 7.1 全專案搜尋「課業諮詢」「chat」「LLM」「regulations.json」，除了封存的 change、W3／W4 學習單與 `HANDOFF.md`，不應再有殘留
- [ ] 7.2 `dotnet test`、`npm run build`、`npm run lint` 全部通過；瀏覽器確認首頁兩幕、註冊與基本資料的系所選單正常、帳號設定清除功能正常
  - 測試、build、lint 已通過；首頁兩幕與註冊頁系所選單已在瀏覽器確認；帳號設定的清除功能需登入，尚未在瀏覽器確認
