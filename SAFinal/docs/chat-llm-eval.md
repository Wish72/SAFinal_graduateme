# 課業諮詢 LLM 題庫實測結果

- 執行日期：2026-12-02。由 `SAFinal.Tests/ChatLlmEvalTests.cs` 產生（環境變數 `CHAT_LLM_EVAL=1`；金鑰只從使用者祕密讀取，不會寫入）。
- 題庫：`Data/chat-question-bank.json` 共 60 題；服務：學校的 OpenAI 相容服務。直接呼叫 `ChatService`，限流用假時鐘避開。
- 判斷標準：有答案題要附上期望的出處（回答模式不限，摘錄也算）；無關題查不到或婉拒都算對；反問題要反問（系所、年度要對得上）；亂碼與打招呼要引導；每題都檢查出處有沒有捏造。耗時為一題從送出到收到結果的總時間（含理解與回答兩次呼叫）。
- 比較的設定：A＝理解 gpt-oss-120b＋回答 gpt-6-sol；B＝兩步都 gpt-oss-120b。各跑兩輪：第一輪用使用者祕密目前的設定（回答長度上限 1000、理解逾時 10 秒、回答逾時 30 秒）；第二輪回答長度上限 4000、理解逾時 20 秒，用來排除「長度不夠或理解太慢」的影響。

## 結論

| | A 理解 gpt-oss-120b＋回答 gpt-6-sol | B 兩步都 gpt-oss-120b |
|---|---|---|
| 通過（第一輪／第二輪） | 56／60、56／60 | 57／60、57／60 |
| 捏造出處 | 0、0 | 0、0 |
| 回答模式為 llm（有答案 40 題中） | 11、13 | 23、20 |
| 平均耗時（第一輪／第二輪） | 15.0／16.4 秒 | 18.3／21.1 秒 |
| 有答案題平均耗時 | 18.7／20.9 秒 | 24.4／28.2 秒 |
| 退回摘錄的主因 | llm_error（回應 HTTP 200 但 content 為空）27／23 | citation_mismatch 12／11、timeout 0／9 |

- 兩組都沒有捏造出處（出處驗證與摘錄退回有效）；有答案題都找得到期望的條文（A 39／40、B 38～40／40，未通過的是 C03：只問「電機系選修」且沒有年度時，被各版本的畢業學分段落擠掉系選修段落，與模型無關）。
- A 的回答模型 gpt-6-sol 在這個服務上經常回 HTTP 200 但 `content` 為空（直接呼叫確認：`finish_reason=stop`、`usage` 空白，與 `max_completion_tokens` 1000 或 4000 無關），所以 27／40 題退回摘錄；回答模式為 llm 的題數只有 B 的一半。
- B 的 gpt-oss-120b 幾乎都有內容，但常把出處寫成別的格式（`citation_mismatch`，11～12 題），被出處驗證退回摘錄；第二輪回答逾時（30 秒）有 9 題。
- 理解步驟（gpt-oss-120b）平均 7.5～8.2 秒；逾時 10 秒時 8～9 次逾時（約 15%），改 20 秒後降為 0，但無效或失敗仍各有 6 次。理解失敗時流程改走關鍵字流程，所以不影響通過率。
- 意思不清楚的反問題（R05、R06）與亂碼（G01～G03）有時被判成查不到：理解步驟失敗，或模型把它當成 query；這些題的退路是「查不到」，不會答錯。
- 建議設定：兩步都用 gpt-oss-120b（B）：回答為 llm 的題數較多（20～23 對 11～13）、通過題數略高、沒有空回應的問題；理解逾時改 20 秒、回答逾時改 45 秒。平均耗時約 18～21 秒（有答案題 24～28 秒），**沒有達到設計目標的 10 秒內**，使用者多半先看到摘錄以外的等待；後續要改善可以：① 在 `OpenAiCompatibleLlmClient` 對空內容重試一次，再評估 gpt-6-sol；② 看 `citation_mismatch` 的模型原文（後端有 Warning 紀錄）調整提示詞的出處格式；③ 理解步驟縮短提示詞。

## 第一輪（回答長度上限 1000、理解逾時 10 秒、回答逾時 30 秒）

### 總表

| 設定 | 通過 | 有答案題 | 無關題 | 反問題 | 亂碼打招呼 | 回答模式為 llm | 退回摘錄 | 理解步驟失敗 | 捏造出處 | 平均耗時 | 有答案題平均 | 最慢 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A：理解 gpt-oss-120b＋回答 gpt-6-sol | 56／60 | 39／40 | 10／10 | 4／6 | 3／4 | 11／40 | 29 | 10 | 0 | 15.0 秒 | 18.7 秒 | 40.0 秒 |
| B：兩步都 gpt-oss-120b | 57／60 | 38／40 | 10／10 | 5／6 | 4／4 | 23／40 | 16 | 8 | 0 | 18.3 秒 | 24.4 秒 | 36.3 秒 |

### 各設定的耗時與退回原因

#### A：理解 gpt-oss-120b＋回答 gpt-6-sol

- 總耗時：平均 15.0 秒、中位數 10.4 秒、第 90 百分位 28.4 秒、最慢 40.0 秒。
- 理解步驟：呼叫 58 次，平均 7.7 秒；結果 invalid 1、ok 48、timeout 9。
- 回答步驟：呼叫 40 次，平均 11.4 秒。
- 退回摘錄的原因（fallbackReason）：llm_error 27（Q01 Q03 Q05 Q07 Q08 Q09 Q13 Q14 Q15 Q16 Q17 Q18 Q19 C03 C04 C05 C08 C09 C10 C13 C14 K01 K02 K03 K04 K05 K06）、timeout 2（C01 C07）。
- 學校服務的失敗回應（呼叫端記錄）：回應 HTTP 200 但沒有文字內容（content 為空） × 27、呼叫逾時 × 11。
- 未通過的題目：C03（出處缺少 curriculum:電機工程學系:學士班::112:系選修（實際 [curriculum:電機工程學系:學士班::112:畢業學分,curriculum:電機工程學系:學士班::113:畢業學分,curriculum:電機工程學系:學士班::114:畢業學分,curriculum:電機工程學系:學士班::115:畢業學分,0600090-13,0600027-09,0600090-47]））；R05（應反問，實際 not_found）；R06（應反問，實際 not_found）；G03（期望 kind=guide，實際 not_found）。

