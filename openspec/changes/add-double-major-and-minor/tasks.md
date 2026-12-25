# Tasks

## 1. 需求文件與 UML

- [x] 1.1 需求文件 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md` 新增 FR-12（登記加修與加修進度）、BR-10①～⑦（依 add-on-study 與 credit-progress 規格）、T-23（輔系：資工 115 輔系完成、必修未完成、本系必修不兼充）、T-24（雙主修：資工雙主修部分完成、雙主修課不計入本系），並在追溯表與修改紀錄加列；驗收：文件內 FR-12、BR-10、T-23、T-24 都可在追溯表找到對應 UML
- [x] 1.2 UML 更新並重新輸出：01 使用案例圖新增「登記加修」與「查看加修進度」；02-1 活動圖加入加修欄位與驗證分支；02-3 活動圖加入「建立加修上下文 → 排除雙主修課、輔系課算本系選修」；03 類別圖新增 Student 加修屬性與 MinorRule、MinorRuleItem、MinorRuleGroup、MinorRuleSubstitution；`UML圖/圖稿說明.md` 同步；驗收：`node UML圖/製圖工具/render.mjs` 成功輸出 PNG／SVG

## 2. 輔系規則資料

- [x] 2.1 撰寫輔系規則檔格式與轉錄說明（暫存區），定義 `minor-rules.json` 結構（department、applicationYear、minCredits、required、groups、substitutions、notes、ruleConfirmed、pendingReason），並寫出自洽與課名對應的檢查腳本；驗收：腳本對手寫的資工 115 範例通過
- [x] 2.2 以 Sonnet 子代理依 `資料來源/輔系科目表/解析文字/` 轉錄 112～115 共 59 份規則（合寫拆開、寫法不同改用該系課名並記錄原寫法、工商 113／114「2 or 3」列待確認），全部 ruleConfirmed=false；驗收：檢查腳本 59 份全部通過，主代理逐系抽查一份對照原始檔
- [x] 2.3 寫 `資料來源/輔系科目表/規則核對紀錄.md`：每份規則的課名對應、拆分、只在輔系表的課、待確認原因、核對者欄位留空；驗收：59 份都有對應段落
- [x] 2.4 將規則檔放到 `SAFinal/SAFinal.Server/Data/Seed/minor-rules.json`，輔系表新出現的課名補英文對照（`DataLabelsEn.cs` 或 course-names-en）；驗收：`LocalizationTests` 通過

## 3. 後端資料模型與匯入

- [x] 3.1 `Student` 新增 `AddOnType`、`AddOnDepartment`、`AddOnYear`、`AddOnCurriculumYear`；新增 `MinorRule`、`MinorRuleItem`、`MinorRuleGroup`、`MinorRuleSubstitution` 實體與 `SAFinalContext` 設定，建立 migration；驗收：`dotnet build` 成功，migration 可套用到開發資料庫
- [x] 3.2 `MinorRuleValidator`（純函式）：必修＋群組門檻能達到至少學分、M ≤ N、替代指向存在、同版本課名不重複；驗收：新增 `MinorRuleValidatorTests` 涵蓋每條錯誤
- [x] 3.3 `DbSeeder` 匯入輔系規則：每次啟動冪等補建；課程對應依「加修學系 → 所屬學院共構課 → 新建（開課單位＝加修學系）」；驗收：`SeederTests` 新增案例，匯入 59 份、重複啟動不變動、資工 115 規則的課程都連到資工系的 Course

## 4. 後端計算與 API

- [x] 4.1 基本資料：`ProfileRequest`／`MeDto` 增加加修欄位，依 student-profile「加修欄位」驗證（醫學系／中醫系不可、不可加修本系、申請學年度在入學年度＋1～目前學年度、輔系學系需有規則、雙主修科目表年度必填且在加修學系支援範圍、改回無時清除、轉系衝突時拒絕）；`GET /api/meta/departments` 增加 `minorYears`、`acceptsDoubleMajor`、`curriculumYears`；驗收：新增 `AddOnProfileTests` 涵蓋規格每個情境
- [x] 4.2 輔系評估：依（加修學系、申請學年度）找規則，計算必修（含替代）、群組、已確認／尚缺／待確認／修習中與判定；排除已計入本系必修類別的紀錄；找不到規則時回傳 `no_rule` 並列出提供的學年度；驗收：新增 `MinorProgressTests` 涵蓋 add-on-study 輔系各情境（資工完成、必修未完成、AI 六選二、醫管替代、工商會計學不兼充、規則未核對、112 數金無規則）
- [x] 4.3 雙主修評估：以學生選的雙主修科目表年度（學士班）解析加修學系版本，只取 dept_required，重用 `RequiredCourseChecker`，產生「雙主修專用紀錄」集合與不自動免修的說明；所選年度不支援時回傳 `unsupported_year`；驗收：新增 `DoubleMajorProgressTests` 涵蓋依所選年度、改選年度後重算、部分完成、不自動免修、所選年度已不支援
- [x] 4.4 `CreditProgressCalculator` 接受加修上下文：雙主修專用紀錄列「不計入畢業學分」並註明；輔系表上、本系版本沒有類別的課算本系選修（計入 InDept，不進他系池）；不改「課程分類」既有分支；驗收：credit-progress「加修課程在本系的採計」五個情境寫成測試，且既有學分測試全部仍通過
- [x] 4.5 `ProgressService` 與 `ProgressResponse` 加入 `addOn`；`GET /api/curriculum/courses` 在學生登記該系輔系時加上只在輔系表的課（`minorOnly: true`）；驗收：API 整合測試檢查回傳形狀，enrollment-records 兩個新情境通過
- [x] 4.6 更新 `SAFinal/docs/ARCHITECTURE.md`：Student 欄位、規則檔格式與自洽檢查、`PUT /api/profile`、`Me`、`/api/meta/departments`、`/api/progress` 的 `addOn`、外系課程清單；驗收：文件內每個新欄位都有說明與範例

## 5. 前端

- [x] 5.1 基本資料頁新增加修欄位（無／雙主修／輔系、加修學系、申請學年度；雙主修另有科目表年度，選項依 `curriculumYears`、預填入學年度），選項依 `minorYears`、`acceptsDoubleMajor` 與入學年度產生，醫學系／中醫系顯示說明不顯示欄位，伺服器欄位錯誤對應到欄位；使用 `impeccable` skill，強調色 `#E39800`，不用在狀態色；驗收：瀏覽器實測登記、取消、各驗證錯誤
- [x] 5.2 進度頁新增加修卡片（標籤、學校核定註記、四項數字與修習中、判定、群組進度、尚未完成的必修、雙主修年度待確認註記、不支援／無規則狀態）；外系課程清單標示「輔系科目」；中英文字串同步；驗收：瀏覽器實測輔系與雙主修兩種帳號，深淺色與英文模式都正常
- [x] 5.3 執行 `npm run build`、`npm run lint`、`npm run check:i18n`；驗收：全部通過

