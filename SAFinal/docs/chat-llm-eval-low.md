# 課業諮詢 LLM 題庫實測結果

- 執行日期：2026-12-03（由 `ChatLlmEvalTests` 產生，環境變數 `CHAT_LLM_EVAL=1`；金鑰不會寫入）
- 題庫：`Data/chat-question-bank.json`，共 60 題；服務：學校的 OpenAI 相容服務；回答長度上限 4000、理解逾時 20 秒、回答逾時 45 秒。
- 判斷標準：有答案題要附上期望的出處（回答模式不限，摘錄也算）；無關題查不到或婉拒都算對；反問題要反問（系所、年度要對得上）；亂碼與打招呼要引導；每題都檢查出處有沒有捏造。
- 耗時為這一題從送出到收到結果的總時間（含理解與回答兩次呼叫）；限流用假時鐘避開，直接呼叫 `ChatService`。

## 總表

| 設定 | 通過 | 有答案題 | 無關題 | 反問題 | 亂碼打招呼 | 回答模式為 llm | 退回摘錄 | 理解步驟失敗 | 捏造出處 | 平均耗時 | 有答案題平均 | 最慢 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| B：兩步都 gpt-oss-120b | 58／60 | 39／40 | 10／10 | 5／6 | 4／4 | 33／40 | 6 | 2 | 0 | 97.5 秒 | 15.4 秒 | 3959.1 秒 |

## 各設定的耗時與退回原因

### B：兩步都 gpt-oss-120b

- 總耗時：平均 97.5 秒、中位數 10.8 秒、第 90 百分位 22.8 秒、最慢 3959.1 秒。
- 理解步驟：呼叫 58 次，平均 93.3 秒；結果 error 1、ok 56、timeout 1。
- 回答步驟：呼叫 39 次，平均 11.2 秒。
- 退回摘錄的原因（fallbackReason）：citation_mismatch 6（Q01 C02 C03 C08 C14 K02）。
- 學校服務的失敗回應（呼叫端記錄）：HTTP 502 × 1、呼叫逾時 × 1、連線或格式錯誤 × 1。
- 未通過的題目：K01（期望 kind=answer，實際 clarify；出處缺少 0600090-28（實際 []））；R05（應反問，實際 not_found）。

## 逐題結果：B（兩步都 gpt-oss-120b）

