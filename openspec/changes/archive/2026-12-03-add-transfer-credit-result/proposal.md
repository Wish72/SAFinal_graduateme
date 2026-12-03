# Proposal

## Why

`add-other-dept-course-picker` 把「不同開課單位的同名課程」分開之後，學生轉系時，原本系上修過的課如果不在新系的適用版本內，會列為「未分類待確認」（enrollment-records「轉系後依新系科目表重新判斷」）。規格寫明要由學校的學分抵免結果決定，但系統目前沒有地方登錄這個結果。轉系學生的學分與必修進度因此一直停在待確認，只能刪掉原紀錄、改新增新系的課，原本的課名也就不見了（FR-03、FR-05、FR-06）。

## What Changes

- 修課紀錄可以登錄「抵免結果」，三選一：
  - **抵免新系課程**：從學生目前系所適用版本的科目表課程中選一門。清單依必修、選修分組，類別由該課在版本中的類別自動決定（含學院共構課）。學分以新課程學分計，必修檢核也會認列。
  - **以他系選修承認**：以原課程學分計入他系選修，受目前適用版本的他系選修承認上限限制。各系上限不同，版本沒有上限規則時沿用現有的「規則未取得」處理。
  - **不予抵免**：不採計，保留紀錄，不再列為待確認。
- 只有「已通過」、且依目前適用版本列為未分類的科目表課程紀錄，才能登錄抵免結果。已登錄的結果可以改選或清除。
- 列表與進度頁仍以原課名、學期、狀態呈現，並加註抵免結果（例如「抵免 → 系必修 程式設計(一)」），註明「學生自行登錄，以學校核定為準」。系統不審核抵免。
- 再次轉系時，抵免對象不在新的適用版本內的紀錄，回到未分類待確認，可以重新登錄。
- 第一版只支援一筆紀錄對一門課，不支援多門抵一門或一門抵多門。
- 新增 API `PUT /api/enrollments/{id}/credit-transfer`、`DELETE /api/enrollments/{id}/credit-transfer`；修課紀錄回應新增抵免欄位。
- 資料庫的修課紀錄新增「抵免結果」與「抵免對象課程」兩欄（migration）。

## Capabilities

### New Capabilities

（無）

### Modified Capabilities

- `enrollment-records`：新增「登錄抵免結果」需求。「轉系後依新系科目表重新判斷」改為未分類紀錄可登錄抵免結果，並說明再次轉系時的處理。
- `credit-progress`：「課程分類」加入已登錄抵免結果的紀錄如何採計（新課程類別與學分、他系選修、不採計）。
- `required-course-check`：新增「抵免完成必修」需求，抵免對象是必修課時顯示已完成，並註明抵免來源。

## Impact

- **後端**
  - `Models/Entities.cs`、`SafinalContext.cs`：`Enrollment` 加 `CreditTransfer`、`TransferCourseId`，並新增 migration。
  - `EnrollmentService`：登錄與清除抵免結果、DTO 新增欄位。
  - `ProgressService`／`CreditProgressCalculator`／`RequiredCourseChecker`：依抵免結果決定採計用的課程與學分。
  - `DbSeeder.OfferingUnits`：拆分共用課程時，抵免對象也要改指向正確的課程。
- **前端**：`EnrollmentsPage` 在可抵免的紀錄上提供「登錄抵免結果」，列表顯示抵免標註，並新增中英文字串。
- **文件**
  - `SAFinal/docs/ARCHITECTURE.md`：API 表與採計規則。
  - UML 03 類別圖（`Enrollment` 屬性與操作、新限制）、02-2 活動圖（登錄抵免結果分支）、`圖稿說明.md`。
  - 工作手冊 FR-03 與新增驗收測試，經使用者同意後更新。
- **測試**：xUnit 新增抵免的服務、採計與必修檢核測試，以及 HTTP 測試。
- **相依**：沿用 `add-other-dept-course-picker` 的開課單位與外系清單，不新增套件。
