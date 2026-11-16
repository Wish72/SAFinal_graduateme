# Design

## Context

- 門檻定義目前寫在 `Data/Seed/curriculum-im.json` 各科目表版本（112～115）的 `thresholds`，種子程式把它寫進 `ThresholdRequirement`。
  - 每列只有單一 `TargetValue`、`Kind`（Hours／Count／Score／Flag）。
  - 學生紀錄 `StudentThresholdRecord` 只有一個 `Value`。
- `ThresholdEvaluator` 是單一的通用演算法（ARCHITECTURE 3.5）：加總或「有一筆就算」。這套演算法表達不了下列規則：
  - 英檢「多種方式擇一、各自標準」。
  - 深耕「分類目標、每場上限、每學期累計上限、依角色計分」。
- 學生的入學學年度存在 `Student.AdmissionYear`（民國年）。科目表版本經 BR-04 對照，可能沿用他年版本，所以兩者不一定相同。
- 規定來源（取得日期 2026-11-16）：
  - 英文：0670002 PDF（114.02.27 修正）。
  - 深耕新制：「深耕學園課程介紹（115.2.23）」簡報、「(1150831)」PDF、學務處「114 學年度(含)後入學生修課須知」網頁。
  - 深耕舊制：「深耕學園課程 Q&A（適用 113 學年度前入學生，115.6.11 更新）」。

## Goals / Non-Goals

**Goals:**
- 規則參數（英檢標準、深耕目標與計分表）放在資料檔。規定改版時改資料，不改程式。
- 通用判定維持原行為，體育等項目不受影響。
- 判定結果可解釋：每個子項目都要回報目前值、目標與註記。

**Non-Goals:**
- 不串接校務系統或語文中心的登錄資料。學生仍是自行登錄紀錄。
- 不處理系定抵免與轉學生換算的自動判斷。
- 不把「深耕學園-公共參與及自我提升」1 學分算進通識學分。見 Open Questions。

## Decisions

### D1. 門檻加上「規則類型」，參數放在獨立規則檔
- `ThresholdRequirement` 新增兩個欄位：
  - `RuleType`：`generic`、`english`、`shengeng`。
  - `RuleSetKey`：指向規則檔的哪一組參數。
- 新增 `Data/Seed/threshold-rules.json`，內容包括：
  - `english-0670002`：各通過方式的 key、名稱、比較方式、標準、條款引用。
  - `shengeng-hours`：適用 ≤ 113，四類目標與來源。
  - `shengeng-score`：適用 ≥ 114，四類計分、服務學習計分表、心得 0～4、及格 60、來源。
  - 藝文每學期上限參數：首學期 4 小時、每學期加 2 小時、每類 8 小時。
- `ThresholdEvaluator` 依 `RuleType` 分派給 `GenericThresholdRule`（現有邏輯）、`EnglishThresholdRule`、`ShengengThresholdRule`。
- 不採用的做法：
  - 把參數寫死在 C#：改版時要重新編譯，也無法在 ARCHITECTURE 中以資料呈現。
  - 把每個子項目拆成獨立的 `ThresholdRequirement` 列：「四類都達標才完成」「總分 60 且四類各一次」這類跨子項目的條件無處可放，進度頁也會冒出一堆門檻列。

### D2. 深耕規則版本依 `Student.AdmissionYear` 決定，不依科目表版本
- 深耕是全校規定，以「入學學年度」為界；科目表版本可能被沿用（BR-04），用它判斷會出錯。
- 每個科目表版本都只建一列 `shengeng` 門檻。評估時傳入學生的入學學年度：≤ 113 用 `shengeng-hours`，≥ 114 用 `shengeng-score`。
- 判定依據會寫出所用版本。
- 原本的 `service_learning` key 改名為 `shengeng`，避免和「服務學習」子類別混淆。種子程式依 key 對應既有列並更新，不新增重複列。

### D3. 紀錄欄位擴充
`StudentThresholdRecord` 新增下列欄位：

| 欄位 | 型別 | 用途 |
|---|---|---|
| `SubItem` | string?，規則檔中的 key | 英檢通過方式，或深耕類別／服務活動類型 |
| `Term` | string?，格式 `YYY-S` | 計算第幾學期，套用每學期上限 |
| `Role` | string?，`leader`／`member` | 服務學習角色 |
| `DetailJson` | string? | 培力英檢四項分數 `{listening, reading, speaking, writing}`、服務隊天數 `{days}` 等少數多值輸入 |

- `Value` 沿用：英檢分數，或深耕單場時數；心得、結算成績記分數。
- 一筆紀錄＝一場活動或一次考試。每場上限、每場 7 分都以「筆」為單位計算。
- 驗證放在 `ThresholdRecordService`：
  - 該門檻有子項目時，`SubItem` 必填，且必須在規則檔中。
  - 深耕紀錄 `Term` 必填。
  - 培力英檢四項分數必填，且皆 ≥ 0。
  - 錯誤訊息見 spec。
