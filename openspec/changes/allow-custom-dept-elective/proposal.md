## Why

系上每學期會開出科目表沒有列的選修課，例如資管系 115-2 開的「資訊科技使用者研究」「智慧工廠」，修了算本系選修。目前自填課程一律算他系選修（`restructure-university-common-requirements` 的決定），這些課會被算進他系承認上限，本系選修反而少算。

## What Changes

- 自填課程表單新增「類別」：系選修／他系選修，預設他系選修。系必修、學院共構仍只能從清單選；通識、體育仍在全校共同頁登錄。
- 自填為系選修的課計入本系選修（本系），不受他系承認上限限制；只有本系版本有系選修類別時可選。
- 已存在的自填紀錄可在系選修與他系選修之間修改類別。
- 學生轉系後，自填系選修的紀錄仍算新系的系選修（宣告以「本系」為準），畫面提示確認。
- API：`POST /api/enrollments` 的 `custom.category` 接受 `DeptElective`；`PUT /api/enrollments/{id}` 的 `declaredCategory` 可在兩者之間切換；更新 `ARCHITECTURE.md`。

## Capabilities

### New Capabilities
（無）

### Modified Capabilities
- `enrollment-records`：自填課程可選系選修或他系選修，並可修改。
- `credit-progress`：新增「自填系選修的採計」。

## Impact

- 後端：`DeclaredCategory` 新增 `DeptElective`（加在列舉最後，既有資料不受影響）、`EnrollmentService` 驗證、`CreditProgressCalculator` 對應 slot；測試。
- 前端：修課紀錄頁自填表單與編輯、中英文字串。
- 文件：需求文件（FR-03、BR-01 說明、T 案例）、UML 02-2／03、`ARCHITECTURE.md`。
- 依賴：本 change 修改的需求以 `restructure-university-common-requirements` 的版本為基礎，必須在它封存之後封存。