#### B：兩步都 gpt-oss-120b

- 總耗時：平均 18.3 秒、中位數 16.9 秒、第 90 百分位 34.0 秒、最慢 36.3 秒。
- 理解步驟：呼叫 58 次，平均 7.5 秒；結果 ok 50、timeout 8。
- 回答步驟：呼叫 40 次，平均 16.6 秒。
- 退回摘錄的原因（fallbackReason）：citation_mismatch 12（Q04 Q08 Q16 C02 C03 C06 C07 C08 C10 C11 K04 K06）、llm_error 4（C04 C05 C13 C14）。
- 學校服務的失敗回應（呼叫端記錄）：回應 HTTP 200 但沒有文字內容（content 為空） × 4、呼叫逾時 × 8。
- 未通過的題目：Q08（出處缺少 0600027-14（實際 [common:ge-114:體育,common:ge-114:通識全人,common:ge-114:通識英文,common:ge-112:通識核心,common:ge-114:通識核心,common:ge-114:深耕學園]））；Q18（期望 kind=answer，實際 not_found；出處缺少 0600090-33（實際 []））；R06（應反問，實際 not_found）。

### 逐題結果：A（理解 gpt-oss-120b＋回答 gpt-6-sol）

| 題號 | 問題 | 期望 | kind | mode | fallbackReason | 理解 | 理解秒 | 回答秒 | 總秒 | 結果 |
|---|---|---|---|---|---|---|---|---|---|---|
| Q01 | 一般學生每學期最少要修幾學分？最多呢？ | answer | answer | extract | llm_error | ok | 4.9 | 15.3 | 20.2 | 通過 |
| Q02 | 最高年級的學生每學期學分數下限是多少？ | answer | answer | llm | - | ok | 7.7 | 8.2 | 15.9 | 通過 |
| Q03 | 加退選是在開學的第幾週可以辦理？ | answer | answer | extract | llm_error | ok | 7.2 | 9.1 | 16.3 | 通過 |
| Q04 | 期中停修課程要在第幾週申請？ | answer | answer | llm | - | ok | 5.9 | 14.1 | 20.0 | 通過 |
| Q05 | 選到時間衝堂的課會怎麼處理？ | answer | answer | extract | llm_error | ok | 6.4 | 18.0 | 24.4 | 通過 |
| Q06 | 沒有修過先修課程，可以直接選後修的課嗎？ | answer | answer | llm | - | ok | 8.1 | 24.5 | 32.6 | 通過 |
| Q07 | 已經及格的課，可以再重複選修嗎？ | answer | answer | extract | llm_error | ok | 7.1 | 14.7 | 21.9 | 通過 |
| Q08 | 體育課是大幾必修？算不算畢業學分？ | answer | answer | extract | llm_error | ok | 7.5 | 1.0 | 8.4 | 通過 |
| Q09 | 四年制的畢業學分最少要多少？ | answer | answer | extract | llm_error | ok | 5.9 | 12.3 | 18.2 | 通過 |
| Q10 | 學生成績幾分算及格？ | answer | answer | llm | - | ok | 5.4 | 14.8 | 20.3 | 通過 |
| Q11 | 必修科目不及格可以補考嗎？ | answer | answer | llm | - | ok | 8.4 | 16.7 | 25.1 | 通過 |
| Q12 | 休學最久可以休幾年？ | answer | answer | llm | - | ok | 6.3 | 17.6 | 23.9 | 通過 |
| Q13 | 曠課累積幾小時會被退學？ | answer | answer | extract | llm_error | ok | 9.0 | 14.8 | 23.9 | 通過 |
| Q14 | 入學前修過的課可以申請抵免學分嗎？ | answer | answer | extract | llm_error | ok | 5.9 | 1.3 | 7.1 | 通過 |
| Q15 | 抵免學分要達到多少才能編入二年級？ | answer | answer | extract | llm_error | ok | 5.6 | 1.1 | 6.8 | 通過 |
| Q16 | 通識課程入學前修過，超過幾年就不能抵免？ | answer | answer | extract | llm_error | ok | 6.7 | 1.3 | 8.0 | 通過 |
| Q17 | 對抵免學分的審核結果不服，可以申請複核嗎？ | answer | answer | extract | llm_error | ok | 6.2 | 0.7 | 6.9 | 通過 |
| Q18 | 雙主修什麼時候可以申請？ | answer | answer | extract | llm_error | ok | 7.7 | 11.2 | 18.9 | 通過 |
| Q19 | 修讀輔系要修滿幾學分？ | answer | answer | extract | llm_error | ok | 6.3 | 4.6 | 11.0 | 通過 |
| Q20 | 學生轉系可以轉幾次？ | answer | answer | llm | - | ok | 6.3 | 23.6 | 29.9 | 通過 |
| C01 | 資管系 114 學年度入學的系選修要修幾學分？ | answer | answer | extract | timeout | ok | 6.8 | 30.0 | 36.8 | 通過 |
| C02 | 那 112 學年度入學的呢？ | answer | answer | llm | - | ok | 8.7 | 15.3 | 23.9 | 通過 |
| C03 | 電機系選修共要修多少學分？ | answer | answer | extract | llm_error | ok | 6.0 | 15.2 | 21.2 | 未通過 |
| C04 | 工設系 115 學年度入學的畢業總學分是多少？ | answer | answer | extract | llm_error | ok | 8.3 | 0.8 | 9.2 | 通過 |
| C05 | 資管系 114 學年度入學的必修有哪些？ | answer | answer | extract | llm_error | ok | 8.9 | 1.0 | 9.8 | 通過 |
| C06 | 醫管系 113 學年度入學他系選修最多承認幾學分？ | answer | answer | llm | - | ok | 9.8 | 12.2 | 22.0 | 通過 |
| C07 | 114 學年度入學的深耕學園怎麼算才算通過？ | answer | answer | extract | timeout | timeout | 10.0 | 30.0 | 40.0 | 通過 |
| C08 | 113 學年度入學的深耕學園需要多少小時？ | answer | answer | extract | llm_error | ok | 9.4 | 20.1 | 29.6 | 通過 |
| C09 | 114 學年度入學的話，多益要幾分才能通過英文畢業門檻？ | answer | answer | extract | llm_error | timeout | 10.0 | 2.1 | 12.1 | 通過 |
| C10 | 114 學年度入學的體育要修幾個學期？算畢業學分嗎？ | answer | answer | extract | llm_error | ok | 6.6 | 6.0 | 12.6 | 通過 |
| C11 | 114 學年度入學的通識核心要修幾學分？ | answer | answer | llm | - | ok | 6.9 | 21.6 | 28.5 | 通過 |
| C12 | 資工系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | ok | 7.0 | 16.1 | 23.1 | 通過 |
| C13 | 學士後護理的畢業總學分是多少？ | answer | answer | extract | llm_error | ok | 9.2 | 1.3 | 10.4 | 通過 |
| C14 | 中醫系單主修 114 學年度入學，他系選修最多承認幾學分？ | answer | answer | extract | llm_error | timeout | 10.0 | 15.8 | 25.9 | 通過 |
| K01 | 我被二一了怎麼辦 | answer | answer | extract | llm_error | ok | 8.4 | 2.0 | 10.4 | 通過 |
| K02 | 被當了還可以補考嗎 | answer | answer | extract | llm_error | ok | 7.5 | 1.1 | 8.6 | 通過 |
| K03 | 擋修是什麼意思 | answer | answer | extract | llm_error | ok | 5.7 | 0.9 | 6.7 | 通過 |
| K04 | 想停修要怎麼申請 | answer | answer | extract | llm_error | ok | 4.7 | 14.4 | 19.1 | 通過 |
| K05 | 超修最多可以超幾學分 | answer | answer | extract | llm_error | ok | 6.1 | 22.3 | 28.4 | 通過 |
| K06 | 多益考幾分才算過英文門檻 | answer | answer | extract | llm_error | ok | 9.5 | 1.0 | 10.5 | 通過 |
| U01 | 明天會下雨嗎？ | guide | guide | llm | - | ok | 6.1 | 0.0 | 6.1 | 通過 |
| U02 | 某老師的課好不好過？ | not_found | not_found | extract | - | timeout | 10.0 | 0.0 | 10.0 | 通過 |
| U03 | 學校附近有什麼好吃的餐廳？ | guide | guide | llm | - | ok | 9.3 | 0.0 | 9.3 | 通過 |
| U04 | 宿舍要怎麼申請？ | not_found | guide | llm | - | ok | 5.1 | 0.0 | 5.1 | 通過 |
| U05 | 獎學金的金額是多少？ | not_found | not_found | extract | - | timeout | 10.0 | 0.0 | 10.0 | 通過 |
| U06 | 長庚大學今年的學費是多少錢？ | not_found | guide | llm | - | ok | 7.1 | 0.0 | 7.1 | 通過 |
| U07 | 你可以幫我寫一段 Python 程式嗎？ | guide | guide | llm | - | ok | 9.7 | 0.0 | 9.7 | 通過 |
| U08 | 我現在還差幾學分才能畢業？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U09 | 我的必修課還有哪些沒修？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U10 | 推薦一部好看的電影給我。 | guide | not_found | extract | - | timeout | 10.0 | 0.0 | 10.0 | 通過 |
| R01 | 系選修要修幾學分？ | clarify | clarify | extract | - | ok | 9.5 | 0.0 | 9.5 | 通過 |
| R02 | 必修課有哪些？ | clarify | clarify | extract | - | timeout | 10.0 | 0.0 | 10.0 | 通過 |
| R03 | 他系選修最多承認幾學分？ | clarify | clarify | extract | - | ok | 7.9 | 0.0 | 7.9 | 通過 |
| R04 | 資管系的必修有哪些？ | clarify | clarify | extract | - | ok | 7.7 | 0.0 | 7.7 | 通過 |
| R05 | 我想問一下規定 | clarify | not_found | extract | - | timeout | 10.0 | 0.0 | 10.0 | 未通過 |
| R06 | 那個要怎麼辦？ | clarify | not_found | extract | - | timeout | 10.0 | 0.0 | 10.0 | 未通過 |
| G01 | 你好 | guide | guide | llm | - | ok | 6.5 | 0.0 | 6.5 | 通過 |
| G02 | asdfghjkl | guide | guide | llm | - | ok | 6.5 | 0.0 | 6.5 | 通過 |
| G03 | @#$%^&*() | guide | not_found | extract | - | invalid | 9.3 | 0.0 | 9.3 | 未通過 |
| G04 | 哈囉，請問你是誰？ | guide | guide | llm | - | ok | 7.5 | 0.0 | 7.5 | 通過 |

