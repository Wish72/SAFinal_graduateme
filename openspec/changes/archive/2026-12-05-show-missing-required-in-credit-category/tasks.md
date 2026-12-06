# Tasks

## 1. 前端

- [x] 1.1 `ProgressPage` 把 `data.required` 傳給 `CreditsSection`；`CreditsSection` 以 `college_required`、`dept_required` 兩個 key 的常數判斷必修類別，依 `category === c.key` 篩出 `not_done` 與 `pending` 的必修（design D1、D4）。完成標準：`npm run build` 通過
- [x] 1.2 必修類別展開後，最前面顯示一份「尚未取得學分的必修」（課名、學分、建議學期，修習中、未通過、待確認的課附必修檢核的說明），全部完成時顯示「這一類的必修都已完成」；非必修類別不顯示（design D2）。完成標準：`npm run build`、`npm run lint` 通過，沒有用強調色表示狀態
- [x] 1.3 `i18n/zh-TW.ts`、`en.ts` 新增清單標題與「都已完成」等字串。完成標準：英文模式下這幾段沒有中文介面字（課名沒有英文時仍顯示中文，屬既有行為）

## 2. 驗證

- [x] 2.1 用瀏覽器以測試帳號查看：資管學生的管院共構必修與系必修分別列出缺的課、修習中、未通過與待確認都在同一份清單並有註明、系選修與通識不出現清單；清單與下方必修進度表一致。完成標準：每個 credit-progress 新情境都對照過畫面，驗證完刪除測試帳號
- [x] 2.2 全部測試與建置。完成標準：`dotnet test SAFinal/SAFinal.Tests -c Release` 全部通過（後端未改，確認沒有破壞）；`SAFinal/safinal.client` 的 `npm run build`、`npm run lint` 通過

## 3. UML 與需求文件

- [x] 3.1 `UML圖/圖稿說明.md` 記錄本次一致性檢查：畫面把必修檢核結果放到對應學分類別，不新增類別或流程，01、02-3、02-4、04 不需改圖（design D5）。完成標準：說明與 design D5 一致
- [x] 3.2 經使用者同意後，工作手冊 FR-05 補上「必修類別展開後列出尚未取得學分的必修」，並在修訂摘要與審查意見各加一列。完成標準：工作手冊與 credit-progress 新需求一致
