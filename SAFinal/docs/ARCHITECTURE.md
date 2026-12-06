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
SAFinal.Tests (xUnit) ── Services 的單元測試（QR-03、T-01～T-05、T-09、T-12、T-13…），另有 EF InMemory 的服務測試與 TestServer 的 HTTP 測試（CommonServiceTests、CommonApiHttpTests）
```

- 登入：ASP.NET Core Identity + Cookie。`Student : IdentityUser`，`UserName` = 學號。API 未登入一律回 `401`（不做 302 導向），導向登入頁是前端的事。
- 資料隔離（QR-02）：所有個人資料查詢都以登入者 Id 為條件。以 Id 存取單筆時：不存在 → `404`；存在但不屬於登入者 → `403`，且不得回傳任何內容。
- 時間：一律注入 `TimeProvider`，不直接用 `DateTime.Now`（T-19 要調時間）。
- 錯誤格式：`{ "message": "給使用者看的訊息（依語言，見 1.1）", "code": "機器可讀代號（可省）", "errors": { "欄位": "訊息" } （可省） }`。前端只能靠 HTTP 狀態碼與 `code` 判斷情況，不要比對 `message` 文字。
- JSON：camelCase；列舉以字串傳輸（`JsonStringEnumConverter`），值見下表。

| 列舉 | 值 |
|---|---|
| CourseStatus | `InProgress` 修習中、`Passed` 已通過、`Failed` 未通過、`Unconfirmed` 尚未確認 |
| DeclaredCategory | `OtherDept` 他系選修（自填課程固定寫入這個值）。`GeneralEd`、`PhysicalEd`、`Military`、`Other` 只存在於改版前留下的紀錄（見 4「修課紀錄」），新紀錄不會產生 |
| CommonStatus | `InProgress` 修習中（只用於通識課程）、`Passed` 已通過、`Waived` 已抵免。沒有紀錄代表未完成 |
| 判定狀態 state | `done` 已完成、`not_done` 未完成、`pending` 待確認、`rule_missing` 規則未取得 |

### 1.1 語言（`Accept-Language`）

- 前端每個請求帶 `Accept-Language: zh-TW` 或 `en`。後端用 `RequestLocalization`（`Program.cs`，設定在 `Msg.RequestLocalizationOptions()`）只看這個標頭：支援 `zh-TW`、`en`（`en-US` 等視為 `en`），**沒指定或不支援的語言（例如 `fr`、`zh-CN`）一律回 `zh-TW`**。不看查詢字串與 Cookie。沒有請求的背景工作與啟動流程也用 `zh-TW`（`Program.cs` 設定 `DefaultThreadCurrentUICulture`）。
- 文字集中在 `SAFinal.Server/Services/Msg.cs`：
  - `Msg.IsEn`：目前請求是否為英文（看 `CultureInfo.CurrentUICulture`）。
  - `Msg.T("中文", "English")`：依語言取其一，程式裡的訊息就地寫成這樣；內插字串兩邊都寫（`Msg.T($"…{x}…", $"…{x}…")`）。新增使用者看得到的訊息時一律用 `Msg.T`，不得只寫中文。
  - `Msg.Data("中文")`：資料庫種子資料裡的中文文字（學分類別名稱、類別備註與待確認原因、門檻名稱／標準／依據／單位、選修領域、建議學期如「一上」）的英文對照，對照表在 `SAFinal.Server/Services/DataLabelsEn.cs`。英文模式查表，**查不到回原文**；中文模式原樣。新增種子文字時要同步補對照，`LocalizationTests` 會檢查 `Seed/curriculum-*.json`（所有規則檔，不含 `curriculum-sources.json`）的每一筆顯示文字都有英文，含 `pendingReason`、替代規則的 `basis` 與 `consistencyException`。
- 會依語言改變的欄位：錯誤與驗證訊息（`message`、`errors`）、`Applicability.label` 與 `notes`、學分類別名稱、`sub[].name`、各項 `reason`／`note`、`categoryName`、`domain`、`listedTerm`、必修與門檻的 `note`／`detail`／`basis`／`name`／`unit`、課業諮詢的回覆與免責聲明。
- **不翻譯**（任何語言都原樣）：課程名稱（英文名用另一個欄位，見 2.3）、學生自填的內容（自訂課名、備註、姓名）、教師姓名、驗證信內容與主旨、log，以及存進資料庫與比對用的值（學制 `學士班`／`學士後`、修讀方式、分組、系所中文名）。列舉值（`state`、`kind`、`status` 等）與 `code` 不隨語言改變。
- 適用科目表的 `label`：英文沿用其他年度時含 `carried over`（例如 `Applies: curriculum for students admitted in academic year 113 (carried over; the department has not published one for 115)`），前端可用 `carriedOver` 欄位判斷，不要比對文字。
- 登入失敗的英文訊息同樣不透露是帳號錯還是密碼錯（`Incorrect student ID or password.`）。

## 2. 資料檔（`SAFinal.Server/Data/`）

| 檔案 | 來源 | 用途 |
|---|---|---|
| `courses-latest.json` | `資料來源/課表/courses-115-1.json` | `GET /api/courses`；同時匯入 CourseSection／ClassMeeting。`departments[].nameEn`、`courses[].deptEn` 是選課網站提供的系所英文名稱（網站沒有就沒有該欄位） |
| `Seed/regulations.json` | `資料來源/法規JSON/regulations.json` | 匯入 RegulationArticle；問答檢索 |
| `Seed/student-id-dept-codes.json` | `資料來源/學號系所代碼.json` | 匯入 StudentIdDeptCode |
| `Seed/curriculum-sources.json` | `資料來源/長庚大學各系必選修科目表/來源紀錄_全部.json` | 匯入全校 22 系的 CurriculumVersion＋CurriculumAssignment |
| `Seed/curriculum-<代號>.json`（規則檔，一系一檔） | 由各系科目表（`資料來源/長庚大學各系必選修科目表/`）結構化。`curriculum-im.json`（資管 112～115，已核對）、`curriculum-ba.json`（工商 112～115）、`curriculum-id.json`（工設 112～114，115 沿用 114）、`curriculum-hcm.json`（醫管 112～115）、`curriculum-dfin.json`（數金 112～115）；管院四系待第二位組員核對，整理疑點與核對欄位見 `資料來源/長庚大學各系必選修科目表/管理學院/規則核對紀錄.md` | 該系的學分要求、必修、選修、替代規則（不含門檻，門檻在 `common-rules.json`）。形狀見 2.2；檔內 `department` 是系所全名，種子程式以它對應版本，檔名只是標籤 |
| `Seed/common-rules.json` | `資料來源/通識/`（兩份通識課程表 PDF）、`資料來源/畢業門檻/`（英文畢業門檻實施辦法 0670002）、深耕學園規定（使用者提供） | 全校共同規定：兩套通識架構與完整課程清單、管院抵免、體育、深耕兩制、英檢標準（見 2.4）。不匯入資料庫，由 `CommonRulesProvider` 載入 |
| `Seed/course-names-en.json` | `資料來源/課表/course-names-en.json`（`fetch_courses.py` 產生） | 中文課名 → 英文課名，填入 `Course.NameEn`（見 2.3） |
| `Seed/dept-names-en.json` | `資料來源/課表/dept-names-en.json`（`fetch_courses.py` 產生） | 系所中文名（全名與簡稱）→ 英文名，`GET /api/meta/departments` 的 `nameEn` |

`DbSeeder` 在啟動時執行 `Migrate()` 後匯入；每一類以「資料表為空才匯入」保持可重複執行（例外：「科目表版本與適用對照」每次啟動都補建缺少的版本與對照，見 2.1；「規則：<系所>」每個規則檔一個步驟、依檔名排序、每次啟動都執行，見 2.2；「英文課名」見 2.3，每次啟動都會補；「全校共同規則」只載入並檢查 `common-rules.json`，不寫資料庫）。

### 2.1 版本與適用對照的建置規則（BR-04、BR-05）

- 每筆來源紀錄 → 一份 `CurriculumVersion`。`text_layer` 不是 `ok` → `TextSource=Ocr`。新建版本的 `Completeness` 一律先設為 `Full`（不再依系所寫死）；匯入未核對版本的規則檔時依規則內容調整，見 2.2。
- `RulesConfirmed` 依規則檔的核對欄位決定：沒有規則檔的版本一律 `false`；有規則檔的版本，只有 `rulesConfirmed=true` 且 `reviewedBy`、`reviewedOn` 都有值才是 `true`，其餘（含標了已核對但缺核對者或日期，會記錄警告）都是 `false`。`false` 時畫面顯示「規則尚未核對」，所有類別與必修待確認（BR-05③）。
- 職能治療 114：`114.4.11版` → `Superseded`；`115.4.10修訂版` → `Current`，`RevisedOn=2026-04-10`。
- 護理學系（學士後）→ `Department=護理學系`、`Program=學士後`。
- 中醫學系 → `StudyMode=單主修／雙主修` 各一份版本與對照。
- 化材 114 分組表 → `Track=化學工程組／材料工程組` 的版本，不建立對照（對照指向全系表）。
- 對照：每個（系所、學制、修讀方式、來源紀錄中的入學年度）一筆，指向該年度 `Current` 的全系版本，`Source=Official`。支援年度完全由對照決定（解析器沒有寫死的年度範圍）：四年制 112～115，醫學系 110～115，中醫單主修與雙主修各 109～115。
- **每次啟動補建（冪等）**：`SeedCurriculumAsync` 不再「資料庫沒有任何版本才執行」，而是每次啟動都比對來源紀錄，只新增缺少的項目，既有版本、對照與其上的規則、學生資料都不動。
  - 版本以（系所、學制、修讀方式、分組、年度、版本標籤）為鍵；對照以（系所、學制、修讀方式、入學年度）為鍵。
  - 新增版本所屬的群組（同系所＋學制＋修讀方式＋分組＋年度）重新判定 `Current`／`Superseded`（修訂日最新者為 `Current`）；既有對照若指向剛被取代的版本，改指向新的現行版，其餘既有對照不動。
  - 空資料庫的結果與過去相同；已有資料的資料庫在來源紀錄新增年度（例如醫學系 110、111）後，下次啟動即補進版本與對照，不需要重建資料庫，也不需要 migration。啟動記錄會寫「新增版本 n 份、新增對照 m 筆」。
- 沿用（`Source=CarriedOver`）：電子 114、115 → 113 版；機械 115 → 114 版；工設 115 → 114 版。來源紀錄中這幾筆沒有檔案（`text_layer` 為空字串）者不建版本。

### 2.2 規則檔（`curriculum-*.json`）形狀與匯入

一系一檔，形狀相同。JSON 模型在 `Services/Seeding/CurriculumRuleFile.cs`，匯入前檢查在 `CurriculumRuleValidator.cs`，匯入在 `DbSeeder.SeedDepartmentRulesAsync`。

```jsonc
{
  "department": "資訊管理學系",
  "versions": [{
    "documentYear": 114,
    "program": "學士班",               // 學制，預設學士班；只能是學士班或學士後
    "studyMode": null,                 // 修讀方式，預設 null；只能是 null、單主修或雙主修
    "rulesConfirmed": true,            // 版本是否已核對，預設 false
    "reviewedBy": "核對者",            // 核對者（整理者以外的組員）
    "reviewedOn": "2026-11-16",        // 核對日期 yyyy-MM-dd
    "consistencyException": null,      // 原始文件本身數字對不起來時的說明（見下「自洽檢查」）
    "creditRequirements": [
      { "category": "total", "name": "畢業總學分", "minCredits": 128 },
      { "category": "college_required", "name": "管院共構必修", "minCredits": 12 },
      { "category": "dept_required", "name": "系必修", "minCredits": 49 },
      { "category": "dept_elective", "name": "系選修", "minCredits": 43, "inDeptMinCredits": 31, "otherDeptCap": 12,
        "notes": "系選修至少31學分，資管所開設之選修課程得列入本系選修學分；另選修他系課程至多承認12學分（通識、體育及全民國防教育軍事訓練選修課程不予列入）。" },
      { "category": "general_ed", "name": "通識", "minCredits": 24, "ruleConfirmed": true, "notes": "…" }
    ],
    "requiredCourses": [ { "code": "R-01", "category": "college_required", "name": "人工智慧語言與產業應用", "credits": 3, "listedTerm": "一上" } ],
    "electives": [ { "name": "資訊技術實務", "credits": 3, "domain": "資訊技術領域", "listedTerm": "一上" } ],
    "collegeElectives": [ { "name": "實用英文(一)：閱讀與寫作", "credits": 2, "listedTerm": "一上" } ],
    "substitutions": [ { "requiredCode": "R-21", "name": "醫療設計", "credits": 5, "basis": "科目表備註 4：三年級主軸必修擇一", "ruleConfirmed": true } ]
  }]
}
```

**欄位**

- `program`（預設 `學士班`，只能是 `學士班`、`學士後`）與 `studyMode`（預設 `null`，只能是 `null`、`單主修`、`雙主修`）：決定規則匯入到哪一份版本。中醫單主修與雙主修、護理學士班與學士後各自一個版本，同一檔內以（`program`、`studyMode`、`documentYear`）區分。規則檔的 `department` 對學士後仍寫系所全名（例如「護理學系」），資料庫版本的系所名稱已去掉「（學士後）」。
- 版本層新欄位：`rulesConfirmed`（預設 `false`）、`reviewedBy`、`reviewedOn`、`consistencyException`、`substitutions[]`。
- `electives[]` 可選 `ruleConfirmed`（預設 `true`）與 `pendingReason`：`false` 時該課的 `CourseCreditRule` 為待確認並顯示原因。
- `electives[]` 可選 `tags`（字串清單）：第二個以後的領域或標記。課程的**標記集合**＝`{domain} ∪ tags`，`domain` 仍是新增課程清單的分組名稱；一門課在 PDF 上出現在兩個領域區塊時只列一筆，第二個領域放進 `tags`，需要計入「實驗課」這類標記時也放 `tags`。種子程式遇到同版本**同名同學分**的重複 `electives` 時合併成一筆（`domain` 取第一筆，其餘筆的 `domain` 與所有 `tags` 併入 `Tags`，去重並排除與 `Domain` 相同者）；同名但學分不同，自洽檢查報錯。
- `creditRequirements[].subRequirements`（選修限制條件，可選，目前只允許放在 `dept_elective`）匯入為 `CreditSubRequirement`，有三種寫法：
  - **單一領域至少 X 學分**（舊寫法，照常可用）：`{ "domain": "系管理四選二", "minCredits": 6 }`。匯入時視為 `Name="系管理四選二至少"`、`Domains=["系管理四選二"]`、`Pick=1`。
  - **領域任選**：`{ "name": "四大領域任選二", "domains": ["資訊系統設計", "資訊應用技術", "計算機網路技術", "人工智慧"], "pick": 2, "minCredits": 12 }`，表示至少 `pick` 個領域（`domains` 中的領域或標記）各達 `minCredits` 學分。`pick` 預設 1；多領域條件必須寫 `name`。
  - **門數條件**：`{ "name": "＋選修實驗課", "domains": ["＋實驗課", "實驗課（專題類）"], "minCourses": 4, "caps": [{ "domain": "實驗課（專題類）", "maxCourses": 1 }] }`，表示池中標記的課程至少 `minCourses` 門，`caps` 限制某標記最多計入幾門。有 `minCourses` 的就是門數條件；一項條件同時有 `minCredits` 與 `minCourses` 時，學分與門數各出一項。
  - `CreditSubRequirement` 欄位：`Id`、`CreditRequirementId`（隨學分要求刪除）、`Name`（nvarchar 60，同一學分要求內唯一）、`Domains`（字串清單，EF Core 8 基本型別集合，SQL Server 存成 JSON 字串）、`Pick`（預設 1）、`MinCredits?`、`MinCourses?`、`Caps`（`[{Domain, MaxCourses}]`，擁有型別，`ToJson()`）、`SortOrder`。migration `AddCreditSubRequirement` 建表、`ExtendSubRequirements` 擴充（見下）。醫管四個版本使用單一領域寫法，原文仍留在 `notes`。
- `electives` → `CourseCreditRule` 掛在 `dept_elective`（本系選修）；`CourseCreditRule` 欄位 `Domain`、`Tags`（字串清單，預設空）、`CountsAsOtherDept`（bool，預設 false）、`ListedTerm`、`RuleConfirmed`、`PendingReason`。
- `collegeElectivesCountAs`（版本層，字串，預設 `"pending"`）決定 `collegeElectives`（學院共構區塊的選修）怎麼建：
  - `pending`（預設，管院）→ 掛在 `dept_elective`，但 `RuleConfirmed=false`、`PendingReason="管院共構選修是否列入本系選修，待系辦確認"`（BR-03②）。科目表明定可列入系選修者（例如工商、數金的平台策略）改列 `electives`。
  - `otherDept`（工學院科目表寫明列入他系選修）→ 掛在 `dept_elective`，已確認（`RuleConfirmed=true`）、`CountsAsOtherDept=true`、`Domain="工學院共構選修"`。計算時以他系選修處理，與學生自填的他系課共用同一個承認上限（見 3.3 步驟 3、4）；新增課程清單照樣列出，分組名稱是「工學院共構選修」。
- **migration `ExtendSubRequirements`**（排在 `AddCreditSubRequirement` 之後，只動 `CreditSubRequirements` 與 `CourseCreditRules`）：先新增 `Name`、`Domains`、`Pick`（預設 1）、`MinCourses`、`Caps`、`CourseCreditRules.Tags`／`CountsAsOtherDept`，`MinCredits` 改可為 null；再用 SQL 把既有資料轉成 `Name=Domain+N'至少'`、`Domains=["Domain"]`、`Pick=1`，才刪除 `Domain` 欄與舊唯一索引、建立 `(CreditRequirementId, Name)` 唯一索引。`Down` 反向（領域任選與門數條件無法轉回舊結構，會先刪除）。
- 通識（資管）：112、113 `minCredits=28`（29 抵免 1 後）；114、115 `minCredits=24`（科目表標 25，含管院共構抵免之人工智慧概論 1 學分；該 1 學分已算在管院共構必修，扣除後 12＋49＋43＋24＝128）。四個版本都是 `ruleConfirmed=true`。**114、115 的 24 是依畢業總學分推算，不是通識中心的明文，須向系辦或通識中心確認**（`notes` 已註明）。
- 各版本不再有 `thresholds`：體育、深耕學園、英文畢業門檻是全校規定，改由 `common-rules.json` 提供，依入學學年度（不是科目表版本）套用。

**匯入（每次啟動、每個規則檔一個步驟 `規則：<系所>`，各自一個交易，一系失敗不影響其他系）**

1. 先對整個檔案做自洽檢查；任一版本有錯誤 → 丟出例外，該系整份不匯入並記錄錯誤。
2. 對檔內每個版本，找資料庫中同系所、同（`program`、`studyMode`）、全系表（`Track` 為空）、`Current`、同年度的版本；找不到 → 警告並略過該版本。
3. 資料庫版本已是 `RulesConfirmed=true` → 不動（已核對不被覆寫）。
4. 否則明確刪除該版本現有的學分要求、必修要求、課程採計規則與替代規則（不依賴 cascade），再依規則檔重建（未核對版本每次啟動重匯，核對時修正的內容重啟後生效）。規則列的 Id 會變，但 Id 不出現在任何 API 回應中。
5. `RulesConfirmed` 依 2.1 的核對欄位決定。**資料完整度（`Completeness`）依規則內容決定**：版本的學分要求有 `dept_elective` → `Full`，只有必修類別 → `RequiredOnly`；只在匯入未核對版本時設定，已核對版本不動；沒有規則檔的版本維持建立時的 `Full`（各類別本來就顯示「規則未取得」）。既有資料庫中醫學系 112～115 的 `RequiredOnly` 會在下次匯入其未核對規則時改成 `Full`。
6. `Course` **依開課單位區分**（`Course.OfferingUnit`，nvarchar 40；BR-03）：以（開課單位, 課名, 學分）找或建，不刪除，學生修課紀錄（指向 `CourseId`）不受影響。
   - 開課單位：課名＋學分在該系所屬學院的**學院共構課程集合**內 → 學院（例如「管理學院」）；否則 → 系所全名。學院共構課程集合在規則步驟之前彙整：該學院任一系、任一版本列為 `college_required` 必修或 `collegeElectives` 的（課名, 學分）。同學院某系把共構課列在系必修或系選修時也指向學院那一門，類別依該系版本。系所所屬學院取自 `CurriculumVersion.College`。
   - 結果：同系各年度共用一門；不同系同名同學分是不同的課（例如資管與工商的「微積分」，對應開課資料中各系自己的課號）；管院共構必修「統計學(1)」等是同一門管理學院課程（開課資料課號 MC1010）。學生自填課程的 `OfferingUnit` 為 `null`。
   - 唯一索引 `(OfferingUnit, Name, Credits, Origin)`，明確 `HasFilter(null)`：不加 EF 預設的 `IS NOT NULL` 篩選，SQL Server 把 NULL 視為相同值，自填課程因此仍以（課名, 學分）唯一（migration `CourseOfferingUnit`）。

**啟動順序**：Migrate → 學號系所代碼 → 科目表版本與適用對照 → 彙整學院共構課程（記錄各學院的課程清單）→ **拆分共用課程** → 各系規則 → 全校共同規則 → 英文課名 → 法規條文 → 開課班級。

**拆分共用課程**（步驟 `拆分共用課程`，每次啟動執行、可重複；升級前的資料庫中，同名同學分的科目表課程由多個系共用一筆）：

1. 找出 `Origin=Curriculum` 且 `OfferingUnit` 為空、被規則引用的課程；依引用版本（採計規則、必修要求、替代規則）算出每個引用的開課單位並分組。
2. 依開課單位名稱排序：同開課單位已有同名同學分課程 → 改指向它；否則第一組直接在原資料列填入開課單位（保留 Id），其他組各複製一筆。已核對版本也照樣改指向，規則內容不變。
3. 修課紀錄改指向學生**目前系所**適用的那一門（本系，或課程屬學院共構時的學院）；目前系所沒有 → 改指向同名同學分的自填課程（沒有就建立）並設 `DeclaredCategory=OtherDept`。改指向後與該生同學期既有紀錄重複 → 保留原指向並記錄警告。
4. 沒有規則引用的科目表課程維持 `OfferingUnit` 為空，匯入程式不再使用。啟動記錄寫出摘要（填入開課單位、跨開課單位共用、新增課程、改指向規則、修課紀錄改指向、轉為自填、衝突保留的筆數）。
5. migration `CourseOfferingUnit` 的 `Down` 會因舊唯一索引衝突而失敗；回復請還原升級前的資料庫備份。

**自洽檢查**（`CurriculumRuleValidator.Validate`，純函式，匯入與單元測試共用；`Data/Seed` 下每個規則檔的每個版本都要通過）：非 `total` 各類 `minCredits` 合計＝`total`；`dept_elective` 同時有 `inDeptMinCredits` 與 `otherDeptCap` 時 `minCredits`＝兩者相加；每個有 `requiredCourses` 的必修類別（`college_required`、`dept_required`）學分合計＝該類 `minCredits`（替代課不在 `requiredCourses`，擇一只算一門）；必修 `code` 不重複；`substitutions.requiredCode` 都存在；類別代號都是已知值；`collegeElectivesCountAs` 只能是 `pending` 或 `otherDept`；選修限制條件只能放在 `dept_elective`；`program` 只能是 `學士班`、`學士後`，`studyMode` 只能是空值、`單主修`、`雙主修`；同一檔內（`program`、`studyMode`、`documentYear`）不可重複（`ValidateFile` 對後出現的重複版本加錯誤，整份不匯入）。限制條件逐項檢查：名稱不重複（單一領域省略 `name` 時為「<領域>至少」，多領域必須寫 `name`）；引用的領域或標記必須出現在同版本 `electives` 的 `domain`／`tags`；`minCredits` 與 `minCourses` 至少一項；`pick` ≥ 1 且 ≤ 領域數；領域任選要在選修清單內至少有 `pick` 個領域的課程學分合計 ≥ `minCredits`（否則永遠達不到），且 `pick × minCredits` ≤ `inDeptMinCredits`（有設時）；門數條件的 `caps` 標記必須在 `domains` 中，且扣除計入上限後清單內可計入的課程門數 ≥ `minCourses`（否則條件在選修清單內無法達成）。選修清單中同名不同學分報錯，同名同學分的重複只警告並合併標記。原始文件本身數字對不起來時，在版本填 `consistencyException` 說明：上述三項**數字**檢查降為警告（編號重複、替代指向不存在、類別代號不合法、選修限制條件的錯誤仍是錯誤），種子程式把對不起來的類別設為 `ruleConfirmed=false`、`pendingReason`＝該說明。

**科目表替代規則**（`substitutions[]` → `CourseSubstitutionRule`，`SourceBasis`＝`basis`）：

- `ruleConfirmed=true`（科目表本身寫明的擇一必修，例如工設大三主軸必修）：建 `CourseSubstitutionRule`（`RuleConfirmed=true`），並為替代課另建一筆與被替代必修**同類別**的 `CourseCreditRule`，替代課的學分算進該類、課程清單也列得出來。
- `ruleConfirmed=false`（須同時修多門才能替代，例如工商 112 企業實習）：只建 `CourseSubstitutionRule`（`RuleConfirmed=false`），**不**建必修類別的採計規則；學生通過替代課時，必修檢核列為待確認並顯示依據。
- 來源只有「科目表明列」的替代；沒有抵修清單的課名相似抵認（T-04）一律不建。

**子條件分兩種**

- 限制型（不滿足就不能畢業）：能寫成「某領域至少 X 學分」「指定領域中至少 K 個各達 X 學分」「指定標記的課程至少 N 門（可限制某標記最多計入幾門）」三種形式之一的（例如醫管「系選修含系管理四選二課程至少 6 學分」）建為 `subRequirements`，由系統自動檢核；寫不成這些形式的（例如依學生分組而不同的條件），該類別 `ruleConfirmed=false`，`pendingReason` 寫明條件與「系統未檢核」，類別待確認，已確認學分照算（見 3.3 步驟 3）。
- 放寬型（多一種認列方式，例如碩士班課程得認列系選修）：只寫進 `notes`，狀態不變。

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
9. 刪除帳號：驗密碼 → 交易內 `DeleteAsync`（串聯刪除修課、通識課程與全校共同項目）→ 登出。密碼錯 → `400 密碼錯誤`，不動資料。
10. 密碼規則：至少 8 碼，其餘 Identity 複雜度要求全部關閉。

### 3.2 找適用版本（FR-02、BR-04、BR-05）— `CurriculumResolver`

輸入學生的（系所、學制、修讀方式、分組、入學年度），輸出 `Applicability`：

| state | 條件 | 畫面 |
|---|---|---|
| `unsupported_year` | 該系所該學制沒有此入學年度的對照，但其他年度有對照（沒有寫死的年度範圍） | 「尚未支援此年度」，不顯示任何判定；`notes` 加「本系目前提供 X～Y 學年度入學的科目表」（X、Y 取該系所該學制對照年度的最小與最大值，英文 `This department currently provides curriculum tables for admission years X to Y`） |
| `need_study_mode` | 該系該學制的對照有修讀方式，而學生未選 | 全部待確認，提示先選修讀方式 |
| `no_assignment` | 該系所該學制完全沒有對照（或選了修讀方式卻找不到對應對照） | 「尚未支援此系所或年度」 |
| `ok` | 找到 | 「適用：○○○學年度入學必選修科目表」；沿用時加「（沿用；系方未公告 ○○○ 年度）」 |

`ok` 時另帶旗標：`rulesConfirmed`（false → 全部類別 pending，註明「規則尚未核對」）、`completeness`（RequiredOnly → 選修類別 `rule_missing`）、`needTrack`（該系該年度有分組版本而學生未選 → 註明分組要求待確認）、`versionLabel`／`revisedOn`。

**頂端註記（`notes`）的項目**（`ok` 時依序）：沿用說明、規則尚未核對、只有必修資料、**畢業總學分待確認：<原因>**、分組說明。總學分註記的條件是版本的 `total` 類別 `RuleConfirmed=false`，原因取該類別的 `PendingReason`（英文用 `Msg.Data` 取譯文）：規則檔的 `consistencyException`（例如電機 115 的 133 與 129 不符）或規則檔在 `total` 寫明的學分以外畢業條件（例如須完成學程，系統無法檢核）都屬這種情況。`CreditTotal` 的形狀不變，各類別判定照常。

### 3.3 學分採計（FR-05、BR-01～03）— `CreditProgressCalculator`

純函式：輸入版本規則＋學生修課紀錄，輸出各類別結果。

類別清單（`CategoriesFor`）依版本規則決定，順序固定為學院共構必修、系必修、系選修、通識：

- 版本有學分要求（`total` 以外至少一類）且 `Completeness=Full`：**只列規則中有要求的類別**，版本沒有的類別不顯示，也不計入各類合計。例如學士後護理沒有 `general_ed`，就不顯示通識，也不併入全校共同頁的通識學分；學院共構必修（`college_required`）沿用同一規則，版本有定義才列，名稱取自規則（資管系為「管院共構必修」）。工學院的共構課程對學生而言是他系選修，依學生宣告採計。
- 版本沒有任何學分要求，或 `Completeness=RequiredOnly`：維持固定集合（系必修、系選修、通識，學院共構必修有定義才列），沒有要求的類別顯示「規則未取得」。
- 學生自填的他系選修遇到版本沒有 `dept_elective` 時，列入未分類的待確認（原因：課程的類別不在適用科目表的類別內）。

步驟：

1. 依狀態分流：`Passed` → 候選；`InProgress` → 只計入「修習中學分」；`Failed` → 不採計（原因：未通過）；`Unconfirmed` → 待確認（原因：修課狀態尚未確認）。
2. 去重：同一門**採計課程**（見下方「抵免結果」）有多筆 `Passed`，學期最早的一筆列入候選，其餘列入待確認，不加學分；原因為「重修採計規則待註冊組確認」，若被擠掉或先採計的那一筆是靠抵免併入的，原因改為「同一門課已採計」。不採計的紀錄（體育、全民國防、舊類別、不予抵免）不佔名額。
3. 分類：課程在版本內有 `CourseCreditRule` 或必修要求 → 該類別；課程本身的 `CourseCreditRule.RuleConfirmed=false` → 該課待確認並附 `PendingReason`（只看課程自己的規則；類別規則未確認只影響類別狀態，屬於該類別、課程規則已確認的學分照常計入已確認學分）。`CourseCreditRule.CountsAsOtherDept=true` 的課（`collegeElectivesCountAs=otherDept` 的學院共構選修）→ 以他系選修處理（與下方學生宣告 `OtherDept` 的課相同，進他系承認上限）。不在規則內 → 看 `DeclaredCategory`：`OtherDept` → 他系選修；`PhysicalEd`／`Military` → 不採計畢業學分（列入 `uncategorized.notCounted`，原因「體育／全民國防不計入畢業學分」）；改版前留下的 `GeneralEd`／`Other`（舊類別）→ 同樣列入 `uncategorized.notCounted`，原因「舊類別紀錄，不計入畢業學分」；未宣告 → 待確認（原因：未分類）。課程被分到版本沒有列出的類別（資料不一致）→ 列入未分類的待確認（原因：課程的類別不在適用科目表的類別內），不另建類別。**修課紀錄不產生通識學分**：通識學分只來自全校共同頁的紀錄（見 3.5）。
4. 系選修 = 本系選修學分 + min(他系選修學分, `OtherDeptCap`)。子項「本系選修至少」「他系選修承認（已承認／上限）」各自回報。他系選修學分包含學生宣告為他系的課與 `CountsAsOtherDept` 的學院共構選修，兩者依學期由早到晚共用同一個上限（例如上限 3：學院共構 2 學分＋他系 3 學分 → 承認 3，超過的 2 學分不採計）。超過上限的他系課列入 notCounted（原因：超過他系承認上限）。系選修若有選修限制條件（`CreditSubRequirement`），每個條件另成一項，判定規則如下（`SubRequirementEvaluator`）：
   - **候選課程**：已通過且去重保留的那一筆、歸在 `dept_elective`、課程採計規則已確認、非他系（非 `CountsAsOtherDept`）的課；他系課程、修習中、待確認的學分都不算（BR-03）。每門課的標記集合＝`{Domain} ∪ Tags`。
   - **單一領域至少 X 學分**（`Domains` 只有一個、`Pick=1`、有 `MinCredits`）：已確認學分＝標記含該領域的候選課程學分合計；`key`＝`domain:<領域>`，`name`＝「<領域>至少」，`required`／`confirmed` 是學分。
   - **領域任選**（有 `MinCredits`，`Domains` 多個或 `Pick`>1）：只屬於池中一個領域的課固定計入該領域；同時屬於池中多個領域的課**只算進其中一個領域**，系統枚舉所有分配方式，目標依序是達標（≥ `MinCredits`）領域數最多、其次各領域 `min(已得學分, MinCredits)` 的總和最大。組合數超過 4096 改用貪婪法（學分大的課先放，逐門放進目前尚未達標且缺最多的領域），結果可能少算、不會多算。`key`＝`pick:<名稱>`，`required`＝`Pick`，`confirmed`＝達標領域數（最多顯示到 `Pick`）。條件的 `note` 列出各領域已確認學分，未達時加「還需 n 個領域達 X 學分；最接近：<領域> Y 學分，尚缺 Z 學分」。
   - **門數條件**（有 `MinCourses`）：計算池中有標記的候選課程門數；一門課同時有受上限與不受上限標記時優先算進不受上限的；受上限標記最多計入 `MaxCourses` 門（依學期由早到晚）。`key`＝`count:<名稱>`，`required`＝`MinCourses`，`confirmed`＝計入的門數。未達時 `note` 寫「尚需 n 門」，有計入上限時加註「<標記>最多計入 m 門」。
5. 各類別 `missing = max(0, required − confirmed)`；`state`：類別規則未確認 → `pending`；`confirmed ≥ required` 且本系選修達下限、所有選修限制條件達成、沒有影響判定的待確認項 → `done`；否則 `not_done`。限制條件的 `state` 沿用 `SubState`：版本未核對或類別規則未確認時為 `pending`，否則依是否達成為 `done`／`not_done`。每個未達的條件在類別 `notes` 加一行：單一領域為「<領域>尚缺 X 學分」（英文 `<Domain> is short by X credits`）；領域任選與門數條件為「<名稱>未達：<缺口說明>」（英文 `<Name> not met: …`，例如 `needs 1 more domain(s) with at least 12 credits`、`needs 1 more course(s)`）。
6. 總學分 = 列出的各類別（學院共構必修〔有定義時〕、系必修、系選修、通識）的已確認學分直接相加（每筆修課或通識紀錄只會落在一類，不會重複）。學分全程 `decimal`，不四捨五入。
7. 通識類別（`general_ed`）：已確認學分、修習中、待確認取自通識計算結果（3.5）；`state` 在版本規則判定之後再看：科目表通識要求（扣除抵免後）與通識架構各子項要求合計不相等 → `pending`，notes 註明「科目表 X 學分與通識課程架構 Y 學分不一致，待通識中心確認」（已確認學分照算）；否則已確認 ≥ 要求且**四個子項全部完成**才是 `done`，未完成時 notes 逐項列出未完成子項的缺口（例如「多元：還需要 1 個領域」）。`subItems[]` 逐項列出子項進度。

#### 抵免結果（FR-03、FR-05）— `CreditTransferResolver`

學生可替「已通過、未分類的科目表課程紀錄」登錄抵免結果（`Enrollment.CreditTransfer`／`TransferCourseId`）。一筆紀錄實際採計哪一門課、幾學分只在 `CreditTransferResolver` 判斷，學分計算、必修檢核與修課紀錄列表共用，依序：

1. 原課程在版本分類表內 → 照原課程採計，抵免結果保留但不套用。
2. `Course` 且抵免對象在分類表內 → 以抵免對象的課程 Id、學分與類別採計（`CountsAsOtherDept` 的抵免對象照樣併入他系上限；類別規則未確認時照常待確認）。
3. `Course` 但抵免對象不在分類表內 → 未分類待確認，原因「抵免對象不在目前適用的科目表內」。
4. `OtherDept` → 以他系選修採計，學分用原課程學分，與其他他系課程共用承認上限；版本沒有上限規則時照「他系選修承認上限的規則未取得」。
5. `NotGranted` → 列入 `uncategorized.notCounted`，原因「不予抵免（學生自行登錄）」。
6. 沒有抵免結果 → 依步驟 3 的 `DeclaredCategory` 判斷。

清單上的課名、學期維持原紀錄；`credits` 是採計學分；`note` 註明抵免（抵免新系課程時含抵免對象與原學分）並寫「學生自行登錄，以學校核定為準」。狀態分流照舊（例如登錄後改成未通過就不採計，抵免結果保留）。

### 3.4 必修檢核（FR-06）— `RequiredCourseChecker`

每個必修要求：有 `Passed` 紀錄 → `done`（附 enrollmentId）；否則若有已確認的替代規則且替代課 `Passed` → `done`（附替代課與規則依據）；有未確認的替代規則且替代課 `Passed`，或本課有 `Unconfirmed` 紀錄 → `pending`；其餘 `not_done`（有 `InProgress` 時 note=修習中）。不因課名相似自動抵認。紀錄依**採計課程**歸屬：抵免新系課程的紀錄算在抵免對象上，`note` 加上「抵免自「<原課名>」（學生自行登錄，以學校核定為準）」；本課另有同狀態的紀錄時以本課紀錄為準；不予抵免的紀錄不認列。只採用學生登錄的抵免結果，不依課名推定。

### 3.5 全校共同判定（FR-03、FR-05、FR-07、FR-08）— `GeneralEdEvaluator`、`ThresholdEvaluator`

輸入：依入學學年度選出的規則集（2.4）＋學生的 `GeneralEdRecords`、`CommonItemStates`、學院（由目前系所查學號系所代碼表）、修課紀錄中已通過的課名（判定管院抵免用）。純函式，decimal 不四捨五入。**沒有填任何內容是「未完成」，不是待確認**；待確認只用在規定或方式無法由系統判定的情形（BR-03③）。

**通識（`GeneralEdEvaluator`）**
1. 英文：`english_a`、`english_b`、`english_rw` 每個 `Passed`／`Waived` 計 2 學分，要求 6。
2. 核心：`GeneralEdRecords`（`Group=core`）只算 `Passed`／`Waived`，`InProgress` 另列修習中。舊制每個領域採計 `min(領域學分, 6)`，兩領域都滿 6 才完成；新制採計 `min(合計, 9)`，另檢查兩領域各至少 1 門。超修列為不採計。
3. 多元：`架構要求 = minCredits（11 或 9）`；該學院有抵免（`waivers`，目前只有管理學院）時，`要求 = minCredits − 抵免學分`（管院 10 或 8），抵免成立（修課紀錄中 `byCourseName` 已通過）時另算入「運算思維」領域、架構學分加 1。`計入通識的學分 = min(已通過與已抵免的多元學分, 要求)`；`Domain` 為空的紀錄不計學分與領域，列為待確認（「請選擇領域」）。完成條件：多元學分達要求且領域數 ≥ `minDomains`（3，含抵免領域）。
4. 全人（只有新制）：深耕學園判定為完成時 1 學分。
5. 子項要求（扣除抵免後）加總：113 資管 6＋12＋10＝28；114 資管 1＋6＋9＋8＝24。

**門檻（`ThresholdEvaluator`，回傳 `physical_ed`、`shengeng`、`english_test` 三項）**
- 體育：`pe_1`～`pe_4` 中 `Passed`／`Waived` 的個數，達 4 為 `done`，其中抵免的學期數註記在 `detail`。
- 深耕時數制（舊制）：`artCounted = min(art, 8) + min(humanities, 8)`；`publicAffairs ≥ 4`、`service ≥ 8`、`artCounted ≥ 16` 全成立為 `done`；`items[]` 逐項列出（公共事務、服務學習、藝術類、人文類、藝文合計），超過上限的小時數註記「不計入」。
- 深耕分數制（新制）：`Value ≥ 60` 且四個布林都為真為 `done`；缺類別時 `detail` 為「尚未參加：人文講座」，分數不足時 `shortfall` 為尚缺分數。
- 英檢：依 `method` 的類型判定（2.4）；`min_score` 未達標時 `detail` 為「多益差 20 分（標準 600）」；培力英檢單項未達時為「讀 95 低於單項標準 100」；`review` 類一律 `pending`、`detail`＝「須經語文中心審核登錄」；通過時 `detail` 附「須持成績單正本至語文中心辦理登錄」。`basis` 為「長庚大學英文畢業門檻實施辦法 第二條第六款」這類依據。
- 深耕學園的實際認證以服務學習中心紀錄為準（系統不記錄學期，不檢查藝文每學期認證上限）。

### 2.4 `common-rules.json` 形狀（全校共同規則，design D1）

依 `Student.AdmissionYear` 選規則集：113（含）以前 → `ge-112`（`admissionYearTo=113`），114（含）以後 → `ge-114`（`admissionYearFrom=114`）。沒有任何規則集涵蓋時用最後一組。通識與深耕是全校規定，沿用科目表版本時用科目表年度會選錯，所以不看版本。

```jsonc
{ "version": 1, "ruleSets": [{
    "key": "ge-114", "name": "…", "nameEn": "…", "admissionYearFrom": 114, "admissionYearTo": null,
    "source": { "document": "114 學年度第一學期通識課程表", "version": "114.05.08", "url": "https://www.cgu.edu.tw/ge/…", "retrievedOn": "2026-11-17", "applies": "114 學年度（含）後入學" },
    "generalEd": {
      "groups": [ // holistic（只有 ge-114）／english／core／diverse
        { "key": "core", "name": "核心", "nameEn": "Core", "minCredits": 9, "domainMinCourses": 1,       // ge-112：minCredits 12，domains[].minCredits 6
          "domains": [ { "name": "藝術與人文思維", "nameEn": "…" }, { "name": "公民與社會探究", "nameEn": "…" } ] },
        { "key": "diverse", "minCredits": 9, "minDomains": 3, "domains": [ /* 人文藝術、社會科學、自然科學、運算思維、跨域學習與實踐 */ ] },
        { "key": "english", "minCredits": 6, "courses": [ { "key": "english_a", "name": "基礎英文（A）", "credits": 2 }, … ] } ],
      "catalog": [ { "key": "core:公民與社會探究:法學緒論", "group": "core", "domain": "公民與社會探究", "name": "法學緒論", "credits": 3,
                     "excludedDepartments": [], "excludedColleges": [] } ],      // ge-112 175 門、ge-114 167 門
      "waivers": [ { "college": "管理學院", "byCourseName": "人工智慧語言與產業應用", "group": "diverse", "domain": "運算思維", "grantsCourseName": "人工智慧概論", "credits": 1 } ] },
    "thresholds": {
      "physicalEd": { "required": 4, "semesters": [ { "key": "pe_1", "name": "大一上" }, … ] },
      "shengeng": { "mode": "hours" /* ge-112：publicAffairsMin 4、serviceMin 8、artCap 8、humanitiesCap 8、artTotalMin 16 */ },
                  // 或 { "mode": "score", "minScore": 60, "maxScore": 100, "minTimesEach": 1, "categories": [公共事務、藝術活動、人文講座、服務學習] }（ge-114）
      "englishTest": { "source": { … 0670002 … }, "methods": [ { "key": "toeic", "type": "min_score", "min": 600, "unit": "分", "article": "第二條第六款" }, … ] } } }] }
