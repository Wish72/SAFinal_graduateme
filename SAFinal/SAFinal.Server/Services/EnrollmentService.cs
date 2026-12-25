using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Progress;

namespace SAFinal.Server.Services;

/// <summary>自填課程一律是他系選修：Category 可省略，帶其他類別會被拒絕（enrollment-records 規格）。</summary>
public sealed record CustomCourseRequest(string? Name, decimal? Credits, DeclaredCategory? Category = null);
public sealed record EnrollmentCreateRequest(int? CourseId, CustomCourseRequest? Custom, string? Term, CourseStatus? Status);
public sealed record EnrollmentUpdateRequest(string? Term, CourseStatus? Status, DeclaredCategory? DeclaredCategory);

public sealed record CreditTransferRequest(CreditTransferOutcome? Outcome, int? TargetCourseId = null);

/// <summary>學生登錄的抵免結果。Applies＝目前是否套用（原課程回到版本內、或抵免對象不在版本內時為 false）。</summary>
public sealed record CreditTransferDto(CreditTransferOutcome Outcome, int? TargetCourseId, string? TargetCourseName, string? TargetCourseNameEn,
    string? TargetCategoryName, bool Applies);

public sealed record EnrollmentDto(int Id, int CourseId, string CourseName, string? CourseNameEn, decimal Credits, string Term, CourseStatus Status,
    DeclaredCategory? DeclaredCategory, string? Category, string? CategoryName, DateTimeOffset UpdatedAt, bool LegacyCategory = false,
    bool CanTransfer = false, CreditTransferDto? CreditTransfer = null, bool SelfReported = false);

/// <summary>修課紀錄的驗證與 CRUD（FR-03、FR-04、QR-02、T-02、T-07）。</summary>
public partial class EnrollmentService(SAFinalContext db, CurriculumResolver resolver, TimeProvider clock, ProgressService? progress = null)
{
    public static string OnlyOtherDeptMessage => Msg.T("自填課程只能是系選修或他系選修", "A custom course can only be a department elective or an other-department elective");
    public static string LegacyReadOnlyMessage => Msg.T("舊類別的紀錄只能刪除，不能修改", "A record with a legacy category can only be deleted, not edited");
    public static string NotTransferableMessage => Msg.T("只有已通過、未分類的科目表課程紀錄可以登錄抵免結果",
        "A credit transfer result can only be recorded for a passed, uncategorized curriculum course");
    public static string NoDeptElectiveMessage => Msg.T("目前適用版本沒有系選修類別，自填課程只能選他系選修", "The applicable curriculum has no department-elective category; a custom course can only be an other-department elective");
    private static string DuplicateMessage => Msg.T("同課程同學期已有紀錄", "A record for this course in this term already exists.");

    /// <summary>block-repeat-enrollment：同一門課在其他學期已有已通過或修習中的紀錄時，不得再新增，也不得再改成已通過／修習中。</summary>
    private static bool IsActive(CourseStatus status) => status is CourseStatus.Passed or CourseStatus.InProgress;

