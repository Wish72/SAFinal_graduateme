# Design

## Context

`CreditProgressCalculator` 用固定的 `Categories` 陣列建立四個類別，名稱優先取版本的 `CreditRequirement.Name`，沒有時用 `DefaultNames`，其中 `college_required` 的預設名稱是「管院共構必修」。只有資管系（`curriculum-im.json`）建了規則，其他系所的版本沒有任何 `CreditRequirement`，所以全部顯示預設的四類，包含「管院共構必修」。

## Goals / Non-Goals

**Goals**
- 沒有定義學院共構必修的版本，不顯示這一類。
- 資管系的計算結果完全不變。

**Non-Goals**
- 不建置其他系所的採計規則。
- 不新增「工學院共構」類別。使用者已確認工學院共構對學生而言是系外選修。

## Decisions

### D1：共構必修類別是否列出，由版本規則決定
`Calculate` 建立類別時，`college_required` 只有在 `RuleSnapshot` 含這個類別的 `CreditRequirement` 時才加入；其餘三類照舊固定列出。

不採用「依學院名稱判斷」：學院名稱和是否有共構必修沒有固定關係（工學院有共構課程但不是必修類別），而且之後每建一個系所都要回來改判斷。以規則資料為準，新系所建規則時自然會出現。

### D2：預設名稱不寫學院
`DefaultNames[college_required]` 改成「學院共構必修」。依 D1，這個預設值只有在版本定義了類別但沒填名稱時才會用到。

### D3：工學院共構課程走現有的宣告分類
這類課不在學生的版本規則裡，分類時已經會落到「依學生宣告」。不新增程式邏輯，只補測試確認：宣告為他系選修時併入 12 學分上限的計算。

### D4：課程被分到沒有列出的類別時
如果版本沒有 `college_required` 類別，卻有課程的分類結果是 `college_required`（資料不一致），這門課列入未分類的待確認，不建立隱藏的類別，也不丟例外。

## Risks / Trade-offs

- 管理學院其他系所（規則未建置）也會暫時看不到共構必修 → 這些系所本來就整頁標示「規則尚未核對」，數字都是待確認；規則建置後類別會出現。在 ARCHITECTURE 註明。
- 前端如果假設固定四類會壞版 → 實作時檢查 `pages/progress/`，並用非資管帳號在瀏覽器確認。

## Open Questions

- 工學院共構課程是否有「至少修幾學分」之類的學院規定？使用者目前的說法是一律算系外選修；建置工學院系所規則時再對照科目表確認。
