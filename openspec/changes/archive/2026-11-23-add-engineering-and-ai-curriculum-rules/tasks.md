# Tasks

## 1. 選修限制條件模型（資料表與規則檔）

- [x] 1.1 擴充實體與 migration（design 決策 2）：
  - `CreditSubRequirement` 改為 `Name`、`Domains`、`Pick`、`MinCredits?`、`MinCourses?`、`Caps`、`SortOrder`，唯一索引改為 `(CreditRequirementId, Name)`。
  - `CourseCreditRule` 新增 `Tags` 與 `CountsAsOtherDept`。
  - 以 Release 建置產生 migration，`Up` 用 SQL 把既有 `Domain` 轉成 `Name="<領域>至少"`、`Domains=[領域]`、`Pick=1` 再刪欄，`Down` 反向。
  - 驗證：檢查 migration 內容只動這兩張表；`dotnet test` 全數通過，醫管子條件測試不變。
- [x] 1.2 擴充 `CurriculumRuleFile`：
  - `collegeElectivesCountAs`（預設 `pending`）、`electives[].tags`。
  - `subRequirements` 的 `name`、`domains`、`pick`、`minCourses`、`caps`，舊寫法 `{domain, minCredits}` 照常解析。
  - 驗證：新增解析測試涵蓋新舊兩種寫法。
- [x] 1.3 擴充 `CurriculumRuleValidator`（curriculum-rules「載入前檢查學分自洽」）：
  - 引用的領域或標記須出現在同版本 `electives` 的 `domain`／`tags`。
  - `pick` ≤ 領域數；領域任選至少 `pick` 個領域的課程學分合計 ≥ `minCredits`，且 `pick × minCredits` ≤ `inDeptMinCredits`。
  - 門數條件扣除計入上限後的門數 ≥ `minCourses`；`minCredits` 與 `minCourses` 至少一項。
  - 同版本同名不同學分的選修報錯。
  - 驗證：`CurriculumRuleValidatorTests` 每種錯誤一個案例，含 spec 的「門數條件不可能達成」「領域任選學分超過本系下限」。
- [x] 1.4 `DbSeeder`：
  - 建立新欄位的子條件。
  - 同版本同名同學分的重複選修合併為一筆並併入 `tags`。
  - `collegeElectivesCountAs = otherDept` 時，學院共構選修建為已確認、`CountsAsOtherDept = true`、`Domain = "工學院共構選修"` 的系選修規則。
  - 驗證：`SeederTests` 涵蓋子條件新欄位、重複選修合併、學院共構列入他系、未核對重匯時一併刪除重建。
- [x] 1.5 更新 `SAFinal/docs/ARCHITECTURE.md`：
  - §2.2 規則檔欄位：`collegeElectivesCountAs`、`tags`、`subRequirements` 三種寫法、自洽檢查新規則。
  - 資料模型：`CreditSubRequirement` 新欄位、`CourseCreditRule.Tags`／`CountsAsOtherDept`。
  - 驗證：文件中不再出現「子條件只支援某選修領域至少 X 學分」的舊說法。

## 2. 限制條件判定與學院共構列入他系（credit-progress）

- [x] 2.1 `CurriculumResolver` 的課程分類帶出 `Tags` 與 `CountsAsOtherDept`；`CreditProgressCalculator.Classify` 對 `CountsAsOtherDept` 的課回傳 `SlotKind.OtherDept`。
  - 驗證：測試「學院共構與他系共用上限」（化材上限 3：學院共構 2＋他系 3 → 承認 3／3、超過 2 學分不採計），以及「管院共構維持原規則」（工設平台策略仍待確認）。
- [x] 2.2 實作 design 決策 3 的三種條件判定：
  - 單一領域：key、名稱、學分與現狀相同。
  - 領域任選：多領域課程枚舉分配，超過 4096 種改用貪婪法；key `pick:<名稱>`，`confirmed`＝達標領域數。
  - 門數與計入上限：key `count:<名稱>`。
  - 中英備註：各領域學分、還缺什麼、計入上限。
  - 類別完成需所有條件達成。
  - 驗證：以測試規則檔涵蓋 spec 的「領域任選達成／未達」「多領域課程只算一次」「門數條件與計入上限」「三選一未修」、修習中與他系不計入、超過枚舉上限時不多算；既有醫管「子條件達成／未達／修習中」測試照常通過。
- [x] 2.3 `DataLabelsEn` 補條件相關的固定英文字句（例如 "needs n more domain(s) with at least X credits"）。
  - 驗證：`LocalizationTests` 通過。
