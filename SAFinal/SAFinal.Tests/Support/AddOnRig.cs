using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;

namespace SAFinal.Tests.Support;

/// <summary>加修測試的共用裝置：真實規則匯入的 RealSeedRig 加上基本資料服務、修課紀錄服務與「從外系清單選課」的輔助方法。</summary>
internal sealed class AddOnRig
{
    public RealSeedRig Rig { get; }
    public AccountService Accounts { get; }
    public EnrollmentService Enrollments { get; }
    public SAFinalContext Db => Rig.Db;

    /// <summary>現在是 2026-12-05（115 學年度）：申請學年度可選到 115。</summary>
    public AddOnRig(IEnumerable<SAFinal.Server.Services.Seeding.MinorRuleJson>? minorRules = null)
    {
        Rig = new RealSeedRig(minorRules ?? AddOnTestRules.All());
        var clock = new FakeTime(new DateTimeOffset(2026, 12, 5, 4, 0, 0, TimeSpan.Zero));
        var users = new UserManager<Student>(new UserStore<Student>(Rig.Db), Options.Create(new IdentityOptions()),
            new PasswordHasher<Student>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            null!, NullLogger<UserManager<Student>>.Instance);
        Accounts = new AccountService(Rig.Db, users, new NoMail(), clock, Options.Create(new AuthOptions()), new TestEnv { EnvironmentName = "Development" },
            NullLogger<AccountService>.Instance);
        Enrollments = new EnrollmentService(Rig.Db, new CurriculumResolver(Rig.Db), clock, Rig.Progress);
    }

    private sealed class NoMail : IEmailSender
    {
        public Task SendAsync(string to, string subject, string body, CancellationToken ct = default) => Task.CompletedTask;
    }

    public Student Student(string dept, int admissionYear, AddOnType? type = null, string? addOnDept = null, int? addOnYear = null, int? curriculumYear = null)
    {
        var s = Rig.Student(dept, admissionYear);
        s.Name = "測試";
        s.Grade = 3;
        if (type == AddOnType.DoubleMajor) { s.DoubleMajorDepartment = addOnDept; s.DoubleMajorYear = addOnYear; s.DoubleMajorCurriculumYear = curriculumYear; }
        if (type == AddOnType.Minor) { s.MinorDepartment = addOnDept; s.MinorYear = addOnYear; }
        Rig.Db.SaveChanges();
        return s;
    }

    /// <summary>同時登記雙主修與輔系。</summary>
    public Student Both(string dept, int admissionYear, string dmDept, int dmYear, int dmCurriculumYear, string minorDept, int minorYear)
    {
        var s = Student(dept, admissionYear, AddOnType.DoubleMajor, dmDept, dmYear, dmCurriculumYear);
        s.MinorDepartment = minorDept;
        s.MinorYear = minorYear;
        Rig.Db.SaveChanges();
        return s;
    }

    /// <summary>登記修課：從指定系所的外系清單選課（dept 為 null 表示本系清單），宣告類別由 EnrollmentService 決定。</summary>
    public async Task<EnrollmentDto> Enroll(Student s, string? dept, string name, CourseStatus status = CourseStatus.Passed, string term = "115-1")
    {
        // 只在輔系表上的課改由本系清單提供：外系清單找不到時，退到本系清單的加修科目
        var pick = (await Rig.Courses.GetCoursesAsync(s, dept)).FirstOrDefault(c => c.Name == name)
            ?? (await Rig.Courses.GetCoursesAsync(s)).First(c => c.Name == name && c.AddOn is not null);
        return await Enrollments.CreateAsync(s, new EnrollmentCreateRequest(pick.CourseId, null, term, status));
    }

    /// <summary>block-repeat-enrollment 之後服務會擋重複已通過；改版前留下的同課另一學期紀錄直接寫入資料庫。</summary>
    public void LegacyRepeat(EnrollmentDto first, string term)
    {
        var src = Rig.Db.Enrollments.Single(e => e.Id == first.Id);
        Rig.Db.Enrollments.Add(new Enrollment
        {
            StudentId = src.StudentId, CourseId = src.CourseId, Term = term, Status = src.Status,
            DeclaredCategory = src.DeclaredCategory, UpdatedAt = DateTimeOffset.UtcNow,
        });
        Rig.Db.SaveChanges();
    }

    /// <summary>直接以課程（開課單位＋課名）登記修課，不經外系清單；宣告類別仍由 EnrollmentService 決定。</summary>
    public async Task<EnrollmentDto> EnrollCourse(Student s, string offeringUnit, string name, CourseStatus status = CourseStatus.Passed, string term = "115-1")
    {
        var course = Rig.Db.Courses.Single(c => c.OfferingUnit == offeringUnit && c.Name == name && c.Origin == CourseOrigin.Curriculum);
        return await Enrollments.CreateAsync(s, new EnrollmentCreateRequest(course.Id, null, term, status));
    }

    public async Task<EnrollmentDto> EnrollCourseId(Student s, int courseId, CourseStatus status = CourseStatus.Passed, string term = "115-1") =>
        await Enrollments.CreateAsync(s, new EnrollmentCreateRequest(courseId, null, term, status));

    public async Task EnrollCourses(Student s, string offeringUnit, string term, params string[] names)
    {
        foreach (var n in names) await EnrollCourse(s, offeringUnit, n, CourseStatus.Passed, term);
    }

    public void ConfirmMinor(string dept, int year)
    {
        Rig.Db.MinorRules.Single(r => r.Department == dept && r.ApplicationYear == year).RuleConfirmed = true;
        Rig.Db.SaveChanges();
    }

    public async Task EnrollAll(Student s, string? dept, string term, params string[] names)
    {
        foreach (var n in names) await Enroll(s, dept, n, CourseStatus.Passed, term);
    }

    public Task<ProgressResponse> Progress(Student s) => Rig.Progress.GetAsync(s);

    public static CategoryProgress Category(ProgressResponse p, string key) => p.Credits!.Categories.Single(c => c.Key == key);
}
