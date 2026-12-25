using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SAFinal.Server.Services.Seeding;

/// <summary>
/// 輔系規則檔（Data/Seed/minor-rules.json）的 JSON 模型。檔案是一個陣列，每個元素是一份（加修學系, 申請學年度）的輔系科目表規則；
/// 檔案不存在或為空陣列時匯入步驟直接略過。形狀見 ARCHITECTURE 2.3。
/// </summary>
public sealed class MinorRuleJson
{
    public string Department { get; set; } = "";
    public int ApplicationYear { get; set; }
    public decimal MinCredits { get; set; }
    public bool RuleConfirmed { get; set; }
    public string? PendingReason { get; set; }
    public string? Notes { get; set; }
    public List<MinorRequiredJson> Required { get; set; } = [];
    public List<MinorGroupJson> Groups { get; set; } = [];
    public List<MinorSubstitutionJson> Substitutions { get; set; } = [];
    /// <summary>拆分或改名時：新課名 → 原表寫法（只供追溯，不影響計算）。</summary>
    public Dictionary<string, string> SourceNames { get; set; } = [];

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static List<MinorRuleJson> Parse(string json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<MinorRuleJson>>(json, JsonOptions) ?? [];

    /// <summary>檔案不存在或內容為空時回傳空清單；格式錯誤丟出例外（由匯入步驟記錄）。</summary>
    public static List<MinorRuleJson> Load(string path) => File.Exists(path) ? Parse(File.ReadAllText(path, Encoding.UTF8)) : [];

    /// <summary>此版本內容的雜湊（內容沒變時匯入不重建）。</summary>
    public string Hash() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, JsonOptions))));
}

public sealed class MinorRequiredJson
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
}

public sealed class MinorGroupJson
{
    public string Name { get; set; } = "";
    /// <summary>credits＝任選 N 學分；courses＝N 門選 M 門</summary>
    public string Kind { get; set; } = "";
    public decimal Min { get; set; }
    public List<MinorCourseJson> Courses { get; set; } = [];
}

public sealed class MinorCourseJson
{
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
}

public sealed class MinorSubstitutionJson
{
    public string RequiredCode { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
    public string Basis { get; set; } = "";
}