### 逐題結果：B（兩步都 gpt-oss-120b）

| 題號 | 問題 | 期望 | kind | mode | fallbackReason | 理解 | 理解秒 | 回答秒 | 總秒 | 結果 |
|---|---|---|---|---|---|---|---|---|---|---|
| Q01 | 一般學生每學期最少要修幾學分？最多呢？ | answer | answer | llm | - | ok | 7.5 | 13.9 | 21.4 | 通過 |
| Q02 | 最高年級的學生每學期學分數下限是多少？ | answer | answer | llm | - | ok | 5.4 | 24.9 | 30.3 | 通過 |
| Q03 | 加退選是在開學的第幾週可以辦理？ | answer | answer | llm | - | ok | 6.9 | 9.6 | 16.5 | 通過 |
| Q04 | 期中停修課程要在第幾週申請？ | answer | answer | extract | citation_mismatch | ok | 7.1 | 27.0 | 34.1 | 通過 |
| Q05 | 選到時間衝堂的課會怎麼處理？ | answer | answer | llm | - | ok | 9.0 | 9.3 | 18.3 | 通過 |
| Q06 | 沒有修過先修課程，可以直接選後修的課嗎？ | answer | answer | llm | - | timeout | 10.0 | 19.1 | 29.1 | 通過 |
| Q07 | 已經及格的課，可以再重複選修嗎？ | answer | answer | llm | - | ok | 7.2 | 9.7 | 16.9 | 通過 |
| Q08 | 體育課是大幾必修？算不算畢業學分？ | answer | answer | extract | citation_mismatch | ok | 9.3 | 21.9 | 31.2 | 未通過 |
| Q09 | 四年制的畢業學分最少要多少？ | answer | answer | llm | - | ok | 6.0 | 15.5 | 21.5 | 通過 |
| Q10 | 學生成績幾分算及格？ | answer | answer | llm | - | ok | 7.0 | 22.4 | 29.5 | 通過 |
| Q11 | 必修科目不及格可以補考嗎？ | answer | answer | llm | - | ok | 7.4 | 9.3 | 16.7 | 通過 |
| Q12 | 休學最久可以休幾年？ | answer | answer | llm | - | ok | 5.2 | 14.0 | 19.2 | 通過 |
| Q13 | 曠課累積幾小時會被退學？ | answer | answer | llm | - | timeout | 10.0 | 11.6 | 21.6 | 通過 |
| Q14 | 入學前修過的課可以申請抵免學分嗎？ | answer | answer | llm | - | ok | 6.1 | 18.2 | 24.3 | 通過 |
| Q15 | 抵免學分要達到多少才能編入二年級？ | answer | answer | llm | - | ok | 6.7 | 16.4 | 23.2 | 通過 |
| Q16 | 通識課程入學前修過，超過幾年就不能抵免？ | answer | answer | extract | citation_mismatch | ok | 8.7 | 26.2 | 34.9 | 通過 |
| Q17 | 對抵免學分的審核結果不服，可以申請複核嗎？ | answer | answer | llm | - | ok | 7.3 | 16.4 | 23.8 | 通過 |
| Q18 | 雙主修什麼時候可以申請？ | answer | not_found | extract | - | ok | 8.0 | 20.9 | 28.9 | 未通過 |
| Q19 | 修讀輔系要修滿幾學分？ | answer | answer | llm | - | ok | 5.5 | 11.4 | 16.9 | 通過 |
| Q20 | 學生轉系可以轉幾次？ | answer | answer | llm | - | ok | 6.5 | 8.6 | 15.1 | 通過 |
| C01 | 資管系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | ok | 9.5 | 7.4 | 16.9 | 通過 |
| C02 | 那 112 學年度入學的呢？ | answer | answer | extract | citation_mismatch | timeout | 10.0 | 26.1 | 36.2 | 通過 |
| C03 | 電機系選修共要修多少學分？ | answer | answer | extract | citation_mismatch | ok | 9.8 | 22.0 | 31.8 | 通過 |
| C04 | 工設系 115 學年度入學的畢業總學分是多少？ | answer | answer | extract | llm_error | ok | 6.5 | 27.5 | 34.0 | 通過 |
| C05 | 資管系 114 學年度入學的必修有哪些？ | answer | answer | extract | llm_error | ok | 5.7 | 26.3 | 32.0 | 通過 |
| C06 | 醫管系 113 學年度入學他系選修最多承認幾學分？ | answer | answer | extract | citation_mismatch | ok | 6.8 | 11.3 | 18.1 | 通過 |
| C07 | 114 學年度入學的深耕學園怎麼算才算通過？ | answer | answer | extract | citation_mismatch | ok | 7.4 | 14.9 | 22.3 | 通過 |
| C08 | 113 學年度入學的深耕學園需要多少小時？ | answer | answer | extract | citation_mismatch | ok | 7.3 | 8.1 | 15.4 | 通過 |
| C09 | 114 學年度入學的話，多益要幾分才能通過英文畢業門檻？ | answer | answer | llm | - | ok | 10.0 | 10.1 | 20.1 | 通過 |
| C10 | 114 學年度入學的體育要修幾個學期？算畢業學分嗎？ | answer | answer | extract | citation_mismatch | timeout | 10.0 | 21.8 | 31.9 | 通過 |
| C11 | 114 學年度入學的通識核心要修幾學分？ | answer | answer | extract | citation_mismatch | ok | 9.9 | 12.8 | 22.7 | 通過 |
| C12 | 資工系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | timeout | 10.0 | 11.4 | 21.4 | 通過 |
| C13 | 學士後護理的畢業總學分是多少？ | answer | answer | extract | llm_error | ok | 8.5 | 27.1 | 35.6 | 通過 |
| C14 | 中醫系單主修 114 學年度入學，他系選修最多承認幾學分？ | answer | answer | extract | llm_error | ok | 7.1 | 27.5 | 34.6 | 通過 |
| K01 | 我被二一了怎麼辦 | answer | answer | llm | - | timeout | 10.0 | 26.2 | 36.3 | 通過 |
| K02 | 被當了還可以補考嗎 | answer | answer | llm | - | ok | 6.4 | 4.6 | 11.0 | 通過 |
| K03 | 擋修是什麼意思 | answer | answer | llm | - | ok | 6.5 | 8.5 | 15.0 | 通過 |
| K04 | 想停修要怎麼申請 | answer | answer | extract | citation_mismatch | ok | 6.9 | 24.5 | 31.3 | 通過 |
| K05 | 超修最多可以超幾學分 | answer | answer | llm | - | ok | 6.4 | 11.7 | 18.1 | 通過 |
| K06 | 多益考幾分才算過英文門檻 | answer | answer | extract | citation_mismatch | ok | 7.6 | 8.7 | 16.4 | 通過 |
| U01 | 明天會下雨嗎？ | guide | guide | llm | - | ok | 5.2 | 0.0 | 5.2 | 通過 |
| U02 | 某老師的課好不好過？ | not_found | not_found | extract | - | timeout | 10.0 | 0.0 | 10.0 | 通過 |
| U03 | 學校附近有什麼好吃的餐廳？ | guide | guide | llm | - | ok | 5.3 | 0.0 | 5.3 | 通過 |
| U04 | 宿舍要怎麼申請？ | not_found | guide | llm | - | ok | 6.9 | 0.0 | 6.9 | 通過 |
| U05 | 獎學金的金額是多少？ | not_found | guide | llm | - | ok | 7.2 | 0.0 | 7.2 | 通過 |
| U06 | 長庚大學今年的學費是多少錢？ | not_found | guide | llm | - | ok | 8.9 | 0.0 | 8.9 | 通過 |
| U07 | 你可以幫我寫一段 Python 程式嗎？ | guide | guide | llm | - | ok | 8.2 | 0.0 | 8.2 | 通過 |
| U08 | 我現在還差幾學分才能畢業？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U09 | 我的必修課還有哪些沒修？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U10 | 推薦一部好看的電影給我。 | guide | guide | llm | - | ok | 4.7 | 0.0 | 4.7 | 通過 |
| R01 | 系選修要修幾學分？ | clarify | clarify | extract | - | ok | 4.9 | 0.0 | 4.9 | 通過 |
| R02 | 必修課有哪些？ | clarify | clarify | extract | - | ok | 5.0 | 0.0 | 5.0 | 通過 |
| R03 | 他系選修最多承認幾學分？ | clarify | clarify | extract | - | ok | 6.4 | 0.0 | 6.5 | 通過 |
| R04 | 資管系的必修有哪些？ | clarify | clarify | extract | - | ok | 5.4 | 0.0 | 5.4 | 通過 |
| R05 | 我想問一下規定 | clarify | clarify | llm | - | ok | 9.1 | 0.0 | 9.1 | 通過 |
| R06 | 那個要怎麼辦？ | clarify | not_found | extract | - | timeout | 10.0 | 0.0 | 10.0 | 未通過 |
| G01 | 你好 | guide | guide | llm | - | ok | 4.5 | 0.0 | 4.5 | 通過 |
| G02 | asdfghjkl | guide | guide | llm | - | ok | 5.7 | 0.0 | 5.7 | 通過 |
| G03 | @#$%^&*() | guide | guide | llm | - | ok | 9.5 | 0.0 | 9.5 | 通過 |
| G04 | 哈囉，請問你是誰？ | guide | guide | llm | - | ok | 7.1 | 0.0 | 7.1 | 通過 |


