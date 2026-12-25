using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Progress;

// 進度計算的輸入（純資料快照，不含 EF 實體）與輸出。計算器不碰 DbContext，方便單元測試（QR-03）。

#region 判定狀態

/// <summary>判定狀態（ARCHITECTURE 第 1 節）。</summary>
public static class JudgeStates
{
    public const string Done = "done";
    public const string NotDone = "not_done";
    public const string Pending = "pending";
    public const string RuleMissing = "rule_missing";
}

#endregion

#region 輸入快照

/// <summary>門數條件的計入上限：標記 Domain 的課程最多計入 MaxCourses 門。</summary>
public sealed record SubCapSnapshot(string Domain, int MaxCourses);

/// <summary>
/// 選修限制條件。有 MinCredits＝學分條件（Domains 一個且 Pick＝1 為單一領域至少 X 學分；否則為領域任選，至少 Pick 個領域各達 MinCredits）；
/// 有 MinCourses＝門數條件（池中標記的課程至少 MinCourses 門，Caps 限制某標記最多計入的門數）。
/// </summary>
public sealed record SubRequirementSnapshot(
    string Name, IReadOnlyList<string> Domains, int Pick, decimal? MinCredits, int? MinCourses, IReadOnlyList<SubCapSnapshot> Caps)
{
    /// <summary>單一領域至少 X 學分的簡便寫法（醫管既有條件）。</summary>
    public SubRequirementSnapshot(string domain, decimal minCredits)
        : this(domain + "至少", [domain], 1, minCredits, null, []) { }
}

/// <summary>學分要求（一個類別一筆）。</summary>
public sealed record CreditRequirementSnapshot(
    string Category, string Name, decimal MinCredits, decimal? InDeptMinCredits, decimal? OtherDeptCap,
    string? Notes, bool RuleConfirmed, string? PendingReason, IReadOnlyList<SubRequirementSnapshot>? SubRequirements = null);

/// <summary>替代規則（FR-06）。</summary>
public sealed record SubstituteSnapshot(int CourseId, string CourseName, bool RuleConfirmed, string SourceBasis);

/// <summary>必修要求。</summary>
public sealed record RequiredCourseSnapshot(
    string Code, int CourseId, string CourseName, decimal Credits, string Category, string? ListedTerm,
    IReadOnlyList<SubstituteSnapshot> Substitutes, string? CourseNameEn = null);

/// <summary>某個版本的規則快照。Classifications 的內容與 CurriculumResolver.GetClassificationsAsync 相同。</summary>
public sealed record RuleSnapshot(
    bool RulesConfirmed,
    Completeness Completeness,
    IReadOnlyList<CreditRequirementSnapshot> CreditRequirements,
    IReadOnlyDictionary<int, CourseClassification> Classifications,
    IReadOnlyList<RequiredCourseSnapshot> RequiredCourses);

/// <summary>學生的一筆修課紀錄。</summary>
public sealed record EnrollmentSnapshot(
    int Id, int CourseId, string CourseName, decimal Credits, string Term, CourseStatus Status, DeclaredCategory? DeclaredCategory,
    string? CourseNameEn = null,
    CreditTransferOutcome? CreditTransfer = null, int? TransferCourseId = null, decimal? TransferCredits = null, string? TransferCourseName = null);

#endregion

#region 輸出（JSON 形狀見 ARCHITECTURE 第 4 節 GET /api/progress）

public sealed record CreditItem(int EnrollmentId, string CourseName, string? CourseNameEn, decimal Credits, string Term, string? Reason, string? Note);

public sealed record CreditSub(string Key, string Name, decimal Required, decimal Confirmed, string State, string? Note);

/// <summary>通識子項（全人、英文、核心、多元）的進度；其他類別的 SubItems 為空。</summary>
public sealed record GeSubItem(
    string Key, string Name, decimal Required, decimal Confirmed, decimal InProgress, decimal Pending, string State,
    IReadOnlyList<string> Notes);

