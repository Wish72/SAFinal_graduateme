# Design

## Context

- 版本與適用對照（`CurriculumVersion`／`CurriculumAssignment`）已為全校 22 系建好；規則（`CreditRequirement`、`RequiredCourseRequirement`、`CourseCreditRule`、`CourseSubstitutionRule`）只有資管系，由 `DbSeeder.SeedImRulesAsync` 從 `curriculum-im.json` 匯入，條件是「資管系還沒有任何學分要求」，匯入後把四個版本設為 `RulesConfirmed=true`。
- 學分計算（`CreditProgressCalculator`）、必修檢核（`RequiredCourseChecker`）、課程清單（`CurriculumCourseService`）都已依版本資料運作：他系上限與本系下限讀 `CreditRequirement.OtherDeptCap`／`InDeptMinCredits`；替代規則依 `RuleConfirmed` 分成已完成或待確認並顯示 `SourceBasis`；版本 `RulesConfirmed=false` 時整份列為待確認。所以本次主要是「資料＋匯入」；計算邏輯只改兩處：領域學分子條件（決策 9）與類別規則未確認時的學分（決策 10）。
- 管理學院四系 15 份科目表：工商、醫管、數金 12 份有原生文字層；工設 112、113 是掃描檔，只有 OCR 文字（已看到 113 把「128 學分」讀成「28 學分」）；工設 115 未公告，對照已指向 114。解析文字失去欄位對齊，看不出每門課在哪個學期，必須對照 PDF 畫面整理。
- 進行中的 change `restructure-university-common-requirements` 改了 `credit-progress` 的「課程分類」與「類別狀態判定」，本 change 不碰這兩條，避免封存時衝突。

## Goals / Non-Goals

**Goals:**
- 規則檔格式一份通用、一系一檔，之後擴大到其他學院只需要新增檔案。
- 核對流程可以在不重建資料庫的情況下反覆修正、重啟生效。
- 用自動檢查攔下抄錯的學分，而不是靠學生發現。

**Non-Goals:**
- 除了領域子條件一張表（決策 9，一次 migration），不新增資料表或欄位。
- 子條件只支援「某選修領域至少 X 學分」；「擇 N 門」這類門數條件不建。醫管四選二的四門課都是 3 學分，「至少 6 學分」等同修兩門。
- 不提供網頁上的規則編輯或核對介面；核對在規則檔與核對紀錄上進行。

## Decisions

### 1. 一系一檔，沿用 `curriculum-im.json` 形狀並加欄位

檔名 `curriculum-<代號>.json`：`im`（資管）、`ba`（工商）、`id`（工設）、`hcm`（醫管）、`dfin`（數金）。檔內 `department` 是系所全名，種子程式以它對應版本，檔名只是標籤。

新增欄位（未填時的預設值讓舊檔案行為不變）：

```jsonc
{
  "department": "工商管理學系",
  "versions": [{
    "documentYear": 115,
    "rulesConfirmed": false,          // 新：版本是否已核對，預設 false
    "reviewedBy": null,               // 新：核對者（整理者以外的組員）
    "reviewedOn": null,               // 新：核對日期 yyyy-MM-dd
    "consistencyException": null,     // 新：原始文件本身數字對不起來時的說明（見決策 4）
    "creditRequirements": [ /* 同資管；限制型子條件用 ruleConfirmed=false＋pendingReason */ ],
    "requiredCourses": [ /* 同資管 */ ],
    "electives": [
      { "name": "平台策略", "credits": 3, "domain": "管院共構選修", "listedTerm": "三上" }
      // 新：可選 ruleConfirmed／pendingReason，預設已確認
    ],
    "collegeElectives": [ /* 同資管：一律待確認，原因固定 */ ],
    "substitutions": [                // 新：科目表本身寫明的替代
      { "requiredCode": "R-21", "name": "醫療設計", "credits": 5,
        "basis": "科目表備註 4：三年級主軸必修上、下學期各開 2 門，擇 1 門", "ruleConfirmed": true }
    ]
  }]
}
```

`curriculum-im.json` 各版本補 `rulesConfirmed: true` 與核對者、日期，其餘內容不動。