```

- 課程清單照 PDF 完整建檔；課名不翻譯。同一門課在兩制可能屬不同領域（例如臺灣史：舊制公民與社會探究、新制藝術與人文思維）；新制兩筆臺灣史（一般、全英語授課）合併成一筆；同一規則集內課名不重複（API 與唯一索引都以課名判斷「同一門課」）。
- 不得選修：系所簡稱對應成系統實際的系所全名（資管系→資訊管理學系、醫管系→醫務管理學系、工管系→工商管理學系、數金系→數位金融科技學系、資工系→資訊工程學系、中醫系→中醫學系、化材系→化工與材料工程學系、醫技系→醫學生物技術暨檢驗學系、生醫系→生物醫學系、AI 學系→人工智慧學系）放 `excludedDepartments`；「醫學院各系」「工程、管理、智慧運算學院學生」放 `excludedColleges`。「AI 學位學程」不是系統內的系所，沒有對應項。
- 學分：核心 3；多元預設 2，備註 0.2／0.3／0.4／0.5／1 學分的照備註；人工智慧概論 1；程式語言及其醫學應用、健康應用之程式語言 2。
- 英檢 `methods[].type`：`min_score`（填分數，`score ≥ min` 為通過）、`flag`（全民英檢中高級初試、英文工作坊，以 `passed` 判定）、`peili`（四項分數，`parts[]` 單項下限、`groups[]` 合計下限）、`review`（`other_equivalent`、`campus_progress`、`sat_act`，須語文中心審核，一律待確認）。共 10 種可判定＋3 種需審核。
- 所有規則都附 `source`（文件名、版本、網址、取得日期 2026-11-17）；PDF 與說明在 `資料來源/通識/`、`資料來源/畢業門檻/`。規定改版時只換這個檔案，不改程式。

### 2.5 全校共同的資料模型與資料轉移

| 資料表 | 欄位 | 說明 |
|---|---|---|
| `GeneralEdRecords` | `Id`、`StudentId`、`Group`（`core`／`diverse`）、`Domain`（可空）、`CatalogKey`（可空）、`Name`、`Credits`（>0）、`Status`（CommonStatus）、`UpdatedAt` | 核心與多元的逐門紀錄；唯一索引（`StudentId`、`Name`）；`Domain` 為空只出現在轉移來的舊紀錄；刪除學生串聯刪除 |
| `CommonItemStates` | `StudentId`、`Key`、`Status`（可空）、`Value`（decimal，可空，≥0）、`DetailJson`（可空）、`UpdatedAt` | 每個學生每個項目一列，主鍵（`StudentId`、`Key`）；刪除學生串聯刪除 |

`CommonItemStates.Key` 與內容：

| Key | 內容 |
|---|---|
| `english_a`、`english_b`、`english_rw` | `Status`：`Passed`／`Waived`；沒有列＝未完成 |
| `pe_1`～`pe_4` | 同上（大一上、大一下、大二上、大二下） |
| `shengeng_hours`（舊制） | `DetailJson = { "publicAffairs", "service", "art", "humanities" }`，單位小時（各 ≥ 0，一位小數） |
| `shengeng_score`（新制） | `Value`＝總分（0～100）；`DetailJson = { "publicAffairs", "art", "humanities", "service" }`（布林，是否參加過） |
| `english_test` | `DetailJson = { "method", "score"?, "listening"?, "reading"?, "speaking"?, "writing"?, "passed"? }` |

時數制與分數制用不同的 key；學生改入學學年度時兩邊的資料都留著，切回來不會遺失，`GET /api/common` 只回該生適用的那一種。`ThresholdRequirements`、`StudentThresholdRecords` 兩張表已移除。

Migration `RestructureCommonRequirements`（先建新表、轉移資料、再丟舊表；以 `PRINT` 輸出轉移前的筆數）：
- `Enrollments` 中 `DeclaredCategory=GeneralEd`、自填、狀態為已通過或修習中的紀錄 → `GeneralEdRecords`（`Group=diverse`、`Domain=NULL`、同學生同課名只留一筆，已通過優先）；所有 `DeclaredCategory=GeneralEd` 的 `Enrollments` 刪除（含未通過、尚未確認）。
- 每位學生體育已完成的紀錄數 n（最多 4）→ `pe_1`～`pe_n`（`Passed`）。
- 英文與深耕的舊紀錄沒有通過方式與類別，無法對應新欄位，不轉移（轉移前筆數會印在輸出）。
- 回滾（`Down`）只重建兩張舊表，不含舊紀錄；部署前先備份資料庫。
- 體育、全民國防、其他類別的舊修課紀錄保留，標示舊類別，只能刪除（見修課紀錄）。

### 2.3 英文課程名稱（`Course.NameEn`）

- 來源：長庚課程查詢網站（`https://catalog.cgu.edu.tw/IsService/api/Course`）每個班級的 `ECOURSENAME`。`資料來源/課表/fetch_courses.py` 彙整 111 學年度以後所有開放查詢的學期（目前 111-1 到 115-1，含暑期），產生「中文課名 → 英文課名」對照檔 `course-names-en.json`；**同一中文課名有多種英文寫法時取最新學期的**，英文名去頭尾空白。重新彙整：在 `資料來源/課表/` 執行 `python fetch_courses.py`（重抓開課資料）或 `python fetch_courses.py --names-only`（只重建對照檔與系所英文名稱，不重抓開課資料）。
- 比對規則：**中文課名（去頭尾空白）完全相符**才填 `NameEn`，不做任何模糊比對（`統計學(1)` 與 `統計學(一)` 視為不同課，與 BR-03「不因課名相似自動抵認」一致）。對不到、或學生自填的課（`Origin=SelfReported`）為 `null`，前端顯示中文課名；系統不自行翻譯課名。
- `DbSeeder`：建立科目表課程時填入；另有「英文課名」步驟每次啟動都檢查既有科目表課程，對得到且與現有不同才更新，重跑不產生重複資料（`Course` 以開課單位＋名稱＋學分＋來源唯一，見 2.2 匯入第 6 點）。更新對照檔後重啟後端即可同步。
- 預選排課的班級直接用 `courses-latest.json` 裡每個班級自己的 `nameEn`，不經這張對照。

