using Microsoft.AspNetCore.Identity;

namespace SAFinal.Server.Models;

// 對應 UML圖/03_類別圖_領域模型。欄位名稱用英文，註解標出類別圖上的中文屬性。
// 這個檔案是資料模型的唯一來源；調整欄位請同步更新 docs/ARCHITECTURE.md。

#region 列舉

/// <summary>修課狀態（06 狀態機圖）</summary>
public enum CourseStatus { InProgress, Passed, Failed, Unconfirmed }

/// <summary>學生自填課程時宣告的類別（目前只有他系選修、系選修）；科目表內的課不需要宣告。DeptElective 加在最後，既有資料不受影響。</summary>
public enum DeclaredCategory { GeneralEd, OtherDept, PhysicalEd, Military, Other, DeptElective }

/// <summary>學生自行登錄的抵免結果（enrollment-records「登錄抵免結果」）：抵免新系課程、以他系選修承認、不予抵免。</summary>
public enum CreditTransferOutcome { Course, OtherDept, NotGranted }

public enum VersionStatus { Current, Superseded }

/// <summary>規則完整度（BR-05②）</summary>
public enum Completeness { Full, RequiredOnly }

/// <summary>文字來源（BR-05③）</summary>
public enum TextSource { Native, Ocr }

/// <summary>適用對照的來源方式（BR-04②）</summary>
public enum AssignmentSource { Official, CarriedOver }

/// <summary>全校共同項目的登錄狀態：修習中（只用於通識課程）、已通過、已抵免。沒有紀錄代表未完成。</summary>
public enum CommonStatus { InProgress, Passed, Waived }

/// <summary>課程來源：科目表建置，或學生新增修課紀錄時自填（通識、他系課）。</summary>
public enum CourseOrigin { Curriculum, SelfReported }

/// <summary>加修類別（FR-12）：雙主修或輔系；兩者可同時登記（各一個）。對外 API 字串為「雙主修」「輔系」，見 AddOnTypes。</summary>
public enum AddOnType { DoubleMajor, Minor }

/// <summary>輔系選修群組的方式：credits＝任選 N 學分；courses＝N 門選 M 門。</summary>
public enum MinorGroupKind { Credits, Courses }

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
    /// <summary>目前年級 1～7（大一～大七）；舊帳號可為空，學生儲存基本資料時寫入。</summary>
    public int? Grade { get; set; }
    /// <summary>學號中的系所代碼（入學系所）</summary>
    public string DeptCode { get; set; } = "";
    public StudentIdDeptCode? DeptCodeRef { get; set; }
    /// <summary>雙主修學系全名（可空）；null＝沒有登記雙主修（FR-12）。有值時 DoubleMajorYear、DoubleMajorCurriculumYear 必填。</summary>
    public string? DoubleMajorDepartment { get; set; }
    /// <summary>雙主修的申請學年度（可空，民國）。</summary>
    public int? DoubleMajorYear { get; set; }
    /// <summary>雙主修科目表年度（可空）：依加修學系哪一年入學的科目表。</summary>
    public int? DoubleMajorCurriculumYear { get; set; }
    /// <summary>輔系學系全名（可空）；null＝沒有登記輔系（FR-12）。有值時 MinorYear 必填。</summary>
    public string? MinorDepartment { get; set; }
    /// <summary>輔系的申請學年度（可空，民國）。</summary>
    public int? MinorYear { get; set; }
    /// <summary>驗證期限（可空）；已啟用後清空。逾期的待驗證帳號會被刪除（BR-09③）。</summary>
    public DateTimeOffset? VerificationDeadline { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<Enrollment> Enrollments { get; set; } = [];
    public List<GeneralEdRecord> GeneralEdRecords { get; set; } = [];
    public List<CommonItemState> CommonItemStates { get; set; } = [];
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
    /// <summary>上次依規則檔重建本版規則時的內容指紋（版本內容＋學院共構課程＋載入邏輯版本）；null 代表未記錄，下次啟動一定重建。</summary>
    public string? RulesContentHash { get; set; }

    public List<CreditRequirement> CreditRequirements { get; set; } = [];
    public List<RequiredCourseRequirement> RequiredCourses { get; set; } = [];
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
    /// <summary>
    /// 開課單位（BR-03）：科目表課程為學院（學院共構課，例如「管理學院」）或系所全名；學生自填的課為 null。
    /// 同一開課單位內同名同學分的課是同一門；不同開課單位即使同名同學分也是不同的課。
    /// </summary>
    public string? OfferingUnit { get; set; }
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
    /// <summary>抵免結果（可空）；null 代表沒有登錄。</summary>
    public CreditTransferOutcome? CreditTransfer { get; set; }
    /// <summary>抵免對象（可空）：只有 CreditTransfer＝Course 時有值。</summary>
    public int? TransferCourseId { get; set; }
    public Course? TransferCourse { get; set; }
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
    public List<CreditSubRequirement> SubRequirements { get; set; } = [];
}

