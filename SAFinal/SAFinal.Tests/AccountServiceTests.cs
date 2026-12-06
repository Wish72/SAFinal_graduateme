using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>
/// student-account／student-profile（change revise-account-registration-and-profile）：
/// 學號預覽、註冊欄位、信箱登入、信箱驗證開關、入學年度與年級範圍。InMemory 跑真實的 AccountService 與 UserManager。
/// </summary>
public class AccountServiceTests
{
    private const string Pw = "Passw0rd!";

    private sealed class RecordingMail : IEmailSender
    {
        public List<(string To, string Body)> Sent { get; } = [];
        public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
        {
            Sent.Add((to, body));
            return Task.CompletedTask;
        }
    }

    private sealed class TestEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SAFinal.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed record Rig(AccountService Accounts, SAFinalContext Db, RecordingMail Mail, FakeTime Clock);

    /// <summary>2026-12-05（115 學年度）。</summary>
    private static Rig Create(bool requireVerification = false, DateTimeOffset? now = null)
    {
        var db = new SAFinalContext(new DbContextOptionsBuilder<SAFinalContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.StudentIdDeptCodes.AddRange(
            new StudentIdDeptCode { Code = "44", Department = "資訊管理學系", College = "管理學院" },
            new StudentIdDeptCode { Code = "29", Department = "資訊工程學系", College = "工學院" },
            new StudentIdDeptCode { Code = "04", Department = "護理學系", College = "醫學院" },
            new StudentIdDeptCode { Code = "031", Department = "醫學檢驗生物技術學系", College = "醫學院" },
            new StudentIdDeptCode { Code = "032", Department = "醫學影像暨放射科學系", College = "醫學院" });
        db.CurriculumVersions.AddRange(
            new CurriculumVersion { Department = "護理學系", Program = "學士班" },
            new CurriculumVersion { Department = "護理學系", Program = "學士後" });
        db.SaveChanges();

        var identity = new IdentityOptions();
        var users = new UserManager<Student>(new UserStore<Student>(db), Options.Create(identity),
            new PasswordHasher<Student>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            null!, NullLogger<UserManager<Student>>.Instance);
        users.RegisterTokenProvider(TokenOptions.DefaultProvider, new EmailTokenProvider<Student>());
        var mail = new RecordingMail();
        var clock = new FakeTime(now ?? new DateTimeOffset(2026, 12, 5, 4, 0, 0, TimeSpan.Zero));
        var accounts = new AccountService(db, users, mail, clock,
            Options.Create(new AuthOptions { RequireEmailVerification = requireVerification }), new TestEnv(), NullLogger<AccountService>.Instance);
        return new Rig(accounts, db, mail, clock);
    }

    private static RegisterInput Input(string no = "B1244001", string? name = "王小明", string? dept = "資訊管理學系",
        string? program = null, int? year = 112, int? grade = 4, string? pw = Pw) =>
        new(name, no, dept, program, year, grade, pw);

    private static async Task<ServiceException> Fails(Func<Task> act) => await Assert.ThrowsAsync<ServiceException>(act);

    // ── 學年度 ─────────────────────────────────────────────

    [Theory]
    [InlineData(2026, 7, 31, 114)]
    [InlineData(2026, 8, 1, 115)]
    [InlineData(2026, 12, 5, 115)]
    [InlineData(2027, 1, 10, 115)]
    public void 目前學年度_8月1日換年(int y, int m, int d, int expected)
    {
        // 台灣時間當天中午，避開時區邊界
        var clock = new FakeTime(new DateTimeOffset(y, m, d, 12, 0, 0, TimeSpan.FromHours(8)));
        Assert.Equal(expected, AcademicYear.Current(clock));
    }

    [Fact]
    public void 入學年度選項_107到目前學年度()
    {
        var o = Create().Accounts.GetAdmissionOptions();
        Assert.Equal((115, 107, 115, 1, 7), (o.CurrentYear, o.MinYear, o.MaxYear, o.MinGrade, o.MaxGrade));
    }

    // ── 學號預覽（T-18） ───────────────────────────────────

    [Fact]
    public async Task 預覽_合法學號帶入學系年度與帳號()
    {
        var p = await Create().Accounts.PreviewStudentNoAsync(" b1244001 ");
        Assert.Equal(("B1244001", "B1244001@cgu.edu.tw", "資訊管理學系", "學士班", 112), (p.StudentNo, p.Email, p.Department, p.Program, p.AdmissionYear));
    }

    [Fact]
    public async Task 預覽_03開頭看第6碼()
    {
        var p = await Create().Accounts.PreviewStudentNoAsync("B1303202");
        Assert.Equal("醫學影像暨放射科學系", p.Department);
    }

    [Theory]
    [InlineData("B1303301")]
    [InlineData("M1244001")]
    [InlineData("B124400")]
    public async Task 預覽_不合法學號回400(string no)
    {
        var ex = await Fails(() => Create().Accounts.PreviewStudentNoAsync(no));
        Assert.Equal(400, ex.Status);
        Assert.Equal("請輸入長庚大學部學號", ex.Errors!["studentNo"]);
    }

    // ── 註冊 ───────────────────────────────────────────────

    [Fact]
    public async Task 註冊_預設不驗證_帳號立即啟用且不寄信()
    {
        var rig = Create();
        var r = await rig.Accounts.RegisterAsync(Input());

        Assert.False(r.VerificationRequired);
        Assert.Null(r.DevVerifyUrl);
        Assert.Empty(rig.Mail.Sent);
        var s = await rig.Db.Users.AsNoTracking().SingleAsync();
        Assert.True(s.EmailConfirmed);
        Assert.Null(s.VerificationDeadline);
        Assert.Equal(("B1244001", "B1244001@cgu.edu.tw", "王小明", "資訊管理學系", "學士班", 112, 4),
            (s.UserName, s.Email, s.Name, s.Department, s.Program, s.AdmissionYear, s.Grade));
    }

    [Fact]
    public async Task 註冊_欄位錯誤分別標出_不建立帳號()
    {
        var rig = Create();
        var ex = await Fails(() => rig.Accounts.RegisterAsync(Input(no: "M1244001", name: " ", dept: null, year: 106, grade: 8, pw: "short")));
        Assert.Equal(400, ex.Status);
        Assert.Equal(["admissionYear", "department", "grade", "name", "password", "studentNo"], ex.Errors!.Keys.Order().ToArray());
        Assert.Empty(rig.Db.Users);
    }

    [Theory]
    [InlineData(106)]
    [InlineData(116)]
    public async Task 註冊_年度超出範圍被拒(int year)
    {
        var ex = await Fails(() => Create().Accounts.RegisterAsync(Input(year: year)));
        Assert.Contains("admissionYear", ex.Errors!.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task 註冊_年級超出範圍被拒(int grade)
    {
        var ex = await Fails(() => Create().Accounts.RegisterAsync(Input(grade: grade)));
        Assert.Contains("grade", ex.Errors!.Keys);
    }

    [Fact]
    public async Task 註冊_姓名超過40字被拒()
    {
        var ex = await Fails(() => Create().Accounts.RegisterAsync(Input(name: new string('名', 41))));
        Assert.Contains("name", ex.Errors!.Keys);
    }

    [Fact]
    public async Task 註冊時改學系_存成轉系()
    {
        var rig = Create();
        await rig.Accounts.RegisterAsync(Input(dept: "資訊工程學系"));
        var s = await rig.Db.Users.AsNoTracking().SingleAsync();
        var me = await rig.Accounts.BuildMeAsync(s);
        Assert.Equal(("資訊工程學系", "資訊管理學系", true), (me.Department, me.DeptFromStudentNo, me.Transferred));
    }

    [Fact]
    public async Task 註冊選學士後護理_存成護理學系加學士後()
    {
        var rig = Create();
        await rig.Accounts.RegisterAsync(Input(no: "B1204001", dept: "護理學系", program: "學士後"));
        var s = await rig.Db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(("護理學系", "學士後"), (s.Department, s.Program));
    }

    [Fact]
    public async Task 註冊_學系沒有該學制被拒()
    {
        var ex = await Fails(() => Create().Accounts.RegisterAsync(Input(program: "學士後")));
        Assert.Contains("department", ex.Errors!.Keys);
    }

    [Fact]
    public async Task 註冊_重複學號回409()
    {
        var rig = Create();
        await rig.Accounts.RegisterAsync(Input());
        var ex = await Fails(() => rig.Accounts.RegisterAsync(Input(name: "別人")));
        Assert.Equal(409, ex.Status);
        Assert.Equal("王小明", (await rig.Db.Users.AsNoTracking().SingleAsync()).Name);
    }

    // ── 登入（T-11） ───────────────────────────────────────

    [Fact]
    public async Task 登入_信箱不分大小寫()
    {
        var rig = Create();
        await rig.Accounts.RegisterAsync(Input());
        var s = await rig.Accounts.AuthenticateAsync(" b1244001@CGU.edu.tw ", Pw);
        Assert.Equal("B1244001", s.UserName);
    }

    [Theory]
    [InlineData("B1244001", Pw)]                 // 只輸入學號
    [InlineData("B1244001@gmail.com", Pw)]       // 錯誤網域
    [InlineData("B1244001@cgu.edu.tw", "wrong-password")]
    [InlineData("B1244009@cgu.edu.tw", Pw)]      // 帳號不存在
    [InlineData("", Pw)]
    public async Task 登入失敗_一律回401帳號或密碼錯誤(string email, string pw)
    {
        var rig = Create();
        await rig.Accounts.RegisterAsync(Input());
        var ex = await Fails(() => rig.Accounts.AuthenticateAsync(email, pw));
        Assert.Equal(401, ex.Status);
        Assert.Equal("帳號或密碼錯誤", ex.Message);
    }

    // ── 信箱驗證開啟時（T-19） ─────────────────────────────

    [Fact]
    public async Task 開啟驗證_註冊後待驗證並寄信_未驗證登入回403()
    {
        var rig = Create(requireVerification: true);
        var r = await rig.Accounts.RegisterAsync(Input());

        Assert.True(r.VerificationRequired);
        Assert.NotNull(r.DevVerifyUrl);
        Assert.Single(rig.Mail.Sent);
        Assert.Equal("B1244001@cgu.edu.tw", rig.Mail.Sent[0].To);
        var ex = await Fails(() => rig.Accounts.AuthenticateAsync("B1244001@cgu.edu.tw", Pw));
        Assert.Equal((403, "unverified"), (ex.Status, ex.Code));
    }

    [Fact]
    public async Task 開啟驗證_點連結後可登入_連結重複使用失效()
    {
        var rig = Create(requireVerification: true);
        var r = await rig.Accounts.RegisterAsync(Input());
        var q = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(r.DevVerifyUrl!).Query);

        await rig.Accounts.VerifyAsync(q["userId"], q["token"]);
        Assert.Equal("B1244001", (await rig.Accounts.AuthenticateAsync("B1244001@cgu.edu.tw", Pw)).UserName);
        var ex = await Fails(() => rig.Accounts.VerifyAsync(q["userId"], q["token"]));
        Assert.Equal("連結已失效", ex.Message);
    }

    [Fact]
    public async Task 開啟驗證_逾期後可重新註冊()
    {
        var rig = Create(requireVerification: true);
        await rig.Accounts.RegisterAsync(Input(no: "B1244003"));
        rig.Clock.Advance(TimeSpan.FromHours(25));

        var r = await rig.Accounts.RegisterAsync(Input(no: "B1244003", name: "重新註冊"));
        Assert.True(r.VerificationRequired);
        Assert.Equal("重新註冊", (await rig.Db.Users.AsNoTracking().SingleAsync()).Name);
        Assert.Equal(2, rig.Mail.Sent.Count);
    }

    [Fact]
    public async Task 開啟驗證_以信箱重寄()
    {
        var rig = Create(requireVerification: true);
        await rig.Accounts.RegisterAsync(Input());
        var r = await rig.Accounts.ResendAsync("b1244001@cgu.edu.tw");
        Assert.NotNull(r.DevVerifyUrl);
        Assert.Equal(2, rig.Mail.Sent.Count);
    }

    [Fact]
    public async Task 預設不驗證_重寄不寄信()
    {
        var rig = Create();
        await rig.Accounts.RegisterAsync(Input());
        var r = await rig.Accounts.ResendAsync("B1244001@cgu.edu.tw");
        Assert.Null(r.DevVerifyUrl);
        Assert.Empty(rig.Mail.Sent);
    }

    [Fact]
    public async Task 預設不驗證_清除排程不執行()
    {
        // 服務容器內沒有資料庫：若排程有去查資料庫就會拋例外
        var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var cleanup = new PendingAccountCleanupService(scopes, TimeProvider.System,
            Options.Create(new AuthOptions()), NullLogger<PendingAccountCleanupService>.Instance);
        Assert.Equal(0, await cleanup.CleanupOnceAsync());
    }
}
