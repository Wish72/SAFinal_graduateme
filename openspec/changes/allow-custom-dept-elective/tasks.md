# Tasks

## 1. 後端

- [x] 1.1 `DeclaredCategory` 新增 `DeptElective`；`DeclaredCategories.Describe` 等對照補上（中英文）；確認 EF 儲存方式不需 migration（需要就建立）
- [x] 1.2 `EnrollmentService`：新增與修改的類別驗證（允許系選修／他系選修、版本沒有系選修時拒絕、只有自填課程能改類別、舊類別仍只能刪除），錯誤訊息改為「自填課程只能是系選修或他系選修」；驗收：enrollment-records 新情境寫成測試
- [x] 1.3 `CreditProgressCalculator.Classify` 新增 `DeptElective` 分支（本系選修、不進他系池；沒有系選修類別時待確認）；驗收：credit-progress「自填系選修的採計」兩個情境寫成測試，既有測試全過
- [x] 1.4 更新 `SAFinal/docs/ARCHITECTURE.md` 的 `POST /api/enrollments`、`PUT /api/enrollments/{id}`

## 2. 前端

- [x] 2.1 修課紀錄頁自填表單加類別選單（預設他系選修、沒有系選修類別時隱藏並說明）、編輯對話框可切換；中英文字串；使用 `impeccable` skill
- [x] 2.2 `npm run build`、`npm run lint`、`npm run check:i18n` 通過

## 3. 文件

- [x] 3.1 需求文件：FR-03 與 BR-01 說明自填系選修，新增 T-25（自填系選修不受他系上限）；UML 02-2（新增修課紀錄活動圖）與 03（DeclaredCategory）更新並重新輸出

## 4. 驗證

- [x] 4.1 `dotnet test SAFinal/SAFinal.Tests` 全過；瀏覽器以測試帳號自填「資訊科技使用者研究」系選修，確認進度計入系選修本系部分，測完刪除紀錄
