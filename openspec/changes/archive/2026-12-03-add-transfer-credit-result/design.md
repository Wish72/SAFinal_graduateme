# Design

## Context

動機見 proposal.md 的 Why，需求見三份 delta spec。這裡只整理會影響做法的現況：

- 修課紀錄 `Enrollment` 指向一門 `Course`，另有學生宣告的類別 `DeclaredCategory`（目前只會是他系選修，或改版前留下的舊類別）。
- 採計時，`CreditProgressCalculator.Classify` 先查適用版本的 `Classifications[CourseId]`；查不到就看 `DeclaredCategory`；都沒有就是未分類。
- `RequiredCourseChecker` 依 `CourseId` 找已通過的紀錄。`EnrollmentService.ToDto` 的類別判斷規則與 `Classify` 相同。
- 這三處都用 `CourseId` 與 `Course.Credits`。快照是 `EnrollmentSnapshot`，由 `ProgressService` 從資料庫組出來。
- 同一門課有多筆已通過紀錄時，用 `seenPassed`（依 `CourseId`）只採計最早的一筆，其餘列為重修待確認。
- 列舉在資料庫存成字串（`ConfigureConventions`）。
- `DbSeeder.SplitSharedCoursesAsync` 拆分跨開課單位共用的課程時，會把修課紀錄改指向學生目前系所的那一門。

## Goals / Non-Goals

**Goals:**
- 判斷一筆紀錄「實際採計哪一門課、幾學分、什麼類別」的規則只寫在一個地方。進度計算、必修檢核和修課紀錄列表共用這個規則，三處的結果不會不一致。
- 不改寫原紀錄的課程、學期與狀態，抵免結果另外存。

**Non-Goals:**
- 多門抵一門、一門抵多門。
- 抵免申請流程或審核。
- 依課名自動建議抵免對象。
- 抵免結果的歷史紀錄。

## Decisions

### D1 資料模型：Enrollment 加兩欄

在 `Enrollment` 加上：

- `CreditTransfer`：列舉 `CreditTransferOutcome?`，值為 `Course`（抵免新系課程）、`OtherDept`（以他系選修承認）、`NotGranted`（不予抵免）。null 表示沒有登錄。
- `TransferCourseId`：`int?`，外鍵指向 `Course`，`OnDelete Restrict`。只有 `Course` 時有值。

由 migration `EnrollmentCreditTransfer` 加上這兩欄，都可為 null，既有資料不需轉換。

**考慮過的其他做法：**
- 把「以他系選修承認」直接寫成 `DeclaredCategory = OtherDept`：不採用。這樣分不出是一般外系課還是抵免承認，列表的標註、清除後的還原，以及「哪些紀錄可以登錄」的判斷都會變得模糊。
- 另開一張抵免表：第一版是一筆紀錄對一門課，另開表只會多一次 join，等之後要支援多門對多門時再拆。

### D2 實際採計課程只在一處判斷

新增靜態類別 `CreditTransferResolver`（`Services/Progress`），輸入是版本的分類表和一筆紀錄的快照，輸出是「採計方式」，依序判斷：

1. 原課程在分類表內：照原課程採計，抵免結果不套用（對應「原課程回到版本內」）。
2. 抵免結果為 `Course`，且抵免對象在分類表內：以抵免對象的 `CourseId`、學分和類別採計，並帶出「抵免自〈原課名〉」的註記。
3. 抵免結果為 `Course`，但抵免對象不在分類表內：未分類待確認，原因寫「抵免對象不在目前適用的科目表內」。
4. 抵免結果為 `OtherDept`：以他系選修採計，學分用原課程的學分。
5. 抵免結果為 `NotGranted`：不計入畢業學分，原因寫「不予抵免（學生自行登錄）」。
6. 沒有抵免結果：沿用現有的 `DeclaredCategory` 判斷。

`EnrollmentSnapshot` 新增 `CreditTransfer`、`TransferCourseId`、`TransferCredits`、`TransferCourseName` 四個欄位。計算器和必修檢核改用解析後的「採計課程 Id」與「採計學分」；顯示用的課名維持原課名，避免把抵免紀錄改名。`EnrollmentService.ToDto` 也透過同一個 resolver 算出類別。

**考慮過的其他做法：** 在 `ProgressService` 組快照時直接把 `CourseId` 換成抵免對象。不採用，因為 `EnrollmentService` 的列表也要相同判斷，規則會分散在兩處。

### D3 去重與原因

`seenPassed` 改用採計課程 Id。如果被擠掉的一筆是抵免紀錄，或擠掉它的是抵免紀錄，原因改用新的 `ReasonAlreadyCounted`（「同一門課已採計」）；兩筆都是一般紀錄時，維持原本的重修原因。

