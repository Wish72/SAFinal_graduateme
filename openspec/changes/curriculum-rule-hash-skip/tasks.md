# Tasks

## 1. 資料模型

- [x] 1.1 在 `Models/Entities.cs` 的 `CurriculumVersion` 新增 `RulesContentHash`（string?，註明 null 代表未記錄、下次一定重建），並在 `SafinalContext.cs` 設定 `HasMaxLength(64)`；用 `dotnet build SAFinal/SAFinal.Server` 驗證可編譯
- [x] 1.2 新增 EF Core migration `AddCurriculumVersionRulesContentHash`，確認 Up 只新增一個可為 null 的欄位、Down 會刪除該欄位

## 2. 指紋計算與比對

- [x] 2.1 在 `DbSeeder` 新增 `RulesLogicVersion` 常數，並寫上註解說明「修改會影響重建結果的匯入邏輯時要加 1」；實作版本指紋計算：版本 JSON 正規化序列化，加上所屬學院排序後的學院共構課程，再加上 `RulesLogicVersion`，取 SHA256（design D2）
- [x] 2.2 修改 `SeedDepartmentRulesAsync`：未核對版本先比對指紋，相同就略過並計數；不同就照原流程刪除重建，並寫入新指紋；摘要加上「內容未變 N 版」，整檔沒有任何重建時回傳 null（design D3）
- [x] 2.3 在 `SAFinal.Tests/SeederTests.cs` 新增測試並確認通過（`dotnet test SAFinal/SAFinal.Tests`）：
  - 第二次執行、內容未變時，規則資料列的 Id 不變（未重建）（Scenario：規則檔沒有變動）
  - 只修改同檔另一個版本時，只有被修改的版本重建（Scenario：只改了同一檔案的另一個版本）
  - 學院共構課程改變時，同學院的未核對版本會重建（Scenario：學院共構課程改變）
  - `RulesLogicVersion` 改變（或指紋清為 null）時，所有未核對版本都會重建（Scenario：載入方式更新）
  - 已核對版本與學生修課紀錄不受影響（既有 Scenario）
- [x] 2.4 執行完整後端測試 `dotnet test SAFinal/SAFinal.Tests`，確認既有的種子資料與規則測試全部通過

## 3. 整合驗證

- [x] 3.1 在本機連 SQL Server 啟動兩次：第一次的紀錄顯示各系規則重建；第二次顯示「內容未變」，而且啟動時間明顯縮短。在回報中記錄兩次的啟動耗時
- [x] 3.2 確認 UML 類別圖不需要修改：`RulesContentHash` 和輔系的 `ContentHash` 一樣，屬於匯入用的技術欄位，不是領域屬性，這點要記錄在回報中。`SAFinal/docs/ARCHITECTURE.md` 也不需要更新，因為 API 沒有改變

## Workflow follow-up

- 驗證完成後，用 `/opsx:archive` 封存，把規格合併回 `openspec/specs/curriculum-rules/spec.md`。
- 重新發佈到 Azure；第一次啟動會全部重建一次，之後才會變快。
