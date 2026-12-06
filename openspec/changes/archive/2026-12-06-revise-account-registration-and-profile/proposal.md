# Proposal

## Why

目前登入用學號、註冊只填學號與密碼，入學年度和系所要登入後再到基本資料補；頁首同時放「登入」「註冊」兩個按鈕，登入後右上角顯示學號。使用者希望：

- 帳號就是學校信箱，登入時輸入信箱。
- 註冊時一次填完姓名、學系、入學年度、目前年級。
- 拿掉只做大學部用不到的「學制」欄位。
- 改學系時提醒轉系與學分抵免。
- 右上角顯示姓名。

另外，系統還沒有可用的學校寄信服務，信箱驗證流程讓展示與測試都要多一步，因此這次先關閉信箱驗證。

## What Changes

- **BREAKING**：登入改用「學校信箱＋密碼」，信箱格式為 `學號@cgu.edu.tw`，大小寫不分。`POST /api/auth/login` 的請求欄位由 `studentNo` 改為 `email`。帳號不存在或密碼錯誤仍一律回「帳號或密碼錯誤」。
- 頁首未登入時只顯示「登入」按鈕。登入頁下方加「首次使用？註冊」連結到註冊頁。
- 註冊頁欄位：
  - 姓名（必填）。
  - 學號：沿用 BR-08 規則，輸入後自動帶入學系與入學年度。
  - 帳號（學校信箱）：由學號自動產生，唯讀。
  - 學系：預填後可改。改成與學號不同的學系時，註明「與學號系所不同（轉系）」。
  - 密碼、確認密碼。
  - 入學年度：下拉選單，107～目前學年度（今年為 115），依學號帶入。
  - 目前年級：下拉選單，大一～大七，依入學年度推算預填，可改。
- **BREAKING**：`POST /api/auth/register` 的請求改為 `{name, studentNo, department, program?, admissionYear, grade, password}`。
- 拿掉「學制」欄位，一律視為學士班。唯一例外是學士後護理：在學系選單中列成「學士後護理學系」，選了它就存成「護理學系＋學士後」，學生不用看到學制欄位。
- 新增學生屬性「目前年級」（1～7），基本資料可修改。
- 入學年度的可選範圍收斂為 107～目前學年度，註冊與基本資料一致。原本是 100～130 的輸入框。
- 基本資料頁顯示與註冊相同的欄位：姓名、學號（唯讀）、帳號（唯讀）、學系、入學年度、目前年級。該系有修讀方式或分組時，照舊另外選擇。
- 基本資料頁更改學系時跳出確認視窗：提醒這代表轉系，進度會改依新學系的科目表計算，並請學生到「修課紀錄」確認自己的學分抵免。取消時學系選單恢復原值。
- 登入後右上角的使用者選單顯示姓名，不顯示學號；舊帳號沒有姓名時退回顯示學號。
- **信箱驗證先關閉**：新增設定 `Auth:RequireEmailVerification`，預設 `false`。關閉時：
  - 註冊後帳號立即啟用，不寄驗證信，註冊完成後導向登入頁並帶入信箱。
  - 逾期待驗證帳號的清除排程不啟動。
  - 程式與 `/api/auth/verify`、`/api/auth/resend` 保留；設定改回 `true` 就恢復原流程，此時重寄改以信箱指定帳號。

## Capabilities

### New Capabilities

（無）

### Modified Capabilities

- `student-account`：
  - 修改：學號格式（註冊頁的提示方式）、依學號預填（加上預填年級、不預填學制）、學校信箱驗證（改為可關閉，預設關閉）、重寄驗證信（改用信箱）、逾期待驗證帳號清除（只在驗證開啟時）、登入（改用信箱）。
  - 新增：註冊欄位、頁首只有登入入口、頁首顯示姓名。
- `student-profile`：
  - 修改：「編輯基本資料」改成新欄位組合，拿掉學制，加入年級，入學年度改下拉 107～目前學年度；「轉系註記」加上更改學系時的確認視窗與抵免提醒；「系所選單資料」加上學士後護理的選項呈現。

## Impact

- 後端：
  - `Models/Entities.cs`：`Student` 加 `Grade`，需要一個 migration。
  - `Services/AccountService.cs`：註冊、登入、重寄、基本資料驗證。
  - `Controllers/AuthController.cs`：`RegisterRequest`、`LoginRequest`、`ResendRequest`。
  - `MeDto` 加 `email`、`grade`，`ProfileRequest` 加 `grade`。
  - `Program.cs`：驗證開關、清除排程。
  - `appsettings.json` 新增 `Auth:RequireEmailVerification`。
- 前端：
  - `LoginPage.tsx`、`RegisterPage.tsx`、`ProfilePage.tsx`。
  - `layout/AppShell.tsx`：頁首。
  - `api/types.ts`、`api/resources.ts`。
  - `i18n/zh-TW.ts`、`i18n/en.ts`。
  - 新增共用的入學年度、年級選項計算。
  - 學系選單抽成共用元件。
- 測試：
  - 新增 `AccountServiceTests`：註冊、登入、驗證開關、年級與年度範圍。
  - 調整 `ProfileServiceTests`。
- 文件：
  - `SAFinal/docs/ARCHITECTURE.md`：auth 與 profile 的 API 表格、Me 形狀。
  - UML：01 使用案例圖、02-1、02-9 活動圖、03 類別圖，以及 `圖稿說明.md`。
  - 工作手冊：FR-01、FR-02、BR-08⑤、BR-09②③，T-11、T-18、T-19 的步驟，加修訂摘要一列。
- 取捨：關閉驗證後，知道別人學號的人可以先註冊佔用。這正是 BR-09 當初要防的事，這次接受這個風險換取展示方便，並保留開關以便恢復。工作手冊需註明。
