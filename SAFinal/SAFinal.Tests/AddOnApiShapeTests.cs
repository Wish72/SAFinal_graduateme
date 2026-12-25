using System.Text.Json;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>
/// change add-double-major-and-minor 任務 4.5 與 7.1～7.3：GET /api/progress 的 addOns 與 credits.total、GET /api/curriculum/courses 本系清單的加修科目、GET /api/auth/me 的 doubleMajor／minor。
/// 以 MVC 預設的 JSON 設定（camelCase）序列化服務回傳值，檢查 ARCHITECTURE 第 4 節記載的形狀。
/// </summary>
public class AddOnApiShapeTests
{
    private const string Im = "資訊管理學系", Cs = "資訊工程學系", Me = "機械工程學系";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static JsonElement Json(object o) => JsonSerializer.SerializeToElement(o, Web);

    [Fact]
    public async Task 進度回應_輔系的addOns形狀()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 115);
        await r.Enroll(s, Cs, "作業系統");

        var root = Json(await r.Progress(s));
        Assert.False(root.TryGetProperty("addOn", out _));
        var arr = root.GetProperty("addOns");
        Assert.Equal(1, arr.GetArrayLength());
        var a = arr[0];

        foreach (var key in new[] { "type", "department", "year", "curriculumYear", "state", "label", "applies", "notes", "required", "confirmed", "missing",
                     "pending", "inProgress", "judge", "groups", "requiredItems", "incompleteRequired", "availableYears" })
            Assert.True(a.TryGetProperty(key, out _), $"addOns[0] 缺少 {key}");
        Assert.Equal(("輔系", Cs, 115, "ok"), (a.GetProperty("type").GetString(), a.GetProperty("department").GetString(), a.GetProperty("year").GetInt32(), a.GetProperty("state").GetString()));
        Assert.Equal(JsonValueKind.Null, a.GetProperty("curriculumYear").ValueKind);
        var item = a.GetProperty("requiredItems").EnumerateArray().First(i => i.GetProperty("courseName").GetString() == "作業系統");
        foreach (var key in new[] { "code", "courseName", "courseNameEn", "credits", "state", "enrollmentId", "term", "viaSubstitute", "note", "substitutes" })
            Assert.True(item.TryGetProperty(key, out _), $"requiredItems 缺少 {key}");
        Assert.Equal("done", item.GetProperty("state").GetString());
        var g = a.GetProperty("groups")[0];
        foreach (var key in new[] { "name", "kind", "required", "confirmed", "state", "note", "courses" }) Assert.True(g.TryGetProperty(key, out _), $"groups 缺少 {key}");
        Assert.Equal("credits", g.GetProperty("kind").GetString());

        // credits.total 的加修欄位
        var total = root.GetProperty("credits").GetProperty("total");
        foreach (var key in new[] { "required", "confirmed", "missing", "pending", "inProgress", "addOnRequired", "addOnConfirmed", "parts" })
            Assert.True(total.TryGetProperty(key, out _), $"credits.total 缺少 {key}");
        Assert.Equal(21m, total.GetProperty("addOnRequired").GetDecimal());
        Assert.Equal(3m, total.GetProperty("addOnConfirmed").GetDecimal());
        var part = total.GetProperty("parts")[1];
        Assert.Equal(("minor", "輔系", 21m), (part.GetProperty("key").GetString(), part.GetProperty("label").GetString(), part.GetProperty("required").GetDecimal()));
    }

    [Fact]
    public async Task 進度回應_沒有加修為空陣列_雙主修與無規則的形狀()
    {
        var r = new AddOnRig();
        var none = Json(await r.Progress(r.Student(Im, 113)));
        Assert.Equal(JsonValueKind.Array, none.GetProperty("addOns").ValueKind);
        Assert.Equal(0, none.GetProperty("addOns").GetArrayLength());
        var noTotal = none.GetProperty("credits").GetProperty("total");
        Assert.Equal((0m, 0), (noTotal.GetProperty("addOnRequired").GetDecimal(), noTotal.GetProperty("parts").GetArrayLength()));

        var dm = Json(await r.Progress(r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 115, 114))).GetProperty("addOns")[0];
        Assert.Equal(("雙主修", 114), (dm.GetProperty("type").GetString(), dm.GetProperty("curriculumYear").GetInt32()));
        Assert.Equal(0, dm.GetProperty("groups").GetArrayLength());

        var noRule = Json(await r.Progress(r.Student(Im, 113, AddOnType.Minor, "數位金融科技學系", 112))).GetProperty("addOns")[0];
        Assert.Equal("no_rule", noRule.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, noRule.GetProperty("judge").ValueKind);
        Assert.Equal([113, 114, 115], noRule.GetProperty("availableYears").EnumerateArray().Select(x => x.GetInt32()));
    }

    [Fact]
    public async Task Me回應包含雙主修與輔系物件()
    {
        var r = new AddOnRig();
        var s = r.Both(Im, 113, Cs, 114, 114, "工商管理學系", 115);
        var me = Json(await r.Accounts.BuildMeAsync(s));
        Assert.False(me.TryGetProperty("addOnType", out _));
        var dm = me.GetProperty("doubleMajor");
        Assert.Equal((Cs, 114, 114), (dm.GetProperty("department").GetString(), dm.GetProperty("year").GetInt32(), dm.GetProperty("curriculumYear").GetInt32()));
        var mn = me.GetProperty("minor");
        Assert.Equal(("工商管理學系", 115), (mn.GetProperty("department").GetString(), mn.GetProperty("year").GetInt32()));

        var none = Json(await r.Accounts.BuildMeAsync(r.Student(Im, 113)));
        Assert.Equal(JsonValueKind.Null, none.GetProperty("doubleMajor").ValueKind);
        Assert.Equal(JsonValueKind.Null, none.GetProperty("minor").ValueKind);
    }

    #region 總學分圓圈含加修要求、同時雙主修與輔系

    [Fact]
    public async Task 總學分_資管輔系資工_要求加上輔系要求並說明組成()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 114);
        var p = await r.Progress(s);
        var total = p.Credits!.Total;

        Assert.Equal(21m, total.AddOnRequired);
        Assert.Equal(0m, total.AddOnConfirmed);
        Assert.Equal(128m, total.Required);   // 畢業 128 + 輔系 21 = 149
        Assert.Equal([("graduation", "畢業", 128m), ("minor", "輔系", 21m)], total.Parts.Select(x => (x.Key, x.Label, x.Required)).ToArray());
    }

    [Fact]
    public async Task 總學分_已確認加上各加修已確認_沒有加修時不帶組成()
    {
        var r = new AddOnRig();
        var s = r.Both(Im, 113, Cs, 114, 114, "工商管理學系", 115);
        await r.Enroll(s, Cs, "作業系統");                  // 雙主修必修 3 學分
        await r.Enroll(s, null, "行銷管理");   // 輔系必修 3 學分（算本系選修 3 學分）

        var p = await r.Progress(s);
        var total = p.Credits!.Total;
        var dm = p.AddOns[0];
        var minor = p.AddOns[1];

        Assert.Equal(["雙主修", "輔系"], p.AddOns.Select(a => a.Type).ToArray());
        Assert.Equal(dm.Required!.Value + minor.Required!.Value, total.AddOnRequired);
        Assert.Equal(dm.Confirmed + minor.Confirmed, total.AddOnConfirmed);
        Assert.Equal(["graduation", "double_major", "minor"], total.Parts.Select(x => x.Key).ToArray());

        var plain = (await r.Progress(r.Student(Im, 113))).Credits!.Total;
        Assert.Empty(plain.Parts);
        Assert.Equal(0m, plain.AddOnRequired);
    }

    [Fact]
    public async Task 總學分_加修找不到規則時不加要求()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, "數位金融科技學系", 112);
        var total = (await r.Progress(s)).Credits!.Total;
        Assert.Equal(0m, total.AddOnRequired);
        Assert.Empty(total.Parts);
    }

    [Fact]
    public async Task 一筆紀錄只算一個加修_同時符合時優先雙主修()
    {
        var r = new AddOnRig();
        var s = r.Both(Im, 113, Cs, 114, 114, "工商管理學系", 115);
        // 讓輔系規則也列入資工系的必修「作業系統」（雙主修要求與輔系要求有同一門課）
        var rule = r.Db.MinorRules.Single(x => x.Department == "工商管理學系" && x.ApplicationYear == 115);
        var osId = r.Db.Courses.Single(c => c.OfferingUnit == Cs && c.Name == "作業系統" && c.Origin == CourseOrigin.Curriculum).Id;
        r.Db.MinorRuleItems.Add(new MinorRuleItem { MinorRuleId = rule.Id, CourseId = osId, IsRequired = false, SortOrder = 99 });
        r.Db.SaveChanges();
        await r.EnrollCourseId(s, osId);

        var p = await r.Progress(s);

        Assert.Equal(3m, p.AddOns[0].Confirmed);   // 雙主修計入
        Assert.Equal(0m, p.AddOns[1].Confirmed);   // 輔系不計
        Assert.Equal(0m, AddOnRig.Category(p, "dept_elective").Confirmed);   // 雙主修專用，不計入本系

        // 對照：只登記輔系時，這門課算輔系
        var only = r.Student(Im, 113, AddOnType.Minor, "工商管理學系", 115);
        await r.EnrollCourseId(only, osId);
        Assert.Equal(3m, (await r.Progress(only)).AddOns.Single().Confirmed);
    }

    #endregion

    #region 本系清單附加加修科目

    [Fact]
    public async Task 本系清單_輔系課程完整列出_必修與選修群組分小節()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 115);

        var list = await r.Rig.Courses.GetCoursesAsync(s);
        var minor = list.Where(c => c.AddOn == "minor").ToList();

        Assert.Equal(10, minor.Count);
        Assert.All(minor, c => Assert.Equal("輔系：資訊工程學系", c.AddOnGroup));
        Assert.Equal(6, minor.Count(c => c.Required && c.Domain == "必修"));
        Assert.Equal(4, minor.Count(c => !c.Required && c.Domain == "選修課程3學分"));
        // 加修科目排在本系課程之後
        Assert.True(list.FindIndex(c => c.AddOn == "minor") > list.FindLastIndex(c => c.AddOn is null && c.Category is not null));
        Assert.All(list.Where(c => c.AddOn is null), c => Assert.Null(c.AddOnGroup));
        Assert.False(Json(list[0]).TryGetProperty("minorOnly", out _));
        var j = Json(minor[0]);
        Assert.Equal(("minor", "輔系：資訊工程學系"), (j.GetProperty("addOn").GetString(), j.GetProperty("addOnGroup").GetString()));
    }

    [Fact]
    public async Task 本系清單_雙主修列出所選科目表年度的全部系必修()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 114, 114);

        var list = await r.Rig.Courses.GetCoursesAsync(s);
        var dm = list.Where(c => c.AddOn == "double_major").ToList();

        Assert.NotEmpty(dm);
        Assert.All(dm, c => Assert.Equal("雙主修：資訊工程學系系必修", c.AddOnGroup));
        Assert.Contains(dm, c => c.Name == "作業系統" && c.Required);
        Assert.Contains(dm, c => c.Name == "計算機概論");
        Assert.DoesNotContain(dm, c => c.Name == "計算機概論(1)");   // 114 版本，不是 113
        // 與進度頁雙主修要求的必修同一批
        var required = (await r.Progress(s)).AddOns.Single().RequiredItems.Select(i => i.CourseName).ToHashSet();
        Assert.True(required.IsSubsetOf(dm.Select(c => c.Name).ToHashSet()));

        // 選取後連到資工系的課程，計入雙主修進度
        var pick = dm.First(c => c.Name == "作業系統");
        await r.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(pick.CourseId, null, "115-1", CourseStatus.Passed));
        Assert.Equal(3m, (await r.Progress(s)).AddOns.Single().Confirmed);
    }

    [Fact]
    public async Task 本系清單_只在輔系表的課_選取後計入輔系進度()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Me, 115);

        var list = await r.Rig.Courses.GetCoursesAsync(s);
        var only = list.Single(c => c.Name == "機械材料");

        Assert.Equal(("minor", true), (only.AddOn, only.Required));
        var created = await r.Enrollments.CreateAsync(s, new EnrollmentCreateRequest(only.CourseId, null, "115-1", CourseStatus.Passed));
        Assert.Equal("機械材料", created.CourseName);
        var p = await r.Progress(s);
        Assert.Equal(3m, p.AddOns.Single().Confirmed);
        Assert.Equal(3m, AddOnRig.Category(p, "dept_elective").Sub.Single(x => x.Key == "in_dept").Confirmed);
    }

    [Fact]
    public async Task 本系清單_雙主修與輔系同時登記_雙主修在前_沒有加修時沒有加修科目()
    {
        var r = new AddOnRig();
        var both = r.Both(Im, 113, Cs, 114, 114, "工商管理學系", 115);
        var list = await r.Rig.Courses.GetCoursesAsync(both);
        var groups = list.Where(c => c.AddOnGroup is not null).Select(c => c.AddOnGroup!).Distinct().ToArray();
        Assert.Equal(["雙主修：資訊工程學系系必修", "輔系：工商管理學系"], groups);

        Assert.All(await r.Rig.Courses.GetCoursesAsync(r.Student(Im, 113)), c => Assert.Null(c.AddOn));
        // 該年度沒有輔系規則：沒有輔系科目
        var noRule = r.Student(Im, 113, AddOnType.Minor, Me, 114);
        Assert.DoesNotContain(await r.Rig.Courses.GetCoursesAsync(noRule), c => c.AddOn == "minor");
    }

    [Fact]
    public async Task 外系清單_不再附加輔系科目_只列該系科目表()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Me, 115);

        var list = await r.Rig.Courses.GetCoursesAsync(s, Me);

        Assert.DoesNotContain(list, c => c.Name == "機械材料");   // 只在輔系表的課改由本系清單提供
        Assert.Contains(list, c => c.Name == "靜力學");
        Assert.All(list, c => Assert.Null(c.AddOn));
    }

    [Fact]
    public async Task 外系課程清單_雙主修依所選科目表年度()
    {
        var r = new AddOnRig();
        // 113 入學、雙主修資工系、科目表年度選 114：清單用資工 114 版本（有「計算機概論」，沒有 113 的「計算機概論(1)」）
        var dm = r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 114, 114);
        var list = await r.Rig.Courses.GetCoursesAsync(dm, Cs);
        Assert.Contains(list, c => c.Name == "計算機概論");
        Assert.DoesNotContain(list, c => c.Name == "計算機概論(1)");
        // 沒有加修：依入學年度 113
        var none = await r.Rig.Courses.GetCoursesAsync(r.Student(Im, 113), Cs);
        Assert.Contains(none, c => c.Name == "計算機概論(1)");
        Assert.DoesNotContain(none, c => c.Name == "計算機概論");
    }

    [Fact]
    public async Task 外系課程清單_該系沒有適用版本_不再因輔系而有科目()
    {
        var r = new AddOnRig();
        // 入學 109：資工系沒有適用版本（支援 112～115）
        var s = r.Student(Im, 109, AddOnType.Minor, Cs, 115);

        Assert.Empty(await r.Rig.Courses.GetCoursesAsync(s, Cs));
        // 輔系科目改由本系清單提供
        Assert.Equal(10, (await r.Rig.Courses.GetCoursesAsync(s)).Count(c => c.AddOn == "minor"));
    }

    #endregion

    [Fact]
    public async Task 修課紀錄列表_加修課的類別依採計結果標示()
    {
        var r = new AddOnRig();
        // 資管 113 入學：雙主修資工（114 科目表）、輔系工商 115
        var s = r.Both(Im, 113, Cs, 114, 114, "工商管理學系", 115);
        var os = await r.Enroll(s, Cs, "作業系統");
        var mk = await r.Enroll(s, "工商管理學系", "行銷管理");

        var list = await r.Enrollments.ListAsync(s);

        var osRow = list.Single(e => e.Id == os.Id);
        Assert.Equal("double_major", osRow.Category);
        Assert.Equal("雙主修（不計入本系）", osRow.CategoryName);
        var mkRow = list.Single(e => e.Id == mk.Id);
        Assert.Equal("dept_elective", mkRow.Category);
        Assert.Equal("系選修（輔系）", mkRow.CategoryName);
    }

    [Fact]
    public async Task 修課紀錄列表_沒有加修時類別不變()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);
        var os = await r.Enroll(s, Cs, "作業系統");
        var row = (await r.Enrollments.ListAsync(s)).Single(e => e.Id == os.Id);
        Assert.Equal("other_dept", row.Category);
    }
}
