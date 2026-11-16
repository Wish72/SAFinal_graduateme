namespace SAFinal.Server.Services.Chat;

/// <summary>
/// 單例：第一次使用時從資料庫載入 89 條條文並建立索引；資料庫沒有條文或讀取失敗時，退回 Data/Seed/regulations.json。
/// 載入失敗不會被快取，下一次請求會重試。
/// </summary>
public sealed class RegulationIndexProvider(IServiceScopeFactory scopes, ILogger<RegulationIndexProvider> log) : IRegulationIndexProvider
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private RegulationIndex? _index;

    public async Task<RegulationIndex> GetAsync(CancellationToken ct = default)
    {
        if (_index is not null) return _index;
        await _gate.WaitAsync(ct);
        try
        {
            if (_index is not null) return _index;

            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<Models.SAFinalContext>();
                var fromDb = await RegulationIndex.FromDatabaseAsync(db, ct);
                if (fromDb.Articles.Count > 0) return _index = fromDb;
                log.LogWarning("資料庫沒有法規條文，改讀 regulations.json");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "從資料庫載入法規失敗，改讀 regulations.json");
            }

            return _index = RegulationIndex.FromJsonFile(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "regulations.json"));
        }
        finally
        {
            _gate.Release();
        }
    }
}