- 替代方案：一個大檔放所有系所 → 檔案過大、多人同時整理容易衝突，捨棄。
- 替代方案：在資料庫加「核對者／日期」欄位 → 需要 migration，而這兩項只有建置與稽核時用得到，放在規則檔與核對紀錄即可。

### 2. 匯入：每個規則檔一個步驟，未核對的版本每次重匯

`SeedImRulesAsync` 改為通用的 `SeedDepartmentRulesAsync(path)`，`SeedAsync` 依檔名排序對每個 `curriculum-*.json` 各跑一個 `Step("規則：<系所>")`，每個步驟各自一個交易，一系失敗不影響其他系。步驟每次啟動都執行（不再用「有沒有學分要求」判斷是否略過），對檔內每個版本：

1. 找資料庫中同系所、學士班、全系表（`Track` 為空）、`Current`、同年度的版本；找不到就警告並略過該版本。
2. 資料庫版本已是 `RulesConfirmed=true` → 不動（保護資管與核對完成的版本）。
3. 否則刪除該版本現有的學分要求、必修要求與其子資料（明確刪除，不依賴 cascade 設定），再依規則檔重建。
4. `RulesConfirmed` 設為「`rulesConfirmed` 為 true 且有核對者與日期」；標了 true 但缺另兩項時記錄警告並維持 false。

課程（`Course`）以「課名＋學分」共用、不刪除，所以學生的修課紀錄（指向 `CourseId`）不受重匯影響；管院共構課程在五個系之間也是同一筆 `Course`。

- 替代方案：照舊「有規則就略過」→ 核對時修正的內容要重建資料庫才看得到，核對流程不可行，捨棄。
- 替代方案：比對內容雜湊，有變才重匯 → 要多存雜湊（需要欄位）；未核對版本最多十幾份、每份數百列，每次重匯的成本可以接受，先不做。

### 3. 擇一必修用替代規則表示

工設「大三主軸必修上、下學期各二選一」：`requiredCourses` 列其中一門，另一門寫在 `substitutions`，`ruleConfirmed=true`、`basis` 寫明科目表備註。已確認的替代課另外建一筆同類別（系必修）的採計規則，讓它的學分算進系必修、課程清單也列得出來。

需要同時修多門才能替代的（工商 112 企業實習 ← 創新創業實務講座＋策略管理）：每門各建一筆 `ruleConfirmed=false` 的替代規則，`basis` 寫明「須同時修畢兩門」；**不**另建必修類別的採計規則，兩門照原本的系選修規則採計，避免所有學生的策略管理都被算成系必修。結果是學生修了替代課時，企業實習顯示待確認並說明條件——現有 `RequiredCourseChecker` 已是這個行為。

- 替代方案：新增「擇一群組」實體 → 要改類別圖、資料表、計算與畫面，範圍過大；現有替代規則的畫面（替代課名＋依據）已足夠清楚。

### 4. 自洽檢查是純函式，測試與匯入共用

`CurriculumRuleValidator.Validate(version)` 回傳錯誤清單，檢查：
- 非 `total` 各類要求合計 ＝ `total`；
- `dept_elective` 同時有本系下限與他系上限時，要求 ＝ 下限＋上限（資管 39＝27＋12、工商 59＝32＋27、醫管 37＝26＋11 等，15 份都成立）；
- 每個必修類別的 `requiredCourses` 學分合計 ＝ 該類要求（替代課不在 `requiredCourses`，自然只算一門）；
- 必修編號不重複、`substitutions.requiredCode` 都存在、所有類別代號都是已知值。

匯入時任一版本有錯 → 丟出例外，該系步驟整批還原並記錄錯誤。單元測試對 `Data/Seed/` 下每個規則檔跑同一個函式，資料錯誤在 `dotnet test` 就會失敗。原始文件本身數字就對不起來時，填 `consistencyException` 說明，檢查改為警告，並把受影響類別設為 `ruleConfirmed=false`、`pendingReason` 寫明原因。

### 5. 子條件分兩種