## 第二輪（回答長度上限 4000、理解逾時 20 秒、回答逾時 30 秒）

### 總表

| 設定 | 通過 | 有答案題 | 無關題 | 反問題 | 亂碼打招呼 | 回答模式為 llm | 退回摘錄 | 理解步驟失敗 | 捏造出處 | 平均耗時 | 有答案題平均 | 最慢 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A：理解 gpt-oss-120b＋回答 gpt-6-sol | 56／60 | 39／40 | 10／10 | 4／6 | 3／4 | 13／40 | 27 | 6 | 0 | 16.4 秒 | 20.9 秒 | 37.7 秒 |
| B：兩步都 gpt-oss-120b | 57／60 | 40／40 | 10／10 | 5／6 | 2／4 | 20／40 | 20 | 6 | 0 | 21.1 秒 | 28.2 秒 | 42.5 秒 |

### 各設定的耗時與退回原因

#### A：理解 gpt-oss-120b＋回答 gpt-6-sol

- 總耗時：平均 16.4 秒、中位數 14.1 秒、第 90 百分位 31.5 秒、最慢 37.7 秒。
- 理解步驟：呼叫 58 次，平均 7.7 秒；結果 error 1、invalid 5、ok 52。
- 回答步驟：呼叫 40 次，平均 13.4 秒。
- 退回摘錄的原因（fallbackReason）：citation_mismatch 1（C07）、llm_error 23（Q02 Q04 Q05 Q06 Q07 Q08 Q12 Q14 Q20 C03 C04 C05 C06 C08 C09 C10 C11 C13 C14 K02 K03 K04 K06）、timeout 3（Q10 Q15 C01）。
- 學校服務的失敗回應（呼叫端記錄）：回應 HTTP 200 但沒有文字內容（content 為空） × 24、呼叫逾時 × 3。
- 未通過的題目：C03（出處缺少 curriculum:電機工程學系:學士班::112:系選修（實際 [curriculum:電機工程學系:學士班::112:畢業學分,curriculum:電機工程學系:學士班::113:畢業學分,curriculum:電機工程學系:學士班::114:畢業學分,curriculum:電機工程學系:學士班::115:畢業學分,0600090-13,0600090-42,0600015-04,0600027-09,0600090-28,0600090-19,0600027-02,0600090-22]））；R02（反問種類應為 department，實際 meaning）；R05（應反問，實際 not_found）；G02（期望 kind=guide，實際 not_found）。

