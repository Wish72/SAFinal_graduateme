# Tasks

## 1. 規則檔格式與自洽檢查

- [x] 1.1 新增 `Services/Seeding/CurriculumRuleValidator.cs`，實作 design 決策 4 的檢查（各類合計＝總學分、系選修＝本系下限＋他系上限、必修學分合計＝類別要求、編號不重複、替代規則指向存在的必修、類別代號合法、`consistencyException` 降為警告）；在 `SAFinal.Tests` 新增 `CurriculumRuleValidatorTests`，每一種錯誤各一個案例，`dotnet test --filter CurriculumRuleValidatorTests` 全數通過
- [x] 1.2 向使用者取得資管四份的核對者與日期，在 `curriculum-im.json` 各版本補上 `rulesConfirmed: true`、`reviewedBy`、`reviewedOn`，其餘內容不變；新增測試「`Data/Seed/` 下每個 `curriculum-*.json` 的每個版本都通過自洽檢查」，資管四份通過（BR-05③）

## 2. 種子程式通用化（curriculum-rules）

- [x] 2.1 把 `SeedImRulesAsync` 改為通用的 `SeedDepartmentRulesAsync(path)`，`SeedAsync` 對每個 `curriculum-*.json` 依檔名排序各跑一個 `Step("規則：<系所>")`；實作 design 決策 2 的版本同步（已核對不動、未核對刪除後重建、核對欄位不齊時警告並維持未核對、自洽檢查失敗整系還原）；`SeederTests` 新增：全新資料庫匯入後資管四份 `RulesConfirmed=true` 且各類數字與修改前相同、已有資管規則的資料庫加入新規則檔後補匯入且資管不變、未核對版本修改規則檔後重跑會更新且學生修課紀錄不變、已核對版本修改規則檔後重跑不變、標已核對但缺核對者時維持未核對並有警告、自洽檢查失敗的系所整批不匯入而其他系所照常，全部通過
- [x] 2.2 支援 `electives[].ruleConfirmed／pendingReason` 與 `substitutions`：已確認的替代建 `CourseSubstitutionRule`（`RuleConfirmed=true`、`SourceBasis=basis`）並另建同類別採計規則；未確認的替代只建替代規則、不建必修類別採計規則；以測試用規則檔驗證兩種情況產生的資料列，`dotnet test --filter SeederTests` 通過
- [x] 2.3 新增測試「規則範圍」：以實際 `Data/Seed/` 匯入後，只有資管、工商、工設、醫管、數金五系有學分要求，其他系所（例如資訊工程學系）沒有；確認 `SAFinal.Server.csproj` 會把所有 `Data/Seed/curriculum-*.json` 複製到輸出目錄（建置後檢查 `bin/Debug/net8.0/Data/Seed/`）
- [x] 2.4 `LocalizationTests` 的「curriculum_im 的所有顯示文字都有英文對照」與「資管科目表課程英文課名比例」改為逐一檢查所有 `curriculum-*.json`（含新欄位 `pendingReason`、`basis`），`CollegeCoreCategoryTests` 中「非資管系所目前沒有任何學分要求」的註解改為範圍外系所；在只有 `curriculum-im.json` 的狀態下 `dotnet test` 全數通過
- [x] 2.5 更新 `SAFinal/docs/ARCHITECTURE.md` 第 2 節資料檔表格、2.1（核對狀態依規則檔）、2.2（改為規則檔通用形狀：新欄位、重匯規則、自洽檢查、科目表替代規則的建置條件、限制型／放寬型子條件），並確認文件中不再出現「只有資管系四份已結構化並核對」與「不建置任何 CourseSubstitutionRule」的舊說法
- [x] 2.6 新增實體 `CreditSubRequirement`（`CreditRequirementId`、`Domain`、`MinCredits`、`SortOrder`，隨學分要求刪除）與 `SafinalContext` 設定；確認 `20261117064403_RestructureCommonRequirements` 仍在後，以 Release 建置產生 migration `AddCreditSubRequirement`（執行中的伺服器鎖住 Debug 輸出），檢查 migration 只新增這張表
- [x] 2.7 規則檔 `creditRequirements[].subRequirements`（目前只允許 `dept_elective`）：`CurriculumRuleFile` 加欄位；`CurriculumRuleValidator` 加檢查（領域須出現在同版本 `electives`、該領域課程學分合計 ≥ `minCredits`、`minCredits` ≤ `inDeptMinCredits`），`CurriculumRuleValidatorTests` 每種錯誤一個案例；`DbSeeder` 建立子條件並在未核對版本重匯時一併刪除重建，`SeederTests` 驗證建立與重匯
- [x] 2.8 學分計算：`CourseClassification` 帶出採計規則的 `Domain`；`CreditProgressCalculator` 對系選修的每個子條件只計本系、已通過、課程規則已確認的該領域學分，加入 `sub[]`（`key`＝`domain:<領域>`、`name`＝「<領域>至少」、英文為領域英文加 "(minimum)"），類別已完成需所有子條件達成，未達時備註「<領域>尚缺 X 學分」；以測試規則檔驗證達成、未達、修習中不算三種情況（credit-progress「類別的領域學分子條件」）
- [x] 2.9 修正 `CurriculumResolver.GetClassificationsAsync`：課程分類的確認狀態與原因只取課程本身的採計規則，類別規則未確認只影響類別狀態；新增測試（credit-progress「類別規則未確認時學分照算」：類別待確認、已確認 37、尚缺 0、26 學分不在待確認），既有資管測試全數通過
- [x] 2.10 更新 `SAFinal/docs/ARCHITECTURE.md`：2.2 規則檔形狀加 `subRequirements` 與自洽檢查新規則；資料模型加 `CreditSubRequirement`；學分進度計算說明加子條件判定與「類別未確認時學分照算」；API 範例的 `sub[]` 註明 `domain:<領域>` 項目

