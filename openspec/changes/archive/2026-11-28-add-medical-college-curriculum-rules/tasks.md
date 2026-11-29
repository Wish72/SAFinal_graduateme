# Tasks

## 1. 舊年度來源（design 決策 8）

- [x] 1.1 向使用者確認後，從醫學系、中醫系官網下載 8 份 PDF（醫學系 110、111；中醫單主修與雙主修各 109、110、111），存到各系資料夾，檔名比照既有：
  - `110學年度入學必選修科目表.pdf`
  - `109學年度入學必選修科目表_單主修.pdf` 等
  - 產生解析文字與 `來源紀錄.json`（網址、下載日、SHA-256、頁數、文字層），加進 `來源紀錄_全部.json`、`SAFinal/SAFinal.Server/Data/Seed/curriculum-sources.json` 與 `索引.md`（醫學系、中醫系列出新年度，說明長學制在校生範圍）。
  - 驗證：8 份 SHA-256 與頁數寫入紀錄；`curriculum-sources.json` 為合法 JSON，醫學系 110～115、中醫 109～115 各有紀錄。

## 2. 版本補建與學制、修讀方式（curriculum-rules）

- [x] 2.1 `DbSeeder.SeedCurriculumAsync` 改為每次執行且冪等（design 決策 2）：
  - 依完整鍵只新增缺少的版本與對照。
  - 新增版本所屬群組重新判定現行版。
  - 拿掉醫學系 `RequiredOnly` 寫死。
  - 驗證：`SeederTests` 涵蓋「既有資料庫補建醫學系 110、111」「重跑兩次結果相同」「既有版本、規則、學生修課紀錄不變」。
- [x] 2.2 規則檔版本新增 `program`、`studyMode`（design 決策 3）：
  - `CurriculumRuleFile` 加欄位。
  - `CurriculumRuleValidator` 加上值域檢查與同檔（program、studyMode、documentYear）不重複的檢查。
  - `SeedDepartmentRulesAsync` 依（Program、StudyMode、DocumentYear）對應版本。
  - 驗證：`CurriculumRuleValidatorTests`、`SeederTests` 以測試規則檔驗證單主修、雙主修、學士後各自匯入到正確版本；前兩批 12 系的匯入結果不變。
- [x] 2.3 匯入未核對版本時依規則內容設定 `Completeness`（design 決策 4）。
  - 驗證：`SeederTests` 涵蓋「有系選修 → Full」「只有必修 → RequiredOnly」「已核對版本不動」。
- [x] 2.4 更新 `SAFinal/docs/ARCHITECTURE.md`：
  - §2 版本補建。
  - §2.2 規則檔 `program`／`studyMode` 與自洽檢查。
  - 資料完整度來源。

## 3. 支援年度、類別與頂端註記（student-profile、credit-progress）

- [x] 3.1 `CurriculumResolver` 拿掉 `MinSupportedYear`／`MaxSupportedYear`，改依對照判斷支援年度；`unsupported_year` 時註記加上「本系目前提供 X～Y 學年度入學的科目表」（design 決策 1）。
  - 驗證：student-profile「不支援的年度不判定」的兩個 Scenario、「長學制的舊年度」測試通過；前兩批 112～115 的既有測試照常通過。
- [x] 3.2 前端 `progress.badYearBody`（中、英）改為不帶年度的通用說明。
  - 驗證：`npm run build`、`npm run lint` 通過。
- [x] 3.3 `CreditProgressCalculator.CategoriesFor` 改為只列版本有要求的類別；沒有規則或 `RequiredOnly` 時維持固定集合（design 決策 5）。
  - 驗證：以測試規則驗證「沒有通識的版本不顯示通識」「RequiredOnly 仍顯示規則未取得」；既有 `CollegeCoreCategoryTests`、`ProgressRuleTests` 照常通過。
- [x] 3.4 `CurriculumResolver` 在版本總學分類別未確認時，於註記加「畢業總學分待確認：<原因>」（design 決策 6）。
  - 驗證：以實際電機 115 規則驗證 curriculum-rules「總學分數字不符」；以測試規則驗證「學程條件」。
- [x] 3.5 更新 `SAFinal/docs/ARCHITECTURE.md`：
  - 適用判斷（支援年度、頂端註記的新項目）。
  - 學分進度類別清單規則。

## 4. 轉錄準備（design 決策 9）

- [x] 4.1 在暫存區寫 `轉錄共同說明-醫學院.md`，內容：
  - 本批差異：`program`／`studyMode`。
  - 學士後沒有通識。
  - 實習課列必修。
  - 總學分的學程條件。
  - 護理推薦選修清單。
  - 醫放的他系課程列系選修。
  - 中醫醫學人文條件。
  - 職治只轉現行修訂版。
  - 驗證：說明檔涵蓋 design 決策 7 的每一項。

