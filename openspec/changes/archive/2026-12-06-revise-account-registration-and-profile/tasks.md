# Tasks

## 1. 後端：資料模型、學年度與選項 API

- [x] 1.1 `Student` 新增 `Grade`（`int?`），新增 migration `AddStudentGrade`，`MeDto` 加 `email`、`grade`（design D5）。完成標準：`dotnet build` 通過，migration 只新增一個可為 null 的欄位
- [x] 1.2 新增 `AcademicYear` 小工具：以 `TimeProvider` 算目前學年度，8 月 1 日起換新學年度；新增 `GET /api/meta/admission-options`，回傳 `{currentYear, minYear:107, maxYear, minGrade:1, maxGrade:7}`（design D2）。完成標準：單元測試涵蓋 2026-07-31→114、2026-08-01→115、2026-12-05→115
- [x] 1.3 新增 `GET /api/auth/student-no-preview?studentNo=`：合法學號回傳 `{studentNo, email, department, program, admissionYear}`，不合法回 400 並帶欄位錯誤「請輸入長庚大學部學號」；不透露學號是否已註冊（design D1、student-account「依學號預填」）。完成標準：測試涵蓋 B1244001（資管、112、B1244001@cgu.edu.tw）、B1303202（醫放）、B1303301、M1244001、B124400（T-18）
- [x] 1.4 `SAFinal/docs/ARCHITECTURE.md` 補上上述兩支 API 與 Me 的新欄位。完成標準：表格內容與 1.1～1.3 的實作一致

## 2. 後端：註冊、登入與信箱驗證開關

- [x] 2.1 `AuthOptions` 加 `RequireEmailVerification`（預設 false），`appsettings.json` 加設定；`PendingAccountCleanupService` 在設定關閉時跳過（design D4）。完成標準：測試證明設定關閉時清除不刪任何帳號
- [x] 2.2 `RegisterRequest` 改為 `{name, studentNo, department, program?, admissionYear, grade, password}`。`RegisterAsync` 驗證以下項目，各欄位錯誤分別回傳：
  - 姓名必填、最多 40 字。
  - 學系＋學制使用與基本資料相同的檢查，抽成共用方法。
  - 入學年度在 107～目前學年度。
  - 年級在 1～7。

  驗證開關關閉時帳號直接啟用、不寄信，`RegisterResult` 加 `verificationRequired`（student-account「註冊欄位」「學校信箱驗證」）。

  完成標準：新增 `AccountServiceTests`，涵蓋下列情境並全部通過：
  - 合法註冊。
  - 姓名空白。
  - 年度 106 或 116。
  - 年級 0 或 8。
  - 註冊時改學系，存成轉系。
  - 選學士後護理，存成護理學系＋學士後。
  - 重複學號回 409（T-06）。
  - 預設設定下不寄信，帳號已啟用。
- [x] 2.3 `LoginRequest` 改為 `{email, password}`。`AuthenticateAsync` 拆解信箱：網域不分大小寫須等於設定，本地部分須是合法學號，再用學號找帳號；格式不合、帳號不存在、密碼錯誤一律回 401。驗證開關關閉時不檢查 `EmailConfirmed`（design D3、D4）。完成標準：測試涵蓋大小寫混合的信箱可以登入、只輸入學號回 401、錯誤網域回 401、密碼錯誤回 401（T-11）
- [x] 2.4 `ResendRequest` 改為 `{email}`，沿用 2.3 的解析方式；開關開啟時維持原有的驗證、重寄、逾期清除流程。完成標準：把開關設為 true 的測試涵蓋以下情境（T-19①③④）：
  - 未驗證登入回 403 `unverified`。
  - 逾期後可重新註冊。
  - 驗證連結重複使用回「連結已失效」。
- [x] 2.5 `ARCHITECTURE.md` 更新 register、login、resend 的請求與回應，並註明驗證開關。完成標準：文件與 2.2～2.4 一致

## 3. 後端：基本資料

- [x] 3.1 `ProfileRequest` 加 `grade`；`UpdateProfileAsync` 的規則改為：姓名必填、最多 40 字；入學年度 107～目前學年度；年級 1～7；學系與學制的檢查不變（student-profile「編輯基本資料」）。完成標準：
  - 調整 `ProfileServiceTests` 並新增以下情境，全部通過：年度 106 被拒、年級 8 被拒、不支援年度 109 照常保存、姓名空白被拒。
  - `dotnet test SAFinal/SAFinal.Tests -c Release` 全部通過。
- [x] 3.2 `ARCHITECTURE.md` 的 `PUT /api/profile` 改為新的欄位與範圍。完成標準：文件與 3.1 一致

## 4. 前端：共用元件與 API

- [x] 4.1 `api/types.ts`、`api/resources.ts` 依第 1～3 節更新：login 與 resend 改用 email；register 改用新欄位；新增 `studentNoPreview`、`admissionOptions`；`Me` 加 `email`、`grade`。`AuthProvider.login` 改收信箱。完成標準：`npm run build` 通過
- [x] 4.2 新增共用元件與函式（design D2、D6）：
  - `DepartmentSelect`：依學院分組；學士後學制展開成「學士後護理學系」選項，值為 `department|program`。
  - `AdmissionYearSelect`、`GradeSelect`。
  - `suggestGrade`。

  i18n 補 `profile.deptWithProgram`、年級（大一～大七／Year 1～7）等字串。

  完成標準：`npm run build`、`npm run lint`、`npm run check:i18n` 都通過；英文模式下的選項沒有中文介面字

## 5. 前端：登入、註冊、頁首