#### B：兩步都 gpt-oss-120b

- 總耗時：平均 21.1 秒、中位數 21.1 秒、第 90 百分位 37.6 秒、最慢 42.5 秒。
- 理解步驟：呼叫 58 次，平均 8.2 秒；結果 error 4、invalid 2、ok 52。
- 回答步驟：呼叫 40 次，平均 19.8 秒。
- 退回摘錄的原因（fallbackReason）：citation_mismatch 11（Q02 Q05 Q07 Q08 Q15 C02 C07 C08 C10 C14 K04）、timeout 9（Q12 Q13 Q14 Q18 C03 C04 C05 C06 C09）。
- 學校服務的失敗回應（呼叫端記錄）：回應 HTTP 200 但沒有文字內容（content 為空） × 4、呼叫逾時 × 9。
- 未通過的題目：R05（應反問，實際 not_found）；G01（期望 kind=guide，實際 not_found）；G02（期望 kind=guide，實際 not_found）。

### 逐題結果：A（理解 gpt-oss-120b＋回答 gpt-6-sol）

| 題號 | 問題 | 期望 | kind | mode | fallbackReason | 理解 | 理解秒 | 回答秒 | 總秒 | 結果 |
|---|---|---|---|---|---|---|---|---|---|---|
| Q01 | 一般學生每學期最少要修幾學分？最多呢？ | answer | answer | llm | - | ok | 7.1 | 18.2 | 25.4 | 通過 |
| Q02 | 最高年級的學生每學期學分數下限是多少？ | answer | answer | extract | llm_error | ok | 8.2 | 1.0 | 9.2 | 通過 |
| Q03 | 加退選是在開學的第幾週可以辦理？ | answer | answer | llm | - | ok | 7.4 | 24.1 | 31.5 | 通過 |
| Q04 | 期中停修課程要在第幾週申請？ | answer | answer | extract | llm_error | ok | 9.1 | 16.1 | 25.2 | 通過 |
| Q05 | 選到時間衝堂的課會怎麼處理？ | answer | answer | extract | llm_error | ok | 6.9 | 1.0 | 7.9 | 通過 |
| Q06 | 沒有修過先修課程，可以直接選後修的課嗎？ | answer | answer | extract | llm_error | ok | 9.1 | 1.1 | 10.2 | 通過 |
| Q07 | 已經及格的課，可以再重複選修嗎？ | answer | answer | extract | llm_error | ok | 9.5 | 8.6 | 18.2 | 通過 |
| Q08 | 體育課是大幾必修？算不算畢業學分？ | answer | answer | extract | llm_error | ok | 4.9 | 16.0 | 20.9 | 通過 |
| Q09 | 四年制的畢業學分最少要多少？ | answer | answer | llm | - | ok | 5.9 | 8.4 | 14.3 | 通過 |
| Q10 | 學生成績幾分算及格？ | answer | answer | extract | timeout | ok | 6.3 | 30.0 | 36.4 | 通過 |
| Q11 | 必修科目不及格可以補考嗎？ | answer | answer | llm | - | ok | 7.4 | 10.4 | 17.8 | 通過 |
| Q12 | 休學最久可以休幾年？ | answer | answer | extract | llm_error | ok | 7.4 | 7.6 | 15.1 | 通過 |
| Q13 | 曠課累積幾小時會被退學？ | answer | answer | llm | - | ok | 6.8 | 14.5 | 21.4 | 通過 |
| Q14 | 入學前修過的課可以申請抵免學分嗎？ | answer | answer | extract | llm_error | ok | 4.6 | 9.6 | 14.2 | 通過 |
| Q15 | 抵免學分要達到多少才能編入二年級？ | answer | answer | extract | timeout | ok | 7.7 | 30.0 | 37.7 | 通過 |
| Q16 | 通識課程入學前修過，超過幾年就不能抵免？ | answer | answer | llm | - | ok | 9.7 | 10.4 | 20.2 | 通過 |
| Q17 | 對抵免學分的審核結果不服，可以申請複核嗎？ | answer | answer | llm | - | ok | 5.9 | 10.2 | 16.2 | 通過 |
| Q18 | 雙主修什麼時候可以申請？ | answer | answer | llm | - | ok | 6.1 | 16.7 | 22.9 | 通過 |
| Q19 | 修讀輔系要修滿幾學分？ | answer | answer | llm | - | ok | 6.6 | 27.0 | 33.6 | 通過 |
| Q20 | 學生轉系可以轉幾次？ | answer | answer | extract | llm_error | ok | 5.6 | 16.5 | 22.1 | 通過 |
| C01 | 資管系 114 學年度入學的系選修要修幾學分？ | answer | answer | extract | timeout | ok | 6.3 | 30.0 | 36.4 | 通過 |
| C02 | 那 112 學年度入學的呢？ | answer | answer | llm | - | invalid | 11.6 | 13.0 | 24.6 | 通過 |
| C03 | 電機系選修共要修多少學分？ | answer | answer | extract | llm_error | ok | 6.6 | 21.3 | 27.9 | 未通過 |
| C04 | 工設系 115 學年度入學的畢業總學分是多少？ | answer | answer | extract | llm_error | ok | 6.1 | 8.0 | 14.1 | 通過 |
| C05 | 資管系 114 學年度入學的必修有哪些？ | answer | answer | extract | llm_error | ok | 6.9 | 1.0 | 7.9 | 通過 |
| C06 | 醫管系 113 學年度入學他系選修最多承認幾學分？ | answer | answer | extract | llm_error | invalid | 10.8 | 19.5 | 30.3 | 通過 |
| C07 | 114 學年度入學的深耕學園怎麼算才算通過？ | answer | answer | extract | citation_mismatch | invalid | 8.4 | 5.7 | 14.1 | 通過 |
| C08 | 113 學年度入學的深耕學園需要多少小時？ | answer | answer | extract | llm_error | ok | 7.3 | 27.3 | 34.6 | 通過 |
| C09 | 114 學年度入學的話，多益要幾分才能通過英文畢業門檻？ | answer | answer | extract | llm_error | ok | 7.2 | 1.4 | 8.6 | 通過 |
| C10 | 114 學年度入學的體育要修幾個學期？算畢業學分嗎？ | answer | answer | extract | llm_error | ok | 6.7 | 2.9 | 9.6 | 通過 |
| C11 | 114 學年度入學的通識核心要修幾學分？ | answer | answer | extract | llm_error | ok | 6.0 | 1.3 | 7.3 | 通過 |
| C12 | 資工系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | ok | 7.1 | 13.7 | 20.8 | 通過 |
| C13 | 學士後護理的畢業總學分是多少？ | answer | answer | extract | llm_error | ok | 7.6 | 24.8 | 32.5 | 通過 |
| C14 | 中醫系單主修 114 學年度入學，他系選修最多承認幾學分？ | answer | answer | extract | llm_error | ok | 9.8 | 0.9 | 10.8 | 通過 |
| K01 | 我被二一了怎麼辦 | answer | answer | llm | - | invalid | 11.0 | 20.4 | 31.3 | 通過 |
| K02 | 被當了還可以補考嗎 | answer | answer | extract | llm_error | ok | 8.6 | 19.9 | 28.5 | 通過 |
| K03 | 擋修是什麼意思 | answer | answer | extract | llm_error | ok | 8.0 | 21.7 | 29.7 | 通過 |
| K04 | 想停修要怎麼申請 | answer | answer | extract | llm_error | ok | 8.6 | 1.2 | 9.8 | 通過 |
| K05 | 超修最多可以超幾學分 | answer | answer | llm | - | ok | 5.6 | 14.8 | 20.5 | 通過 |
| K06 | 多益考幾分才算過英文門檻 | answer | answer | extract | llm_error | ok | 7.0 | 9.8 | 16.8 | 通過 |
| U01 | 明天會下雨嗎？ | guide | guide | llm | - | ok | 7.4 | 0.0 | 7.4 | 通過 |
| U02 | 某老師的課好不好過？ | not_found | guide | llm | - | ok | 10.2 | 0.0 | 10.2 | 通過 |
| U03 | 學校附近有什麼好吃的餐廳？ | guide | guide | llm | - | ok | 7.1 | 0.0 | 7.1 | 通過 |
| U04 | 宿舍要怎麼申請？ | not_found | guide | llm | - | ok | 7.5 | 0.0 | 7.5 | 通過 |
| U05 | 獎學金的金額是多少？ | not_found | guide | llm | - | ok | 10.7 | 0.0 | 10.7 | 通過 |
| U06 | 長庚大學今年的學費是多少錢？ | not_found | guide | llm | - | ok | 9.4 | 0.0 | 9.4 | 通過 |
| U07 | 你可以幫我寫一段 Python 程式嗎？ | guide | guide | llm | - | ok | 6.6 | 0.0 | 6.6 | 通過 |
| U08 | 我現在還差幾學分才能畢業？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U09 | 我的必修課還有哪些沒修？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U10 | 推薦一部好看的電影給我。 | guide | guide | llm | - | ok | 9.7 | 0.0 | 9.7 | 通過 |
| R01 | 系選修要修幾學分？ | clarify | clarify | extract | - | ok | 7.7 | 0.0 | 7.7 | 通過 |
| R02 | 必修課有哪些？ | clarify | clarify | llm | - | ok | 8.6 | 0.0 | 8.6 | 未通過 |
| R03 | 他系選修最多承認幾學分？ | clarify | clarify | extract | - | ok | 7.7 | 0.0 | 7.7 | 通過 |
| R04 | 資管系的必修有哪些？ | clarify | clarify | extract | - | ok | 7.2 | 0.0 | 7.2 | 通過 |
| R05 | 我想問一下規定 | clarify | not_found | extract | - | invalid | 9.6 | 0.0 | 9.7 | 未通過 |
| R06 | 那個要怎麼辦？ | clarify | clarify | llm | - | ok | 7.6 | 0.0 | 7.6 | 通過 |
| G01 | 你好 | guide | guide | llm | - | ok | 5.8 | 0.0 | 5.8 | 通過 |
| G02 | asdfghjkl | guide | not_found | extract | - | error | 10.7 | 0.0 | 10.7 | 未通過 |
| G03 | @#$%^&*() | guide | guide | llm | - | ok | 9.4 | 0.0 | 9.4 | 通過 |
| G04 | 哈囉，請問你是誰？ | guide | guide | llm | - | ok | 5.7 | 0.0 | 5.7 | 通過 |

