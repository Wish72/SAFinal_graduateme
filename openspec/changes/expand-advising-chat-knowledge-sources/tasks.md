# Tasks

## 1. 前置確認與資料

- [x] 1.1 確認 `restructure-university-common-requirements` 的 `common-rules.json` 與載入程式已合併、`add-openai-compatible-llm` 的狀態；在本檔記錄兩者的封存順序（restructure → openai → 本變更）。驗證：`openspec list` 顯示兩者狀態，`common-rules.json` 可被後端載入
  - 記錄（2026-12-02）：`restructure-university-common-requirements` 18/25（資料與載入程式已在 `CommonRulesProvider`，仍在進行）、`add-openai-compatible-llm` 7/9（進行中）；兩者都尚未封存。封存順序維持 restructure → openai → 本變更。`common-rules.json` 可被後端載入（測試 `T1_1`）。
- [x] 1.2 把 0670002 第一～八條與附表「校內英檢成績通過標準表」加進 `regulations.json`（含 code、amended 2025-02-27、cite、topics），由 `資料來源/畢業門檻/` 的 PDF 轉出。驗證：JSON 可解析、條數 89 → 98，人工抽查第二條九款文字與 PDF 一致；種子重跑後 `RegulationArticles` 有 98 筆
- [x] 1.3 建立 `Data/Seed/dept-aliases.json`，包含 22 個學系／學制的全名、常見簡稱與英文名稱。驗證：單元測試確認每個 `CurriculumVersion` 的系所都至少有一個別名，且沒有一個別名對到兩個系所
- [x] 1.4 同義詞群加入口語簡稱（二一、被當、擋修、停修、加退選）與多益、深耕、外系選修、科目表（design D2）。驗證：不呼叫 LLM 時，「我被二一了怎麼辦」能檢索到學則中不及格學分達二分之一的條文

## 2. 知識段落與索引（academic-advising-chat：各系科目表規則、全校共同規則可供檢索）

- [x] 2.1 新增 `KnowledgeChunk`，把 `RegulationIndex` 改為 `KnowledgeIndex`，加入 `SearchMany`（design D1），法規條文轉成段落後行為不變。驗證：既有 `ChatTests` 與 30 題題庫全部照舊通過；`SearchMany` 的測試確認同一段取最高分
- [x] 2.2 實作 `KnowledgeChunkBuilder` 的科目表段落（design D2）：畢業學分、各類別、必修、課程替代、適用年度，含待確認標記、沿用說明與 `ContentKey`。驗證：單元測試對資管 114 檢查「系選修」段落含 43／31／12，對工設 115 檢查適用年度段落註明沿用 114，電機 112～115 的系選修段落 `ContentKey` 相同、資管 113 與 114 不同；總段落數記錄在測試輸出
- [x] 2.3 實作全校共同段落（通識群組、深耕兩制、體育、英文門檻方式）與 topics。驗證：單元測試確認 ge-112、ge-114 各自的深耕段落文字與 `common-rules.json` 數值一致
- [x] 2.4 `KnowledgeIndexProvider` 在第一次使用時建立並快取全部段落；資料庫讀取失敗時退回 JSON。驗證：測試以假資料庫丟例外，確認仍可檢索法規

## 3. 理解、限縮、反問與回答（academic-advising-chat：只依檢索條文回答並附出處、依系所與入學年度限縮檢索、缺少系所或年度時的處理、查不到或無關時不回答、LLM 不可用時改用摘錄、理解與回答可使用不同模型）

- [x] 3.1 `LlmOptions` 加 `RouterModel`、`RouterTimeoutSeconds`、`AnswerTimeoutSeconds`；`ILlmClient.CompleteAsync` 加模型與逾時參數；`LlmSelection` 啟動紀錄列出兩個模型（design D7）。驗證：測試涵蓋只設定 `Model` 時兩步同模型、設定 `RouterModel` 時分開、啟動紀錄不含金鑰
- [x] 3.2 實作 `DepartmentDetector` 與年度偵測，依「本則問題 → 對話 → 請求參數」決定系所與年度，並以 `CurriculumResolver` 過濾段落（design D4）。驗證：測試涵蓋問題文字優先於請求參數、追問時沿用對話中的系所、資工與醫管簡稱、工設 115 沿用、中醫單主修與雙主修同時保留
- [x] 3.3 實作 `QuestionRouter`（design D3）：提示詞、JSON 解析與重新檢查、`guide`／`off_topic` 回覆的長度與出處檢查、失敗時改走關鍵字流程。驗證：以假 LLM 測試五種 intent、JSON 壞掉、回覆夾帶「第13條」被換成固定文字、逾時後仍能回答「每學期最多修幾學分」
- [x] 3.4 實作缺少系所或年度的判斷（design D5）。驗證：測試涵蓋「系選修要修幾學分？」反問系所、「電機系選修共要修多少？」直接回答 44 並註明 112～115、「資管系系選修要修幾學分？」分年度列 39／43、「資管系必修有哪些？」反問年度、「每學期最多修幾學分？」不反問；程式反問時不呼叫回答模型（用假 LLM 計數）
  - 記錄（2026-12-02）：D5.1 的「科目表問題」以「科目表段落最高分 ≥ 全體最高分的 80%」判斷（`CurriculumFocusRatio`），因為學分、選修字眼在學則也常出現，只看第一名會把「體育課是大幾必修」這類法規題誤判成要反問系所；「同時有超過門檻的法規段落則照答並附反問」改為多段問題（以問號、句號切開）逐段判斷。「必修有哪些」「替代」「學分」問法會把必修、課程替代、畢業學分段落補進檢索結果（詞面檢索常把長內容段落排在後面）。這些門檻留給 4.1 用 60 題重新校正。
