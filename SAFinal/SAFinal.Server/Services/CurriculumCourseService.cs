using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services;

/// <summary>
/// 課程清單的一門課。外系清單（指定 department）時：Category／CategoryName 是該課在外系版本的類別（只作參考）；
/// InOwnVersion＝同一門課也在學生本系適用版本內（同學院的學院共構課，會依本系類別採計）；
/// SameNameInOwnDept＝不是同一門課，但本系適用版本內有同名同學分的課（只用來提示）。本系清單兩者都是 false。
/// AddOn／AddOnGroup（只有本系清單附加的加修科目有值）：AddOn＝double_major／minor，AddOnGroup＝分組標題（例如「輔系：資訊工程學系」）；
/// 這些項目的 Domain 是小節名稱（輔系的「必修」、選修群組名稱、「可替代科目」），Required＝是否必修。
/// </summary>
public sealed record CurriculumCourseDto(int CourseId, string Name, string? NameEn, decimal Credits, string? Category, string? CategoryName,
    string? Domain, string? ListedTerm, bool Required, bool InOwnVersion = false, bool SameNameInOwnDept = false, string? AddOn = null, string? AddOnGroup = null);

/// <summary>CurriculumCourseDto.AddOn 的值。</summary>
public static class AddOnKinds
{
    public const string DoubleMajor = "double_major";
    public const string Minor = "minor";
}

/// <summary>GET /api/curriculum/courses：適用版本的課程清單，或指定系所的外系科目表清單，供新增修課紀錄時選課（FR-03）。</summary>
public class CurriculumCourseService(SAFinalContext db, CurriculumResolver resolver)
{
    public static string UnknownDepartmentMessage => Msg.T("找不到這個系所", "Department not found");

    /// <summary>
    /// department 省略或與學生本系相同 → 本系適用版本的課程加上學生自填過的課，之後附加學生登記的雙主修、輔系科目（add-on 欄位）；
    /// 指定其他系所 → 該系、與學生相同學制及入學年度適用版本的課程（design D4），不附自填課程；系所不存在丟 400。
    /// </summary>
    public async Task<List<CurriculumCourseDto>> GetCoursesAsync(Student s, string? department = null, CancellationToken ct = default)
    {
        department = department?.Trim();
        if (string.IsNullOrEmpty(department) || department == s.Department) return await OwnCoursesAsync(s, ct);
        if (!await db.StudentIdDeptCodes.AnyAsync(c => c.Department == department, ct))
            throw ServiceException.Invalid(UnknownDepartmentMessage, "department");
        return await OtherDeptCoursesAsync(s, department, ct);
    }

    private async Task<List<CurriculumCourseDto>> OwnCoursesAsync(Student s, CancellationToken ct)
    {
        var applicability = await resolver.ResolveAsync(s, ct);
        var list = new List<CurriculumCourseDto>();
        var seen = new HashSet<int>();
        if (applicability.CurriculumVersionId is { } vid)
            foreach (var c in await VersionCoursesAsync(vid, ct))
                if (seen.Add(c.CourseId)) list.Add(c);

        // 學生自填過的課（通識、他系課）：沒有版本類別，category=null
        var mine = await db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == s.Id && e.Course.Origin == CourseOrigin.SelfReported)
            .Select(e => new { e.CourseId, e.Course.Name, e.Course.NameEn, e.Course.Credits }).Distinct().OrderBy(e => e.Name).ToListAsync(ct);
        foreach (var m in mine)
            if (seen.Add(m.CourseId))
                list.Add(new(m.CourseId, m.Name, m.NameEn, m.Credits, null, null, null, null, false));