/// <summary>
/// 學分要求的選修限制條件（隨學分要求刪除）。三種寫法共用同一張表：
/// 單一領域至少 X 學分（Domains 一個、Pick＝1、有 MinCredits，例如醫管「系管理四選二」至少 6 學分）；
/// 領域任選（有 MinCredits，Domains 多個或 Pick＞1，例如「四大領域任選二，各至少 12 學分」）；
/// 門數條件（有 MinCourses，Caps 可限制某標記最多計入幾門）。
/// </summary>
public class CreditSubRequirement
{
    public int Id { get; set; }
    public int CreditRequirementId { get; set; }
    public CreditRequirement CreditRequirement { get; set; } = null!;
    /// <summary>條件名稱（同一學分要求內不重複），例如「系管理四選二至少」。</summary>
    public string Name { get; set; } = "";
    /// <summary>條件池：對應 CourseCreditRule 的 Domain 或 Tags 的標記。</summary>
    public List<string> Domains { get; set; } = [];
    /// <summary>領域任選時，Domains 中至少要有幾個領域各達 MinCredits；預設 1。</summary>
    public int Pick { get; set; } = 1;
    /// <summary>每個領域至少的已確認學分；有值為學分條件。</summary>
    public decimal? MinCredits { get; set; }
    /// <summary>池中標記的課程至少幾門；有值為門數條件。</summary>
    public int? MinCourses { get; set; }
    /// <summary>門數條件中，某標記最多計入的門數。</summary>
    public List<SubRequirementCap> Caps { get; set; } = [];
    public int SortOrder { get; set; }
}