- [x] 2.4 更新 `SAFinal/docs/ARCHITECTURE.md`：
  - §3.3 加入三種條件的判定、多領域分配規則、學院共構列入他系。
  - `sub[]` 說明加上 `pick:<名稱>`、`count:<名稱>` 及 `confirmed`／`required` 的意義。
  - 驗證：文件範例與實際回應欄位一致。

## 3. 轉錄準備

- [x] 3.1 把掃描檔轉成 200 dpi 圖片存於 scratchpad：電機 112～114、電子 112～113；其餘 21 份也轉圖供對照。
  - 更新暫存區的 `轉錄共同說明.md`，加入：
    - `tags`、三種限制條件寫法、`collegeElectivesCountAs`。
    - 體育、全民國防、深耕學園不列入必修。
    - 學院共構列入他系。
    - 「本系共同」區塊的處理。
    - 依影像轉錄的標註方式。
  - 驗證：圖片數與頁數相符。

## 4. 電機工程學系 112～115（curriculum-ee.json）

- [x] 4.1 整理四個版本：
  - 112～114 以影像為準。
  - 「＋」選修實驗課標 `＋實驗課`，專題研究(1)(2)、嵌入式系統設計與實作標 `實驗課（專題類）`。
  - 門數條件至少 4 門、專題類上限 1 門。
  - 他系上限、碩士班認列寫入 `notes`。
  - 全部 `rulesConfirmed: false`。
  - 驗證：自洽檢查測試通過。
- [x] 4.2 `DataLabelsEn` 補電機的英文對照，`LocalizationTests` 通過；新增行為測試「電機實驗課建為門數條件」與「門數條件與計入上限」（以實際規則檔，版本標為已核對）。
- [x] 4.3 在 `資料來源/長庚大學各系必選修科目表/工學院/規則核對紀錄.md` 建立核對紀錄。每份一節，內容包括整理者、整理日期、依影像轉錄與否、疑點、限制條件如何建置、只列備註的規定，核對者與日期空白待填。填入電機四份。

## 5. 電子工程學系 112～113（curriculum-ele.json）

- [x] 5.1 整理兩個版本（以影像為準）：
  - 四大領域任選二各 9 學分。
  - 選修實驗課至少 1 門。
  - 學院共構列入他系。
  - 暑期學制差異、電機課認列、企業實習上限寫入 `notes`；企業實習學分超過 6 時依 design 決策 5 把系選修列為待確認。
  - 驗證：自洽檢查測試通過。
- [x] 5.2 `DataLabelsEn` 補電子的英文對照；新增行為測試「電子系沿用年度」（115 套用 113）與「電子系暑期學制」（備註）。
  - 驗證：全部通過。
- [x] 5.3 在工學院核對紀錄填入電子兩份，並註明 114、115 沿用 113。

## 6. 機械工程學系 112～114（curriculum-me.json）

- [x] 6.1 整理三個版本：
  - 領域專業選修依各領域標 `domain`。
  - 未寫明歸屬的選修區塊依 design 決策 5 列為待確認（科目表上沒有「本系共同」區塊，112 版只標「選修」的區塊列待確認）。
  - 學院共構列入他系。
  - 搭配修課、擋修、雙聯學制、進階課程寫入 `notes`。
  - 驗證：自洽檢查測試通過。
- [x] 6.2 `DataLabelsEn` 補機械的英文對照；新增行為測試：機械 115 套用 114、112 版只標「選修」的課程為待確認、學院共構計入他系上限。
  - 驗證：全部通過。
- [x] 6.3 在工學院核對紀錄填入機械三份，並註明 115 沿用 114。

## 7. 資訊工程學系 112～115（curriculum-csie.json）

- [x] 7.1 整理四個版本：
  - 四大領域任選二各 12 學分。
  - 多領域課程以 `tags` 標記。
  - 學院共構（英語口說與報告等）列入他系。
  - 人工智慧系課程認列、碩士班認列、軟硬體專題抵修寫入 `notes`。
  - 驗證：自洽檢查測試通過。
- [x] 7.2 `DataLabelsEn` 補資工的英文對照；新增行為測試（以實際規則檔）：
  - 「工學院學生看得到本系課程」。
  - 「資工四選二建為領域任選」。
  - 「資工學生修學院共構英語課」（9／9、超過 1 學分不採計）。
  - 「跨系認列只列備註」。
  - 驗證：全部通過。
- [x] 7.3 在工學院核對紀錄填入資工四份。

