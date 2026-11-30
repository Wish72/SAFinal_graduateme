using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using Xunit;

namespace SAFinal.Tests;

/// <summary>
/// FR-02 基本資料：驗證規則從 ProfileController 搬到 AccountService.UpdateProfileAsync（對應類別圖 Student.updateProfile）。
/// 用 EF Core InMemory 跑真實的 Service 與 UserManager，不經過 HTTP。
/// </summary>
public class ProfileServiceTests
{
    private sealed class NoMail : IEmailSender
    {
        public Task SendAsync(string to, string subject, string body, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class TestEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SAFinal.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static (AccountService Accounts, SAFinalContext Db, Student Student) Create()
    {
        var db = new SAFinalContext(new DbContextOptionsBuilder<SAFinalContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.StudentIdDeptCodes.Add(new StudentIdDeptCode { Code = "44", Department = "資訊管理學系", College = "管理學院" });
        db.CurriculumVersions.AddRange(
            new CurriculumVersion { Department = "資訊管理學系", Program = "學士班", Track = "甲組" },
            new CurriculumVersion { Department = "資訊管理學系", Program = "學士班", Track = "乙組" });
        var student = new Student { Id = "s1", UserName = "B1144001", Department = "資訊管理學系", Program = "學士班", AdmissionYear = 114, DeptCode = "44" };
        db.Users.Add(student);
        db.SaveChanges();

        var users = new UserManager<Student>(new UserStore<Student>(db), Options.Create(new IdentityOptions()),
            new PasswordHasher<Student>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            null!, NullLogger<UserManager<Student>>.Instance);
        var accounts = new AccountService(db, users, new NoMail(), TimeProvider.System,
            Options.Create(new AuthOptions()), new TestEnv(), NullLogger<AccountService>.Instance);
        return (accounts, db, student);
    }

    [Fact]
    public async Task 合法資料_儲存到學生()
    {
        var (accounts, db, s) = Create();
        await accounts.UpdateProfileAsync(s, new ProfileRequest(" 王小明 ", "資訊管理學系", null, null, "乙組", 113));

        var saved = await db.Users.AsNoTracking().SingleAsync(u => u.Id == "s1");
        Assert.Equal("王小明", saved.Name);
        Assert.Equal("學士班", saved.Program);
        Assert.Equal("乙組", saved.Track);
        Assert.Null(saved.StudyMode);   // 該系沒有修讀方式：忽略
        Assert.Equal(113, saved.AdmissionYear);
    }

    [Fact]
    public async Task 不合法欄位_回400並標出欄位_資料不變()
    {
        var (accounts, db, s) = Create();
        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            accounts.UpdateProfileAsync(s, new ProfileRequest(new string('名', 41), "資訊管理學系", "學士班", null, "丙組", 99)));

        Assert.Equal(400, ex.Status);
        Assert.NotNull(ex.Errors);
        Assert.Equal(["admissionYear", "name", "track"], ex.Errors!.Keys.Order().ToArray());
        var saved = await db.Users.AsNoTracking().SingleAsync(u => u.Id == "s1");
        Assert.Equal(114, saved.AdmissionYear);
        Assert.Null(saved.Track);
    }

    [Fact]
    public async Task 不存在的系所_回400()
    {
        var (accounts, _, s) = Create();
        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            accounts.UpdateProfileAsync(s, new ProfileRequest(null, "不存在學系", null, null, null, 113)));
        Assert.Contains("department", ex.Errors!.Keys);
    }
}