## 3. 工商管理學系 112～115（curriculum-ba.json）

- [x] 3.1 以 PyMuPDF 把工商四份 PDF 轉成 200 dpi 圖片（存於 scratchpad），對照圖片與解析文字整理 `Data/Seed/curriculum-ba.json` 四個版本：類別學分、必修逐門（含 `listedTerm`）、各領域選修、`平台策略` 列入 `electives`（已確認）、實用英文列入 `collegeElectives`、112 企業實習的兩門未確認替代、放寬型規定寫入 `notes`；全部 `rulesConfirmed: false`；自洽檢查測試通過
- [x] 3.2 在 `DataLabelsEn` 補上工商規則檔的顯示文字英文對照，`LocalizationTests` 通過
- [x] 3.3 新增行為測試：工商 115 他系已通過 15 學分時承認 15／27（credit-progress「依各系上限」）、工商學生通過平台策略計入系選修（curriculum-rules「工商的平台策略」）、工商 112 只通過兩門替代課時企業實習為待確認（required-course-check「多門合併替代只列待確認」）、工商 115 學生的課程清單含「管理數學」且標示系必修；全部通過
- [x] 3.4 在 `資料來源/長庚大學各系必選修科目表/管理學院/規則核對紀錄.md` 建立核對紀錄（每份一節：整理者、整理日期、疑點、改過的課名、核對者與核對日期空白待填），填入工商四份

## 4. 數位金融科技學系 112～115（curriculum-dfin.json）

- [x] 4.1 依 3.1 的方式整理 `Data/Seed/curriculum-dfin.json` 四個版本（平台策略為已確認系選修；外系同名課程、資產管理所碩士班課程認列寫入 `notes`）；自洽檢查測試通過
- [x] 4.2 在 `DataLabelsEn` 補上數金的英文對照，`LocalizationTests` 通過
- [x] 4.3 新增行為測試：數金 115 本系選修 20、他系 16 且版本標為已核對時系選修為已完成（credit-progress「依各系本系下限」）、系選修備註含資產管理所課程認列且狀態不因此待確認（curriculum-rules「放寬規定只列備註」）；全部通過
- [x] 4.4 在規則核對紀錄填入數金四份

## 5. 醫務管理學系 112～115（curriculum-hcm.json）

- [x] 5.1 依 3.1 的方式整理 `Data/Seed/curriculum-hcm.json` 四個版本；系選修改為 `ruleConfirmed: true`、移除 `pendingReason`，加上 `subRequirements: [{ "domain": "系管理四選二", "minCredits": 6 }]`（四門課已標為該領域），原文留在 `notes`；碩士班課程認列、通識至多承認 4 學分寫入 `notes`；自洽檢查測試通過
- [x] 5.2 在 `DataLabelsEn` 補上醫管的英文對照，`LocalizationTests` 通過
- [x] 5.3 新增行為測試：醫管 115 版本標為已核對、系選修已確認 37 學分（本系 26、他系 11）且系管理四選二通過 6 學分時系選修已完成、子條件明細 6／6（credit-progress「子條件達成」、curriculum-rules「醫管系選修由系統檢核」）；四選二只通過 3 學分時未完成、備註「系管理四選二尚缺 3 學分」、已確認仍 37（credit-progress「子條件未達」）；醫管 113 未核對時各類別與必修均為待確認並註明「規則尚未核對」（curriculum-rules「核對前的進度」，T-13 F）；全部通過
- [x] 5.4 在規則核對紀錄填入醫管四份