- **限制型**（不滿足就不能畢業）：能寫成「某選修領域至少 X 學分」的，建為領域學分子條件由系統檢核（決策 9），例如醫管「含系管理四選二課程至少 6 學分」。寫不成這種形式、系統無法逐門檢核的，該類別 `ruleConfirmed=false`，`pendingReason` 寫明條件與「系統未檢核」，類別永遠是待確認、已確認學分照算（決策 10）。
- **放寬型**（多一種認列方式）：例如碩士班課程得認列系選修、外系同名課程可認列、通識至多承認 4 學分為他系選修。只寫進 `notes`，狀態不變；學生可用自填或選清單上的同名課登錄。這與資管「資管所開設之選修課程得列入本系選修學分」目前只寫備註的作法一致。

擋修、先後修、領域修畢證書、暑期學程不影響畢業學分判定，不建置。

### 6. 整理方式

每份 PDF 以 PyMuPDF 轉成 200 dpi 圖片（放在 scratchpad，不進版本庫），對照圖片與解析文字整理：課名與學分以圖片為準，學期依欄位位置填 `listedTerm`（工設有「暑」欄，用「一暑」等寫法）；OCR 的工設 112、113 完全以圖片為準。每份整理完，在 `資料來源/長庚大學各系必選修科目表/管理學院/規則核對紀錄.md` 記錄整理者、待核對項目與疑點，留核對者、日期欄位給組員填。

### 7. 英文對照

新規則檔中顯示給學生的文字（類別名稱、領域、`notes`、`pendingReason`、`listedTerm`、替代依據）都要在 `DataLabelsEn` 有英文；`LocalizationTests` 改為檢查所有 `curriculum-*.json`。課名仍只用選課網頁的英文名，對不到留空。

### 8. 文件與 UML

- `ARCHITECTURE.md` 2、2.1、2.2 節：資料檔表格列出五個規則檔；2.1「只有資管已核對」改為依規則檔的核對欄位；2.2 改名為規則檔形狀並加上新欄位、重匯規則、自洽檢查與替代規則的建置條件（取代「不建置任何 CourseSubstitutionRule」）。
- 類別圖 03：`CreditRequirement` 的 C2 註記由「min(他系選修, 12)」改為「min(他系選修, 版本的他系承認上限)」；`CourseSubstitutionRule` 的來源依據補註「科目表備註或抵修清單」。另新增類別「領域子條件 CreditSubRequirement」（屬性：領域、最低學分；操作：evaluate(已確認課程[]) 子條件結果），以組合關係 `CreditRequirement "1" *-- "0..*" CreditSubRequirement : 子條件` 連接，並加限制 C8 {類別判定已完成 ⇒ 每個子條件的領域已確認學分 ≥ 最低學分}；圖頂說明改為 17 個類別、C1～C8。
- 活動圖 02-3：彙總步驟加上「檢查本系選修下限與領域子條件」。活動圖 02-4 已有「有適用替代規則？」分支，不需改圖。
- `圖稿說明.md` 第 31 行的範圍改為資管＋管院四系，並記錄上述圖面修改。
- 改完用 `UML圖/製圖工具/render.mjs` 重新輸出 PNG 與 SVG。

### 9. 領域學分子條件

