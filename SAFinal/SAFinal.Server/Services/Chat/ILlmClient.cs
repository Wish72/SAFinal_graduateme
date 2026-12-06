namespace SAFinal.Server.Services.Chat;

/// <summary>課業諮詢呼叫 LLM 的兩個步驟（design D7）：理解問題（Router）、產生回答（Answer）。</summary>
public enum LlmStep { Router, Answer }

/// <summary>LLM 呼叫失敗的種類。逾時要能和其他失敗區分，ChatService 才能回報 fallbackReason=timeout 或 llm_error。</summary>
public enum LlmFailure { None, Timeout, Error }

/// <summary>
/// 一次 LLM 呼叫的參數：步驟、模型、逾時與長度上限。Model 為 null 表示用 <see cref="LlmOptions.Model"/>；
/// Anthropic 用戶端忽略 Model（兩步都用同一個模型）。每次呼叫的逾時由這裡控制，不靠 HttpClient.Timeout。
/// </summary>
public sealed record LlmCall(LlmStep Step, string? Model, TimeSpan Timeout, int? MaxTokens = null);

/// <summary>LLM 的回應：成功時 Text 有值；失敗時 Text 為 null，Failure 說明是逾時還是其他錯誤。</summary>
public sealed record LlmReply(string? Text, LlmFailure Failure)
{
    public bool Ok => Text is not null;
    public static LlmReply Success(string text) => new(text, LlmFailure.None);
    public static readonly LlmReply Failed = new(null, LlmFailure.Error);
    public static readonly LlmReply TimedOut = new(null, LlmFailure.Timeout);
}

/// <summary>LLM 服務（FR-09）。送出的內容只有問題、本次對話與檢索到的段落，不含學生個資（BR-06①）。</summary>
public interface ILlmClient
{
    /// <summary>沒有設定金鑰時為 false，ChatService 直接走摘錄模式（也不做理解步驟）。</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// 呼叫模型。逾時、非 2xx、內容空白等任何失敗都回傳 Text 為 null 的結果（Failure 區分逾時與其他錯誤）；
    /// call 為 null 時用預設值（預設逾時 <see cref="LlmOptions.DefaultAnswerTimeoutSeconds"/> 秒）。
    /// 呼叫端自己取消（ct）時丟出 <see cref="OperationCanceledException"/>。
    /// </summary>
    Task<LlmReply> CompleteAsync(string system, string userContent, LlmCall? call = null, CancellationToken ct = default);
}

/// <summary>沒有金鑰時使用。</summary>
public sealed class NullLlmClient : ILlmClient
{
    public bool IsConfigured => false;
    public Task<LlmReply> CompleteAsync(string system, string userContent, LlmCall? call = null, CancellationToken ct = default) =>
        Task.FromResult(LlmReply.Failed);
}

/// <summary>設定區段 LLM。ApiKey 只放使用者祕密或環境變數（LLM__ApiKey），不進 appsettings.json。</summary>
public sealed class LlmOptions
{
    public const string OpenAi = "openai";
    public const string Anthropic = "anthropic";

    public const int DefaultRouterTimeoutSeconds = 10;
    public const int DefaultAnswerTimeoutSeconds = 30;
    /// <summary>理解步驟的回答長度上限固定值（design D7）。</summary>
    public const int RouterMaxTokens = 400;

    /// <summary>LLM 供應商：openai（OpenAI 相容服務，例如學校的服務）或 anthropic。</summary>
    public string Provider { get; set; } = OpenAi;

    public string? ApiKey { get; set; }

    /// <summary>OpenAI 相容服務的 API 網址，含版本路徑（例如 https://api.openai.com/v1）；程式只補 chat/completions。Anthropic 不使用。</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";

    /// <summary>回答步驟的模型 ID（也是沒有設定 RouterModel 時理解步驟的模型）。openai 必填；anthropic 未填時用 claude-haiku-5-5。</summary>
    public string? Model { get; set; }

    /// <summary>理解步驟的模型 ID，選填；沒填用 <see cref="Model"/>。Anthropic 用戶端忽略。</summary>
    public string? RouterModel { get; set; }

    /// <summary>理解步驟的逾時秒數，預設 10。</summary>
    public int RouterTimeoutSeconds { get; set; } = DefaultRouterTimeoutSeconds;

    /// <summary>回答步驟的逾時秒數，預設 30。</summary>
    public int AnswerTimeoutSeconds { get; set; } = DefaultAnswerTimeoutSeconds;

    /// <summary>理解步驟的推理強度（選填，例如 low）；空白時請求不送 reasoning_effort。只有 OpenAI 相容用戶端使用，Anthropic 忽略。</summary>
    public string? RouterReasoningEffort { get; set; }

    /// <summary>回答步驟的推理強度（選填）；規則同 <see cref="RouterReasoningEffort"/>。</summary>
    public string? AnswerReasoningEffort { get; set; }

    /// <summary>單次回答的長度上限（不是總用量）。</summary>
    public int MaxTokens { get; set; } = 800;

    /// <summary>OpenAI 相容服務的長度參數名稱：新模型用 max_completion_tokens，部分相容服務只認 max_tokens。</summary>
    public string MaxTokensParameter { get; set; } = "max_completion_tokens";

    /// <summary>選用；未設定時不送。設為 0 以符合 QR-04。Anthropic 用戶端一律不送（Haiku 5.5 不接受）。</summary>
    public double? Temperature { get; set; }

    /// <summary>理解步驟實際使用的模型：RouterModel 有填用它，沒填用 Model。</summary>
    public string? EffectiveRouterModel => string.IsNullOrWhiteSpace(RouterModel) ? Model : RouterModel.Trim();

    public TimeSpan RouterTimeout => TimeSpan.FromSeconds(RouterTimeoutSeconds > 0 ? RouterTimeoutSeconds : DefaultRouterTimeoutSeconds);
    public TimeSpan AnswerTimeout => TimeSpan.FromSeconds(AnswerTimeoutSeconds > 0 ? AnswerTimeoutSeconds : DefaultAnswerTimeoutSeconds);

    /// <summary>指定步驟實際要送出的推理強度；空白（含只有空白字元）回 null＝不送。</summary>
    public string? ReasoningEffortFor(LlmStep step)
    {
        var v = step == LlmStep.Router ? RouterReasoningEffort : AnswerReasoningEffort;
        return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    }

    /// <summary>理解步驟的呼叫參數。</summary>
    public LlmCall ForRouter() => new(LlmStep.Router, EffectiveRouterModel, RouterTimeout, RouterMaxTokens);

    /// <summary>回答步驟的呼叫參數。</summary>
    public LlmCall ForAnswer() => new(LlmStep.Answer, Model, AnswerTimeout, null);

    /// <summary>
    /// HttpClient.Timeout：必須不短於任何一步的逾時（至少 30 秒），再加一點餘裕；實際逾時由每次呼叫的 CancellationToken 控制。
    /// </summary>
    public TimeSpan HttpClientTimeout =>
        TimeSpan.FromSeconds(Math.Max(30, Math.Max(RouterTimeout.TotalSeconds, AnswerTimeout.TotalSeconds)) + 10);
}
