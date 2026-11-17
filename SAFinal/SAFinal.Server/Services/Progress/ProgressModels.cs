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

/// <summary>學分要求（一個類別一筆）。</summary>
public sealed record CreditRequirementSnapshot(
    string Category, string Name, decimal MinCredits, decimal? InDeptMinCredits, decimal? OtherDeptCap,
    string? Notes, bool RuleConfirmed, string? PendingReason);

/// <summary>替代規則（FR-06）。</summary>
public sealed record SubstituteSnapshot(int CourseId, string CourseName, bool RuleConfirmed, string SourceBasis);

/// <summary>必修要求。</summary>
public sealed record RequiredCourseSnapshot(
    string Code, int CourseId, string CourseName, decimal Credits, string Category, string? ListedTerm,
    IReadOnlyList<SubstituteSnapshot> Substitutes, string? CourseNameEn = null);

public sealed record ThresholdSnapshot(
    int Id, string Key, string Name, ThresholdKind Kind, decimal? TargetValue, string? Unit,
    string Criterion, string SourceBasis, bool RuleConfirmed, string? PendingReason);

/// <summary>某個版本的規則快照。Classifications 的內容與 CurriculumResolver.GetClassificationsAsync 相同。</summary>
public sealed record RuleSnapshot(
    bool RulesConfirmed,
    Completeness Completeness,
    IReadOnlyList<CreditRequirementSnapshot> CreditRequirements,
    IReadOnlyDictionary<int, CourseClassification> Classifications,
    IReadOnlyList<RequiredCourseSnapshot> RequiredCourses,
    IReadOnlyList<ThresholdSnapshot> Thresholds);

/// <summary>學生的一筆修課紀錄。</summary>
public sealed record EnrollmentSnapshot(
    int Id, int CourseId, string CourseName, decimal Credits, string Term, CourseStatus Status, DeclaredCategory? DeclaredCategory,
    string? CourseNameEn = null);

/// <summary>學生的一筆門檻紀錄。</summary>
public sealed record ThresholdRecordSnapshot(int RequirementId, decimal? Value, ThresholdRecordStatus Status);

#endregion

#region 輸出（JSON 形狀見 ARCHITECTURE 第 4 節 GET /api/progress）

public sealed record CreditItem(int EnrollmentId, string CourseName, string? CourseNameEn, decimal Credits, string Term, string? Reason, string? Note);

public sealed record CreditSub(string Key, string Name, decimal Required, decimal Confirmed, string State, string? Note);

public sealed record CategoryProgress(
    string Key, string Name, string State,
    decimal? Required, decimal Confirmed, decimal? Missing, decimal Pending, decimal InProgress,
    IReadOnlyList<string> Notes,
    IReadOnlyList<CreditSub> Sub,
    IReadOnlyList<CreditItem> Counted,
    IReadOnlyList<CreditItem> NotCounted,
    IReadOnlyList<CreditItem> PendingItems);

/// <summary>Required／Missing 在版本沒有總學分要求時為 null。</summary>
public sealed record CreditTotal(decimal? Required, decimal Confirmed, decimal? Missing, decimal Pending, decimal InProgress);

public sealed record UncategorizedCredits(IReadOnlyList<CreditItem> NotCounted, IReadOnlyList<CreditItem> PendingItems);

public sealed record CreditProgress(CreditTotal Total, IReadOnlyList<CategoryProgress> Categories, UncategorizedCredits Uncategorized);

public sealed record SubstituteUsed(string CourseName, string Basis);

public sealed record RequiredItem(
    string Code, string CourseName, string? CourseNameEn, decimal Credits, string? ListedTerm, string Category, string State,
    int? EnrollmentId, string? Term, SubstituteUsed? ViaSubstitute, string? Note);

public sealed record ThresholdProgress(
    int RequirementId, string Name, string State, string? Basis, string? Detail, decimal? Shortfall, string? Unit, int RecordCount);

/// <summary>GET /api/progress 的回應。</summary>
public sealed record ProgressResponse(
    Applicability Applicability,
    CreditProgress? Credits,
    IReadOnlyList<RequiredItem> Required,
    IReadOnlyList<ThresholdProgress> Thresholds);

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
