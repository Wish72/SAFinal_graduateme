## 1. 後端

- [x] 1.1 `EnrollmentService.CreateAsync`：同課同學期檢查之後，查同一門課其他學期是否有 Passed／InProgress 紀錄，有則回 409（訊息依 design 決策 4，中英文）
- [x] 1.2 `EnrollmentService.UpdateAsync`：改完後狀態為 Passed／InProgress 時做相同檢查（排除自己）
- [x] 1.3 測試：enrollment-records「已通過或修習中的課不得再新增」四個情境與「改成已通過但另一學期已通過」寫成測試；跑完整後端測試；另把兩個以服務建立「同課兩次已通過」的既有測試改為直接寫入資料庫（模擬改版前資料）

## 2. 前端

- [x] 2.1 確認新增與修改表單會顯示 409 訊息；必要時補上；`npm run build`、`npm run lint`、`npm run check:i18n`
- [x] 2.2 瀏覽器實測：已通過後換學期新增被擋、未通過後重修可新增，測完還原測試帳號

## 3. 文件與 UML

- [x] 3.1 `ARCHITECTURE.md`：POST／PUT `/api/enrollments` 補 409 說明
- [x] 3.2 需求文件：FR-03／使用案例例外路徑加 E3、活動圖對照表、測試案例 T-27（T-26 已被預選排課使用）、修訂紀錄
- [x] 3.3 UML：02-2、02-2b 活動圖、04-3 循序圖、06 狀態機圖補上新條件並重新輸出
