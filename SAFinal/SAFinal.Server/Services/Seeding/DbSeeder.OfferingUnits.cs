using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Seeding;

/// <summary>
/// 科目表課程的開課單位（change add-other-dept-course-picker，design D2、D3）：
/// 學院共構課屬於學院、其他課屬於系所；啟動時把舊資料中跨開課單位共用的課程拆開。
/// </summary>
public partial class DbSeeder
{
    /// <summary>各學院的學院共構課程（課名, 學分）；每次 <see cref="SeedAsync"/> 依規則檔重新彙整。</summary>
    private Dictionary<string, HashSet<(string Name, decimal Credits)>> _collegeCourses = [];

    /// <summary>
    /// 彙整每個學院的學院共構課程：該學院任一系、任一版本列為學院共構必修（college_required）或學院共構選修的（課名, 學分）。
    /// 系所所屬學院取自科目表版本。讀不出來的規則檔略過（錯誤留給該系的匯入步驟記錄）。
    /// </summary>
    private async Task LoadCollegeCoursesAsync()
    {
        var colleges = await DepartmentCollegesAsync();
        var result = new Dictionary<string, HashSet<(string, decimal)>>();
        foreach (var path in CurriculumRuleFile.FindAll(SeedDir))
        {
            CurriculumRuleFile file;
            try { file = CurriculumRuleFile.Load(path); }
            catch { continue; }
            if (!colleges.TryGetValue(file.Department, out var college)) continue;
            var set = result.TryGetValue(college, out var s) ? s : result[college] = [];
            foreach (var v in file.Versions)
            {
                foreach (var r in v.RequiredCourses.Where(r => r.Category == CreditCategories.CollegeRequired)) set.Add((r.Name.Trim(), r.Credits));
                foreach (var e in v.CollegeElectives) set.Add((e.Name.Trim(), e.Credits));
            }
        }
        _collegeCourses = result.Where(kv => kv.Value.Count > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
        foreach (var (college, set) in _collegeCourses)
            log.LogInformation("學院共構課程：{College} {Count} 門（{Names}）", college, set.Count,
                string.Join("、", set.OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => $"{x.Name} {x.Credits:0.#}")));
    }

    /// <summary>系所 → 所屬學院（取自科目表版本，沒有版本的系所再看學號系所代碼表）。</summary>
    private async Task<Dictionary<string, string>> DepartmentCollegesAsync()
    {
        var map = new Dictionary<string, string>();
        foreach (var x in await db.CurriculumVersions.Select(v => new { v.Department, v.College }).Distinct().ToListAsync())
            if (!string.IsNullOrEmpty(x.College)) map.TryAdd(x.Department, x.College);
        foreach (var x in await db.StudentIdDeptCodes.Select(c => new { c.Department, c.College }).ToListAsync())
            if (!string.IsNullOrEmpty(x.College)) map.TryAdd(x.Department, x.College);
        return map;
    }

    /// <summary>一門科目表課程在某系的開課單位：是該系學院的學院共構課 → 學院；否則 → 系所。</summary>
    private string OfferingUnitFor(string department, string? college, string name, decimal credits) =>
        college is not null && _collegeCourses.TryGetValue(college, out var set) && set.Contains((name.Trim(), credits)) ? college : department;