        list.AddRange(await AddOnCoursesAsync(s, ct));
        return list;
    }

    /// <summary>
    /// 本系清單附加的加修科目（enrollment-records「本系科目表清單列出加修科目」）：雙主修在前，列出所選科目表年度的全部系必修（含替代課）；
    /// 輔系列出輔系規則的全部課（必修、各選修群組、可替代科目）。同一分組內同一門課只列一次。
    /// </summary>
    private async Task<List<CurriculumCourseDto>> AddOnCoursesAsync(Student s, CancellationToken ct)
    {
        var list = new List<CurriculumCourseDto>();
        if (!string.IsNullOrWhiteSpace(s.DoubleMajorDepartment) && s.DoubleMajorCurriculumYear is { } cy)
        {
            var dept = s.DoubleMajorDepartment;
            // 與加修進度同一套解析：學士班、無修讀方式、所選科目表年度
            var app = await resolver.ResolveAsync(new Student { Id = s.Id, Department = dept, Program = "學士班", AdmissionYear = cy }, ct);
            if (app.IsOk && app.CurriculumVersionId is { } vid)
            {
                var group = Msg.T($"雙主修：{dept}系必修", $"Double major: required courses of {dept}");
                var rows = await db.RequiredCourseRequirements.AsNoTracking()
                    .Where(r => r.CurriculumVersionId == vid && r.Category == CreditCategories.DeptRequired && r.ApplicableTrack == null)
                    .OrderBy(r => r.Id)
                    .Select(r => new
                    {
                        r.CourseId, r.Course.Name, r.Course.NameEn, r.Course.Credits, r.ListedTerm,
                        Subs = r.Substitutions.Select(x => new { x.SubstituteCourseId, x.SubstituteCourse.Name, x.SubstituteCourse.NameEn, x.SubstituteCourse.Credits }).ToList(),
                    }).ToListAsync(ct);
                var seen = new HashSet<int>();
                foreach (var r in rows)
                    if (seen.Add(r.CourseId))
                        list.Add(new(r.CourseId, r.Name, r.NameEn, r.Credits, null, null, null, Msg.Data(r.ListedTerm), true, AddOn: AddOnKinds.DoubleMajor, AddOnGroup: group));
                var sub = Msg.T("可替代科目", "Substitute courses");
                foreach (var r in rows)
                    foreach (var x in r.Subs)
                        if (seen.Add(x.SubstituteCourseId))
                            list.Add(new(x.SubstituteCourseId, x.Name, x.NameEn, x.Credits, null, null, sub, null, false, AddOn: AddOnKinds.DoubleMajor, AddOnGroup: group));
            }
        }

        if (!string.IsNullOrWhiteSpace(s.MinorDepartment) && s.MinorYear is { } year)
        {
            var dept = s.MinorDepartment;
            var rule = await db.MinorRules.AsNoTracking().AsSplitQuery()
                .Include(r => r.Items).ThenInclude(i => i.Course).Include(r => r.Groups)
                .Include(r => r.Substitutions).ThenInclude(x => x.SubstituteCourse)
                .FirstOrDefaultAsync(r => r.Department == dept && r.ApplicationYear == year, ct);
            if (rule is not null)
            {
                var group = Msg.T($"輔系：{dept}", $"Minor: {dept}");
                var groupNames = rule.Groups.ToDictionary(g => g.Id, g => g.Name);
                var seen = new HashSet<int>();
                var requiredLabel = Msg.T("必修", "Required");
                foreach (var i in rule.Items.OrderByDescending(i => i.IsRequired).ThenBy(i => i.SortOrder))
                    if (seen.Add(i.CourseId))
                        list.Add(new(i.CourseId, i.Course.Name, i.Course.NameEn, i.Course.Credits, null, null,
                            i.IsRequired ? requiredLabel : i.GroupId is { } gid ? Msg.Data(groupNames[gid]) : null, null, i.IsRequired,
                            AddOn: AddOnKinds.Minor, AddOnGroup: group));
                var sub = Msg.T("可替代科目", "Substitute courses");
                foreach (var x in rule.Substitutions)
                    if (seen.Add(x.SubstituteCourseId))
                        list.Add(new(x.SubstituteCourseId, x.SubstituteCourse.Name, x.SubstituteCourse.NameEn, x.SubstituteCourse.Credits, null, null, sub, null, false,
                            AddOn: AddOnKinds.Minor, AddOnGroup: group));
            }
        }
        return list;
    }

    private async Task<List<CurriculumCourseDto>> OtherDeptCoursesAsync(Student s, string department, CancellationToken ct)
    {
        // 以學生為底，只換系所；修讀方式與分組清空（BR-04 的年度沿用照常）。
        // 學生登記該系雙主修時，改用學生選的雙主修科目表年度（學士班），與加修進度採用的版本一致。
        var (program, year) = s.DoubleMajorDepartment == department && s.DoubleMajorCurriculumYear is { } cy
            ? ("學士班", cy) : (s.Program, s.AdmissionYear);
        var probe = new Student { Id = s.Id, Department = department, Program = program, AdmissionYear = year };
        var applicability = await resolver.ResolveAsync(probe, ct);
        if (applicability.CurriculumVersionId is null && (program, year) != (s.Program, s.AdmissionYear))
        {
            // 所選的雙主修科目表年度不支援：退回依學生入學年度列課，學生仍能選課
            (program, year) = (s.Program, s.AdmissionYear);
            applicability = await resolver.ResolveAsync(new Student { Id = s.Id, Department = department, Program = program, AdmissionYear = year }, ct);
        }
        List<int> versionIds;
        if (applicability.CurriculumVersionId is { } vid) versionIds = [vid];
        else if (applicability.State == ApplicabilityStates.NeedStudyMode)
            // 有修讀方式的系（例如中醫系）：合併該年度所有修讀方式的全系版本
            versionIds = await db.CurriculumAssignments.AsNoTracking()
                .Where(a => a.Department == department && a.Program == program && a.AdmissionYear == year && a.StudyMode != null)
                .OrderBy(a => a.StudyMode).Select(a => a.CurriculumVersionId).Distinct().ToListAsync(ct);
        else versionIds = [];

        var list = new List<CurriculumCourseDto>();
        var seen = new HashSet<int>();
        foreach (var id in versionIds)
            foreach (var c in await VersionCoursesAsync(id, ct))
                if (seen.Add(c.CourseId)) list.Add(c);

        if (list.Count == 0) return list;

        // 提示用：與本系適用版本比對（不影響採計）
        var own = await resolver.ResolveAsync(s, ct);
        var ownCourses = own.CurriculumVersionId is { } ownVid ? await VersionCoursesAsync(ownVid, ct) : [];
        var ownIds = ownCourses.Select(c => c.CourseId).ToHashSet();
        var ownNames = ownCourses.Select(c => (c.Name, c.Credits)).ToHashSet();
        return list.Select(c => ownIds.Contains(c.CourseId)
            ? c with { InOwnVersion = true }
            : c with { SameNameInOwnDept = ownNames.Contains((c.Name, c.Credits)) }).ToList();
    }

    /// <summary>一個版本的課程：同一課只列一筆；必修與選修都掛過時以必修為準（見 CurriculumResolver.GetClassificationsAsync）。</summary>
    private async Task<List<CurriculumCourseDto>> VersionCoursesAsync(int vid, CancellationToken ct)
    {
        var classes = await resolver.GetClassificationsAsync(vid, ct);
        var requiredReqs = await db.RequiredCourseRequirements.AsNoTracking()
            .Where(r => r.CurriculumVersionId == vid)
            .Select(r => new { r.CourseId, r.Course.Name, r.Course.NameEn, r.Course.Credits, r.ListedTerm }).ToListAsync(ct);
        var requiredSet = requiredReqs.Select(r => r.CourseId).ToHashSet();
        var rules = await db.CourseCreditRules.AsNoTracking()
            .Where(r => r.CreditRequirement.CurriculumVersionId == vid)
            .Select(r => new { r.CourseId, r.Course.Name, r.Course.NameEn, r.Course.Credits, r.Domain, r.ListedTerm, r.CreditRequirement.SortOrder })
            .ToListAsync(ct);

        var list = new List<CurriculumCourseDto>();
        var seen = new HashSet<int>();
        foreach (var r in rules.OrderBy(r => r.SortOrder).ThenBy(r => r.Name))
        {
            if (!seen.Add(r.CourseId)) continue;
            var c = classes.GetValueOrDefault(r.CourseId);
            list.Add(new(r.CourseId, r.Name, r.NameEn, r.Credits, c?.Category, Msg.Data(c?.CategoryName), Msg.Data(r.Domain), Msg.Data(r.ListedTerm), requiredSet.Contains(r.CourseId)));
        }
        foreach (var r in requiredReqs)
        {
            if (!seen.Add(r.CourseId)) continue;
            var c = classes.GetValueOrDefault(r.CourseId);
            list.Add(new(r.CourseId, r.Name, r.NameEn, r.Credits, c?.Category, Msg.Data(c?.CategoryName), null, Msg.Data(r.ListedTerm), true));
        }
        return list;
    }
}
