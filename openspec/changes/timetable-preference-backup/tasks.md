## 1. 推導邏輯

- [x] 1.1 `schedule.ts`：`PrefEntry.status` 的 `out` 改名為 `alt`（候補），相關型別與呼叫端一併改（BR-07③）
- [x] 1.2 `tests/schedule.test.ts` 改用 `alt`，執行 `npm test` 全部通過

## 2. 文字

- [x] 2.1 `zh-TW.ts`、`en.ts`：「落選」改「候補」，原因加上「X 沒選上才會排入」；學分改「預估學分」，超過 25 的提醒與 25 學分線改為「前面都選上時會超過」；新增週課表「依志願序預估」說明（FR-10、BR-07④⑥）
- [x] 2.2 `TimetablePage.tsx`：套用新字串鍵與 `alt` 狀態、在課表標題旁顯示預估說明，`npm run check:i18n` 通過

## 3. 配色

- [x] 3.1 `timetable.css`：週課表方塊改強調色淡底、必修較深，hover 互相標示改為強調色實線外框加深底
- [x] 3.2 候補、可能超過上限、25 學分線與合計超過提醒改用 `--pending`，`--danger` 只留給移除
- [x] 3.3 淺色、深色主題與手機寬度截圖確認 hover 與必修可區分、文字對比足夠

## 4. 文件與 UML

- [x] 4.1 UML `02-8` 活動圖、`03` 類別圖說明、`圖稿說明.md`、`diagrams.json` 的「落選」改「候補」，重新產生 PNG 與 SVG
- [x] 4.2 `SAD_W2_..._完整版.md` 的 FR-10、BR-07③④、T-16 同步改寫並加修訂紀錄

## 5. 驗證

- [x] 5.1 `npm run build`、`npm run lint`、`npm test`、`dotnet test SAFinal/SAFinal.Tests` 通過
- [x] 5.2 瀏覽器實測：衝堂候補原因、拖入插隊提示、25 學分線、hover 互相標示（T-16、T-17）
