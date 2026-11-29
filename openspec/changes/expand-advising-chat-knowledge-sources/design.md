# Design

## Context

- 現行流程（ARCHITECTURE 3.6、`ChatService.AskAsync`）依序為：限流 → 個人資料判斷 → `RegulationIndex.Search` → LLM（或摘錄）→ `CitesOnlyRetrieved` 檢查。
  - 索引只吃 `RegulationArticleData`，以二元字組加 IDF 計分，門檻 `MinScore = 6.5` 由 30 題題庫調出。
  - 出處驗證用正規式抓「（法規）第N條」，再比對 `ArticleNo` 與 `RegulationCode`。
- 科目表規則在種子後存在資料庫：`CurriculumVersion`、`CreditRequirement`（含 notes、`RuleConfirmed`、`PendingReason`）、`CreditSubRequirement`、`RequiredCourseRequirement`、`CourseSubstitutionRule`、`CurriculumAssignment`（含沿用）。
  - 目前共 22 個學系／學制、96 份版本。
  - 適用版本由 `CurriculumResolver` 依「系所＋學制＋修讀方式＋入學年度」決定。
- 全校共同規則在 `Data/Seed/common-rules.json`，來自進行中的 `restructure-university-common-requirements`，該變更的資料任務已完成：`ruleSets[]` 依入學年度區分，各有 `source`。
- 英文門檻辦法 0670002 的 PDF 已存放在 `資料來源/畢業門檻/`，條文尚未進入 `regulations.json`。
- 進行中的 `add-openai-compatible-llm` 已讓 LLM 可接學校的 OpenAI 相容服務，本變更不改 LLM 用戶端。

## Goals / Non-Goals

**Goals:**
- 一套索引同時涵蓋法規條文與規則段落，計分方式一致，題庫門檻可以重新校正。
- 出處可以被程式驗證：每個段落有固定、唯一的「段落標示」，LLM 只能引用本次給它的標示。
- 規則資料只有一個來源：段落在啟動時由資料庫與 `common-rules.json` 產生，不另存一份文字複本。

**Non-Goals:**
- 不導入向量資料庫或嵌入模型（embedding）。資料量約 1,500 段，維持本地字組檢索即可，也不必多一個外部依賴。
- 不做多輪對話記憶。反問後學生重新發問（或在聊天框選好系所）即可。

## Decisions

### D1. 統一的「知識段落」模型
- 新增 `KnowledgeChunk`，欄位如下：
  - `Id`
  - `SourceType`：`regulation`／`curriculum`／`common`
  - `Cite`：段落標示
  - `Department?`、`Track?`（學制或修讀方式）、`AdmissionYears?`（適用入學年度集合）
  - `Text`、`Topics`
  - `SourceName`、`SourceDate`、`SourceUrl?`
  - `Confirmed`、`PendingReason?`
  - 法規段落另外保留 `RegulationCode`、`ArticleNo`
- `RegulationIndex` 改名為 `KnowledgeIndex`，計分演算法不變，輸入改為 `KnowledgeChunk`。檢索前先依 D3 過濾候選段落。
- 不採用的做法：另建一個「科目表索引」再合併兩邊的結果。兩套分數尺度不同，排序與門檻難以一致。

### D2. 段落產生規則（`KnowledgeChunkBuilder`）
**法規**：`regulations.json` 加入 0670002 共 8 條，以及附表「校內英檢成績通過標準表」，作為第 9 段，標示為「英文畢業門檻實施辦法 附表 067000201」。段落標示沿用「法規全名 第N條」。

**科目表**：每份版本產生下列段落。標示格式為「{系所全名} {文件年度} 學年度入學科目表：{段落名}」，修讀方式不同時在系所後面加「（單主修）」之類的說明。

| 段落 | 內容 |
|---|---|
| 畢業學分 | 總學分、各類最低學分、他系承認上限、各類 notes |
| 各類別一段 | 例如「系選修」：最低學分、本系下限、他系上限、notes、選修限制條件（任選數、門數、計入上限） |
| 必修 | 必修課名、學分、建議學期，依類別分組 |
| 課程替代 | 原課程、替代課程、依據、是否已確認 |
| 適用年度 | 哪些入學年度適用這份版本，哪些年度是沿用（來自 `CurriculumAssignment`） |

- 規則未確認的段落，在文字開頭加上「〔規則待確認：{PendingReason}〕」。
- 選修課清單不做成段落：每系 60 門以上，會干擾檢索，而且學生問的多半是要求，不是清單。

**全校共同**：每個規則集產生下列段落，標示格式為「全校共同規則（{入學年度範圍}）：{段落名}」：
- 通識架構，一個群組一段
- 深耕學園
- 體育
- 英文門檻通過方式，與 0670002 互相補充

**同義詞與主題**：依段落類型加上 topics，例如「系選修」「必修」「深耕」「英文門檻」。同義詞群新增：多益與 TOEIC、深耕與深耕學園、他系選修與外系選修、科目表與必選修科目表。

### D3. 系所與入學年度的決定與限縮
- `DepartmentDetector` 從問題中抓系所，對照的來源為：
  - `CurriculumVersion` 的系所全名
  - `student-id-dept-codes.json` 的系所名稱
  - 一份人工維護的簡稱表 `Data/Seed/dept-aliases.json`，例如資管、資工、醫管、電機、中醫、學士後護理
