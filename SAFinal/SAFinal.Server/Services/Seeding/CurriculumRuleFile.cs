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
    /// <summary>學制，預設「學士班」；只能是學士班或學士後（寫 null 視同預設）。</summary>
    public string? Program { get; set; } = RuleValues.DefaultProgram;
    /// <summary>修讀方式，預設 null（沒有修讀方式）；只能是 null、單主修或雙主修。</summary>
    public string? StudyMode { get; set; }
    /// <summary>版本是否已核對；預設 false。還要有核對者與日期才算（BR-05③）。</summary>
    public bool RulesConfirmed { get; set; }
    public string? ReviewedBy { get; set; }
    public DateOnly? ReviewedOn { get; set; }
    /// <summary>原始文件本身數字對不起來時的說明；有值時自洽檢查的數字錯誤降為警告，對不起來的類別列為待確認。</summary>
    public string? ConsistencyException { get; set; }
    public List<RuleCreditRequirement> CreditRequirements { get; set; } = [];
    public List<RuleRequiredCourse> RequiredCourses { get; set; } = [];
    public List<RuleElective> Electives { get; set; } = [];
    /// <summary>學院共構區塊的選修；如何採計見 <see cref="CollegeElectivesCountAs"/>。</summary>
    public List<RuleElective> CollegeElectives { get; set; } = [];
    /// <summary>
    /// 學院共構選修的採計方式：pending（預設，管院）＝列入系選修的待確認（BR-03②）；
    /// otherDept（工學院寫明列入他系選修）＝以他系選修計算，與他系課程共用承認上限。
    /// </summary>
    public string CollegeElectivesCountAs { get; set; } = CollegeElectivesModes.Pending;
    public List<RuleSubstitution> Substitutions { get; set; } = [];

    /// <summary>實際學制：沒寫（null）時為學士班。</summary>
    [JsonIgnore] public string EffectiveProgram => Program ?? RuleValues.DefaultProgram;

    /// <summary>核對三項（已核對、核對者、日期）是否齊全。</summary>
    public bool IsFullyReviewed =>
        RulesConfirmed && !string.IsNullOrWhiteSpace(ReviewedBy) && ReviewedOn is not null;
}

/// <summary>規則檔 program、studyMode 的合法值。</summary>
public static class RuleValues
{
    public const string DefaultProgram = "學士班";
    public static readonly string[] Programs = [DefaultProgram, "學士後"];
    public static readonly string[] StudyModes = ["單主修", "雙主修"];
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
    /// <summary>選修限制條件（目前只允許放在 dept_elective）。</summary>
    public List<RuleSubRequirement> SubRequirements { get; set; } = [];
}

/// <summary>collegeElectivesCount 的合法值。</summary>
public static class CollegeElectivesModes
{
    public const string Pending = "pending";
    public const string OtherDept = "otherDept";
}

/// <summary>
/// 選修限制條件，三種寫法：
/// 舊寫法 {domain, minCredits}＝單一領域至少 X 學分（Name 預設「&lt;領域&gt;至少」、Domains＝[domain]、Pick＝1）；
/// 領域任選 {name, domains, pick, minCredits}；門數條件 {name, domains, minCourses, caps}。
/// </summary>
public sealed class RuleSubRequirement
{
    /// <summary>舊寫法的單一領域；有值時視為 Domains＝[Domain]。</summary>
    public string? Domain { get; set; }
    public string? Name { get; set; }
    public List<string> Domains { get; set; } = [];
    public int Pick { get; set; } = 1;
    public decimal? MinCredits { get; set; }
    public int? MinCourses { get; set; }
    public List<RuleCap> Caps { get; set; } = [];

    /// <summary>實際的條件池：Domains 有值就用它，否則退回舊寫法的 Domain。</summary>
    [JsonIgnore]
    public IReadOnlyList<string> EffectiveDomains =>
        Domains.Count > 0 ? Domains : !string.IsNullOrWhiteSpace(Domain) ? [Domain] : [];

    /// <summary>實際的條件名稱：沒寫 name 時，只有單一領域的條件可用「&lt;領域&gt;至少」，多領域條件必須寫 name（否則為空字串，自洽檢查會擋下）。</summary>
    [JsonIgnore]
    public string EffectiveName =>
        !string.IsNullOrWhiteSpace(Name) ? Name : EffectiveDomains.Count == 1 ? EffectiveDomains[0] + "至少" : "";
}

/// <summary>門數條件的計入上限：標記 Domain 的課程最多計入 MaxCourses 門。</summary>
public sealed class RuleCap
{
    public string Domain { get; set; } = "";
    public int MaxCourses { get; set; }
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
    /// <summary>第二個以後的領域或標記；課程的標記集合 = {Domain} ∪ Tags（限制條件判定用）。</summary>
    public List<string> Tags { get; set; } = [];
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