## 6. 整體驗證

- [x] 6.1 執行 `dotnet test SAFinal/SAFinal.Tests`；驗收：全部通過
- [x] 6.2 以測試帳號在開發資料庫實測：資管 113 入學登記 114 資工輔系、改登記資工雙主修，各新增幾筆資工系課程，確認進度頁加修區塊與本系系選修、他系承認、畢業總學分的數字符合規格；驗收：截圖與數字記錄在回報中，測試帳號改回原設定

## 7. 使用者回饋修正（2026-12-17）

- [x] 7.1 `Student` 改為雙主修與輔系各一組欄位，migration 搬移既有資料；`ProfileRequest`／`MeDto`、驗證（兩項可並存、學系不可重複）；驗收：student-profile 新情境寫成測試
- [x] 7.2 進度計算改為 `addOns` 陣列，同一紀錄只算一個加修（雙主修優先）；總學分加上加修要求與已確認並回傳組成；驗收：add-on-study「同時雙主修與輔系」「總學分圓圈含加修要求」情境寫成測試
- [x] 7.3 本系科目表清單附加雙主修與輔系科目（分組、`addOn` 標記），外系清單移除 `minorOnly` 附加；驗收：enrollment-records「本系科目表清單列出加修科目」三個情境寫成測試
- [x] 7.4 前端：基本資料改成雙主修、輔系兩組「無／有」單選，選有才出現下拉、學系互斥；進度頁圓圈用加總數字並說明組成、加修區塊與本系類別一樣摺疊；修課紀錄的本系清單顯示加修分組；使用 `impeccable`；`npm run build`、`lint`、`check:i18n` 通過
- [x] 7.5 更新 `ARCHITECTURE.md`、需求文件（FR-12、BR-10、T-23/T-24 補同時加修）、UML 03 類別圖與 02-1 活動圖並重新輸出
- [x] 7.6 `dotnet test` 全過；瀏覽器以測試帳號同時登記雙主修與輔系實測，測完改回原設定

## 8. 修課紀錄列表的加修類別

- [x] 8.1 `EnrollmentService.ListAsync` 在學生有加修時，依學分進度的採計結果覆寫類別（雙主修 → `double_major`「雙主修（不計入本系）」；輔系以本系選修採計 → `dept_elective`「系選修（輔系）」）；前端類別色調與中英文字串；`ARCHITECTURE.md`；驗收：enrollment-records「修課紀錄列表的加修類別標示」兩個情境寫成測試，瀏覽器實測

## Workflow follow-up

- 第二位組員依 `資料來源/輔系科目表/規則核對紀錄.md` 核對 59 份輔系規則後，再把 ruleConfirmed 改為 true（另開小 change）。
- 向註冊組確認：雙主修「全部專業必修」是否包含學院共構必修。
- 完成並驗證後用 `/opsx:archive` 封存。
