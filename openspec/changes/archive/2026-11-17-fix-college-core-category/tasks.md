# Tasks

## 1. 後端計算

- [x] 1.1 `CreditProgressCalculator`：`college_required` 只在版本規則含這個類別時列出，預設名稱改為「學院共構必修」（design D1、D2）；課程分到未列出的類別時列入未分類待確認（D4）。新增單元測試：沒有共構必修的版本只回三類、資管 112～115 既有測試全部照舊通過
- [x] 1.2 新增單元測試：工學院共構課程宣告為他系選修並已通過，併入他系選修承認上限計算（design D3）
- [x] 1.3 檢查必修清單（`RequiredCourseChecker` 與相關服務）與 `CurriculumResolver` 沒有寫死管院共構；新增測試確認沒有共構必修的版本，必修清單不含共構課

## 2. 前端與文件

- [x] 2.1 檢查 `safinal.client/src/pages/progress/` 沒有假設固定四類；以一個工學院測試帳號和一個資管測試帳號在瀏覽器開啟學分進度，確認前者不出現「管院共構必修」、後者不變
- [x] 2.2 更新 `SAFinal/docs/ARCHITECTURE.md` 3.3 節：類別依版本規則決定，並註明管理學院其他系所規則建置前不顯示共構必修

## 3. 整合檢查

- [x] 3.1 執行 `dotnet test SAFinal/SAFinal.Tests -c Release` 全部通過；在 `SAFinal/safinal.client` 執行 `npm run build` 與 `npm run lint` 無錯誤

## Workflow follow-up

- 驗證完成後以 `/opsx:archive` 封存，把修改合併進 `credit-progress` 與 `required-course-check` 基準規格。
- 學習單 FR-05 的類別列舉補註「學院共構必修依科目表而定」。
