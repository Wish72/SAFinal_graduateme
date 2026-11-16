using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace SAFinal.Server.Services.Chat;

/// <summary>
/// 以 HttpClient 呼叫 OpenAI 相容的 Chat Completions API（OpenAI 官方或學校提供的相容服務）。
/// 網址＝{BaseUrl}/chat/completions；金鑰放 Authorization: Bearer。
/// 任何失敗都回 null，由 ChatService 退回摘錄模式（QR-04）。
/// </summary>
public sealed class OpenAiCompatibleLlmClient(HttpClient http, IOptions<LlmOptions> options, ILogger<OpenAiCompatibleLlmClient> log) : ILlmClient
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly LlmOptions _opt = options.Value;

    /// <summary>需要金鑰與模型；缺任何一項都走摘錄模式。</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_opt.ApiKey) && !string.IsNullOrWhiteSpace(_opt.Model);

    public static Uri EndpointFor(string baseUrl) => new(baseUrl.TrimEnd('/') + "/chat/completions");

    public async Task<string?> CompleteAsync(string system, string userContent, CancellationToken ct = default)
    {
        if (!IsConfigured) return null;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Timeout);

            using var req = new HttpRequestMessage(HttpMethod.Post, EndpointFor(_opt.BaseUrl))
            {
                Content = new StringContent(BuildBody(system, userContent).ToJsonString(), Encoding.UTF8, "application/json"),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opt.ApiKey);

            using var resp = await http.SendAsync(req, cts.Token);
            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                // 回應內容不含金鑰；保留前 300 字方便看出模型名稱或參數錯誤
                log.LogWarning("LLM 回應 {Status}，改用摘錄模式：{Body}", (int)resp.StatusCode,
                    body.Length > 300 ? body[..300] : body);
                return null;
            }
            var text = ParseText(body);
            if (text is null) log.LogWarning("LLM 回應沒有可用的文字內容，改用摘錄模式");
            return text;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or UriFormatException)
        {
            log.LogWarning(ex, "LLM 呼叫失敗，改用摘錄模式");
            return null;
        }
    }

    private JsonObject BuildBody(string system, string userContent)
    {
        var body = new JsonObject
        {
            ["model"] = _opt.Model,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = userContent }),
            [string.IsNullOrWhiteSpace(_opt.MaxTokensParameter) ? "max_completion_tokens" : _opt.MaxTokensParameter] = _opt.MaxTokens,
        };
        if (_opt.Temperature is { } t) body["temperature"] = t;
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
