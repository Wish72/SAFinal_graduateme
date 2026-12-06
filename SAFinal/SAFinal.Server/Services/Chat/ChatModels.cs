namespace SAFinal.Server.Services.Chat;

/// <summary>對話中的一則問答文字。Role 為 user 或 assistant。</summary>
public sealed record ChatTurn(string Role, string Text);

/// <summary>POST /api/chat 的請求（design D8）。department、admissionYear、history 都是選填。</summary>
public sealed record ChatRequest(string? Question, string? Department = null, int? AdmissionYear = null, IReadOnlyList<ChatTurn>? History = null);

/// <summary>引用的出處。ArticleId 是段落識別碼（法規為「法規代碼-條號」）；SourceType 為 regulation／curriculum／common。</summary>
public sealed record ChatCitation(string ArticleId, string Cite, string Excerpt, string SourceType, string? SourceUrl);

/// <summary>本次回答用到的資料來源與日期（Type 同 SourceType）。Date 為 yyyy-MM-dd，來源沒有日期時為 null。</summary>
public sealed record ChatSource(string Name, string? Date, string Type);

/// <summary>反問。Need 為 department／admissionYear／meaning。</summary>
public sealed record ChatClarify(string Question, string Need, IReadOnlyList<string> Options);

/// <summary>POST /api/chat 的結果（ARCHITECTURE 第 4 節、design D8）。</summary>
public sealed record ChatResult(
    string Kind, string Answer, string Mode, string? FallbackReason, IReadOnlyList<ChatCitation> Citations,
    ChatClarify? Clarify, string? RedirectTo, string Disclaimer, IReadOnlyList<ChatSource> Sources);

public static class ChatKinds
{
    public const string Answer = "answer";
    public const string NotFound = "not_found";
    public const string Redirect = "redirect";
    public const string Clarify = "clarify";
    public const string Guide = "guide";
}

public static class ChatModes
{
    public const string Llm = "llm";
    public const string Extract = "extract";
}

/// <summary>摘錄模式的退回原因（結果的 fallbackReason）。</summary>
public static class FallbackReasons
{
    public const string NotConfigured = "not_configured";
    public const string LlmError = "llm_error";
    public const string Timeout = "timeout";
    public const string CitationMismatch = "citation_mismatch";
}

/// <summary>處理階段事件（SSE 的 stage 事件）。</summary>
public static class ChatStages
{
    public const string Understanding = "understanding";
    public const string Searching = "searching";
    public const string Answering = "answering";
}

public static class ChatClarifyNeeds
{
    public const string Department = "department";
    public const string AdmissionYear = "admissionYear";
    public const string Meaning = "meaning";
}
