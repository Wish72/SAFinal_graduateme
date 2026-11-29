# Tasks

## 1. 規定來源與規則資料

- [x] 1.1 把兩份通識課程表 PDF（113.11.20、114.05.08）存到 `資料來源/通識/`，把英文門檻辦法 0670002 PDF 存到 `資料來源/畢業門檻/`，各附 `README.md` 寫明來源網址與取得日期；驗證：三個檔案都能開啟
- [x] 1.2 建立 `SAFinal/SAFinal.Server/Data/Seed/common-rules.json`（design D1），含 `ge-112`、`ge-114` 兩組規則集：通識群組要求、核心與多元完整課程清單（領域、學分、不得選修系所）、管院抵免、體育、深耕兩制、英檢 10 種通過方式與 3 種需審核方式；驗證：寫一個單元測試載入檔案並檢查兩組的核心課程數（舊制 12＋12、新制 12＋10）、多元各領域課程數、每門課學分大於 0，並人工對照 PDF 抽查「臺灣史」的領域與資管不得選修的課
- [x] 1.3 修改 `curriculum-im.json`：114、115 版 `general_ed` 改 `minCredits: 24`、`ruleConfirmed: true` 並補 notes（design D7）；四個版本移除 `thresholds`；驗證：JSON 可解析，且各版四類學分相加等於 128

## 2. 資料模型與轉移

- [x] 2.1 新增 `GeneralEdRecord`、`CommonItemState` 實體與索引（design D2），移除 `ThresholdRequirement`、`StudentThresholdRecord`；產生 migration，內含 design Migration Plan 第 2 步的資料轉移；驗證：在含舊資料的資料庫副本上 `dotnet ef database update` 成功，舊通識自填紀錄出現在 `GeneralEdRecords`、體育筆數對應到 `pe_*`
- [x] 2.2 種子程式改為載入 `common-rules.json` 並移除門檻種子；驗證：重跑兩次種子不報錯、資料不重複

## 3. 判定邏輯（general-education、graduation-thresholds、credit-progress）

- [x] 3.1 實作規則集選擇與通識計算（design D4），取代 `CreditProgressCalculator` 的通識部分；單元測試涵蓋 general-education 與 credit-progress 規格的情境：舊制單一領域超修、新制缺一個領域、小數學分、抵免算一個領域、領域不足、非管理學院無抵免、領域未指定待確認、多元超修不灌進總學分、版本與架構不一致待確認、114 資管生合計 24、113 資管生合計 28
- [x] 3.2 改寫 `ThresholdEvaluator`（design D5）：體育、深耕時數制、深耕分數制、英檢；單元測試涵蓋 graduation-thresholds 規格的全部情境，含 T-05（其他同等級英檢為待確認）、多益 650／580、培力英檢單項未達、藝文單類超過上限、缺人文講座、總分 58
- [x] 3.3 更新 QR-03 的 20 組學分回歸測試資料：通識改由 `GeneralEdRecord` 與 `CommonItemState` 提供，114、115 的期望值改用 24；驗證：`dotnet test SAFinal/SAFinal.Tests` 全部通過

## 4. API

- [x] 4.1 新增全校共同控制器與服務，實作 `GET /api/common`、`PUT`／`DELETE /api/common/items/{key}`、`POST`／`PUT`／`DELETE /api/common/courses`（design D3），含驗證訊息與個人資料隔離；移除 `ThresholdsController`；測試涵蓋 T-09（負值被拒、儲存修改清除）、總分超出範圍、重複選課、自填缺領域、不得選修的課被拒、不能讀寫他人資料
- [x] 4.2 `POST /api/enrollments` 自填課程固定為他系選修，其他類別回 400；舊類別紀錄只能刪除；測試涵蓋 enrollment-records 規格的「以其他類別送出被拒」與「舊體育紀錄」
- [x] 4.3 `GET /api/progress` 加上通識 `subItems[]` 與門檻 `items[]`、`ruleVersion`；確認 QR-01 的單次回應仍包含三區；驗證：以 113 與 114 測試帳號呼叫，回應與手算一致
- [x] 4.4 更新 `SAFinal/docs/ARCHITECTURE.md`：資料模型、API 清單與範例、判定章節；驗證：文件中每個範例請求實際呼叫後形狀相符

