# Design

## Context

動機與範圍見 proposal.md。以下是影響做法的現況：

- 通識學分目前來自 `Enrollment`：學生自填課程並宣告 `DeclaredCategory.GeneralEd`，`CreditProgressCalculator` 只加總學分，沒有領域概念。
- 門檻定義寫在 `curriculum-im.json` 各版的 `thresholds`，種子程式寫入 `ThresholdRequirement`；學生紀錄 `StudentThresholdRecord` 一筆一個 `Value`，`OccurredOn` 必填。`ThresholdEvaluator` 只會「加總」或「有一筆就算」。
- 入學學年度在 `Student.AdmissionYear`。科目表版本經 BR-04 對照可能沿用他年版本，兩者不一定相同。
- 規定來源（取得日期 2026-11-17）：
  - 通識舊制：「113 學年度第二學期通識課程表」113.11.20，適用 112 學年度（含）後入學。
  - 通識新制：「114 學年度第一學期通識課程表」114.05.08，適用 114 學年度（含）後入學。
  - 英文門檻：規章 0670002（114.02.27 修正）。
  - 深耕：舊制時數由使用者提供（公共 4、服務學習 8、藝文藝術類與人文類各上限 8、合計 16）；新制為 60 分及格、四類各至少 1 次。
- 核對科目表發現的不一致：114、115 版 `general_ed.minCredits` 為 25，但 12 + 49 + 43 + 25 = 129，不等於畢業總學分 128。25 含管院共構抵免的 1 學分，該學分已算在管院共構必修。112、113 版的 28 已是扣除後的數字。

## Goals / Non-Goals

**Goals:**
- 規定參數（通識架構、課程清單、深耕與英檢標準）全部放在資料檔，規定改版時改資料不改程式。
- 一個學生的全校共同頁用一次 API 取得「規定＋課程清單＋已填內容＋判定結果」。
- 每筆修課或通識紀錄只落在一個類別，總學分不重複計算。

**Non-Goals:**
- 不做通識課程清單的後台維護介面。
- 不處理「核心每學期至多 2 門」「多元每學期至多 8 學分」這類選課限制，系統沒有學期資料。
- 不重新設計畢業進度頁的版面，只在通識與門檻區塊加子項。

## Decisions

### D1. 規則集依 `Student.AdmissionYear` 選擇，放在 `common-rules.json`
- 新增 `Data/Seed/common-rules.json`，內含 `ruleSets[]`，每組有 `key`、`admissionYearFrom`、`admissionYearTo`、`source`（文件名、版本日期、網址、`retrievedOn`）。本次建立兩組：`ge-112`（入學 ≤ 113）與 `ge-114`（入學 ≥ 114）。
- 每組規則集的內容：
  - `generalEd.groups[]`：`english`、`core`、`diverse`、`holistic`（只有 `ge-114`），各有 `minCredits`、領域清單與條件。
    - `core` 舊制：`domainMinCredits: 6`；新制：`minCredits: 9`、`domainMinCourses: 1`。
    - `diverse`：`minCredits` 11 或 9、`minDomains: 3`。
  - `generalEd.catalog[]`：`{ key, group, domain, name, credits, excludedDepartments[], note }`。舊制用 113.11.20 清單，新制用 114.05.08 清單。兩份清單的差異要照實建檔，例如「臺灣史」在舊制屬公民與社會探究，在新制屬藝術與人文思維。同名但不同備註的課（新制兩筆臺灣史）合併成一筆。
  - `generalEd.waivers[]`：`{ college: "管理學院", byCourseName: "人工智慧語言與產業應用", grants: { group: "diverse", domain: "運算思維", credits: 1 } }`。
  - `thresholds`：`physicalEd`（4 學期）、`shengeng`（`mode: "hours"` 或 `"score"` 與各項參數）、`englishTest`（各通過方式的 key、名稱、比較方式、標準、條款、是否需審核）。
- 依入學學年度而不是科目表版本選規則集，因為通識與深耕是全校規定，沿用版本時用科目表年度會選錯。
- 不採用的做法：把架構繼續放在各系 `curriculum-*.json` 的每個版本。全校規定會被複製到每個系所每個版本，改版時要改幾十處。

### D2. 兩張新表取代門檻兩張表
| 表 | 欄位 | 說明 |
|---|---|---|
| `GeneralEdRecord` | `Id`、`StudentId`、`Group`（core／diverse）、`Domain`（可空）、`CatalogKey`（可空）、`Name`、`Credits`、`Status`（InProgress／Passed／Waived）、`UpdatedAt` | 核心與多元的逐門紀錄。唯一索引（`StudentId`、`Name`）。`Domain` 為空只出現在轉移來的舊紀錄。 |
| `CommonItemState` | `StudentId`、`Key`、`Status`（可空）、`Value`（decimal，可空）、`DetailJson`（可空）、`UpdatedAt` | 每個學生每個項目一列，主鍵（`StudentId`、`Key`）。 |

