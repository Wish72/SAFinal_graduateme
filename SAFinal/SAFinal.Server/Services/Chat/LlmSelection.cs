namespace SAFinal.Server.Services.Chat;

/// <summary>依設定決定課業諮詢用哪個 LLM 用戶端，以及啟動紀錄要說明什麼（不含金鑰）。</summary>
public sealed record LlmSelection(string? Provider, string Summary)
{
    /// <summary>null＝摘錄模式。</summary>
    public bool UsesLlm => Provider is not null;

    public static LlmSelection From(LlmOptions o)
    {
        var provider = (o.Provider ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(o.ApiKey))
            return new(null, "課業諮詢：摘錄模式（未設定 LLM:ApiKey）");

        switch (provider)
        {
            case LlmOptions.OpenAi:
                if (string.IsNullOrWhiteSpace(o.Model))
                    return new(null, "課業諮詢：摘錄模式（provider=openai 但缺少 LLM:Model）");
                if (!Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                    return new(null, "課業諮詢：摘錄模式（LLM:BaseUrl 不是有效的網址）");
                return new(LlmOptions.OpenAi,
                    $"課業諮詢：LLM 模式（provider=openai，理解 {o.EffectiveRouterModel}／回答 {o.Model}，host={uri.Host}，逾時 {o.RouterTimeout.TotalSeconds:0.#}／{o.AnswerTimeout.TotalSeconds:0.#} 秒，推理強度 理解 {Effort(o.ReasoningEffortFor(LlmStep.Router))}／回答 {Effort(o.ReasoningEffortFor(LlmStep.Answer))}）");
            case LlmOptions.Anthropic:
                // Anthropic 用戶端不分模型：兩個步驟都用同一個
                var model = string.IsNullOrWhiteSpace(o.Model) ? AnthropicLlmClient.DefaultModel : o.Model;
                return new(LlmOptions.Anthropic,
                    $"課業諮詢：LLM 模式（provider=anthropic，理解 {model}／回答 {model}，逾時 {o.RouterTimeout.TotalSeconds:0.#}／{o.AnswerTimeout.TotalSeconds:0.#} 秒，推理強度設定不適用）");
            default:
                return new(null, $"課業諮詢：摘錄模式（不支援的 LLM:Provider「{o.Provider}」，可用 openai 或 anthropic）");
        }
    }

    private static string Effort(string? v) => v ?? "未設定";
}