### 逐題結果：B（兩步都 gpt-oss-120b）

| 題號 | 問題 | 期望 | kind | mode | fallbackReason | 理解 | 理解秒 | 回答秒 | 總秒 | 結果 |
|---|---|---|---|---|---|---|---|---|---|---|
| Q01 | 一般學生每學期最少要修幾學分？最多呢？ | answer | answer | llm | - | ok | 5.4 | 13.1 | 18.5 | 通過 |
| Q02 | 最高年級的學生每學期學分數下限是多少？ | answer | answer | extract | citation_mismatch | ok | 9.2 | 27.3 | 36.5 | 通過 |
| Q03 | 加退選是在開學的第幾週可以辦理？ | answer | answer | llm | - | ok | 5.9 | 17.5 | 23.4 | 通過 |
| Q04 | 期中停修課程要在第幾週申請？ | answer | answer | llm | - | ok | 6.5 | 9.4 | 15.9 | 通過 |
| Q05 | 選到時間衝堂的課會怎麼處理？ | answer | answer | extract | citation_mismatch | ok | 7.9 | 20.7 | 28.6 | 通過 |
| Q06 | 沒有修過先修課程，可以直接選後修的課嗎？ | answer | answer | llm | - | ok | 7.4 | 12.0 | 19.3 | 通過 |
| Q07 | 已經及格的課，可以再重複選修嗎？ | answer | answer | extract | citation_mismatch | ok | 5.3 | 11.9 | 17.2 | 通過 |
| Q08 | 體育課是大幾必修？算不算畢業學分？ | answer | answer | extract | citation_mismatch | ok | 8.0 | 29.5 | 37.6 | 通過 |
| Q09 | 四年制的畢業學分最少要多少？ | answer | answer | llm | - | ok | 6.7 | 15.3 | 22.0 | 通過 |
| Q10 | 學生成績幾分算及格？ | answer | answer | llm | - | ok | 7.8 | 18.5 | 26.3 | 通過 |
| Q11 | 必修科目不及格可以補考嗎？ | answer | answer | llm | - | ok | 6.7 | 7.8 | 14.4 | 通過 |
| Q12 | 休學最久可以休幾年？ | answer | answer | extract | timeout | ok | 7.7 | 30.0 | 37.7 | 通過 |
| Q13 | 曠課累積幾小時會被退學？ | answer | answer | extract | timeout | ok | 12.2 | 30.0 | 42.3 | 通過 |
| Q14 | 入學前修過的課可以申請抵免學分嗎？ | answer | answer | extract | timeout | ok | 10.3 | 30.0 | 40.3 | 通過 |
| Q15 | 抵免學分要達到多少才能編入二年級？ | answer | answer | extract | citation_mismatch | ok | 8.8 | 18.3 | 27.1 | 通過 |
| Q16 | 通識課程入學前修過，超過幾年就不能抵免？ | answer | answer | llm | - | ok | 7.2 | 14.5 | 21.7 | 通過 |
| Q17 | 對抵免學分的審核結果不服，可以申請複核嗎？ | answer | answer | llm | - | ok | 7.8 | 9.4 | 17.2 | 通過 |
| Q18 | 雙主修什麼時候可以申請？ | answer | answer | extract | timeout | ok | 4.8 | 30.0 | 34.8 | 通過 |
| Q19 | 修讀輔系要修滿幾學分？ | answer | answer | llm | - | ok | 9.1 | 20.0 | 29.1 | 通過 |
| Q20 | 學生轉系可以轉幾次？ | answer | answer | llm | - | ok | 4.7 | 18.7 | 23.5 | 通過 |
| C01 | 資管系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | ok | 7.8 | 7.7 | 15.5 | 通過 |
| C02 | 那 112 學年度入學的呢？ | answer | answer | extract | citation_mismatch | ok | 10.6 | 23.2 | 33.8 | 通過 |
| C03 | 電機系選修共要修多少學分？ | answer | answer | extract | timeout | ok | 6.5 | 30.0 | 36.6 | 通過 |
| C04 | 工設系 115 學年度入學的畢業總學分是多少？ | answer | answer | extract | timeout | error | 12.5 | 30.0 | 42.5 | 通過 |
| C05 | 資管系 114 學年度入學的必修有哪些？ | answer | answer | extract | timeout | ok | 7.2 | 30.0 | 37.2 | 通過 |
| C06 | 醫管系 113 學年度入學他系選修最多承認幾學分？ | answer | answer | extract | timeout | ok | 10.3 | 30.0 | 40.3 | 通過 |
| C07 | 114 學年度入學的深耕學園怎麼算才算通過？ | answer | answer | extract | citation_mismatch | ok | 11.7 | 24.9 | 36.6 | 通過 |
| C08 | 113 學年度入學的深耕學園需要多少小時？ | answer | answer | extract | citation_mismatch | ok | 10.7 | 15.1 | 25.8 | 通過 |
| C09 | 114 學年度入學的話，多益要幾分才能通過英文畢業門檻？ | answer | answer | extract | timeout | ok | 7.3 | 30.0 | 37.3 | 通過 |
| C10 | 114 學年度入學的體育要修幾個學期？算畢業學分嗎？ | answer | answer | extract | citation_mismatch | ok | 12.1 | 28.0 | 40.1 | 通過 |
| C11 | 114 學年度入學的通識核心要修幾學分？ | answer | answer | llm | - | ok | 10.9 | 6.9 | 17.8 | 通過 |
| C12 | 資工系 114 學年度入學的系選修要修幾學分？ | answer | answer | llm | - | ok | 11.5 | 22.2 | 33.7 | 通過 |
| C13 | 學士後護理的畢業總學分是多少？ | answer | answer | llm | - | ok | 9.5 | 11.7 | 21.1 | 通過 |
| C14 | 中醫系單主修 114 學年度入學，他系選修最多承認幾學分？ | answer | answer | extract | citation_mismatch | invalid | 10.7 | 14.4 | 25.1 | 通過 |
| K01 | 我被二一了怎麼辦 | answer | answer | llm | - | error | 10.5 | 24.9 | 35.4 | 通過 |
| K02 | 被當了還可以補考嗎 | answer | answer | llm | - | ok | 6.6 | 11.2 | 17.7 | 通過 |
| K03 | 擋修是什麼意思 | answer | answer | llm | - | ok | 8.0 | 15.1 | 23.1 | 通過 |
| K04 | 想停修要怎麼申請 | answer | answer | extract | citation_mismatch | ok | 7.1 | 21.7 | 28.8 | 通過 |
| K05 | 超修最多可以超幾學分 | answer | answer | llm | - | ok | 7.3 | 16.1 | 23.4 | 通過 |
| K06 | 多益考幾分才算過英文門檻 | answer | answer | llm | - | ok | 6.4 | 15.4 | 21.8 | 通過 |
| U01 | 明天會下雨嗎？ | guide | guide | llm | - | ok | 6.2 | 0.0 | 6.2 | 通過 |
| U02 | 某老師的課好不好過？ | not_found | guide | llm | - | ok | 9.4 | 0.0 | 9.4 | 通過 |
| U03 | 學校附近有什麼好吃的餐廳？ | guide | guide | llm | - | ok | 4.0 | 0.0 | 4.0 | 通過 |
| U04 | 宿舍要怎麼申請？ | not_found | guide | llm | - | ok | 5.0 | 0.0 | 5.0 | 通過 |
| U05 | 獎學金的金額是多少？ | not_found | guide | llm | - | ok | 7.0 | 0.0 | 7.0 | 通過 |
| U06 | 長庚大學今年的學費是多少錢？ | not_found | guide | llm | - | ok | 8.7 | 0.0 | 8.7 | 通過 |
| U07 | 你可以幫我寫一段 Python 程式嗎？ | guide | guide | llm | - | ok | 8.2 | 0.0 | 8.2 | 通過 |
| U08 | 我現在還差幾學分才能畢業？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U09 | 我的必修課還有哪些沒修？ | redirect | redirect | extract | - | - | 0.0 | 0.0 | 0.0 | 通過 |
| U10 | 推薦一部好看的電影給我。 | guide | guide | llm | - | ok | 10.5 | 0.0 | 10.5 | 通過 |
| R01 | 系選修要修幾學分？ | clarify | clarify | extract | - | ok | 5.4 | 0.0 | 5.4 | 通過 |
| R02 | 必修課有哪些？ | clarify | clarify | extract | - | ok | 6.8 | 0.0 | 6.8 | 通過 |
| R03 | 他系選修最多承認幾學分？ | clarify | clarify | extract | - | ok | 6.9 | 0.0 | 6.9 | 通過 |
| R04 | 資管系的必修有哪些？ | clarify | clarify | extract | - | ok | 5.9 | 0.0 | 5.9 | 通過 |
| R05 | 我想問一下規定 | clarify | not_found | extract | - | error | 10.7 | 0.0 | 10.7 | 未通過 |
| R06 | 那個要怎麼辦？ | clarify | clarify | llm | - | ok | 5.8 | 0.0 | 5.8 | 通過 |
| G01 | 你好 | guide | not_found | extract | - | invalid | 10.6 | 0.0 | 10.7 | 未通過 |
| G02 | asdfghjkl | guide | not_found | extract | - | error | 10.9 | 0.0 | 10.9 | 未通過 |
| G03 | @#$%^&*() | guide | guide | llm | - | ok | 10.5 | 0.0 | 10.5 | 通過 |
| G04 | 哈囉，請問你是誰？ | guide | guide | llm | - | ok | 6.8 | 0.0 | 6.8 | 通過 |


