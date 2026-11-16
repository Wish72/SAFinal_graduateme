using Microsoft.Extensions.Logging.Abstractions;
using SAFinal.Server.Services.Chat;

namespace SAFinal.Tests.Support;

/// <summary>可手動撥動時間的 TimeProvider。</summary>
public sealed class FakeTime(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>假 LLM：記錄呼叫次數與收到的內容。</summary>
public sealed class FakeLlm(Func<string, string?>? reply = null, bool configured = true) : ILlmClient
{
    public int Calls { get; private set; }
    public string? LastSystem { get; private set; }
    public string? LastUser { get; private set; }
    public bool IsConfigured => configured;

    public Task<string?> CompleteAsync(string system, string userContent, CancellationToken ct = default)
    {
        Calls++;
        LastSystem = system;
        LastUser = userContent;
        return Task.FromResult(reply?.Invoke(userContent));
    }
}

public static class ChatFixtures
{
    private static readonly Lazy<RegulationIndex> Lazy = new(() =>
        RegulationIndex.FromJsonFile(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "regulations.json")));

    /// <summary>以 regulations.json 建立的索引（89 條，只建一次）。</summary>
    public static RegulationIndex Index => Lazy.Value;

    public static ChatService Service(ILlmClient? llm = null, ChatRateLimiter? limiter = null, TimeProvider? clock = null) =>
        new(new StaticRegulationIndexProvider(Index), llm ?? new NullLlmClient(),
            limiter ?? new ChatRateLimiter(clock ?? TimeProvider.System), NullLogger<ChatService>.Instance);
}
