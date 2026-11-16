# SAFinal 系統架構與 API 契約

長庚大學畢業學分與門檻檢視系統。需求來源：專案根目錄 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md`（FR-01～11、QR-01～04、BR-01～09、T-01～20）。本文件是前後端共同遵守的契約；改動 API 形狀時先改這裡。

## 1. 分層

```
safinal.client (React 19 + Vite + react-router)
   │  fetch /api/*（同源 Cookie，credentials: 'include'）
SAFinal.Server (ASP.NET Core 8 Web API)
   Controllers ── 只做：驗證輸入、取得登入者、呼叫 Service、轉 HTTP 狀態碼
   Services    ── 業務規則（BR-01～09）全部在這層，不依賴 HttpContext，可單元測試
   Models      ── Entities.cs / SAFinalContext（EF Core，SQL Server）
   Data/       ── 種子與唯讀資料檔（JSON）
SAFinal.Tests (xUnit) ── Services 的單元測試（QR-03、T-01～T-05、T-12、T-13…）
```

- 登入：ASP.NET Core Identity + Cookie。`Student : IdentityUser`，`UserName` = 學號。API 未登入一律回 `401`（不做 302 導向），導向登入頁是前端的事。
- 資料隔離（QR-02）：所有個人資料查詢都以登入者 Id 為條件。以 Id 存取單筆時：不存在 → `404`；存在但不屬於登入者 → `403`，且不得回傳任何內容。
- 時間：一律注入 `TimeProvider`，不直接用 `DateTime.Now`（T-19 要調時間）。
- 錯誤格式：`{ "message": "給使用者看的中文訊息", "code": "機器可讀代號（可省）", "errors": { "欄位": "訊息" } （可省） }`。
- JSON：camelCase；列舉以字串傳輸（`JsonStringEnumConverter`），值見下表。

| 列舉 | 值 |
|---|---|
| CourseStatus | `InProgress` 修習中、`Passed` 已通過、`Failed` 未通過、`Unconfirmed` 尚未確認 |
| DeclaredCategory | `GeneralEd` 通識、`OtherDept` 他系選修、`PhysicalEd` 體育、`Military` 全民國防、`Other` 其他 |
| ThresholdKind | `Hours`、`Count`、`Score`、`Flag` |
| ThresholdRecordStatus | `Completed`、`InProgress`、`Unconfirmed` |
| 判定狀態 state | `done` 已完成、`not_done` 未完成、`pending` 待確認、`rule_missing` 規則未取得 |

## 2. 資料檔（`SAFinal.Server/Data/`）

| 檔案 | 來源 | 用途 |
|---|---|---|
| `courses-latest.json` | `資料來源/課表/courses-115-1.json` | `GET /api/courses`；同時匯入 CourseSection／ClassMeeting |
| `Seed/regulations.json` | `資料來源/法規JSON/regulations.json` | 匯入 RegulationArticle；問答檢索 |
| `Seed/student-id-dept-codes.json` | `資料來源/學號系所代碼.json` | 匯入 StudentIdDeptCode |
| `Seed/curriculum-sources.json` | `資料來源/長庚大學各系必選修科目表/來源紀錄_全部.json` | 匯入全校 22 系的 CurriculumVersion＋CurriculumAssignment |
| `Seed/curriculum-im.json` | 由資管 112～115 四份科目表人工結構化（新建） | 資管系的學分要求、必修、選修採計規則、門檻 |

`DbSeeder` 在啟動時執行 `Migrate()` 後匯入；每一類以「資料表為空才匯入」保持可重複執行。

### 2.1 版本與適用對照的建置規則（BR-04、BR-05）

- 每筆來源紀錄 → 一份 `CurriculumVersion`。`text_layer` 不是 `ok` → `TextSource=Ocr`。醫學系 → `Completeness=RequiredOnly`。
- 只有資管系四份已結構化並核對 → `RulesConfirmed=true`；其他全部 `RulesConfirmed=false`（畫面顯示「規則尚未核對」，所有類別待確認）。
- 職能治療 114：`114.4.11版` → `Superseded`；`115.4.10修訂版` → `Current`，`RevisedOn=2026-04-10`。
- 護理學系（學士後）→ `Department=護理學系`、`Program=學士後`。
- 中醫學系 → `StudyMode=單主修／雙主修` 各一份版本與對照。
- 化材 114 分組表 → `Track=化學工程組／材料工程組` 的版本，不建立對照（對照指向全系表）。
- 對照：每個（系所、學制、修讀方式、112～115）一筆，指向該年度 `Current` 的全系版本，`Source=Official`。
- 沿用（`Source=CarriedOver`）：電子 114、115 → 113 版；機械 115 → 114 版；工設 115 → 114 版。來源紀錄中這幾筆沒有檔案（`text_layer` 為空字串）者不建版本。

### 2.2 `curriculum-im.json` 形狀

```jsonc
{
  "department": "資訊管理學系",
  "versions": [{
    "documentYear": 114,
    "creditRequirements": [
      { "category": "total", "name": "畢業總學分", "minCredits": 128 },
      { "category": "college_required", "name": "管院共構必修", "minCredits": 12 },
      { "category": "dept_required", "name": "系必修", "minCredits": 49 },
      { "category": "dept_elective", "name": "系選修", "minCredits": 43, "inDeptMinCredits": 31, "otherDeptCap": 12,
        "notes": "系選修至少31學分，資管所開設之選修課程得列入本系選修學分；另選修他系課程至多承認12學分（通識、體育及全民國防教育軍事訓練選修課程不予列入）。" },
      { "category": "general_ed", "name": "通識", "minCredits": 25, "ruleConfirmed": false, "pendingReason": "通識各領域學分待通識中心規定確認", "notes": "…" }
    ],
    "requiredCourses": [ { "code": "R-01", "category": "college_required", "name": "人工智慧語言與產業應用", "credits": 3, "listedTerm": "一上" } ],
    "electives": [ { "name": "資訊技術實務", "credits": 3, "domain": "資訊技術領域", "listedTerm": "一上" } ],
    "collegeElectives": [ { "name": "實用英文(一)：閱讀與寫作", "credits": 2, "listedTerm": "一上" } ],
    "thresholds": [
      { "key": "english", "name": "英文畢業門檻", "kind": "Score", "criterion": "須達校訂標準", "sourceBasis": "科目表備註3", "ruleConfirmed": false, "pendingReason": "待語文中心規定" }
    ]
  }]
}
```

- `electives` → `CourseCreditRule` 掛在 `dept_elective`（本系選修）。
- `collegeElectives`（管院共構區塊的選修）→ 掛在 `dept_elective`，但 `RuleConfirmed=false`、`PendingReason="管院共構選修是否列入本系選修，待系辦確認"`（BR-03②）。
- 通識：112、113 `minCredits=28`（29 抵免 1 後）、`ruleConfirmed=true`；114、115 `minCredits=25`、`ruleConfirmed=false`。
- 門檻：`english`（Score，未確認，「待語文中心規定」）；`physical_ed` 體育（Count，目標 4 學期，已確認，依據「科目表備註：體育大一、大二必修 0 學分」）；`service_learning` 深耕學園（Hours，未確認，「待學務處規定」；112、113 科目表有列，114、115 未列但不能判定免除，同樣建置並註明）。
- 不建置任何 `CourseSubstitutionRule`（抵修清單未取得）。

## 3. 業務邏輯

### 3.1 註冊與驗證（FR-01、BR-08、BR-09）— `AccountService`

1. 學號轉大寫，須符合 `^B\d{7}$`；系所代碼取第 4～5 碼，若為 `03` 取第 4～6 碼；代碼不在表內 → `400 請輸入長庚大學部學號`。
2. 入學年度 = 第 2～3 碼 + 100。預填 `Department`（代碼表）、`Program=學士班`、`AdmissionYear`。
3. 若該學號已有帳號：未驗證且 `VerificationDeadline` 已過 → 先刪除再繼續；否則 `409 此學號已註冊`。`CreateAsync` 回報重複或 `DbUpdateException`（唯一索引）也轉成 409（T-06）。
4. `Email = 學號@{Auth:EmailDomain}`（設定值，預設 `cgu.edu.tw`），`VerificationDeadline = now + 24h`。寄出含 `{Auth:ClientBaseUrl}/verify?userId=…&token=…` 的信。
5. 權杖：Identity 信箱確認權杖，`DataProtectionTokenProviderOptions.TokenLifespan = 24h`。驗證時：帳號不存在、已驗證過、權杖無效 → `400 連結已失效`；成功後 `EmailConfirmed=true`、清空期限。
6. `IEmailSender`：`Smtp:Host` 有設定用 SMTP，否則用 `DevMailbox`（存在記憶體並寫 log）。**Development 環境**的註冊／重寄回應多帶 `devVerifyUrl`，方便展示；Production 不帶。
7. `PendingAccountCleanupService`（BackgroundService，每 10 分鐘）刪除逾期未驗證帳號。
8. 登入：帳號不存在或密碼錯 → `401 帳號或密碼錯誤`（不區分）；密碼正確但未驗證 → `403 code=unverified 請先到學校信箱完成驗證`。
9. 刪除帳號：驗密碼 → 交易內 `DeleteAsync`（串聯刪除修課、門檻紀錄）→ 登出。密碼錯 → `400 密碼錯誤`，不動資料。
10. 密碼規則：至少 8 碼，其餘 Identity 複雜度要求全部關閉。

### 3.2 找適用版本（FR-02、BR-04、BR-05）— `CurriculumResolver`

輸入學生的（系所、學制、修讀方式、分組、入學年度），輸出 `Applicability`：

| state | 條件 | 畫面 |
|---|---|---|
| `unsupported_year` | 入學年度不在 112～115 | 「尚未支援此年度」，不顯示任何判定 |
| `need_study_mode` | 該系該學制的對照有修讀方式，而學生未選 | 全部待確認，提示先選修讀方式 |
| `no_assignment` | 找不到對照 | 「尚未支援此系所或年度」 |
| `ok` | 找到 | 「適用：○○○學年度入學必選修科目表」；沿用時加「（沿用；系方未公告 ○○○ 年度）」 |

`ok` 時另帶旗標：`rulesConfirmed`（false → 全部類別 pending，註明「規則尚未核對」）、`completeness`（RequiredOnly → 選修類別 `rule_missing`）、`needTrack`（該系該年度有分組版本而學生未選 → 註明分組要求待確認）、`versionLabel`／`revisedOn`。

### 3.3 學分採計（FR-05、BR-01～03）— `CreditProgressCalculator`

純函式：輸入版本規則＋學生修課紀錄，輸出各類別結果。步驟：

1. 依狀態分流：`Passed` → 候選；`InProgress` → 只計入「修習中學分」；`Failed` → 不採計（原因：未通過）；`Unconfirmed` → 待確認（原因：修課狀態尚未確認）。
2. 去重：同一門課有多筆 `Passed`，學期最早的一筆列入候選，其餘列入待確認（原因：重修採計規則待註冊組確認），不加學分。
3. 分類：課程在版本內有 `CourseCreditRule` 或必修要求 → 該類別；規則 `RuleConfirmed=false` → 待確認並附 `PendingReason`。不在規則內 → 看 `DeclaredCategory`：`GeneralEd` → 通識；`OtherDept` → 他系選修；`PhysicalEd`／`Military` → 不採計畢業學分（列出並說明）；`Other` 或未宣告 → 待確認（原因：未分類）。
4. 系選修 = 本系選修學分 + min(他系選修學分, `OtherDeptCap`)。子項「本系選修至少」「他系選修承認（已承認／上限）」各自回報。超過上限的他系課列入 notCounted（原因：超過他系承認上限）。
5. 各類別 `missing = max(0, required − confirmed)`；`state`：類別規則未確認 → `pending`；`confirmed ≥ required` 且子條件達成且沒有影響判定的待確認項 → `done`；否則 `not_done`。
6. 總學分 = 管院必修 + 系必修 + 系選修 + 通識 的已確認學分直接相加（每筆修課只會落在一類，不會重複）。學分全程 `decimal`，不四捨五入。

### 3.4 必修檢核（FR-06）— `RequiredCourseChecker`

每個必修要求：有 `Passed` 紀錄 → `done`（附 enrollmentId）；否則若有已確認的替代規則且替代課 `Passed` → `done`（附替代課與規則依據）；有未確認的替代規則且替代課 `Passed`，或本課有 `Unconfirmed` 紀錄 → `pending`；其餘 `not_done`（有 `InProgress` 時 note=修習中）。不因課名相似自動抵認。

### 3.5 門檻判定（FR-07、FR-08）— `ThresholdEvaluator`

規定未確認 → `pending`，依據顯示 `PendingReason`（即使學生已填紀錄，T-05）。已確認：`Hours`／`Count` 把 `Completed` 紀錄的 Value 加總（Count 類型每筆 Value 視為次數，空值當 1），≥ 目標 → `done`，否則 `not_done` 並回報尚缺數量；`Flag` 有任一 `Completed` → `done`。有 `Unconfirmed` 紀錄且尚未達標 → `pending`。

### 3.6 課業諮詢（FR-09、BR-06、QR-04）— `ChatService`

1. 限流（同一 IP：每分鐘 20、每天 100）→ 超過回 `429`，不檢索也不呼叫 LLM。
2. 需要個人資料的問題（含「我還差」「我的學分」「我能不能畢業」等樣式）→ `kind=redirect`，`redirectTo=/progress`。
3. 檢索：把問題與條文都切成中文二元字組，加上 topics 與同義詞（例如「最少／最低／下限」「學分」「抵免」「選課」「休學」…）計分，取前 4 條。最高分低於門檻 → `kind=not_found`，回覆「資料中查不到，請洽教務處註冊組或系辦」。
4. 學則與選課辦法同時命中同一主題時，學則排在前面（BR-06③），兩個出處都列。
5. 產生答案：`ILlmClient`。依 `CGU_AIR_API:Provider` 選用戶端（`LlmSelection`）：`openai`（預設）→ `OpenAiCompatibleLlmClient` 呼叫 `{BaseUrl}/chat/completions`（學校的 OpenAI 相容服務或 OpenAI 官方）；`anthropic` → `AnthropicLlmClient` 呼叫 Claude Messages API；設定不完整或不支援的值 → `NullLlmClient`（摘錄模式）。後端啟動時記錄一行目前的模式、供應商、模型與主機名稱（不含金鑰）。提示詞只含檢索到的條文，要求只依條文回答並標示條號；回答中引用的條號若不在檢索結果內，整則改用摘錄模式。未設定金鑰 → 摘錄模式：直接列出最相關條文的原文與出處（不捏造）。
6. 每則回答附 `disclaimer`「僅供參考，正式規定以教務處公告為準」與三份法規的修正日期。不讀取、不傳送任何學生個資。

## 4. API

除標示「公開」者外都需登入。

### 帳號

| 方法 | 路徑 | 請求 | 成功 | 失敗 |
|---|---|---|---|---|
| POST | `/api/auth/register` 公開 | `{studentNo, password}` | `201 {studentNo, email, department, admissionYear, devVerifyUrl?}` | 400、409 |
| POST | `/api/auth/resend` 公開 | `{studentNo}` | `200 {message, devVerifyUrl?}`（不論帳號是否存在都回 200） | |
| POST | `/api/auth/verify` 公開 | `{userId, token}` | `200 {message}` | `400 連結已失效` |
| POST | `/api/auth/login` 公開 | `{studentNo, password}` | `200 Me` | 401、403(`code=unverified`) |
| POST | `/api/auth/logout` | | `204` | |
| GET | `/api/auth/me` 公開 | | `200 Me`；未登入 `401` | |
| GET | `/api/account/summary` | | `200 {enrollmentCount, thresholdRecordCount}` | |
| DELETE | `/api/account` | `{password, acknowledge: true}` | `200 {message:"帳號已刪除"}` | `400` |

`Me = { studentNo, name, department, program, studyMode, track, admissionYear, deptFromStudentNo, transferred }`（`transferred`＝目前系所與學號系所不同）。

### 基本資料與規則

| 方法 | 路徑 | 說明 |
|---|---|---|
| GET | `/api/meta/departments` 公開 | `[{ department, college, programs: [{ program, studyModes: string[] }], tracks: [{ year, names: string[] }] }]` |
| PUT | `/api/profile` | `{name?, department, program, studyMode?, track?, admissionYear}` → `200 Me`。年度可存任何 100～130 的值（不支援的年度資料仍保留）。 |
| GET | `/api/curriculum/applicability` | `Applicability`（見下） |
| GET | `/api/curriculum/courses` | 適用版本的課程清單 `[{ courseId, name, credits, category, categoryName, domain, listedTerm, required }]`，另含學生自填過的課 `category=null` |

`Applicability = { state, label, department, admissionYear, documentYear?, carriedOver, carriedOverFromYear?, versionLabel?, revisedOn?, completeness?, rulesConfirmed?, needTrack?, notes: string[] }`

### 修課紀錄（FR-03、FR-04）

| 方法 | 路徑 | 說明 |
|---|---|---|
| GET | `/api/enrollments` | `[Enrollment]`，依學期新到舊 |
| POST | `/api/enrollments` | `{ courseId?, custom?: { name, credits, category }, term, status }`，`courseId` 與 `custom` 擇一 → `201 Enrollment`；同課同學期 → `409 同課程同學期已有紀錄`；欄位缺漏 → `400` 帶 `errors` |
| PUT | `/api/enrollments/{id}` | `{ term, status, declaredCategory? }` → `200`；403／404／409 |
| DELETE | `/api/enrollments/{id}` | `204`；403／404 |

`Enrollment = { id, courseId, courseName, credits, term, status, declaredCategory, category, categoryName, updatedAt }`。`term` 格式 `^\d{3}-[12S]$`（S＝暑修）。

### 門檻（FR-07、FR-08）

| 方法 | 路徑 | 說明 |
|---|---|---|
| GET | `/api/thresholds/requirements` | `[{ id, key, name, kind, targetValue, unit, criterion, sourceBasis, ruleConfirmed, pendingReason }]` |
| GET | `/api/threshold-records` | `[Record]` |
| POST | `/api/threshold-records` | `{ thresholdRequirementId, value?, status, occurredOn, note? }` → `201`；Value < 0 → `400 時數需為 0 以上` |
| PUT | `/api/threshold-records/{id}` | 同上欄位 → `200`；403／404 |
| DELETE | `/api/threshold-records/{id}` | `204`；403／404 |

`Record = { id, thresholdRequirementId, requirementName, kind, unit, value, status, occurredOn, note, updatedAt }`

### 畢業進度（FR-05、FR-06、FR-08）

`GET /api/progress` →

```jsonc
{
  "applicability": { /* Applicability */ },
  "credits": {            // state 不是 ok 時為 null
    "total": { "required": 128, "confirmed": 61.5, "missing": 66.5, "pending": 3, "inProgress": 9 },
    "categories": [{
      "key": "dept_elective", "name": "系選修", "state": "not_done",
      "required": 43, "confirmed": 12.5, "missing": 30.5, "pending": 0, "inProgress": 3,
      "notes": ["…"],
      "sub": [
        { "key": "in_dept", "name": "本系選修至少", "required": 31, "confirmed": 0.5, "state": "not_done" },
        { "key": "other_dept", "name": "他系選修承認", "required": 12, "confirmed": 12, "state": "done", "note": "已修 15，最多承認 12" }
      ],
      "counted":    [{ "enrollmentId": 1, "courseName": "…", "credits": 3, "term": "113-1" }],
      "notCounted": [{ "enrollmentId": 2, "courseName": "…", "credits": 3, "term": "113-1", "reason": "超過他系承認上限" }],
      "pendingItems": [{ "enrollmentId": 3, "courseName": "…", "credits": 2, "term": "113-2", "reason": "修課狀態尚未確認" }]
    }],
    "uncategorized": { "notCounted": [], "pendingItems": [] }   // 不屬於任何類別的紀錄
  },
  "required": [{ "code": "R-01", "courseName": "…", "credits": 3, "listedTerm": "一上", "category": "college_required",
                 "state": "done", "enrollmentId": 5, "term": "112-1", "viaSubstitute": null, "note": null },
                { "code": "R-10", "courseName": "管理學", "credits": 3, "listedTerm": "二上", "category": "dept_required",
                 "state": "done", "enrollmentId": 9, "term": "113-1",   // 靠已確認的替代規則完成：enrollmentId／term 是替代課的紀錄
                 "viaSubstitute": { "courseName": "企業概論", "basis": "抵修清單第 3 點" }, "note": null }],
  "thresholds": [{ "requirementId": 1, "name": "英文畢業門檻", "state": "pending", "basis": "待語文中心規定",
                   "detail": "已填 1 筆紀錄；規定尚未確認", "shortfall": null, "unit": null, "recordCount": 1 }]
}
```

回應細節（計算器實作確定的部分）：

- `credits` 的 `categories` 固定依序四類：`college_required`、`dept_required`、`dept_elective`、`general_ed`；`total` 的 `required`／`missing` 在版本沒有總學分要求時為 `null`。
- 類別的 `state` 優先順序：`rule_missing`（只有必修資料的版本的選修與通識、或版本沒有該類別的學分要求；`required`、`missing` 為 `null`，不輸出「0／○○」）→ `pending`（版本 `RulesConfirmed=false`，notes 含「規則尚未核對」；或類別規則未確認，notes 帶 `pendingReason`）→ `done`／`not_done`。`pending` 時已確認學分照算，`required`、`missing` 仍輸出。
- `done` 的條件：已確認 ≥ 要求，且（系選修）本系選修 ≥ `inDeptMinCredits`。未達標但有待確認學分時仍是 `not_done`，notes 會註明「另有 X 學分待確認」。
- `sub`：`in_dept` 為本系選修至少；`other_dept` 的 `required` 是承認上限（不是必修要求），`state` 只表示是否已用滿，沒用滿不代表缺學分。類別是 `pending`／`rule_missing` 時 sub 沿用同一個狀態。
- 學分項目 `{enrollmentId, courseName, credits, term, reason, note}` 的 `reason`（不採計／待確認的原因）與 `note` 沒有內容時為 `null`。一門他系課跨過承認上限時，只承認到上限：`counted` 一筆（`credits`＝承認的學分、`note`＝「本課 4 學分，僅承認 3 學分」），超過的部分另列 `notCounted` 一筆。
- 修課依學期由早到晚處理（`113-1` < `113-2` < `113-S` < `114-1`）。同課多筆 `Passed`：最早一筆採計，其餘待確認（「重修採計規則待註冊組確認」）。`InProgress` 只進 `inProgress`，不列入任何清單；`Failed` 列入所屬類別的 `notCounted`（「未通過」）。
- 體育、全民國防（宣告類別）一律列入 `uncategorized.notCounted`（「體育／全民國防不計入畢業學分」）；宣告「其他」或沒有宣告且不在科目表內的，列入 `uncategorized.pendingItems`。
- `required[].viaSubstitute`：靠已確認的替代規則完成時為 `{ "courseName": "企業概論", "basis": "抵修清單第 3 點" }`（`enrollmentId`、`term` 是替代課的修課紀錄），否則 `null`。有未確認的替代規則且替代課已通過時 `state=pending`，`note` 說明。版本 `RulesConfirmed=false` 時必修檢核全部為 `pending`（`note` 含「規則尚未核對」）。
- `thresholds[].shortfall`：`Hours`／`Count` 未達標（`not_done`，或有未確認紀錄的 `pending`）時為尚缺數量，其餘 `null`；`Score`、`Flag` 類型有任一筆 `Completed` 紀錄即 `done`。
- `applicability.state` 不是 `ok`（含 `need_study_mode`）時 `credits=null`、`required=[]`、`thresholds=[]`。
- 讀取任何一部分失敗 → `500 { "message": "資料讀取失敗，請稍後再試" }`，不回傳部分結果。

### 課業諮詢與開課資料（公開）

- `POST /api/chat` `{question}` → `200 { kind: "answer"|"not_found"|"redirect", answer, mode: "llm"|"extract", citations: [{ articleId, cite, excerpt }], redirectTo?, disclaimer, regulations: [{ name, amended }] }`；超過次數 → `429 { message: "發問太頻繁，請稍後再試", code: "rate_limited" }`。問題空白或超過 300 字 → `400`（`errors.question`）。
  - `not_found`、`redirect` 的 `mode` 固定 `extract`、`citations=[]`；`redirectTo` 只有 `redirect` 有值（`/progress`），其餘為 `null`。`amended` 為 `yyyy-MM-dd`。
  - `citations` 依相關度排序（最多 4 條，學則先於選課辦法），`excerpt` 是條文原文（超過 400 字截斷加「…」）。摘錄模式的 `answer`＝引導語＋最相關 1～2 條的重點原文（約 200 字內），第二條分數明顯較低時不放進 `answer`，仍在 `citations`。
  - LLM 設定（區段名稱 `CGU_AIR_API`；`ApiKey` 只放使用者祕密——Visual Studio 對 SAFinal.Server 按右鍵「管理使用者祕密」、`dotnet user-secrets set "CGU_AIR_API:ApiKey" "…"` 或環境變數 `CGU_AIR_API__ApiKey`，不寫進 appsettings.json）：

    | 欄位 | 預設 | 說明 |
    |---|---|---|
    | `Provider` | `openai` | `openai`（OpenAI 相容）或 `anthropic` |
    | `ApiKey` | （無） | 未設定 → 摘錄模式 |
    | `BaseUrl` | `https://api.openai.com/v1` | 含版本路徑；程式只補 `chat/completions`。`anthropic` 不使用 |
    | `Model` | （無） | `openai` 必填（學校服務的模型 ID 依學校文件）；`anthropic` 未填用 `claude-haiku-5-5` |
    | `MaxTokens` | 800 | 單次回答的長度上限，不是總用量 |
    | `MaxTokensParameter` | `max_completion_tokens` | 服務只認舊名稱時改 `max_tokens` |
    | `Temperature` | （不送） | 服務接受時設 0 以符合 QR-04；`anthropic` 一律不送（Claude Haiku 5.5 不接受非預設值） |

    `secrets.json` 範例（欄位必須放在 `CGU_AIR_API` 物件裡面）：

    ```json
    { "CGU_AIR_API": { "ApiKey": "…", "BaseUrl": "https://學校服務/v1", "Model": "學校文件上的模型 ID" } }
    ```
