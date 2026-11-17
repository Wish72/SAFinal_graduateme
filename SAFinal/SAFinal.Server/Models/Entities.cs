using Microsoft.AspNetCore.Identity;

namespace SAFinal.Server.Models;

// 對應 UML圖/03_類別圖_領域模型。欄位名稱用英文，註解標出類別圖上的中文屬性。
// 這個檔案是資料模型的唯一來源；調整欄位請同步更新 docs/ARCHITECTURE.md。

#region 列舉

/// <summary>修課狀態（06 狀態機圖）</summary>
public enum CourseStatus { InProgress, Passed, Failed, Unconfirmed }

/// <summary>學生自填課程時宣告的類別；科目表內的課不需要宣告。</summary>
public enum DeclaredCategory { GeneralEd, OtherDept, PhysicalEd, Military, Other }

public enum VersionStatus { Current, Superseded }

/// <summary>規則完整度（BR-05②）</summary>
public enum Completeness { Full, RequiredOnly }

/// <summary>文字來源（BR-05③）</summary>
public enum TextSource { Native, Ocr }

/// <summary>適用對照的來源方式（BR-04②）</summary>
public enum AssignmentSource { Official, CarriedOver }

/// <summary>門檻的判定方式</summary>
public enum ThresholdKind { Hours, Count, Score, Flag }

public enum ThresholdRecordStatus { Completed, InProgress, Unconfirmed }

/// <summary>課程來源：科目表建置，或學生新增修課紀錄時自填（通識、他系課）。</summary>
public enum CourseOrigin { Curriculum, SelfReported }

#endregion

/// <summary>學生帳號 Student。UserName＝學號；Email＝學號@學校信箱網域；EmailConfirmed＝已啟用。</summary>
public class Student : IdentityUser
{
    public string? Name { get; set; }
    /// <summary>系所（可因轉系與學號系所不同，BR-08⑤）</summary>
    public string Department { get; set; } = "";
    /// <summary>學制：學士班／學士後</summary>
    public string Program { get; set; } = "學士班";
    /// <summary>修讀方式（可空）：例如 單主修／雙主修</summary>
    public string? StudyMode { get; set; }
    /// <summary>分組（可空）：例如 化學工程組</summary>
    public string? Track { get; set; }
    /// <summary>入學年度（民國）</summary>
    public int AdmissionYear { get; set; }
    /// <summary>學號中的系所代碼（入學系所）</summary>
    public string DeptCode { get; set; } = "";
    public StudentIdDeptCode? DeptCodeRef { get; set; }
    /// <summary>驗證期限（可空）；已啟用後清空。逾期的待驗證帳號會被刪除（BR-09③）。</summary>
    public DateTimeOffset? VerificationDeadline { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<Enrollment> Enrollments { get; set; } = [];
    public List<StudentThresholdRecord> ThresholdRecords { get; set; } = [];
}

/// <summary>學號系所代碼 StudentIdDeptCode（BR-08③）</summary>
public class StudentIdDeptCode
{
    /// <summary>2 或 3 碼</summary>
    public string Code { get; set; } = "";
    public string Department { get; set; } = "";
    public string College { get; set; } = "";
    public string? Note { get; set; }
}

/// <summary>畢業規則版本 CurriculumVersion：一份科目表文件。</summary>
public class CurriculumVersion
{
    public int Id { get; set; }
    public string Department { get; set; } = "";
    public string College { get; set; } = "";
    public string Program { get; set; } = "學士班";
    public string? StudyMode { get; set; }
    /// <summary>分組表（例如化材 114 化學工程組）才有值；全系表為 null。</summary>
    public string? Track { get; set; }
    /// <summary>文件標示年度</summary>
    public int DocumentYear { get; set; }
    /// <summary>版本標籤，例如「115.4.10修訂版」</summary>
    public string? VersionLabel { get; set; }
    public DateOnly? RevisedOn { get; set; }
    public string SourceFile { get; set; } = "";
    public string? SourceUrl { get; set; }
    public string? FileHash { get; set; }
    public VersionStatus Status { get; set; } = VersionStatus.Current;
    public Completeness Completeness { get; set; } = Completeness.Full;
    public TextSource TextSource { get; set; } = TextSource.Native;
    /// <summary>整份版本的規則是否已建置並由第二位組員核對（BR-05③）。false 時所有類別列為待確認。</summary>
    public bool RulesConfirmed { get; set; }

