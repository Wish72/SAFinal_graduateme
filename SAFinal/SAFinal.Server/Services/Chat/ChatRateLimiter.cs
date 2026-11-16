namespace SAFinal.Server.Services.Chat;

/// <summary>課業諮詢的限流（BR-06⑤）：同一來源每分鐘 20、每天 100。記憶體內，被拒絕的請求不計次。</summary>
public class ChatRateLimiter(TimeProvider clock)
{
    public const int PerMinute = 20;
    public const int PerDay = 100;

    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private readonly Dictionary<string, List<DateTimeOffset>> _hits = [];
    private readonly object _gate = new();
    private DateTimeOffset _lastSweep;

    /// <summary>可以通過回傳 true 並記一次；超過任一上限回傳 false（不記次）。</summary>
    public bool TryAcquire(string source)
    {
        var now = clock.GetUtcNow();
        lock (_gate)
        {
            Sweep(now);
            if (!_hits.TryGetValue(source, out var list)) _hits[source] = list = [];
            list.RemoveAll(t => now - t >= Day);

            if (list.Count >= PerDay) return false;
            if (list.Count(t => now - t < Minute) >= PerMinute) return false;

            list.Add(now);
            return true;
        }
    }

    // 每小時清掉一天內沒有紀錄的來源，避免字典無限成長
    private void Sweep(DateTimeOffset now)
    {
        if (now - _lastSweep < TimeSpan.FromHours(1)) return;
        _lastSweep = now;
        foreach (var key in _hits.Where(kv => kv.Value.All(t => now - t >= Day)).Select(kv => kv.Key).ToList())
            _hits.Remove(key);
    }
}