### 3.6 課業諮詢（FR-09、BR-06、QR-04）— `ChatService`

資料來源有三類：**法規**（學則、學生選課實施辦法、抵免學分辦法、英文畢業門檻實施辦法，共 98 條）、**各系科目表規則**（22 個學系／學制、96 份版本）、**全校共同規則**（`common-rules.json`）。三類都轉成同一種「知識段落」（`KnowledgeChunk`），由 `KnowledgeIndex` 以二元字組加同義詞、topics 計分檢索；每個段落有固定、唯一的**段落標示**（`Cite`），例如「長庚大學學則 第13條」「資訊管理學系 114 學年度入學科目表：系選修」「全校共同規則（114 學年度起入學）：深耕學園」。段落在後端第一次使用時由資料庫與 `common-rules.json` 建立並快取在記憶體，不另存文字複本。

流程（程式碼在 `ChatService.AskAsync`）：

1. **輸入驗證與限流**：問題空白或超過 300 字 → `400`（`errors.question`）；同一 IP 每分鐘 20、每天 100，超過 → `429`。兩者都在任何處理階段事件之前結束，不檢索也不呼叫 LLM。每則問題計一次，不論後面呼叫幾次 LLM。
2. **個人資料問題**：現行正規式（含「我還差」「我的學分」「我能不能畢業」等樣式，英文有對應樣式）先執行，命中 → `kind=redirect`、`redirectTo=/progress`，不呼叫 LLM。
3. **理解問題**（`QuestionRouter`；階段 `understanding`）：LLM 已設定時，把最近 6 則問答（每則截 300 字，學生自己打的個人資料問題不送）、本則問題與可用系所清單（約 22 行）送給**理解模型**（`RouterModel`，沒填用 `Model`；逾時 10 秒、`max_tokens` 固定 400）。提示詞要求只輸出 JSON；模型包在 ```` ```json ```` 區塊或前後夾帶說明時仍可解析。輸出：
   `{ intent: query|clarify|guide|off_topic|personal, standaloneQuestion, queries[≤3], department, admissionYear, clarify:{question,options[≤3]}, reply }`。
   程式一律重新檢查：JSON 壞掉或 `intent` 不合法 → 視為理解失敗；`queries` 取前 3 組、每組截 60 字；`department` 必須對照到已建置的系所（`DepartmentDetector.Resolve`），`admissionYear` 必須在科目表有的年度，否則丟棄該欄位；`guide`／`off_topic` 的 `reply`、`clarify.question` 含「第N條」、段落標示字樣（科目表、全校共同規則、附表）或超過 150 字時，改用程式的固定文字（`ChatPrompts`），避免模型在這裡夾帶規定內容。
   - `personal` → 同第 2 點；`guide`／`off_topic` → `kind=guide`（無出處）；`clarify` → `kind=clarify`、`clarify.need=meaning`，選項取模型的（最多 3 個）。
   - **理解失敗、逾時或沒設定 LLM**：改走關鍵字流程（原問題加同義詞檢索；系所與年度由 `DepartmentDetector` 決定；追問時把上一則提問接在短句前面再查一次），不直接回覆查不到。理解步驟逾時不影響回答，也不算 `fallbackReason`。
4. **決定系所、入學年度、修讀方式**：順序為「本則問題（`DepartmentDetector` 從文字抓到的，其次理解模型給的）→ 對話中先前的使用者提問 → 請求的 `department`／`admissionYear`」。
   - 系所對照 `Data/Seed/dept-aliases.json` 與科目表的系所全名，**最長比對優先**（「學士後護理」優先於「護理」、「中醫系」優先於「醫系」），英文別名要整字比對（`AI`、英文系名）；只認已建置科目表的系所。護理學系的學士班與學士後是兩個條目。
   - 入學年度認「114 學年度」「114 入學」「114級」「大一 115」、整句只有三位數，或沒有單位的三位數（例如「中醫系 114 單主修」）；只接受科目表有的年度（目前 109～115）。
   - 修讀方式只看「單主修」「雙主修」字樣（中醫學系）；沒寫就兩種都保留，回答時分別說明。
5. **檢索**（階段 `searching`）：查詢＝原問題（英文先展開成中文關鍵詞）＋理解模型補完的問題與改寫字詞＋把系所簡稱換成全名的版本（科目表標示用全名）。限縮：科目表段落只留該系所（有年度時只留 `AdmissionYears` 含該年度的那一份版本，沿用他年版本時記下沿用來源）；全校共同段落只留含該入學年度的規則集；法規不限縮。年度篩選用的 `AdmissionYears` 與 `CurriculumResolver` 讀的是同一份 `CurriculumAssignment`（有測試比對兩者一致）。最高分低於門檻 `MinScore` → `kind=not_found`，文字由程式組成（理解出的問題摘要、查過哪些來源、建議洽教務處註冊組或系辦）。學則與選課辦法同時命中同一主題時，學則排在前面（BR-06③）。
6. **缺少系所或年度時由程式判斷，不交給模型**（design D5）：
   - 「科目表問題」＝科目表段落的最高分達全體最高分的 85%（只看學生自己的說法，不受理解模型改寫字詞影響，見第 13 點）（`CurriculumFocusRatio`；學分、選修這類字眼在學則也很常見，不能只看第一名）。
   - 沒有系所且是科目表問題 → `kind=clarify`、`need=department`，選項為 22 個系所（英文模式用英文系所名稱），不呼叫回答模型。問題含多段（以問號、句號切開）、有一段需要系所而另一段是法規問題時，照常回答法規部分，答案最後接上反問（`kind=answer` 且 `clarify` 有值）。
   - 有系所、沒有年度、是科目表問題：把命中段落在該系所各版本的同一段都找出來，比對 `ContentKey`（只依學分數字與選修限制，不含備註）。各版本相同 → 全部送給回答模型，要求合併說明並註明適用年度；不同的學分類（畢業學分、各類別）→ 全部送出，要求分年度列出；不同的**必修、課程替代**（長內容）→ `kind=clarify`、`need=admissionYear`，選項為該系所可選的年度，不呼叫回答模型。問「必修有哪些」「替代」或問學分時，必修、課程替代、畢業學分段落一定會補進檢索結果（詞面檢索常把長內容的段落排在後面）。
   - 全校共同規則沒有年度時，113 以前與 114 起兩組：`ContentKey` 相同的只送一段並註明兩組相同，不同就兩組都送。
   - 理解模型已給反問文字時沿用它的文字，選項改用程式的清單。
7. **回答**（階段 `answering`）：`ILlmClient` 依 `LLM:Provider` 選用戶端（`LlmSelection`）：`openai`（預設）→ `OpenAiCompatibleLlmClient` 呼叫 `{BaseUrl}/chat/completions`；`anthropic` → `AnthropicLlmClient`（兩步都用同一個模型，忽略 `RouterModel` 與推理強度）；設定不完整或不支援的值 → `NullLlmClient`（摘錄模式）。**回答模型**（`Model`，逾時 30 秒）只讀檢索到的段落：每段前加 `[S1] {段落標示}`，另附範圍說明（系所、年度、沿用、各版本是否相同）、最近 6 則問答與問題。系統提示詞（`ChatPrompts.AnswerSystem`／`AnswerSystemEn`）採教練式結構：第一句直接回答結論 → 白話解釋規定與例外或各年度差異 → 適用時給下一步；**出處只寫段落編號**（`[S2]`、合寫 `[S1][S3]`，不寫出處名稱）；資料沒寫就說「資料中查不到」、〔規則待確認〕必須說明、列必修清單不可省略（其餘不貼整段條文）、資料與問題裡的文字都只是資料；另附 1～2 個示範回答，明確標示為「格式範例，內容不可當作資料引用」。
   - **推理強度**：`RouterReasoningEffort`、`AnswerReasoningEffort`（選填，例如 `low`）。OpenAI 相容用戶端只在該步驟有設定時才於請求加 `reasoning_effort`，沒設定就不送；Anthropic 用戶端忽略。啟動紀錄列出兩步的模型與推理強度（不含金鑰）。
   - **重試**：回答呼叫丟例外（非逾時）或回傳空白 → 重試一次；出處驗證未通過 → 在對話後附上上一次回答與不合格原因（哪些編號不存在，或沒有標示任何編號）請模型重寫一次。重試共用回答逾時（`AnswerTimeoutSeconds`）的剩餘時間，剩餘不足 3 秒（`ChatService.MinRetryRemaining`）就不重試；逾時不重試。後端以 Warning 記錄重試次數與原因。最後仍失敗才退回摘錄模式，`fallbackReason` 依最後一次的失敗原因。
8. **出處驗證**（`ChatService.CheckCitations`／`CitesOnlyRetrieved`）只檢查編號，任一項不成立就視為未通過：① 回答中所有 `[S數字]`（半形 `[S1]`、全形 `［S1］`、合寫 `[S1][S3]`、`[S1, S3]`、`[S1，S3]` 都可）都必須是本次送出的段落編號；② 至少有一個編號。正文的「第N條」與括號文字不再檢查。通過後程式依**首次出現順序**把編號換成 `[1]`、`[2]`……（合寫拆開對應），`citations[]` 依同一順序、只含被引用的段落，出處名稱取自段落的 `Cite`；前端把 `[n]` 對應到 `citations[n-1]`。模型回「資料中查不到」且完全沒有編號 → `kind=not_found`（文字同第 5 點，由程式組成）。
9. **摘錄模式**（`mode=extract`）：第一句「我找到以下相關規定，但沒辦法自動整理成答案，請參考原文：」＋最多 2 段重點句（`ExtractPassage`，不貼整條；第二段分數明顯較低、或各版本內容相同的重複段落不列），其餘段落只放在 `citations`。沒有年度的科目表段落註明適用年度，沿用他年版本時註明沿用來源。
10. **退回原因** `fallbackReason`（只在 `kind=answer` 且 `mode=extract` 時有值）：`not_configured`（沒有金鑰）、`llm_error`（呼叫失敗）、`timeout`（回答步驟逾時）、`citation_mismatch`（出處驗證未通過，重試後仍未通過）。後端以 Warning 記錄原因與重試；出處驗證未通過時另記模型原文的前 500 字。
11. 每則回答附 `disclaimer`「僅供參考，正式規定以教務處公告為準」與 `sources[]`（四份法規的修正日期，加上本次用到的科目表與全校共同規則來源）。不讀取、不傳送任何學生個資；`history` 只含學生在本次對話中自己打的文字，後端不保存對話。
12. 語言（依 `Accept-Language`，見 1.1）：中文請求的文字與出處完全是中文。英文請求：
    - 檢索仍用中文段落。`EnglishQuestion` 把常見英文關鍵詞展開成中文檢索詞再檢索（純英文問題只用展開後的中文詞，含中文字時保留原文再加展開詞）；需要個人資料的英文問法同樣導向 `/progress`。
    - 理解模型的 `reply`、`clarify` 與回答用英文；段落標示與原文維持中文，**出處驗證不變**。系統提示詞改用英文版，條文沒寫時模型要回固定句 `Not found in the provided regulations`，後端據此改成 `kind=not_found`。
    - 程式組成的查不到、引導、反問文字與 `disclaimer` 都有英文版本；反問選項用英文系所名稱（`DepartmentDetector` 也認英文名稱）。摘錄模式的 `answer` 是一句英文說明加中文原文摘錄。
13. **題庫與門檻校正**（QR-04；`Data/chat-question-bank.json`、`ChatQuestionBankTests`、`ChatLlmEvalTests`）：
    - **60 題**：有答案 40（法規 20、系所與全校共同規則 14〔含 1 題規則待確認：中醫系單主修他系選修〕、口語簡稱 6〔二一、被當、擋修、停修、超修、多益〕）、無關或未規定 10（含 2 題個人資料導向進度頁）、需反問 6（3 題缺系所、1 題缺年度、2 題意思不清楚）、亂碼或打招呼 4。系所題的期望段落與數字都對照 `curriculum-*.json`、`common-rules.json` 查證。
    - **自動測試（每次建置，不連網）**，捏造出處 0 次：① 假理解模型（每題帶一份「理解模型應輸出的 JSON」，也驗證它能通過 `QuestionRouter` 的重新檢查）＋假回答模型（把資料段落的標示都放進括號當出處）：40／40、10／10、6／6、4／4；有答案題另檢查送給回答模型的資料有限縮後該有的內容（沿用說明、規則待確認、各版本數字）。② 理解失敗（關鍵字流程）與③ 沒設定 LLM（摘錄模式）：同一份題庫，口語題一樣通過；沒有理解模型就無法判斷的題目（意思不清楚、亂碼、打招呼、純離題）期望是「查不到」。
    - **`MinScore` 校正**（索引含科目表與全校共同規則後，BM25 的平均長度變大，法規條文的分數比只有法規時高約 2 倍：同一批有答案的法規題，最低分由 8.7 升到 16.5 左右）。以 60 題加三題探測題（有「學分」字眼、屬課業範圍但資料沒規定：學分費可否分期、怎麼繳、可否退費）量測最高分，兩種流程（關鍵字／假理解模型）結果一致：

      | 題目 | 最高分 |
      |---|---|
      | 該查不到（課業範圍內）：三題學分費探測題 | 3.5 |
      | 有答案題最低：Q20 16.8、Q05 16.5、C03 15.6；需反問系所或年度的 R04 15.7、R01 11.1 | 11.1～16.8 |
      | 最低的合法題：R02「必修課有哪些？」 | 9.0 |

      課業範圍外的題目（宿舍、獎學金、學費、天氣…）由同義詞與 topics 的範圍判斷擋下，與 `MinScore` 無關（分數可以很高，例如「學費」17.0）。試算（有答案或需反問的題目被擋／該查不到的題目放行）：4～8 分 0／0；9.5 分 1／0；11 分 1／0；12 分 2／0；14 分 2／0。可用範圍是 3.5～9.0，取中間偏上的 **6.5（維持不變）**，兩側間距 3.0 與 2.5，測試要求兩側間距至少 0.5。
    - **已知限制**：兩題探測題「學分費怎麼計算」（7.1）與「一學分的學分費是多少錢」（10.3）會命中學則第 20 條（學分計算方式），分數落在 R02 之上、與合法的短問句重疊，單靠分數分不開；其他「相關條文但沒有答案」的問題（選課網站打不開 27.3、請假單在哪裡下載 29.9、成績單怎麼申請 20.5、休學期間可否住宿舍 35.8）本來就會命中相關條文。這類問題交給回答模型說「資料中查不到」（沒有出處就改成 `kind=not_found`）；沒有 LLM 時，摘錄模式會列出相關條文並註明沒辦法整理成答案。
    - **`CurriculumFocusRatio` 校正**：量測「科目表段落最高分／全體最高分」。需要科目表判斷的題目（R01 缺系所 0.90、R03 0.95、C03 與 C13 無年度各版本展開 1.00）最低 0.90；不是科目表問題的法規與口語題最高 Q08「體育課是大幾必修」0.78。舊值 0.8 與 Q08 只差 0.02，**改為 0.85**（間距 0.05～0.07）。R02「必修課有哪些」的比例只有 0.48（必修段落很長、詞面分數低），改以「必修清單」字樣加上有科目表段落命中判斷要不要反問系所，不看比例。
    - **校正中發現並修正的兩個問題**：① 理解模型改寫的檢索字詞（例如「系選修 最低學分」）帶有法規也常見的字，會把法規分數拉高而蓋過科目表段落，導致缺系所的題目被當成法規題直接回答；現在「科目表問題」的比例改取「學生自己的說法（原問題、補完的問題、系所全名版本）單獨查」與合併查詢兩者的較大值，與理解模型的字詞無關。② 沒有系所而問必修清單時，關鍵字流程回答了選課辦法第 1 條；現在會反問系所（有科目表段落命中才反問，「體育必修課」這類全校共同的問題不受影響）。`ChatService` 另以 Debug 紀錄輸出每題的檢索最高分與科目表比例，供校正使用（不含問題文字）。
    - **學校 LLM 實測**（任務 4.2；`ChatLlmEvalTests`，環境變數 `CHAT_LLM_EVAL=1` 才執行，金鑰只讀使用者祕密 `safinal-server`；完整結果表在 [`chat-llm-eval.md`](chat-llm-eval.md)）：A＝理解 gpt-oss-120b＋回答 gpt-6-sol、B＝兩步都 gpt-oss-120b，各跑兩輪 60 題（回答長度上限 1000／4000、理解逾時 10／20 秒），**捏造出處 0 次**。

      | | A | B |
      |---|---|---|
      | 通過（兩輪） | 56／60、56／60 | 57／60、57／60 |
      | 回答模式為 llm（有答案 40 題） | 11、13 | 23、20 |
      | 平均耗時（有答案題平均） | 15.0 秒（18.7）、16.4 秒（20.9） | 18.3 秒（24.4）、21.1 秒（28.2） |
      | 退回摘錄的主因 | `llm_error` 27、23：gpt-6-sol 常回 HTTP 200 但 `content` 為空（與長度上限無關） | `citation_mismatch` 12、11；第二輪另有 `timeout` 9 |
      | 理解步驟 | 逾時 10 秒時約 15% 逾時；20 秒時無逾時，但仍有 6 次輸出無法使用或失敗（改走關鍵字流程，不影響通過率） | 同左 |

      **建議設定**：兩步都用 gpt-oss-120b（`Model`＝`RouterModel`＝`gpt-oss-120b`），`RouterTimeoutSeconds` 20、`AnswerTimeoutSeconds` 45。選定設定的平均耗時約 18～21 秒（有答案題 24～28 秒），**未達設計目標的「一般問題 10 秒內」**；待辦：對空內容重試一次後再評估 gpt-6-sol、依 `citation_mismatch` 的模型原文調整提示詞的出處格式、縮短理解步驟的提示詞。

      **任務 7.6 重測**（編號出處＋重試＋教練式提示詞，兩步 gpt-oss-120b、`RouterReasoningEffort`＝`AnswerReasoningEffort`＝`low`、逾時 20／45 秒、回答長度上限 4000；結果在 [`chat-llm-eval-low.md`](chat-llm-eval-low.md)）：通過 58／60，**捏造出處 0 次**；有答案 40 題中 AI 整理 33 題（4.2 為 20～23 題），退回摘錄 6 題全為 `citation_mismatch`；中位數 10.8 秒、有答案題平均 15.4 秒、回答步驟平均 11.2 秒（4.2 為 24～28 秒）。**建議設定**：兩步 gpt-oss-120b、推理強度 `low`、`RouterTimeoutSeconds` 20、`AnswerTimeoutSeconds` 45。一般問題中位數接近 10 秒，平均仍略高於設計目標。


## 4. API

除標示「公開」者外都需登入。

### 帳號

| 方法 | 路徑 | 請求 | 成功 | 失敗 |
|---|---|---|---|---|
| GET | `/api/auth/student-no-preview?studentNo=` 公開 | | `200 {studentNo, email, department, program:"學士班", admissionYear}`：依學號預填（BR-08），不透露學號是否已註冊 | `400 請輸入長庚大學部學號`，`errors["studentNo"]` |
| POST | `/api/auth/register` 公開 | `{name, studentNo, department, program?, admissionYear, grade, password}`；`program` 省略為學士班（學士後護理送 `department:"護理學系", program:"學士後"`）；`admissionYear` 107～目前學年度；`grade` 1～7；姓名必填、最多 40 字 | `201 {studentNo, email, department, admissionYear, verificationRequired, devVerifyUrl?}` | 400（`errors` 鍵：`name`、`studentNo`、`department`、`admissionYear`、`grade`、`password`）、409 此學號已註冊 |
| POST | `/api/auth/resend` 公開 | `{email}` | `200 {message, devVerifyUrl?}`（不論帳號是否存在都回 200；驗證關閉時不寄信） | |
| POST | `/api/auth/verify` 公開 | `{userId, token}` | `200 {message}` | `400 連結已失效` |
| POST | `/api/auth/login` 公開 | `{email, password}`：`email` 為 `學號@{Auth:EmailDomain}`，不分大小寫；只填學號、網域不符一律當作帳號錯誤 | `200 Me` | 401 帳號或密碼錯誤、403(`code=unverified`，只在驗證開啟時) |
| POST | `/api/auth/logout` | | `204` | |
| GET | `/api/auth/me` 公開 | | `200 Me`；未登入 `401` | |
| GET | `/api/account/summary` | | `200 {enrollmentCount, thresholdRecordCount}`（`thresholdRecordCount`＝全校共同項目列數＋通識課程筆數，欄位名稱沿用） | |
| DELETE | `/api/account` | `{password, acknowledge: true}` | `200 {message:"帳號已刪除"}` | `400` |

`Me = { studentNo, email, name, department, program, studyMode, track, admissionYear, grade, deptFromStudentNo, transferred }`（`transferred`＝目前系所與學號系所不同；`grade` 為 1～7，舊帳號可為 `null`）。

**信箱驗證開關** `Auth:RequireEmailVerification`（預設 `false`）：關閉時註冊後帳號立即啟用、不寄驗證信（`verificationRequired:false`），登入不檢查驗證狀態，逾期待驗證帳號的清除排程不執行；開啟時恢復 BR-09 的驗證、重寄與 24 小時清除流程。

### 基本資料與規則

| 方法 | 路徑 | 說明 |
|---|---|---|
| GET | `/api/meta/departments` 公開 | `[{ department, nameEn, college, programs: [{ program, studyModes: string[] }], tracks: [{ year, names: string[] }], admissionYears: number[] }]`。`admissionYears` 是該系已建置適用對照（含沿用他年版本）的入學年度，由小到大、不重複，沒有對照時為空陣列；聊天框年度選單使用（例：醫學系 `[110,111,112,113,114,115]`、中醫學系含 109、多數系所 `[112,113,114,115]`）。範例：`{ "department": "資訊管理學系", "nameEn": "...", "college": "管理學院", "programs": [{ "program": "學士班", "studyModes": [] }], "tracks": [], "admissionYears": [112,113,114,115] }`。`department` 是中文名（存進資料庫與比對用的值，不隨語言改變）；`nameEn` 是選課網站提供的英文名稱，沒有資料時為 `null`（兩種語言的請求都回傳，由前端決定顯示哪個） |
| GET | `/api/meta/admission-options` 公開 | `{currentYear, minYear:107, maxYear, minGrade:1, maxGrade:7}`。`currentYear` 依伺服器時間（台灣時間 8 月 1 日起換新學年度），`maxYear`＝`currentYear`。註冊與基本資料的入學年度、年級選單使用 |
| PUT | `/api/profile` | `{name, department, program?, studyMode?, track?, admissionYear, grade}` → `200 Me`。姓名必填、最多 40 字；`admissionYear` 107～目前學年度（不在該系支援範圍的年度照常保存）；`grade` 1～7；學系沒有該學制時錯誤放在 `errors["department"]`。 |
| GET | `/api/curriculum/applicability` | `Applicability`（見下） |
| GET | `/api/curriculum/courses?department=` | 適用版本的課程清單 `[{ courseId, name, nameEn, credits, category, categoryName, domain, listedTerm, required, inOwnVersion, sameNameInOwnDept }]`，另含學生自填過的課 `category=null`。`name` 永遠是中文課名；`nameEn` 是選課網頁的英文課名，對不到或學生自填的課為 `null`（兩種語言都回傳，由前端決定顯示哪個）。`categoryName`、`domain`、`listedTerm` 依語言。**`department`（可省略）**：系所全名；省略或與學生本系相同 → 本系清單（`inOwnVersion`、`sameNameInOwnDept` 都是 `false`）；其他系所 → **外系科目表清單**：以學生的學制與入學年度解析該系版本（含沿用其他年度，BR-04），有修讀方式的系（中醫系）合併該年度各修讀方式的全系版本，不附自填課程；`category`／`categoryName` 是該課在外系版本的類別（只作參考）；`inOwnVersion`＝同一門課也在本系適用版本內（同學院的學院共構課，會依本系類別採計）；`sameNameInOwnDept`＝不是同一門課但本系版本有同名同學分的課（只用來提示）。不在學號系所代碼表內 → `400 找不到這個系所`，`errors["department"]`；該系沒有適用版本 → `200 []`；未登入 `401` |

`Applicability = { state, label, department, admissionYear, documentYear?, carriedOver, carriedOverFromYear?, versionLabel?, revisedOn?, completeness?, rulesConfirmed?, needTrack?, notes: string[] }`

### 修課紀錄（FR-03、FR-04）

| 方法 | 路徑 | 說明 |
|---|---|---|
| GET | `/api/enrollments` | `[Enrollment]`，依學期新到舊 |
| POST | `/api/enrollments` | `{ courseId?, custom?: { name, credits, category? }, term, status }`，`courseId` 與 `custom` 擇一 → `201 Enrollment`；自填課程**一律是他系選修**（`category` 可省略；帶 `OtherDept` 也可以，帶其他類別 → `400 自填課程只能是他系選修`，`errors["custom.category"]`）；帶 `courseId` 時**宣告類別由後端決定**：課程在學生目前適用版本的採計分類內 → `declaredCategory=null`（依版本類別），不在（外系科目表清單選的課、自填過的課）→ `declaredCategory=OtherDept`（前端不送類別）。學生之後改系所時，版本規則優先於宣告，從新系清單選過的課自動依新系類別計算；同課同學期 → `409 同課程同學期已有紀錄`；欄位缺漏 → `400` 帶 `errors` |
| PUT | `/api/enrollments/{id}` | `{ term, status, declaredCategory? }` → `200`；`declaredCategory` 只能省略或等於現有值（自填課程的類別不能修改，否則 `400`）；舊類別的紀錄（`legacyCategory=true`）一律 `400 code=legacy_category`，只能刪除；403／404／409 |
| DELETE | `/api/enrollments/{id}` | `204`；403／404 |
| PUT | `/api/enrollments/{id}/credit-transfer` | 登錄或改選抵免結果：`{ outcome: "Course" \| "OtherDept" \| "NotGranted", targetCourseId? }` → `200 Enrollment`。依序檢查：擁有者（404／403）；可登錄（`canTransfer`，否則 `400 code=not_transferable`）；`outcome` 必填；`Course` 時 `targetCourseId` 必填且在目前適用版本的分類表內（沒有適用版本一律不符），其他兩種不得帶 `targetCourseId`（欄位錯誤 `errors["outcome"]`／`errors["targetCourseId"]`）。抵免對象清單前端用 `GET /api/curriculum/courses`（本人適用版本） |
| DELETE | `/api/enrollments/{id}/credit-transfer` | 清除抵免結果 → `200 Enrollment`；沒有登錄過也回 200；403／404 |

`Enrollment = { id, courseId, courseName, courseNameEn, credits, term, status, declaredCategory, category, categoryName, updatedAt, legacyCategory, canTransfer, creditTransfer }`（`category`／`categoryName` 是**採計後**的類別：抵免新系課程時為抵免對象的類別，以他系選修承認時為 `other_dept`，不予抵免時為 `excluded`，抵免對象不適用或未分類時為 `null`；`courseName`、`credits` 維持原紀錄。`canTransfer`＝已通過、科目表課程、沒有宣告類別且原課程不在目前版本內。`creditTransfer` 沒有登錄時為 `null`，否則 `{ outcome, targetCourseId, targetCourseName, targetCourseNameEn, targetCategoryName, applies }`，`applies=false` 表示目前不套用（原課程回到版本內，或抵免對象不在版本內，此時 `targetCategoryName=null`）。`courseNameEn` 見 2.3，學生自訂的課為 `null`；`categoryName` 依語言；`legacyCategory`＝改版前留下的體育、全民國防、其他、通識類別紀錄，前端標示「舊類別」且只提供刪除。通識類別的舊紀錄已由 migration 轉入全校共同頁，正常不會再出現）。`term` 格式 `^\d{3}-[12S]$`（S＝暑修）。

### 全校共同（FR-03、FR-07、FR-08）

通識（英文、核心、多元、全人）、體育、深耕學園、英文畢業門檻都在這裡登錄，全部不需要日期或學期。取代原本的 `/api/thresholds/requirements` 與 `/api/threshold-records`（已移除，回 `404`）。

| 方法 | 路徑 | 說明 |
|---|---|---|
| GET | `/api/common` | 規則集與來源、通識各群組的要求與判定、課程清單（含對該生是否不得選修）、已登錄的通識課程、各項目狀態、深耕與英檢的填寫樣式、三個門檻的判定結果 |
| PUT | `/api/common/items/{key}` | 寫入一個項目的狀態（同一個 key 重複呼叫是覆寫）→ `200 CommonItem`；請求 `{ status?, value?, detail? }`，依 key 驗證，見下 |
| DELETE | `/api/common/items/{key}` | 清除一個項目 → `204`（沒有內容也是 `204`） |
| POST | `/api/common/courses` | 新增核心或多元課程 → `201 CommonCourse`。請求 `{ catalogKey, status }`（從清單選）或 `{ group, domain, name, credits, status }`（自填，`group` 為 `core`／`diverse`）；`status` 為 `InProgress`／`Passed`／`Waived`。同課名已登錄 → `409 這門課已經登錄`；缺領域 → `400 請選擇領域`；不得選修 → `400 本系不得選修`（或「本學院不得選修」） |
| PUT | `/api/common/courses/{id}` | `{ status, domain? }` → `200 CommonCourse`；`domain` 只有領域未指定的舊紀錄可補，已有領域不能改（`400`）；403／404 |
| DELETE | `/api/common/courses/{id}` | `204`；403／404（前端刪除前需確認） |

`PUT /api/common/items/{key}` 的 `key` 與請求內容：

| key | 請求 | 驗證 |
|---|---|---|
| `english_a`、`english_b`、`english_rw`、`pe_1`～`pe_4` | `{ "status": "Passed" }` 或 `"Waived"` | 其他值 → `400`（`errors.status`）。要改回未完成用 `DELETE` |
| `shengeng_hours`（113 以前入學） | `{ "detail": { "publicAffairs": 4, "service": 8, "art": 8, "humanities": 8 } }` | 各欄位 ≥ 0（負值 → `400 數值需為 0 以上`，`errors["detail.service"]`），最多一位小數、≤ 9999.9；沒帶的欄位當 0 |
| `shengeng_score`（114 以後入學） | `{ "value": 64, "detail": { "publicAffairs": true, "art": true, "humanities": true, "service": true } }` | `value` 0～100（負值 → `數值需為 0 以上`；> 100 → `400 分數需介於 0 到 100`，`errors.value`）；沒帶 `value` 當 0，沒帶的布林當 false |
| `english_test` | `{ "detail": { "method": "toeic", "score": 650 } }` | `method` 必須在規則檔內（`detail.method`）；`min_score` 類需要 `score`；`flag` 類用 `passed: true/false`；`peili` 需要 `listening`、`reading`、`speaking`、`writing` 四項；`review` 類只需要 `method` |

key 不在 `english_a`／`english_b`／`english_rw`／`pe_1`～`pe_4`／`shengeng_hours`／`shengeng_score`／`english_test` 內 → `404`。key 不屬於該生適用的規則集（例如 114 入學寫 `shengeng_hours`）仍接受並保存，但 `GET` 只回該生適用的那一種。

`GET /api/common` 回應：

```jsonc
{
  "ruleSet": { "key": "ge-114", "name": "114 學年度（含）後入學通識架構", "admissionYearFrom": 114, "admissionYearTo": null,
               "source": { "document": "114 學年度第一學期通識課程表", "version": "114.05.08", "url": "https://www.cgu.edu.tw/ge/ServerFile/Get/…",
                           "retrievedOn": "2026-11-17", "applies": "114 學年度（含）後入學", "providedBy": null } },
  "student": { "department": "資訊管理學系", "college": "管理學院", "admissionYear": 114 },
  "generalEd": {
    "ruleSetKey": "ge-114",
    "groups": [                       // 依序 holistic（只有新制）、english、core、diverse
      { "key": "core", "name": "核心", "required": 9, "confirmed": 6, "inProgress": 3, "pending": 0, "state": "not_done",
        "notes": ["尚缺 3 學分", "公民與社會探究至少要修 1 門"],
        "domains": [ { "name": "藝術與人文思維", "nameEn": "Arts and Humanities Thinking", "required": null, "counted": 6, "total": 6, "inProgress": 3, "courseCount": 2, "done": true, "note": null } ],
        "minDomains": null, "domainCount": null, "domainMinCourses": 1, "frameworkRequired": null, "frameworkConfirmed": null, "waiver": null, "courses": [] },
      { "key": "english", "name": "英文", "required": 6, "confirmed": 2, …,
        "courses": [ { "key": "english_a", "name": "基礎英文（A）", "credits": 2, "status": "Passed" },
                     { "key": "english_b", "name": "基礎英文（B）", "credits": 2, "status": null } ] },
      { "key": "diverse", "name": "多元", "required": 8, "confirmed": 4, …, "minDomains": 3, "domainCount": 2,
        "frameworkRequired": 9, "frameworkConfirmed": 5,
        "waiver": { "college": "管理學院", "courseName": "人工智慧語言與產業應用", "grantsCourseName": "人工智慧概論", "domain": "運算思維", "credits": 1, "established": true } } ],
    "required": 24, "confirmed": 12, "inProgress": 3, "pending": 0, "allDone": false },
  "catalog": [ { "key": "core:公民與社會探究:經濟學與現代社會", "group": "core", "domain": "公民與社會探究", "domainEn": "Civic and Social Inquiry",
                 "name": "經濟學與現代社會", "credits": 3, "selectable": false, "excludedReason": "本系不得選修", "recordId": null } ],
  "courses": [ { "id": 7, "group": "core", "domain": "公民與社會探究", "domainEn": "…", "catalogKey": "core:公民與社會探究:法學緒論", "name": "法學緒論",
                 "credits": 3, "status": "Passed", "needsDomain": false, "updatedAt": "2026-11-17T06:00:00+00:00" } ],
  "items": [ { "key": "pe_1", "status": "Passed", "value": null, "detail": null, "updatedAt": "…" },
             { "key": "shengeng_score", "status": null, "value": 64, "detail": { "publicAffairs": true, "art": true, "humanities": false, "service": true }, "updatedAt": "…" } ],
  "physicalEd": { "required": 4, "basis": "科目表備註：體育大一、大二必修 0 學分", "semesters": [ { "key": "pe_1", "name": "大一上" }, … ] },
  "shengeng": { "mode": "score", "itemKey": "shengeng_score", "source": { … },
                "publicAffairsMin": null, "serviceMin": null, "artCap": null, "humanitiesCap": null, "artTotalMin": null,   // mode=hours 時這五個有值（4、8、8、8、16）
                "minScore": 60, "maxScore": 100, "minTimesEach": 1,                                                        // mode=score 時有值
                "categories": [ { "key": "publicAffairs", "name": "公共事務" }, { "key": "art", "name": "藝術活動" }, { "key": "humanities", "name": "人文講座" }, { "key": "service", "name": "服務學習" } ] },
  "englishTest": { "source": { … }, "methods": [ { "key": "toeic", "type": "min_score", "name": "多益", "min": 600, "unit": "分", "article": "第二條第六款", "parts": [], "groups": [] },
                   { "key": "peili", "type": "peili", "name": "培力英檢", "min": null, "unit": null, "article": "第二條第八款",
                     "parts": [ { "key": "listening", "name": "聽力", "min": 100, "group": "listenReading" }, … ], "groups": [ { "key": "listenReading", "name": "聽讀", "min": 230 }, … ] } ] },
  "thresholds": [ { "key": "physical_ed", "name": "體育", "state": "not_done", "basis": "…", "detail": "已完成 1／4 學期，尚缺 3 學期", "shortfall": 3, "unit": "學期",
                    "items": [ { "name": "大一上", "current": 1, "target": 1, "unit": "學期", "state": "done", "note": null }, … ] }, { "key": "shengeng", … }, { "key": "english_test", … } ]
}
```

- `generalEd.groups[]`：`required` 已扣除該學院的抵免學分（管院多元為 8 或 10）；`frameworkRequired`／`frameworkConfirmed` 是含抵免的架構學分（多元，資管 114 為 9／9）；`state` 是 `done`／`not_done`；`domains[].counted` 是採計學分、`total` 是已通過與已抵免的學分（超出的部分不採計）；領域未指定的舊紀錄計入 `pending`，`notes` 含「請選擇領域」。`groups[].name`、`notes`、`domains[].note` 依語言，`domains[].name`、`courses[].name`、課名不翻譯（領域英文名用 `nameEn`）。
- `catalog[]`：該生規則集的完整課程清單；`selectable=false` 時 `excludedReason` 說明原因（「本系不得選修」「本學院不得選修」「已由必修「人工智慧語言與產業應用」抵免」）；`recordId` 是該生已登錄這門課的紀錄 `id`（沒有為 `null`）。
- `items[]`：該生已儲存的項目（只含適用的深耕那一種）；`detail` 是儲存的 JSON 物件。
- `thresholds[]`：同 `GET /api/progress` 的 `thresholds[]`。
- `shengeng`、`englishTest`、`physicalEd`：前端畫填寫表單用的規則；`methods[].type` 見 2.4。
- 資料來源與取得日期在 `ruleSet.source`、`shengeng.source`、`englishTest.source`，頁面要顯示。

`CommonItem = { key, status, value, detail, updatedAt }`；`CommonCourse` 同 `courses[]` 的一筆。錯誤格式同第 1 節。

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
      "counted":    [{ "enrollmentId": 1, "courseName": "資料結構", "courseNameEn": "Data Structures", "credits": 3, "term": "113-1" }],
      "notCounted": [{ "enrollmentId": 2, "courseName": "他系課甲", "courseNameEn": null, "credits": 3, "term": "113-1", "reason": "超過他系承認上限" }],
      "pendingItems": [{ "enrollmentId": 3, "courseName": "…", "courseNameEn": null, "credits": 2, "term": "113-2", "reason": "修課狀態尚未確認" }],
      "subItems": []                // 只有 general_ed 有內容，其他類別為 []
    }, {
      "key": "general_ed", "name": "通識", "state": "not_done", "required": 24, "confirmed": 9, "missing": 15, "pending": 0, "inProgress": 0,
      "notes": ["核心：公民與社會探究至少要修 1 門"], "sub": [], "counted": [], "notCounted": [], "pendingItems": [],
      "subItems": [                 // 全人（只有 114 以後入學）、英文、核心、多元；要求已扣除管院抵免（多元 8／10）
        { "key": "holistic", "name": "全人", "required": 1, "confirmed": 0, "inProgress": 0, "pending": 0, "state": "not_done", "notes": ["跟隨深耕學園：深耕學園完成後取得 1 學分"] },
        { "key": "english",  "name": "英文", "required": 6, "confirmed": 6, "inProgress": 0, "pending": 0, "state": "done", "notes": [] },
        { "key": "core",     "name": "核心", "required": 9, "confirmed": 3, "inProgress": 0, "pending": 0, "state": "not_done", "notes": ["尚缺 6 學分", "公民與社會探究至少要修 1 門"] },
        { "key": "diverse",  "name": "多元", "required": 8, "confirmed": 0, "inProgress": 0, "pending": 0, "state": "not_done", "notes": ["尚缺 8 學分", "還需要 3 個領域", "…"] } ]
    }],
    "uncategorized": { "notCounted": [], "pendingItems": [] }   // 不屬於任何類別的紀錄
  },
  "required": [{ "code": "R-01", "courseName": "…", "courseNameEn": "…", "credits": 3, "listedTerm": "一上", "category": "college_required",
                 "state": "done", "enrollmentId": 5, "term": "112-1", "viaSubstitute": null, "note": null },
                { "code": "R-10", "courseName": "管理學", "courseNameEn": "Principles of Management", "credits": 3, "listedTerm": "二上", "category": "dept_required",
                 "state": "done", "enrollmentId": 9, "term": "113-1",   // 靠已確認的替代規則完成：enrollmentId／term 是替代課的紀錄
                 "viaSubstitute": { "courseName": "企業概論", "basis": "抵修清單第 3 點" }, "note": null }],
  "thresholds": [{ "key": "english_test", "name": "英文畢業門檻", "state": "not_done",
                   "basis": "長庚大學英文畢業門檻實施辦法 第二條第六款", "detail": "多益差 20 分（標準 600）", "shortfall": 20, "unit": "分",
                   "items": [{ "name": "多益", "current": 580, "target": 600, "unit": "分", "state": "not_done", "note": "多益差 20 分（標準 600）" }] }],
  "ruleVersion": { "key": "ge-114", "name": "114 學年度（含）後入學通識架構", "document": "114 學年度第一學期通識課程表", "version": "114.05.08",
                   "url": "https://www.cgu.edu.tw/ge/…", "retrievedOn": "2026-11-17", "applies": "114 學年度（含）後入學" }   // state 不是 ok 時為 null
}
```