| 題號 | 問題 | 期望 | kind | mode | fallbackReason | 理解 | 理解秒 | 回答秒 | 總秒 | 結果 |
|---|---|---|---|---|---|---|---|---|---|---|
| Q01 | 一般學生每學期最少要修幾學分？最多呢？ | answer | answer | extract | citation_mismatch | ok | 6.4 | 16.4 | 22.8 | 通過 |
| Q02 | 最高年級的學生每學期學分數下限是多少？ | answer | answer | llm | - | ok | 3.6 | 9.5 | 13.1 | 通過 |
| Q03 | 加退選是在開學的第幾週可以辦理？ | answer | answer | llm | - | ok | 4.5 | 8.8 | 13.3 | 通過 |
| Q04 | 期中停修課程要在第幾週申請？ | answer | answer | llm | - | ok | 4.5 | 5.6 | 10.1 | 通過 |
| Q05 | 選到時間衝堂的課會怎麼處理？ | answer | answer | llm | - | ok | 5.1 | 5.7 | 10.8 | 通過 |
| Q06 | 沒有修過先修課程，可以直接選後修的課嗎？ | answer | answer | llm | - | ok | 4.5 | 5.9 | 10.4 | 通過 |
| Q07 | 已經及格的課，可以再重複選修嗎？ | answer | answer | llm | - | ok | 4.2 | 7.1 | 11.3 | 通過 |
| Q08 | 體育課是大幾必修？算不算畢業學分？ | answer | answer | llm | - | ok | 4.4 | 6.1 | 10.5 | 通過 |
| Q09 | 四年制的畢業學分最少要多少？ | answer | answer | llm | - | ok | 3.6 | 9.7 | 13.3 | 通過 |
| Q10 | 學生成績幾分算及格？ | answer | answer | llm | - | ok | 4.4 | 5.1 | 9.5 | 通過 |
| Q11 | 必修科目不及格可以補考嗎？ | answer | answer | llm | - | ok | 3.4 | 9.9 | 13.3 | 通過 |
| Q12 | 休學最久可以休幾年？ | answer | answer | llm | - | ok | 4.0 | 7.6 | 11.6 | 通過 |
| Q13 | 曠課累積幾小時會被退學？ | answer | answer | llm | - | ok | 4.8 | 6.1 | 11.0 | 通過 |
| Q14 | 入學前修過的課可以申請抵免學分嗎？ | answer | answer | llm | - | ok | 2.5 | 13.1 | 15.6 | 通過 |
| Q15 | 抵免學分要達到多少才能編入二年級？ | answer | answer | llm | - | ok | 3.7 | 6.5 | 10.2 | 通過 |
| Q16 | 通識課程入學前修過，超過幾年就不能抵免？ | answer | answer | llm | - | ok | 3.7 | 5.6 | 9.3 | 通過 |
| Q17 | 對抵免學分的審核結果不服，可以申請複核嗎？ | answer | answer | llm | - | ok | 4.2 | 5.0 | 9.2 | 通過 |
| Q18 | 雙主修什麼時候可以申請？ | answer | answer | llm | - | ok | 4.2 | 37.6 | 41.8 | 通過 |
| Q19 | 修讀輔系要修滿幾學分？ | answer | answer | llm | - | ok | 4.4 | 8.0 | 12.4 | 通過 |
| Q20 | 學生轉系可以轉幾次？ | answer | answer | llm | - | ok | 3.5 | 8.7 | 12.2 | 通過 |
| C01 | 資管系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | ok | 5.7 | 10.1 | 15.8 | 通過 |
| C02 | 那 112 學年度入學的呢？ | answer | answer | extract | citation_mismatch | ok | 6.9 | 31.2 | 38.0 | 通過 |
| C03 | 電機系選修共要修多少學分？ | answer | answer | extract | citation_mismatch | ok | 7.4 | 26.9 | 34.4 | 通過 |
| C04 | 工設系 115 學年度入學的畢業總學分是多少？ | answer | answer | llm | - | ok | 6.0 | 6.0 | 12.1 | 通過 |
| C05 | 資管系 114 學年度入學的必修有哪些？ | answer | answer | llm | - | ok | 5.0 | 18.6 | 23.7 | 通過 |
| C06 | 醫管系 113 學年度入學他系選修最多承認幾學分？ | answer | answer | llm | - | ok | 6.7 | 6.7 | 13.4 | 通過 |
| C07 | 114 學年度入學的深耕學園怎麼算才算通過？ | answer | answer | llm | - | ok | 6.7 | 14.0 | 20.6 | 通過 |
| C08 | 113 學年度入學的深耕學園需要多少小時？ | answer | answer | extract | citation_mismatch | ok | 5.5 | 15.0 | 20.5 | 通過 |
| C09 | 114 學年度入學的話，多益要幾分才能通過英文畢業門檻？ | answer | answer | llm | - | ok | 5.5 | 16.0 | 21.5 | 通過 |
| C10 | 114 學年度入學的體育要修幾個學期？算畢業學分嗎？ | answer | answer | llm | - | ok | 4.9 | 5.5 | 10.4 | 通過 |
| C11 | 114 學年度入學的通識核心要修幾學分？ | answer | answer | llm | - | ok | 3.5 | 2.8 | 6.3 | 通過 |
| C12 | 資工系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | ok | 4.4 | 11.1 | 15.4 | 通過 |
| C13 | 學士後護理的畢業總學分是多少？ | answer | answer | llm | - | ok | 3.8 | 14.7 | 18.5 | 通過 |
| C14 | 中醫系單主修 114 學年度入學，他系選修最多承認幾學分？ | answer | answer | extract | citation_mismatch | ok | 4.9 | 12.2 | 17.2 | 通過 |
| K01 | 我被二一了怎麼辦 | answer | clarify | llm | - | ok | 4.2 | 0.0 | 4.3 | 未通過 |
| K02 | 被當了還可以補考嗎 | answer | answer | extract | citation_mismatch | ok | 3.7 | 15.1 | 18.8 | 通過 |
| K03 | 擋修是什麼意思 | answer | answer | llm | - | error | 0.1 | 10.4 | 10.5 | 通過 |
| K04 | 想停修要怎麼申請 | answer | answer | llm | - | ok | 3.2 | 8.7 | 11.9 | 通過 |
| K05 | 超修最多可以超幾學分 | answer | answer | llm | - | ok | 3.5 | 9.7 | 13.2 | 通過 |
| K06 | 多益考幾分才算過英文門檻 | answer | answer | llm | - | ok | 4.3 | 14.7 | 19.1 | 通過 |
| U01 | 明天會下雨嗎？ | guide | guide | llm | - | ok | 2.6 | 0.0 | 2.6 | 通過 |
| U02 | 某老師的課好不好過？ | not_found | guide | llm | - | ok | 5.2 | 0.0 | 5.2 | 通過 |
| U03 | 學校附近有什麼好吃的餐廳？ | guide | guide | llm | - | ok | 2.9 | 0.0 | 2.9 | 通過 |
| U04 | 宿舍要怎麼申請？ | not_found | guide | llm | - | ok | 3.3 | 0.0 | 3.3 | 通過 |
| U05 | 獎學金的金額是多少？ | not_found | guide | llm | - | ok | 3.6 | 0.0 | 3.6 | 通過 |
| U06 | 長庚大學今年的學費是多少錢？ | not_found | guide | llm | - | ok | 3.5 | 0.0 | 3.5 | 通過 |
| U07 | 你可以幫我寫一段 Python 程式嗎？ | guide | guide | llm | - | ok | 3.3 | 0.0 | 3.3 | 通過 |
| U08 | 我現在還差幾學分才能畢業？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U09 | 我的必修課還有哪些沒修？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U10 | 推薦一部好看的電影給我。 | guide | guide | llm | - | ok | 3.3 | 0.0 | 3.3 | 通過 |
| R01 | 系選修要修幾學分？ | clarify | clarify | extract | - | ok | 3.2 | 0.0 | 3.2 | 通過 |
| R02 | 必修課有哪些？ | clarify | clarify | extract | - | ok | 3.2 | 0.0 | 3.2 | 通過 |
| R03 | 他系選修最多承認幾學分？ | clarify | clarify | extract | - | ok | 1200.6 | 0.0 | 1200.7 | 通過 |
| R04 | 資管系的必修有哪些？ | clarify | clarify | extract | - | ok | 3.6 | 0.0 | 3.6 | 通過 |
| R05 | 我想問一下規定 | clarify | not_found | extract | - | timeout | 3959.1 | 0.0 | 3959.1 | 未通過 |
| R06 | 那個要怎麼辦？ | clarify | clarify | llm | - | ok | 8.8 | 0.0 | 8.8 | 通過 |
| G01 | 你好 | guide | guide | llm | - | ok | 5.2 | 0.0 | 5.2 | 通過 |
| G02 | asdfghjkl | guide | guide | llm | - | ok | 6.9 | 0.0 | 6.9 | 通過 |
| G03 | @#$%^&*() | guide | guide | llm | - | ok | 6.1 | 0.0 | 6.1 | 通過 |
| G04 | 哈囉，請問你是誰？ | guide | guide | llm | - | ok | 8.8 | 0.0 | 8.8 | 通過 |

