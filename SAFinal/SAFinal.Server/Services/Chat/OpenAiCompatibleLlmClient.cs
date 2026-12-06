using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace SAFinal.Server.Services.Chat;

/// <summary>
/// 以 HttpClient 呼叫 OpenAI 相容的 Chat Completions API（OpenAI 官方或學校提供的相容服務）。
/// 網址＝{BaseUrl}/chat/completions；金鑰放 Authorization: Bearer。
/// 任何失敗都回 Text 為 null 的結果（Failure 區分逾時與其他錯誤），由 ChatService 退回摘錄模式（QR-04）。
/// 模型、逾時與長度上限由每次呼叫的 <see cref="LlmCall"/> 決定（理解與回答兩個步驟可用不同模型，design D7）。
/// </summary>
public sealed class OpenAiCompatibleLlmClient(HttpClient http, IOptions<LlmOptions> options, ILogger<OpenAiCompatibleLlmClient> log) : ILlmClient
{
    private readonly LlmOptions _opt = options.Value;

    /// <summary>需要金鑰與模型；缺任何一項都走摘錄模式。</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_opt.ApiKey) && !string.IsNullOrWhiteSpace(_opt.Model);

    public static Uri EndpointFor(string baseUrl) => new(baseUrl.TrimEnd('/') + "/chat/completions");

    public async Task<LlmReply> CompleteAsync(string system, string userContent, LlmCall? call = null, CancellationToken ct = default)
    {
        if (!IsConfigured) return LlmReply.Failed;
        try
        {
            // 逾時由每次呼叫的 CancellationToken 控制（HttpClient.Timeout 只是不會先觸發的上限）
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(call?.Timeout ?? _opt.AnswerTimeout);

            using var req = new HttpRequestMessage(HttpMethod.Post, EndpointFor(_opt.BaseUrl))
            {
                Content = new StringContent(BuildBody(system, userContent, call).ToJsonString(), Encoding.UTF8, "application/json"),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opt.ApiKey);

            using var resp = await http.SendAsync(req, cts.Token);
            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                // 回應內容不含金鑰；保留前 300 字方便看出模型名稱或參數錯誤
                log.LogWarning("LLM 回應 {Status}（{Step}），改用摘錄模式：{Body}", (int)resp.StatusCode, call?.Step ?? LlmStep.Answer,
                    body.Length > 300 ? body[..300] : body);
                return LlmReply.Failed;
            }
            var text = ParseText(body);
            if (text is null) log.LogWarning("LLM 回應沒有可用的文字內容（{Step}），改用摘錄模式", call?.Step ?? LlmStep.Answer);
            return text is null ? LlmReply.Failed : LlmReply.Success(text);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or UriFormatException)
        {
            // 呼叫端自己取消（使用者離開）不算失敗，往上丟；其餘的取消都是逾時
            ct.ThrowIfCancellationRequested();
            var timedOut = ex is OperationCanceledException;
            log.LogWarning(ex, timedOut ? "LLM 呼叫逾時（{Step}），改用摘錄模式" : "LLM 呼叫失敗（{Step}），改用摘錄模式", call?.Step ?? LlmStep.Answer);
            return timedOut ? LlmReply.TimedOut : LlmReply.Failed;
        }
    }

    private JsonObject BuildBody(string system, string userContent, LlmCall? call)
    {
        var model = string.IsNullOrWhiteSpace(call?.Model) ? _opt.Model : call!.Model;
        var body = new JsonObject
        {
            ["model"] = model,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = userContent }),
            [string.IsNullOrWhiteSpace(_opt.MaxTokensParameter) ? "max_completion_tokens" : _opt.MaxTokensParameter] = call?.MaxTokens ?? _opt.MaxTokens,
        };
        if (_opt.Temperature is { } t) body["temperature"] = t;
        // 推理強度依步驟分開設定（design D7）；沒設定就不送，避免不支援的服務回 400
        if (_opt.ReasoningEffortFor(call?.Step ?? LlmStep.Answer) is { } effort) body["reasoning_effort"] = effort;
        return body;
    }

    /// <summary>取 choices[0].message.content；被內容過濾或內容空白時回 null。</summary>
    public static string? ParseText(string json)
    {
        var choice = (JsonNode.Parse(json)?["choices"] as JsonArray)?.FirstOrDefault();
        if (choice is null) return null;
        if (choice["finish_reason"]?.GetValue<string>() == "content_filter") return null;
        var content = choice["message"]?["content"];
        var text = content is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
