using System.Text.Json;
using System.Text.Json.Serialization;

namespace SAFinal.Server.Services.Common;

// 全校共同規則（Data/Seed/common-rules.json，design D1）。規定改版時改資料檔，不改程式。
// 規則檔裡的文字（領域名、通過方式名）附 *En 欄位；課名不翻譯（與其他課名一致）。

public sealed class CommonRulesFile
{
    public int Version { get; set; }
    public string? Description { get; set; }
    public List<RuleSet> RuleSets { get; set; } = [];
}

public sealed class RuleSource
{
    public string Document { get; set; } = "";
    public string? DocumentEn { get; set; }
    public string? Code { get; set; }
    public string? Version { get; set; }
    public string? Url { get; set; }
    public string RetrievedOn { get; set; } = "";
    public string? Applies { get; set; }
    public string? AppliesEn { get; set; }
    public string? ProvidedBy { get; set; }
}

public sealed class RuleSet
{
    /// <summary>ge-112（入學 ≤ 113）或 ge-114（入學 ≥ 114）</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public int? AdmissionYearFrom { get; set; }
    public int? AdmissionYearTo { get; set; }
    public RuleSource Source { get; set; } = new();
    public GeneralEdRules GeneralEd { get; set; } = new();
    public ThresholdRules Thresholds { get; set; } = new();

    public bool Covers(int year) => (AdmissionYearFrom is null || year >= AdmissionYearFrom) && (AdmissionYearTo is null || year <= AdmissionYearTo);
    public GroupDef Group(string key) => GeneralEd.Groups.First(g => g.Key == key);
    public GroupDef? FindGroup(string key) => GeneralEd.Groups.FirstOrDefault(g => g.Key == key);
}

public sealed class GeneralEdRules
{
    /// <summary>每學期選課上限（預選排課用；全校共同頁不讀）。</summary>
    public PerTermLimits? PerTermLimits { get; set; }
    public List<GroupDef> Groups { get; set; } = [];
    public List<CatalogCourse> Catalog { get; set; } = [];
    public List<WaiverDef> Waivers { get; set; } = [];
}

/// <summary>通識每學期選課上限：核心門數（不分領域合計）與多元學分。</summary>
public sealed class PerTermLimits
{
    public int CoreMaxCourses { get; set; }
    public decimal DiverseMaxCredits { get; set; }
    public string Basis { get; set; } = "";
    public string? BasisEn { get; set; }
    /// <summary>通識中心開、但不屬核心或多元的課名（正規化後比對開頭），例如榮譽學程「英文專修學習」抵通識英文領域。</summary>
    public List<string> NonCoreDiverse { get; set; } = [];
    public string? NonCoreDiverseBasis { get; set; }
}

public sealed class DomainDef
{
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public decimal? MinCredits { get; set; }
}

public sealed class EnglishCourseDef
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
}

public sealed class GroupDef
{
    /// <summary>holistic／english／core／diverse</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public decimal MinCredits { get; set; }
    /// <summary>diverse：至少涵蓋的領域數</summary>
    public int? MinDomains { get; set; }
    /// <summary>core 新制：每個領域至少門數</summary>
    public int? DomainMinCourses { get; set; }
    public List<DomainDef> Domains { get; set; } = [];
    /// <summary>english：固定三門課</summary>
    public List<EnglishCourseDef> Courses { get; set; } = [];
    /// <summary>holistic：課名</summary>
    public string? CourseName { get; set; }
    public string? CourseNameEn { get; set; }

    public string DisplayName => Msg.T(Name, NameEn ?? Name);
}

public sealed class CatalogCourse
{
    public string Key { get; set; } = "";
    public string Group { get; set; } = "";
    public string Domain { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
    public List<string> ExcludedDepartments { get; set; } = [];
    public List<string> ExcludedColleges { get; set; } = [];
}

public sealed class WaiverDef
{
    public string College { get; set; } = "";
    /// <summary>已通過這門修課紀錄（科目表內的必修課）時，抵免成立</summary>
    public string ByCourseName { get; set; } = "";
    public string Group { get; set; } = "";
    public string Domain { get; set; } = "";
    public string GrantsCourseName { get; set; } = "";
    public decimal Credits { get; set; }
}

public sealed class ThresholdRules
{
    public PhysicalEdRules PhysicalEd { get; set; } = new();
    public ShengengRules Shengeng { get; set; } = new();
    public EnglishTestRules EnglishTest { get; set; } = new();
}

public sealed class SemesterDef
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public string DisplayName => Msg.T(Name, NameEn ?? Name);
}