- `CommonItemState.Key` 的固定值：
  - `english_a`、`english_b`、`english_rw`、`pe_1`～`pe_4`：只用 `Status`（Passed／Waived；沒有列代表未完成）。
  - `shengeng_hours`：`DetailJson = { publicAffairs, service, art, humanities }`。
  - `shengeng_score`：`Value` 為總分，`DetailJson = { publicAffairs, art, humanities, service }`（布林）。
  - `english_test`：`DetailJson = { method, score?, listening?, reading?, speaking?, writing?, passed? }`。
- 時數制與分數制用不同的 key，學生改入學學年度時兩邊的資料都留著，切回來不會遺失。
- `ThresholdRequirement`、`StudentThresholdRecord` 兩張表與 `curriculum-*.json` 的 `thresholds` 區塊移除。
- 不採用的做法：
  - 沿用 `StudentThresholdRecord` 加欄位。它是「多筆加總」模型，勾選式的單一狀態要靠「最後一筆為準」這類約定，容易出錯。
  - 通識課繼續存 `Enrollment`。`Enrollment` 需要學期且以課程加學期去重，也沒有領域與抵免狀態。

### D3. API
| 方法與路徑 | 用途 |
|---|---|
| `GET /api/common` | 回傳規則集名稱與來源、通識各群組的要求與課程清單（含對該生是否不得選修）、已登錄的通識紀錄、各項目狀態、每項判定結果 |
| `PUT /api/common/items/{key}` | 寫入一個項目的狀態，同一個 key 重複呼叫是覆寫 |
| `DELETE /api/common/items/{key}` | 清除一個項目 |
| `POST /api/common/courses` | 新增核心或多元課程：`{ catalogKey }` 或 `{ group, domain, name, credits }`，加 `status` |
| `PUT /api/common/courses/{id}` | 改狀態；領域未指定的舊紀錄可補領域 |
| `DELETE /api/common/courses/{id}` | 刪除 |

- 移除 `GET /api/thresholds/requirements` 與 `/api/threshold-records` 全部端點。
- `PUT /api/common/items/{key}` 依 key 驗證內容：
  - key 不屬於該生規則集（例如 114 入學寫 `shengeng_hours`）仍接受，但 `GET` 只回該生適用的那一種。
  - 數值小於 0 回「數值需為 0 以上」；總分大於 100 回「分數需介於 0 到 100」。
  - `english_test` 的 `method` 必須在規則檔內；培力英檢四項分數必填。
- `POST /api/enrollments` 的自填課程不再收 `category`，伺服器固定寫入 `OtherDept`；請求帶其他類別時回 400「自填課程只能是他系選修」。
- `GET /api/progress`：
  - 通識類別新增 `subItems[]`：`{ key, name, required, confirmed, inProgress, pending, state, notes[] }`。
  - 門檻段落每項新增 `items[]`：`{ name, current, target, unit, state, note }`，以及 `ruleVersion`。
- 所有端點沿用現有的個人資料隔離：只讀寫登入者自己的資料。

### D4. 通識計算
1. 取規則集（D1）與該生學院適用的 `waivers`。
2. 英文：`english_a`、`english_b`、`english_rw` 每個 Passed 或 Waived 計 2 學分。
3. 核心：`GeneralEdRecord` 依領域分組，只算 Passed 與 Waived。
   - 舊制：每個領域採計 `min(領域學分, 6)`，兩領域都滿 6 才完成。
   - 新制：採計 `min(合計, 9)`，另檢查兩領域各至少 1 門。
4. 多元：
   - 抵免成立的條件是修課紀錄中 `waivers.byCourseName` 那門課已通過。
   - `架構學分 = 已通過與已抵免的多元學分 + 抵免學分`，畫面以它對 `minCredits`（11 或 9）顯示。
   - `領域數 = 有學分的領域數`，抵免成立時加入運算思維。
   - `計入通識的學分 = min(已通過與已抵免的多元學分, minCredits − 該學院的抵免學分)`。管院學生是 10 或 8。抵免學分不論是否成立都從要求扣除，因為「人工智慧語言與產業應用」是管院必修，學分算在管院共構。
   - `Domain` 為空的紀錄不計學分與領域，列為待確認。
5. 全人（新制）：深耕判定為已完成時 1 學分。
6. 通識類別：
   - `要求 = 版本的 general_ed.minCredits`。
   - `已確認 = 各子項計入學分的總和`。
   - 子項要求合計（扣除抵免後）不等於版本要求時，類別為待確認。
   - 否則全部子項完成才是已完成。