回應細節（計算器實作確定的部分）：

- `credits` 的 `categories` 依序為 `college_required`（版本有定義時才有）、`dept_required`、`dept_elective`、`general_ed`，前端不得假設固定四筆；`total` 的 `required`／`missing` 在版本沒有總學分要求時為 `null`。
- `general_ed` 的 `subItems[]`：`{ key, name, required, confirmed, inProgress, pending, state, notes[] }`，`key` 為 `holistic`（只有 114 以後入學）、`english`、`core`、`diverse`；`required` 已扣除該學院的抵免學分，各子項 `confirmed` 加總＝類別的 `confirmed`（每個子項最多採計到 `required`）；通識的 `counted`／`notCounted`／`pendingItems` 為空（通識紀錄不是修課紀錄）。其他類別的 `subItems` 為 `[]`。
- 類別的 `state` 優先順序：`rule_missing`（只有必修資料的版本的選修與通識、或版本沒有該類別的學分要求；`required`、`missing` 為 `null`，不輸出「0／○○」）→ `pending`（版本 `RulesConfirmed=false`，notes 含「規則尚未核對」；或類別規則未確認，notes 帶 `pendingReason`）→ `done`／`not_done`。`pending` 時已確認學分照算，`required`、`missing` 仍輸出。
- `done` 的條件：已確認 ≥ 要求，且（系選修）本系選修 ≥ `inDeptMinCredits`。未達標但有待確認學分時仍是 `not_done`，notes 會註明「另有 X 學分待確認」。
- `sub`：`in_dept` 為本系選修至少；`other_dept` 的 `required` 是承認上限（不是必修要求），`state` 只表示是否已用滿，沒用滿不代表缺學分。類別是 `pending`／`rule_missing` 時 sub 沿用同一個狀態。選修限制條件各成一項，`key` 前綴表示種類：`domain:<領域>`（單一領域至少 X 學分，例如 `domain:系管理四選二`，`name` 為「<領域>至少」，英文為領域英文對照加 `(minimum)`，`required` 是最低學分，`confirmed` 是該領域已確認學分）；`pick:<名稱>`（領域任選，例如 `pick:四大領域任選二`，`required` 是要達標的領域數 `Pick`，`confirmed` 是目前達標的領域數，`note` 列出各領域已確認學分與缺口）；`count:<名稱>`（門數條件，例如 `count:＋選修實驗課`，`required` 是最低門數，`confirmed` 是計入的門數，受上限標記已依上限折算，`note` 在未達時寫「尚需 n 門」）。這三種的 `required`／`confirmed` 單位依 key 不同（學分、領域數、門數），前端不帶單位顯示，單位寫在 `name`／`note`；`state` 依既有規則（達成 `done`、未達 `not_done`）。
- 學分項目 `{enrollmentId, courseName, courseNameEn, credits, term, reason, note}`（`counted`、`notCounted`、`pendingItems`、`uncategorized` 都是這個形狀；`required[]` 也有 `courseNameEn`）的 `reason`（不採計／待確認的原因）與 `note` 沒有內容時為 `null`。一門他系課跨過承認上限時，只承認到上限：`counted` 一筆（`credits`＝承認的學分、`note`＝「本課 4 學分，僅承認 3 學分」），超過的部分另列 `notCounted` 一筆。
- 修課依學期由早到晚處理（`113-1` < `113-2` < `113-S` < `114-1`）。同課多筆 `Passed`：最早一筆採計，其餘待確認（「重修採計規則待註冊組確認」）。`InProgress` 只進 `inProgress`，不列入任何清單；`Failed` 列入所屬類別的 `notCounted`（「未通過」）。
- 體育、全民國防（宣告類別）一律列入 `uncategorized.notCounted`（「體育／全民國防不計入畢業學分」）；宣告「其他」或沒有宣告且不在科目表內的，列入 `uncategorized.pendingItems`。
- `required[].viaSubstitute`：靠已確認的替代規則完成時為 `{ "courseName": "企業概論", "basis": "抵修清單第 3 點" }`（`enrollmentId`、`term` 是替代課的修課紀錄），否則 `null`。有未確認的替代規則且替代課已通過時 `state=pending`，`note` 說明。版本 `RulesConfirmed=false` 時必修檢核全部為 `pending`（`note` 含「規則尚未核對」）。
- `thresholds[]` 固定三項（依序 `physical_ed`、`shengeng`、`english_test`）：`key`、`name`、`state`、`basis`（規定依據）、`detail`（判定說明）、`shortfall`（未達標時尚缺的數量，體育為學期、深耕為小時或分數，英檢為差的分數；其餘 `null`）、`unit`、`items[]`（`{ name, current, target, unit, state, note }`，`current`／`target` 可為 `null`）。沒有填任何內容是 `not_done`；只有英檢「須語文中心審核」的方式是 `pending`。`ruleVersion` 是這次判定套用的全校共同規則集（通識課程表版本與來源）。
- `applicability.state` 不是 `ok`（含 `need_study_mode`）時 `credits=null`、`required=[]`、`thresholds=[]`、`ruleVersion=null`。
- `courseNameEn`：選課網頁的英文課名（見 2.3），對不到或學生自填的課為 `null`；`courseName` 永遠是中文課名，兩種語言的請求都回傳這兩個欄位，由前端決定顯示哪個。
- 類別名稱、備註、原因、門檻名稱與依據、`listedTerm`（英文為 `Year 1, fall` 這類）等文字依 `Accept-Language`；英文請求的所有數字、`state`、筆數與中文請求完全相同。
- 讀取任何一部分失敗 → `500 { "message": "資料讀取失敗，請稍後再試" }`（英文：`Could not load your data. Please try again later.`），不回傳部分結果。

