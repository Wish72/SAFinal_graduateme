using System.Text.Json;

namespace SAFinal.Server.Services;

/// <summary>
/// 系所中文名稱 → 英文名稱（Data/Seed/dept-names-en.json，由 資料來源/課表/fetch_courses.py 從選課網站取得，不自行翻譯）。
/// 只用在 GET /api/meta/departments 的 nameEn；找不到或檔案不存在時回 null。
/// </summary>
public class DepartmentNames
{
    private readonly Lazy<IReadOnlyDictionary<string, string>> _map;

    public DepartmentNames(IWebHostEnvironment env, IConfiguration config)
    {
        var dir = Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Seed:Directory"] ?? Path.Combine("Data", "Seed")));
        _map = new Lazy<IReadOnlyDictionary<string, string>>(() => Load(Path.Combine(dir, "dept-names-en.json")));
    }

    public string? English(string department) => _map.Value.GetValueOrDefault(department);

    private static IReadOnlyDictionary<string, string> Load(string path)
    {
        if (!File.Exists(path)) return new Dictionary<string, string>();
        return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? [];
    }
}
