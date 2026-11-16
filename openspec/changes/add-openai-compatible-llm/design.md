# Design

## Context

動機見 proposal.md。`ChatService` 只依賴 `ILlmClient`（`IsConfigured`、`CompleteAsync` 失敗回 `null`），由 `Program.cs` 依金鑰有無注入 `AnthropicLlmClient` 或 `NullLlmClient`。設定區段已改名為 `CGU_AIR_API`，`LlmOptions` 目前有 `ApiKey`、`Model`（預設 `claude-haiku-5-5`）、`MaxTokens`（800）。學校服務是 OpenAI 相容 API，確切網址與模型 ID 要以學校文件為準。

## Goals / Non-Goals

**Goals:**
- 不改 `ChatService` 與 API 回應格式，只新增一個 `ILlmClient` 實作與選用邏輯。
- 設定錯誤時看得出來（啟動紀錄），而不是默默變成摘錄模式。

**Non-Goals:**
- 串流回應、多輪對話記憶、函式呼叫。
- 同時呼叫多家供應商或自動切換供應商。

## Decisions

- **新增 `OpenAiCompatibleLlmClient`，呼叫 `{BaseUrl}/chat/completions`**：Chat Completions 是 OpenAI 相容服務最普遍支援的格式。`BaseUrl` 含版本路徑（例如 `https://api.openai.com/v1`，預設值），程式只補 `chat/completions`。金鑰放 `Authorization: Bearer`。系統提示以 `role=system` 訊息送出。回應取 `choices[0].message.content`；`finish_reason=content_filter` 或內容空白視為失敗回 `null`。替代方案：OpenAI Responses API，學校的相容服務不一定支援，不採用。
- **`Provider` 設定選用戶端，預設 `openai`**：專題接下來用學校服務，所以預設 `openai`；填 `anthropic` 則用現有用戶端。其他值 → 摘錄模式並記錄「不支援的供應商」。
- **`Model` 預設改為空值**：避免選 `openai` 卻帶著 Claude 的模型名稱送出。`anthropic` 未填模型時沿用 `claude-haiku-5-5`；`openai` 未填模型 → 不算設定完成（`IsConfigured=false`）。學校模型 ID（例如 gpt 6 luna 的實際字串）由使用者從學校文件填入，不寫死在程式。
- **長度上限參數名稱可設定**：較新的 OpenAI 模型改用 `max_completion_tokens`，部分相容服務仍只認 `max_tokens`。新增 `MaxTokensParameter`，預設 `max_completion_tokens`，若學校服務回 400 再改成 `max_tokens`。
- **`Temperature` 選用**：未設定時不送；設為 0 即符合 QR-04。Anthropic 用戶端維持不送（Haiku 5.5 不接受）。
- **啟動紀錄**：`Program.cs` 建立服務後，依設定記錄一行 Information：「課業諮詢：LLM 模式（openai／gpt-…）」或「課業諮詢：摘錄模式（原因）」。只記錄供應商、模型、BaseUrl 的主機名，不記錄金鑰。
- **逾時與錯誤處理沿用 Anthropic 用戶端**：20 秒逾時；非 2xx、逾時、JSON 錯誤一律記錄警告並回 `null`，由 `ChatService` 退回摘錄模式。非 2xx 時多記錄回應內容的前 300 字，方便看出模型名稱或參數錯誤（回應內容不含金鑰）。

## Risks / Trade-offs

- [學校服務的實際網址、模型 ID、參數支援未知] → 全部做成設定；實作後以真實金鑰各試一次，確認 `MaxTokensParameter` 與 `Temperature=0` 是否被接受，結果寫回 ARCHITECTURE.md。
- [`Provider` 預設 `openai` 改變了未設定 Provider 時的行為] → 目前沒有任何環境用真實 Anthropic 金鑰在跑，影響為零；ARCHITECTURE.md 註明。
- [學校服務若記錄請求內容] → 送出的只有檢索到的條文與學生問題，不含個資（BR-06①），與現況相同。
- [回答被長度上限截斷] → 與現況相同，先不處理；啟動紀錄與警告足以觀察。

## Migration Plan

使用者在 `secrets.json` 的 `CGU_AIR_API` 區段補上 `BaseUrl`、`Model`（與選用的 `Provider`、`Temperature`），重新啟動後端即生效；要退回只要刪除 `ApiKey`（摘錄模式）或改 `Provider=anthropic`。
