# Tasks

## 1. 資料模型

- [x] 1.1 `Enrollment` 加入 `CreditTransfer`（`CreditTransferOutcome?`：Course／OtherDept／NotGranted）與 `TransferCourseId`（外鍵 → `Course`，`OnDelete Restrict`），新增 EF migration `EnrollmentCreditTransfer`（design D1）。完成標準：migration 只新增兩個可為 null 的欄位與外鍵，`dotnet build -c Release` 成功；Down 能刪除兩欄
- [x] 1.2 `SplitSharedCoursesAsync` 拆分共用課程時，抵免對象跟著改指向學生目前系所或學院的那一門，找不到就清除抵免結果並記錄警告（design D6）。完成標準：`OfferingUnitTests` 新增一個測試，用 `Unsplit` 加上抵免紀錄重跑種子，驗證抵免對象指向正確的拆分課程，重跑第二次不再變動

## 2. 採計規則（credit-progress、required-course-check）

- [x] 2.1 新增 `CreditTransferResolver`，依 design D2 的六步判斷採計方式；`EnrollmentSnapshot` 加入抵免欄位，`ProgressService` 組快照時帶入抵免對象的 Id、學分與課名。完成標準：單元測試涵蓋六個分支：原課程在版本內、抵免對象在版本內、抵免對象不在版本內、以他系選修承認、不予抵免、沒有登錄
- [x] 2.2 `CreditProgressCalculator` 改用 resolver 的採計課程與學分；以他系選修承認併入他系上限；不予抵免列入不計入畢業學分；`seenPassed` 改用採計課程 Id，涉及抵免時原因用「同一門課已採計」（design D3）。完成標準：測試涵蓋 credit-progress delta「抵免結果的採計」的五個情境，T-03 等既有計算測試照樣通過
- [x] 2.3 `RequiredCourseChecker` 依採計課程 Id 分組，抵免完成的必修註明「抵免自〈原課名〉（學生自行登錄，以學校核定為準）」，本課另有已通過紀錄時以本課為準。完成標準：測試涵蓋 required-course-check delta「抵免完成必修」的三個情境，T-04 照樣通過

## 3. 登錄抵免結果 API（enrollment-records）

- [x] 3.1 `EnrollmentService` 新增登錄與清除抵免結果：驗證擁有者（404／403）、是否可登錄（`not_transferable`）、`outcome` 與 `targetCourseId`（design D4）；`ToDto` 改用 resolver，回傳 `canTransfer` 與 `creditTransfer`。完成標準：服務測試涵蓋 enrollment-records delta「登錄抵免結果」「抵免對象的選擇範圍」的全部情境
- [x] 3.2 `EnrollmentsController` 新增 `PUT`／`DELETE /api/enrollments/{id}/credit-transfer`。完成標準：HTTP 測試驗證未登入 401、他人紀錄 403、不可登錄 400、成功 200 並回傳更新後的紀錄
- [x] 3.3 轉系情境整合測試：資管學生通過「程式設計(1)」→ 轉數金 → 登錄抵免「Python程式設計」→ 轉資工 → 再轉回數金。完成標準：測試驗證 enrollment-records「再次轉系後抵免對象不適用」，以及 credit-progress「原課程回到版本內」兩個情境
- [x] 3.4 更新 `SAFinal/docs/ARCHITECTURE.md`：API 表加入兩個端點與 `EnrollmentDto` 新欄位，採計規則加入抵免判斷順序。完成標準：文件與 3.1、3.2 的實作一致

## 4. 前端

- [x] 4.1 `api/types.ts`、`api/resources.ts` 加入抵免欄位與 `enrollmentApi.setCreditTransfer`、`clearCreditTransfer`。完成標準：`npm run build` 通過
- [x] 4.2 `EnrollmentsPage`：可登錄或已登錄的紀錄顯示「抵免結果」按鈕；表單提供三選一，選「抵免新系課程」時，用 `GET /api/curriculum/courses` 依類別分組選課；已登錄時可以清除；列表類別欄顯示抵免標註、「學生自行登錄，以學校核定為準」，以及不套用時的原因（design D7）。完成標準：`npm run build`、`npm run lint` 通過
- [x] 4.3 `i18n/zh-TW.ts`、`en.ts` 新增抵免相關字串。完成標準：英文模式下抵免表單與標註沒有中文介面字
- [x] 4.4 在瀏覽器用測試帳號走一次：資管學生通過「程式設計(1)」→ 改系所為數金 → 登錄抵免「Python程式設計」→ 進度頁系必修已完成並註明抵免 → 改登錄為以他系選修承認 → 改為不予抵免 → 清除。完成標準：每一步的列表與進度頁畫面符合規格，驗證完刪除測試帳號

## 5. UML 與需求文件

- [x] 5.1 類別圖 03：`Enrollment` 加入「抵免結果（可空）」「抵免對象（可空）」與操作 `registerCreditTransfer(結果, 對象)`；`Enrollment` 對 `Course` 加一條 0..1 的「抵免對象」關聯；新增限制 C13（C12 已由 KnowledgeChunk 使用，故順延；只有已通過、未分類的科目表課程紀錄可登錄；抵免對象 ∈ 目前適用版本）。完成標準：重新產生 SVG、PNG，沒有文字重疊警告，`diagrams.json` 的限制數改為 13
- [x] 5.2 活動圖 02-2：加入「登錄抵免結果」分支（三選一、檢查是否可登錄、儲存後重算進度）。完成標準：重新產生 SVG、PNG，分支的守衛條件與 enrollment-records 規格一致
- [x] 5.3 `UML圖/圖稿說明.md` 加入本次改版說明與 C13。完成標準：說明與 5.1、5.2 的圖一致
- [x] 5.4 經使用者同意後，更新工作手冊：FR-03 加入登錄抵免結果，新增驗收測試 T-22（抵免必修、以他系選修承認、不予抵免、再次轉系），並更新追溯矩陣與檢核數字。完成標準：工作手冊與 enrollment-records、credit-progress、required-course-check 規格一致

## 6. 整合驗證

- [x] 6.1 在本機資料庫備份後啟動後端，確認 migration 套用成功，47 筆既有修課紀錄與各版本進度不變。完成標準：套用前後各類別的已確認學分相同
- [x] 6.2 全部測試與建置。完成標準：`dotnet test SAFinal/SAFinal.Tests -c Release` 全部通過；`SAFinal/safinal.client` 的 `npm run build`、`npm run lint` 通過

## Workflow follow-up

- 使用者確認後，以 `/opsx:archive` 封存並把規格合併回 `openspec/specs/`。
