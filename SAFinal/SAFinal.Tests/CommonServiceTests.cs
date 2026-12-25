using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 全校共同 API 的服務層測試（任務 4.1～4.3）：用 EF Core InMemory 資料庫跑真實的 Service，
/// 驗證請求驗證、訊息、個人資料隔離（QR-02）、修課紀錄自填類別，以及 GET /api/progress 的新欄位。
/// 專案沒有 WebApplicationFactory 基礎（見 LocalizationTests），所以不經過 HTTP；Controller 只是轉呼叫與狀態碼。
/// </summary>
public class CommonServiceTests
{
    private const string Art = "藝術與人文思維", Civ = "公民與社會探究", Hum = "人文藝術", Soc = "社會科學";

    private static readonly JsonSerializerOptions ApiJson = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed class Env
    {
        public SAFinalContext Db { get; } = new(new DbContextOptionsBuilder<SAFinalContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public CommonRulesProvider Rules { get; } = new(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "common-rules.json"));
        public CommonService Common { get; }
        public EnrollmentService Enrollments { get; }
        public ProgressService Progress { get; }

        public Env()
        {
            Db.StudentIdDeptCodes.AddRange(
                new StudentIdDeptCode { Code = "44", Department = "資訊管理學系", College = "管理學院" },
                new StudentIdDeptCode { Code = "29", Department = "資訊工程學系", College = "工學院" });
            Db.SaveChanges();
            Common = new CommonService(Db, Rules, TimeProvider.System);
            var resolver = new CurriculumResolver(Db);
            Enrollments = new EnrollmentService(Db, resolver, TimeProvider.System);
            Progress = new ProgressService(Db, resolver, Common, NullLogger<ProgressService>.Instance);
        }

        public Student Student(string id, int year, string department = "資訊管理學系", string code = "44")
        {
            var s = new Student { Id = id, UserName = "B" + id, Department = department, Program = "學士班", AdmissionYear = year, DeptCode = code };
            Db.Users.Add(s);
            Db.SaveChanges();
            return s;
        }

        /// <summary>資管 112～115 年度的版本與適用對照，學分要求直接取自 curriculum-im.json（沒有必修與選修課程）。</summary>
        public void SeedCurriculum(params int[] years)
        {
            foreach (var y in years)
            {
                var set = ImRuleSet.Load(y);
                var v = new CurriculumVersion { Department = "資訊管理學系", College = "管理學院", Program = "學士班", DocumentYear = y, SourceFile = "t", RulesConfirmed = true };
                foreach (var c in set.Rules.CreditRequirements)
                    v.CreditRequirements.Add(new CreditRequirement
                    {
                        Category = c.Category, Name = c.Name, MinCredits = c.MinCredits, InDeptMinCredits = c.InDeptMinCredits, OtherDeptCap = c.OtherDeptCap,
                        Notes = c.Notes, RuleConfirmed = c.RuleConfirmed, PendingReason = c.PendingReason,
                    });
                Db.CurriculumVersions.Add(v);
                Db.CurriculumAssignments.Add(new CurriculumAssignment { Department = "資訊管理學系", Program = "學士班", AdmissionYear = y, CurriculumVersion = v });
            }
            Db.SaveChanges();
        }
    }

    private static CommonItemRequest Hours(decimal? pa = null, decimal? svc = null, decimal? art = null, decimal? hum = null)
    {
        var o = new Dictionary<string, object?> { ["publicAffairs"] = pa, ["service"] = svc, ["art"] = art, ["humanities"] = hum };
        return new CommonItemRequest(null, null, JsonSerializer.SerializeToElement(o));
    }

    private static JsonElement Obj(object o) => JsonSerializer.SerializeToElement(o);

    #region 4.1 項目狀態（T-09）

