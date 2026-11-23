using System.Text.Json;
using System.Text.Json.Serialization;

namespace SAFinal.Server.Services.Seeding;

/// <summary>
/// 科目表採計規則檔（Data/Seed/curriculum-*.json）的 JSON 模型。一系一檔，檔內每個版本對應資料庫中一份現行全系版本。
/// 種子程式（DbSeeder）與自洽檢查（CurriculumRuleValidator）、測試共用；形狀見 ARCHITECTURE 2.2。
/// </summary>
public sealed class CurriculumRuleFile
{
    /// <summary>系所全名；種子程式以它對應資料庫版本，檔名只是標籤。</summary>
    public string Department { get; set; } = "";
    public List<CurriculumRuleVersion> Versions { get; set; } = [];

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static CurriculumRuleFile Parse(string json) =>
        JsonSerializer.Deserialize<CurriculumRuleFile>(json, JsonOptions) ?? throw new InvalidDataException("規則檔內容為空");

    public static CurriculumRuleFile Load(string path) => Parse(File.ReadAllText(path));

    /// <summary>目錄下所有規則檔（curriculum-*.json，不含科目表來源紀錄 curriculum-sources.json），依檔名排序。</summary>
    public static List<string> FindAll(string dir) =>
        !Directory.Exists(dir) ? [] :
        Directory.GetFiles(dir, "curriculum-*.json")
            .Where(f => !string.Equals(Path.GetFileName(f), "curriculum-sources.json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
}

public sealed class CurriculumRuleVersion
{
    public int DocumentYear { get; set; }
    /// <summary>版本是否已核對；預設 false。還要有核對者與日期才算（BR-05③）。</summary>
    public bool RulesConfirmed { get; set; }
    public string? ReviewedBy { get; set; }
    public DateOnly? ReviewedOn { get; set; }
    /// <summary>原始文件本身數字對不起來時的說明；有值時自洽檢查的數字錯誤降為警告，對不起來的類別列為待確認。</summary>
    public string? ConsistencyException { get; set; }
    public List<RuleCreditRequirement> CreditRequirements { get; set; } = [];
    public List<RuleRequiredCourse> RequiredCourses { get; set; } = [];
    public List<RuleElective> Electives { get; set; } = [];
    /// <summary>管院共構區塊的選修：一律列入系選修的待確認（BR-03②）。</summary>
    public List<RuleElective> CollegeElectives { get; set; } = [];
    public List<RuleSubstitution> Substitutions { get; set; } = [];

    /// <summary>核對三項（已核對、核對者、日期）是否齊全。</summary>
    public bool IsFullyReviewed =>
        RulesConfirmed && !string.IsNullOrWhiteSpace(ReviewedBy) && ReviewedOn is not null;
}

public sealed class RuleCreditRequirement
{
    public string Category { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal MinCredits { get; set; }
    public decimal? InDeptMinCredits { get; set; }
    public decimal? OtherDeptCap { get; set; }
    public string? Notes { get; set; }
    public bool RuleConfirmed { get; set; } = true;
    public string? PendingReason { get; set; }
    /// <summary>領域學分子條件（目前只允許放在 dept_elective）。</summary>
    public List<RuleSubRequirement> SubRequirements { get; set; } = [];
}

/// <summary>某選修領域（對應 electives[].domain）的已確認學分至少 MinCredits。</summary>
public sealed class RuleSubRequirement
{
    public string Domain { get; set; } = "";
    public decimal MinCredits { get; set; }
}

public sealed class RuleRequiredCourse
{
    public string Code { get; set; } = "";
    public string Category { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
    public string? ListedTerm { get; set; }
}

public sealed class RuleElective
{
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
    public string? Domain { get; set; }
    public string? ListedTerm { get; set; }
    /// <summary>預設已確認；false 時對應的採計規則為待確認，原因取 PendingReason。</summary>
    public bool RuleConfirmed { get; set; } = true;
    public string? PendingReason { get; set; }
}

/// <summary>科目表本身寫明的替代規則（例如擇一必修）。</summary>
public sealed class RuleSubstitution
{
    /// <summary>被替代的必修編號（requiredCourses 的 code）。</summary>
    public string RequiredCode { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
    /// <summary>依據，例如「科目表備註 4」。</summary>
    public string Basis { get; set; } = "";
    /// <summary>true：替代課視同必修，並另建同類別採計規則；false：只標示待確認。</summary>
    public bool RuleConfirmed { get; set; }
}