    public List<CreditRequirement> CreditRequirements { get; set; } = [];
    public List<RequiredCourseRequirement> RequiredCourses { get; set; } = [];
    public List<ThresholdRequirement> Thresholds { get; set; } = [];
}

/// <summary>適用對照 CurriculumAssignment（BR-04）：系所＋學制＋修讀方式＋入學年度 → 版本。</summary>
public class CurriculumAssignment
{
    public int Id { get; set; }
    public string Department { get; set; } = "";
    public string Program { get; set; } = "學士班";
    /// <summary>該系有修讀方式時必填；沒有時為 null。</summary>
    public string? StudyMode { get; set; }
    public int AdmissionYear { get; set; }
    public AssignmentSource Source { get; set; } = AssignmentSource.Official;
    public int? CarriedOverFromYear { get; set; }
    public int CurriculumVersionId { get; set; }
    public CurriculumVersion CurriculumVersion { get; set; } = null!;
}

/// <summary>課程 Course。科目表沒有正式課碼，Code 可空；不以課名相似自動合併。</summary>
public class Course
{
    public int Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    /// <summary>英文課名（可空）：以中文課名完全相符，對照選課網頁的英文課名（Data/Seed/course-names-en.json）；對不到、或學生自填的課為 null。</summary>
    public string? NameEn { get; set; }
    /// <summary>學分，可到 0.5</summary>
    public decimal Credits { get; set; }
    public CourseOrigin Origin { get; set; } = CourseOrigin.Curriculum;
}

/// <summary>修課紀錄 Enrollment。同學生＋同課程＋同學期唯一（T-02）。</summary>
public class Enrollment
{
    public int Id { get; set; }
    public string StudentId { get; set; } = "";
    public Student Student { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    /// <summary>修課學期，格式「113-1」</summary>
    public string Term { get; set; } = "";
    public CourseStatus Status { get; set; }
    /// <summary>課程不在適用版本的採計規則內時，學生宣告的類別。</summary>
    public DeclaredCategory? DeclaredCategory { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    /// <summary>資料來源，目前固定「學生自填」</summary>
    public string Source { get; set; } = "學生自填";
}

/// <summary>學分要求 CreditRequirement。Category 是固定代號，見 CreditCategories。</summary>
public class CreditRequirement
{
    public int Id { get; set; }
    public int CurriculumVersionId { get; set; }
    public CurriculumVersion CurriculumVersion { get; set; } = null!;
    /// <summary>total／college_required／dept_required／dept_elective／general_ed</summary>
    public string Category { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal MinCredits { get; set; }
    /// <summary>dept_elective 專用：其中本系選修至少（27／31）</summary>
    public decimal? InDeptMinCredits { get; set; }
    /// <summary>dept_elective 專用：他系選修承認上限（12）</summary>
    public decimal? OtherDeptCap { get; set; }
    /// <summary>子條件與重疊規定（原文）</summary>
    public string? Notes { get; set; }
    public string? ApplicableTrack { get; set; }
    public bool RuleConfirmed { get; set; } = true;
    /// <summary>RuleConfirmed=false 時顯示的原因，例如「待通識中心規定」</summary>
    public string? PendingReason { get; set; }
    public int SortOrder { get; set; }

    public List<CourseCreditRule> CourseRules { get; set; } = [];
}

public static class CreditCategories
{
    public const string Total = "total";
    public const string CollegeRequired = "college_required";
    public const string DeptRequired = "dept_required";
    public const string DeptElective = "dept_elective";
    public const string GeneralEd = "general_ed";
}

/// <summary>課程採計規則 CourseCreditRule：某版本下，某門課採計到哪一類。</summary>
public class CourseCreditRule
{
    public int Id { get; set; }
    public int CreditRequirementId { get; set; }
    public CreditRequirement CreditRequirement { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    /// <summary>選修領域（年度脈絡），例如「資訊技術領域」</summary>
    public string? Domain { get; set; }
    /// <summary>表列學年學期，例如「一上」</summary>
    public string? ListedTerm { get; set; }
    public string? Condition { get; set; }
    public bool RuleConfirmed { get; set; } = true;
    public string? PendingReason { get; set; }
}

/// <summary>必修要求 RequiredCourseRequirement</summary>
public class RequiredCourseRequirement
{
    public int Id { get; set; }
    public int CurriculumVersionId { get; set; }
    public CurriculumVersion CurriculumVersion { get; set; } = null!;
    /// <summary>要求編號，例如「R-03」</summary>
    public string Code { get; set; } = "";
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    /// <summary>college_required 或 dept_required</summary>
    public string Category { get; set; } = "";
    public string? ListedTerm { get; set; }
    public string CompletionCondition { get; set; } = "修課狀態為已通過";
    public string? ApplicableTrack { get; set; }

    public List<CourseSubstitutionRule> Substitutions { get; set; } = [];
}

/// <summary>課程替代規則 CourseSubstitutionRule。取得抵修清單前不建置任何資料（T-04）。</summary>
public class CourseSubstitutionRule
{
    public int Id { get; set; }
    public int RequiredCourseRequirementId { get; set; }
    public RequiredCourseRequirement RequiredCourseRequirement { get; set; } = null!;
    public int SubstituteCourseId { get; set; }
    public Course SubstituteCourse { get; set; } = null!;
    public string? Condition { get; set; }
    public string SourceBasis { get; set; } = "";
    public bool RuleConfirmed { get; set; }
}

/// <summary>畢業門檻要求 ThresholdRequirement</summary>
public class ThresholdRequirement
{
    public int Id { get; set; }
    public int CurriculumVersionId { get; set; }
    public CurriculumVersion CurriculumVersion { get; set; } = null!;
    /// <summary>english／service_learning／physical_ed</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public ThresholdKind Kind { get; set; }
    /// <summary>Hours／Count 的達成值；規定未取得時為 null</summary>
    public decimal? TargetValue { get; set; }
    public string? Unit { get; set; }
    /// <summary>判定標準（文字）</summary>
    public string Criterion { get; set; } = "";
    public string SourceBasis { get; set; } = "";
    public bool RuleConfirmed { get; set; }
    public string? PendingReason { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>學生門檻紀錄 StudentThresholdRecord</summary>
public class StudentThresholdRecord
{
    public int Id { get; set; }
    public string StudentId { get; set; } = "";
    public Student Student { get; set; } = null!;
    public int ThresholdRequirementId { get; set; }
    public ThresholdRequirement ThresholdRequirement { get; set; } = null!;
    /// <summary>數值或時數（可空；Flag 類型不需要）。不得為負（T-09）。</summary>
    public decimal? Value { get; set; }
    public ThresholdRecordStatus Status { get; set; }
    public DateOnly OccurredOn { get; set; }
    public string? Note { get; set; }
    public string Source { get; set; } = "學生自填";
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>法規條文 RegulationArticle（資料來源/法規JSON/regulations.json）</summary>
public class RegulationArticle
{
    /// <summary>例如「0600090-13」</summary>
    public string Id { get; set; } = "";
    public string RegulationCode { get; set; } = "";
    public string RegulationName { get; set; } = "";
    public DateOnly AmendedOn { get; set; }
    public string? Chapter { get; set; }
    public int ArticleNo { get; set; }
    public string? Title { get; set; }
    /// <summary>引用標示，例如「長庚大學學則 第13條」</summary>
    public string Cite { get; set; } = "";
    /// <summary>主題標籤，JSON 陣列字串</summary>
    public string TopicsJson { get; set; } = "[]";
    public string Text { get; set; } = "";
}

/// <summary>開課班級 CourseSection（資料來源/課表/courses-115-1.json）</summary>
public class CourseSection
{
    /// <summary>開課序號</summary>
    public string Id { get; set; } = "";
    public string Term { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string Teacher { get; set; } = "";
    public decimal Credits { get; set; }
    public int Year { get; set; }
    public string ClassGroup { get; set; } = "";
    public string DeptId { get; set; } = "";
    public string Dept { get; set; } = "";
    public string Type { get; set; } = "";
    public string Lang { get; set; } = "";
    public string Note { get; set; } = "";
    public int? Enrolled { get; set; }
    public int? Capacity { get; set; }

    public List<ClassMeeting> Meetings { get; set; } = [];
}

/// <summary>上課時段 ClassMeeting</summary>
public class ClassMeeting
{
    public int Id { get; set; }
    public string CourseSectionId { get; set; } = "";
    public CourseSection CourseSection { get; set; } = null!;
    /// <summary>0=日 … 6=六</summary>
    public int Day { get; set; }
    public int StartPeriod { get; set; }
    public int EndPeriod { get; set; }
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
}