- `CreditProgressCalculator` 不再把 `DeclaredCategory.GeneralEd` 的修課算進通識；轉移後也不會再有這種紀錄。

### D5. 門檻判定
- 體育：`pe_1`～`pe_4` 中 Passed 或 Waived 的個數，達 4 為已完成。
- 深耕時數制：`artCounted = min(art, 8) + min(humanities, 8)`；`publicAffairs ≥ 4`、`service ≥ 8`、`artCounted ≥ 16` 全部成立為已完成。
- 深耕分數制：`Value ≥ 60` 且四個布林都為真。
- 英檢：依 `method` 的比較方式判定。需審核的方式（`other_equivalent`、`campus_progress`、`sat_act`）一律待確認。旗標類方式（全民英檢中高級初試、英文工作坊）以 `passed` 判定。
- 沒有填任何內容的項目是未完成，不是待確認；待確認只用在規定或方式無法由系統判定的情形（BR-03③）。

### D6. 前端
- 新頁 `pages/CommonPage.tsx`，路由 `/common`；`/thresholds` 轉址到 `/common`。導覽列的「我的門檻紀錄」改名「全校共同」。
- 頁面分六區，每區標題列顯示進度與狀態徽章。狀態色沿用既有狀態色，不使用強調色 `#E39800`。
- 勾選式項目用三段選項（未完成／已通過／已抵免），點了就存，不需要另按儲存。
- 核心與多元用「領域分頁＋課程清單」：清單可以用關鍵字篩選，已登錄的課顯示為已選，不得選修的課置灰並顯示原因。清單下方是「清單沒有的課」自填表單。
- 深耕與英檢是小表單，有儲存與清除按鈕。
- `EnrollmentsPage.tsx` 的自填表單拿掉類別選單，加一行說明與前往全校共同頁的連結。
- 介面設計使用 `impeccable` skill；所有新字串要有中英文。

### D7. 114、115 版通識要求改為 24
- `curriculum-im.json` 的 114、115 版 `general_ed.minCredits` 改為 24，`ruleConfirmed` 改為 true，`notes` 補一句「25 學分含管院共構抵免之人工智慧概論 1 學分，扣除後為 24 學分」。
- 依據是畢業總學分 128 的等式（見 Context）。其他系所版本不動；它們的數字若與架構不合，D4 第 6 步會顯示待確認，不會誤判。

## Risks / Trade-offs

- [通識課程表每學期改版，清單會過時] → 清單附來源與取得日期並顯示在頁面；保留自填入口；改版時只換 `common-rules.json`。
- [112 以前入學的學生沒有對應的通識課程表] → `ge-112` 的 `admissionYearFrom` 不設下限，畫面顯示來源文件的適用範圍；系統目前只支援 112～115 入學。
- [不記錄學期，深耕藝文每學期認證上限無法檢查] → 頁面在深耕區註明「實際認證以服務學習中心紀錄為準」。
- [114、115 版通識要求由 25 改成 24 是依總學分推算，不是通識中心的明文] → 在 `notes` 寫明推算依據；交付時向系辦或通識中心確認。
- [英文三門課各 2 學分是由 6 學分三門課推得] → 參數放在規則檔，實作 1.2 時對照科目表，不符就改資料。
- [既有英文與深耕門檻紀錄無法轉移] → 這兩項原本都是待確認，沒有判定結果會消失；轉移前把筆數記到 migration 的輸出。
- [T-05、T-09 的操作方式改變，和學習單不一致] → 同一個變更內更新學習單（任務 6.2）。

## Migration Plan

1. EF Core migration 建立 `GeneralEdRecords`、`CommonItemStates`。
2. 資料轉移（寫在 migration 內）：
   - `Enrollment` 中自填且 `DeclaredCategory = GeneralEd`、狀態為已通過或修習中的紀錄，轉成 `GeneralEdRecord`（`Group = diverse`、`Domain = null`），並刪除原 `Enrollment`；未通過與尚未確認的直接刪除。
   - 每位學生 `physical_ed` 已完成的紀錄數 n（最多 4），寫入 `pe_1`～`pe_n` 為 Passed。
   - 英文與深耕的舊紀錄不轉移。
3. 移除 `StudentThresholdRecords`、`ThresholdRequirements`。
4. 種子程式改讀 `common-rules.json`，並能在既有資料庫上重跑。
5. 回滾：還原 migration 會重建兩張舊表但不含舊紀錄；部署前先備份資料庫檔。

## Open Questions

- 榮譽學程抵修是否需要專屬選項？目前以「已抵免」與自填涵蓋，之後有需求再另開變更。
