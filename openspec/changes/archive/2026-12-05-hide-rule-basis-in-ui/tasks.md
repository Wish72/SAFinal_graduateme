# Tasks

## 1. 前端移除依據顯示

- [x] 1.1 `pages/progress/ThresholdsSection.tsx`：移除規則版本行與每項「依據」行
- [x] 1.2 `pages/CommonPage.tsx`：移除頁首規定來源區塊（文件、版本、取得日期、適用對象、原文連結）
- [x] 1.3 `pages/common/shared.tsx`：判定結果移除「依據」行
- [x] 1.4 `pages/common/ChecklistSection.tsx`：移除體育依據行
- [x] 1.5 `pages/common/ThresholdForms.tsx`：移除深耕學園與英文表單下方的來源提示，並刪除不再使用的 `ruleSourceLine`
- [x] 1.6 清除不再使用的 i18n 鍵（`zh-TW.ts`、`en.ts`）與相關 CSS

## 2. 規格同步

- [x] 2.1 修改 `restructure-university-common-requirements` 的 graduation-thresholds delta：「門檻項目清單」「已確認規定的判定」「深耕學園時數制」與英文門檻情境改為保存依據但介面不顯示
- [x] 2.2 修改同一 change 的 general-education delta：全校共同頁不再顯示架構來源文件與取得日期（架構名稱仍顯示）
- [x] 2.3 檢查 `UML圖/` 中是否有畫面顯示依據的描述，有則更新

## 3. 驗證

- [x] 3.1 在 `SAFinal/safinal.client` 執行 `npm run build` 與 `npm run lint`
- [x] 3.2 執行 `dotnet test SAFinal/SAFinal.Tests`，確認後端行為未受影響
- [x] 3.3 用瀏覽器檢查學分進度頁與全校共同頁，確認不再出現依據與來源
- [x] 3.4 `openspec validate hide-rule-basis-in-ui` 與 `openspec validate restructure-university-common-requirements` 皆通過