- 入學年度從問題中抓，格式包括「11[0-9] 學年度」「11x 入學」「大一 115」，只接受系統有對照的年度。
- 優先順序：問題文字 ＞ 請求的 `department`／`admissionYear`。決定後：
  - 科目表段落只留該系所，以及經 `CurriculumResolver` 解析出的那一份版本。沿用時記下沿用來源，寫進給 LLM 的資料，也寫進摘錄模式的引導語。
  - 全校共同段落只留含該入學年度的規則集。
  - 法規段落不過濾。
- 只有系所、沒有年度時：保留該系所全部版本的段落，用來判斷是否需要反問（見 D4）。
- 修讀方式有分支時（中醫單主修／雙主修），問題或選擇沒有指定就兩者都保留，回答時分別說明。

### D4. 何時反問（`clarify`）
1. 先在**不過濾**的索引上檢索一次，判斷問題的主題落在哪裡。
2. 最高分的段落屬於 `curriculum` 或 `common`、分數超過門檻，但系所或年度不足以唯一決定版本時，回覆 `clarify`。
   - 缺系所：回傳可選系所清單。
   - 缺年度：回傳該系所可選的年度。
   - 若同時有分數超過門檻的法規段落，就照常回答法規部分，並在答案最後附上反問。
3. 反問不呼叫 LLM，`mode=extract`。

這樣「最多修幾學分」這類只命中法規的問題不會被反問擋住。

### D5. 出處驗證
- 送給 LLM 的資料，每段前面加上 `[S1] {段落標示}`，系統提示詞改為「出處請照抄方括號後的段落標示，放在全形括號內」。
- `CitesOnlyRetrieved` 改為以下檢查，任一項不成立就改用摘錄模式：
  1. 抓出所有全形括號內容，以及「第N條」的提及。
  2. 每個「第N條」仍要對得到本次檢索到的法規段落，沿用現行邏輯，並加入 0670002 的名稱對照。
  3. 每個看起來像段落標示的括號內容（含「科目表」或「全校共同規則」），必須與本次某段的 `Cite` 完全相同。
  4. 至少要有一個合法出處。
- 不採用的做法：只讓 LLM 引用 `[S1]` 這種編號。前端要顯示人看得懂的出處，換成編號後還要再對回去，學生看到的文字也不好讀。

### D6. API 與回應
- 請求：`{ question, department?, admissionYear? }`。`department` 為系所全名；兩者都不是個資，可以不填。
- 回應的變動：
  - `kind` 新增 `clarify`，此時附 `clarify: { need: "department"|"admissionYear", options: [...] }`。
  - `citations[]` 新增 `sourceType`、`sourceUrl?`。
  - `regulations[]` 改為 `sources[]`：`{ name, date, type }`。只列本次用到的來源，再加上四份法規的修正日期。
- 英文模式：段落標示與原文維持中文，引導語與反問用英文。系所選單顯示英文名稱，用 `dept-names-en.json`。

### D7. 前端
- `ChatWidget.tsx` 的輸入區上方加一列兩個下拉選單：系所、入學年度。選項來自既有的 `GET /api/meta/departments`。選擇存在 localStorage。已登入時由目前登入者資料（`Me` 的系所與入學年度）預填一次，有「清除」按鈕。
- `clarify` 回應顯示成一則系統訊息，附可點選的選項。點選後自動帶入下拉選單，並重送原問題。
- 出處列表以小標籤標示類型：法規、科目表、全校共同。科目表出處可以連到原始 PDF（`curriculum-sources.json` 的 `source_url`）。
- 新字串要有中英文，狀態色不使用強調色。

## Risks / Trade-offs

- [段落增加到約 1,500 段，原本的 `MinScore` 門檻會失準] → 題庫擴充到 50 題後重新校正，校正結果與探測題的分數分布記錄在 ARCHITECTURE 3.6。
- [簡稱對照不完整，學生寫法很多] → 簡稱表放在資料檔方便補充；偵測不到系所時走反問，不會答錯系。
- [科目表規則仍有未確認項目（BR-05③），LLM 可能把待確認寫成定論] → 段落文字開頭帶「規則待確認」，系統提示詞要求遇到時必須說明。題庫加一題待確認題目。
- [LLM 摘要必修清單時可能漏課] → 摘錄模式與出處都保留完整原文；系統提示詞要求列清單時不要省略。
- [和 `add-openai-compatible-llm`、`restructure-university-common-requirements` 修改同一份規格或資料] → 本變更依賴後者的 `common-rules.json`，封存順序為 restructure → openai → 本變更。tasks 第 1 步先確認這兩個變更的狀態。

## Migration Plan

1. `regulations.json` 加入 0670002 條文，種子程式重跑時新增到 `RegulationArticles` 資料表。
2. 段落在後端第一次使用時建立，並在記憶體快取，沒有資料表變更。
3. 前端與後端一起部署。API 回應有破壞性變更，舊前端看到 `sources` 不存在時會不顯示日期，但不會壞掉。
4. 回滾：還原程式即可，`regulations.json` 多出的條文不影響舊版。

## Open Questions

- 系所簡稱表的初版由實作時依 22 個學系整理，再請組員補充常見口語簡稱，不影響設計。