public sealed record CategoryProgress(
    string Key, string Name, string State,
    decimal? Required, decimal Confirmed, decimal? Missing, decimal Pending, decimal InProgress,
    IReadOnlyList<string> Notes,
    IReadOnlyList<CreditSub> Sub,
    IReadOnlyList<CreditItem> Counted,
    IReadOnlyList<CreditItem> NotCounted,
    IReadOnlyList<CreditItem> PendingItems,
    IReadOnlyList<GeSubItem> SubItems);

/// <summary>總學分圓圈的組成：Key＝graduation／double_major／minor；Label 是本地化名稱（畢業、雙主修、輔系）。</summary>
public sealed record TotalPart(string Key, string Label, decimal Required);

/// <summary>
/// Required／Missing 在版本沒有總學分要求時為 null。AddOnRequired／AddOnConfirmed＝各加修（狀態 ok）的要求與已確認學分加總，
/// 前端圓圈顯示 Required＋AddOnRequired、Confirmed＋AddOnConfirmed；Parts 是組成說明（沒有加修時為空）。本系各類別的數字不受影響。
/// </summary>
public sealed record CreditTotal(decimal? Required, decimal Confirmed, decimal? Missing, decimal Pending, decimal InProgress,
    decimal AddOnRequired = 0, decimal AddOnConfirmed = 0, IReadOnlyList<TotalPart>? Parts = null)
{
    public IReadOnlyList<TotalPart> Parts { get; init; } = Parts ?? [];
}

public sealed record UncategorizedCredits(IReadOnlyList<CreditItem> NotCounted, IReadOnlyList<CreditItem> PendingItems);

public sealed record CreditProgress(CreditTotal Total, IReadOnlyList<CategoryProgress> Categories, UncategorizedCredits Uncategorized);

public sealed record SubstituteUsed(string CourseName, string Basis);

public sealed record RequiredItem(
    string Code, string CourseName, string? CourseNameEn, decimal Credits, string? ListedTerm, string Category, string State,
    int? EnrollmentId, string? Term, SubstituteUsed? ViaSubstitute, string? Note);

/// <summary>門檻的一個分項：current／target 可為 null（例如英檢的通過方式）。</summary>
public sealed record ThresholdItem(string Name, decimal? Current, decimal? Target, string? Unit, string State, string? Note);

/// <summary>Key：physical_ed／shengeng／english_test。</summary>
public sealed record ThresholdProgress(
    string Key, string Name, string State, string? Basis, string? Detail, decimal? Shortfall, string? Unit, IReadOnlyList<ThresholdItem> Items);

/// <summary>全校共同規則版本（依入學學年度選出）：通識課程表與深耕學園規則的名稱與來源。</summary>
public sealed record RuleVersionInfo(string Key, string Name, string Document, string? Version, string? Url, string RetrievedOn, string? Applies);

/// <summary>GET /api/progress 的回應。</summary>
public sealed record ProgressResponse(
    Applicability Applicability,
    CreditProgress? Credits,
    IReadOnlyList<RequiredItem> Required,
    IReadOnlyList<ThresholdProgress> Thresholds,
    RuleVersionInfo? RuleVersion,
    IReadOnlyList<AddOnProgress>? AddOns = null)
{
    /// <summary>加修進度，雙主修在前；沒有加修時為空陣列。</summary>
    public IReadOnlyList<AddOnProgress> AddOns { get; init; } = AddOns ?? [];
}

#endregion

/// <summary>學期字串比較：學年 → 1 &lt; 2 &lt; S（暑修）。</summary>
public static class TermOrder
{
    public static (int Year, int Sem) Parse(string term)
    {
        var parts = term.Split('-', 2);
        var year = int.TryParse(parts[0], out var y) ? y : 0;
        var sem = parts.Length > 1 ? parts[1] switch { "1" => 1, "2" => 2, "S" => 3, _ => 9 } : 9;
        return (year, sem);
    }

    public static int Compare(string a, string b) => Parse(a).CompareTo(Parse(b));

    /// <summary>學分顯示用：去掉多餘小數位（15.0 → 15，0.50 → 0.5）。</summary>
    public static string Fmt(decimal v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
