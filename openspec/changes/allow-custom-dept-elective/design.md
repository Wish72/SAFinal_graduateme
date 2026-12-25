# Design

## Context

- `restructure-university-common-requirements` 把自填課程鎖成他系選修（`EnrollmentService` 拒絕其他類別；`CreditProgressCalculator` 對 `DeclaredCategory.OtherDept` 給 `SlotKind.OtherDept`），因為通識、體育改到全校共同頁。
- 系上新開、科目表沒有的選修課，學校通常算本系選修（課表資料 `courses-latest.json` 的 `type` 為「系定選修」），目前系統無法表達。

## Goals / Non-Goals

**Goals:** 自填課程可宣告系選修，計入本系選修且不受他系上限限制；可在兩類間修改。

**Non-Goals:** 不從學期開課資料自動判斷類別；不開放自填系必修或學院共構；不檢核這門課是否真的由本系開課（學生自行負責，以學校認定為準）。

## Decisions

1. **列舉**：`DeclaredCategory` 在最後新增 `DeptElective`。既有資料以整數或字串儲存都不受影響（加在最後）。替代方案是給自填課程指定開課單位＝本系，再走一般分類；但開課單位影響「同一門課」判定與轉系，比較複雜，不採用。
2. **驗證**：新增時 `custom.category` 允許 `OtherDept`、`DeptElective`；省略視為 `OtherDept`。選 `DeptElective` 時，學生適用版本須有 `dept_elective` 類別，否則欄位錯誤。修改時 `declaredCategory` 只能在兩者間切換，且只限自填課程；舊類別紀錄維持只能刪除。
3. **採計**：`Classify` 遇到 `DeclaredCategory.DeptElective`：版本有 `dept_elective` → `Slot(SlotKind.Category, dept_elective, confirmed: 類別已確認, …)` 計入本系；沒有 → 未分類待確認並附原因。不改 restructure 修改過的「課程分類」既有分支，只新增一個 case。
4. **前端**：自填表單加兩個選項的類別選單（segmented／radio），預設他系選修；版本沒有系選修時隱藏系選修並說明。列表的編輯對話框對自填課程顯示同一個選單。依 `impeccable` 與既有樣式，中英文字串同步。
5. **API**：`ARCHITECTURE.md` 的 `POST /api/enrollments`、`PUT /api/enrollments/{id}` 說明同步更新。

## Risks / Trade-offs

- [學生把其他系的課填成系選修] → 表單說明「系上開的課才選系選修，以學校認定為準」；他系上限無法防護這種誤填，屬學生自行登錄的範圍。
- [與 restructure change 修改同一需求] → 本 change 的 MODIFIED 文字以 restructure 的版本為基礎，封存順序必須在 restructure 之後。

## Migration Plan

列舉新增值，不需要 migration（若 `DeclaredCategory` 以字串存，也不需要）。回退時把 `DeptElective` 紀錄改回 `OtherDept`。
