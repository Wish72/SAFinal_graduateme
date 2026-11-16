# Proposal

## Why

課業諮詢的 LLM 模式目前只會呼叫 Anthropic Messages API，但專題要改用學校提供的 AI 服務（設定區段 `CGU_AIR_API`），它是 OpenAI 相容的 API，預計使用 gpt 6 luna 模型。把學校服務的金鑰放進現有設定，呼叫一定失敗並默默退回摘錄模式，LLM 模式等於無法使用。

## What Changes

- 新增 OpenAI 相容（Chat Completions 格式）的 LLM 用戶端，API 網址（BaseUrl）與模型名稱由設定提供，可接學校服務或 OpenAI 官方。
- 新增 `Provider` 設定（`openai`／`anthropic`）選擇 LLM 供應商，保留現有 Anthropic 用戶端。
- 新增選用的 `Temperature` 設定；服務接受時設為 0，以符合 QR-04「溫度設為 0」。
- 後端啟動時記錄目前的諮詢模式（哪個供應商、哪個模型，或摘錄模式），設定不完整時說明缺了什麼，避免「以為接上 LLM、其實一直是摘錄模式」。
- 課業諮詢的檢索、限流、條號驗證、失敗退回摘錄模式與 API 回應格式都不變。

## Capabilities

### New Capabilities

（無）

### Modified Capabilities

- `academic-advising-chat`: 新增「LLM 服務可設定」需求：可選 OpenAI 相容或 Anthropic 供應商，設定不完整時使用摘錄模式並在啟動時說明原因。

## Impact

- 程式：`SAFinal/SAFinal.Server/Services/Chat/`（新增 OpenAI 相容用戶端、調整 `LlmOptions`）、`Program.cs`（依 `Provider` 選用戶端、啟動記錄）；`ChatService` 不變。
- 測試：`SAFinal/SAFinal.Tests` 新增 OpenAI 相容用戶端的 HTTP stub 測試；既有 89 個測試須維持通過。
- 設定：`CGU_AIR_API` 區段新增 `Provider`、`BaseUrl`、`Temperature`；`ApiKey` 仍只放使用者祕密。
- 文件：`SAFinal/docs/ARCHITECTURE.md` 3.6 節與 LLM 設定說明。
- 外部服務：學校 OpenAI 相容服務（網址與模型名稱以學校文件為準，由使用者填入設定）。
- 相依套件：不新增，沿用 `HttpClient`。
