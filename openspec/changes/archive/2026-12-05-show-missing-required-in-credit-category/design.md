# Design

## Context

- `GET /api/progress` 回傳 `credits.categories[]`（`key` 為 `college_required`、`dept_required`、`dept_elective`、`general_ed`）與 `required[]`（每門必修有 `category`、`state`、`note`、`listedTerm`）。`required[].category` 與學分類別的 `key` 用同一組代碼。
- `ProgressPage` 分別把 `data.credits` 交給 `CreditsSection`，把 `data.required` 交給 `RequiredSection`。`CreditsSection` 目前看不到必修檢核結果。
- 必修檢核的狀態只有 `done`、`not_done`、`pending`；修習中與未通過都是 `not_done`，差別寫在 `note`（「修習中」「未通過，需要重修」）。擇一必修在檢核中只列一門，學期分組也已在後端處理。

## Goals / Non-Goals

**Goals:**
- 必修類別展開後，直接看到這一類還有哪幾門課沒有取得學分。
- 與下方必修進度表的判斷完全一致。

**Non-Goals:**
- 不為選修、通識推薦或列出「可修的課」。
- 不改後端計算、API 形狀或資料庫。
- 不改下方「必修進度」表，也不移除它的「只看未完成」切換。

## Decisions

### D1：在前端依類別代碼篩選必修檢核結果
`ProgressPage` 把 `data.required` 一併傳給 `CreditsSection`；`Category` 元件在 `c.key` 是 `college_required` 或 `dept_required` 時，從 `required` 篩出 `category === c.key` 且 `state` 不是 `done` 的項目（`not_done` 與 `pending`），合成一份清單。
- 替代方案：後端在 `CategoryProgress` 加一個 `missingCourses` 欄位。資料已經在同一個回應裡，再加欄位會讓同一份判斷出現兩份，所以不採用。
- 判斷是否為必修類別用固定的兩個 key，不從名稱判斷；學院共構必修的名稱各系不同（例如「管院共構必修」）。

### D2：呈現方式沿用 `Items` 的清單樣式
- 只有一份「尚未取得學分的必修」清單。修習中、未通過、待確認不分組，因為對學生來說都是「這門還沒拿到學分」；差別用每門後面的次要說明（`note`）交代。曾考慮分成「尚未完成」與「待確認」兩份清單，但類別內已有採計、不採計、待確認等分組，再多兩組會太雜，所以不採用。
- 清單放在類別內容最前面，因為學生打開必修類別最想知道的是缺哪幾門；之後才是原本的採計、不採計、待確認的課。
- 每門顯示課名（`courseLabel`，英文模式顯示英文課名）、`credits.itemMeta` 類似的學分與建議學期（沒有建議學期時只顯示學分），並附上 `note`（修習中、未通過需要重修、修課狀態尚未確認），沿用 `pr-items-reason` 的次要文字樣式。
- 課名不連結：未完成的課沒有修課紀錄可以連；需要新增紀錄時從修課紀錄頁操作。
- 全部完成時顯示一句「這一類的必修都已完成」，用次要文字，不用強調色。
- 狀態色沿用既有 `StatusBadge`／次要文字；不得改用強調色 `#E39800`。

### D3：與「尚缺學分」的關係
類別的「尚缺學分」來自學分要求，清單來自逐門必修，兩者可能不完全相等（例如修習中的課不算已確認學分，版本規則未確認時整類為待確認）。介面不把兩者加總或互相換算，只並列呈現。

### D4：`progress.required` 為 null 時
沒有適用版本或必修檢核沒有資料時，不顯示必修清單，也不顯示「都已完成」，維持現在的樣子。

### D5：UML 與文件
- 這次沒有新增類別、狀態或流程：學分進度與必修檢核原本就在同一次查詢中產生（04 循序圖、02-3、02-4），只是在畫面上把必修檢核的結果放到對應的學分類別裡。因此不改圖，只在 `UML圖/圖稿說明.md` 記錄一致性檢查結果。
- 工作手冊 FR-05 在使用者同意後補一句；不新增驗收測試，以 credit-progress 的情境與既有 T-03、T-04 涵蓋。

## Risks / Trade-offs

- [學院共構必修以外的必修類別] 目前只有兩個必修 key；之後如果新增其他必修類別，需要把新 key 加進 D1 的判斷。→ 把兩個 key 集中成一個常數。
- [清單太長] 剛入學的學生系必修可能有二十多門未完成，類別展開後變長。→ 清單放在可收合的 `details` 內，預設不展開（除非類別本來就有子項目而預設展開）。
