# Proposal

> 補登紀錄：這份 change 是在程式完成後依實作與學習單反向補寫的，用來建立 OpenSpec 基準規格。之後的功能修改一律從新的 change 開始。

## Why

學生沒有一個地方能依自己的入學年度科目表，看清楚「離畢業還差哪些學分、哪些必修、哪些門檻」，也很難快速查到學分與選課相關法規。第 2 週學習單已定義 FR-01～11、BR-01～09、QR-01～04 與 T-01～20，需要一套可執行的系統實現這些需求。

## What Changes

- 新增學生帳號：大學部學號註冊、學校信箱驗證、登入登出、刪除帳號（FR-01、FR-11、BR-08、BR-09）。
- 新增基本資料與適用科目表判定，含沿用版本、修讀方式、分組、版本狀態與資料完整度（FR-02、BR-04、BR-05）。
- 新增修課紀錄與畢業門檻紀錄的新增、修改、刪除（FR-03、FR-04、FR-07）。
- 新增畢業進度查詢：各類學分採計、逐門必修檢核、畢業門檻判定，資訊不足一律標示待確認（FR-05、FR-06、FR-08、BR-01～03、QR-01、QR-03）。
- 新增課業諮詢聊天框：依三份法規檢索回答並附條號出處，有限流與回答範圍限制（FR-09、BR-06、QR-04）。
- 納入既有的預選排課頁，衝堂即置換、可復原、學分上下限提醒（FR-10、BR-07）。
- 所有個人資料以登入者為界，不得存取他人資料（QR-02）。
- 新增公開的向量動態首頁，介紹三項主要功能。
- 建立資料表與種子資料：全校 22 系科目表版本與適用對照、資管系 112～115 結構化規則、法規 89 條、115-1 開課 2,090 班。

## Capabilities

### New Capabilities

- `student-account`: 大學部學號註冊、信箱驗證、登入登出、待驗證帳號清除與刪除帳號。
- `student-profile`: 學生的系所、學制、修讀方式、分組與入學年度，以及據此判定適用的科目表版本。
- `enrollment-records`: 學生管理自己的修課紀錄。
- `credit-progress`: 依適用版本計算各類畢業學分的要求、已確認、尚缺與待確認。
- `required-course-check`: 逐門檢核適用版本的必修課完成狀態。
- `graduation-thresholds`: 學生管理畢業門檻紀錄，系統逐項判定門檻完成狀態。
- `personal-data-isolation`: 個人資料只限本人存取的共通規則。
- `academic-advising-chat`: 依法規條文回答課業規定問題的公開聊天框。
- `timetable-planner`: 在瀏覽器內預排下學期課表、處理衝堂與學分提醒。
- `landing-page`: 公開首頁，以向量動畫介紹系統功能。

### Modified Capabilities

（無，這是第一份 change。）

## Impact

- 程式：`SAFinal/SAFinal.Server`（ASP.NET Core 8 Web API、EF Core、Identity）、`SAFinal/safinal.client`（React 19 + Vite）、`SAFinal/SAFinal.Tests`（xUnit）。
- 資料庫：本機 SQL Server `SAFinal`，啟動時自動 migrate 與匯入種子。
- 外部服務：SMTP（未設定時改用開發信箱）、Claude Messages API（未設定金鑰時改用摘錄模式）。
- 文件：`SAFinal/docs/ARCHITECTURE.md` 為 API 契約。
- 與學習單的差異：QR-04 要求 LLM 溫度設為 0，但預設模型不接受自訂溫度，改以「只依檢索條文回答＋條號驗證＋失敗退回摘錄」達成可信度，學習單該條需修訂。
