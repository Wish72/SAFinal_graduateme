# Proposal

## Why

使用者反映學分進度與全校共同頁太雜亂：每個類別、子項、門檻都附一段淡灰色小字說明，淺色主題下對比偏低，欄位標籤與提示字看不清楚。學分進度頁下方又再列一次 20 門必修的逐門表格，和必修類別裡的「尚未取得學分的必修」清單重複。全校共同頁七個區塊由上往下排成一長頁，使用者自己都常常找不到要填的地方。

## What Changes

- 學分進度與全校共同頁**不再顯示任何備註與說明文字**：類別與子項的備註、修習中說明、總計副標、適用版本的補充說明、抵免與超修說明、待確認原因、門檻的說明列與子項備註、表單的提示小字、頁首導言。系統照常計算這些備註並由 API 回傳，只是介面不顯示。
- 頁面保留：數字（要求、已確認、尚缺、待確認、修習中）、狀態標籤、子項進度、門檻尚缺數量、課程明細、欄位標籤與錯誤訊息。修習中學分改成類別數字列的一欄，不再是一句說明。
- 「尚未取得學分的必修」清單中，修習中、未通過、待確認改用狀態標籤表示，不再附說明文字。
- **移除**學分進度頁下方逐門列出全部必修的「必修」表格。必修檢核仍由後端逐門計算並由 API 回傳，學分進度只在必修類別內列出尚未取得學分的必修。
- 全校共同頁改為**標籤頁布局**：英文、核心、多元、全人（新制才有）、體育、深耕學園、英文門檻，點標籤切換，一次只顯示一個區塊；網址的 `#cm-…` 錨點（例如從學分進度連到 `/common#cm-english`）直接開啟對應標籤。
- 淺色主題提高次要文字（`--muted`）與欄位標籤的對比，達到至少 4.5:1。
- 不改 API 形狀。

## Capabilities

### New Capabilities
- `university-common-page`: 全校共同頁的版面與呈現規則：標籤頁切換、錨點開啟對應標籤、不顯示備註與說明文字。

### Modified Capabilities
- `credit-progress`: 類別狀態判定、選修限制條件、類別規則未確認、必修類別清單等需求中的「註明／顯示原因」改為由 API 回傳、介面不顯示；修習中學分以數字呈現；尚未取得學分的必修改用狀態標籤。
- `required-course-check`: 逐門必修狀態改為由系統判定並由 API 回傳，學分進度介面不再逐門列出全部必修；替代、修習中、抵免等註明改為 API 回傳。
- `graduation-thresholds`: 待確認原因與門檻說明改為由 API 回傳、介面不顯示，介面只顯示狀態與尚缺數量。

## Impact

- 前端：`pages/ProgressPage.tsx`、`pages/progress/CreditsSection.tsx`、`pages/progress/ThresholdsSection.tsx`、刪除 `pages/progress/RequiredSection.tsx`；`pages/CommonPage.tsx`、`pages/common/*.tsx`；`progress.css`、`common.css`、`index.css`（`--muted`）；中英文 i18n 移除不再使用的字串。
- 後端與 API：不變。`SAFinal/docs/ARCHITECTURE.md` 不需更新。
- 規格：進行中的 `restructure-university-common-requirements` 的 delta 有多處「註明…」的情境，需同步改寫成 API 回傳，避免之後封存時把顯示要求加回來。
- UML：學分進度與全校共同相關的活動圖若有「顯示說明／逐門必修」步驟，需同步修改。
