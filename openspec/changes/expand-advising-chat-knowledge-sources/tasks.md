# Tasks

## 1. 前置確認與資料

- [ ] 1.1 確認 `restructure-university-common-requirements` 的 `common-rules.json` 與載入程式已合併、`add-openai-compatible-llm` 的狀態；在本檔記錄兩者的封存順序（restructure → openai → 本變更）。驗證：`openspec list` 顯示兩者狀態，`common-rules.json` 可被後端載入
- [ ] 1.2 把 0670002 第一～八條與附表「校內英檢成績通過標準表」加進 `regulations.json`（含 code、amended 2025-02-27、cite、topics），由 `資料來源/畢業門檻/` 的 PDF 轉出。驗證：JSON 可解析、條數 89 → 98，人工抽查第二條九款文字與 PDF 一致；種子重跑後 `RegulationArticles` 有 98 筆
- [ ] 1.3 建立 `Data/Seed/dept-aliases.json`，包含 22 個學系／學制的全名、常見簡稱與英文名稱。驗證：單元測試確認每個 `CurriculumVersion` 的系所都至少有一個別名，且沒有一個別名對到兩個系所

## 2. 知識段落與索引（academic-advising-chat：各系科目表規則、全校共同規則可供檢索）

- [ ] 2.1 新增 `KnowledgeChunk`，把 `RegulationIndex` 改為 `KnowledgeIndex`（design D1），法規條文轉成段落後行為不變。驗證：既有 `ChatTests` 與 30 題題庫全部照舊通過
- [ ] 2.2 實作 `KnowledgeChunkBuilder` 的科目表段落（design D2）：畢業學分、各類別、必修、課程替代、適用年度，含待確認標記與沿用說明。驗證：單元測試對資管 114 檢查「系選修」段落含 43／31／12，對工設 115 檢查適用年度段落註明沿用 114，總段落數記錄在測試輸出
- [ ] 2.3 實作全校共同段落（通識群組、深耕兩制、體育、英文門檻方式）與新同義詞、topics。驗證：單元測試確認 ge-112、ge-114 各自的深耕段落文字與 `common-rules.json` 數值一致
- [ ] 2.4 `KnowledgeIndexProvider` 在第一次使用時建立並快取全部段落；資料庫讀取失敗時退回 JSON。驗證：測試以假資料庫丟例外，確認仍可檢索法規

## 3. 限縮、反問與出處驗證（academic-advising-chat：依系所與入學年度限縮檢索、缺少系所或年度時反問、只依檢索條文回答並附出處、LLM 不可用時改用摘錄）

- [ ] 3.1 實作 `DepartmentDetector` 與年度偵測，並依 `CurriculumResolver` 過濾段落（design D3）。驗證：測試涵蓋問題文字優先於請求參數、資工與醫管簡稱、工設 115 沿用、中醫單主修與雙主修同時保留
- [ ] 3.2 實作 `clarify` 判定（design D4），法規照常回答時附上反問。驗證：測試涵蓋「系選修要修幾學分？」缺系所、「資管系必修有哪些？」缺年度、「每學期最多修幾學分？」不反問；反問時不呼叫 LLM（用假 LLM 計數）
- [ ] 3.3 系統提示詞加入段落標示規則與「規則待確認必須說明」，並把 `CitesOnlyRetrieved` 改為比對段落標示（design D5）。驗證：測試涵蓋引用未檢索到的電機系科目表改用摘錄、照抄標示可以通過、0670002 第N條可以通過、只有編造的條號會被拒絕
- [ ] 3.4 `POST /api/chat` 接受 `department`、`admissionYear`，回應加 `clarify`、`citations[].sourceType`、`sourceUrl`、`sources[]`（design D6），並更新 `SAFinal/docs/ARCHITECTURE.md` 3.6 與 `/api/chat` 契約。驗證：以 curl 呼叫三種情境（法規、系所、反問），回應形狀與文件範例一致

## 4. 題庫與可信度（academic-advising-chat：回答可信度題庫）

- [ ] 4.1 題庫擴充為 50 題：原 30 題，加 14 題系所與全校共同有答案題（含一題規則待確認）、6 題需反問題，並重新校正 `MinScore`，把校正過程的分數分布寫進 ARCHITECTURE 3.6。驗證：`dotnet test SAFinal/SAFinal.Tests` 題庫測試 34／34、10／10、6／6，捏造出處 0 次
- [ ] 4.2 以學校的 LLM 實測：在聊天框問本規格的六個新情境，確認 `mode=llm`，且出處都在 `citations` 內。驗證：截圖六則回答，記錄是否有退回摘錄模式與原因

## 5. 前端（academic-advising-chat：聊天框的系所與入學年度選擇）

- [ ] 5.1 `ChatWidget.tsx` 加系所與入學年度下拉選單（`/api/meta/departments`、localStorage、登入者預填、清除），請求帶上兩個參數。驗證：在瀏覽器以未登入與 113 資管帳號各開一次，確認預填與清除的行為
- [ ] 5.2 呈現 `clarify` 選項（點選後帶入並重送）、出處類型標籤、科目表 PDF 連結、`sources[]` 日期；新字串補齊中英文，用 `impeccable` 檢查淺色與深色、手機寬度。驗證：`npm run build`、`npm run lint` 通過，英文模式沒有殘留中文介面字串

## 6. 系統建模（UML）與文件

- [ ] 6.1 更新活動圖 02-7：新增「決定系所與入學年度」「需要反問？」分支，以及「依段落標示驗證出處」。更新循序圖 04-2：知識段落索引、適用版本解析、反問回應。驗證：每個分支都對得到本變更規格的需求與情境
- [ ] 6.2 更新使用案例圖 01（「檢索法規條文」改為「檢索規定與科目表」），以及類別圖 03（新增「知識段落 KnowledgeChunk」及其與法規條文、畢業規則版本、全校共同規則集的「整理自」關係，並加上 { 出處 ∈ 本次檢索段落 } 限制）；更新 `diagrams.json`、重繪、在 `圖稿說明.md` 加一致性檢查紀錄。驗證：render-report 無文字溢出，逐張檢查 PNG
- [ ] 6.3 更新學習單 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md` 的 FR-09（資料範圍、反問）、BR-06（出處可為科目表段落）、QR-04（50 題題庫）。驗證：搜尋「三份法規」只剩在歷史說明中出現
- [ ] 6.4 整合檢查：`dotnet test SAFinal/SAFinal.Tests`、前端 `npm run build` 與 `npm run lint` 全部通過；以未登入、113 資管、114 電機三種身分各問一題系所問題與一題法規問題

## Workflow follow-up

- 封存前確認 `restructure-university-common-requirements` 與 `add-openai-compatible-llm` 已依序封存，再執行 `/opsx:archive`。
- 封存後把 `openspec/specs/academic-advising-chat/spec.md` 的 Purpose 從「只依三份法規」改為新的資料範圍。