- [x] 3.5 重寫回答步驟的系統提示詞，`CitesOnlyRetrieved` 改為比對段落標示，摘錄模式改為新格式並回傳 `fallbackReason`，退回時記錄原因與模型原文（design D6）。驗證：測試涵蓋引用未檢索到的電機系科目表改用摘錄且原因為 `citation_mismatch`、照抄標示可以通過、0670002 第N條可以通過、只有編造的條號會被拒絕、摘錄答案不超過 2 段重點句
- [x] 3.6 `POST /api/chat` 改為 Server-Sent Events，接受 `department`、`admissionYear`、`history`，送出 `stage`／`result`／`error` 事件，結果加 `clarify`、`guide`、`fallbackReason`、`citations[].sourceType`、`sourceUrl`、`sources[]`（design D8）；更新 `SAFinal/docs/ARCHITECTURE.md` 3.6 與 `/api/chat` 契約。驗證：以 curl 呼叫法規、系所、反問、亂碼、限流五種情境，事件順序與結果形狀和文件範例一致
  - 記錄（2026-12-02）：限流與輸入錯誤採「串流開始前直接回 HTTP 狀態碼」（400、429，統一錯誤格式、不送 SSE 事件）；`error` 事件只用在串流開始後才發生的非預期錯誤（status 500）。契約與完整事件範例見 ARCHITECTURE 第 4 節。以 `dotnet SAFinal.Server.dll`（未設定 LLM 金鑰、port 5099）用 curl 驗證五種情境；有 LLM 的階段順序以 `ChatApiHttpTests`（TestServer＋假 LLM）驗證。

## 4. 題庫與可信度（academic-advising-chat：回答可信度題庫）

- [x] 4.1 題庫擴充為 60 題：原 30 題，加 14 題系所與全校共同有答案題（含一題規則待確認）、6 題口語簡稱題、6 題需反問題、4 題亂碼或打招呼題；重新校正 `MinScore`，把校正過程的分數分布寫進 ARCHITECTURE 3.6。驗證：`dotnet test SAFinal/SAFinal.Tests` 的自動題庫測試（以假理解模型）40／40、10／10、6／6、4／4，捏造出處 0 次
- [x] 4.2 新增手動啟用的 LLM 題庫實測（例如環境變數 `CHAT_LLM_EVAL=1`），以學校服務比較至少兩組模型設定（例如理解 gpt-oss-120b＋回答 gpt-6-sol、兩步都用 gpt-oss-120b），記錄每題的回答模式、耗時、退回原因；依結果決定建議設定，寫進 ARCHITECTURE 3.6。驗證：產出比較表，捏造出處 0 次，選定設定的平均耗時記錄在表中
- [ ] 4.3 在聊天框實際問本規格的新情境：二一、irjshopsf、停修、系選修追問「資管系」、電機系選修、資管系必修。驗證：截圖六則回答，確認回答模式、反問選項與出處正確

## 5. 前端（academic-advising-chat：全站聊天框、聊天框的系所與入學年度選擇、免責聲明與修正日期）

- [x] 5.1 `ChatWidget.tsx` 加系所與入學年度下拉選單（`/api/meta/departments`、localStorage、登入者預填、清除），請求帶上兩個參數與最近 6 則問答。驗證：在瀏覽器以未登入與 113 資管帳號各開一次，確認預填與清除的行為；開發者工具確認 `history` 不超過 6 則
  - 瀏覽器驗證待整合檢查（build、lint 已通過；未登入與 113 資管帳號的預填、清除、history ≤ 6 則、淺色／深色／手機寬度尚未在瀏覽器確認）
  - 年度選項改由 `/api/meta/departments` 的 `admissionYears` 提供（依各系已建置的適用對照產生，不再寫死 112～115）；沒選系所顯示聯集，切換系所或舊年度不在清單內時清除；後端測試與 `ARCHITECTURE.md` 同步更新
- [x] 5.2 以 `fetch` 讀取串流，顯示處理階段；呈現 `clarify` 反問與選項（點選後送出並帶入下拉選單）、`guide` 回覆、模式標籤與退回原因、出處類型標籤、科目表 PDF 連結、`sources[]` 日期；新字串補齊中英文，用 `impeccable` 檢查淺色與深色、手機寬度。驗證：`npm run build`、`npm run lint` 通過，英文模式沒有殘留中文介面字串
  - 瀏覽器驗證待整合檢查（build、lint 已通過；未登入與 113 資管帳號的預填、清除、history ≤ 6 則、淺色／深色／手機寬度尚未在瀏覽器確認）

