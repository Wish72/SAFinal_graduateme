# Design

## Context

依據資料目前由後端產生（門檻的 `basis`、規則集的 `source`、`ruleVersion`），前端在五個元件中渲染。進行中的 change `restructure-university-common-requirements`（尚未封存）的 graduation-thresholds 與 general-education delta 也要求顯示依據與來源文件。

## Goals / Non-Goals

**Goals:**
- 學分進度與全校共同頁不再顯示任何依據或規定來源。
- 規格與畫面一致。

**Non-Goals:**
- 不刪除後端的依據資料、不改 API 形狀、不改判定邏輯。
- 不動課業諮詢問答引用法規的行為（聊天回答仍可附出處）。
- 不動必修檢核中「替代課與規則依據」的說明（屬 required-course-check，非本次範圍）。

## Decisions

- **只改前端，保留 API 欄位**：依據仍是可追溯資料，日後要恢復顯示或給聊天功能使用只需改前端。替代方案是從 API 移除，但會牽動 `ARCHITECTURE.md`、測試與聊天知識來源，成本高且不可逆。
- **連帶修改進行中的 change**：直接在 `restructure-university-common-requirements` 的 delta 中把「顯示依據／來源文件」改為「保存但不顯示」。否則它之後封存時會覆蓋本 change 的規格。
- **清除無用字串與樣式**：移除只為依據而存在的 i18n 鍵（如 `cm.sourceLabel`、`cm.basis`、`thresholds.basis`）與 CSS，避免 lint 或未使用程式碼殘留；仍被其他地方使用的鍵保留。

## Risks / Trade-offs

- 報告或審核時若被問「依據哪條規定」，介面上看不到 → 依據仍保留在規格、資料檔與 API 中，可口頭說明或查資料。
- 修改另一個進行中 change 的 delta → 在 tasks 中明確列出，修改後重新執行 `openspec validate` 確認兩個 change 都通過。
