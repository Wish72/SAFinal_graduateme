using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services;

public sealed record CustomCourseRequest(string? Name, decimal? Credits, DeclaredCategory? Category);
public sealed record EnrollmentCreateRequest(int? CourseId, CustomCourseRequest? Custom, string? Term, CourseStatus? Status);
public sealed record EnrollmentUpdateRequest(string? Term, CourseStatus? Status, DeclaredCategory? DeclaredCategory);

public sealed record EnrollmentDto(int Id, int CourseId, string CourseName, decimal Credits, string Term, CourseStatus Status,
    DeclaredCategory? DeclaredCategory, string? Category, string? CategoryName, DateTimeOffset UpdatedAt);

/// <summary>修課紀錄的驗證與 CRUD（FR-03、FR-04、QR-02、T-02、T-07）。</summary>
public partial class EnrollmentService(SAFinalContext db, CurriculumResolver resolver, TimeProvider clock)
{
    private const string DuplicateMessage = "同課程同學期已有紀錄";

    [GeneratedRegex(@"^\d{3}-[12S]$", RegexOptions.CultureInvariant)]
    private static partial Regex TermPattern();

    public async Task<List<EnrollmentDto>> ListAsync(Student s, CancellationToken ct = default)
    {
        var rows = await db.Enrollments.AsNoTracking().Include(e => e.Course)
            .Where(e => e.StudentId == s.Id)
            .OrderByDescending(e => e.Term).ThenByDescending(e => e.Id).ToListAsync(ct);
        var classes = await ClassificationsAsync(s, ct);
        return rows.Select(e => ToDto(e, classes)).ToList();
    }

    public async Task<EnrollmentDto> CreateAsync(Student s, EnrollmentCreateRequest req, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string>();
        ValidateTerm(req.Term, errors);
        if (req.Status is null) errors["status"] = "請選擇修課狀態";

        var hasCourse = req.CourseId is not null;
        var hasCustom = req.Custom is not null;
        if (hasCourse == hasCustom) errors["courseId"] = "請選擇科目表中的課程，或自行填寫課程資料（擇一）";
        if (hasCustom) ValidateCustom(req.Custom!, errors);
        if (errors.Count > 0) throw new ServiceException(400, "資料有誤，請檢查標示的欄位", null, errors);

        Course course;
        DeclaredCategory? declared = null;
        if (hasCourse)
        {
            course = await db.Courses.FindAsync([req.CourseId!.Value], ct)
                ?? throw ServiceException.Invalid("找不到這門課程", "courseId");
        }
        else
        {
            course = await FindOrCreateSelfReportedAsync(req.Custom!.Name!.Trim(), req.Custom.Credits!.Value, ct);
            declared = req.Custom.Category;
        }

        // T-02：先查再存；真正的保證是唯一索引，同時送出時由下面的 catch 接住
        if (await db.Enrollments.AnyAsync(e => e.StudentId == s.Id && e.CourseId == course.Id && e.Term == req.Term!.Trim(), ct))
            throw new ServiceException(409, DuplicateMessage);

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
        return ToDto(enrollment, await ClassificationsAsync(s, ct));
    }

    public async Task<EnrollmentDto> UpdateAsync(Student s, int id, EnrollmentUpdateRequest req, CancellationToken ct = default)
    {
        var enrollment = await GetOwnedAsync(s, id, ct);

        var errors = new Dictionary<string, string>();
        ValidateTerm(req.Term, errors);
        if (req.Status is null) errors["status"] = "請選擇修課狀態";
        if (errors.Count > 0) throw new ServiceException(400, "資料有誤，請檢查標示的欄位", null, errors);

        var term = req.Term!.Trim();
        if (await db.Enrollments.AnyAsync(e => e.StudentId == s.Id && e.CourseId == enrollment.CourseId && e.Term == term && e.Id != id, ct))
            throw new ServiceException(409, DuplicateMessage);

        enrollment.Term = term;
        enrollment.Status = req.Status!.Value;
        enrollment.DeclaredCategory = req.DeclaredCategory;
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

    /// <summary>QR-02：不存在 404；存在但不是登入者的 403，不回傳任何內容。</summary>
    private async Task<Enrollment> GetOwnedAsync(Student s, int id, CancellationToken ct)
    {
        var e = await db.Enrollments.Include(x => x.Course).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ServiceException.NotFound();
        if (e.StudentId != s.Id) throw ServiceException.Forbidden();
        return e;
    }

    private static void ValidateTerm(string? term, Dictionary<string, string> errors)
    {
        if (string.IsNullOrWhiteSpace(term) || !TermPattern().IsMatch(term.Trim()))
            errors["term"] = "修課學期格式為「113-1」（1 上學期、2 下學期、S 暑修）";
    }

    private static void ValidateCustom(CustomCourseRequest c, Dictionary<string, string> errors)
    {
        var name = c.Name?.Trim();
        if (string.IsNullOrEmpty(name)) errors["custom.name"] = "請填寫課程名稱";
        else if (name.Length > 80) errors["custom.name"] = "課程名稱最多 80 字";

        if (c.Credits is null) errors["custom.credits"] = "請填寫學分";
        else if (c.Credits < 0 || c.Credits > 30 || c.Credits * 2 % 1 != 0)
            errors["custom.credits"] = "學分需為 0～30，且為 0.5 的倍數";

        if (c.Category is null) errors["custom.category"] = "請選擇課程類別";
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

    private async Task<Dictionary<int, CourseClassification>> ClassificationsAsync(Student s, CancellationToken ct)
    {
        var applicability = await resolver.ResolveAsync(s, ct);
        return await resolver.GetClassificationsAsync(applicability.CurriculumVersionId, ct);
    }

    /// <summary>類別：適用版本的採計規則優先；沒有就用學生宣告的類別；都沒有為 null。</summary>
    private static EnrollmentDto ToDto(Enrollment e, Dictionary<int, CourseClassification> classes)
    {
        string? category = null, categoryName = null;
        if (classes.TryGetValue(e.CourseId, out var c))
        {
            category = c.Category;
            categoryName = c.CategoryName;
        }
        else if (e.DeclaredCategory is { } d)
        {
            (category, categoryName) = DeclaredCategories.Describe(d);
        }
        return new EnrollmentDto(e.Id, e.CourseId, e.Course.Name, e.Course.Credits, e.Term, e.Status,
            e.DeclaredCategory, category, categoryName, e.UpdatedAt);
    }
}

/// <summary>學生宣告類別的代號與中文名；代號與 CreditCategories 對齊，方便進度計算沿用。</summary>
public static class DeclaredCategories
{
    public static (string Key, string Name) Describe(DeclaredCategory d) => d switch
    {
        DeclaredCategory.GeneralEd => (CreditCategories.GeneralEd, "通識"),
        DeclaredCategory.OtherDept => ("other_dept", "他系選修"),
        DeclaredCategory.PhysicalEd => ("physical_ed", "體育"),
        DeclaredCategory.Military => ("military", "全民國防"),
        _ => ("other", "其他"),
    };
}