## 5. 醫學系 110～115（curriculum-med.json）

- [x] 5.1 依影像與文字層整理 6 個版本（110、111 依下載結果決定是否有選修規定），全部未核對。
  - 驗證：自洽檢查通過。
- [x] 5.2 `DataLabelsEn` 補英文對照；新增行為測試：
  - curriculum-rules「醫學系高年級學生」（110）。
  - student-profile「醫學系有選修規定」（113）。
  - 「長學制系所的範圍外年度」（109 顯示尚未支援並列出 110～115）。
  - 驗證：全部通過。

## 6. 中醫學系單主修、雙主修 109～115（curriculum-cm.json）

- [x] 6.1 依影像整理單主修 7 版、雙主修 7 版，各版寫 `studyMode`；系選修依 design 決策 7 處理醫學人文條件。
  - 驗證：自洽檢查通過；單主修與雙主修共同課程的課名與學分一致。
- [x] 6.2 `DataLabelsEn` 補英文對照；新增行為測試：
  - curriculum-rules「中醫單主修與雙主修」（297.5／314）。
  - 「中醫系高年級學生」（109 雙主修）。
  - student-profile「長學制的舊年度」。
  - 未選修讀方式時仍為 `need_study_mode`。
  - 驗證：全部通過。

## 7. 護理學系學士班、學士後 112～115（curriculum-nur.json）

- [x] 7.1 整理學士班 4 版與學士後 4 版（學士後寫 `program: "學士後"`，沒有通識類別）；系選修依 design 決策 7 列待確認。
  - 驗證：自洽檢查通過。
- [x] 7.2 `DataLabelsEn` 補英文對照；新增行為測試：
  - curriculum-rules「學士後護理」（88 學分）。
  - credit-progress「學士後護理沒有通識」「一般學士班仍顯示通識」。
  - 驗證：全部通過。

## 8. 醫技、醫放、物治、職治、呼治、生醫 112～115

- [x] 8.1 整理 `curriculum-mt.json`、`-mirs.json`、`-pt.json`、`-ot.json`、`-rt.json`、`-bms.json`（各 4 版，職治 114 只轉現行修訂版）：
  - 生醫與醫技的學程條件寫在總學分類別。
  - 醫放的他系課程列系選修。
  - 驗證：自洽檢查通過。
- [x] 8.2 `DataLabelsEn` 補英文對照；新增行為測試：
  - curriculum-rules「生醫系須完成學程」。
  - 職治 114 採用修訂版的規則。
  - 醫放學生通過列為系選修的他系課程時計入系選修。
  - 驗證：全部通過。

## 9. 核對紀錄、需求文件與 UML

- [x] 9.1 合併轉錄紀錄為 `資料來源/長庚大學各系必選修科目表/醫學院/規則核對紀錄.md`（核對方式、共通處理、每版一節，中醫標示依影像轉錄）。
  - 驗證：10 個規則檔的每個版本都有一節。
- [x] 9.2 更新需求文件 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md`：
  - FR-02、BR-01：支援年度依系所，醫學系 110～115、中醫 109～115。
  - BR-05②：只有必修資料依規則內容，醫學系實際有選修規定。
  - T-13 E：改為「只有必修資料的版本」。
  - 在修改紀錄表加一列說明原因。
  - 驗證：文件中與本 change 規格一致，不再出現「醫學系官網只公告必修」。
- [x] 9.3 檢查 UML 與 `圖稿說明.md` 中寫死「112～115」或「醫學系只有必修」的地方並修正，活動圖 02-1 的支援年度判斷若有寫死年度一併更新；以 `render.mjs` 重新輸出有改的圖。
  - 驗證：打開圖檔確認文字未重疊；更新紀錄寫明。

## 10. 整合驗證

- [x] 10.1 執行 `dotnet test SAFinal/SAFinal.Tests` 全數通過；在 `SAFinal/safinal.client` 執行 `npm run build` 與 `npm run lint` 無錯誤；更新規則範圍測試為 22 個系所學制都有學分要求。
- [x] 10.2 以既有開發資料庫啟動，確認：
  - 啟動紀錄補建了醫學系 110、111 與中醫 109～111 的版本與對照，醫學院 10 個規則檔匯入完成，無自洽錯誤。
  - 在瀏覽器以測試帳號依序設為「中醫雙主修 109」「護理學士後 115」「醫學系 109」，檢查適用版本、類別與頂端註記。
  - 截圖留存，最後把測試帳號改回原設定。

## Workflow follow-up

- 第二位組員依「規則核對紀錄」核對醫學院規則，中醫 14 份依影像轉錄的優先（BR-05③）。
- 學士後學制的體育、深耕學園門檻是否適用，待 `restructure-university-common-requirements` 完成後另行處理。
- 實作與驗證完成後以 `/opsx:archive` 封存。