    private async Task EnsureNoActiveRecordAsync(Student s, int courseId, int? exceptId, bool editing, CancellationToken ct)
    {
        var blockers = await db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == s.Id && e.CourseId == courseId && e.Id != (exceptId ?? 0)
                && (e.Status == CourseStatus.Passed || e.Status == CourseStatus.InProgress))
            .Select(e => new { e.Term, e.Status }).ToListAsync(ct);
        if (blockers.Count == 0) return;
        var b = blockers.OrderBy(x => x.Status == CourseStatus.Passed ? 0 : 1).ThenBy(x => x.Term, StringComparer.Ordinal).First();
        var passed = b.Status == CourseStatus.Passed;
        var message = editing
            ? (passed
                ? Msg.T($"這門課在 {b.Term} 已通過，這筆不能改成已通過或修習中", $"This course was already passed in {b.Term}; this record cannot be set to passed or in progress.")
                : Msg.T($"這門課在 {b.Term} 修習中，這筆不能改成已通過或修習中", $"This course is in progress in {b.Term}; this record cannot be set to passed or in progress."))
            : (passed
                ? Msg.T($"這門課在 {b.Term} 已通過，不能再新增", $"This course was already passed in {b.Term} and cannot be added again.")
                : Msg.T($"這門課在 {b.Term} 修習中，請修改那一筆紀錄", $"This course is in progress in {b.Term}; edit that record instead."));
        throw new ServiceException(409, message, "repeat_course");
    }

    [GeneratedRegex(@"^\d{3}-[12S]$", RegexOptions.CultureInvariant)]
    private static partial Regex TermPattern();

    public async Task<List<EnrollmentDto>> ListAsync(Student s, CancellationToken ct = default)
    {
        var rows = await db.Enrollments.AsNoTracking().Include(e => e.Course).Include(e => e.TransferCourse)
            .Where(e => e.StudentId == s.Id)
            .OrderByDescending(e => e.Term).ThenByDescending(e => e.Id).ToListAsync(ct);
        var classes = await ClassificationsAsync(s, ct);
        var list = rows.Select(e => ToDto(e, classes)).ToList();
        return await WithAddOnCategoriesAsync(s, list, ct);
    }

    /// <summary>
    /// enrollment-records「修課紀錄列表的加修類別標示」：有加修時，類別改依學分進度的採計結果——
    /// 雙主修專用紀錄顯示「雙主修（不計入本系）」，輔系課以本系選修採計的顯示「系選修（輔系）」。
    /// </summary>
    private async Task<List<EnrollmentDto>> WithAddOnCategoriesAsync(Student s, List<EnrollmentDto> list, CancellationToken ct)
    {
        if (progress is null || (s.DoubleMajorDepartment is null && s.MinorDepartment is null) || list.Count == 0) return list;
        var credits = (await progress.GetAsync(s, ct)).Credits;
        if (credits is null) return list;

        var doubleMajor = credits.Uncategorized.NotCounted
            .Concat(credits.Categories.SelectMany(c => c.NotCounted))
            .Where(i => i.Reason == CreditProgressCalculator.ReasonDoubleMajor)
            .Select(i => i.EnrollmentId).ToHashSet();
        var deptElective = credits.Categories.Where(c => c.Key == CreditCategories.DeptElective)
            .SelectMany(c => c.Counted.Concat(c.PendingItems)).Select(i => i.EnrollmentId).ToHashSet();

        return list.Select(e =>
            doubleMajor.Contains(e.Id) ? e with { Category = "double_major", CategoryName = DoubleMajorLabel }
            // 原本不是系選修（例如外系清單選的課），卻以系選修採計：只可能是輔系
            : deptElective.Contains(e.Id) && e.Category != CreditCategories.DeptElective && s.MinorDepartment is not null
                ? e with { Category = CreditCategories.DeptElective, CategoryName = MinorElectiveLabel }
            : e).ToList();
    }

    public static string DoubleMajorLabel => Msg.T("雙主修（不計入本系）", "Double major (not counted for your department)");
    public static string MinorElectiveLabel => Msg.T("系選修（輔系）", "Department elective (minor)");

    public async Task<EnrollmentDto> CreateAsync(Student s, EnrollmentCreateRequest req, CancellationToken ct = default)
    {
        // 自填課程只能是系選修或他系選修（預設他系選修）；其他類別（通識、體育等）不能由此登錄
        if (req.Custom?.Category is { } cat && cat is not (DeclaredCategory.OtherDept or DeclaredCategory.DeptElective))
            throw ServiceException.Invalid(OnlyOtherDeptMessage, "custom.category");

        var errors = new Dictionary<string, string>();
        ValidateTerm(req.Term, errors);
        if (req.Status is null) errors["status"] = Msg.T("請選擇修課狀態", "Please select a course status");

        var hasCourse = req.CourseId is not null;
        var hasCustom = req.Custom is not null;
        if (hasCourse == hasCustom) errors["courseId"] = Msg.T("請選擇科目表中的課程，或自行填寫課程資料（擇一）", "Choose a course from the curriculum, or enter a custom course (one or the other)");
        if (hasCustom) ValidateCustom(req.Custom!, errors);
        if (req.Custom?.Category == DeclaredCategory.DeptElective && !await HasDeptElectiveAsync(s, ct))
            errors["custom.category"] = NoDeptElectiveMessage;
        if (errors.Count > 0) throw new ServiceException(400, Msg.T("資料有誤，請檢查標示的欄位", "Some fields are invalid. Please check the marked fields."), null, errors);

        Course course;
        DeclaredCategory? declared = null;
        var classes = await ClassificationsAsync(s, ct);
        if (hasCourse)
        {
            course = await db.Courses.FindAsync([req.CourseId!.Value], ct)
                ?? throw ServiceException.Invalid(Msg.T("找不到這門課程", "Course not found."), "courseId");
            // 宣告類別由後端決定（design D5）：不在學生目前適用版本的採計分類內（外系清單的課、自填過的課）→ 他系選修；
            // 在版本內（本系清單，或同學院的學院共構課）→ 依版本類別，不宣告
            if (!classes.ContainsKey(course.Id)) declared = DeclaredCategory.OtherDept;
        }
        else
        {
            course = await FindOrCreateSelfReportedAsync(req.Custom!.Name!.Trim(), req.Custom.Credits!.Value, ct);
            declared = req.Custom.Category ?? DeclaredCategory.OtherDept;
        }

        // T-02：先查再存；真正的保證是唯一索引，同時送出時由下面的 catch 接住
        if (await db.Enrollments.AnyAsync(e => e.StudentId == s.Id && e.CourseId == course.Id && e.Term == req.Term!.Trim(), ct))
            throw new ServiceException(409, DuplicateMessage);
        await EnsureNoActiveRecordAsync(s, course.Id, null, editing: false, ct);

        var enrollment = new Enrollment
        {
            StudentId = s.Id,
            CourseId = course.Id,
            Term = req.Term!.Trim(),
            Status = req.Status!.Value,
            DeclaredCategory = declared,
            UpdatedAt = clock.GetUtcNow(),
        };
        db.Enrollments.Add(enrollment);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ServiceException(409, DuplicateMessage); }

        enrollment.Course = course;
        return ToDto(enrollment, classes);
    }

    public async Task<EnrollmentDto> UpdateAsync(Student s, int id, EnrollmentUpdateRequest req, CancellationToken ct = default)
    {
        var enrollment = await GetOwnedAsync(s, id, ct);
        // 舊類別（改版前的體育、全民國防、其他、通識）只能刪除；自填課程的類別不能修改
        if (IsLegacy(enrollment.DeclaredCategory)) throw new ServiceException(400, LegacyReadOnlyMessage, "legacy_category");
        var newDeclared = enrollment.DeclaredCategory;
        if (req.DeclaredCategory is { } newCat && newCat != enrollment.DeclaredCategory)
        {
            // 只有自填課程能改類別，且只能在系選修與他系選修之間切換
            if (enrollment.Course.Origin != CourseOrigin.SelfReported || enrollment.DeclaredCategory is null
                || newCat is not (DeclaredCategory.OtherDept or DeclaredCategory.DeptElective))
                throw ServiceException.Invalid(OnlyOtherDeptMessage, "declaredCategory");
            if (newCat == DeclaredCategory.DeptElective && !await HasDeptElectiveAsync(s, ct))
                throw ServiceException.Invalid(NoDeptElectiveMessage, "declaredCategory");
            newDeclared = newCat;
        }

        var errors = new Dictionary<string, string>();
        ValidateTerm(req.Term, errors);
        if (req.Status is null) errors["status"] = Msg.T("請選擇修課狀態", "Please select a course status");
        if (errors.Count > 0) throw new ServiceException(400, Msg.T("資料有誤，請檢查標示的欄位", "Some fields are invalid. Please check the marked fields."), null, errors);

        var term = req.Term!.Trim();
        if (await db.Enrollments.AnyAsync(e => e.StudentId == s.Id && e.CourseId == enrollment.CourseId && e.Term == term && e.Id != id, ct))
            throw new ServiceException(409, DuplicateMessage);
        if (IsActive(req.Status!.Value))
            await EnsureNoActiveRecordAsync(s, enrollment.CourseId, enrollment.Id, editing: true, ct);

        enrollment.Term = term;
        enrollment.Status = req.Status!.Value;
        enrollment.DeclaredCategory = newDeclared;
        enrollment.UpdatedAt = clock.GetUtcNow();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ServiceException(409, DuplicateMessage); }

        return ToDto(enrollment, await ClassificationsAsync(s, ct));
    }

    public async Task DeleteAsync(Student s, int id, CancellationToken ct = default)
    {
        var enrollment = await GetOwnedAsync(s, id, ct);
        db.Enrollments.Remove(enrollment);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>登錄或改選抵免結果（enrollment-records「登錄抵免結果」，design D4）。系統不審核，只記錄學生登錄的結果。</summary>
    public async Task<EnrollmentDto> SetCreditTransferAsync(Student s, int id, CreditTransferRequest req, CancellationToken ct = default)
    {
        var enrollment = await GetOwnedAsync(s, id, ct);
        var classes = await ClassificationsAsync(s, ct);
        if (!CanTransfer(enrollment, classes)) throw new ServiceException(400, NotTransferableMessage, "not_transferable");
        if (req.Outcome is not { } outcome || !Enum.IsDefined(outcome))
            throw ServiceException.Invalid(Msg.T("請選擇抵免結果", "Please select a credit transfer result"), "outcome");

        Course? target = null;
        if (outcome == CreditTransferOutcome.Course)
        {
            if (req.TargetCourseId is not { } targetId)
                throw ServiceException.Invalid(Msg.T("請選擇抵免的課程", "Please select the course to transfer to"), "targetCourseId");
            // 沒有適用版本時分類表是空的，一律拒絕
            if (classes.ContainsKey(targetId)) target = await db.Courses.FindAsync([targetId], ct);
            if (target is null)
                throw ServiceException.Invalid(Msg.T("抵免對象必須是目前適用科目表內的課程", "The target must be a course in your applicable curriculum"), "targetCourseId");
        }
        else if (req.TargetCourseId is not null)
        {
            throw ServiceException.Invalid(Msg.T("這個抵免結果不需要選擇課程", "This result does not take a target course"), "targetCourseId");
        }

        enrollment.CreditTransfer = outcome;
        enrollment.TransferCourseId = target?.Id;
        enrollment.TransferCourse = target;
        enrollment.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return ToDto(enrollment, classes);
    }

    /// <summary>清除抵免結果；沒有登錄過也視為成功，方便重送。</summary>
    public async Task<EnrollmentDto> ClearCreditTransferAsync(Student s, int id, CancellationToken ct = default)
    {
        var enrollment = await GetOwnedAsync(s, id, ct);
        if (enrollment.CreditTransfer is not null)
        {
            enrollment.CreditTransfer = null;
            enrollment.TransferCourseId = null;
            enrollment.TransferCourse = null;
            enrollment.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
        return ToDto(enrollment, await ClassificationsAsync(s, ct));
    }

    /// <summary>可登錄抵免結果：已通過、科目表課程、沒有宣告類別、原課程不在目前適用版本內。</summary>
    private static bool CanTransfer(Enrollment e, Dictionary<int, CourseClassification> classes) =>
        e.Status == CourseStatus.Passed && e.Course.Origin == CourseOrigin.Curriculum && e.DeclaredCategory is null && !classes.ContainsKey(e.CourseId);

    /// <summary>QR-02：不存在 404；存在但不是登入者的 403，不回傳任何內容。</summary>
    private async Task<Enrollment> GetOwnedAsync(Student s, int id, CancellationToken ct)
    {
        var e = await db.Enrollments.Include(x => x.Course).Include(x => x.TransferCourse).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ServiceException.NotFound();
        if (e.StudentId != s.Id) throw ServiceException.Forbidden();
        return e;
    }

    private static void ValidateTerm(string? term, Dictionary<string, string> errors)
    {
        if (string.IsNullOrWhiteSpace(term) || !TermPattern().IsMatch(term.Trim()))
            errors["term"] = Msg.T("修課學期格式為「113-1」（1 上學期、2 下學期、S 暑修）", "Term format is \"113-1\" (1 = fall, 2 = spring, S = summer)");
    }

    private static void ValidateCustom(CustomCourseRequest c, Dictionary<string, string> errors)
    {
        var name = c.Name?.Trim();
        if (string.IsNullOrEmpty(name)) errors["custom.name"] = Msg.T("請填寫課程名稱", "Please enter a course name");
        else if (name.Length > 80) errors["custom.name"] = Msg.T("課程名稱最多 80 字", "Course name must be at most 80 characters");

        if (c.Credits is null) errors["custom.credits"] = Msg.T("請填寫學分", "Please enter the credits");
        else if (c.Credits < 0 || c.Credits > 30 || c.Credits * 2 % 1 != 0)
            errors["custom.credits"] = Msg.T("學分需為 0～30，且為 0.5 的倍數", "Credits must be between 0 and 30, in multiples of 0.5");

    }

    /// <summary>以 名稱＋學分＋Origin=SelfReported 找或建課程；同時建立時靠唯一索引收斂。</summary>
    private async Task<Course> FindOrCreateSelfReportedAsync(string name, decimal credits, CancellationToken ct)
    {
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Name == name && c.Credits == credits && c.Origin == CourseOrigin.SelfReported, ct);
        if (course is not null) return course;

        course = new Course { Name = name, Credits = credits, Origin = CourseOrigin.SelfReported };
        db.Courses.Add(course);
        try
        {
            await db.SaveChangesAsync(ct);
            return course;
        }
        catch (DbUpdateException)
        {
            // 另一個請求剛好建了同一門課：丟掉自己的，改用現成的
            db.Entry(course).State = EntityState.Detached;
            return await db.Courses.FirstAsync(c => c.Name == name && c.Credits == credits && c.Origin == CourseOrigin.SelfReported, ct);
        }
    }

    /// <summary>學生目前適用版本是否有系選修類別（規則同進度計算的 CategoriesFor）；沒有適用版本視為沒有。</summary>
    private async Task<bool> HasDeptElectiveAsync(Student s, CancellationToken ct)
    {
        var applicability = await resolver.ResolveAsync(s, ct);
        if (applicability.CurriculumVersionId is not { } vid) return false;
        var v = await db.CurriculumVersions.AsNoTracking().Include(x => x.CreditRequirements).FirstOrDefaultAsync(x => x.Id == vid, ct);
        if (v is null) return false;
        var defined = v.CreditRequirements.Select(r => r.Category).ToHashSet();
        if (v.Completeness == Completeness.Full && defined.Any(c => c != CreditCategories.Total))
            return defined.Contains(CreditCategories.DeptElective);
        return true;
    }

    private async Task<Dictionary<int, CourseClassification>> ClassificationsAsync(Student s, CancellationToken ct)
    {
        var applicability = await resolver.ResolveAsync(s, ct);
        return await resolver.GetClassificationsAsync(applicability.CurriculumVersionId, ct);
    }

    /// <summary>改版前留下的非他系選修自填類別（體育、全民國防、其他、通識）：只能刪除。</summary>
    public static bool IsLegacy(DeclaredCategory? d) => d is DeclaredCategory.GeneralEd or DeclaredCategory.PhysicalEd or DeclaredCategory.Military or DeclaredCategory.Other;

    /// <summary>類別是採計後的類別：版本的採計規則（原課程或抵免對象）優先；其次抵免結果、學生宣告的類別；都沒有為 null。</summary>
    private static EnrollmentDto ToDto(Enrollment e, Dictionary<int, CourseClassification> classes)
    {
        var use = CreditTransferResolver.Resolve(classes, new EnrollmentSnapshot(e.Id, e.CourseId, e.Course.Name, e.Course.Credits, e.Term, e.Status,
            e.DeclaredCategory, e.Course.NameEn, e.CreditTransfer, e.TransferCourseId, e.TransferCourse?.Credits, e.TransferCourse?.Name));

        string? category = null, categoryName = null;
        switch (use.Kind)
        {
            case CreditUseKind.Original or CreditUseKind.TransferCourse:
                category = classes[use.CourseId].Category;
                categoryName = Msg.Data(classes[use.CourseId].CategoryName);
                break;
            case CreditUseKind.TransferOtherDept:
                (category, categoryName) = DeclaredCategories.Describe(Models.DeclaredCategory.OtherDept);
                break;
            case CreditUseKind.NotGranted:
                (category, categoryName) = ("excluded", Msg.T("不計入畢業學分", "Not counted toward graduation"));
                break;
            case CreditUseKind.Declared when e.DeclaredCategory is { } d:
                (category, categoryName) = DeclaredCategories.Describe(d);
                break;
        }

        CreditTransferDto? transfer = null;
        if (e.CreditTransfer is { } outcome)
        {
            var targetCategory = e.TransferCourseId is { } tid && classes.TryGetValue(tid, out var tc) ? Msg.Data(tc.CategoryName) : null;
            transfer = new CreditTransferDto(outcome, e.TransferCourseId, e.TransferCourse?.Name, e.TransferCourse?.NameEn, targetCategory, use.Applies);
        }
        return new EnrollmentDto(e.Id, e.CourseId, e.Course.Name, e.Course.NameEn, e.Course.Credits, e.Term, e.Status,
            e.DeclaredCategory, category, categoryName, e.UpdatedAt, IsLegacy(e.DeclaredCategory), CanTransfer(e, classes), transfer, e.Course.Origin == CourseOrigin.SelfReported);
    }
}

/// <summary>學生宣告類別的代號與中文名；代號與 CreditCategories 對齊，方便進度計算沿用。</summary>
public static class DeclaredCategories
{
    public static (string Key, string Name) Describe(DeclaredCategory d) => d switch
    {
        DeclaredCategory.GeneralEd => (CreditCategories.GeneralEd, Msg.T("通識", "General education")),
        DeclaredCategory.OtherDept => ("other_dept", Msg.T("他系選修", "Other-department electives")),
        DeclaredCategory.DeptElective => (CreditCategories.DeptElective, Msg.T("系選修", "Department electives")),
        DeclaredCategory.PhysicalEd => ("physical_ed", Msg.T("體育", "Physical education")),
        DeclaredCategory.Military => ("military", Msg.T("全民國防", "National defense education")),
        _ => ("other", Msg.T("其他", "Other")),
    };
}
