## REMOVED Requirements

### Requirement: 全站聊天框
**Reason**: 課業諮詢功能整個移除（FR-09 已移除）。
**Migration**: 學生改看學校教務處公告的法規原文；畢業進度相關問題直接使用進度頁。

### Requirement: 只依檢索條文回答並附出處
**Reason**: 課業諮詢功能整個移除（FR-09、BR-06① 已移除）。
**Migration**: 無；系統不再回答法規問題。

### Requirement: 學則優先
**Reason**: 課業諮詢功能整個移除（BR-06③ 已移除）。
**Migration**: 無；需求文件中依賴此規則的未知事項改為直接引用學則。

### Requirement: 查不到或無關時不回答
**Reason**: 課業諮詢功能整個移除（BR-06② 已移除）。
**Migration**: 無。

### Requirement: 需要個人資料的問題導向進度頁
**Reason**: 課業諮詢功能整個移除（BR-06④ 已移除）。
**Migration**: 學生直接從主導覽進入學分進度頁。

### Requirement: 發問次數限制
**Reason**: 課業諮詢功能整個移除（BR-06⑤ 已移除）；沒有其他端點使用這個限制。
**Migration**: 無。

### Requirement: 免責聲明與修正日期
**Reason**: 課業諮詢功能整個移除。
**Migration**: 無；其他頁面的「僅供參考」說明不受影響。

### Requirement: LLM 不可用時改用摘錄
**Reason**: 課業諮詢功能整個移除，系統不再串接任何 LLM 服務。
**Migration**: 使用者自行刪除使用者祕密中的 `LLM` 設定區段。

### Requirement: 回答可信度題庫
**Reason**: 課業諮詢功能整個移除（QR-04、T-14、T-15 已移除）。
**Migration**: 刪除題庫與相關測試。
