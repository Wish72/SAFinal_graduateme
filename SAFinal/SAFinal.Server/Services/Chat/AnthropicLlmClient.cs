using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace SAFinal.Server.Services.Chat;

/// <summary>
/// 以 HttpClient 呼叫 Anthropic Messages API。
/// 不傳 temperature：Claude Haiku 5.5 只接受預設值，送非預設值會 400（QR-04 的「溫度 0」在此模型無法設定，
/// 改由「只能依條文回答＋條號驗證＋退回摘錄模式」控制可信度）。
/// 理解與回答兩個步驟都用同一個模型（忽略 <see cref="LlmCall.Model"/> 與 RouterModel，design D7）。
/// </summary>
public sealed class AnthropicLlmClient(HttpClient http, IOptions<LlmOptions> options, ILogger<AnthropicLlmClient> log) : ILlmClient
{
    public static readonly Uri Endpoint = new("https://api.anthropic.com/v1/messages");
    public const string DefaultModel = "claude-haiku-5-5";

    private readonly LlmOptions _opt = options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_opt.ApiKey);

    public async Task<LlmReply> CompleteAsync(string system, string userContent, LlmCall? call = null, CancellationToken ct = default)
    {
        if (!IsConfigured) return LlmReply.Failed;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(call?.Timeout ?? _opt.AnswerTimeout);

            using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = JsonContent.Create(new
                {
                    model = string.IsNullOrWhiteSpace(_opt.Model) ? DefaultModel : _opt.Model,
                    max_tokens = call?.MaxTokens ?? _opt.MaxTokens,
                    system,
                    messages = new[] { new { role = "user", content = userContent } },
                }),
            };
            req.Headers.Add("x-api-key", _opt.ApiKey);
            req.Headers.Add("anthropic-version", "2023-06-01");

            using var resp = await http.SendAsync(req, cts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                log.LogWarning("LLM 回應 {Status}，改用摘錄模式", (int)resp.StatusCode);
                return LlmReply.Failed;
            }
            var text = ParseText(await resp.Content.ReadAsStringAsync(cts.Token));
            return text is null ? LlmReply.Failed : LlmReply.Success(text);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException)
        {
            // 呼叫端自己取消（使用者離開）不算失敗，往上丟；其餘的取消都是逾時
            ct.ThrowIfCancellationRequested();
            var timedOut = ex is OperationCanceledException;
            log.LogWarning(ex, timedOut ? "LLM 呼叫逾時，改用摘錄模式" : "LLM 呼叫失敗，改用摘錄模式");
            return timedOut ? LlmReply.TimedOut : LlmReply.Failed;
        }
    }

    /// <summary>取回應中所有 text 區塊（模型可能先送 thinking 區塊，所以不能直接取 content[0]）。</summary>
    public static string? ParseText(string json)
    {
        var root = JsonNode.Parse(json);
        if (root?["stop_reason"]?.GetValue<string>() == "refusal") return null;
        if (root?["content"] is not JsonArray blocks) return null;
        var text = string.Concat(blocks
            .Where(b => b?["type"]?.GetValue<string>() == "text")
            .Select(b => b!["text"]?.GetValue<string>()));
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
