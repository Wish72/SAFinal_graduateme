namespace SAFinal.Server.Services.Progress;

// 加修（雙主修、輔系）進度的輸出與計算上下文（change add-double-major-and-minor；JSON 形狀見 ARCHITECTURE 第 4 節 GET /api/progress 的 addOns）。

/// <summary>addOn.state：ok＝有規則並已判定；unsupported_year＝雙主修所選年度已不支援；no_rule＝找不到該學年度的輔系規則。</summary>
public static class AddOnStates
{
    public const string Ok = "ok";
    public const string UnsupportedYear = "unsupported_year";
    public const string NoRule = "no_rule";
}

/// <summary>addOn.type 與基本資料 API 共用的字串。</summary>
public static class AddOnTypes
{
    public const string DoubleMajor = "雙主修";
    public const string Minor = "輔系";

    public static string? ToText(Models.AddOnType? t) => t switch
    {
        Models.AddOnType.DoubleMajor => DoubleMajor,
        Models.AddOnType.Minor => Minor,
        _ => null,
    };

    /// <summary>「雙主修」「輔系」→ 列舉；其他字串回 null（空白／「無」由呼叫端先處理）。</summary>
    public static Models.AddOnType? Parse(string? text) => text?.Trim() switch
    {
        DoubleMajor => Models.AddOnType.DoubleMajor,
        Minor => Models.AddOnType.Minor,
        _ => null,
    };
}

/// <summary>學系限制：醫學系、中醫學系學生不能登記加修，也不能被加修（中醫系修讀醫學系的雙主修另依修讀方式處理）。</summary>
public static class AddOnDepartments
{
    public static readonly string[] Excluded = ["醫學系", "中醫學系"];
    public static bool IsExcluded(string? department) => department is not null && Excluded.Contains(department);
}

/// <summary>加修必修的一門課（輔系必修或雙主修的加修學系系必修）。Substitutes 是可替代的課名（輔系表上的可替代科目、雙主修的替代規則）。</summary>
public sealed record AddOnRequiredItem(
    string Code, string CourseName, string? CourseNameEn, decimal Credits, string State,
    int? EnrollmentId, string? Term, SubstituteUsed? ViaSubstitute, string? Note, IReadOnlyList<string> Substitutes);

/// <summary>選修群組裡的一門課。State：done／in_progress／pending／todo。</summary>
public sealed record AddOnGroupCourse(string Name, string? NameEn, decimal Credits, string State);

/// <summary>輔系選修群組進度。Kind＝credits（Required／Confirmed 為學分）或 courses（為門數）。</summary>
public sealed record AddOnGroupProgress(
    string Name, string Kind, decimal Required, decimal Confirmed, string State, string? Note, IReadOnlyList<AddOnGroupCourse> Courses);

/// <summary>
/// GET /api/progress 的 addOns 一項。state 不是 ok 時只有 label／notes（與 availableYears），沒有數字與判定（judge 為 null）。
/// Required／Missing 在雙主修找不到加修學系系必修時為 null。
/// </summary>
public sealed record AddOnProgress(
    string Type, string Department, int Year, int? CurriculumYear, string State, string Label, string? Applies,
    IReadOnlyList<string> Notes,
    decimal? Required, decimal Confirmed, decimal? Missing, decimal Pending, decimal InProgress, string? Judge,
    IReadOnlyList<AddOnGroupProgress> Groups,
    IReadOnlyList<AddOnRequiredItem> RequiredItems,
    IReadOnlyList<AddOnRequiredItem> IncompleteRequired,
    IReadOnlyList<int> AvailableYears);

/// <summary>
/// 進度計算的加修上下文（design 決策 5）：DoubleMajorEnrollmentIds＝用來滿足加修學系系必修的修課紀錄（不計入本系任何類別與畢業總學分）；
/// MinorCourseIds＝輔系規則上的課程（本系版本沒有採計規則時以本系選修採計）。
/// </summary>
public sealed record AddOnContext(IReadOnlySet<int> DoubleMajorEnrollmentIds, IReadOnlySet<int> MinorCourseIds)
{
    public static readonly AddOnContext Empty = new(new HashSet<int>(), new HashSet<int>());
}

/// <summary>單一加修（雙主修或輔系）的評估結果：進度顯示用的 Progress 與給學分計算器的 Context。</summary>
public sealed record AddOnEvaluation(AddOnProgress Progress, AddOnContext Context);

/// <summary>學生全部加修的評估結果：Progresses 雙主修在前、輔系在後；沒有加修時為空。Context 是兩者合併後交給學分計算的上下文。</summary>
public sealed record AddOnEvaluations(IReadOnlyList<AddOnProgress> Progresses, AddOnContext Context)
{
    public static readonly AddOnEvaluations None = new([], AddOnContext.Empty);
}
