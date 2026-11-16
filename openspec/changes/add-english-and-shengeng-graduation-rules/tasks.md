# Tasks

## 1. 規定來源與規則資料

- [ ] 1.1 把英文門檻辦法 0670002 PDF、深耕簡報（115.2.23）、深耕介紹（1150831）、深耕 Q&A（115.6.11）存進 `資料來源/畢業門檻/`，附 `README.md` 寫明來源網址與取得日期（2026-11-16）；確認四個檔案都能開啟
- [ ] 1.2 建立 `SAFinal/SAFinal.Server/Data/Seed/threshold-rules.json`，內容如下，並以 JSON 解析驗證，逐項對照原文件數字：
  - `english-0670002`：10 種通過方式＋3 種需審核方式，含條款引用。
  - `shengeng-hours`：四類目標。
  - `shengeng-score`：四類計分、服務學習計分表、心得 0～4、及格 60。
  - 藝文每學期上限參數。
  - 每組附 `source` 與 `retrievedOn`。
- [ ] 1.3 更新 `curriculum-im.json` 112～115 各版的門檻，並以 JSON 解析驗證：
  - `english`：`ruleType=english`、`ruleConfirmed=true`。
  - `service_learning` 改為 `shengeng`：`ruleType=shengeng`、`ruleConfirmed=true`。
  - `physical_ed` 不變。

## 2. 資料模型與種子

- [ ] 2.1 `ThresholdRequirement` 加 `RuleType`、`RuleSetKey`；`StudentThresholdRecord` 加 `SubItem`、`Term`、`Role`、`DetailJson`（design D1、D3）。產生 migration，確認在既有資料庫上 `dotnet ef database update` 成功
- [ ] 2.2 種子程式依 key upsert 門檻，`service_learning` 改名 `shengeng` 並保留既有紀錄的關聯，載入 `threshold-rules.json`。驗證方式：重跑兩次種子後門檻列數不變，舊紀錄仍指向同一門檻

## 3. 紀錄 API 與驗證（graduation-thresholds：新增修改刪除門檻紀錄）

- [ ] 3.1 `ThresholdRecordService` 加入以下驗證，並新增單元測試，測試涵蓋 T-09 與「缺少子項目」情境：
  - 有子項目的門檻必須填 `SubItem`，否則回「請選擇活動類別」或「請選擇通過方式」。
  - `SubItem` 必須存在於規則檔。
  - 深耕紀錄 `Term` 必填，格式為 `YYY-S`。
  - 培力英檢四項分數必填且 ≥ 0。
- [ ] 3.2 `/api/thresholds/requirements` 回傳 `ruleType` 與子項目清單（key、名稱、標準或目標、說明）；`/api/threshold-records` 收送新欄位。同步更新 `SAFinal/docs/ARCHITECTURE.md` 的資料、API、3.5 判定章節，並以實際呼叫 API 核對文件範例

## 4. 判定規則（graduation-thresholds：英文、深耕、藝文上限）

- [ ] 4.1 把 `ThresholdEvaluator` 改為依 `RuleType` 分派，現有邏輯移到 `GenericThresholdRule`。驗證方式：既有體育與「未確認紀錄」測試全部照舊通過
- [ ] 4.2 實作 `EnglishThresholdRule`（design D6）。測試涵蓋 spec 中的情境：
  - 多益 650 已完成。
  - 多益 580 未完成，差 20 分。
  - 培力英檢讀 95 單項未達。
  - 校內英檢 440 → 475 進步通過為待確認。
  - SAT 加網路托福 70 為已完成。
  - T-05 改寫：「其他同等級英檢」為待確認，並註明「須經語文中心審核登錄」。
- [ ] 4.3 實作學期序計算與藝文每學期累計上限（design D4）。測試涵蓋：114-1 登錄 3 場只計 2 場、每類最多 8 小時、暑期學期歸屬、缺 `Term` 的舊紀錄為待確認
- [ ] 4.4 實作深耕時數制，適用入學 ≤ 113（design D2）。測試涵蓋：
  - 人文類尚缺 2 小時。
  - 四類 8、4、8、8 為已完成。
  - `certified` 紀錄直接判定已完成。
  - 依據文字含「適用 113 學年度前入學生」。
- [ ] 4.5 實作深耕分數制，適用入學 ≥ 114，含服務學習計分表。測試涵蓋：
  - 公共事務 30 小時計 20 分。
  - 寒暑假服務隊幹部 3 天 24 小時計 36 分。
  - 其他校內志工 13 小時計 2 分。
  - 缺人文講座時，總分 64 仍為未完成。
  - 四類齊全、總分 64 為已完成。
  - 結算成績 58 為未完成，尚缺 2 分。
- [ ] 4.6 `ThresholdProgress` 加 `RuleVersion` 與 `Items[]`（design D5），`/api/progress` 回傳新形狀。更新 ARCHITECTURE 的 progress 回應範例，並以 114 與 112 測試帳號實測回應和手算一致

## 5. 前端

- [ ] 5.1 `ThresholdsPage.tsx`：依門檻顯示「通過方式」或「活動類別、角色、學期、時數」欄位，並附各類型說明。培力英檢顯示四個分數欄。錯誤訊息與 API 一致。在瀏覽器實測：新增、修改、刪除三種門檻紀錄各一筆
- [ ] 5.2 `ThresholdsSection.tsx`：顯示規則版本、子項目進度（目前／目標）、尚缺分數或時數、「超過當學期認證上限」與「須至語文中心登錄」等註記、規定來源與取得日期。在瀏覽器以 112 與 114 帳號各截圖確認，並跑 `tsc` 與 `eslint` 確認無錯誤

## 6. 整合檢查

- [ ] 6.1 執行 `dotnet test`，確認全部通過；執行 `dotnet build` 與前端 `npm run build`，確認無錯誤
- [ ] 6.2 更新學習單 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md`：BR-03 備註改為英文、深耕已取得規定並附來源；T-05 改用「其他同等級英檢」情境；FR-07 例子補上通過方式與活動類別。驗證方式：用 grep 確認「待語文中心規定」「待學務處規定」已不再出現在這兩項的說明中

## Workflow follow-up

- 實作完成並驗收後，執行 `/opsx:archive` 封存此變更，並確認 `openspec/specs/graduation-thresholds/spec.md` 已合併新需求。
- 向服務學習中心確認：藝文每學期上限是「兩類合計」還是「各自計算」；114 學年度起深耕 1 學分是否計入通識 25 學分（後者另開變更）。