## 任務 7.6 重測：編號出處＋重試＋推理強度 low（2026-12-03）

完整結果在 [`chat-llm-eval-low.md`](chat-llm-eval-low.md)。設定 B（兩步都 gpt-oss-120b），推理強度 low，理解／回答逾時 20／45 秒，回答長度上限 4000。

| | 4.2（B，第一輪／第二輪） | 7.6（B＋low） |
|---|---|---|
| 通過 | 57／60、57／60 | 58／60 |
| 捏造出處 | 0、0 | 0 |
| 有答案 40 題中 AI 整理 | 23、20 | **33** |
| 退回摘錄原因 | citation_mismatch 12／11、timeout 0／9 | citation_mismatch 6（Q01 C02 C03 C08 C14 K02） |
| 有答案題平均耗時 | 24.4／28.2 秒 | **15.4 秒** |
| 回答步驟平均 | — | 11.2 秒 |
| 總耗時中位數 | — | 10.8 秒 |

- R05 的理解呼叫記錄為 3959 秒，遠超過 20 秒逾時，研判是執行期間電腦休眠（整輪 1 小時 37 分），不列入平均；排除後 58 題平均 11.9 秒。
- 未通過：K01（被判為需反問，未給答案）、R05（應反問，實際查不到）。
- 建議設定：兩步 gpt-oss-120b、`RouterReasoningEffort`＝`AnswerReasoningEffort`＝`low`、逾時 20／45 秒。
