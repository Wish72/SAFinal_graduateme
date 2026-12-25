# Design

## Context

- 進度計算的流程是 `ProgressService` 以 `CurriculumResolver` 找本系版本 → 建立規則快照 → `CreditProgressCalculator.Calculate` 與 `RequiredCourseChecker.Check`。整條流程只處理一份版本。
- `Student` 已有 `StudyMode`（中醫系的單主修／雙主修）。這是系內的修讀方式，和本 change 的跨系加修是兩回事。
- 科目表課程依開課單位區分（curriculum-rules「科目表課程依開課單位區分」）：外系課程連到該系的 `Course`，學院共構課連到學院的 `Course`。
- 輔系科目表原始檔在 `資料來源/輔系科目表/`：112（ODS）、113（XLS，以本機 Excel 轉成 XLSX 後擷取）、114、115（XLSX），已轉成 `解析文字/*.txt`，來源紀錄為 `來源紀錄.json`。
- 依 115 學年度表比對：大多數輔系課名能對到該系科目表的課名。對不到的主要是三種：合寫（「電子學(1)(2)(3)」）、寫法不同（「CAID」＝「電腦輔助工業設計」、「福址設計」＝「福祉設計」），以及只在輔系表上的課（機械「機械材料」「自動控制」、護理「老人護理學」）。

## Goals / Non-Goals

**Goals:**
- 學生在基本資料登記加修，進度頁看到加修進度。
- 加修課程在本系學分中的採計，符合雙主修辦法第 6 條與使用者決定（輔系學分算本系選修）。
- 規則資料可追溯到教務處原始檔，並經自洽檢查。

**Non-Goals:**
- 不檢核申請資格（成績、名額）、先修科目、抵免上限、延長修業年限。
- 不處理「免修」與「放棄雙主修後改核輔系」的登記，只在說明中提示。
- 不處理學程、碩士班雙主修、院學士與校學士。
- 醫學系與中醫系之間的雙主修維持既有的修讀方式，不改動。

## Decisions

1. **學生資料欄位**：`Student` 新增 `AddOnType`（可空列舉：`DoubleMajor`、`Minor`）、`AddOnDepartment`（系所全名）、`AddOnYear`（申請學年度）、`AddOnCurriculumYear`（雙主修科目表年度，只有雙主修使用），另做一個 migration。不沿用 `StudyMode`，避免中醫系「雙主修」和跨系雙主修混淆。（已由決定 10 取代：改為雙主修與輔系各一組欄位。）

2. **輔系規則的資料模型**：新增 `MinorRule`（加修學系、申請學年度、至少學分、已核對、待確認原因、說明、來源）。底下有三種資料：
   - `MinorRuleItem`：課程、學分、是否必修、所屬群組。
   - `MinorRuleGroup`：名稱、方式（`credits` 任選 N 學分或 `courses` N 選 M）、門檻。
   - `MinorRuleSubstitution`：必修 → 替代課、依據。

   規則檔為 `Data/Seed/minor-rules.json`，一個版本對應（加修學系、申請學年度）。匯入沿用 `DbSeeder` 每次啟動、冪等補建的模式。另外以 `MinorRuleValidator` 檢查自洽：必修學分加各群組門檻要能達到至少學分、M ≤ N、替代指向的必修存在、同版本課名不重複。

   沒有拆開的表（例如資管：13 門課任選 20 學分）視為一個 `credits` 群組。

3. **輔系課程對應**：轉錄時把合寫拆成單門（「電子學(1)(2)(3)」9 學分 → 三門各 3 學分，總學分不變），寫法不同時改用該系科目表的課名，並在核對紀錄列出原寫法。匯入時依序對應 `Course`：先找加修學系開課單位內同名同學分的課，再找該學系所屬學院的學院共構課，都找不到就以加修學系為開課單位新建課程（只在輔系表上的課）。這樣學生從外系清單選的紀錄，會連到同一門課。

4. **雙主修的版本由學生選擇**：辦法 0600012 沒有寫明要用加修學系哪一年的科目表，所以由學生在基本資料選「雙主修科目表年度」，依學校核定的結果填。選項是加修學系在適用對照中有的入學年度（學士班），預填學生自己的入學年度。計算時以（加修學系、學士班、無修讀方式、所選年度）呼叫同一套 `CurriculumResolver` 規則（含沿用），只取 `dept_required` 類別的必修要求、替代與擇一必修。進度每次查詢都即時計算，學生改選年度並儲存後，下次開啟進度頁就依新年度重算，不需要另外觸發。

   替代方案：
   - 固定用學生入學年度：學校沒有這樣規定，不採用。
   - 固定用申請學年度：申請學年度的科目表是給當年入學新生的，與學生實際要修的未必相同，不採用。

   加修學系有修讀方式（中醫）或分組（化材 114）時：中醫不能被加修；化材分組只取全系共同的系必修。

