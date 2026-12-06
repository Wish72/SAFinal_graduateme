using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services;

/// <summary>BR-09③（只在 Auth:RequireEmailVerification 開啟時）：每 10 分鐘刪除逾期未驗證的帳號，避免有人先註冊卻無法驗證而佔住學號。</summary>
public class PendingAccountCleanupService(IServiceScopeFactory scopes, TimeProvider clock, IOptions<AuthOptions> authOptions, ILogger<PendingAccountCleanupService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        do
        {
            try { await CleanupOnceAsync(stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "清理逾期待驗證帳號時發生錯誤");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>不要求信箱驗證時不執行（不會產生待驗證帳號）。</summary>
    public async Task<int> CleanupOnceAsync(CancellationToken ct = default)
    {
        if (!authOptions.Value.RequireEmailVerification) return 0;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SAFinalContext>();
        var now = clock.GetUtcNow();
        // 資料庫串聯刪除會一併清掉該帳號的相關資料
        var n = await db.Users.Where(u => !u.EmailConfirmed && u.VerificationDeadline != null && u.VerificationDeadline <= now)
            .ExecuteDeleteAsync(ct);
        if (n > 0) log.LogInformation("已刪除 {Count} 個逾期未驗證帳號", n);
        return n;
    }
}
