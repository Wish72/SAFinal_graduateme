using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>change add-double-major-and-minor 任務 4.4：加修課程在本系學分的採計（credit-progress「加修課程在本系的採計」五個情境）。</summary>
public class AddOnCreditTests
{
    private const string Im = "資訊管理學系", Cs = "資訊工程學系", Dfin = "數位金融科技學系";

    private static CreditSub Sub(ProgressResponse p, string key) => AddOnRig.Category(p, "dept_elective").Sub.Single(x => x.Key == key);

    [Fact]
    public async Task 輔系課算本系選修_計入本系選修下限_不計入他系承認上限()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 114);
        var created = await r.Enroll(s, Cs, "作業系統");

        var p = await r.Progress(s);
        var elective = AddOnRig.Category(p, "dept_elective");

        Assert.Equal(3m, elective.Confirmed);
        Assert.Equal(3m, Sub(p, CreditProgressCalculator.InDeptKey).Confirmed);
        Assert.Equal(0m, Sub(p, CreditProgressCalculator.OtherDeptKey).Confirmed);
        Assert.Contains(elective.Counted, i => i.CourseName == "作業系統");
        Assert.Equal(3m, p.Credits!.Total.Confirmed);
        Assert.Equal(CourseStatus.Passed, created.Status);
    }

    [Fact]
    public async Task 不在輔系科目表的課_照常計入他系選修_受承認上限限制()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 114);
        await r.Enroll(s, Cs, "離散數學");   // 資工系科目表的課，但不在輔系規則

        var p = await r.Progress(s);

        Assert.Equal(3m, Sub(p, CreditProgressCalculator.OtherDeptKey).Confirmed);
        Assert.Equal(0m, Sub(p, CreditProgressCalculator.InDeptKey).Confirmed);
    }

    [Fact]
    public async Task 輔系課修習中_算本系選修的修習中學分()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 114);
        await r.Enroll(s, Cs, "作業系統", CourseStatus.InProgress, "115-2");

        var elective = AddOnRig.Category(await r.Progress(s), "dept_elective");

        Assert.Equal((0m, 3m), (elective.Confirmed, elective.InProgress));
    }

    [Fact]
    public async Task 雙主修課不計入本系_系選修與畢業總學分都不含_並列在不計入畢業學分()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 114, 114);
        await r.Enroll(s, Cs, "作業系統");

        var p = await r.Progress(s);
        var elective = AddOnRig.Category(p, "dept_elective");

        Assert.Equal(3m, p.AddOns.Single().Confirmed);   // 計入雙主修進度（版本未核對時判定待確認，已確認學分照算）
        Assert.Equal(0m, elective.Confirmed);
        Assert.Equal(0m, p.Credits!.Total.Confirmed);
        var notCounted = Assert.Single(p.Credits.Uncategorized.NotCounted);
        Assert.Equal("作業系統", notCounted.CourseName);
        Assert.Contains("雙主修學分", notCounted.Reason);
        Assert.Contains("本系畢業學分以外加修", notCounted.Reason);
    }

    [Fact]
    public async Task 雙主修的非必修課_照常計入他系選修_受承認上限限制()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 114, 114);
        await r.EnrollCourse(s, Cs, "作業系統實務");   // 資工 114 的系選修

        var p = await r.Progress(s);

        Assert.Equal(3m, Sub(p, CreditProgressCalculator.OtherDeptKey).Confirmed);
        Assert.Equal(3m, AddOnRig.Category(p, "dept_elective").Confirmed);
        Assert.Equal(0m, p.AddOns.Single().Confirmed);
    }

    [Fact]
    public async Task 雙主修專用課的重修紀錄_同樣不計入本系()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 114, 114);
        var first = await r.EnrollCourse(s, Cs, "作業系統", CourseStatus.Passed, "114-1");
        r.LegacyRepeat(first, "115-1");

        var p = await r.Progress(s);

        Assert.Equal(3m, p.AddOns.Single().Confirmed);
        Assert.Equal(2, p.Credits!.Uncategorized.NotCounted.Count(i => i.Reason!.Contains("雙主修學分")));
        Assert.Equal(0m, AddOnRig.Category(p, "dept_elective").Confirmed);
        Assert.Equal(0m, p.Credits.Total.Confirmed);
    }

    [Fact]
    public async Task 輔系規則不存在_加修學系的課依原規則計入他系選修()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Dfin, 112);   // 112 學年度數金沒有規則
        var pick = (await r.Rig.Courses.GetCoursesAsync(s, Dfin)).First(c => !c.InOwnVersion && c.Credits > 0);
        await r.Enrollments.CreateAsync(s, new SAFinal.Server.Services.EnrollmentCreateRequest(pick.CourseId, null, "115-1", CourseStatus.Passed));

        var p = await r.Progress(s);

        Assert.Equal(AddOnStates.NoRule, p.AddOns.Single().State);
        Assert.Equal(pick.Credits, Sub(p, CreditProgressCalculator.OtherDeptKey).Confirmed);
        Assert.Equal(0m, Sub(p, CreditProgressCalculator.InDeptKey).Confirmed);
    }

    [Fact]
    public async Task 雙主修所選年度不支援_找不到要求_加修學系的課依原規則採計()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 115, 110);
        await r.Enroll(s, Cs, "作業系統");

        var p = await r.Progress(s);

        Assert.Equal(AddOnStates.UnsupportedYear, p.AddOns.Single().State);
        Assert.Equal(3m, Sub(p, CreditProgressCalculator.OtherDeptKey).Confirmed);
        Assert.Empty(p.Credits!.Uncategorized.NotCounted);
    }

    [Fact]
    public void 計算器_沒有加修上下文時與原本結果相同()
    {
        // 既有學分測試涵蓋；這裡確認空上下文不改變任何一筆的採計
        var rules = new RuleSnapshot(true, Completeness.Full, [], new Dictionary<int, CourseClassification>(), []);
        var enrollments = new[] { new EnrollmentSnapshot(1, 7, "某課", 3, "115-1", CourseStatus.Passed, DeclaredCategory.OtherDept) };
        var a = CreditProgressCalculator.Calculate(rules, enrollments);
        var b = CreditProgressCalculator.Calculate(rules, enrollments, null, AddOnContext.Empty);
        Assert.Equal(a.Total, b.Total);
        Assert.Equal(a.Uncategorized.PendingItems.Count, b.Uncategorized.PendingItems.Count);
    }
}
