using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SAFinal.Server.Services.Chat;

namespace SAFinal.Tests.Support;

/// <summary>可手動撥動時間的 TimeProvider。</summary>
public sealed class FakeTime(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>
/// 假 LLM：分別控制並計數「理解」與「回答」兩個步驟。
/// 只給 reply 時它是回答步驟的回覆，理解步驟一律失敗（等於理解模型不可用，流程改走關鍵字）；
/// router 回傳 null 也視為失敗。Calls 只計回答步驟（沿用舊測試的意思），RouterCalls 計理解步驟。
/// </summary>
public sealed class FakeLlm : ILlmClient
{
    private readonly Func<string, LlmReply> _answer;
    private readonly Func<string, LlmReply> _router;
    private readonly bool _configured;

    public FakeLlm(Func<string, string?>? reply = null, bool configured = true, Func<string, string?>? router = null)
        : this(u => ToReply(reply?.Invoke(u)), u => ToReply(router?.Invoke(u)), configured) { }

    /// <summary>直接控制回傳的 <see cref="LlmReply"/>（例如模擬逾時）。</summary>
    public FakeLlm(Func<string, LlmReply> answer, Func<string, LlmReply> router, bool configured = true)
    {
        _answer = answer;
        _router = router;
        _configured = configured;
    }

    private static LlmReply ToReply(string? text) => text is null ? LlmReply.Failed : LlmReply.Success(text);

    /// <summary>回答步驟的呼叫次數。</summary>
    public int Calls { get; private set; }
    public int RouterCalls { get; private set; }
    public int TotalCalls => Calls + RouterCalls;

    /// <summary>最後一次回答步驟收到的內容。</summary>
    public string? LastSystem { get; private set; }
    public string? LastUser { get; private set; }
    public LlmCall? LastAnswerCall { get; private set; }

    /// <summary>最後一次理解步驟收到的內容。</summary>
    public string? RouterSystem { get; private set; }
    public string? RouterUser { get; private set; }
    public LlmCall? LastRouterCall { get; private set; }

    public bool IsConfigured => _configured;

    public Task<LlmReply> CompleteAsync(string system, string userContent, LlmCall? call = null, CancellationToken ct = default)
    {
        if (call?.Step == LlmStep.Router)
        {
            RouterCalls++;
            RouterSystem = system;
            RouterUser = userContent;
            LastRouterCall = call;
            return Task.FromResult(_router(userContent));
        }
        Calls++;
        LastSystem = system;
        LastUser = userContent;
        LastAnswerCall = call;
        return Task.FromResult(_answer(userContent));
    }

    /// <summary>理解步驟回傳固定的 JSON（也可以是任何文字）。</summary>
    public static FakeLlm WithRouter(string routerJson, Func<string, string?>? answer = null) =>
        new(answer, router: _ => routerJson);
}

/// <summary>收集紀錄訊息的假 logger（測試退回原因與模型原文的 Warning 紀錄）。</summary>
public sealed class ListLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Add((logLevel, formatter(state, exception)));
}

public static class ChatFixtures
{
    private static readonly Lazy<KnowledgeIndex> Lazy = new(() =>
        new KnowledgeIndex(KnowledgeChunkBuilder.RegulationsFromJson(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "regulations.json"))));

    private static readonly Lazy<KnowledgeIndex> LazyFull = new(() =>
    {
        // 真實種子資料匯入 InMemory 資料庫，再經 KnowledgeIndexProvider 建立（與正式環境相同的段落，含各年度適用與沿用對照）
        var rig = new RealSeedRig();
        var services = new ServiceCollection().AddSingleton(rig.Db).BuildServiceProvider();
        var provider = new KnowledgeIndexProvider(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<KnowledgeIndexProvider>.Instance, SeedDir);
        return provider.GetAsync().GetAwaiter().GetResult();
    });

    private static string SeedDir => Path.Combine(AppContext.BaseDirectory, "Data", "Seed");

    /// <summary>以 regulations.json 建立的索引（四份法規共 98 條，只建一次）。</summary>
    public static KnowledgeIndex Index => Lazy.Value;

    /// <summary>完整索引：法規、各系科目表、全校共同規則（只建一次）。</summary>
    public static KnowledgeIndex FullIndex => LazyFull.Value;

    public static DepartmentAliasSource Aliases { get; } = new(SeedDir);

    private static ChatService Build(KnowledgeIndex index, ILlmClient? llm, ChatRateLimiter? limiter, TimeProvider? clock, LlmOptions? options, ILogger<ChatService>? log) =>
        new(new StaticKnowledgeIndexProvider(index), llm ?? new NullLlmClient(),
            limiter ?? new ChatRateLimiter(clock ?? TimeProvider.System), Aliases, Options.Create(options ?? new LlmOptions()),
            log ?? NullLogger<ChatService>.Instance);

    /// <summary>只含法規的索引（舊的法規題測試用）。</summary>
    public static ChatService Service(ILlmClient? llm = null, ChatRateLimiter? limiter = null, TimeProvider? clock = null, LlmOptions? options = null, ILogger<ChatService>? log = null) =>
        Build(Index, llm, limiter, clock, options, log);

    /// <summary>完整索引（法規＋科目表＋全校共同規則），與正式環境相同。</summary>
    public static ChatService FullService(ILlmClient? llm = null, ChatRateLimiter? limiter = null, TimeProvider? clock = null, LlmOptions? options = null, ILogger<ChatService>? log = null) =>
        Build(FullIndex, llm, limiter, clock, options, log);
}

public static class LlmReplyExtensions
{
    /// <summary>只看文字（失敗為 null）；舊的用戶端測試用。</summary>
    public static async Task<string?> Text(this Task<LlmReply> reply) => (await reply).Text;
}