### 課業諮詢與開課資料（公開）

- `POST /api/chat`（公開，不需登入，不讀任何學生資料）

  **請求** `{ question, department?, admissionYear?, history? }`：

  | 欄位 | 說明 |
  |---|---|
  | `question` | 必填，1～300 字（去頭尾空白後） |
  | `department` | 選填，系所名稱（全名、簡稱或英文名稱，例如 `資訊管理學系`、`資管系`）；對照不到已建置的系所就當成沒提供。`護理學系` 指學士班，學士後用 `學士後護理` |
  | `admissionYear` | 選填，入學學年度（例如 `114`）；不在科目表有的年度就當成沒提供 |
  | `history` | 選填，`[{ role: "user"\|"assistant", text }]`，本次對話最近的問答文字。後端只留最近 6 則、每則截 300 字，角色不合法或空白的略過；學生自己打的個人資料問題（導向進度頁的那類）不會送給 LLM。不送修課紀錄或門檻狀態 |

  **回應（成功）**：`200`、`Content-Type: text/event-stream; charset=utf-8`（Server-Sent Events，事件之間以空白行隔開，`data` 是單行 JSON、中文不跳脫）。串流開始後依序送出：

  1. 零到三個 `stage` 事件 `{ "stage": "understanding" | "searching" | "answering" }`：**只送實際執行的步驟**，順序固定為 understanding → searching → answering 的子序列。`understanding` 只在 LLM 已設定且問題不是個人資料問題時送；`searching` 在進入檢索前送（個人資料問題沒有）；`answering` 只在要呼叫回答模型時送（查不到、程式反問、引導時沒有）。
  2. 一個 `result` 事件（結果形狀見下），串流結束。

  **錯誤**（兩種形式，前端兩種都要處理）：
  - 串流**開始前**的錯誤直接回 HTTP 狀態碼與統一錯誤格式（`Content-Type: application/json`），**不送任何 SSE 事件**：問題空白或超過 300 字 → `400 { message, errors: { question } }`；超過次數 → `429 { message: "發問太頻繁，請稍後再試", code: "rate_limited" }`（英文：`Too many questions. Please try again later.`）；請求格式錯誤 → `400`；串流開始前的其他非預期錯誤 → `500 { message }`。所以前端先看 `response.ok`：不是 2xx 就照原本的 JSON 錯誤處理。
  - 串流**開始後**才發生的非預期錯誤，以 `error` 事件結束：`event: error` / `data: { "status": 500, "message": "系統發生錯誤，請稍後再試" }`（之後不會有 `result`）。400、429 一定在串流開始前，不會用 `error` 事件。
  - 使用者中斷連線時後端直接停止，不再送事件。

  **`result` 事件的資料**（`ChatResult`）：

  ```jsonc
  { "kind": "answer" | "not_found" | "redirect" | "clarify" | "guide",
    "answer": "…",                       // 要顯示的文字；clarify 時等於 clarify.question
    "mode": "llm" | "extract",           // AI 整理／原文摘錄
    "fallbackReason": null | "not_configured" | "llm_error" | "timeout" | "citation_mismatch",
    "citations": [{ "articleId": "…", "cite": "段落標示", "excerpt": "…", "sourceType": "regulation" | "curriculum" | "common", "sourceUrl": null | "科目表原始 PDF 網址" }],
    "clarify": null | { "question": "…", "need": "department" | "admissionYear" | "meaning", "options": ["…"] },
    "redirectTo": null | "/progress",
    "disclaimer": "僅供參考，正式規定以教務處公告為準",
    "sources": [{ "name": "…", "date": "yyyy-MM-dd" | null, "type": "regulation" | "curriculum" | "common" }] }
  ```

  - `kind`：`answer` 有答案；`not_found` 查不到；`redirect` 需要個人資料、導向進度頁；`clarify` 反問（`clarify` 有值，`citations=[]`）；`guide` 亂碼、打招呼或與課業無關（`citations=[]`，不含規定內容）。
  - `mode`：`llm` 是 LLM 整理且出處通過驗證，`extract` 是原文摘錄。`not_found`、`redirect` 的 `mode` 固定 `extract`；`guide`、`clarify` 的文字若來自理解模型為 `llm`，程式的固定文字為 `extract`。`fallbackReason` 只在 `kind=answer` 且 `mode=extract` 時有值，其餘為 `null`。
  - `clarify`：`need=department`／`admissionYear` 是程式判斷的反問（`options` 為系所清單／該系所可選的年度如 `114 學年度入學`），`need=meaning` 是理解模型的反問（最多 3 個選項）。**點選選項後把選項文字當成下一則 `question` 送出**（系所名稱與「114 學年度入學」後端都認得），同時帶上 `history`。例外：沒有系所、卻同時問了法規問題時，`kind=answer` 照常回答法規部分，`answer` 最後接著反問文字，且 `clarify` 有值（`need=department`）。
  - `citations`：摘錄模式依相關度排序；`mode=llm` 時只含回答實際引用的段落，順序與 `answer` 內 `[1]`、`[2]`……相同（依首次出現順序）。`excerpt` 是段落原文（超過 400 字截斷加「…」）；`articleId` 法規為「法規代碼-條號」（例如 `0600090-13`），其他為程式產生的識別碼。沒有年度時科目表會列各版本的同一段。`sourceUrl` 只有科目表有（來自 `curriculum-sources.json`）。
  - `sources`：四份法規各一筆（修正日期）＋本次用到的科目表（名稱含入學年度，`date` 為科目表修訂日，沒有時為 `null`）與全校共同規則來源。取代舊的 `regulations[]`。
  - 摘錄模式的 `answer`＝引導語＋最多 2 段重點原文；其餘段落只在 `citations`。

  **範例**（②③⑤是對本機後端實際執行 `curl` 的輸出，①④的 LLM 文字是測試用的假回覆，事件順序與欄位為實測；階段事件取決於 LLM 是否設定）。

  ① 法規問題（LLM 已設定）：三個階段加 `result`

  ```
  event: stage
  data: {"stage":"understanding"}

  event: stage
  data: {"stage":"searching"}

  event: stage
  data: {"stage":"answering"}

  event: result
  data: {"kind":"answer","answer":"每學期最少 12 學分、最多 25 學分[1]。","mode":"llm","fallbackReason":null,"citations":[{"articleId":"0600090-13","cite":"長庚大學學則 第13條","excerpt":"各學系修讀學士學位學生每學期應修學分數，…","sourceType":"regulation","sourceUrl":null}],"clarify":null,"redirectTo":null,"disclaimer":"僅供參考，正式規定以教務處公告為準","sources":[{"name":"長庚大學學生抵免學分辦法","date":"2026-05-21","type":"regulation"},{"name":"長庚大學學生選課實施辦法","date":"2026-05-21","type":"regulation"},{"name":"長庚大學學則","date":"2025-03-13","type":"regulation"},{"name":"長庚大學英文畢業門檻實施辦法","date":"2025-02-27","type":"regulation"}]}
  ```

  ② 系所問題（請求帶 `department`、`admissionYear`；未設定 LLM 的摘錄模式，只有 `searching` 階段）：

  ```
  event: stage
  data: {"stage":"searching"}

  event: result
  data: {"kind":"answer","answer":"我找到以下相關規定，但沒辦法自動整理成答案，請參考原文：\n\n【資訊管理學系 114 學年度入學科目表：系選修】\n系選修：至少 43 學分。\n其中本系選修至少 31 學分。\n他系選修至多承認 12 學分。\n備註：…","mode":"extract","fallbackReason":"not_configured","citations":[{"articleId":"curriculum:資訊管理學系:學士班::114:系選修","cite":"資訊管理學系 114 學年度入學科目表：系選修","excerpt":"系選修：至少 43 學分。…","sourceType":"curriculum","sourceUrl":null}, …],"clarify":null,"redirectTo":null,"disclaimer":"僅供參考，正式規定以教務處公告為準","sources":[…四份法規…,{"name":"資訊管理學系 114 學年度入學科目表","date":null,"type":"curriculum"}]}
  ```

  ③ 需要反問（問「資管系必修有哪些？」，各年度必修不同；程式反問不進入 `answering`）：

  ```
  event: stage
  data: {"stage":"searching"}

  event: result
  data: {"kind":"clarify","answer":"資訊管理學系各入學年度的必修課可能不同，請問你是哪一個學年度入學的？","mode":"extract","fallbackReason":null,"citations":[],"clarify":{"question":"資訊管理學系各入學年度的必修課可能不同，請問你是哪一個學年度入學的？","need":"admissionYear","options":["112 學年度入學","113 學年度入學","114 學年度入學","115 學年度入學"]},"redirectTo":null,"disclaimer":"僅供參考，正式規定以教務處公告為準","sources":[…四份法規…]}
  ```

  ④ 亂碼（LLM 已設定，理解模型判斷為 `guide`；只有 `understanding` 階段）：

  ```
  event: stage
  data: {"stage":"understanding"}

  event: result
  data: {"kind":"guide","answer":"我看不太懂這句話，可以問我學分、選課或畢業門檻的規定。","mode":"llm","fallbackReason":null,"citations":[],"clarify":null,"redirectTo":null,"disclaimer":"僅供參考，正式規定以教務處公告為準","sources":[…四份法規…]}
  ```

  （未設定 LLM 時亂碼問題沒有理解步驟，回 `kind=not_found`：`資料中查不到「irjshopsf」的相關規定（已查詢法規、各系科目表與全校共同規則）。請洽教務處註冊組或系辦。`）

  ⑤ 限流（第 21 則／分鐘；串流開始前回 HTTP 狀態碼，沒有任何 SSE 事件）：

  ```
  HTTP/1.1 429 Too Many Requests
  Content-Type: application/json; charset=utf-8

  {"message":"發問太頻繁，請稍後再試","code":"rate_limited"}
  ```

  驗證紀錄（2026-12-02）：後端以 `dotnet SAFinal.Server.dll`（Production、未設定 LLM 金鑰、port 5099、連本機資料庫）啟動，用 `curl -N` 實測法規、系所、反問（含 `need=admissionYear`）、亂碼、限流（400、429 中英文）五種情境，事件順序與結果形狀與上列範例一致；有 LLM 的階段順序與 `guide` 事件由 `SAFinal.Tests/ChatApiHttpTests.cs`（TestServer＋假 LLM）驗證。