/// <summary>門數條件的計入上限：標記 Domain 的課程最多計入 MaxCourses 門。以 JSON 欄位存在 CreditSubRequirement 內。</summary>
public class SubRequirementCap
{
    public string Domain { get; set; } = "";
    public int MaxCourses { get; set; }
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
    /// <summary>第二個以後的領域或標記（課程同時屬於多個領域、或帶有「＋實驗課」這類標記）；限制條件判定用，標記集合 = {Domain} ∪ Tags。</summary>
    public List<string> Tags { get; set; } = [];
    /// <summary>true：這門課以他系選修計算（學院共構選修列入他系的版本），與他系課程共用承認上限。</summary>
    public bool CountsAsOtherDept { get; set; }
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

/// <summary>通識核心與多元的逐門紀錄（全校共同頁）。同學生同課名唯一；Domain 為空只出現在轉移來的舊紀錄。</summary>
public class GeneralEdRecord
{
    public int Id { get; set; }
    public string StudentId { get; set; } = "";
    public Student Student { get; set; } = null!;
    /// <summary>core／diverse</summary>
    public string Group { get; set; } = "";
    /// <summary>領域名稱；空＝未指定（待確認）</summary>
    public string? Domain { get; set; }
    /// <summary>common-rules.json 課程清單的 key；自填課為 null</summary>
    public string? CatalogKey { get; set; }
    public string Name { get; set; } = "";
    public decimal Credits { get; set; }
    public CommonStatus Status { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>全校共同項目的狀態：每個學生每個 Key 一列。Key：english_a／english_b／english_rw、pe_1～pe_4、shengeng_hours、shengeng_score、english_test。</summary>
public class CommonItemState
{
    public string StudentId { get; set; } = "";
    public Student Student { get; set; } = null!;
    public string Key { get; set; } = "";
    /// <summary>勾選式項目（英文三門、體育四學期）使用；沒有列代表未完成。</summary>
    public CommonStatus? Status { get; set; }
    /// <summary>shengeng_score 的總分</summary>
    public decimal? Value { get; set; }
    /// <summary>其餘內容（JSON），形狀依 Key，見 ARCHITECTURE</summary>
    public string? DetailJson { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>
/// 輔系規則 MinorRule（FR-12、BR-10）：教務處某學年度公告的某學系輔系科目表。以（加修學系, 申請學年度）為鍵。
/// 規則來自 Data/Seed/minor-rules.json；RuleConfirmed 為 false 時輔系判定列為待確認。
/// </summary>
public class MinorRule
{
    public int Id { get; set; }
    /// <summary>加修學系全名</summary>
    public string Department { get; set; } = "";
    /// <summary>申請學年度（民國）</summary>
    public int ApplicationYear { get; set; }
    /// <summary>至少修習學分</summary>
    public decimal MinCredits { get; set; }
    /// <summary>規則是否已由第二位組員對照原始科目表核對</summary>
    public bool RuleConfirmed { get; set; }
    /// <summary>原始科目表本身無法確定時的原因（例如學分寫「2 or 3」）；有值時判定列為待確認。</summary>
    public string? PendingReason { get; set; }
    /// <summary>原表備註（先修科目、抵免限制等，系統不檢核）</summary>
    public string? Notes { get; set; }
    /// <summary>拆分或改名時的原寫法對照（JSON：新課名 → 原表寫法），供追溯。</summary>
    public string? SourceNamesJson { get; set; }
    /// <summary>規則檔該版本內容的雜湊；內容沒變時啟動匯入不重建。</summary>
    public string? ContentHash { get; set; }

    public List<MinorRuleItem> Items { get; set; } = [];
    public List<MinorRuleGroup> Groups { get; set; } = [];
    public List<MinorRuleSubstitution> Substitutions { get; set; } = [];
}

/// <summary>輔系規則的一門課：必修（IsRequired、Code）或屬於某選修群組（GroupId）。</summary>
public class MinorRuleItem
{
    public int Id { get; set; }
    public int MinorRuleId { get; set; }
    public MinorRule MinorRule { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public bool IsRequired { get; set; }
    /// <summary>必修編號（例如 R1），替代規則以它指向必修；選修為 null。</summary>
    public string? Code { get; set; }
    public int? GroupId { get; set; }
    public MinorRuleGroup? Group { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>輔系選修群組：Kind＝Credits 時 Min 是任選學分，Kind＝Courses 時 Min 是要修幾門（N 選 M 的 M）。</summary>
public class MinorRuleGroup
{
    public int Id { get; set; }
    public int MinorRuleId { get; set; }
    public MinorRule MinorRule { get; set; } = null!;
    public string Name { get; set; } = "";
    public MinorGroupKind Kind { get; set; }
    public decimal Min { get; set; }
    public int SortOrder { get; set; }
    public List<MinorRuleItem> Items { get; set; } = [];
}

/// <summary>輔系必修的可替代科目：通過 SubstituteCourse 視同完成 RequiredItem。</summary>
public class MinorRuleSubstitution
{
    public int Id { get; set; }
    public int MinorRuleId { get; set; }
    public MinorRule MinorRule { get; set; } = null!;
    public int RequiredItemId { get; set; }
    public MinorRuleItem RequiredItem { get; set; } = null!;
    public int SubstituteCourseId { get; set; }
    public Course SubstituteCourse { get; set; } = null!;
    public string Basis { get; set; } = "";
}

/// <summary>開課班級 CourseSection（資料來源/課表/courses-<學年>-<學期>.json，最新學期）</summary>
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