public sealed class PhysicalEdRules
{
    public List<SemesterDef> Semesters { get; set; } = [];
    public int Required { get; set; }
    public string Basis { get; set; } = "";
    public string? BasisEn { get; set; }
}

public sealed class ShengengCategory
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public string DisplayName => Msg.T(Name, NameEn ?? Name);
}

public sealed class ShengengRules
{
    /// <summary>hours（舊制）或 score（新制）</summary>
    public string Mode { get; set; } = "";
    public RuleSource Source { get; set; } = new();
    // hours
    public decimal PublicAffairsMin { get; set; }
    public decimal ServiceMin { get; set; }
    public decimal ArtCap { get; set; }
    public decimal HumanitiesCap { get; set; }
    public decimal ArtTotalMin { get; set; }
    // score
    public decimal MinScore { get; set; }
    public decimal MaxScore { get; set; }
    public List<ShengengCategory> Categories { get; set; } = [];
    public int MinTimesEach { get; set; }

    public string ItemKey => Mode == "hours" ? CommonKeys.ShengengHours : CommonKeys.ShengengScore;
}

public sealed class EnglishPart
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public decimal Min { get; set; }
    public string Group { get; set; } = "";
}

public sealed class EnglishPartGroup
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public decimal Min { get; set; }
}

public sealed class EnglishMethod
{
    public string Key { get; set; } = "";
    /// <summary>min_score／flag／peili／review</summary>
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public decimal? Min { get; set; }
    public string? Unit { get; set; }
    public string? UnitEn { get; set; }
    public string Article { get; set; } = "";
    public List<EnglishPart> Parts { get; set; } = [];
    public List<EnglishPartGroup> Groups { get; set; } = [];

    public string DisplayName => Msg.T(Name, NameEn ?? Name);
}

public sealed class EnglishTestRules
{
    public RuleSource Source { get; set; } = new();
    public List<EnglishMethod> Methods { get; set; } = [];
}

/// <summary>全校共同項目的固定 key（CommonItemState.Key）。</summary>
public static class CommonKeys
{
    public const string EnglishA = "english_a", EnglishB = "english_b", EnglishRw = "english_rw";
    public static readonly string[] Pe = ["pe_1", "pe_2", "pe_3", "pe_4"];
    public const string ShengengHours = "shengeng_hours", ShengengScore = "shengeng_score", EnglishTest = "english_test";

    public static readonly string[] EnglishCourses = [EnglishA, EnglishB, EnglishRw];
    public static readonly string[] All = [.. EnglishCourses, .. Pe, ShengengHours, ShengengScore, EnglishTest];
}

/// <summary>載入並提供 common-rules.json。單例；檔案在第一次使用時載入，格式錯誤直接丟例外（啟動時由 DbSeeder 先驗證）。</summary>
public class CommonRulesProvider
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private readonly Lazy<CommonRulesFile> _file;

    public CommonRulesProvider(IWebHostEnvironment env, IConfiguration config)
    {
        var dir = Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Seed:Directory"] ?? Path.Combine("Data", "Seed")));
        _file = new Lazy<CommonRulesFile>(() => LoadFile(Path.Combine(dir, "common-rules.json")));
    }

    /// <summary>測試用：直接從檔案建立。</summary>
    public CommonRulesProvider(string path) => _file = new Lazy<CommonRulesFile>(() => LoadFile(path));

    public static CommonRulesFile LoadFile(string path)
    {
        var f = JsonSerializer.Deserialize<CommonRulesFile>(File.ReadAllText(path), JsonOptions)
                ?? throw new InvalidOperationException($"無法讀取 {path}");
        if (f.RuleSets.Count == 0) throw new InvalidOperationException($"{path} 沒有任何規則集");
        return f;
    }

    public CommonRulesFile Data => _file.Value;

    /// <summary>依入學學年度選規則集：113（含）以前 ge-112，114（含）以後 ge-114。找不到涵蓋的規則集時用最後一組。</summary>
    public RuleSet ForAdmissionYear(int year) =>
        Data.RuleSets.FirstOrDefault(r => r.Covers(year)) ?? Data.RuleSets[^1];

    public RuleSet? Find(string key) => Data.RuleSets.FirstOrDefault(r => r.Key == key);
}