- LLM 設定（區段名稱 `LLM`；`ApiKey` 只放使用者祕密——Visual Studio 對 SAFinal.Server 按右鍵「管理使用者祕密」、`dotnet user-secrets set "LLM:ApiKey" "…"` 或環境變數 `LLM__ApiKey`，不寫進 appsettings.json）：

    | 欄位 | 預設 | 說明 |
    |---|---|---|
    | `Provider` | `openai` | `openai`（OpenAI 相容）或 `anthropic` |
    | `ApiKey` | （無） | 未設定 → 摘錄模式（不做理解步驟，`fallbackReason=not_configured`） |
    | `BaseUrl` | `https://api.openai.com/v1` | 含版本路徑；程式只補 `chat/completions`。`anthropic` 不使用 |
    | `Model` | （無） | **回答步驟**的模型。`openai` 必填（學校服務的模型 ID 依學校文件）；`anthropic` 未填用 `claude-haiku-5-5` |
    | `RouterModel` | （沿用 `Model`） | **理解步驟**的模型，選填，可用比較快的模型（例如 `gpt-oss-120b`）。`anthropic` 忽略，兩步用同一個模型 |
    | `RouterTimeoutSeconds` | 10 | 理解步驟逾時；逾時改走關鍵字流程 |
    | `AnswerTimeoutSeconds` | 30 | 回答步驟逾時；逾時改用摘錄（`fallbackReason=timeout`） |
    | `MaxTokens` | 800 | 回答步驟單次回答的長度上限，不是總用量；理解步驟固定 400 |
    | `MaxTokensParameter` | `max_completion_tokens` | 服務只認舊名稱時改 `max_tokens` |
    | `Temperature` | （不送） | 服務接受時設 0 以符合 QR-04；`anthropic` 一律不送（Claude Haiku 5.5 不接受非預設值） |

    逾時由每次呼叫自己的 `CancellationToken` 控制；`HttpClient.Timeout` 只是上限（至少 30 秒，且不短於兩個逾時設定）。後端啟動時記錄一行目前的模式，例如 `LLM 模式（provider=openai，理解 gpt-oss-120b／回答 gpt-6-sol，host=…，逾時 10／30 秒）`，不含金鑰。

    `secrets.json` 範例（欄位必須放在 `LLM` 物件裡面）：

    ```json
    { "LLM": { "ApiKey": "…", "BaseUrl": "https://學校服務/v1", "Model": "學校文件上的模型 ID", "RouterModel": "選填的快速模型 ID" } }
    ```