必修檢核的 `byCourse` 也用採計課程 Id 分組。本課的一般紀錄排在抵免紀錄前面，所以本課另有已通過紀錄時以本課為準（對應 required-course-check 規格）。

### D4 API：獨立的抵免端點

- `PUT /api/enrollments/{id}/credit-transfer`
  - body：`{ outcome: "Course" | "OtherDept" | "NotGranted", targetCourseId?: number }`
  - 回傳更新後的 `EnrollmentDto`。
- `DELETE /api/enrollments/{id}/credit-transfer`
  - 清除抵免結果，回傳更新後的 `EnrollmentDto`。

**驗證順序：**
1. 擁有者檢查：不存在回 404，不是本人的紀錄回 403（QR-02）。
2. 紀錄是否「可登錄」：已通過、課程為科目表課程（不是自填）、沒有宣告類別、原課程不在目前版本的分類表內。不符合回 400，代碼 `not_transferable`。
3. `outcome` 必填。
4. 依 `outcome` 檢查抵免對象：
   - `Course`：`targetCourseId` 必填，而且要在目前版本的分類表內，否則回 400，欄位錯誤標在 `targetCourseId`。
   - 其他兩種：不能帶 `targetCourseId`。
   - 學生沒有適用版本時，`Course` 回 400。

`DELETE` 只做擁有者檢查。沒有登錄過也回 200，方便重送。

**`EnrollmentDto` 新增：**
- `canTransfer`（bool）：這筆紀錄目前是否可登錄。
- `creditTransfer`（沒有登錄時為 null）：`{ outcome, targetCourseId, targetCourseName, targetCourseNameEn, targetCategoryName, applies }`。`applies` 表示目前是否套用，原課程回到版本內或抵免對象不在版本內時為 false。

`category` 與 `categoryName` 改為「採計後的類別」：抵免新課程時是新課程的類別，以他系選修承認時是他系選修，不予抵免時是 `excluded`。

**考慮過的其他做法：** 擴充 `PUT /api/enrollments/{id}`。不採用，因為現有更新要求必須帶學期與狀態，混在一起後，驗證規則和錯誤欄位都難以理解。

### D5 抵免對象清單沿用本系科目表 API

前端直接呼叫既有的 `GET /api/curriculum/courses`（不帶 `department`，即本人適用版本）取得課程，依 `categoryName` 分組顯示，不新增端點。後端仍以 D4 的驗證為準。

### D6 拆分共用課程時一併處理抵免對象

`SplitSharedCoursesAsync` 改指向修課紀錄時，抵免對象 `TransferCourseId` 也比照處理：

- 改指向學生目前系所或學院的那一門。
- 找不到時清除抵免結果並記錄警告，讓學生重新登錄。

現有資料庫還沒有任何抵免結果，所以這段在本次升級不會產生變動。它是為了以後新增系所、再次拆分時資料不會壞掉。

### D7 前端

- `EnrollmentsPage` 的列表：
  - `canTransfer` 或已有 `creditTransfer` 的紀錄，操作欄多一個「抵免結果」按鈕。
  - 類別欄顯示 `enr.transfer.*` 的標註，以及「學生自行登錄，以學校核定為準」。
  - `applies` 為 false 時，加註「目前不套用」和原因。
- 抵免結果用一個小表單（沿用 `EnrollmentForm` 的版面元件）：
  - 三個選項用 radio。
  - 選「抵免新系課程」時，顯示依類別分組的 `<select>`。
  - 已登錄時多一個「清除抵免結果」。
- 中英文字串加在 `i18n/zh-TW.ts`、`en.ts`。強調色規則不變，抵免標註用既有的次要文字樣式，不用強調色。

## Risks / Trade-offs

- **學生選錯抵免對象。** 系統無法得知學校的真正核定結果。→ 每個顯示處都註明「學生自行登錄，以學校核定為準」，而且只開放未分類的已通過紀錄，降低誤用。
- **抵免後修改了紀錄狀態。** 例如把已通過改成未通過。→ 抵免結果保留，採計照狀態分流：未通過就不採計。重新登錄時仍要求已通過。
- **抵免學分與原學分不同。** 必修抵免以新課學分計（使用者決定），所以總學分可能比實際修的少或多。→ 列表同時顯示原學分，進度頁註明抵免，學生可以對照。
- **轉系後再轉回原系。** 原課程回到版本內時照原課程採計，抵免結果保留但不套用。→ DTO 的 `applies` 與畫面上的「目前不套用」說明這種狀態。

## Migration Plan

1. 部署前先備份資料庫（同上一個 change 的做法）。
2. 啟動時自動套用 migration `EnrollmentCreditTransfer`，只新增兩個可為 null 的欄位，不改既有資料。
3. 回滾：migration 的 Down 會刪掉兩欄，已登錄的抵免結果會消失，原修課紀錄不受影響。需要保留時改用備份還原。