- `GET /api/courses` → 開課資料 JSON 原樣（既有，不動）。

## 5. 前端

| 路徑 | 頁面 | 登入 |
|---|---|---|
| `/` | 首頁（向量動態） | 否 |
| `/planner` | 預選排課（既有 `timetable/`） | 否 |
| `/login`、`/register`、`/verify` | 登入、註冊、信箱驗證 | 否 |
| `/progress` | 個人進度頁：學分、必修、門檻三區 | 是 |
| `/enrollments` | 我的修課紀錄 | 是 |
| `/thresholds` | 我的門檻紀錄 | 是 |
| `/profile` | 基本資料 | 是 |
| `/settings` | 帳號設定（刪除帳號、清除這台瀏覽器的資料） | 是 |

全站右下角「課業諮詢」聊天框（對話紀錄只存 localStorage）。未登入開啟需登入的頁面 → 導向 `/login?next=…`。

設計權杖在 `src/index.css`（強調色 `#E39800`）。狀態色固定：已完成＝綠、未完成＝磚紅、待確認＝灰藍、規則未取得＝中性灰；強調色不用來表示狀態。

## 6. 開發環境

- 資料庫：`appsettings.json` 的 `SAFinalDatabase`（本機 SQL Server）。啟動時自動 migrate＋seed。
- 後端：`dotnet run --project SAFinal.Server --launch-profile http`（http://localhost:5081）。
- 前端：`npm run dev`（https://localhost:4567，`/api` 代理到後端）。
- 測試：`dotnet test SAFinal.Tests`。
