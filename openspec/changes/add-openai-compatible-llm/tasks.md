# Tasks

## 1. 設定

- [x] 1.1 `LlmOptions` 新增 `Provider`（預設 `openai`）、`BaseUrl`（預設 `https://api.openai.com/v1`）、`Temperature`（可空）、`MaxTokensParameter`（預設 `max_completion_tokens`），`Model` 預設改為空；`AnthropicLlmClient` 未填模型時用 `claude-haiku-5-5`，既有 Anthropic 測試維持通過

## 2. OpenAI 相容用戶端

- [x] 2.1 新增 `OpenAiCompatibleLlmClient`（Chat Completions、Bearer 金鑰、system 訊息、選用 temperature、可設定長度參數名稱、20 秒逾時），以 HTTP stub 測試驗證請求網址、標頭與內容
- [x] 2.2 解析 `choices[0].message.content`；非 2xx、逾時、JSON 錯誤、`content_filter`、空白內容都回 `null` 並記錄警告（不含金鑰），以單元測試逐一驗證
- [x] 2.3 `IsConfigured` 需有金鑰與模型，以單元測試驗證缺模型時為 false

## 3. 選用與啟動紀錄

- [x] 3.1 `Program.cs` 依 `Provider` 注入 OpenAI 相容、Anthropic 或 `NullLlmClient`，不支援的值走摘錄模式；啟動時記錄目前模式、供應商、模型與 BaseUrl 主機（不含金鑰），以啟動後端檢查紀錄驗證
- [x] 3.2 執行 `dotnet test SAFinal/SAFinal.Tests`，既有 89 個與新增測試全部通過

## 4. 文件

- [x] 4.1 更新 `SAFinal/docs/ARCHITECTURE.md` 3.6 節與 LLM 設定說明（新設定欄位、secrets.json 範例、預設供應商改為 openai），確認內容與程式一致

## 5. 真實服務驗證（需要使用者的學校金鑰與服務網址）

- [ ] 5.1 使用者在 secrets.json 填好 `BaseUrl`、`Model` 後，啟動後端確認紀錄為 LLM 模式，並在聊天框問一題有答案的問題，確認回應 `mode` 為 `llm` 且附有效條號
- [ ] 5.2 確認學校服務接受的長度參數名稱與 `Temperature=0`，把結果寫回 ARCHITECTURE.md；接受溫度 0 時在設定範例註明以符合 QR-04

## Workflow follow-up

- 驗證完成後以 `/opsx:archive` 封存，把「LLM 服務可設定」「啟動時說明諮詢模式」合併進 `openspec/specs/academic-advising-chat/spec.md`。
