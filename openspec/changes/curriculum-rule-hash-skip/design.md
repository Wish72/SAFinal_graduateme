# Design

## Context

`DbSeeder.SeedDepartmentRulesAsync` 會逐一處理每個系所的規則檔。對每個版本：已核對就略過；未核對就刪除該版本的 CreditRequirement、SubRequirement、CourseCreditRule、RequiredCourseRequirement、CourseSubstitutionRule，然後依 JSON 重建。

除了該版本的 JSON 之外，重建結果還受兩個外部輸入影響：

1. **學院共構課程清單**（`_collegeCourses`）：由 `LoadCollegeCoursesAsync` 從同學院**所有系**的規則檔彙整而來。`OfferingUnitFor` 用它決定一門課歸屬學院還是系所。所以別系規則檔的變動，也可能改變本系的重建結果。
2. **匯入程式邏輯本身**：例如類別對應、待確認判定（`InconsistentCategories`），以及課程對應方式。

輔系規則已經有同樣的機制（`DbSeeder.MinorRules.cs`：`MinorRule.ContentHash`、`MinorRuleJson.Hash()`）。

## Goals / Non-Goals

**Goals:**
- 內容沒變的未核對版本，啟動時不寫入資料庫。
- 指紋涵蓋所有會改變重建結果的輸入，不會因為「檔案沒變」而漏掉應該重建的情況。

**Non-Goals:**
- 不改變已核對版本的處理方式。
- 不略過其他匯入步驟，例如 Migrate、版本對照、拆分共用課程。這些步驟本身已經是冪等的，或者成本很低。
- 不處理「資料庫被人手動改過」的偵測。

## Decisions

### D1：指紋存在 CurriculumVersion 上

新增 `CurriculumVersion.RulesContentHash`（`nvarchar(64)`，可為 null）。存放的是「上次依規則檔重建這個版本時的指紋」。null 代表從未記錄，下次一定重建。

- 不另外建資料表：一個版本只對應一份規則，用欄位最簡單，也和輔系做法一致。

### D2：指紋的組成

```
SHA256( 版本 JSON 正規化序列化
      + 所屬學院的學院共構課程（依課名、學分排序後序列化）
      + RulesLogicVersion 常數 )
```

- **版本 JSON**：用 `CurriculumRuleFile.JsonOptions` 重新序列化該版本物件，所以排版、空白和換行都不影響指紋。
- **學院共構課程**：只取本系所屬學院那一份，排序後才序列化，確保順序穩定。這樣別學院的變動不會影響本系。
- **`RulesLogicVersion`**：放在 `DbSeeder` 的整數常數。只要修改了「會改變重建結果」的匯入邏輯，就把它加 1，所有未核對版本會在下次啟動時重建一次。
- 替代方案：只用 JSON 計算（像輔系那樣）。不採用，因為學院共構課程是跨檔案的輸入，只看 JSON 會漏掉重建。

### D3：比對流程

在原本「已核對就略過」之後加上判斷：

1. 計算新指紋。
2. 若 `version.RulesContentHash == 新指紋` → 計入「內容未變」，略過該版本。
3. 否則照原流程刪除並重建，最後把 `version.RulesContentHash` 設為新指紋，和重建在同一個交易內存檔。

步驟摘要要加上「內容未變 N 版」。如果整個檔案的所有版本都已核對或內容未變，就回傳 null，讓 `Step` 回滾且不記錄「匯入完成」，和輔系步驟的行為一致。

### D4：自洽檢查照舊每次執行

自洽檢查只讀 JSON、不碰資料庫，成本很低，而且能在啟動時持續提出警告，所以維持每次都執行。

## Risks / Trade-offs

- [修改了匯入邏輯卻忘記把 `RulesLogicVersion` 加 1] → 舊資料不會重建，結果和預期不同。緩解方式：在 `RulesLogicVersion` 常數旁加上註解說明，並在 tasks 裡要求測試驗證「版本號改變會觸發重建」。
- [第一次部署新版本時，所有未核對版本都要重建一次] → 這是預期行為，時間和現在一樣，之後才會變快。
- [資料庫裡的規則被手動修改] → 指紋不會察覺。這不在範圍內；需要時可以把該版本的 `RulesContentHash` 設為 null，強制重建。
- [版本列被重建，例如版本對照變動] → 新版本列的指紋是 null，會自動重建，不需要特別處理。

## Migration Plan

1. 新增 EF Core migration `AddCurriculumVersionRulesContentHash`，只新增一個可為 null 的欄位，既有資料不受影響。
2. 部署後第一次啟動：所有未核對版本重建一次並寫入指紋。
3. 回復方式：還原程式即可。舊版程式不讀這個欄位，留在資料庫裡也不影響。
