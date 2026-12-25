using SAFinal.Server.Models;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using J = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>change add-double-major-and-minor 任務 4.2：輔系評估（add-on-study「輔系規則依申請學年度」「輔系要求的內容」「本系必修不兼充輔系」「輔系規則的建置與核對」）。</summary>
public class MinorProgressTests
{
    private const string Im = "資訊管理學系", Cs = "資訊工程學系", Ai = "人工智慧學系", Hcm = "醫務管理學系", Ba = "工商管理學系", Dfin = "數位金融科技學系";
    private static readonly string[] CsieSeven = ["計算機概論", "程式設計", "數位電路", "資料結構與演算法", "演算法設計", "作業系統", "計算機網路"];

    private static Student CsMinor(AddOnRig r, int year = 115) => r.Student(Im, 113, AddOnType.Minor, Cs, year);

    #region 沒有加修／登記輔系

    [Fact]
    public async Task 沒有加修_進度頁沒有加修區塊_其他類別不變()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);
        await r.Enroll(s, Cs, "作業系統");
        var p = await r.Progress(s);

        Assert.Empty(p.AddOns);
        Assert.Equal(3, AddOnRig.Category(p, "dept_elective").Sub.Single(x => x.Key == "other_dept").Confirmed);   // 照原本算他系選修
    }

    [Fact]
    public async Task 登記輔系_顯示加修區塊並註明以學校核定為準()
    {
        var r = new AddOnRig();
        var s = CsMinor(r, 114);
        var addOn = (await r.Progress(s)).AddOns.Single();

        Assert.Equal(("輔系", Cs, 114, "ok"), (addOn.Type, addOn.Department, addOn.Year, addOn.State));
        Assert.Equal("加修：資訊工程學系輔系", addOn.Label);
        Assert.Contains(addOn.Notes, n => n.Contains("以學校核定為準"));
        Assert.Equal(21, addOn.Required);
        Assert.Equal(6, addOn.RequiredItems.Count);
    }

    #endregion

    #region 輔系要求的內容

    [Fact]
    public async Task 資工系輔系完成_已確認21比21()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Cs, 115);
        var s = CsMinor(r);
        await r.EnrollAll(s, Cs, "115-1", CsieSeven);

        var a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal(J.Done, a.Judge);
        Assert.Equal((21m, 21m, 0m), (a.Required, a.Confirmed, a.Missing));
        Assert.Empty(a.IncompleteRequired);
        Assert.All(a.Groups, g => Assert.Equal(J.Done, g.State));
    }

    [Fact]
    public async Task 必修未完成_已通過24學分但沒修作業系統_列出尚未完成的必修()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Cs, 115);
        var s = CsMinor(r);
        await r.EnrollAll(s, Cs, "115-1", "計算機概論", "程式設計", "數位電路", "資料結構與演算法", "演算法設計", "計算機網路", "系統程式", "計算機架構");

        var a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal(J.NotDone, a.Judge);
        Assert.Equal(24m, a.Confirmed);            // 群組外多修的課也計入
        Assert.Equal("作業系統", Assert.Single(a.IncompleteRequired).CourseName);
        Assert.Equal(0m, a.Missing);
    }

    [Fact]
    public async Task 人工智慧系六選二只完成一門_未完成並說明尚缺一門()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Ai, 113);
        var s = r.Student(Im, 112, AddOnType.Minor, Ai, 113);
        await r.EnrollAll(s, Ai, "113-1", "人工智慧導論", "機率與統計", "線性代數", "演算法", "資料探勘", "機器學習");

        var a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal(J.NotDone, a.Judge);
        var g = Assert.Single(a.Groups);
        Assert.Equal(("以下科目六選二", "courses", 2m, 1m), (g.Name, g.Kind, g.Required, g.Confirmed));
        Assert.Equal(J.NotDone, g.State);
        Assert.Contains("尚缺 1 門", g.Note);
        Assert.Contains(a.Notes, n => n.Contains("「以下科目六選二」尚缺 1 門"));
        Assert.Equal(["done"], g.Courses.Where(c => c.Name == "機器學習").Select(c => c.State));
        Assert.Equal(18m, a.Confirmed);

        // 再通過一門即達成
        await r.Enroll(s, Ai, "深度學習", CourseStatus.Passed, "113-2");
        a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal(J.Done, a.Judge);
    }

    [Fact]
    public async Task 醫管系輔系_公共衛生學由健康保險制度替代()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Hcm, 115);
        var s = r.Student(Im, 113, AddOnType.Minor, Hcm, 115);
        await r.Enroll(s, Hcm, "健康保險制度");

        var a = (await r.Progress(s)).AddOns.Single();
        var item = a.RequiredItems.Single(i => i.CourseName == "公共衛生學");
        Assert.Equal(J.Done, item.State);
        Assert.Equal("健康保險制度", item.ViaSubstitute!.CourseName);
        Assert.Equal(["健康保險制度"], item.Substitutes);
        Assert.Equal(3m, a.Confirmed);
        Assert.DoesNotContain(a.IncompleteRequired, i => i.CourseName == "公共衛生學");
    }

    [Fact]
    public async Task 依申請學年度找規則_113與115不同()
    {
        var r = new AddOnRig();
        var s113 = r.Student(Im, 112, AddOnType.Minor, Ai, 113);
        var s115 = r.Student(Im, 113, AddOnType.Minor, Ai, 115);

        var a113 = (await r.Progress(s113)).AddOns.Single();
        var a115 = (await r.Progress(s115)).AddOns.Single();

        Assert.Equal((21m, "以下科目六選二"), (a113.Required, a113.Groups.Single().Name));
        Assert.Contains("113 學年度輔系科目表", a113.Applies);
        Assert.Equal((18m, "以下科目六選一"), (a115.Required, a115.Groups.Single().Name));
    }

    [Fact]
    public async Task 該學年度沒有規則_顯示尚未提供並說明目前提供的年度_沒有判定()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Dfin, 112);

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal(AddOnStates.NoRule, a.State);
        Assert.Contains("尚未提供此學年度的輔系科目表", a.Label);
        Assert.Contains(a.Notes, n => n.Contains("113～115"));
        Assert.Equal([113, 114, 115], a.AvailableYears);
        Assert.Null(a.Judge);
        Assert.Null(a.Required);
        Assert.DoesNotContain(new[] { a.Label }.Concat(a.Notes), t => t.Contains("未完成") || t.Contains("已完成"));
    }

    [Fact]
    public async Task 已通過的同一門課修兩次_只算一次()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Cs, 115);
        var s = CsMinor(r);
        var first = await r.Enroll(s, Cs, "計算機概論", CourseStatus.Passed, "114-1");
        r.LegacyRepeat(first, "115-1");

        Assert.Equal(3m, (await r.Progress(s)).AddOns.Single().Confirmed);
    }

    [Fact]
    public async Task 修習中與待確認_各自列出_不算已確認()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Cs, 115);
        var s = CsMinor(r);
        await r.Enroll(s, Cs, "計算機概論", CourseStatus.Passed);
        await r.Enroll(s, Cs, "程式設計", CourseStatus.InProgress, "115-2");
        await r.Enroll(s, Cs, "數位電路", CourseStatus.Unconfirmed);
        await r.Enroll(s, Cs, "作業系統", CourseStatus.Failed);

        var a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal((3m, 3m, 3m), (a.Confirmed, a.InProgress, a.Pending));
        Assert.Equal(J.NotDone, a.RequiredItems.Single(i => i.CourseName == "程式設計").State);
        Assert.Equal("修習中", a.RequiredItems.Single(i => i.CourseName == "程式設計").Note);
        Assert.Equal(J.Pending, a.RequiredItems.Single(i => i.CourseName == "數位電路").State);
        Assert.Contains("未通過", a.RequiredItems.Single(i => i.CourseName == "作業系統").Note);
        Assert.Contains(a.Notes, n => n.Contains("另有 3 學分待確認"));
    }

    [Fact]
    public async Task 不在輔系科目表上的課不計入輔系()
    {
        var r = new AddOnRig();
        var s = CsMinor(r);
        await r.Enroll(s, Cs, "離散數學");   // 資工系科目表的課，但不在輔系規則

        Assert.Equal(0m, (await r.Progress(s)).AddOns.Single().Confirmed);
    }

    #endregion

    #region 本系必修不兼充輔系

    [Fact]
    public async Task 資管學生修工商輔系_會計學不計入輔系_顯示可由替代科目完成()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Ba, 115);
        var s = r.Student(Im, 113, AddOnType.Minor, Ba, 115);
        await r.Enroll(s, null, "會計學(1)");   // 資管的管院共構必修

        var p = await r.Progress(s);
        var a = p.AddOns.Single();
        var item = a.RequiredItems.Single(i => i.CourseName == "會計學(1)");
        Assert.Equal(J.NotDone, item.State);
        Assert.Equal(0m, a.Confirmed);
        Assert.Equal(new[] { "平台策略", "管理數學", "資訊管理" }.OrderBy(x => x, StringComparer.Ordinal), item.Substitutes.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Contains("不能兼充輔系", item.Note);
        Assert.Contains("管理數學", item.Note);
        // 本系必修照原類別採計
        Assert.Equal(3m, AddOnRig.Category(p, "college_required").Confirmed);
        Assert.Equal(0m, AddOnRig.Category(p, "dept_elective").Confirmed);

        // 改修替代科目「管理數學」即可完成該必修
        await r.Enroll(s, Ba, "管理數學");
        item = (await r.Progress(s)).AddOns.Single().RequiredItems.Single(i => i.CourseName == "會計學(1)");
        Assert.Equal((J.Done, "管理數學"), (item.State, item.ViaSubstitute!.CourseName));
    }

    #endregion

    #region 輔系規則的建置與核對

    [Fact]
    public async Task 規則未核對_達到要求仍列為待確認_已確認學分照常顯示()
    {
        var r = new AddOnRig();   // 測試規則預設未核對
        var s = CsMinor(r);
        await r.EnrollAll(s, Cs, "115-1", CsieSeven);

        var a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal(J.Pending, a.Judge);
        Assert.Equal(21m, a.Confirmed);
        Assert.Contains(a.Notes, n => n.Contains("規則尚未核對"));
    }

    [Fact]
    public async Task 原始科目表學分不確定_113工商輔系列為待確認並寫明原因()
    {
        var r = new AddOnRig();
        r.ConfirmMinor(Ba, 113);   // 即使已核對，原表不確定仍待確認
        var s = r.Student(Im, 112, AddOnType.Minor, Ba, 113);

        var a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal(J.Pending, a.Judge);
        Assert.Contains(a.Notes, n => n.Contains("人力資源管理") && n.Contains("2 or 3"));
    }

    [Fact]
    public async Task 規則備註只在說明列出_不檢核()
    {
        var r = new AddOnRig();
        var rule = r.Db.MinorRules.Single(x => x.Department == Cs && x.ApplicationYear == 115);
        rule.Notes = "作業系統 先修：計算機概論";
        r.Db.SaveChanges();

        var a = (await r.Progress(CsMinor(r))).AddOns.Single();
        Assert.Contains(a.Notes, n => n.Contains("原表備註") && n.Contains("先修：計算機概論") && n.Contains("不檢核"));
    }

    #endregion
}
