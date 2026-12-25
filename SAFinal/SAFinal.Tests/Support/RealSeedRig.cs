using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Progress;
using SAFinal.Server.Services.Seeding;

namespace SAFinal.Tests.Support;

/// <summary>測試用的主機環境（只提供內容根目錄）。</summary>
internal sealed class TestEnv : IHostEnvironment
{
    public string ApplicationName { get; set; } = "t";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public string EnvironmentName { get; set; } = "Testing";
}

/// <summary>
/// 實際規則檔匯入後的資料庫與服務：種子目錄只複製必要檔案（不含開課班級，加快速度），
/// 再以 InMemory 資料庫匯入 Data/Seed 下全部規則檔，透過真實的進度服務與課程清單服務驗證。
/// 規則檔的核對狀態多為未核對，需要「已核對」的情境以 <see cref="Confirm"/> 標記。
/// </summary>
internal sealed class RealSeedRig
{
    public SAFinalContext Db { get; }
    public ProgressService Progress { get; }
    public CurriculumCourseService Courses { get; }
    private int _n;
    private readonly string _root;

    /// <summary>以同一個種子目錄再跑一次種子程式（模擬重新啟動）。</summary>
    public void Reseed() =>
        new DbSeeder(Db, new TestEnv { ContentRootPath = _root }, new ConfigurationBuilder().Build(), NullLogger<DbSeeder>.Instance)
            .SeedAsync().GetAwaiter().GetResult();

