# Design

## Context

- 帳號是 ASP.NET Identity 的 `Student`：`UserName`＝學號，`Email`＝`學號@{Auth:EmailDomain}`（`cgu.edu.tw`），系所、學制、入學年度等欄位直接在 `Student` 上。
- `AccountService` 負責註冊、登入、驗證與基本資料。學號解析集中在 `StudentNoParser`，系所代碼對照在 `StudentIdDeptCodes` 資料表。
- 學制資料：目前只有護理學系有「學士後」（`curriculum-nur.json`）。學號代碼 04 同時涵蓋護理學系與學士後護理。
- 前端的學號格式檢查只用 `/^B\d{7}$/`。系所代碼與 03 開頭的特例只在後端。
- 基本資料頁已經有「與學號系所不同（轉系）」的提示，也有可重用的 `ui/Dialog.tsx`（原生 `<dialog>`）。
- 帳號、基本資料目前沒有後端單元測試。只有 `ProfileServiceTests` 測 `UpdateProfileAsync`。

## Goals / Non-Goals

**Goals:**

- 學號解析、目前學年度只在後端算一次，前端透過 API 取得，不在兩邊各寫一份。
- 信箱驗證改成設定開關。關閉時行為等同「註冊即啟用」，開啟時完全回到現有流程，原有程式不刪。
- 既有帳號不需要人工處理就能繼續登入、使用。

**Non-Goals:**

- 不做忘記密碼、修改密碼、修改帳號（信箱）。
- 不做研究所學制。學士後只處理資料中已有的護理學系。
- 年級只是學生自填的屬性，這次不拿來判定任何進度或門檻。
- 不改轉系抵免本身的功能，只在改學系時提醒。

## Decisions

### 1. 學號預覽改由後端提供：`GET /api/auth/student-no-preview?studentNo=`

註冊頁輸入學號後（失焦或輸入滿 8 碼）呼叫這支 API，回傳下列內容：

- 合法時：`{ studentNo, email, department, program: "學士班", admissionYear }`
- 不合法時：`400` 並帶欄位錯誤「請輸入長庚大學部學號」

前端用回傳值帶入學系、帳號、入學年度，再用 Decision 2 的規則預填年級。

- **為什麼**：03 開頭看第 6 碼、代碼表在資料庫，前端要自己算就得複製解析規則與代碼表，兩份容易不一致。
- **不採用的做法**：把代碼表放進 `/api/meta/departments`，讓前端解析。這樣 BR-08 的規則會有兩份實作。
- **隱私**：這支 API 不回答學號是否已註冊，避免被拿來探測帳號。是否已註冊仍只在送出註冊時以 409 告知，與現況相同。

### 2. 目前學年度與選項範圍：`GET /api/meta/admission-options`

- 回傳 `{ currentYear, minYear: 107, maxYear: currentYear, minGrade: 1, maxGrade: 7 }`。
- `currentYear` 由後端以 `TimeProvider` 計算：民國年＝西元年－1911，8 月 1 日以前再減 1。2026-12 是 115。
- 後端的註冊與基本資料驗證共用同一個計算（`AcademicYear` 小工具）。
- 年級預填公式 `clamp(currentYear − admissionYear + 1, 1, 7)` 放在前端共用函式 `suggestGrade`。它只影響預填，送出時後端只檢查 1～7。
- **為什麼上限用目前學年度、不寫死 115**：使用者給的範圍是 107～115，今天剛好就是 107～目前學年度。寫死的話明年 8 月新生就選不到年度，年級也會推錯。
- **下限 107 寫死**：107 入學到 115 已是第 9 年，再往前沒有在學生。

### 3. 登入以信箱解析出學號再找帳號

`AuthenticateAsync(email, password)` 的流程：

1. 把信箱拆成本地部分與網域。
2. 網域須等於 `Auth:EmailDomain`（不分大小寫），本地部分須通過 `StudentNoParser` 的格式檢查。
3. 用學號 `FindByNameAsync` 找帳號。

格式不合與帳號不存在都回 401「帳號或密碼錯誤」。

- **不採用的做法**：`FindByEmailAsync`。行為上差不多，但用學號找帳號，就不必依賴舊帳號的 `NormalizedEmail` 一定正確，網域設定改變時也比較好處理。
- 只輸入學號、不帶網域時，視為格式錯誤，回「帳號或密碼錯誤」。使用者明確要求登入用信箱。

### 4. 信箱驗證開關：`Auth:RequireEmailVerification`（預設 `false`）

開關關閉時：

- `RegisterAsync`：`EmailConfirmed = true`、`VerificationDeadline = null`、不呼叫 `SendVerificationAsync`。
- `AuthenticateAsync` 不檢查 `EmailConfirmed`。開關打開期間建立、尚未驗證的舊帳號，關閉後也能登入。
- `PendingAccountCleanupService` 每輪先讀設定，關閉就跳過。