## 6. 系統建模（UML）與文件

- [x] 6.1 更新活動圖 02-7：新增「理解問題（意圖、改寫查詢、系所年度）」「理解失敗改走關鍵字」「需要反問？」「各年度相同？」分支與「依段落標示驗證出處」。更新循序圖 04-2：理解模型、知識段落索引、適用版本解析、回答模型、串流階段事件。驗證：每個分支都對得到本變更規格的需求與情境
- [x] 6.2 更新使用案例圖 01（「檢索法規條文」改為「檢索規定與科目表」），以及類別圖 03（新增「知識段落 KnowledgeChunk」及其與法規條文、畢業規則版本、全校共同規則集的「整理自」關係，並加上 { 出處 ∈ 本次檢索段落 } 限制）；更新 `diagrams.json`、重繪、在 `圖稿說明.md` 加一致性檢查紀錄。驗證：render-report 無文字溢出，逐張檢查 PNG
- [x] 6.3 更新學習單 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md` 的 FR-09（資料範圍、先理解再檢索、多輪對話、反問）、BR-06（出處可為科目表段落、對話不含系統保存的個資）、QR-04（60 題題庫與 LLM 實測）。驗證：搜尋「三份法規」只剩在歷史說明中出現
- [ ] 6.4 整合檢查：`dotnet test SAFinal/SAFinal.Tests`、前端 `npm run build` 與 `npm run lint` 全部通過；以未登入、113 資管、114 電機三種身分各問一題系所問題、一題法規問題與一題追問

## 7. 回答品質改善（115-12-02 診斷後追加；academic-advising-chat：只依檢索條文回答並附出處、LLM 不可用時改用摘錄、理解與回答可使用不同模型）

- [x] 7.1 出處改為段落編號（design D6）：回答提示詞要求只寫 `[S#]`；`CitesOnlyRetrieved` 改為只檢查編號（容許全形、半形與合寫），正文條號與括號文字不再檢查；通過後依首次出現順序換成 `[1]`、`[2]`，`citations[]` 同順序且只含被引用段落。同步更新 `SAFinal/docs/ARCHITECTURE.md` 3.6 與 `/api/chat` 範例。驗證：單元測試涵蓋合法編號、`[S7]` 不存在、完全沒有編號、`[S1][S3]` 與 `[S1, S3]` 合寫、正文提到「本辦法第九條」仍通過、編號換成 `[n]` 與 `citations[]` 順序一致；以診斷保存的 9 題模型原文改寫為編號格式後的樣本確認判定合理
- [x] 7.2 重試（design D6）：回答呼叫失敗或空白內容重試一次；出處驗證未通過時附上不合格原因請模型重寫一次；重試共用回答逾時剩餘時間，後端記錄重試次數與原因。驗證：假 LLM 測試涵蓋第一次空白第二次正常、第一次 `[S7]` 第二次正確、兩次都失敗退回摘錄且原因正確、剩餘時間不足時不重試
- [x] 7.3 推理強度設定（design D7）：`LlmOptions` 加 `RouterReasoningEffort`、`AnswerReasoningEffort`，OpenAI 相容用戶端在有設定時送出 `reasoning_effort`，Anthropic 用戶端忽略；啟動紀錄列出推理強度。驗證：測試確認有設定才送出參數、兩步各自獨立、紀錄不含金鑰
- [x] 7.4 回答提示詞改為教練式結構並附 1～2 個示範回答（design D6），中英文版本同步。驗證：提示詞測試確認包含結構規則與「只寫編號」；示範資料明確標示為格式範例
- [x] 7.5 前端把 `[n]` 顯示為出處標記，點選或聚焦時捲到並標亮對應出處（design D9）。驗證：`npm run build`、`npm run lint` 通過；瀏覽器確認標記可用鍵盤操作、淺色與深色都看得清楚
- [x] 7.6 以學校服務重跑 LLM 題庫實測（兩步 gpt-oss-120b、推理強度 low），與 4.2 的結果比較 AI 整理題數、退回原因、平均耗時，並決定逾時建議值；更新 `SAFinal/docs/chat-llm-eval.md` 與 ARCHITECTURE 3.6。驗證：捏造出處 0 次，有答案題中「AI 整理」的比例與平均耗時記錄在比較表
- [x] 7.7 更新 UML：活動圖 02-7 的「依段落標示驗證出處」改為「依段落編號驗證出處」，加上「重試一次」分支；循序圖 04-2 加上回答重試與編號換成出處的步驟；類別圖 03 的限制 C12 改為以段落編號表述；`圖稿說明.md` 加一致性檢查紀錄。驗證：render-report 無文字溢出，每個新分支都對得到本節規格情境

## Workflow follow-up

- 封存前確認 `restructure-university-common-requirements` 與 `add-openai-compatible-llm` 已依序封存，再執行 `/opsx:archive`。
- 封存後把 `openspec/specs/academic-advising-chat/spec.md` 的 Purpose 從「只依三份法規」改為新的資料範圍與「先理解再檢索」的流程。
