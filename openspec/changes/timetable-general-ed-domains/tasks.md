## 1. 規則資料與 API

- [x] 1.1 後端載入 `資料來源/通識/ge-fields-115-2.json`（複製到 `Data/Seed/`）並與規則檔合併；`common-rules.json` 的 `ge-112`、`ge-114` 加 `perTermLimits`（`coreMaxCourses`、`diverseMaxCredits`）與來源；`CommonRules.cs` 模型與載入檢查同步（BR-07⑦）
- [x] 1.2 新增 `GET /api/courses/general-ed`（免登入），回傳兩套架構的上限、領域清單與課名對照
- [x] 1.3 xUnit：端點回傳兩套架構與正確上限、兩套課程清單核心與多元沒有重名、免登入可呼叫
- [x] 1.4 `SAFinal/docs/ARCHITECTURE.md` 補上新端點與 `perTermLimits` 形狀，註明新學期通識課程表要補進規則檔

## 2. 推導邏輯

- [x] 2.1 `schedule.ts`：課名正規化與領域比對（`G000` 對不到為待確認）、`resolvePreferences` 接受通識架構參數，依「同科目 → 衝堂 → 通識上限」檢查，新增 `core`、`diverse` 候補原因
- [x] 2.2 `tests/schedule.test.ts`：T-26 三種情境、候補不占名額、待確認不計上限

## 3. 頁面

- [x] 3.1 `TimetablePage.tsx`：載入 `/api/courses/general-ed`；入學學年度來源（登入資料或本機選項 `timetable-ge-cohort`，預設 114）
- [x] 3.2 通識領域篩選（核心、多元各領域與領域待確認），選了領域時忽略開課單位；開課卡片與志願清單顯示領域標籤
- [x] 3.3 候補原因字串（核心總數、核心單一領域、多元學分），中英文 i18n，`npm run check:i18n` 通過
- [x] 3.4 `timetable.css`：領域標籤樣式（不使用強調色表示狀態），手機寬度篩選列排版

## 4. 文件與 UML

- [x] 4.1 UML `02-8` 活動圖加入通識上限判斷、`03` 類別圖補通識領域與每學期上限，重新產生 PNG 與 SVG，更新 `圖稿說明.md`
- [x] 4.2 `SAD_W2_..._完整版.md`：FR-10 加通識領域篩選、BR-07 新增⑦、新增 T-26、修訂紀錄

## 5. 驗證

- [x] 5.1 `npm test`、`npm run build`、`npm run lint`、`dotnet test SAFinal/SAFinal.Tests` 通過
- [x] 5.2 瀏覽器實測：領域篩選、卡片標籤、T-26 三種情境、切換入學學年度、登入沿用個人資料

## 6. 不屬核心或多元的通識中心課程

- [x] 6.1 `common-rules.json` 兩套架構的 `perTermLimits` 加 `nonCoreDiverse`（英文專修學習）與來源；`CommonRules.cs`、`GeneralEdCatalog` 與 API 回傳同步；`ARCHITECTURE.md` 更新
- [x] 6.2 `schedule.ts`：通識中心課程課名開頭符合 `nonCoreDiverse` 時不標領域、不計上限；前端與 xUnit 測試
- [x] 6.3 W2 BR-07⑦ 與 UML 03 類別圖、`圖稿說明.md` 補上這類課程的處理
- [x] 6.4 `npm test`、`npm run build`、`npm run lint`、`dotnet test` 通過，瀏覽器確認英文專修學習不再顯示「領域待確認」

## 7. 113 入學核心改為兩領域合計 1 門

- [x] 7.1 `common-rules.json` 的 `ge-112` 改為 `coreMaxCourses: 1`，拿掉 `coreMaxCoursesPerDomain`（兩套架構都不再用）；`CommonRules.cs`、`GeneralEdCatalog`、`types.ts`、`schedule.ts`、候補原因與 i18n 同步；`ARCHITECTURE.md` 更新
- [x] 7.2 前端與 xUnit 測試改為「113 入學不同領域的核心也合計 1 門」
- [x] 7.3 W2 BR-07⑦、T-26、修訂紀錄，UML 02-8、03 與 `圖稿說明.md` 同步
- [x] 7.4 `npm test`、`npm run build`、`npm run lint`、`dotnet test` 通過，瀏覽器確認 113 入學先排藝術與人文思維、再排公民與社會探究時第二門為候補