- 不採用的做法：全部欄位都塞進 JSON。這樣無法用 SQL 篩選，API 也不易驗證。只把少數多值欄位放進 `DetailJson`。

### D4. 學期序與每學期上限
- 學期序 = `(學年 − 入學學年) × 2 + 學期`。114 入學的 114-1 是第 1 學期；暑期學期 `YYY-3` 併入該學年下學期。
- 藝術、人文紀錄依（學期、日期）排序後逐筆累加，規則如下：
  - 兩類合計的累計上限 = `min(4 + 2 × (序 − 1), 16)`。
  - 每類另受 8 小時上限。
  - 超出的紀錄標記 `capped`，不計入，註記「超過當學期認證上限」。
- 這個上限同時適用時數制與分數制，兩份來源都有相同的累計說明。

### D5. 判定結果形狀
- `ThresholdProgress` 新增兩個欄位：
  - `RuleVersion`：例如「深耕分數制（114 學年度起入學）」。
  - `Items[]`：每項為 `{ key, name, current, target, unit, state, note }`。
- 時數制回報四類時數；分數制回報四類得分與參加次數，以及總分。
- 英文門檻回報「最接近達標的一筆」：差多少，或被哪個單項卡住。
- 既有欄位 `State`、`Basis`、`Detail`、`Shortfall` 維持原意。分數制的 `Shortfall` 是尚缺分數，`Unit` 為「分」。
- 結算成績與認證紀錄：
  - 分數制下，有 `final_score` 紀錄時，直接以該成績判定（≥ 60 為已完成）。
  - 時數制下，有 `certified`（服務學習中心認證通過／全人護照）紀錄時，判定為已完成。
  - 兩種情形的明細仍會列出，供參考。

### D6. 英文判定細節
- 「已完成」需要該筆 `Status=Completed`，且依規則檔比較成立。
  - 一般方式比較 `Value ≥ 標準`。
  - 全民英檢中高級初試、英文工作坊屬於旗標類，有紀錄即成立。
  - 培力英檢檢查總分與單項分數。
- 需審核的方式只會讓狀態成為「待確認」，前提是沒有其他達標紀錄：
  - `other_equivalent`（其他同等級國際英檢）。
  - `campus_progress`（校內英檢進步通過）。
  - `sat_act`（母語為英語者）。
- 達標時一律附註第三條：須持成績單正本到語文中心登錄。系統不追蹤是否已登錄，避免增加學生負擔。

### D7. 原始資料留存
- 下載的檔案放在 `資料來源/畢業門檻/`：英文辦法 PDF、深耕簡報、深耕 PDF、深耕 Q&A PDF，以及一份 `README.md`，寫明來源網址與取得日期。
- `threshold-rules.json` 每組參數的 `source` 欄記錄文件名稱、版本日期與網址，前端「判定依據」直接顯示。

## Risks / Trade-offs

- [規定頻繁改版，例如深耕 Q&A 115.6.11 才更新] → 每組參數帶 `retrievedOn` 與版本日期，畫面顯示「規定取得日期」。改版時只改 JSON 與測試。
- [每學期上限的解讀：「兩類合計」或「每類各自」累計] → 依簡報原文「之後每學期增加選課上限 2 小時，至各修畢 8 小時(合計16小時)」，解讀為兩類合計累計上限，加上每類 8 小時上限。參數化（`combined: true`）後可調整，並在 Open Questions 註記待服務學習中心確認。
- [服務學習計分需要學生自行判斷活動類型與角色，可能選錯] → 表單附上各類型的說明與例子。學生登錄服務學習中心結算的成績時，以結算成績為準（D5）。
- [T-05 原本的前提（英文規則未確認）消失] → T-05 改用「其他同等級英檢」情境，驗證 BR-03③ 的行為不變。學習單 T-05 的文字需要同步更新。
- [既有深耕紀錄沒有 `SubItem`／`Term`] → 這些舊紀錄判定為待確認，原因寫「有 N 筆紀錄未選類別或學期，請補填」，不靜默丟棄。

## Migration Plan

1. 新增 EF Core migration：
   - `ThresholdRequirements` 加 `RuleType`（預設 `generic`）與 `RuleSetKey`。
   - `StudentThresholdRecords` 加 `SubItem`、`Term`、`Role`、`DetailJson`，全部可空。
2. 種子資料：
   - 更新各版 `english` 與 `shengeng` 列。依 key 對應既有列，`service_learning` 改名 `shengeng`。
   - 種子程式要能在既有資料庫上重跑（upsert）。
3. 回滾：移除 migration 即可。新增欄位都可空，舊程式讀取時會忽略。

## Open Questions

- 114 學年度起「深耕學園-公共參與及自我提升」1 學分是否計入科目表的通識 25 學分？這屬於學分採計（credit-progress），不影響本變更的門檻判定，可以之後向通識中心確認後另開變更。
- 每學期藝文上限是兩類合計還是各自計算？目前先採兩類合計（見 Risks），規則已參數化，確認後只需改資料。
