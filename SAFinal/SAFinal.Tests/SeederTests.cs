using Microsoft.AspNetCore.Hosting;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Seeding;
using Xunit;

namespace SAFinal.Tests;

/// <summary>任務 2.2：種子程式載入 common-rules.json、不再匯入門檻，且可重複執行不產生重複資料（EF InMemory，不經 Migrate）。</summary>
public class SeederTests
{
    private sealed class ListLogger : ILogger<DbSeeder>
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception) + (exception is null ? "" : " " + exception)));
    }

    private sealed class TestEnv : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "t";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string EnvironmentName { get; set; } = "Testing";
    }

    [Fact]
    public async Task 重跑兩次種子不報錯_資料不重複_全校共同規則已載入_不再有門檻資料表()
    {
        var db = new SAFinalContext(new DbContextOptionsBuilder<SAFinalContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        var log = new ListLogger();
        var seeder = new DbSeeder(db, new TestEnv(), new ConfigurationBuilder().Build(), log);

        await seeder.SeedAsync();
        var counts1 = Counts(db);
        await seeder.SeedAsync();
        var counts2 = Counts(db);

        Assert.Equal(counts1, counts2);
        Assert.True(counts1.GetValueOrDefault("CreditRequirements") > 0);
        Assert.Empty(log.Entries.Where(e => e.Level >= LogLevel.Error));
        Assert.Contains(log.Entries, e => e.Text.Contains("全校共同規則") && e.Text.Contains("ge-112") && e.Text.Contains("ge-114"));
        // 資管 114、115 的通識要求改為 24 並已確認；四個版本都沒有門檻要求
        var ge = db.CreditRequirements.Where(r => r.Category == CreditCategories.GeneralEd && r.CurriculumVersion.Department == "資訊管理學系")
            .Select(r => new { r.CurriculumVersion.DocumentYear, r.MinCredits, r.RuleConfirmed }).ToList();
        Assert.Contains(ge, g => g is { DocumentYear: 114, MinCredits: 24, RuleConfirmed: true });
        Assert.Contains(ge, g => g is { DocumentYear: 115, MinCredits: 24, RuleConfirmed: true });
        Assert.DoesNotContain(db.Model.GetEntityTypes(), t => t.ClrType.Name.Contains("Threshold"));
    }

    #region 科目表規則檔匯入（任務 2.1、2.2）

    /// <summary>建立測試用種子目錄（複製必要的真實種子檔，再放入測試規則檔）與資料庫、種子程式。</summary>
    private sealed class Rig
    {
        public required SAFinalContext Db { get; init; }
        public required DbSeeder Seeder { get; init; }
        public required ListLogger Log { get; init; }
        public required string SeedDir { get; init; }

        public void WriteRule(string fileName, CurriculumRuleFile file) =>
            File.WriteAllText(Path.Combine(SeedDir, fileName), JsonSerializer.Serialize(file, CurriculumRuleFile.JsonOptions));
    }

    private static Rig NewRig(bool realIm = false, params (string FileName, CurriculumRuleFile File)[] rules)
    {
        var root = Path.Combine(Path.GetTempPath(), "safinal-seed-" + Guid.NewGuid().ToString("N"));
        var seedDir = Path.Combine(root, "Data", "Seed");
        Directory.CreateDirectory(seedDir);
        var real = Path.Combine(AppContext.BaseDirectory, "Data", "Seed");
        foreach (var f in new[] { "curriculum-sources.json", "student-id-dept-codes.json", "common-rules.json", "course-names-en.json" })
            File.Copy(Path.Combine(real, f), Path.Combine(seedDir, f));
        if (realIm) File.Copy(Path.Combine(real, "curriculum-im.json"), Path.Combine(seedDir, "curriculum-im.json"));

        var db = new SAFinalContext(new DbContextOptionsBuilder<SAFinalContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        var log = new ListLogger();
        var rig = new Rig
        {
            Db = db, Log = log, SeedDir = seedDir,
            Seeder = new DbSeeder(db, new TestEnv { ContentRootPath = root }, new ConfigurationBuilder().Build(), log),
        };
        foreach (var (name, file) in rules) rig.WriteRule(name, file);
        return rig;
    }

    /// <summary>合法的最小規則檔：總 10＝系必修 3＋系選修 4（本系 2＋他系 2）＋通識 3。</summary>
    private static CurriculumRuleFile MiniFile(string dept = "工商管理學系", int year = 115, Action<CurriculumRuleVersion>? tweak = null)
    {
        var v = new CurriculumRuleVersion
        {
            DocumentYear = year,
            CreditRequirements =
            [
                new() { Category = "total", Name = "畢業總學分", MinCredits = 10 },
                new() { Category = "dept_required", Name = "系必修", MinCredits = 3 },
                new() { Category = "dept_elective", Name = "系選修", MinCredits = 4, InDeptMinCredits = 2, OtherDeptCap = 2, Notes = "原始備註" },
                new() { Category = "general_ed", Name = "通識", MinCredits = 3 },
            ],
            RequiredCourses = [new() { Code = "R-01", Category = "dept_required", Name = "測試必修", Credits = 3, ListedTerm = "一上" }],
            Electives = [new() { Name = "測試選修甲", Credits = 2, Domain = "測試領域", ListedTerm = "二上" }],
        };
        tweak?.Invoke(v);
        return new CurriculumRuleFile { Department = dept, Versions = [v] };
    }

    private static CurriculumVersion Version(SAFinalContext db, string dept, int year) =>
        db.CurriculumVersions.Single(v => v.Department == dept && v.DocumentYear == year && v.Program == "學士班" && v.Track == null && v.Status == VersionStatus.Current);

    private static string Signature(SAFinalContext db, int versionId) => string.Join("|",
        db.CreditRequirements.Where(r => r.CurriculumVersionId == versionId).OrderBy(r => r.Id)
            .Select(r => $"{r.Id}:{r.Category}:{r.MinCredits}:{r.InDeptMinCredits}:{r.OtherDeptCap}:{r.RuleConfirmed}:{r.PendingReason}:{r.Notes}")
            .Concat(db.RequiredCourseRequirements.Where(r => r.CurriculumVersionId == versionId).OrderBy(r => r.Id).Select(r => $"R{r.Id}:{r.Code}:{r.CourseId}"))
            .Concat(db.CourseCreditRules.Where(r => r.CreditRequirement.CurriculumVersionId == versionId).OrderBy(r => r.Id).Select(r => $"C{r.Id}:{r.CourseId}:{r.CreditRequirementId}:{r.RuleConfirmed}")));

    [Fact]
    public async Task 全新資料庫匯入_資管四份已核對_各類數字與規則檔相同()
    {
        var rig = NewRig(realIm: true);
        await rig.Seeder.SeedAsync();

        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
        Assert.Contains(rig.Log.Entries, e => e.Text.Contains("規則：資訊管理學系") && e.Text.Contains("匯入完成"));
        var file = CurriculumRuleFile.Load(Path.Combine(rig.SeedDir, "curriculum-im.json"));
        Assert.Equal(4, file.Versions.Count);
        foreach (var jv in file.Versions)
        {
            var v = Version(rig.Db, "資訊管理學系", jv.DocumentYear);
            Assert.True(v.RulesConfirmed);
            var reqs = rig.Db.CreditRequirements.Where(r => r.CurriculumVersionId == v.Id).ToList();
            Assert.Equal(jv.CreditRequirements.Count, reqs.Count);
            foreach (var c in jv.CreditRequirements)
            {
                var r = reqs.Single(x => x.Category == c.Category);
                Assert.Equal((c.MinCredits, c.InDeptMinCredits, c.OtherDeptCap, c.RuleConfirmed), (r.MinCredits, r.InDeptMinCredits, r.OtherDeptCap, r.RuleConfirmed));
            }
            Assert.Equal(jv.RequiredCourses.Count, rig.Db.RequiredCourseRequirements.Count(r => r.CurriculumVersionId == v.Id));
        }
        // 修改前的已知數字（資管 112：128＝12＋49＋39＋28；114：系選修 43＝本系 31＋他系上限 12）
        var v112 = Version(rig.Db, "資訊管理學系", 112);
        Assert.Equal(new decimal[] { 128, 12, 49, 39, 28 },
            new[] { "total", "college_required", "dept_required", "dept_elective", "general_ed" }
                .Select(c => rig.Db.CreditRequirements.Single(r => r.CurriculumVersionId == v112.Id && r.Category == c).MinCredits).ToArray());
        var el114 = rig.Db.CreditRequirements.Single(r => r.CurriculumVersionId == Version(rig.Db, "資訊管理學系", 114).Id && r.Category == "dept_elective");
        Assert.Equal((43m, 31m, 12m), (el114.MinCredits, el114.InDeptMinCredits!.Value, el114.OtherDeptCap!.Value));
        // 沒有規則檔的系所維持沒有規則
        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersion.Department == "工商管理學系"));
        Assert.False(rig.Db.CourseSubstitutionRules.Any());
    }

    [Fact]
    public async Task 已有資管規則的資料庫_加入新規則檔後補匯入_資管不變()
    {
        var rig = NewRig(realIm: true);
        await rig.Seeder.SeedAsync();
        var imIds = rig.Db.CurriculumVersions.Where(v => v.Department == "資訊管理學系").Select(v => v.Id).ToList();
        var before = imIds.Select(id => Signature(rig.Db, id)).ToList();
        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersion.Department == "工商管理學系"));

        rig.WriteRule("curriculum-ba.json", MiniFile());
        await rig.Seeder.SeedAsync();

        var ba = Version(rig.Db, "工商管理學系", 115);
        Assert.Equal(4, rig.Db.CreditRequirements.Count(r => r.CurriculumVersionId == ba.Id));
        Assert.Equal(1, rig.Db.RequiredCourseRequirements.Count(r => r.CurriculumVersionId == ba.Id));
        Assert.False(ba.RulesConfirmed);
        Assert.Equal(before, imIds.Select(id => Signature(rig.Db, id)).ToList());   // 規則列的 Id 與內容完全沒動
        Assert.All(rig.Db.CurriculumVersions.Where(v => v.Department == "資訊管理學系"), v => Assert.True(v.RulesConfirmed));
    }

    [Fact]
    public async Task 未核對版本修改規則檔後重跑會更新_學生修課紀錄不變()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile()));
        await rig.Seeder.SeedAsync();
        var ba = Version(rig.Db, "工商管理學系", 115);
        var courseA = rig.Db.Courses.Single(c => c.Name == "測試選修甲");
        rig.Db.Users.Add(new Student { Id = "s1", UserName = "B1140001", Department = "工商管理學系", AdmissionYear = 115, DeptCode = "01" });
        rig.Db.Enrollments.Add(new Enrollment { StudentId = "s1", CourseId = courseA.Id, Term = "115-1", Status = CourseStatus.Passed });
        await rig.Db.SaveChangesAsync();
        var enrollmentId = rig.Db.Enrollments.Single().Id;

        // 修正規則檔：選修課改名、系選修拆分與備註改變（仍自洽）
        rig.WriteRule("curriculum-ba.json", MiniFile(tweak: v =>
        {
            var el = v.CreditRequirements.Single(c => c.Category == "dept_elective");
            el.InDeptMinCredits = 3;
            el.OtherDeptCap = 1;
            el.Notes = "修正後備註";
            v.Electives = [new() { Name = "測試選修乙", Credits = 2, Domain = "測試領域" }];
        }));
        await rig.Seeder.SeedAsync();

        var after = rig.Db.CreditRequirements.Single(r => r.CurriculumVersionId == ba.Id && r.Category == "dept_elective");
        Assert.Equal((3m, 1m, "修正後備註"), (after.InDeptMinCredits, after.OtherDeptCap, after.Notes));
        Assert.Equal(4, rig.Db.CreditRequirements.Count(r => r.CurriculumVersionId == ba.Id));        // 沒有重複列
        Assert.Equal(1, rig.Db.RequiredCourseRequirements.Count(r => r.CurriculumVersionId == ba.Id));
        var rules = rig.Db.CourseCreditRules.Where(r => r.CreditRequirement.CurriculumVersionId == ba.Id).Select(r => r.Course.Name).ToList();
        Assert.Contains("測試選修乙", rules);
        Assert.DoesNotContain("測試選修甲", rules);
        // 學生修課紀錄與課程都還在
        var e = rig.Db.Enrollments.Single();
        Assert.Equal((enrollmentId, courseA.Id, "115-1"), (e.Id, e.CourseId, e.Term));
        Assert.True(rig.Db.Courses.Any(c => c.Id == courseA.Id && c.Name == "測試選修甲"));
        Assert.False(Version(rig.Db, "工商管理學系", 115).RulesConfirmed);
    }

    [Fact]
    public async Task 已核對版本修改規則檔後重跑不變()
    {
        CurriculumRuleFile Reviewed(string notes) => MiniFile(tweak: v =>
        {
            v.RulesConfirmed = true; v.ReviewedBy = "組員甲"; v.ReviewedOn = new DateOnly(2026, 11, 16);
            v.CreditRequirements.Single(c => c.Category == "dept_elective").Notes = notes;
        });
        var rig = NewRig(rules: ("curriculum-ba.json", Reviewed("核對時的備註")));
        await rig.Seeder.SeedAsync();
        var ba = Version(rig.Db, "工商管理學系", 115);
        Assert.True(ba.RulesConfirmed);
        var before = Signature(rig.Db, ba.Id);

        rig.WriteRule("curriculum-ba.json", Reviewed("被改動的備註"));
        await rig.Seeder.SeedAsync();

        Assert.Equal(before, Signature(rig.Db, ba.Id));
        Assert.Equal("核對時的備註", rig.Db.CreditRequirements.Single(r => r.CurriculumVersionId == ba.Id && r.Category == "dept_elective").Notes);
        Assert.True(Version(rig.Db, "工商管理學系", 115).RulesConfirmed);
    }

    [Theory]
    [InlineData(null, "2026-11-16")]
    [InlineData("組員甲", null)]
    [InlineData(" ", "2026-11-16")]
    public async Task 標已核對但缺核對者或日期_維持未核對並有警告(string? by, string? on)
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile(year: 113, tweak: v =>
        {
            v.RulesConfirmed = true; v.ReviewedBy = by; v.ReviewedOn = on is null ? null : DateOnly.Parse(on);
        })));
        await rig.Seeder.SeedAsync();

        var ba = Version(rig.Db, "工商管理學系", 113);
        Assert.False(ba.RulesConfirmed);
        Assert.Equal(4, rig.Db.CreditRequirements.Count(r => r.CurriculumVersionId == ba.Id));   // 規則照常匯入
        Assert.Contains(rig.Log.Entries, e => e.Level == LogLevel.Warning && e.Text.Contains("維持未核對") && e.Text.Contains("113"));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task 自洽檢查失敗的系所整批不匯入_其他系所照常()
    {
        var bad = MiniFile(dept: "工商管理學系", year: 115);
        bad.Versions.Add(MiniFile(dept: "工商管理學系", year: 114, tweak: v =>
            v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 28).Versions[0]);   // 114 的總學分對不起來
        var rig = NewRig(rules:
        [
            ("curriculum-ba.json", bad),
            ("curriculum-id.json", MiniFile(dept: "工業設計學系", year: 114)),
        ]);
        await rig.Seeder.SeedAsync();

        // 工商：115 本身沒問題，也因為同檔的 114 有錯而整批不匯入
        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersion.Department == "工商管理學系"));
        Assert.False(rig.Db.RequiredCourseRequirements.Any(r => r.CurriculumVersion.Department == "工商管理學系"));
        Assert.Contains(rig.Log.Entries, e => e.Level == LogLevel.Error && e.Text.Contains("工商管理學系") && e.Text.Contains("114") && e.Text.Contains("不符"));
        // 工設：照常匯入
        Assert.Equal(4, rig.Db.CreditRequirements.Count(r => r.CurriculumVersion.Department == "工業設計學系"));
    }

    [Fact]
    public async Task 重跑種子規則列不重複_未核對版本重建後數量相同()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile()));
        await rig.Seeder.SeedAsync();
        var c1 = Counts(rig.Db);
        await rig.Seeder.SeedAsync();
        await rig.Seeder.SeedAsync();
        Assert.Equal(c1, Counts(rig.Db));
    }

    [Fact]
    public async Task 替代規則_已確認建替代加同類別採計_未確認只建替代規則()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile(tweak: v =>
        {
            // 系必修 6＝R-01 3＋R-02 3；總 13＝6＋4＋3
            v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 13;
            v.CreditRequirements.Single(c => c.Category == "dept_required").MinCredits = 6;
            v.RequiredCourses.Add(new() { Code = "R-02", Category = "dept_required", Name = "測試必修二", Credits = 3, ListedTerm = "一下" });
            v.Substitutions =
            [
                new() { RequiredCode = "R-01", Name = "替代課甲", Credits = 3, Basis = "科目表備註 4：擇一", RuleConfirmed = true },
                new() { RequiredCode = "R-02", Name = "替代課乙", Credits = 3, Basis = "須同時修畢兩門", RuleConfirmed = false },
            ];
            v.Electives = [new() { Name = "待確認選修", Credits = 2, RuleConfirmed = false, PendingReason = "子條件待確認" }, new() { Name = "一般選修", Credits = 2 }];
        })));
        await rig.Seeder.SeedAsync();

        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
        var ba = Version(rig.Db, "工商管理學系", 115);
        var subs = rig.Db.CourseSubstitutionRules.Where(s => s.RequiredCourseRequirement.CurriculumVersionId == ba.Id)
            .Select(s => new { Required = s.RequiredCourseRequirement.Code, Sub = s.SubstituteCourse.Name, s.RuleConfirmed, s.SourceBasis }).ToList();
        Assert.Equal(2, subs.Count);
        Assert.Contains(subs, s => s is { Required: "R-01", Sub: "替代課甲", RuleConfirmed: true, SourceBasis: "科目表備註 4：擇一" });
        Assert.Contains(subs, s => s is { Required: "R-02", Sub: "替代課乙", RuleConfirmed: false, SourceBasis: "須同時修畢兩門" });

        var rules = rig.Db.CourseCreditRules.Where(r => r.CreditRequirement.CurriculumVersionId == ba.Id)
            .Select(r => new { r.Course.Name, r.CreditRequirement.Category, r.RuleConfirmed, r.PendingReason }).ToList();
        // 已確認的替代課：另建與被替代必修同類別（系必修）的採計規則
        Assert.Contains(rules, r => r is { Name: "替代課甲", Category: "dept_required", RuleConfirmed: true });
        // 未確認的替代課：不建任何必修類別的採計規則
        Assert.DoesNotContain(rules, r => r.Name == "替代課乙");
        // 選修的確認狀態與原因
        Assert.Contains(rules, r => r is { Name: "待確認選修", Category: "dept_elective", RuleConfirmed: false, PendingReason: "子條件待確認" });
        Assert.Contains(rules, r => r is { Name: "一般選修", Category: "dept_elective", RuleConfirmed: true, PendingReason: null });
        // 必修本身仍各有採計規則
        Assert.Contains(rules, r => r is { Name: "測試必修", Category: "dept_required", RuleConfirmed: true });
    }

    [Fact]
    public async Task 領域子條件_匯入時建立_未核對版本重匯後換成新的不重複()
    {
        CurriculumRuleFile File2(decimal min) => MiniFile(tweak: v =>
        {
            v.Electives = [new() { Name = "領域課甲", Credits = 2, Domain = "甲領域" }, new() { Name = "領域課乙", Credits = 2, Domain = "甲領域" }];
            v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements = [new() { Domain = "甲領域", MinCredits = min }];
        });
        var rig = NewRig(rules: ("curriculum-ba.json", File2(2)));
        await rig.Seeder.SeedAsync();

        var ba = Version(rig.Db, "工商管理學系", 115);
        var subs = rig.Db.CreditSubRequirements.Where(s => s.CreditRequirement.CurriculumVersionId == ba.Id).ToList();
        var sub = Assert.Single(subs);
        // 舊寫法 {domain, minCredits} 轉成 Name＝<領域>至少、Domains＝[領域]、Pick＝1
        Assert.Equal(("甲領域至少", 1, 2m, "dept_elective"),
            (sub.Name, sub.Pick, sub.MinCredits, rig.Db.CreditRequirements.Single(r => r.Id == sub.CreditRequirementId).Category));
        Assert.Equal(["甲領域"], sub.Domains);
        Assert.Null(sub.MinCourses);
        Assert.Empty(sub.Caps);

        // 修正規則檔後重跑：舊子條件被明確刪除、換成新值，沒有殘留或重複
        rig.WriteRule("curriculum-ba.json", File2(1));
        await rig.Seeder.SeedAsync();
        await rig.Seeder.SeedAsync();
        var after = Assert.Single(rig.Db.CreditSubRequirements.Where(s => s.CreditRequirement.CurriculumVersionId == ba.Id).ToList());
        Assert.Equal(1m, after.MinCredits);
        Assert.Equal(1, rig.Db.CreditSubRequirements.Count());
    }

    /// <summary>含新寫法限制條件與重複選修的規則檔：系選修 4＝本系 2＋他系 2。</summary>
    private static CurriculumRuleFile NewStyleFile(Action<CurriculumRuleVersion>? tweak = null) => MiniFile(tweak: v =>
    {
        v.Electives =
        [
            new() { Name = "合併課", Credits = 2, Domain = "甲領域", ListedTerm = "二上" },
            new() { Name = "合併課", Credits = 2, Domain = "乙領域", Tags = ["丙標記", "甲領域"] },   // 同名同學分：併入第一筆
            new() { Name = "單領域課", Credits = 2, Domain = "乙領域", Tags = ["乙領域", "丁標記"] },   // 標記裡與 Domain 相同者排除
        ];
        var el = v.CreditRequirements.Single(c => c.Category == "dept_elective");
        el.SubRequirements =
        [
            new() { Name = "甲乙任選一", Domains = ["甲領域", "乙領域"], Pick = 1, MinCredits = 2 },
            new() { Name = "標記課數", Domains = ["丙標記", "丁標記"], MinCourses = 2, Caps = [new() { Domain = "丁標記", MaxCourses = 1 }] },
        ];
        tweak?.Invoke(v);
    });

    [Fact]
    public async Task 限制條件新欄位匯入_領域任選與門數條件的名稱領域任選數學分門數上限都存下來()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", NewStyleFile()));
        await rig.Seeder.SeedAsync();

        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
        var ba = Version(rig.Db, "工商管理學系", 115);
        var subs = rig.Db.CreditSubRequirements.Where(s => s.CreditRequirement.CurriculumVersionId == ba.Id).OrderBy(s => s.SortOrder).ToList();
        Assert.Equal(2, subs.Count);
        var pick = subs[0];
        Assert.Equal(("甲乙任選一", 1, 2m, 0), (pick.Name, pick.Pick, pick.MinCredits, pick.SortOrder));
        Assert.Equal(["甲領域", "乙領域"], pick.Domains);
        Assert.Null(pick.MinCourses);
        var count = subs[1];
        Assert.Equal(("標記課數", 1, 2, 1), (count.Name, count.Pick, count.MinCourses, count.SortOrder));
        Assert.Null(count.MinCredits);
        var cap = Assert.Single(count.Caps);
        Assert.Equal(("丁標記", 1), (cap.Domain, cap.MaxCourses));
    }

    [Fact]
    public async Task 同版本同名同學分的重複選修合併成一筆_Domain取第一筆_其餘領域與標記併入Tags去重()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", NewStyleFile()));
        await rig.Seeder.SeedAsync();

        var ba = Version(rig.Db, "工商管理學系", 115);
        var rules = rig.Db.CourseCreditRules.Include(r => r.Course).Where(r => r.CreditRequirement.CurriculumVersionId == ba.Id && r.CreditRequirement.Category == "dept_elective").ToList();
        Assert.Equal(2, rules.Count);   // 合併課一筆、單領域課一筆，不會建出兩筆規則
        var merged = rules.Single(r => r.Course.Name == "合併課");
        Assert.Equal(("甲領域", "二上"), (merged.Domain, merged.ListedTerm));
        Assert.Equal(["乙領域", "丙標記"], merged.Tags);                // 第二筆的 domain 與 tags，去重並排除與 Domain 相同的「甲領域」
        Assert.False(merged.CountsAsOtherDept);
        var single = rules.Single(r => r.Course.Name == "單領域課");
        Assert.Equal("乙領域", single.Domain);
        Assert.Equal(["丁標記"], single.Tags);
        Assert.Equal(1, rig.Db.Courses.Count(c => c.Name == "合併課"));
    }

    [Fact]
    public async Task 同名不同學分的選修_自洽檢查失敗_整份規則檔不匯入()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", NewStyleFile(v => v.Electives.Add(new() { Name = "合併課", Credits = 3, Domain = "甲領域" }))));
        await rig.Seeder.SeedAsync();

        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersion.Department == "工商管理學系"));
        Assert.Contains(rig.Log.Entries, e => e.Level == LogLevel.Error && e.Text.Contains("合併課") && e.Text.Contains("學分不同"));
    }

    [Fact]
    public async Task 學院共構選修_預設pending建為待確認_otherDept建為列入他系的已確認採計規則()
    {
        CurriculumRuleFile File3(string? mode) => MiniFile(tweak: v =>
        {
            v.CollegeElectives = [new() { Name = "學院共構課", Credits = 2, ListedTerm = "二下" }];
            if (mode is not null) v.CollegeElectivesCountAs = mode;
        });
        var pendingRig = NewRig(rules: ("curriculum-ba.json", File3(null)));   // 省略＝pending（管院）
        await pendingRig.Seeder.SeedAsync();
        var p = pendingRig.Db.CourseCreditRules.Include(r => r.CreditRequirement).Single(r => r.Course.Name == "學院共構課");
        Assert.Equal(("dept_elective", false, "管院共構選修是否列入本系選修，待系辦確認", false), (p.CreditRequirement.Category, p.RuleConfirmed, p.PendingReason, p.CountsAsOtherDept));

        var otherRig = NewRig(rules: ("curriculum-ba.json", File3(CollegeElectivesModes.OtherDept)));
        await otherRig.Seeder.SeedAsync();
        Assert.DoesNotContain(otherRig.Log.Entries, e => e.Level >= LogLevel.Error);
        var o = otherRig.Db.CourseCreditRules.Include(r => r.CreditRequirement).Single(r => r.Course.Name == "學院共構課");
        Assert.Equal(("dept_elective", true, null, true, "工學院共構選修", "二下"),
            (o.CreditRequirement.Category, o.RuleConfirmed, o.PendingReason, o.CountsAsOtherDept, o.Domain, o.ListedTerm));
    }

    [Fact]
    public async Task 未核對版本改規則檔後重跑_新欄位一併刪除重建_沒有殘留()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", NewStyleFile(v => v.CollegeElectives = [new() { Name = "學院共構課", Credits = 2 }])));
        await rig.Seeder.SeedAsync();
        Assert.Equal(2, rig.Db.CreditSubRequirements.Count());

        // 改回只有單一領域條件、學院共構改為 otherDept、合併課改成單領域
        rig.WriteRule("curriculum-ba.json", MiniFile(tweak: v =>
        {
            v.Electives = [new() { Name = "合併課", Credits = 2, Domain = "丙領域" }];
            v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements = [new() { Domain = "丙領域", MinCredits = 2 }];
            v.CollegeElectives = [new() { Name = "學院共構課", Credits = 2 }];
            v.CollegeElectivesCountAs = CollegeElectivesModes.OtherDept;
        }));
        await rig.Seeder.SeedAsync();
        await rig.Seeder.SeedAsync();

        var sub = Assert.Single(rig.Db.CreditSubRequirements.ToList());
        Assert.Equal("丙領域至少", sub.Name);
        Assert.Equal(["丙領域"], sub.Domains);
        var merged = rig.Db.CourseCreditRules.Single(r => r.Course.Name == "合併課");
        Assert.Equal("丙領域", merged.Domain);
        Assert.Empty(merged.Tags);
        Assert.True(rig.Db.CourseCreditRules.Single(r => r.Course.Name == "學院共構課").CountsAsOtherDept);
    }

    [Fact]
    public async Task 子條件指向不存在的領域_整份規則檔不匯入()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile(tweak: v =>
            v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements = [new() { Domain = "系管理五選二", MinCredits = 1 }])));
        await rig.Seeder.SeedAsync();

        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersion.Department == "工商管理學系"));
        Assert.False(rig.Db.CreditSubRequirements.Any());
        Assert.Contains(rig.Log.Entries, e => e.Level == LogLevel.Error && e.Text.Contains("系管理五選二") && e.Text.Contains("沒有出現"));
    }

    [Fact]
    public async Task consistencyException_匯入後對不起來的類別為待確認_原因為說明()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile(tweak: v =>
        {
            v.ConsistencyException = "原始科目表總學分標示與各類合計不同";
            v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 12;
        })));
        await rig.Seeder.SeedAsync();

        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
        Assert.Contains(rig.Log.Entries, e => e.Level == LogLevel.Warning && e.Text.Contains("consistencyException"));
        var ba = Version(rig.Db, "工商管理學系", 115);
        var reqs = rig.Db.CreditRequirements.Where(r => r.CurriculumVersionId == ba.Id).ToDictionary(r => r.Category);
        Assert.False(reqs["total"].RuleConfirmed);
        Assert.Equal("原始科目表總學分標示與各類合計不同", reqs["total"].PendingReason);
        Assert.True(reqs["dept_required"].RuleConfirmed);
        Assert.True(reqs["dept_elective"].RuleConfirmed);
    }

    #endregion

    #region 版本補建、學制與修讀方式、完整度（change add-medical-college-curriculum-rules，tasks 2.1～2.3、3.4）

    [Fact]
    public async Task 既有資料庫補建醫學系110與111_其他版本規則與學生資料不變_重跑冪等()
    {
        var rig = NewRig(realIm: true);
        await rig.Seeder.SeedAsync();
        var counts = Counts(rig.Db);
        var imIds = rig.Db.CurriculumVersions.Where(v => v.Department == "資訊管理學系").Select(v => v.Id).ToList();
        var imSig = imIds.Select(id => Signature(rig.Db, id)).ToList();

        // 模擬舊資料庫：還沒有醫學系 110、111（版本與對照都不存在），另有一位學生的修課紀錄
        rig.Db.CurriculumAssignments.RemoveRange(rig.Db.CurriculumAssignments.Where(a => a.Department == "醫學系" && a.AdmissionYear < 112));
        rig.Db.CurriculumVersions.RemoveRange(rig.Db.CurriculumVersions.Where(v => v.Department == "醫學系" && v.DocumentYear < 112));
        var course = rig.Db.Courses.First();
        rig.Db.Users.Add(new Student { Id = "s1", UserName = "B1130001", Department = "資訊管理學系", AdmissionYear = 113, DeptCode = "01" });
        rig.Db.Enrollments.Add(new Enrollment { StudentId = "s1", CourseId = course.Id, Term = "113-1", Status = CourseStatus.Passed });
        await rig.Db.SaveChangesAsync();
        Assert.False(rig.Db.CurriculumVersions.Any(v => v.Department == "醫學系" && v.DocumentYear == 110));

        await rig.Seeder.SeedAsync();

        foreach (var year in new[] { 110, 111 })
        {
            var v = Version(rig.Db, "醫學系", year);
            Assert.Equal(Completeness.Full, v.Completeness);
            Assert.False(v.RulesConfirmed);
            var a = rig.Db.CurriculumAssignments.Single(x => x.Department == "醫學系" && x.AdmissionYear == year && x.Program == "學士班");
            Assert.Equal((AssignmentSource.Official, v.Id), (a.Source, a.CurriculumVersionId));
        }
        var after = Counts(rig.Db);
        counts["Users"] = after["Users"]; counts["Enrollments"] = after["Enrollments"];
        Assert.Equal(counts, after);                                                               // 補回後與原本相同
        Assert.Equal(imSig, imIds.Select(id => Signature(rig.Db, id)).ToList());                   // 既有規則的 Id 與內容完全沒動
        Assert.Equal(1, rig.Db.Enrollments.Count(e => e.StudentId == "s1" && e.CourseId == course.Id && e.Term == "113-1"));

        // 再重跑一次：不新增任何版本或對照
        var idsAfter = rig.Db.CurriculumVersions.Select(v => v.Id).OrderBy(i => i).ToList();
        await rig.Seeder.SeedAsync();
        Assert.Equal(idsAfter, rig.Db.CurriculumVersions.Select(v => v.Id).OrderBy(i => i).ToList());
        Assert.Equal(after, Counts(rig.Db));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task 補建新版本時_所屬群組重新判定現行與已取代_對照指向新的現行版()
    {
        var rig = NewRig();
        await rig.Seeder.SeedAsync();
        // 職能 114 有兩份（114.4.11 版與 115.4.10 修訂版）；模擬舊資料庫只有舊的一份且為現行
        var group = rig.Db.CurriculumVersions.Where(v => v.Department == "職能治療學系" && v.DocumentYear == 114).ToList();
        Assert.Equal(2, group.Count);
        var newer = group.OrderByDescending(v => v.RevisedOn).First();
        var older = group.Single(v => v != newer);
        Assert.Equal((VersionStatus.Current, VersionStatus.Superseded), (newer.Status, older.Status));
        rig.Db.CurriculumAssignments.RemoveRange(rig.Db.CurriculumAssignments.Where(a => a.CurriculumVersionId == newer.Id));
        rig.Db.CurriculumVersions.Remove(newer);
        older.Status = VersionStatus.Current;
        await rig.Db.SaveChangesAsync();

        await rig.Seeder.SeedAsync();

        var all = rig.Db.CurriculumVersions.Where(v => v.Department == "職能治療學系" && v.DocumentYear == 114).ToList();
        Assert.Equal(2, all.Count);
        var current = Assert.Single(all, v => v.Status == VersionStatus.Current);
        Assert.NotNull(current.RevisedOn);
        Assert.Equal(older.Id, Assert.Single(all, v => v.Status == VersionStatus.Superseded).Id);
        Assert.Equal(current.Id, rig.Db.CurriculumAssignments.Single(a => a.Department == "職能治療學系" && a.AdmissionYear == 114).CurriculumVersionId);
    }

    [Fact]
    public async Task 規則檔的program與studyMode匯入到正確版本_中醫單雙主修與護理學士後()
    {
        CurriculumRuleVersion Mode(string? mode, decimal ge) => MiniFile(tweak: v =>
        {
            v.StudyMode = mode;
            v.CreditRequirements.Single(c => c.Category == "general_ed").MinCredits = ge;
            v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 7 + ge;
        }).Versions[0];
        var cm = new CurriculumRuleFile { Department = "中醫學系", Versions = [Mode("單主修", 3), Mode("雙主修", 5)] };
        // 護理：學士班（沒寫 program，預設學士班）與學士後（沒有通識，總學分 7）
        var nurPost = MiniFile(tweak: v =>
        {
            v.Program = "學士後";
            v.CreditRequirements.RemoveAll(c => c.Category == "general_ed");
            v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 7;
        }).Versions[0];
        var nur = new CurriculumRuleFile { Department = "護理學系", Versions = [Mode(null, 3), nurPost] };

        var rig = NewRig(rules: [("curriculum-cm.json", cm), ("curriculum-nur.json", nur)]);
        await rig.Seeder.SeedAsync();

        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
        decimal Total(string dept, string program, string? mode)
        {
            var v = rig.Db.CurriculumVersions.Single(x => x.Department == dept && x.Program == program && x.StudyMode == mode && x.DocumentYear == 115 && x.Track == null && x.Status == VersionStatus.Current);
            return rig.Db.CreditRequirements.Single(r => r.CurriculumVersionId == v.Id && r.Category == "total").MinCredits;
        }
        Assert.Equal(10m, Total("中醫學系", "學士班", "單主修"));
        Assert.Equal(12m, Total("中醫學系", "學士班", "雙主修"));
        Assert.Equal(10m, Total("護理學系", "學士班", null));
        Assert.Equal(7m, Total("護理學系", "學士後", null));
        var post = rig.Db.CurriculumVersions.Single(x => x.Department == "護理學系" && x.Program == "學士後" && x.DocumentYear == 115);
        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersionId == post.Id && r.Category == "general_ed"));
        // 檔案只有 115 一年：其他年度的版本沒有規則
        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersion.Department == "中醫學系" && r.CurriculumVersion.DocumentYear == 114));
    }

    [Fact]
    public async Task 規則檔同檔內program_studyMode_documentYear重複_整份不匯入()
    {
        var file = new CurriculumRuleFile { Department = "中醫學系", Versions = [MiniFile().Versions[0], MiniFile().Versions[0]] };
        var rig = NewRig(rules: [("curriculum-cm.json", file)]);
        await rig.Seeder.SeedAsync();
        Assert.Contains(rig.Log.Entries, e => e.Level == LogLevel.Error && e.Text.Contains("重複"));
        Assert.False(rig.Db.CreditRequirements.Any(r => r.CurriculumVersion.Department == "中醫學系"));
    }

    [Fact]
    public async Task 完整度依規則內容決定_有系選修Full_只有必修RequiredOnly_已核對版本不動()
    {
        static void OnlyRequired(CurriculumRuleVersion v)
        {
            v.CreditRequirements.RemoveAll(c => c.Category is "dept_elective" or "general_ed");
            v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 3;
            v.Electives = [];
        }
        var rig = NewRig(rules: [("curriculum-ba.json", MiniFile())]);
        await rig.Seeder.SeedAsync();
        Assert.Equal(Completeness.Full, Version(rig.Db, "工商管理學系", 115).Completeness);

        // 規則改成只有必修 → RequiredOnly
        rig.WriteRule("curriculum-ba.json", MiniFile(tweak: OnlyRequired));
        await rig.Seeder.SeedAsync();
        Assert.Equal(Completeness.RequiredOnly, Version(rig.Db, "工商管理學系", 115).Completeness);

        // 又補上系選修 → 回到 Full（既有資料庫中醫學系 RequiredOnly 會這樣轉成 Full）
        rig.WriteRule("curriculum-ba.json", MiniFile());
        await rig.Seeder.SeedAsync();
        Assert.Equal(Completeness.Full, Version(rig.Db, "工商管理學系", 115).Completeness);

        // 已核對的版本：之後規則檔改成只有必修，完整度也不動
        static void Reviewed(CurriculumRuleVersion v) { v.RulesConfirmed = true; v.ReviewedBy = "組員甲"; v.ReviewedOn = new DateOnly(2026, 11, 16); }
        var rig2 = NewRig(rules: [("curriculum-ba.json", MiniFile(tweak: Reviewed))]);
        await rig2.Seeder.SeedAsync();
        Assert.True(Version(rig2.Db, "工商管理學系", 115).RulesConfirmed);
        rig2.WriteRule("curriculum-ba.json", MiniFile(tweak: v => { Reviewed(v); OnlyRequired(v); }));
        await rig2.Seeder.SeedAsync();
        Assert.Equal(Completeness.Full, Version(rig2.Db, "工商管理學系", 115).Completeness);
    }

    [Fact]
    public async Task 沒有規則檔的新建版本一律是Full_醫學系不再寫死RequiredOnly()
    {
        var rig = NewRig();
        await rig.Seeder.SeedAsync();
        Assert.NotEmpty(rig.Db.CurriculumVersions.Where(v => v.Department == "醫學系"));
        Assert.DoesNotContain(rig.Db.CurriculumVersions, v => v.Completeness == Completeness.RequiredOnly);
    }

    [Fact]
    public async Task 學程條件寫在總學分類別_版本頂端註明畢業總學分待確認()
    {
        const string reason = "畢業前須至少完成本系學程之一，系統未檢核";
        var rig = NewRig(rules: [("curriculum-ba.json", MiniFile(tweak: v =>
        {
            var total = v.CreditRequirements.Single(c => c.Category == "total");
            total.RuleConfirmed = false; total.PendingReason = reason;
        }))]);
        await rig.Seeder.SeedAsync();

        var s = new Student { Id = "s1", UserName = "B1", Department = "工商管理學系", Program = "學士班", AdmissionYear = 115, DeptCode = "01" };
        var a = await new SAFinal.Server.Services.CurriculumResolver(rig.Db).ResolveAsync(s);
        Assert.Equal("ok", a.State);
        Assert.Contains(a.Notes, n => n == "畢業總學分待確認：" + reason);
    }

    #endregion

    #region 規則內容指紋（change curriculum-rule-hash-skip）

    private static CurriculumRuleFile TwoYears(Action<CurriculumRuleVersion>? tweak114 = null) => new()
    {
        Department = "工商管理學系",
        Versions = [MiniFile(year: 114, tweak: tweak114).Versions[0], MiniFile(year: 115).Versions[0]],
    };

    [Fact]
    public async Task 規則檔沒有變動_重跑時未核對版本略過_規則列Id不變並記錄內容未變()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile()));
        await rig.Seeder.SeedAsync();
        var ba = Version(rig.Db, "工商管理學系", 115);
        Assert.NotNull(ba.RulesContentHash);
        var before = Signature(rig.Db, ba.Id);
        var counts = Counts(rig.Db);

        rig.Log.Entries.Clear();
        await rig.Seeder.SeedAsync();

        Assert.Equal(before, Signature(rig.Db, ba.Id));   // Id 都沒變＝沒有刪除重建
        Assert.Equal(counts, Counts(rig.Db));
        Assert.Contains(rig.Log.Entries, e => e.Text.Contains("工商管理學系 115") && e.Text.Contains("規則內容未變"));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Text.Contains("規則：工商管理學系") && e.Text.Contains("匯入完成"));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task 只改同檔另一個版本_只有被改的版本重建()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", TwoYears()));
        await rig.Seeder.SeedAsync();
        var v114 = Version(rig.Db, "工商管理學系", 114);
        var v115 = Version(rig.Db, "工商管理學系", 115);
        var sig114 = Signature(rig.Db, v114.Id);
        var sig115 = Signature(rig.Db, v115.Id);

        rig.WriteRule("curriculum-ba.json", TwoYears(v => v.CreditRequirements.Single(c => c.Category == "dept_elective").Notes = "114 修正"));
        await rig.Seeder.SeedAsync();

        Assert.NotEqual(sig114, Signature(rig.Db, v114.Id));
        Assert.Equal("114 修正", rig.Db.CreditRequirements.Single(r => r.CurriculumVersionId == v114.Id && r.Category == "dept_elective").Notes);
        Assert.Equal(sig115, Signature(rig.Db, v115.Id));
    }

    [Fact]
    public async Task 學院共構課程改變_同學院未核對版本重建_開課單位改為學院()
    {
        var ba = MiniFile(tweak: v => v.Electives = [new() { Name = "共構課丙", Credits = 2, Domain = "測試領域" }]);
        var rig = NewRig(rules: [("curriculum-ba.json", ba), ("curriculum-im.json", MiniFile("資訊管理學系"))]);
        await rig.Seeder.SeedAsync();
        Course RuleCourse() => rig.Db.CourseCreditRules
            .Where(r => r.CreditRequirement.CurriculumVersion.Department == "工商管理學系" && r.Course.Name == "共構課丙")
            .Select(r => r.Course).Single();
        Assert.Equal("工商管理學系", RuleCourse().OfferingUnit);
        var baHash = Version(rig.Db, "工商管理學系", 115).RulesContentHash;

        // 只改資管的規則檔：把共構課丙列為學院共構選修；工商的規則檔不動
        rig.WriteRule("curriculum-im.json", MiniFile("資訊管理學系", tweak: v => v.CollegeElectives = [new() { Name = "共構課丙", Credits = 2 }]));
        await rig.Seeder.SeedAsync();

        Assert.NotEqual(baHash, Version(rig.Db, "工商管理學系", 115).RulesContentHash);
        Assert.Equal("管理學院", RuleCourse().OfferingUnit);
    }

    [Fact]
    public async Task 指紋清為null或載入邏輯版本不同_未核對版本重建()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile()));
        await rig.Seeder.SeedAsync();
        var ba = Version(rig.Db, "工商管理學系", 115);
        var before = Signature(rig.Db, ba.Id);

        // 模擬載入邏輯改版：資料庫裡的指紋與現在算出的不同（null 或舊版本號算出的值）
        ba.RulesContentHash = null;
        await rig.Db.SaveChangesAsync();
        await rig.Seeder.SeedAsync();

        Assert.NotEqual(before, Signature(rig.Db, ba.Id));
        Assert.NotNull(Version(rig.Db, "工商管理學系", 115).RulesContentHash);
    }

    [Fact]
    public async Task 指紋不受規則檔排版影響()
    {
        var rig = NewRig(rules: ("curriculum-ba.json", MiniFile()));
        await rig.Seeder.SeedAsync();
        var ba = Version(rig.Db, "工商管理學系", 115);
        var before = Signature(rig.Db, ba.Id);

        // 同樣內容改用縮排格式寫入
        var indented = new JsonSerializerOptions(CurriculumRuleFile.JsonOptions) { WriteIndented = true };
        File.WriteAllText(Path.Combine(rig.SeedDir, "curriculum-ba.json"), JsonSerializer.Serialize(MiniFile(), indented) + "\n\n");
        await rig.Seeder.SeedAsync();

        Assert.Equal(before, Signature(rig.Db, ba.Id));
    }

    #endregion

    private static Dictionary<string, int> Counts(SAFinalContext db) => new()
    {
        ["StudentIdDeptCodes"] = db.StudentIdDeptCodes.Count(),
        ["CurriculumVersions"] = db.CurriculumVersions.Count(),
        ["CurriculumAssignments"] = db.CurriculumAssignments.Count(),
        ["CreditRequirements"] = db.CreditRequirements.Count(),
        ["RequiredCourseRequirements"] = db.RequiredCourseRequirements.Count(),
        ["CourseCreditRules"] = db.CourseCreditRules.Count(),
        ["CourseSubstitutionRules"] = db.CourseSubstitutionRules.Count(),
        ["Courses"] = db.Courses.Count(),
        ["Users"] = db.Users.Count(),
        ["Enrollments"] = db.Enrollments.Count(),
    };
}