## 8. 化工與材料工程學系 112～115（curriculum-cme.json）

- [x] 8.1 整理四個全系表版本：
  - 三大領域標 `domain`。
  - 系選修 `ruleConfirmed: false`，`pendingReason` 寫明兩組的分組選修條件。
  - 學院共構列入他系。
  - 碩士班認列、卓越畢業生進階課程寫入 `notes`。
  - 114 分組表不建規則。
  - 驗證：自洽檢查測試通過。
- [x] 8.2 `DataLabelsEn` 補化材的英文對照；新增行為測試：
  - 「化材系選修待確認」（已確認 21、尚缺 0）。
  - 化材 114 選了分組的學生仍看到「分組科目表的規則尚未建置」。
  - 驗證：全部通過。
- [x] 8.3 在工學院核對紀錄填入化材四份，並註明 114 分組表未建。

## 9. 生物醫學工程學系 112～115（curriculum-bme.json）

- [x] 9.1 整理四個版本：
  - 二大領域任選一至少 21 學分。
  - 多領域課程以 `tags` 標記。
  - 必選三選一建為門數條件至少 1 門。
  - 學院共構列入他系。
  - 碩士班認列寫入 `notes`。
  - 驗證：自洽檢查測試通過。
- [x] 9.2 `DataLabelsEn` 補醫工的英文對照；新增行為測試：
  - 醫工 115 單一領域 21 學分且三選一已修時系選修已完成。
  - 三選一未修時未完成。
  - 驗證：全部通過。
- [x] 9.3 在工學院核對紀錄填入醫工四份。

## 10. 人工智慧學系 112～115（curriculum-ai.json）

- [x] 10.1 整理四個版本：
  - 普物／有機／普生三選一建為門數條件至少 1 門。
  - 他系上限 10。
  - 資工課程認列、碩士班認列、修課學分上下限寫入 `notes`。
  - 通識依「AI程式語言」抵免後的學分。
  - 驗證：自洽檢查測試通過。
- [x] 10.2 `DataLabelsEn` 補人工智慧的英文對照；新增行為測試「三選一未修」（以實際規則檔，版本標為已核對）。
  - 驗證：全部通過。
- [x] 10.3 在 `資料來源/長庚大學各系必選修科目表/智慧運算學院/規則核對紀錄.md` 建立核對紀錄，填入人工智慧四份。

## 11. 範圍與 UML 同步

- [x] 11.1 更新「規則範圍」測試：匯入實際 `Data/Seed/` 後，12 個系有學分要求，醫學院各系（例如護理學系）沒有。
  - 驗證：測試通過（curriculum-rules「範圍外的系所不變」）；建置後確認 `bin/Debug/net8.0/Data/Seed/` 含 7 個新檔。
- [x] 11.2 依 design 決策 7 修改類別圖 03 與活動圖 02-3，更新 `diagrams.json` 的圖頂說明；以 `UML圖/製圖工具/render.mjs` 重新輸出 PNG／SVG。
  - 驗證：打開圖檔確認文字未重疊、版面未跑掉。
- [x] 11.3 更新 `UML圖/圖稿說明.md` 的整理範圍與更新紀錄，並檢查活動圖 02-3、02-4 與本 change 規格一致。
  - 驗證：檢查結果寫進更新紀錄。

## 12. 整合驗證

- [x] 12.1 執行 `dotnet test SAFinal/SAFinal.Tests` 全數通過；在 `SAFinal/safinal.client` 執行 `npm run build` 與 `npm run lint` 無錯誤。
- [x] 12.2 以開發資料庫啟動系統，確認：
  - 啟動紀錄有 7 系規則匯入完成，管院五系照常，無自洽錯誤；migration 已套用，醫管子條件仍在。
  - 用資工 115 測試帳號在瀏覽器檢查：新增課程清單依類別與領域分組並列出學院共構選修；學分進度的系選修顯示「四大領域任選二」項目；英文介面文字正確。
  - 截圖留存。

## Workflow follow-up

- 第二位組員依兩份核對紀錄逐份對照原始 PDF 核對 26 份規則，修正後填寫 `rulesConfirmed`、`reviewedBy`、`reviewedOn` 並重啟確認（BR-05③）。掃描檔五份優先核對。
- 實作與驗證完成後以 `/opsx:archive` 封存，確認 `curriculum-rules` 與 `credit-progress` 合併正確（含 RENAMED「類別的選修限制條件」）。
- 下一個 change：醫學院 10 系／學制（學制、修讀方式擴充），以及化材分組條件依學生分組自動判定。