5. **計算順序**：`ProgressService` 先算加修：
   - **雙主修**：用加修學系的規則快照跑 `RequiredCourseChecker`。用來滿足必修或替代的紀錄 Id 收進「雙主修專用」集合。
   - **輔系**：建立「輔系課程 Id」集合。

   接著呼叫 `CreditProgressCalculator.Calculate` 時傳入一個加修上下文：
   - 雙主修專用的紀錄直接進「不計入畢業學分」，原因註明雙主修學分。
   - 在本系版本沒有採計規則、且課程在輔系集合中的紀錄，以本系選修（`SlotKind.Category`、`dept_elective`、已確認、計入 InDept）採計，不進他系池。
   - 本系版本已有類別的課照原類別，所以本系必修不會被輔系搶走。

   輔系進度再排除「已計入本系必修類別」的紀錄。替代方案是把加修做成另一個類別併進本系四類；但那樣會影響「總學分＝各類相加」與既有測試，所以分開算。

6. **輔系進度演算法**：
   1. 先把已通過的紀錄分配給必修（含替代）。
   2. 剩下的依群組分配：`courses` 群組取學分最高的 M 門；`credits` 群組依學期早到晚累加。
   3. 已確認學分是分配到的課（必修、各群組）學分總和；群組外、但在輔系表上的課也計入，總數仍受「同一門課只算一次」限制。

   完成條件見規格。修習中、未確認、未通過的狀態處理沿用 `RequiredCourseChecker` 與學分計算的現有規則。

7. **API**：
   - `PUT /api/profile` 與 `GET /api/auth/me`（`Me`）增加 `addOnType`（`null`／`雙主修`／`輔系`）、`addOnDepartment`、`addOnYear`、`addOnCurriculumYear`；驗證錯誤放在對應欄位。
   - `GET /api/meta/departments` 每個學系增加 `minorYears`（有輔系規則的學年度）、`acceptsDoubleMajor` 與 `curriculumYears`（學士班有適用對照的入學年度，給雙主修科目表年度選單）。
   - `GET /api/progress` 增加 `addOn`（可為 null），內容包括：類型、學系、學年度、狀態（`ok`／`unsupported_year`／`no_rule`）、標籤、說明、要求／已確認／尚缺／待確認／修習中、判定、群組進度、尚未完成的必修。
   - `GET /api/curriculum/courses?department=` 在學生登記該系輔系時，增加只在輔系表上的課，每筆加 `minorOnly: true`。
   - 以上都寫進 `ARCHITECTURE.md`。

8. **前端**：基本資料頁加修欄位放在年級之後；進度頁在學分進度之後新增加修卡片；外系課程清單標示「輔系科目」。介面依 `impeccable` skill 與既有樣式，強調色 `#E39800` 不用在狀態色。中英文字串同步。

9. **轉錄分工**：59 份輔系規則由 Sonnet 子代理依「轉錄說明」轉錄（CLAUDE.md 允許），輸出到暫存區。主代理用自洽檢查、課名對應檢查與抽查原始檔驗收後，才複製到 `Data/Seed`。全部標示未核對，核對紀錄寫在 `資料來源/輔系科目表/規則核對紀錄.md`。

10. **使用者回饋修正（2026-12-17）**：
   - **欄位拆成兩組**：長庚未禁止同時修讀雙主修與輔系，`Student` 改為 `DoubleMajorDepartment`、`DoubleMajorYear`、`DoubleMajorCurriculumYear`、`MinorDepartment`、`MinorYear`，取代 `AddOnType`／`AddOnDepartment`／`AddOnYear`／`AddOnCurriculumYear`；migration 依舊欄位搬移資料後刪除舊欄位。API 的 `Me`、`PUT /api/profile` 改為 `doubleMajor: {department, year, curriculumYear} | null`、`minor: {department, year} | null`；`/api/progress` 的 `addOn` 改為 `addOns` 陣列（雙主修在前）。
   - **一筆紀錄只算一個加修**：先算雙主修，被雙主修用掉的紀錄不再進輔系評估。
   - **總學分圓圈**：`ProgressResponse.credits.total` 新增 `addOnRequired`、`addOnConfirmed` 與 `parts`（組成，API 保留；前端不顯示組成說明，避免畫面雜亂），前端圓圈使用加總後的數字；本系各類別的數字不變。
   - **加修區塊摺疊**：沿用本系類別卡的摺疊元件與「尚未取得學分的必修」清單元件。
   - **選課清單**：`GET /api/curriculum/courses`（不帶 department，即本系清單）回傳時附加加修科目，每筆新增 `addOn: "double_major" | "minor" | null` 與分組資訊；外系清單移除 `minorOnly` 附加。

## Risks / Trade-offs

- [學生選錯雙主修科目表年度] → 進度頁顯示採用的科目表全名，學生可隨時到基本資料改選；加修區塊註明以學校核定為準。
- [雙主修的「全部專業必修」是否包含學院共構必修] → 先只取系必修，畫面說明；若註冊組確認包含，只要把類別條件加上 `college_required`。
- [輔系課名對不到該系課程，學生選了也不會計入] → 匯入時列出新建的課程數量，抽查核對紀錄；測試檢查每份規則的課程都有對應。
- [工商 113、114 輔系表學分寫「2 or 3」] → 該版本列為待確認並寫明原因，課程依學生紀錄的學分計算。
- [和 `restructure-university-common-requirements` 同時修改學分計算] → 本 change 只在計算入口加上加修上下文，不改「課程分類」的既有分支；兩個 change 依序實作。

## Migration Plan

- 新 migration 只加可空欄位與新資料表，既有學生資料不受影響（加修預設為無）。
- 輔系規則由啟動時的種子程式補建，可重複執行。
- 回退時移除 migration，前端加修欄位隨之隱藏。
