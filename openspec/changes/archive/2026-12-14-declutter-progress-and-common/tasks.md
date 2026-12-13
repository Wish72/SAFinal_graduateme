# Tasks

## 1. 對比與共用樣式

- [x] 1.1 `index.css` 淺色 `--muted` 改為 `#6b6355`（在 `--bg` 約 5.6:1、`--surface-2` 約 5.1:1），深色不變；檢查 `pr-stats dt`、`ui-label` 等欄位標籤字級不小於 0.8125rem（QR-02，design 8）

## 2. 學分進度（FR-05、FR-06）

- [x] 2.1 `ProgressPage.tsx` 拿掉適用版本補充說明（`pr-applic-notes`）與 `RequiredSection`；刪除 `progress/RequiredSection.tsx` 及只有它用的樣式與 i18n 字串（design 4）
- [x] 2.2 `CreditsSection.tsx` 拿掉總計副標、類別備註（`ruleMissing`、修習中說明句、`c.notes`）、子項與 `c.sub` 的備註；`pr-stats` 加「修習中」一欄（大於 0 才出現），子項列的修習中／待確認改成數字標籤（design 2）
- [x] 2.3 尚未取得學分的必修：修習中、未通過、待確認改用狀態標籤，移除後面的說明文字（design 3）
- [x] 2.4 `ThresholdsSection.tsx` 拿掉說明列（`th.detail`）與子項備註，保留狀態、尚缺數量與子項數值
- [x] 2.5 免責聲明改為一般文字色（design 9）；移除不再使用的 `pr-cat-note`、`pr-cat-notes`、`pr-sub-note`、`pr-applic-notes` 等樣式

## 3. 全校共同頁（FR-05）

- [x] 3.1 `CommonPage.tsx` 改成標籤頁：依序英文、核心、多元、全人（有時）、體育、深耕學園、英文門檻；`role="tablist"`／`tab`／`tabpanel`、左右方向鍵、每個標籤顯示狀態；未選的區塊以 `hidden` 隱藏但保持掛載；移除頁首導言與 `cm-jump`（design 5）
- [x] 3.2 標籤與網址 hash 同步：載入時依 `#cm-…` 開啟對應標籤，找不到開第一個；切換時以 `history.replaceState` 更新 hash；學分進度的 `/common#cm-english`、`/common#cm-pe` 連結驗證可直接開到該標籤
- [x] 3.3 拿掉 `SectionFrame` 的 `notes`、`cm-items-note`、`cm-domain-note` 與所有 `ui-hint`；逐一檢查拿掉提示後仍能正確填寫，必要資訊併入欄位標籤或單位，並在此列出處理結果（design 7）
  - 併入欄位標籤：深耕時數「至少／最多採計 N 小時」、深耕總分「0 到 N 分，M 分及格」、英文門檻分數「標準 N」、佩立各分項「至少 N」。
  - 直接拿掉（判定結果的分項已列出要求與達成數）：深耕說明與認證方式導言、藝術與人文合計、每類至少 N 次、佩立分組合計、英文門檻「依據」、勾選式說明、須語文中心審核、須持成績單正本登錄、核心搜尋提示、自填課程提示、舊紀錄補選領域說明、課程不可選原因、領域備註。
  - 保留：管院共構抵免的內容（說明哪門必修抵哪門課，屬於資料本身）、各課的不採計原因（每筆課程的判定結果，不是說明句）。
- [x] 3.4 全人區塊只留狀態、進度與「到深耕學園填寫」按鈕，按鈕切換到深耕學園標籤（design 6）

## 4. 字串與規格同步

- [x] 4.1 中英文 i18n 移除不再使用的字串、新增標籤與「修習中」欄位字串；`npm run check:i18n` 通過
- [x] 4.2 改寫 `restructure-university-common-requirements` 各 delta 中「註明…／顯示原因」的需求與情境，改成由 API 回傳、介面不顯示，與本 change 一致；`openspec validate` 兩個 change 都通過
- [x] 4.3 UML：`04_循序圖_查詢畢業進度.mmd` 的「顯示結果與可查看的判定明細」改為「顯示學分、狀態與尚缺數量」，`02-6_活動圖_畢業門檻判定.mmd` 的「顯示每項門檻與子項明細」改為「顯示每項門檻狀態與尚缺數量」；重新產生 PNG 與 SVG

## 5. 驗證

- [x] 5.1 `npm run build`、`npm run lint`、`dotnet test SAFinal/SAFinal.Tests` 通過
- [x] 5.2 用 `impeccable` 在淺色與深色、桌機與手機寬度檢查學分進度與全校共同頁：沒有淡灰說明小字、文字對比 ≥ 4.5:1、狀態色不使用 `#E39800`、標籤列在手機可橫向捲動不溢出；各截圖一張
- [x] 5.3 在瀏覽器以資管帳號走一次：學分進度展開系必修與通識、點「到全校共同登錄」開到英文標籤、切換各標籤、重新整理停在原標籤
