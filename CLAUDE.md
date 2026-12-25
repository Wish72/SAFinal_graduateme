# 期末專題：長庚大學畢業學分與門檻檢視系統

## 規格先行（OpenSpec）

本專案採 OpenSpec 規格驅動開發，**任何會改變系統行為的工作，都必須先有 OpenSpec change，再寫程式**：

1. 新功能或行為修改：先用 `/opsx:propose`（或 `openspec-propose` skill）建立 change，產生 proposal、specs、design、tasks，給使用者確認。
2. 使用者同意後，用 `/opsx:apply` 依 tasks.md 實作，完成一項勾一項。
3. 完成並驗證後，用 `/opsx:archive` 封存，把規格合併回 `openspec/specs/`。

例外：純錯字、樣式微調、重構、工具設定等不改變行為的工作，可以直接改，但要在回覆中說明為何不需要 change。

開始任何開發工作前，先執行 `openspec list --specs` 與 `openspec list` 了解現有規格與進行中的 change。規格與實作不一致時，先告訴使用者，不要自行選邊。

## 系統建模確認(UML)
除建立規格，也依據使用者需求建立UML圖，要讓人看得懂，AI也了解。
需求驗證時，請確認系統建模UML圖是否有符合需求一致性、完整性。
軟體開發、程式碼撰寫，除使用規格，也參照UML圖已達到MDD開發效果。

## 文件位置

- 需求來源：`SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md`（FR-01～11、BR-01～09、QR-01～04、T-01～27）
- UML：`UML圖/`
- 基準規格：`openspec/specs/`（10 個能力）；歷史 change：`openspec/changes/archive/`
- 程式：`SAFinal/`（ASP.NET Core 8 API＋React 19 前端＋xUnit 測試）
- API 契約：`SAFinal/docs/ARCHITECTURE.md`，改 API 形狀時要在同一個 change 內一起更新
- 原始資料：`資料來源/`

## 開發注意
- 程式撰寫可使用sonnet模型以降低token消耗。
- 前端設計使用 `impeccable` skill；強調色 `#E39800`，狀態色不得改用強調色。
- 後端測試：`dotnet test SAFinal/SAFinal.Tests`；前端：在 `SAFinal/safinal.client` 執行 `npm run build` 與 `npm run lint`。
- 所有文件與回覆使用繁體中文。
