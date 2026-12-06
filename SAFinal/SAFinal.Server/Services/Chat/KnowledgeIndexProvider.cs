using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Common;

namespace SAFinal.Server.Services.Chat;

/// <summary>取得知識索引（第一次使用時才建立）。</summary>
public interface IKnowledgeIndexProvider
{
    Task<KnowledgeIndex> GetAsync(CancellationToken ct = default);
}

/// <summary>測試與固定資料用。</summary>
public sealed class StaticKnowledgeIndexProvider(KnowledgeIndex index) : IKnowledgeIndexProvider
{
    public Task<KnowledgeIndex> GetAsync(CancellationToken ct = default) => Task.FromResult(index);
}

/// <summary>
/// 單例：第一次使用時建立全部知識段落（法規條文、各系科目表規則、全校共同規則）並快取在記憶體。
/// 法規與科目表讀自資料庫、全校共同規則讀自 common-rules.json；資料庫讀取失敗或沒有法規條文時，改讀 Data/Seed 下的
/// regulations.json 與 curriculum-*.json（科目表沒有適用對照，只列文件年度）。
/// 載入失敗不會被快取，下一次請求會重試；全校共同規則讀取失敗只略過那一類，不影響法規。
/// </summary>
public sealed class KnowledgeIndexProvider(IServiceScopeFactory scopes, ILogger<KnowledgeIndexProvider> log, string? seedDir = null) : IKnowledgeIndexProvider
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _seedDir = seedDir ?? Path.Combine(AppContext.BaseDirectory, "Data", "Seed");
    private KnowledgeIndex? _index;

    public async Task<KnowledgeIndex> GetAsync(CancellationToken ct = default)
    {
        if (_index is not null) return _index;
        await _gate.WaitAsync(ct);
        try
        {
            if (_index is not null) return _index;

            List<KnowledgeChunk> chunks;
            try
            {
                chunks = await FromDatabaseAsync(ct);
                if (!chunks.Any(c => c.SourceType == KnowledgeSourceTypes.Regulation))
                {
                    log.LogWarning("資料庫沒有法規條文，改讀 Data/Seed 的規則檔");
                    chunks = FromFiles();
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "從資料庫建立知識段落失敗，改讀 Data/Seed 的規則檔");
                chunks = FromFiles();
            }

            var index = new KnowledgeIndex(chunks);
            log.LogInformation("知識索引建立完成：法規 {Reg} 段、科目表 {Cur} 段、全校共同規則 {Com} 段", 
                chunks.Count(c => c.SourceType == KnowledgeSourceTypes.Regulation),
                chunks.Count(c => c.SourceType == KnowledgeSourceTypes.Curriculum),
                chunks.Count(c => c.SourceType == KnowledgeSourceTypes.Common));
            return _index = index;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<KnowledgeChunk>> FromDatabaseAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SAFinalContext>();

        var chunks = new List<KnowledgeChunk>();
        chunks.AddRange(KnowledgeChunkBuilder.FromRegulationRows(await db.RegulationArticles.AsNoTracking().ToListAsync(ct)));

        var versions = await db.CurriculumVersions.AsNoTracking()
            .Where(v => v.Status == VersionStatus.Current && v.Track == null && v.CreditRequirements.Any())
            .Include(v => v.CreditRequirements).ThenInclude(r => r.SubRequirements)
            .Include(v => v.RequiredCourses).ThenInclude(r => r.Course)
            .Include(v => v.RequiredCourses).ThenInclude(r => r.Substitutions).ThenInclude(s => s.SubstituteCourse)
            .AsSplitQuery().ToListAsync(ct);
        var ids = versions.Select(v => v.Id).ToList();
        var assignments = await db.CurriculumAssignments.AsNoTracking().Where(a => ids.Contains(a.CurriculumVersionId)).ToListAsync(ct);
        chunks.AddRange(KnowledgeChunkBuilder.FromCurriculum(KnowledgeChunkBuilder.DocsFromEntities(versions, assignments)));

        chunks.AddRange(CommonChunks());
        return chunks;
    }

    private List<KnowledgeChunk> FromFiles()
    {
        var chunks = new List<KnowledgeChunk>();
        chunks.AddRange(KnowledgeChunkBuilder.RegulationsFromJson(Path.Combine(_seedDir, "regulations.json")));
        try { chunks.AddRange(KnowledgeChunkBuilder.FromCurriculum(KnowledgeChunkBuilder.DocsFromRuleFiles(_seedDir))); }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning(ex, "讀取 curriculum-*.json 失敗，略過各系科目表規則"); }
        chunks.AddRange(CommonChunks());
        return chunks;
    }

    private List<KnowledgeChunk> CommonChunks()
    {
        try { return [.. KnowledgeChunkBuilder.FromCommonRules(CommonRulesProvider.LoadFile(Path.Combine(_seedDir, "common-rules.json")))]; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "讀取 common-rules.json 失敗，略過全校共同規則");
            return [];
        }
    }
}