## 5. 前端

- [ ] 5.1 更新 `api/types` 與 API 用戶端，新增 `pages/CommonPage.tsx` 的六區骨架、路由 `/common`、`/thresholds` 轉址、導覽列改名（design D6）；驗證：`npm run build` 通過，瀏覽 `/thresholds` 會到 `/common`
- [ ] 5.2 實作通識英文與體育的三段選項（點選即存）；驗證：在瀏覽器切換狀態後重新整理仍保留，進度數字跟著變
- [ ] 5.3 實作核心與多元的領域分頁、課程清單選課、關鍵字篩選、不得選修置灰、自填表單、改狀態與刪除確認；驗證：在瀏覽器以資管帳號新增、改狀態、刪除各一筆，並確認「經濟學與現代社會」不能選
- [ ] 5.4 實作深耕兩種樣式與英檢表單，含儲存、清除、錯誤訊息；驗證：在瀏覽器以 113 與 114 帳號各截圖，確認樣式依入學學年度切換
- [ ] 5.5 `EnrollmentsPage.tsx` 移除自填類別選單、加說明與連結、舊類別紀錄只顯示刪除；`CreditsSection.tsx`、`ThresholdsSection.tsx` 顯示子項進度與規則版本；驗證：瀏覽器檢視進度頁，通識下有子項列
- [ ] 5.6 補齊所有新字串的中英文、深淺色主題檢查（狀態色不使用 `#E39800`）；驗證：`npm run build` 與 `npm run lint` 無錯誤，英文模式下全校共同頁沒有殘留中文介面字串

## 6. 整合與文件

- [x] 6.1 刪除 `openspec/changes/add-english-and-shengeng-graduation-rules/`；驗證：`openspec list` 不再列出該 change
- [x] 6.2 更新學習單 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md`：FR-03（自填只限他系選修、通識改在全校共同頁）、FR-07／FR-08（門檻改為每項狀態、不填日期）、BR-03（英文、深耕、通識已取得規定並附來源）、T-05（改用其他同等級英檢）、T-09（改為儲存、修改、清除）；驗證：搜尋「待語文中心規定」「待學務處規定」「通識各領域學分待通識中心規定確認」已不存在
- [ ] 6.3 整合檢查：`dotnet test SAFinal/SAFinal.Tests`、前端 `npm run build` 與 `npm run lint` 全部通過；以 113 與 114 兩個帳號走完「填全校共同 → 看畢業進度」的流程

## 7. 系統建模（UML）

- [x] 7.1 改寫活動圖 02-5（全校共同頁填寫：勾選即存、通識清單選課、深耕與英檢表單、不填日期）與 02-6（依入學學年度選規則集，體育、深耕時數制／分數制、英檢、需審核待確認）；驗證：圖上每個分支都對得到 graduation-thresholds 規格的需求與情境
- [x] 7.2 改寫類別圖 03：移除畢業門檻要求與學生門檻紀錄，新增全校共同規則集、通識群組要求、通識課程清單、門檻規則、通識課程紀錄、全校共同項目狀態與對應的關係、多重度、{ } 限制；驗證：類別與屬性對得到 design D1、D2，限制對得到 FR-07、T-09 與 general-education 規格
- [x] 7.3 更新使用案例圖 01（「管理門檻紀錄」改為「填寫全校共同」）、活動圖 02-2（自填只限他系選修）與循序圖 04（讀取全校共同規則與項目狀態）；驗證：用語和頁面、API 一致
- [x] 7.4 更新 `製圖工具/diagrams.json` 的圖說，執行 `node 'UML圖/製圖工具/render.mjs'` 重繪受影響的圖，並在 `圖稿說明.md` 更新圖片清單與本次一致性檢查紀錄；驗證：render-report 沒有錯誤，逐張打開 PNG 確認文字沒有被截斷

## Workflow follow-up

- 實作並驗收後執行 `/opsx:archive`，確認 `openspec/specs/` 新增 `general-education` 並合併其餘三份規格。
- 向系辦或通識中心確認 114、115 版通識要求為 24 學分（25 扣除抵免 1 學分）。