    /// <summary>
    /// 拆分共用課程（design D3）：開課單位為空、且被規則引用的科目表課程，依引用版本的開課單位分組；
    /// 每組一門課（沿用原資料列或同開課單位已有的課，其餘複製），規則改指向該組的課；學生紀錄改指向目前系所適用的那一門，
    /// 沒有時改為自填的同名同學分課程並宣告為他系選修。抵免對象同樣改指向學生目前系所或學院的那一門，
    /// 沒有時清除抵免結果讓學生重新登錄。可重複執行：沒有待拆分的課時回傳 null（不記錄）。
    /// </summary>
    private async Task<string?> SplitSharedCoursesAsync()
    {
        var pending = await db.Courses.Where(c => c.Origin == CourseOrigin.Curriculum && c.OfferingUnit == null).ToListAsync();
        if (pending.Count == 0) return null;
        var ids = pending.Select(c => c.Id).ToList();

        var versions = await db.CurriculumVersions.ToDictionaryAsync(v => v.Id, v => (v.Department, v.College));
        var creditRules = await db.CourseCreditRules.Include(r => r.CreditRequirement).Where(r => ids.Contains(r.CourseId)).ToListAsync();
        var required = await db.RequiredCourseRequirements.Where(r => ids.Contains(r.CourseId)).ToListAsync();
        var substitutions = await db.CourseSubstitutionRules.Include(s => s.RequiredCourseRequirement).Where(s => ids.Contains(s.SubstituteCourseId)).ToListAsync();
        var enrollments = await db.Enrollments.Include(e => e.Student).Where(e => ids.Contains(e.CourseId)).ToListAsync();
        var transfers = await db.Enrollments.Include(e => e.Student).Where(e => e.TransferCourseId != null && ids.Contains(e.TransferCourseId.Value)).ToListAsync();
        var colleges = await DepartmentCollegesAsync();
        var existing = await db.Courses.Where(c => c.Origin == CourseOrigin.Curriculum && c.OfferingUnit != null).ToListAsync();
        var byUnit = existing.ToDictionary(c => (c.OfferingUnit!, c.Name, c.Credits));
        var selfReported = await db.Courses.Where(c => c.Origin == CourseOrigin.SelfReported).ToListAsync();
        var selfByKey = selfReported.GroupBy(c => (c.Name, c.Credits)).ToDictionary(g => g.Key, g => g.First());
        // 學生＋課程＋學期唯一（T-02）：改指向前檢查，衝突時保留原指向
        var taken = (await db.Enrollments.Select(e => new { e.StudentId, e.CourseId, e.Term }).ToListAsync())
            .Select(e => (e.StudentId, e.CourseId, e.Term)).ToHashSet();

        int nAssigned = 0, nSplit = 0, nCopies = 0, nRules = 0, nMoved = 0, nToSelf = 0, nConflicts = 0, nTransferMoved = 0, nTransferCleared = 0;
        foreach (var course in pending)
        {
            string Unit(int versionId)
            {
                var (dept, college) = versions[versionId];
                return OfferingUnitFor(dept, college, course.Name, course.Credits);
            }
            var refs = creditRules.Where(r => r.CourseId == course.Id).Select(r => (Unit: Unit(r.CreditRequirement.CurriculumVersionId), Repoint: (Action<Course>)(c => r.Course = c)))
                .Concat(required.Where(r => r.CourseId == course.Id).Select(r => (Unit: Unit(r.CurriculumVersionId), Repoint: (Action<Course>)(c => r.Course = c))))
                .Concat(substitutions.Where(s => s.SubstituteCourseId == course.Id).Select(s => (Unit: Unit(s.RequiredCourseRequirement.CurriculumVersionId), Repoint: (Action<Course>)(c => s.SubstituteCourse = c))))
                .ToList();
            if (refs.Count == 0) continue;   // 沒有規則引用：維持開課單位為空，匯入程式不會再使用

            var targets = new Dictionary<string, Course>();
            var originalUsed = false;
            foreach (var g in refs.GroupBy(r => r.Unit).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                Course target;
                if (byUnit.TryGetValue((g.Key, course.Name, course.Credits), out var found)) target = found;
                else if (!originalUsed) { target = course; course.OfferingUnit = g.Key; originalUsed = true; byUnit[(g.Key, course.Name, course.Credits)] = course; }
                else
                {
                    target = new Course { Name = course.Name, NameEn = course.NameEn, Credits = course.Credits, Code = course.Code, Origin = CourseOrigin.Curriculum, OfferingUnit = g.Key };
                    db.Courses.Add(target);
                    byUnit[(g.Key, course.Name, course.Credits)] = target;
                    nCopies++;
                }
                targets[g.Key] = target;
                if (target != course)
                    foreach (var r in g) { r.Repoint(target); nRules++; }
            }
            if (targets.Count > 1 || !originalUsed) nSplit++;
            nAssigned++;
            await db.SaveChangesAsync();   // 新課程取得 Id，下面改指向修課紀錄時要用

            foreach (var e in enrollments.Where(e => e.CourseId == course.Id))
            {
                var dept = e.Student.Department;
                var unit = OfferingUnitFor(dept, colleges.GetValueOrDefault(dept), course.Name, course.Credits);
                Course to;
                DeclaredCategory? declared = e.DeclaredCategory;
                if (targets.TryGetValue(unit, out var t)) to = t;
                else
                {
                    if (!selfByKey.TryGetValue((course.Name, course.Credits), out var self))
                    {
                        self = new Course { Name = course.Name, Credits = course.Credits, Origin = CourseOrigin.SelfReported };
                        db.Courses.Add(self);
                        await db.SaveChangesAsync();
                        selfByKey[(course.Name, course.Credits)] = self;
                    }
                    to = self;
                    declared = DeclaredCategory.OtherDept;
                }
                if (to.Id == e.CourseId) continue;
                if (taken.Contains((e.StudentId, to.Id, e.Term)))
                {
                    nConflicts++;
                    log.LogWarning("拆分共用課程：學生 {Student} 的「{Course}」{Term} 改指向後與既有紀錄重複，保留原指向", e.Student.UserName, course.Name, e.Term);
                    continue;
                }
                taken.Remove((e.StudentId, e.CourseId, e.Term));
                taken.Add((e.StudentId, to.Id, e.Term));
                e.CourseId = to.Id;
                e.Course = to;
                e.DeclaredCategory = declared;
                if (to.Origin == CourseOrigin.SelfReported) nToSelf++; else nMoved++;
            }

            foreach (var e in transfers.Where(e => e.TransferCourseId == course.Id))
            {
                var dept = e.Student.Department;
                var unit = OfferingUnitFor(dept, colleges.GetValueOrDefault(dept), course.Name, course.Credits);
                if (!targets.TryGetValue(unit, out var t))
                {
                    log.LogWarning("拆分共用課程：學生 {Student} 抵免對象「{Course}」找不到目前系所或學院的課程，清除抵免結果，需重新登錄", e.Student.UserName, course.Name);
                    e.CreditTransfer = null;
                    e.TransferCourseId = null;
                    e.TransferCourse = null;
                    nTransferCleared++;
                }
                else if (t.Id != course.Id)
                {
                    e.TransferCourseId = t.Id;
                    e.TransferCourse = t;
                    nTransferMoved++;
                }
            }
            await db.SaveChangesAsync();
        }

        if (nAssigned == 0) return null;
        return $"填入開課單位 {nAssigned} 門，其中跨開課單位共用 {nSplit} 門、新增課程 {nCopies} 門、改指向規則 {nRules} 筆；" +
               $"修課紀錄改指向本系課程 {nMoved} 筆、轉為自填他系選修 {nToSelf} 筆、衝突保留 {nConflicts} 筆；" +
               $"抵免對象改指向 {nTransferMoved} 筆、清除 {nTransferCleared} 筆";
    }
}
