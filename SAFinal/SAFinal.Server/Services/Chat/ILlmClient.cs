namespace SAFinal.Server.Services.Chat;

/// <summary>LLM 服務（FR-09）。送出的內容只有條文與問題，不含學生個資（BR-06①）。</summary>
public interface ILlmClient
{
    /// <summary>沒有設定金鑰時為 false，ChatService 直接走摘錄模式。</summary>
    bool IsConfigured { get; }

    /// <summary>回傳模型的文字回答；逾時、非 2xx、內容空白等任何失敗都回傳 null（呼叫端改用摘錄模式）。</summary>
    Task<string?> CompleteAsync(string system, string userContent, CancellationToken ct = default);
}

/// <summary>沒有金鑰時使用。</summary>
public sealed class NullLlmClient : ILlmClient
{
    public bool IsConfigured => false;
    public Task<string?> CompleteAsync(string system, string userContent, CancellationToken ct = default) => Task.FromResult<string?>(null);
}

/// <summary>設定區段 CGU_AIR_API。ApiKey 只放使用者祕密或環境變數（CGU_AIR_API__ApiKey），不進 appsettings.json。</summary>
public sealed class LlmOptions
{
    public const string OpenAi = "openai";
    public const string Anthropic = "anthropic";

    /// <summary>LLM 供應商：openai（OpenAI 相容服務，例如學校的服務）或 anthropic。</summary>
    public string Provider { get; set; } = OpenAi;

    public string? ApiKey { get; set; }

    /// <summary>OpenAI 相容服務的 API 網址，含版本路徑（例如 https://api.openai.com/v1）；程式只補 chat/completions。Anthropic 不使用。</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";

    /// <summary>模型 ID。openai 必填；anthropic 未填時用 claude-haiku-5-5。</summary>
    public string? Model { get; set; }

    /// <summary>單次回答的長度上限（不是總用量）。</summary>
    public int MaxTokens { get; set; } = 800;

    /// <summary>OpenAI 相容服務的長度參數名稱：新模型用 max_completion_tokens，部分相容服務只認 max_tokens。</summary>
    public string MaxTokensParameter { get; set; } = "max_completion_tokens";

    /// <summary>選用；未設定時不送。設為 0 以符合 QR-04。Anthropic 用戶端一律不送（Haiku 5.5 不接受）。</summary>
    public double? Temperature { get; set; }
}