    [Fact]
    public async Task T09_負值被拒_訊息為數值需為0以上_不儲存()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        var ex = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "shengeng_hours", Hours(svc: -3)));
        Assert.Equal(400, ex.Status);
        Assert.Equal("數值需為 0 以上", ex.Message);
        Assert.Equal("數值需為 0 以上", ex.Errors!["detail.service"]);
        Assert.Empty(env.Db.CommonItemStates);

        var en = await TestCulture.EnAsync(() => Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "shengeng_hours", Hours(svc: -3))));
        Assert.Equal("Value must be 0 or more", en.Message);
    }

    [Fact]
    public async Task T09_儲存_修改_清除_沒有多出其他紀錄()
    {
        var env = new Env();
        var s = env.Student("u1", 113);

        await env.Common.PutItemAsync(s, "shengeng_hours", Hours(svc: 3));
        Assert.Equal(3m, (await env.Common.GetAsync(s)).Items.Single(i => i.Key == "shengeng_hours").Detail!.Value.GetProperty("service").GetDecimal());
        await env.Common.PutItemAsync(s, "shengeng_hours", Hours(svc: 5));
        Assert.Equal(5m, (await env.Common.GetAsync(s)).Items.Single(i => i.Key == "shengeng_hours").Detail!.Value.GetProperty("service").GetDecimal());
        Assert.Equal(1, env.Db.CommonItemStates.Count()); // 同一個 key 重複呼叫是覆寫

        await env.Common.DeleteItemAsync(s, "shengeng_hours");
        Assert.Empty((await env.Common.GetAsync(s)).Items);
        await env.Common.DeleteItemAsync(s, "shengeng_hours"); // 再清除一次不報錯
    }

    [Fact]
    public async Task 不需要日期_只填一個欄位也能儲存_其餘當0()
    {
        var env = new Env();
        var item = await env.Common.PutItemAsync(env.Student("u1", 113), "shengeng_hours", Hours(pa: 2));
        Assert.Equal(0m, item.Detail!.Value.GetProperty("service").GetDecimal());
        Assert.Equal(2m, item.Detail!.Value.GetProperty("publicAffairs").GetDecimal());
    }

    [Fact]
    public async Task 深耕總分超出範圍_分數需介於0到100()
    {
        var env = new Env();
        var s = env.Student("u1", 114);
        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            env.Common.PutItemAsync(s, "shengeng_score", new CommonItemRequest(null, 120, Obj(new { publicAffairs = true }))));
        Assert.Equal("分數需介於 0 到 100", ex.Message);
        Assert.Equal("分數需介於 0 到 100", ex.Errors!["value"]);
        var neg = await Assert.ThrowsAsync<ServiceException>(() =>
            env.Common.PutItemAsync(s, "shengeng_score", new CommonItemRequest(null, -1, null)));
        Assert.Equal("數值需為 0 以上", neg.Message);
        Assert.Empty(env.Db.CommonItemStates);

        var ok = await env.Common.PutItemAsync(s, "shengeng_score", new CommonItemRequest(null, 64, Obj(new { publicAffairs = true, art = true, humanities = true, service = true })));
        Assert.Equal(64m, ok.Value);
    }

    [Fact]
    public async Task 勾選式項目只接受已通過或已抵免_未知key是404()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        var bad = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "pe_1", new CommonItemRequest(CommonStatus.InProgress, null, null)));
        Assert.Equal(400, bad.Status);
        Assert.Contains("status", bad.Errors!.Keys);
        var none = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "pe_1", new CommonItemRequest(null, null, null)));
        Assert.Equal(400, none.Status);
        var unknown = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "pe_9", new CommonItemRequest(CommonStatus.Passed, null, null)));
        Assert.Equal(404, unknown.Status);
        await Assert.ThrowsAsync<ServiceException>(() => env.Common.DeleteItemAsync(s, "nope"));

        await env.Common.PutItemAsync(s, "pe_1", new CommonItemRequest(CommonStatus.Passed, null, null));
        await env.Common.PutItemAsync(s, "pe_1", new CommonItemRequest(CommonStatus.Waived, null, null));
        Assert.Equal(CommonStatus.Waived, env.Db.CommonItemStates.Single().Status);
    }

    [Fact]
    public async Task 英檢_方式必填且需在規則檔內_培力四項分數必填_審核類不需分數()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        var noMethod = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "english_test", new CommonItemRequest(null, null, null)));
        Assert.Contains("detail.method", noMethod.Errors!.Keys);
        var wrong = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "english_test", new CommonItemRequest(null, null, Obj(new { method = "nope" }))));
        Assert.Contains("detail.method", wrong.Errors!.Keys);
        var peili = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "english_test", new CommonItemRequest(null, null, Obj(new { method = "peili", listening = 140 }))));
        Assert.Equal(["detail.reading", "detail.speaking", "detail.writing"], peili.Errors!.Keys.Order());
        var neg = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "english_test", new CommonItemRequest(null, null, Obj(new { method = "toeic", score = -5 }))));
        Assert.Equal("數值需為 0 以上", neg.Message);
        var noScore = await Assert.ThrowsAsync<ServiceException>(() => env.Common.PutItemAsync(s, "english_test", new CommonItemRequest(null, null, Obj(new { method = "toeic" }))));
        Assert.Contains("detail.score", noScore.Errors!.Keys);

        await env.Common.PutItemAsync(s, "english_test", new CommonItemRequest(null, null, Obj(new { method = "other_equivalent" })));
        var th = (await env.Common.GetAsync(s)).Thresholds.Single(t => t.Key == "english_test");
        Assert.Equal(S.Pending, th.State);
    }

    [Fact]
    public async Task 另一制的深耕項目仍可寫入_但GET只回該生適用的那一種()
    {
        var env = new Env();
        var s = env.Student("u1", 114);
        await env.Common.PutItemAsync(s, "shengeng_hours", Hours(svc: 8));
        await env.Common.PutItemAsync(s, "shengeng_score", new CommonItemRequest(null, 50, null));
        var r = await env.Common.GetAsync(s);
        Assert.Equal(["shengeng_score"], r.Items.Select(i => i.Key));
        Assert.Equal("score", r.Shengeng.Mode);
        Assert.Equal(2, env.Db.CommonItemStates.Count());
    }

    #endregion

    #region 4.1 通識課程

    [Fact]
    public async Task 從清單新增_重複選課被拒_改狀態_刪除()
    {
        var env = new Env();
        var s = env.Student("u1", 114);
        var c = await env.Common.AddCourseAsync(s, new CommonCourseCreateRequest("core:公民與社會探究:法學緒論", null, null, null, null, CommonStatus.Passed));
        Assert.Equal((Civ, "法學緒論", 3m), (c.Domain, c.Name, c.Credits));
        Assert.Equal("core", c.Group);

        var dup = await Assert.ThrowsAsync<ServiceException>(() =>
            env.Common.AddCourseAsync(s, new CommonCourseCreateRequest("core:公民與社會探究:法學緒論", null, null, null, null, CommonStatus.InProgress)));
        Assert.Equal((409, "這門課已經登錄"), (dup.Status, dup.Message));
        // 自填同課名也算重複
        var dup2 = await Assert.ThrowsAsync<ServiceException>(() =>
            env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, "diverse", Hum, "法學緒論", 2, CommonStatus.Passed)));
        Assert.Equal(409, dup2.Status);

        var up = await env.Common.UpdateCourseAsync(s, c.Id, new CommonCourseUpdateRequest(CommonStatus.Waived, null));
        Assert.Equal(CommonStatus.Waived, up.Status);
        Assert.Equal(1, env.Db.GeneralEdRecords.Count());

        await env.Common.DeleteCourseAsync(s, c.Id);
        Assert.Empty(env.Db.GeneralEdRecords);
    }

    [Fact]
    public async Task 小數學分的清單課照原學分登錄()
    {
        var env = new Env();
        var c = await env.Common.AddCourseAsync(env.Student("u1", 114),
            new CommonCourseCreateRequest("diverse:跨域學習與實踐:生態調查方法導論", null, null, null, null, CommonStatus.Passed));
        Assert.Equal(0.3m, c.Credits);
    }

    [Fact]
    public async Task 自填缺領域_請選擇領域_不儲存()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, "diverse", null, "海洋文學", 2, CommonStatus.Passed)));
        Assert.Equal(400, ex.Status);
        Assert.Equal("請選擇領域", ex.Message);
        Assert.Equal("請選擇領域", ex.Errors!["domain"]);
        // 不屬於該群組的領域也不行（人文藝術不是核心領域）
        var wrong = await Assert.ThrowsAsync<ServiceException>(() =>
            env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, "core", Hum, "海洋文學", 2, CommonStatus.Passed)));
        Assert.Equal("請選擇領域", wrong.Errors!["domain"]);
        Assert.Empty(env.Db.GeneralEdRecords);

        var ok = await env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, "diverse", Hum, "海洋文學", 2, CommonStatus.Passed));
        Assert.Equal((Hum, "海洋文學", null), (ok.Domain, ok.Name, ok.CatalogKey));
    }

    [Fact]
    public async Task 自填欄位驗證_學分大於0最多一位小數_課名必填_群組必選()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        async Task<ServiceException> Fail(CommonCourseCreateRequest r) => await Assert.ThrowsAsync<ServiceException>(() => env.Common.AddCourseAsync(s, r));
        Assert.Contains("credits", (await Fail(new(null, "diverse", Hum, "甲", 0, CommonStatus.Passed))).Errors!.Keys);
        Assert.Contains("credits", (await Fail(new(null, "diverse", Hum, "甲", 0.25m, CommonStatus.Passed))).Errors!.Keys);
        Assert.Contains("credits", (await Fail(new(null, "diverse", Hum, "甲", null, CommonStatus.Passed))).Errors!.Keys);
        Assert.Contains("name", (await Fail(new(null, "diverse", Hum, "  ", 2, CommonStatus.Passed))).Errors!.Keys);
        Assert.Contains("group", (await Fail(new(null, "english", Hum, "甲", 2, CommonStatus.Passed))).Errors!.Keys);
        Assert.Contains("status", (await Fail(new(null, "diverse", Hum, "甲", 2, null))).Errors!.Keys);
        Assert.Equal(["catalogKey"], (await Fail(new("core:不存在:甲", null, null, null, null, CommonStatus.Passed))).Errors!.Keys);
        Assert.Empty(env.Db.GeneralEdRecords);

        var small = await env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, "diverse", Hum, "小數課", 0.3m, CommonStatus.Passed));
        Assert.Equal(0.3m, small.Credits);
    }

    [Fact]
    public async Task 本系不得選修的課被拒_清單標示原因且不能選()
    {
        var env = new Env();
        var s = env.Student("u1", 114); // 資訊管理學系
        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            env.Common.AddCourseAsync(s, new CommonCourseCreateRequest("core:公民與社會探究:經濟學與現代社會", null, null, null, null, CommonStatus.Passed)));
        Assert.Equal(400, ex.Status);
        Assert.Equal("本系不得選修", ex.Message);

        var r = await env.Common.GetAsync(s);
        foreach (var n in new[] { "經濟學與現代社會", "管理與現代社會" })
        {
            var e = r.Catalog.Single(c => c.Name == n);
            Assert.False(e.Selectable);
            Assert.Equal("本系不得選修", e.ExcludedReason);
        }
        Assert.True(r.Catalog.Single(c => c.Name == "法學緒論").Selectable);
        Assert.Null(r.Catalog.Single(c => c.Name == "法學緒論").ExcludedReason);
        // 管院抵免：人工智慧概論對管院學生不能選
        Assert.False(r.Catalog.Single(c => c.Name == "人工智慧概論").Selectable);
        // 工學院學生：醫學院限制不影響、人工智慧概論可選、程式語言及其醫學應用被學院限制擋下
        var eng = env.Student("u2", 114, "資訊工程學系", "29");
        var re = await env.Common.GetAsync(eng);
        Assert.True(re.Catalog.Single(c => c.Name == "人工智慧概論").Selectable);
        Assert.Equal("本學院不得選修", re.Catalog.Single(c => c.Name == "程式語言及其醫學應用").ExcludedReason);
        Assert.Equal("本系不得選修", re.Catalog.Single(c => c.Name == "大數據之旅-挑戰 Kaggle").ExcludedReason);
        Assert.True(re.Catalog.Single(c => c.Name == "經濟學與現代社會").Selectable);
    }

    [Fact]
    public async Task 補領域_只有未指定領域的舊紀錄可補_已有領域不能改()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        env.Db.GeneralEdRecords.Add(new GeneralEdRecord { StudentId = s.Id, Group = "diverse", Name = "舊課", Credits = 2, Status = CommonStatus.Passed });
        env.Db.SaveChanges();
        var id = env.Db.GeneralEdRecords.Single().Id;

        var list = await env.Common.GetAsync(s);
        Assert.True(list.Courses.Single().NeedsDomain);
        Assert.Equal(2m, list.GeneralEd.Groups.Single(g => g.Key == "diverse").Pending);

        var bad = await Assert.ThrowsAsync<ServiceException>(() => env.Common.UpdateCourseAsync(s, id, new CommonCourseUpdateRequest(CommonStatus.Passed, "不存在的領域")));
        Assert.Equal(400, bad.Status);

        var up = await env.Common.UpdateCourseAsync(s, id, new CommonCourseUpdateRequest(CommonStatus.Passed, Soc));
        Assert.Equal((Soc, false), (up.Domain, up.NeedsDomain));
        var again = await Assert.ThrowsAsync<ServiceException>(() => env.Common.UpdateCourseAsync(s, id, new CommonCourseUpdateRequest(CommonStatus.Passed, Hum)));
        Assert.Equal(400, again.Status);
        // 同領域再送一次不算修改
        await env.Common.UpdateCourseAsync(s, id, new CommonCourseUpdateRequest(CommonStatus.Waived, Soc));
    }

    [Fact]
    public async Task QR02_不能讀寫他人資料_不存在404_別人的403_GET只回自己的()
    {
        var env = new Env();
        var a = env.Student("u1", 113);
        var b = env.Student("u2", 113);
        var rec = await env.Common.AddCourseAsync(a, new CommonCourseCreateRequest(null, "diverse", Hum, "甲課", 2, CommonStatus.Passed));
        await env.Common.PutItemAsync(a, "pe_1", new CommonItemRequest(CommonStatus.Passed, null, null));

        Assert.Equal(403, (await Assert.ThrowsAsync<ServiceException>(() => env.Common.UpdateCourseAsync(b, rec.Id, new CommonCourseUpdateRequest(CommonStatus.Waived, null)))).Status);
        Assert.Equal(403, (await Assert.ThrowsAsync<ServiceException>(() => env.Common.DeleteCourseAsync(b, rec.Id))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<ServiceException>(() => env.Common.DeleteCourseAsync(b, 9999))).Status);
        Assert.Equal(CommonStatus.Passed, env.Db.GeneralEdRecords.Single().Status); // 沒被改動

        var rb = await env.Common.GetAsync(b);
        Assert.Empty(rb.Courses);
        Assert.Empty(rb.Items);
        // 項目的 key 是（學生，key）：b 清除 pe_1 不影響 a
        await env.Common.DeleteItemAsync(b, "pe_1");
        Assert.Single(env.Db.CommonItemStates);
        // 同課名在不同學生各自登錄
        await env.Common.AddCourseAsync(b, new CommonCourseCreateRequest(null, "diverse", Hum, "甲課", 2, CommonStatus.Passed));
        Assert.Equal(2, env.Db.GeneralEdRecords.Count());
    }

    #endregion

    #region 4.1 GET /api/common 形狀

    [Fact]
    public async Task GET_common_依入學學年度選規則集_回傳課程清單與判定()
    {
        var env = new Env();
        var r113 = await env.Common.GetAsync(env.Student("u1", 113));
        Assert.Equal("ge-112", r113.RuleSet.Key);
        Assert.Equal(["english", "core", "diverse"], r113.GeneralEd.Groups.Select(g => g.Key));
        Assert.Equal("hours", r113.Shengeng.Mode);
        Assert.Equal("shengeng_hours", r113.Shengeng.ItemKey);
        Assert.Equal("管理學院", r113.Student.College);
        Assert.Equal(175, r113.Catalog.Count);
        Assert.Equal(["physical_ed", "shengeng", "english_test"], r113.Thresholds.Select(t => t.Key));

        var r114 = await env.Common.GetAsync(env.Student("u2", 114));
        Assert.Equal("ge-114", r114.RuleSet.Key);
        Assert.Equal(["holistic", "english", "core", "diverse"], r114.GeneralEd.Groups.Select(g => g.Key));
        Assert.Equal("score", r114.Shengeng.Mode);
        Assert.Equal(167, r114.Catalog.Count);
        Assert.Equal(13, r114.EnglishTest.Methods.Count);
        Assert.Equal(4, r114.PhysicalEd.Semesters.Count);

        var json = JsonSerializer.SerializeToElement(r114, ApiJson);
        foreach (var k in new[] { "ruleSet", "student", "generalEd", "catalog", "courses", "items", "physicalEd", "shengeng", "englishTest", "thresholds" })
            Assert.True(json.TryGetProperty(k, out _), k);
        Assert.True(json.GetProperty("generalEd").GetProperty("groups")[3].TryGetProperty("waiver", out var w) && w.GetProperty("established").ValueKind == JsonValueKind.False);
    }

    [Fact]
    public async Task 改入學學年度後改用新制_已登錄課程仍在()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        await env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, "core", Art, "甲", 3, CommonStatus.Passed));
        Assert.Equal("ge-112", (await env.Common.GetAsync(s)).RuleSet.Key);
        s.AdmissionYear = 114;
        var r = await env.Common.GetAsync(s);
        Assert.Equal("ge-114", r.RuleSet.Key);
        Assert.Single(r.Courses);
        Assert.Equal(9m, r.GeneralEd.Groups.Single(g => g.Key == "core").Required);
    }

    #endregion

    #region 4.2 修課紀錄自填

    [Fact]
    public async Task 自填課程固定為他系選修_以其他類別送出被拒()
    {
        var env = new Env();
        var s = env.Student("u1", 113);

        foreach (var cat in new[] { DeclaredCategory.GeneralEd, DeclaredCategory.PhysicalEd, DeclaredCategory.Military, DeclaredCategory.Other })
        {
            var ex = await Assert.ThrowsAsync<ServiceException>(() =>
                env.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("自填課", 3, cat), "113-1", CourseStatus.Passed)));
            Assert.Equal(400, ex.Status);
            Assert.Equal("自填課程只能是系選修或他系選修", ex.Message);
        }
        Assert.Empty(env.Db.Enrollments);

        // 沒帶類別、或帶他系選修都可以，結果固定是他系選修
        var a = await env.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("自填課", 3), "113-1", CourseStatus.Passed));
        var b = await env.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("自填課乙", 2, DeclaredCategory.OtherDept), "113-1", CourseStatus.Passed));
        Assert.All(new[] { a, b }, e =>
        {
            Assert.Equal(DeclaredCategory.OtherDept, e.DeclaredCategory);
            Assert.Equal("other_dept", e.Category);
            Assert.False(e.LegacyCategory);
        });

        var en = await TestCulture.EnAsync(() => Assert.ThrowsAsync<ServiceException>(() =>
            env.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("x", 3, DeclaredCategory.GeneralEd), "113-1", CourseStatus.Passed))));
        Assert.Equal("A custom course can only be a department elective or an other-department elective", en.Message);
    }

    [Fact]
    public async Task 舊體育紀錄只能刪除_不能修改_標示舊類別()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        var course = new Course { Name = "體育(一)", Credits = 0, Origin = CourseOrigin.SelfReported };
        env.Db.Courses.Add(course);
        env.Db.SaveChanges();
        env.Db.Enrollments.Add(new Enrollment { StudentId = s.Id, CourseId = course.Id, Term = "113-1", Status = CourseStatus.Passed, DeclaredCategory = DeclaredCategory.PhysicalEd });
        env.Db.SaveChanges();

        var list = await env.Enrollments.ListAsync(s);
        Assert.True(list.Single().LegacyCategory);
        var ex = await Assert.ThrowsAsync<ServiceException>(() => env.Enrollments.UpdateAsync(s, list.Single().Id, new EnrollmentUpdateRequest("113-2", CourseStatus.Failed, null)));
        Assert.Equal(("legacy_category", 400), (ex.Code, ex.Status));
        await env.Enrollments.DeleteAsync(s, list.Single().Id);
        Assert.Empty(env.Db.Enrollments);
    }

    [Fact]
    public async Task 自填課程的類別不能修改_改學期與狀態可以()
    {
        var env = new Env();
        var s = env.Student("u1", 113);
        var e = await env.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("他系課", 3), "113-1", CourseStatus.InProgress));
        var changed = await Assert.ThrowsAsync<ServiceException>(() => env.Enrollments.UpdateAsync(s, e.Id, new EnrollmentUpdateRequest("113-1", CourseStatus.Passed, DeclaredCategory.GeneralEd)));
        Assert.Equal(400, changed.Status);
        var ok = await env.Enrollments.UpdateAsync(s, e.Id, new EnrollmentUpdateRequest("113-2", CourseStatus.Passed, DeclaredCategory.OtherDept));
        Assert.Equal(("113-2", CourseStatus.Passed), (ok.Term, ok.Status));
    }

    #endregion

    #region 4.3 GET /api/progress

    [Fact]
    public async Task 進度_113資管_通識子項與門檻項目與手算一致()
    {
        var env = new Env();
        env.SeedCurriculum(113, 114);
        var s = env.Student("u1", 113);
        // 手算：英文 a、b 通過＝4（缺閱讀與寫作）；核心 藝術 2 門＝6、公民 1 門＝3；多元 人文藝術 2＋社會科學 2＝4
        await env.Common.PutItemAsync(s, "english_a", new CommonItemRequest(CommonStatus.Passed, null, null));
        await env.Common.PutItemAsync(s, "english_b", new CommonItemRequest(CommonStatus.Waived, null, null));
        foreach (var (g, d, n, c) in new[] { ("core", Art, "甲", 3m), ("core", Art, "乙", 3m), ("core", Civ, "丙", 3m), ("diverse", Hum, "a", 2m), ("diverse", Soc, "b", 2m) })
            await env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, g, d, n, c, CommonStatus.Passed));
        await env.Common.PutItemAsync(s, "pe_1", new CommonItemRequest(CommonStatus.Passed, null, null));
        await env.Common.PutItemAsync(s, "pe_2", new CommonItemRequest(CommonStatus.Passed, null, null));
        await env.Common.PutItemAsync(s, "shengeng_hours", Hours(4, 8, 8, 8));
        await env.Common.PutItemAsync(s, "english_test", new CommonItemRequest(null, null, Obj(new { method = "toeic", score = 650 })));

        var p = await env.Progress.GetAsync(s);
        var ge = p.Credits!.Categories.Single(c => c.Key == "general_ed");
        Assert.Equal((28m, 17m), (ge.Required, ge.Confirmed)); // 4＋9＋4
        Assert.Equal(S.NotDone, ge.State);
        Assert.Equal(["english", "core", "diverse"], ge.SubItems.Select(x => x.Key));
        Assert.Equal([6m, 12m, 10m], ge.SubItems.Select(x => x.Required));
        Assert.Equal([4m, 9m, 4m], ge.SubItems.Select(x => x.Confirmed));
        Assert.Equal(17m, p.Credits.Total.Confirmed);

        Assert.Equal(["physical_ed", "shengeng", "english_test"], p.Thresholds.Select(t => t.Key));
        Assert.Equal([S.NotDone, S.Done, S.Done], p.Thresholds.Select(t => t.State));
        var pe = p.Thresholds[0];
        Assert.Equal(4, pe.Items.Count);
        Assert.Equal(2m, pe.Shortfall);
        Assert.Equal("ge-112", p.RuleVersion!.Key);
        Assert.Equal("113.11.20", p.RuleVersion.Version);

        // 單次回應仍含三區（QR-01）：學分、必修、門檻
        var json = JsonSerializer.SerializeToElement(p, ApiJson);
        Assert.True(json.TryGetProperty("credits", out var credits));
        Assert.True(json.TryGetProperty("required", out _));
        Assert.True(json.TryGetProperty("thresholds", out var th));
        Assert.True(json.TryGetProperty("ruleVersion", out _));
        var geJson = credits.GetProperty("categories").EnumerateArray().Single(c => c.GetProperty("key").GetString() == "general_ed");
        Assert.True(geJson.GetProperty("subItems")[0].TryGetProperty("inProgress", out _));
        Assert.True(th[0].GetProperty("items")[0].TryGetProperty("current", out _));
        Assert.False(th[0].TryGetProperty("requirementId", out _));
    }

    [Fact]
    public async Task 進度_114資管_全人跟隨深耕_子項合計24()
    {
        var env = new Env();
        env.SeedCurriculum(114);
        var s = env.Student("u1", 114);
        var p0 = await env.Progress.GetAsync(s);
        var ge0 = p0.Credits!.Categories.Single(c => c.Key == "general_ed");
        Assert.Equal(["holistic", "english", "core", "diverse"], ge0.SubItems.Select(x => x.Key));
        Assert.Equal([1m, 6m, 9m, 8m], ge0.SubItems.Select(x => x.Required));
        Assert.Equal((24m, 0m, S.NotDone), (ge0.Required, ge0.Confirmed, ge0.State));
        Assert.Equal("ge-114", p0.RuleVersion!.Key);

        await env.Common.PutItemAsync(s, "shengeng_score", new CommonItemRequest(null, 64, Obj(new { publicAffairs = true, art = true, humanities = true, service = true })));
        var p1 = await env.Progress.GetAsync(s);
        var ge1 = p1.Credits!.Categories.Single(c => c.Key == "general_ed");
        Assert.Equal(1m, ge1.Confirmed);
        Assert.Equal(S.Done, ge1.SubItems.Single(x => x.Key == "holistic").State);
        Assert.Equal(S.Done, p1.Thresholds.Single(t => t.Key == "shengeng").State);
    }

    [Fact]
    public async Task 進度_修課紀錄與全校共同紀錄各自計算_不重複()
    {
        var env = new Env();
        env.SeedCurriculum(113);
        var s = env.Student("u1", 113);
        await env.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("他系課", 3), "113-1", CourseStatus.Passed));
        await env.Common.AddCourseAsync(s, new CommonCourseCreateRequest(null, "diverse", Hum, "通識課", 2, CommonStatus.Passed));
        var p = await env.Progress.GetAsync(s);
        Assert.Equal(2m, p.Credits!.Categories.Single(c => c.Key == "general_ed").Confirmed);
        Assert.Equal(3m, p.Credits.Categories.Single(c => c.Key == "dept_elective").Confirmed);
        Assert.Equal(5m, p.Credits.Total.Confirmed);
    }

    #endregion
}