- `GET /api/courses` → 開課資料 JSON 原樣（與語言無關，兩種語言回同一份）。`departments[]` 為 `{ id, name, college, nameEn? }`、`courses[]` 每個班級有 `name`（中文）、`nameEn`（該班級在選課網頁上的英文課名）與 `deptEn?`（系所英文名稱）；`nameEn`（系所）、`deptEn` 在選課網站沒有英文名稱時省略（不自行翻譯）。範例：

  ```jsonc
  { "term": { "year": 115, "semester": "1", … },
    "departments": [{ "id": "C510", "name": "資管系", "college": "管理學院", "nameEn": "Department of Information Management" }],
    "courses": [{ "id": "…", "name": "基礎華語(1)", "nameEn": "Basic Chinese (Ⅰ)", "dept": "語文中心", "deptEn": "Language Center", … }] }
  ```

## 5. 前端

| 路徑 | 頁面 | 登入 |
|---|---|---|
| `/` | 首頁（向量動態） | 否 |
| `/planner` | 預選排課（既有 `timetable/`） | 否 |
| `/login`、`/register`、`/verify` | 登入、註冊、信箱驗證 | 否 |
| `/progress` | 個人進度頁：學分、必修、門檻三區 | 是 |
| `/enrollments` | 我的修課紀錄 | 是 |
| `/common` | 全校共同（通識、體育、深耕學園、英文畢業門檻） | 是 |
| `/thresholds` | 轉址到 `/common`（舊路徑） | 是 |
| `/profile` | 基本資料 | 是 |
| `/settings` | 帳號設定（刪除帳號、清除這台瀏覽器的資料） | 是 |

全站右下角「課業諮詢」聊天框（對話紀錄只存 localStorage）。未登入開啟需登入的頁面 → 導向 `/login?next=…`。

設計權杖在 `src/index.css`（強調色 `#E39800`）。狀態色固定：已完成＝綠、未完成＝磚紅、待確認＝灰藍、規則未取得＝中性灰；強調色不用來表示狀態。

## 6. 開發環境

- 資料庫：`appsettings.json` 的 `SAFinalDatabase`（本機 SQL Server）。啟動時自動 migrate＋seed。
- 後端：`dotnet run --project SAFinal.Server --launch-profile http`（http://localhost:5081）。
- 前端：`npm run dev`（https://localhost:4567，`/api` 代理到後端）。
- 測試：`dotnet test SAFinal.Tests`。
