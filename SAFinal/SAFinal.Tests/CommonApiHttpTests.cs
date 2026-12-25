using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SAFinal.Server.Controllers;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Progress;
using Xunit;

namespace SAFinal.Tests;

/// <summary>
/// HTTP 層測試（任務 4.1～4.4）：用 TestServer 掛上真正的 Controller 與 Service（EF InMemory、以 X-Test-User 標頭模擬登入），
/// 驗證路由、JSON 綁定（列舉字串、detail 物件）、狀態碼、錯誤格式與回應形狀；ARCHITECTURE 第 4 節的範例以這裡的實際回應為準。
/// </summary>
public class CommonApiHttpTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _http = null!;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e) : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var id)) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "B" + id)], "Test");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
        }
    }

    public async Task InitializeAsync()
    {
        var b = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory, EnvironmentName = "Testing" });
        b.WebHost.UseTestServer();
        var dbName = Guid.NewGuid().ToString();
        b.Services.AddControllers(o => o.Filters.Add<ApiExceptionFilter>())
            .AddApplicationPart(typeof(CommonController).Assembly)
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
                new BadRequestObjectResult(new ApiError(Msg.T("資料格式不正確", "The request data is not in the correct format."))));
        b.Services.AddDbContext<SAFinalContext>(o => o.UseInMemoryDatabase(dbName));
        b.Services.AddIdentityCore<Student>().AddEntityFrameworkStores<SAFinalContext>();
        b.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuth>("Test", _ => { });
        b.Services.AddAuthorization();
        b.Services.AddSingleton(TimeProvider.System);
        b.Services.AddSingleton(new CommonRulesProvider(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "common-rules.json")));
        b.Services.AddScoped<CurriculumResolver>();
        b.Services.AddScoped<EnrollmentService>();
        b.Services.AddScoped<CommonService>();
        b.Services.AddScoped<ProgressService>();
        b.Services.AddScoped<CurriculumCourseService>();

        _app = b.Build();
        _app.UseRequestLocalization(Msg.RequestLocalizationOptions());
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        // 測試資料：資管 113 與 114 兩位學生、一位資工 114；資管 113、114 的科目表版本（學分要求取自 curriculum-im.json）
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SAFinalContext>();
            db.StudentIdDeptCodes.AddRange(
                new StudentIdDeptCode { Code = "44", Department = "資訊管理學系", College = "管理學院" },
                new StudentIdDeptCode { Code = "29", Department = "資訊工程學系", College = "工學院" });
            foreach (var (id, year, dept, code) in new[] { ("s113", 113, "資訊管理學系", "44"), ("s114", 114, "資訊管理學系", "44"), ("other", 113, "資訊管理學系", "44") })
                db.Users.Add(new Student { Id = id, UserName = "B" + id, Department = dept, Program = "學士班", AdmissionYear = year, DeptCode = code });
            foreach (var y in new[] { 113, 114 })
            {
                var set = Support.ImRuleSet.Load(y);
                var v = new CurriculumVersion { Department = "資訊管理學系", College = "管理學院", Program = "學士班", DocumentYear = y, SourceFile = "t", RulesConfirmed = true };
                foreach (var c in set.Rules.CreditRequirements)
                    v.CreditRequirements.Add(new CreditRequirement { Category = c.Category, Name = c.Name, MinCredits = c.MinCredits, InDeptMinCredits = c.InDeptMinCredits, OtherDeptCap = c.OtherDeptCap, Notes = c.Notes, RuleConfirmed = c.RuleConfirmed });
                db.CurriculumVersions.Add(v);
                db.CurriculumAssignments.Add(new CurriculumAssignment { Department = "資訊管理學系", Program = "學士班", AdmissionYear = y, CurriculumVersion = v });
            }
            await db.SaveChangesAsync();
        }
        await _app.StartAsync();
        _http = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _app.DisposeAsync();
    }

    private HttpRequestMessage Req(HttpMethod m, string url, string? user, object? body = null, string? lang = null)
    {
        var r = new HttpRequestMessage(m, url);
        if (user is not null) r.Headers.Add("X-Test-User", user);
        if (lang is not null) r.Headers.AcceptLanguage.ParseAdd(lang);
        if (body is not null) r.Content = JsonContent.Create(body, options: Web);
        return r;
    }

    private async Task<(HttpStatusCode Status, JsonElement Json)> Call(HttpMethod m, string url, string? user, object? body = null, string? lang = null)
    {
        using var res = await _http.SendAsync(Req(m, url, user, body, lang));
        var text = await res.Content.ReadAsStringAsync();
        return (res.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    private static string[] Keys(JsonElement e) => e.EnumerateObject().Select(p => p.Name).ToArray();

    [Fact]
    public async Task 抵免結果端點_未登入401_他人403_不可登錄400_成功200回傳更新後的紀錄()
    {
        int record, inProgress, target;
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SAFinalContext>();
            var version = db.CurriculumVersions.Include(v => v.CreditRequirements).Single(v => v.DocumentYear == 113);
            var oldCourse = new Course { Name = "原系的課", Credits = 4, OfferingUnit = "資訊工程學系" };
            var newCourse = new Course { Name = "新系的課", Credits = 3, OfferingUnit = "資訊管理學系" };
            db.CourseCreditRules.Add(new CourseCreditRule { CreditRequirement = version.CreditRequirements.Single(r => r.Category == CreditCategories.DeptRequired), Course = newCourse });
            var passed = new Enrollment { StudentId = "s113", Course = oldCourse, Term = "113-1", Status = CourseStatus.Passed };
            var taking = new Enrollment { StudentId = "s113", Course = oldCourse, Term = "113-2", Status = CourseStatus.InProgress };
            db.Enrollments.AddRange(passed, taking);
            await db.SaveChangesAsync();
            (record, inProgress, target) = (passed.Id, taking.Id, newCourse.Id);
        }
        var url = $"/api/enrollments/{record}/credit-transfer";
        var body = new { outcome = "Course", targetCourseId = target };

        Assert.Equal(HttpStatusCode.Unauthorized, (await Call(HttpMethod.Put, url, null, body)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Call(HttpMethod.Delete, url, null)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Call(HttpMethod.Put, url, "other", body)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Call(HttpMethod.Delete, url, "other")).Status);

        var rejected = await Call(HttpMethod.Put, $"/api/enrollments/{inProgress}/credit-transfer", "s113", body);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.Status);
        Assert.Equal("not_transferable", rejected.Json.GetProperty("code").GetString());

        var saved = await Call(HttpMethod.Put, url, "s113", body);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.True(saved.Json.GetProperty("canTransfer").GetBoolean());
        Assert.Equal(CreditCategories.DeptRequired, saved.Json.GetProperty("category").GetString());
        var transfer = saved.Json.GetProperty("creditTransfer");
        Assert.Equal(["outcome", "targetCourseId", "targetCourseName", "targetCourseNameEn", "targetCategoryName", "applies"], Keys(transfer));
        Assert.Equal(("Course", target, "新系的課", true),
            (transfer.GetProperty("outcome").GetString(), transfer.GetProperty("targetCourseId").GetInt32(), transfer.GetProperty("targetCourseName").GetString(), transfer.GetProperty("applies").GetBoolean()));

        var cleared = await Call(HttpMethod.Delete, url, "s113");
        Assert.Equal(HttpStatusCode.OK, cleared.Status);
        Assert.Equal(JsonValueKind.Null, cleared.Json.GetProperty("creditTransfer").ValueKind);
    }

    [Fact]
    public async Task 未登入一律401()
    {
        foreach (var url in new[] { "/api/common", "/api/progress", "/api/enrollments" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await Call(HttpMethod.Get, url, null)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Call(HttpMethod.Put, "/api/common/items/pe_1", null, new { status = "Passed" })).Status);
    }

    [Fact]
    public async Task GET_curriculum_courses_department_本系視同省略_沒有版本回空陣列_不存在回400_未登入401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Call(HttpMethod.Get, "/api/curriculum/courses?department=資訊工程學系", null)).Status);

        var (own, ownJson) = await Call(HttpMethod.Get, "/api/curriculum/courses", "s113");
        var (same, sameJson) = await Call(HttpMethod.Get, "/api/curriculum/courses?department=資訊管理學系", "s113");
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (own, same));
        Assert.Equal(ownJson.GetRawText(), sameJson.GetRawText());

        // 資工系在測試資料沒有科目表版本：200 []
        var (none, noneJson) = await Call(HttpMethod.Get, "/api/curriculum/courses?department=資訊工程學系", "s113");
        Assert.Equal(HttpStatusCode.OK, none);
        Assert.Equal(JsonValueKind.Array, noneJson.ValueKind);
        Assert.Equal(0, noneJson.GetArrayLength());

        var (bad, badJson) = await Call(HttpMethod.Get, "/api/curriculum/courses?department=不存在學系", "s113");
        Assert.Equal(HttpStatusCode.BadRequest, bad);
        Assert.Equal("找不到這個系所", badJson.GetProperty("errors").GetProperty("department").GetString());
    }

    [Fact]
    public async Task 舊的門檻端點已移除()
    {
        foreach (var url in new[] { "/api/thresholds/requirements", "/api/threshold-records" })
            Assert.Equal(HttpStatusCode.NotFound, (await Call(HttpMethod.Get, url, "s113")).Status);
    }

    [Fact]
    public async Task GET_common_回應形狀()
    {
        var (status, j) = await Call(HttpMethod.Get, "/api/common", "s114");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(["ruleSet", "student", "generalEd", "catalog", "courses", "items", "physicalEd", "shengeng", "englishTest", "thresholds"], Keys(j));
        Assert.Equal(["key", "name", "admissionYearFrom", "admissionYearTo", "source"], Keys(j.GetProperty("ruleSet")));
        Assert.Equal(["document", "version", "url", "retrievedOn", "applies", "providedBy"], Keys(j.GetProperty("ruleSet").GetProperty("source")));
        Assert.Equal(["department", "college", "admissionYear"], Keys(j.GetProperty("student")));
        Assert.Equal(["ruleSetKey", "groups", "required", "confirmed", "inProgress", "pending", "allDone"], Keys(j.GetProperty("generalEd")));
        var groups = j.GetProperty("generalEd").GetProperty("groups");
        Assert.Equal(["holistic", "english", "core", "diverse"], groups.EnumerateArray().Select(g => g.GetProperty("key").GetString()).ToArray());
        Assert.Equal(["key", "name", "required", "confirmed", "inProgress", "pending", "state", "notes", "domains", "minDomains", "domainCount", "domainMinCourses",
            "frameworkRequired", "frameworkConfirmed", "waiver", "courses"], Keys(groups[0]));
        Assert.Equal(["key", "group", "domain", "domainEn", "name", "credits", "selectable", "excludedReason", "recordId"], Keys(j.GetProperty("catalog")[0]));
        Assert.Equal(["name", "nameEn", "required", "counted", "total", "inProgress", "courseCount", "done", "note"], Keys(j.GetProperty("generalEd").GetProperty("groups")[2].GetProperty("domains")[0]));
        Assert.Equal(["key", "name", "credits", "status"], Keys(j.GetProperty("generalEd").GetProperty("groups")[1].GetProperty("courses")[0]));
        Assert.Equal(["key", "name"], Keys(j.GetProperty("physicalEd").GetProperty("semesters")[0]));
        Assert.Equal("score", j.GetProperty("shengeng").GetProperty("mode").GetString());
        Assert.Equal(["key", "type", "name", "min", "unit", "article", "parts", "groups"], Keys(j.GetProperty("englishTest").GetProperty("methods")[0]));
        Assert.Equal(["key", "name", "state", "basis", "detail", "shortfall", "unit", "items"], Keys(j.GetProperty("thresholds")[0]));
        Assert.Equal(["name", "current", "target", "unit", "state", "note"], Keys(j.GetProperty("thresholds")[0].GetProperty("items")[0]));
    }

    [Fact]
    public async Task T09_負值被拒_儲存_修改_清除_經HTTP()
    {
        var (s1, e1) = await Call(HttpMethod.Put, "/api/common/items/shengeng_hours", "s113", new { detail = new { service = -3 } });
        Assert.Equal(HttpStatusCode.BadRequest, s1);
        Assert.Equal("數值需為 0 以上", e1.GetProperty("message").GetString());
        Assert.Equal("數值需為 0 以上", e1.GetProperty("errors").GetProperty("detail.service").GetString());

        var (s2, i2) = await Call(HttpMethod.Put, "/api/common/items/shengeng_hours", "s113", new { detail = new { service = 3 } });
        Assert.Equal(HttpStatusCode.OK, s2);
        Assert.Equal(["key", "status", "value", "detail", "updatedAt"], Keys(i2));
        Assert.Equal(3, i2.GetProperty("detail").GetProperty("service").GetInt32());
        await Call(HttpMethod.Put, "/api/common/items/shengeng_hours", "s113", new { detail = new { service = 5 } });
        var (_, g) = await Call(HttpMethod.Get, "/api/common", "s113");
        Assert.Equal(5, g.GetProperty("items").EnumerateArray().Single().GetProperty("detail").GetProperty("service").GetInt32());

        var (s3, _) = await Call(HttpMethod.Delete, "/api/common/items/shengeng_hours", "s113");
        Assert.Equal(HttpStatusCode.NoContent, s3);
        Assert.Empty((await Call(HttpMethod.Get, "/api/common", "s113")).Json.GetProperty("items").EnumerateArray());

        // 英文錯誤訊息
        var (_, en) = await Call(HttpMethod.Put, "/api/common/items/shengeng_hours", "s113", new { detail = new { service = -3 } }, "en");
        Assert.Equal("Value must be 0 or more", en.GetProperty("message").GetString());
    }

    [Fact]
    public async Task 勾選式項目與英檢_列舉與detail物件綁定()
    {
        var (s1, _) = await Call(HttpMethod.Put, "/api/common/items/english_a", "s113", new { status = "Passed" });
        Assert.Equal(HttpStatusCode.OK, s1);
        Assert.Equal(HttpStatusCode.BadRequest, (await Call(HttpMethod.Put, "/api/common/items/english_a", "s113", new { status = "Bogus" })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Call(HttpMethod.Put, "/api/common/items/english_a", "s113", new { status = "InProgress" })).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Call(HttpMethod.Put, "/api/common/items/nope", "s113", new { status = "Passed" })).Status);

        var (s2, _) = await Call(HttpMethod.Put, "/api/common/items/english_test", "s113", new { detail = new { method = "toeic", score = 650 } });
        Assert.Equal(HttpStatusCode.OK, s2);
        var (_, g) = await Call(HttpMethod.Get, "/api/common", "s113");
        var th = g.GetProperty("thresholds").EnumerateArray().Single(t => t.GetProperty("key").GetString() == "english_test");
        Assert.Equal("done", th.GetProperty("state").GetString());
    }

    [Fact]
    public async Task 通識課程_新增201_重複409_改狀態_刪除204_他人403_不存在404()
    {
        var (s1, c1) = await Call(HttpMethod.Post, "/api/common/courses", "s114", new { catalogKey = "core:公民與社會探究:法學緒論", status = "Passed" });
        Assert.Equal(HttpStatusCode.Created, s1);
        Assert.Equal(["id", "group", "domain", "domainEn", "catalogKey", "name", "credits", "status", "needsDomain", "updatedAt"], Keys(c1));
        var id = c1.GetProperty("id").GetInt32();

        var (s2, e2) = await Call(HttpMethod.Post, "/api/common/courses", "s114", new { catalogKey = "core:公民與社會探究:法學緒論", status = "Passed" });
        Assert.Equal(HttpStatusCode.Conflict, s2);
        Assert.Equal("這門課已經登錄", e2.GetProperty("message").GetString());

        var (s3, e3) = await Call(HttpMethod.Post, "/api/common/courses", "s114", new { group = "diverse", name = "海洋文學", credits = 2, status = "Passed" });
        Assert.Equal(HttpStatusCode.BadRequest, s3);
        Assert.Equal("請選擇領域", e3.GetProperty("errors").GetProperty("domain").GetString());

        var (s4, e4) = await Call(HttpMethod.Post, "/api/common/courses", "s114", new { catalogKey = "core:公民與社會探究:經濟學與現代社會", status = "Passed" });
        Assert.Equal(HttpStatusCode.BadRequest, s4);
        Assert.Equal("本系不得選修", e4.GetProperty("message").GetString());

        Assert.Equal(HttpStatusCode.Forbidden, (await Call(HttpMethod.Put, $"/api/common/courses/{id}", "other", new { status = "Waived" })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Call(HttpMethod.Delete, $"/api/common/courses/{id}", "other")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Call(HttpMethod.Delete, "/api/common/courses/9999", "other")).Status);

        var (s5, c5) = await Call(HttpMethod.Put, $"/api/common/courses/{id}", "s114", new { status = "Waived" });
        Assert.Equal(HttpStatusCode.OK, s5);
        Assert.Equal("Waived", c5.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await Call(HttpMethod.Delete, $"/api/common/courses/{id}", "s114")).Status);
        Assert.Empty((await Call(HttpMethod.Get, "/api/common", "s114")).Json.GetProperty("courses").EnumerateArray());
    }

    [Fact]
    public async Task 修課紀錄_自填課程固定他系選修_其他類別400_格式錯誤400()
    {
        var (s1, e1) = await Call(HttpMethod.Post, "/api/enrollments", "s113", new { custom = new { name = "自填", credits = 3, category = "GeneralEd" }, term = "113-1", status = "Passed" });
        Assert.Equal(HttpStatusCode.BadRequest, s1);
        Assert.Equal("自填課程只能是系選修或他系選修", e1.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Call(HttpMethod.Post, "/api/enrollments", "s113", new { custom = new { name = "自填", credits = 3, category = "Nope" }, term = "113-1", status = "Passed" })).Status);

        var (s2, e2) = await Call(HttpMethod.Post, "/api/enrollments", "s113", new { custom = new { name = "自填", credits = 3 }, term = "113-1", status = "Passed" });
        Assert.Equal(HttpStatusCode.Created, s2);
        Assert.Equal("OtherDept", e2.GetProperty("declaredCategory").GetString());
        Assert.Equal("other_dept", e2.GetProperty("category").GetString());
        Assert.False(e2.GetProperty("legacyCategory").GetBoolean());
        Assert.Equal(["id", "courseId", "courseName", "courseNameEn", "credits", "term", "status", "declaredCategory", "category", "categoryName", "updatedAt", "legacyCategory", "canTransfer", "creditTransfer", "selfReported"], Keys(e2));
    }

    [Fact]
    public async Task GET_progress_新欄位形狀_113與114()
    {
        await Call(HttpMethod.Put, "/api/common/items/english_a", "s113", new { status = "Passed" });
        await Call(HttpMethod.Put, "/api/common/items/pe_1", "s113", new { status = "Passed" });
        await Call(HttpMethod.Post, "/api/common/courses", "s113", new { group = "core", domain = "藝術與人文思維", name = "甲", credits = 3, status = "Passed" });

        var (s, p) = await Call(HttpMethod.Get, "/api/progress", "s113");
        Assert.Equal(HttpStatusCode.OK, s);
        Assert.Equal(["applicability", "credits", "required", "thresholds", "ruleVersion", "addOns"], Keys(p));
        Assert.Equal(["key", "name", "document", "version", "url", "retrievedOn", "applies"], Keys(p.GetProperty("ruleVersion")));
        Assert.Equal("ge-112", p.GetProperty("ruleVersion").GetProperty("key").GetString());
        var ge = p.GetProperty("credits").GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("key").GetString() == "general_ed");
        Assert.Equal(28, ge.GetProperty("required").GetInt32());
        Assert.Equal(5, ge.GetProperty("confirmed").GetInt32()); // 英文 2＋核心 3
        Assert.Equal(["key", "name", "required", "confirmed", "inProgress", "pending", "state", "notes"], Keys(ge.GetProperty("subItems")[0]));
        Assert.Equal(["english", "core", "diverse"], ge.GetProperty("subItems").EnumerateArray().Select(x => x.GetProperty("key").GetString()).ToArray());
        Assert.Empty(p.GetProperty("credits").GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("key").GetString() == "dept_required").GetProperty("subItems").EnumerateArray());
        Assert.Equal(["physical_ed", "shengeng", "english_test"], p.GetProperty("thresholds").EnumerateArray().Select(t => t.GetProperty("key").GetString()).ToArray());

        var (_, p114) = await Call(HttpMethod.Get, "/api/progress", "s114");
        Assert.Equal("ge-114", p114.GetProperty("ruleVersion").GetProperty("key").GetString());
        var ge114 = p114.GetProperty("credits").GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("key").GetString() == "general_ed");
        Assert.Equal(24, ge114.GetProperty("required").GetInt32());
        Assert.Equal([1, 6, 9, 8], ge114.GetProperty("subItems").EnumerateArray().Select(x => x.GetProperty("required").GetInt32()).ToArray());
    }

    [Fact]
    public async Task 個人資料隔離_GET只回自己的紀錄()
    {
        await Call(HttpMethod.Post, "/api/common/courses", "s113", new { group = "diverse", domain = "人文藝術", name = "甲", credits = 2, status = "Passed" });
        await Call(HttpMethod.Put, "/api/common/items/pe_1", "s113", new { status = "Passed" });
        var (_, other) = await Call(HttpMethod.Get, "/api/common", "other");
        Assert.Empty(other.GetProperty("courses").EnumerateArray());
        Assert.Empty(other.GetProperty("items").EnumerateArray());
    }
}