- [x] 5.1 `AppShell`（student-account「頁首登入入口」「頁首顯示姓名」）：
  - 未登入時只留「登入」按鈕。
  - 使用者按鈕與標籤顯示 `name ?? studentNo`，名稱過長時以省略號截斷並加上 `title`。

  `SettingsPage` 的「目前登入」改顯示信箱。完成標準：瀏覽器中未登入時只看到登入；登入後右上角顯示姓名；手機寬度不換行、不溢出
- [x] 5.2 `LoginPage`：
  - 欄位改為「學校信箱」，使用 `type=email`、`autocomplete=username`，提示文字為「學號@cgu.edu.tw」。
  - 接收註冊頁以 router state 帶來的 email 與提示。
  - 下方連結文字改為「首次使用？註冊」。

  完成標準：瀏覽器中用信箱登入成功；錯誤密碼顯示「帳號或密碼錯誤」
- [x] 5.3 `RegisterPage` 改為新欄位（student-account「註冊欄位」「依學號預填」）：
  - 學號在失焦或輸入滿 8 碼時呼叫 preview，帶入帳號（唯讀）、學系、入學年度，並預填年級。
  - 學號不合法時在欄位旁顯示錯誤。
  - 入學年度改變時重新預填年級。
  - 學系與學號系所不同時顯示轉系提示。
  - `verificationRequired` 為 false 時導向登入頁並帶入信箱；為 true 時保留原本的完成頁，重寄改用信箱。`VerifyPage` 的重寄也改用信箱。

  完成標準：瀏覽器中依序驗證下列情境：
  - B1244001 帶入資管、112、大四。
  - B1303202 帶入醫放。
  - B0444001 的年度與年級留空。
  - B1303301 顯示錯誤。
  - 改選學士後護理後送出，存成護理學系＋學士後。
- [x] 5.4 以 `impeccable` skill 檢查登入頁與註冊頁的版面（強調色 `#E39800`，狀態色不得改用強調色），處理發現的問題。完成標準：`npm run build`、`npm run lint` 通過，桌面與手機寬度截圖都沒有溢出

## 6. 前端：基本資料頁

- [x] 6.1 `ProfilePage`（student-profile「編輯基本資料」「入學年度與年級選項」「系所選單資料」）：
  - 顯示學號與帳號（唯讀），以及姓名、學系（`DepartmentSelect`）、入學年度、年級；移除學制欄位。
  - 舊帳號沒有年級時用 `suggestGrade` 預填。
  - 已存的年度不在範圍內時，列出「（已存）」選項，但必須改成範圍內的年度才能儲存。

  完成標準：瀏覽器中儲存資管、114、大二後，進度頁依 114 版判定
- [x] 6.2 改學系的確認視窗（student-profile「轉系註記」，design D7）：
  - 與已儲存的組合值不同才跳出視窗，使用 `ui/Dialog`。
  - 文字包含新學系名稱、改依新科目表計算、到「修課紀錄」確認學分抵免，並附連結。
  - 確認後套用新學系並清空修讀方式與分組；取消或按 Esc 時恢復原值；改回已存的學系不跳視窗。

  完成標準：瀏覽器中逐一走過四個情境：確認、取消、Esc、改回原值。英文模式下文字沒有中文

## 7. UML 與需求文件

- [x] 7.1 更新 UML 的 Mermaid 原始檔並重新輸出 PNG／SVG：
  - 01 使用案例圖：「註冊帳號」的 include「驗證學校信箱」改註明為選用。
  - 02-1 活動圖：改為輸入學校信箱與密碼；「需設定基本資料」移除學制；改學系時的確認分支；驗證判斷改註明「驗證開啟時」。
  - 02-9 活動圖：註冊欄位、依學號帶入、驗證開關的分支。
  - 03 類別圖：Student 加「目前年級」、`login(信箱, 密碼)`，`register` 的參數改為新欄位。

  `圖稿說明.md` 加一條說明。完成標準：四張圖與 specs、design 一致；Mermaid 可以正常輸出
- [x] 7.2 經使用者同意後更新工作手冊 `SAD_W2_…完整版.md`，並在修訂摘要加一列：
  - FR-01：信箱登入、註冊欄位、驗證先關閉。
  - FR-02：拿掉學制、加年級、年度 107～目前學年度、改學系時提醒抵免。
  - BR-08⑤：學士後由學系選單決定。
  - BR-09②③：註明目前關閉與原因。
  - T-11、T-18、T-19：步驟改用信箱；T-19 註明在驗證開啟時執行。

  完成標準：工作手冊與兩份 delta spec 一致

## 8. 整合驗證

- [x] 8.1 用 `safinal-api-verify`／`safinal-client-verify` 在瀏覽器走完整流程：
  - 未登入的頁首只有登入。
  - 從登入頁點「首次使用？註冊」，以臨時學號（例如 B1344998）註冊。
  - 導回登入頁並帶入信箱，用信箱登入，右上角顯示姓名。
  - 在基本資料改學系，出現確認視窗並看到抵免提醒。
  - 切換英文模式再看一次。

  驗證完刪除臨時帳號，確認資料庫回到原本的使用者數。完成標準：每個新情境都對照過畫面並截圖
- [x] 8.2 全部測試與建置。完成標準：`dotnet test SAFinal/SAFinal.Tests -c Release` 全部通過；`SAFinal/safinal.client` 的 `npm run build`、`npm run lint`、`npm run check:i18n` 通過；`openspec validate --all --strict` 通過（115-12-06：本 change 驗證通過；`--all` 唯一失敗的是另一個進行中的 change `restructure-university-common-requirements`，與本 change 無關）

## Workflow follow-up

- 使用者確認後以 `/opsx:archive` 封存，將兩份 delta 合併回 `openspec/specs/student-account`、`student-profile`。
