# Proposal

## Why

目前每次啟動時，所有未核對的科目表版本（約 92 個）都會把規則整批刪除後重建，不論規則檔有沒有改過。在本機只要幾秒，但部署到 Azure 免費方案後，網站閒置卸載、資料庫休眠，每次冷啟動都要重做大量寫入，啟動很慢，也會消耗資料庫的免費額度（QR-01 回應時間）。輔系規則已經用「內容指紋」只重建有變動的規則，科目表應該採用同樣的做法。

## What Changes

- 每個未核對版本在匯入時計算「規則內容指紋」，並記錄在該版本上。
- 下次啟動時，指紋與上次相同就略過該版本，不刪除也不重建；不同時才刪除後重建，並更新指紋。
- 指紋涵蓋所有會影響匯入結果的輸入：該版本在規則檔中的內容、所屬學院的學院共構課程清單，以及匯入邏輯的版本號。後兩者改變時，同樣會觸發重建。
- 已核對版本的行為不變：維持不被規則檔覆寫（BR-05③）。
- 第一次升級到新版本時，所有未核對版本都還沒有指紋，會照常重建一次並記下指紋；之後才開始略過。
- 資料庫新增一個欄位（科目表版本的規則指紋），需要新增 migration。

## Capabilities

### New Capabilities

（無）

### Modified Capabilities

- `curriculum-rules`：「規則檔更新的生效方式」需求，從「未核對版本每次啟動都重新載入」改為「未核對版本只在規則內容有變時重新載入」。

## Impact

- 程式：`SAFinal/SAFinal.Server/Services/Seeding/DbSeeder.cs`（`SeedDepartmentRulesAsync`）、`CurriculumRuleFile.cs`（指紋計算）、`Models/Entities.cs`、`Models/SafinalContext.cs`，以及新的 EF Core migration。
- 測試：`SAFinal/SAFinal.Tests/SeederTests.cs` 新增指紋略過與重建的測試。
- API：不變，不需要更新 `SAFinal/docs/ARCHITECTURE.md`。
- 學生資料：不受影響，重建本來就不動修課紀錄。
- 不包含：雲端啟動時完全略過匯入（另案處理）、核對狀態的判定規則。