- 新實體 `CreditSubRequirement`：`Id`、`CreditRequirementId`（刪除學分要求時一併刪除）、`Domain`（對應 `CourseCreditRule.Domain`）、`MinCredits`、`SortOrder`。新增一次 migration `AddCreditSubRequirement`，排在 `restructure-university-common-requirements` 的 migration 之後。
- 規則檔：`creditRequirements[]` 可選 `subRequirements: [{ "domain": "系管理四選二", "minCredits": 6 }]`，目前只允許放在 `dept_elective`。醫管四個版本的系選修改為 `ruleConfirmed: true`、加上這個子條件，原文仍留在 `notes`。
- 自洽檢查（決策 4）加兩條錯誤：子條件的領域必須是同版本 `electives` 中出現過的 `domain`；該領域課程學分合計必須 ≥ `minCredits`（否則永遠達不到）。另外 `minCredits` 不可大於該類的 `inDeptMinCredits`。
- 匯入：子條件隨版本建立；未核對版本重匯時，和學分要求一起明確刪除後重建。
- 計算：課程分類（`CurriculumResolver`）多帶出採計規則的 `Domain`。系選修只把**本系、已通過、課程採計規則已確認**的該領域課程學分算進子條件；他系課程、名稱相似的課、修習中與待確認的學分都不算（BR-03）。類別判定已完成的條件，從「已確認 ≥ 要求且本系選修達下限」擴充為「且每個子條件達成」。子條件未達時類別為未完成，備註寫「<領域>尚缺 X 學分」。
- API：子條件放進學分進度既有的 `sub[]`，`key` 為 `domain:<領域>`，`name` 為「<領域>至少」（英文取領域的英文對照加 "(minimum)"），`required`＝最低學分，`confirmed`＝該領域已確認學分，`state` 依既有規則（類別待確認或規則未取得時沿用類別狀態）。前端逐項顯示 `sub[]`，不需修改。

- 替代方案：把「四選二」寫成「擇 2 門」的門數條件 → 要多一種條件型別，而以學分表示在這批資料中等價，捨棄。
- 替代方案：存在 `CreditRequirement` 的 JSON 欄位 → 測試用的 InMemory 資料庫與 SQL Server 行為不一致，且類別圖看不出結構，捨棄。

### 10. 類別規則未確認時學分照算

目前 `CurriculumResolver.GetClassificationsAsync` 把課程分類的確認狀態設為「課程採計規則已確認 **且** 類別規則已確認」，類別規則一未確認，該類每門課都被列為待確認，與主規格「類別規則未確認 → 待確認（已確認學分照算）」不一致。改為：課程分類的確認狀態與原因只取課程本身的採計規則；類別規則未確認只影響類別狀態（既有的「待確認＋原因」分支）。資管目前沒有未確認的類別規則，結果不變；受影響的是 `consistencyException` 標出的類別，以及日後無法寫成子條件的限制型類別。

## Risks / Trade-offs

- [整理錯誤，尤其 OCR 與學期欄位] → 自洽檢查攔學分；未核對前全部顯示待確認；第二位組員逐份對照 PDF 核對後才標已核對。
- [未核對期間修正課名，舊 `Course` 變成沒有規則指向的孤兒，學生原先選的那門課不再屬於版本] → 未核對期間整份版本本來就是待確認；核對紀錄要求列出改過的課名，核對完成前提醒使用者檢查測試帳號的紀錄。
- [未核對版本每次啟動重匯，規則列的 Id 會變] → 規則 Id 不出現在任何 API 回應中（課程清單與進度都以 `CourseId` 和類別代號表示）；實作時再確認一次。
- [子條件只支援「領域至少 X 學分」] → 這批 15 份只有醫管需要，且以學分表示等價；寫不成這種形式的條件仍列待確認並寫明原因。
- [新 migration 依賴另一個 change 尚未提交的 migration] → 產生 migration 前確認 `20261117064403_RestructureCommonRequirements` 仍在；若那個 change 被撤回，本 change 的 migration 要重新產生。執行中的伺服器鎖住 `bin/Debug`，產生 migration 時改用 Release 建置。
- [修正類別未確認時的學分後，原本列待確認的學分改列已確認] → 這是規格原本要求的行為；類別本身仍是待確認，不會被誤判為已完成。
- [工商 112 企業實習的替代只顯示待確認] → 同上，原因中寫明需同時修畢兩門。

## Migration Plan

1. 部署後第一次啟動：`Migrate()` 建立子條件資料表；資管版本已核對 → 不動；四系新規則檔匯入，版本維持未核對。不需要清資料庫。
2. 組員逐份核對，修正規則檔，填核對者與日期，重啟生效。
3. 回復：刪除新規則檔並重啟，四系版本的規則不會被自動刪除（步驟只處理檔案中出現的系所）；要完全回復需刪除該系版本的規則列，或重建開發資料庫。

## Open Questions

- （已解決）資管四份的核對者與日期：使用者提供為 SenYo、2026-11-16，已填入 `curriculum-im.json`。