其他：

- `RegisterResult` 加 `verificationRequired`。前端依它決定兩件事：顯示原本的「請到學校信箱收信」完成頁，或直接導向登入頁，並以 router state 帶入 `email` 與「註冊完成，請登入」提示。
- 重寄的請求改為 `{ email }`，解析方式同 Decision 3。開關關閉時登入不會回 403，所以登入頁的重寄按鈕自然不會出現，不需要另外判斷。
- **不採用的做法**：直接刪掉驗證程式。使用者說的是「先跳過」，之後有學校寄信服務時應該能一行設定改回來。
- 測試：既有與新增的驗證情境（T-19）在測試中把開關設為 `true`。

### 5. 年級存在 `Student.Grade`（`int?`）

- 新增 migration `AddStudentGrade`，欄位可為 null，讓舊帳號免回填。
- `MeDto` 加 `email`、`grade`，`ProfileRequest` 加 `grade`。
- 註冊與基本資料儲存時，`grade` 必填且須為 1～7。
- 舊帳號 `grade` 為 null 時，基本資料頁用 `suggestGrade` 預填，學生按儲存後才寫入。

### 6. 學制不再是欄位，改成學系選單的「學系＋學制」組合值

- 前端把 `/api/meta/departments` 的每個系所展開成選項：
  - 學士班：值為 `department`，名稱照舊。
  - 其他學制（目前只有學士後）：值為 `department|program`，名稱用 i18n `profile.deptWithProgram`，例如「學士後護理學系」／「Post-baccalaureate {dept}」，排在同一學院底下、原學系的後面。
- 送出時拆回 `department` 與 `program`，後端 API 形狀不變（`program` 仍為選填，預設學士班），驗證邏輯也不變。
- 選單抽成共用元件 `DepartmentSelect`，註冊頁與基本資料頁共用。
- **不採用的做法**：後端新增一個「學士後護理學系」系所。這會讓科目表、代碼表、轉系判定多出一個並不存在的系所，影響面大很多。

### 7. 改學系的確認視窗只在基本資料頁

- 比較的對象是「已儲存的學系＋學制組合值」，不是上一次選單的值。所以改回原本的值時不跳視窗。
- 選單 `onChange` 先把新值暫存並開啟 `Dialog`：
  - 確認：套用新值，並清空修讀方式與分組（與現行 `onDeptChange` 相同）。
  - 取消或按 Esc：不改值。
- 視窗文字：「要轉到 {新學系} 嗎？儲存後，畢業進度會改依 {新學系} 的科目表計算；原本系上修過的課會變成未分類，請記得到「修課紀錄」確認自己的學分抵免。」內附「修課紀錄」連結。
- 註冊頁不跳視窗。註冊時還沒有修課紀錄，只顯示「與學號系所不同（轉系）」提示。

### 8. 頁首

- 未登入時，`AppShell` 只留「登入」按鈕。
- 使用者按鈕與手機選單上的標籤改顯示 `user.name ?? user.studentNo`。
- 姓名可能比學號長，按鈕加 `max-width` 與文字省略，完整姓名放在 `title`。

## Risks / Trade-offs

- [關閉驗證後學號可被冒用註冊，BR-09 的保護失效] → 開關預設關閉是使用者的決定。工作手冊 BR-09 註明「目前版本關閉，待學校寄信服務」，並保留 409「此學號已註冊」。被冒用時，本人可請管理者刪除帳號。
- [**BREAKING** 登入與註冊 API 形狀改變] → 前後端同一個 change 一起改，`ARCHITECTURE.md` 同步更新。沒有其他用戶端。
- [瀏覽器時鐘與伺服器的學年度不一致] → 前端不自己算學年度，一律用 `admission-options` 的 `currentYear`。
- [既有帳號的入學年度在 107 以下或大於目前學年度] → 目前資料庫只有 3 個測試帳號，年度都在範圍內。基本資料頁遇到範圍外的已存年度時，在選單多列一個「（已存）○○○」選項，讓學生看得到原值，但儲存前必須改成範圍內的年度。
- [姓名改為必填，舊帳號沒有姓名] → 不強迫補填。頁首退回顯示學號，等學生下次儲存基本資料時才要求填寫。
- [學士後護理的選項名稱是組出來的] → 目前只有一種學士後學制，組合結果已逐字核對。若將來新增其他學制，再改由後端提供顯示名稱。

## Migration Plan

1. 加 migration `AddStudentGrade`，在開發資料庫執行 `dotnet ef database update`。啟動時本來就會自動 Migrate。
2. `appsettings.json` 加 `"RequireEmailVerification": false`。
3. 回復方式：設定改回 `true` 就恢復驗證流程；`Grade` 欄位可留著不用，不影響其他功能。
