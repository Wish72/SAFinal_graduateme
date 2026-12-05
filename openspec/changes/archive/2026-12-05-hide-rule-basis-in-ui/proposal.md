# Proposal

## Why

學分進度的畢業門檻區塊與「全校共同」頁，在每個項目旁都列出規定依據（文件名稱、版本、取得日期、條號、連結）。資訊量太大，干擾學生閱讀真正需要的狀態與尚缺數量，因此改為介面不顯示依據。

## What Changes

- 學分進度頁「畢業門檻」區塊：移除規則版本行與每項「依據」行。
- 全校共同頁：移除頁首的規定來源行（文件、版本、取得日期、適用對象、原文連結）、判定結果中的「依據」行、體育的依據行，以及英文門檻與深耕學園表單下方的來源提示。
- 後端與 API 不變：依據與來源資料仍由後端保存並在 API 回傳，只是前端不呈現；`ARCHITECTURE.md` 不需修改。
- 待確認原因、尚缺數量、語文中心登錄提醒等其他說明照常顯示。

## Capabilities

### New Capabilities

（無）

### Modified Capabilities

- `graduation-thresholds`：「門檻項目清單」與「已確認規定的判定」不再要求在介面顯示規定依據，改為系統保存依據資料、介面不顯示。

## Impact

- 前端：`pages/progress/ThresholdsSection.tsx`、`pages/CommonPage.tsx`、`pages/common/shared.tsx`、`pages/common/ChecklistSection.tsx`、`pages/common/ThresholdForms.tsx`，以及不再使用的 i18n 字串與 CSS。
- 規格：進行中的 change `restructure-university-common-requirements` 也有「顯示規定依據」「顯示來源文件與取得日期」的要求，需一併修改措辭，避免它封存時把要求加回來。
- 後端、API、資料庫、測試：無變更。
