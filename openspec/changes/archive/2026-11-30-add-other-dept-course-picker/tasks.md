# Tasks

## 1. 課程依開課單位區分（BR-03）

- [x] 1.1 `Course` 加入可空的 `OfferingUnit`，唯一索引改為 `(OfferingUnit, Name, Credits, Origin)` 並設定 `HasFilter(null)`；新增 EF migration（design D1）。完成標準：migration 產生的 SQL 沒有 `WHERE [OfferingUnit] IS NOT NULL`，新測試驗證兩個請求同時建立同名同學分的自填課程只留一筆
- [x] 1.2 種子流程在規則步驟前彙整各學院的學院共構課程集合；`DbSeeder.SeedDepartmentRulesAsync` 改為以（開課單位, 課名, 學分）建立與快取科目表課程（design D2）。完成標準：測試驗證全新資料庫匯入後，資管與工商的「微積分」3 學分是兩門不同的課、資管 112 與 113 版本指向同一門、資管與工商的「統計學(1)」是同一門管理學院課程
- [x] 1.3 新增「拆分共用課程」種子步驟，放在各系規則步驟之前：依開課單位分組，原資料列給第一組，其他組複製並改指向採計規則、必修要求與替代規則（含已核對版本）；學生紀錄改指向目前系所適用的那一門，沒有時轉為自填他系選修；衝突時保留並記錄警告（design D3）。完成標準：測試涵蓋 curriculum-rules spec「既有共用課程的拆分」的五個情境
- [x] 1.4 檢查並修正依賴跨系共用課程的既有測試。完成標準：`dotnet test SAFinal/SAFinal.Tests` 全部通過
- [x] 1.5 更新 `SAFinal/docs/ARCHITECTURE.md` 的資料模型與匯入規則（第 130 行「`Course` 以（課名, 學分）共用」改為依開課單位區分，說明學院共構課以學院共用、拆分步驟與啟動順序）。完成標準：文件與 1.2、1.3 的實作一致
- [x] 1.6 在本機資料庫備份後啟動後端，確認拆分紀錄、各系必修清單仍完整、4 個已核對版本的必修數與學分要求不變；拆分摘要列出的學院課程與 115-1 開課資料比對（例如「統計學(1)」為管理學院 MC1010）。完成標準：啟動記錄出現拆分摘要，比對拆分前後各版本的必修門數相同，學院課程清單與開課資料一致或差異已告知使用者

## 2. 外系科目表課程清單 API（FR-03、BR-04）

- [x] 2.1 `CurriculumCourseService.GetCoursesAsync` 加入可選的 `department`：以學生為底替換系所並解析版本；有修讀方式的系合併該年度所有非分組版本；外系清單不附自填課程；回傳 `inOwnVersion` 與 `sameNameInOwnDept`（design D4）。完成標準：測試驗證資管 113 學生指定資工系時清單含「軟體工程」，指定醫技系時「微積分」的 `sameNameInOwnDept` 為 true，指定工商系時「統計學(1)」的 `inOwnVersion` 為 true，指定中醫系時回傳合併清單
- [x] 2.2 `CurriculumController.Courses` 接收 `department`：與本系相同時視同省略，不存在 → `400`、`errors["department"]`，沒有版本 → `200 []`。完成標準：控制器測試涵蓋三種情況，未登入仍回傳 401
- [x] 2.3 更新 `ARCHITECTURE.md` 的 `GET /api/curriculum/courses`（`department` 參數、`inOwnVersion`、`sameNameInOwnDept`、錯誤碼）。完成標準：文件與 2.2 的實際回應一致

## 3. 新增紀錄的宣告類別（BR-01、BR-02、T-02）

- [x] 3.1 `EnrollmentService.CreateAsync` 帶 `courseId` 時，不在學生適用版本的採計分類內 → `DeclaredCategory = OtherDept`，在版本內 → `null`（design D5）。完成標準：測試驗證外系課顯示他系選修、從醫技選「微積分」不完成資管必修、從工商選「統計學(1)」完成資管管院共構必修、同課同學期仍回傳 `409`
- [x] 3.2 新增轉系情境測試：從資工清單選「軟體工程」後改成資工系 → 系必修、修習中；資管「統計學(1)」已通過後改成工商系 → 管院共構必修已完成；自填「軟體工程」改系後仍為他系選修；從工商清單選「微積分」後改成資管系 → 未分類待確認。完成標準：`dotnet test SAFinal/SAFinal.Tests` 全部通過
- [x] 3.3 更新 `ARCHITECTURE.md` 的 `POST /api/enrollments`（`courseId` 不在適用版本時自動宣告為他系選修）。完成標準：文件與 3.1 的測試一致

## 4. 前端新增表單

- [x] 4.1 `api` 型別加入 `inOwnVersion`、`sameNameInOwnDept`，新增 `curriculumApi.courses(department?)`；系所清單沿用 `GET /api/meta/departments`。完成標準：`npm run build` 無型別錯誤
- [x] 4.2 `EnrollmentForm` 課程來源改為三選一；外系時顯示依學院分組、排除本系的系所選單，載入並快取清單；空清單顯示改用自行輸入的提示；依 `inOwnVersion`／`sameNameInOwnDept` 顯示提示（design D6）。強調色與狀態色遵守 `index.css` 權杖。完成標準：`npm run build`、`npm run lint` 通過，並在瀏覽器以資管學生實際新增一筆資工系課程
- [x] 4.3 新增中文與英文 i18n 文字（`zh-TW.ts`、`en.ts`）。完成標準：英文模式下表單沒有遺漏的中文字串

## 5. UML 與需求文件

- [x] 5.1 類別圖 `03_類別圖_領域模型.mmd` 的 Course 加入「開課單位（學院或系所，自填為空）」，並說明 `isSameCourse` 以同開課單位內的同一門課判斷。完成標準：類別圖與 curriculum-rules spec「科目表課程依開課單位區分」一致
- [x] 5.2 更新活動圖 `02-2_活動圖_修課紀錄管理.mmd`（三種課程來源、外系課自動宣告他系選修、學院共構課依本系類別）與循序圖 `04-3_循序圖_新增修課紀錄.mmd`（判斷課程是否在適用版本、決定宣告類別），重新輸出 SVG／PNG。完成標準：圖檔與 enrollment-records spec 的情境一致
- [x] 5.3 在 `UML圖/圖稿說明.md` 補充：課程以系統編號識別、依開課單位區分（學院共構課屬學院）、課程代碼可為空。完成標準：說明與類別圖、實作一致
- [x] 5.4 經使用者同意後，更新工作手冊 FR-03（課程可從外系科目表清單選取）。完成標準：FR-03 與 enrollment-records 的「新增修課紀錄」一致

## 6. 整合驗證

- [x] 6.1 以本機後端與前端，用資管學生帳號從資工系清單新增「軟體工程」，再改成資訊工程學系，確認進度頁必修檢核顯示修習中；從醫技系清單選「微積分」確認出現提示且算他系選修；把系所改成工商管理學系，確認「統計學(1)」仍為管院共構必修已完成。完成標準：截圖記錄改系前後的進度頁與提示

## Workflow follow-up

- 驗證完成後以 `/opsx:archive` 封存，把 enrollment-records 與 curriculum-rules 的變更合併回 `openspec/specs/`。