    /// <summary>改寫（或刪除，傳 null）輔系規則檔，之後呼叫 <see cref="Reseed"/> 模擬規則檔更新後重新啟動。</summary>
    public void WriteMinorRules(IEnumerable<MinorRuleJson>? rules)
    {
        var path = Path.Combine(_root, "Data", "Seed", DbSeeder.MinorRulesFileName);
        if (rules is null) File.Delete(path);
        else File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(rules, MinorRuleJson.JsonOptions));
    }

    /// <param name="minorRules">測試用輔系規則；省略時使用 Data/Seed 的真實 minor-rules.json（有的話）。</param>
    public RealSeedRig(IEnumerable<MinorRuleJson>? minorRules = null)
    {
        var real = Path.Combine(AppContext.BaseDirectory, "Data", "Seed");
        var root = _root = Path.Combine(Path.GetTempPath(), "safinal-mc-" + Guid.NewGuid().ToString("N"));
        var seedDir = Path.Combine(root, "Data", "Seed");
        Directory.CreateDirectory(seedDir);
        foreach (var f in new[] { "curriculum-sources.json", "student-id-dept-codes.json", "common-rules.json", "course-names-en.json" })
            File.Copy(Path.Combine(real, f), Path.Combine(seedDir, f));
        foreach (var f in CurriculumRuleFile.FindAll(real)) File.Copy(f, Path.Combine(seedDir, Path.GetFileName(f)));
        if (minorRules is not null)
            File.WriteAllText(Path.Combine(seedDir, DbSeeder.MinorRulesFileName), System.Text.Json.JsonSerializer.Serialize(minorRules, MinorRuleJson.JsonOptions));
        else if (File.Exists(Path.Combine(real, DbSeeder.MinorRulesFileName)))
            File.Copy(Path.Combine(real, DbSeeder.MinorRulesFileName), Path.Combine(seedDir, DbSeeder.MinorRulesFileName));

        Db = new SAFinalContext(new DbContextOptionsBuilder<SAFinalContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        new DbSeeder(Db, new TestEnv { ContentRootPath = root }, new ConfigurationBuilder().Build(), NullLogger<DbSeeder>.Instance)
            .SeedAsync().GetAwaiter().GetResult();

        var resolver = new CurriculumResolver(Db);
        var common = new CommonService(Db, new CommonRulesProvider(Path.Combine(seedDir, "common-rules.json")), TimeProvider.System);
        Progress = new ProgressService(Db, resolver, common, NullLogger<ProgressService>.Instance);
        Courses = new CurriculumCourseService(Db, resolver);
    }

    /// <summary>把該系該年度的現行全系版本標為已核對（模擬核對完成）。沿用年度的學生要標被沿用的那一版。</summary>
    public void Confirm(string dept, int documentYear, string program = "學士班", string? studyMode = null)
    {
        var v = Db.CurriculumVersions.Single(x => x.Department == dept && x.DocumentYear == documentYear && x.Program == program && x.StudyMode == studyMode && x.Track == null && x.Status == VersionStatus.Current);
        v.RulesConfirmed = true;
        Db.SaveChanges();
    }

    /// <summary>新增一位學生；track 為學生選的分組（沒選分組為 null）；program、studyMode 為學制與修讀方式（中醫、護理學士後用）。</summary>
    public Student Student(string dept, int admissionYear, string? track = null, string program = "學士班", string? studyMode = null)
    {
        var code = Db.StudentIdDeptCodes.First(c => c.Department == dept).Code;
        var s = new Student { Id = "s" + ++_n, UserName = "B" + _n, Department = dept, Program = program, StudyMode = studyMode, AdmissionYear = admissionYear, DeptCode = code, Track = track };
        Db.Users.Add(s);
        Db.SaveChanges();
        return s;
    }

    /// <summary>學生在 115-1 通過一門版本內（採計規則、必修、替代課）的課；找不到再退回任何同名科目表課程。</summary>
    public void Pass(Student s, params string[] names) => PassIn(s, "115-1", names);

    /// <summary>學生在指定學期通過課程（採計順序依學期由早到晚）。</summary>
    public void PassIn(Student s, string term, params string[] names)
    {
        var vid = Db.CurriculumAssignments.Include(a => a.CurriculumVersion)
            .Single(a => a.Department == s.Department && a.Program == s.Program && a.StudyMode == s.StudyMode && a.AdmissionYear == s.AdmissionYear).CurriculumVersionId;
        foreach (var name in names)
        {
            var course = Db.CourseCreditRules.Where(r => r.CreditRequirement.CurriculumVersionId == vid && r.Course.Name == name).Select(r => r.Course).FirstOrDefault()
                         ?? Db.CourseSubstitutionRules.Where(r => r.RequiredCourseRequirement.CurriculumVersionId == vid && r.SubstituteCourse.Name == name).Select(r => r.SubstituteCourse).FirstOrDefault()
                         ?? Db.Courses.First(c => c.Name == name && c.Origin == CourseOrigin.Curriculum);
            Db.Enrollments.Add(new Enrollment { StudentId = s.Id, CourseId = course.Id, Term = term, Status = CourseStatus.Passed });
        }
        Db.SaveChanges();
    }

    /// <summary>學生修習中的課（版本內）。</summary>
    public void Take(Student s, string name)
    {
        var vid = Db.CurriculumAssignments.Single(a => a.Department == s.Department && a.Program == s.Program && a.StudyMode == s.StudyMode && a.AdmissionYear == s.AdmissionYear).CurriculumVersionId;
        var course = Db.CourseCreditRules.Where(r => r.CreditRequirement.CurriculumVersionId == vid && r.Course.Name == name).Select(r => r.Course).First();
        Db.Enrollments.Add(new Enrollment { StudentId = s.Id, CourseId = course.Id, Term = "115-2", Status = CourseStatus.InProgress });
        Db.SaveChanges();
    }

    /// <summary>學生在 115-1 自填的他系課（宣告為他系選修）。</summary>
    public void PassOtherDept(Student s, params decimal[] credits) => PassOtherDeptIn(s, "115-1", credits);

    /// <summary>學生在指定學期自填的他系課（宣告為他系選修）。</summary>
    public void PassOtherDeptIn(Student s, string term, params decimal[] credits)
    {
        foreach (var c in credits)
        {
            var course = new Course { Name = $"他系課{++_n}", Credits = c, Origin = CourseOrigin.SelfReported };
            Db.Courses.Add(course);
            Db.SaveChanges();
            Db.Enrollments.Add(new Enrollment { StudentId = s.Id, CourseId = course.Id, Term = term, Status = CourseStatus.Passed, DeclaredCategory = DeclaredCategory.OtherDept });
        }
        Db.SaveChanges();
    }
}