## 6. 工業設計學系 112～114（curriculum-id.json）

- [x] 6.1 依 3.1 的方式整理 `Data/Seed/curriculum-id.json` 三個版本；112、113 是掃描檔，課名、學分、學期一律以圖片為準，並在核對紀錄標明 OCR 誤讀處（例如 113「28 學分」）；管院共構必修只有 3 學分；大三主軸必修上、下學期各以一筆必修＋一筆已確認替代表示；平台策略與實用英文列入 `collegeElectives`；通識至多承認 4 學分、暑期學程寫入 `notes`；自洽檢查測試通過
- [x] 6.2 在 `DataLabelsEn` 補上工設的英文對照（含「一暑」等學期寫法），`LocalizationTests` 通過
- [x] 6.3 新增行為測試：工設 114 已核對時通過另一門主軸必修，該學期主軸必修為已完成並註明替代課與依據（required-course-check「主軸必修擇一」）；工設 115 入學學生套用 114 版規則且註明沿用（curriculum-rules「沿用年度套用被沿用版本的規則」）；工設學生通過平台策略列為系選修待確認（curriculum-rules「工設的平台策略」）；資管 112 通過企業概論、未修管理學仍為未完成（T-04）；全部通過
- [x] 6.4 在規則核對紀錄填入工設三份，並註明 115 未公告、沿用 114

## 7. UML 同步

- [x] 7.1 修改 `UML圖/Mermaid原始檔/03_類別圖_領域模型.mmd`：C2 註記改為「系選修 ＝ 本系選修 ＋ min(他系選修, 版本的他系承認上限)」，`CourseSubstitutionRule` 的來源依據註明「科目表備註或抵修清單」；以 `UML圖/製圖工具/render.mjs` 重新輸出 03 的 PNG 與 SVG，打開圖檔確認文字正確、版面未跑掉
- [x] 7.2 更新 `UML圖/圖稿說明.md` 的整理範圍（資管＋管院四系已建置規則，其他系所僅有版本與對照），並檢查活動圖 02-3、02-4 與本 change 的規格一致（02-4 的「有適用替代規則？」涵蓋科目表擇一），把檢查結果寫進圖稿說明的更新紀錄
- [x] 7.3 類別圖 03 新增「領域子條件 CreditSubRequirement」（領域、最低學分；evaluate(已確認課程[]) 子條件結果），以組合關係連到 `CreditRequirement`，加限制 C8 {類別判定已完成 ⇒ 每個子條件的領域已確認學分 ≥ 最低學分}，`diagrams.json` 的圖頂說明改為 17 個類別、C1～C8；活動圖 02-3 的彙總步驟加上「檢查本系選修下限與領域子條件」；以 `render.mjs` 重新輸出 03 與 02-3，打開圖檔確認文字未重疊；`圖稿說明.md` 記錄這次圖面修改

## 8. 整合驗證

- [x] 8.1 執行 `dotnet test SAFinal/SAFinal.Tests` 全數通過；在 `SAFinal/safinal.client` 執行 `npm run build` 與 `npm run lint` 無錯誤
- [x] 8.2 以既有開發資料庫啟動系統，確認啟動紀錄出現四系規則匯入完成、資管規則略過；用測試帳號（工商 115）在瀏覽器確認新增課程清單列出本系必選修、學分進度各類顯示「規則尚未核對」；另以醫管測試帳號確認系選修的子條件明細出現「系管理四選二至少」一項；截圖留存

## Workflow follow-up

- 第二位組員依「規則核對紀錄」逐份對照原始 PDF 核對 15 份規則，修正規則檔後填寫 `rulesConfirmed`、`reviewedBy`、`reviewedOn` 並重啟確認（BR-05③）。核對可在封存後進行，未核對前系統顯示待確認。
- 實作與驗證完成後以 `/opsx:archive` 封存，確認 `openspec/specs/curriculum-rules/spec.md` 建立、`credit-progress` 與 `required-course-check` 合併正確。
- 封存順序：本 change 與 `restructure-university-common-requirements` 都修改 `credit-progress`，但修改的是不同需求，封存先後不影響。
