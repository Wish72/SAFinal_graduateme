using SAFinal.Server.Models;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using J = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>change add-double-major-and-minor 任務 4.3：雙主修評估（add-on-study「雙主修要求取自加修學系的系必修」「雙主修進度判定」）。</summary>
public class DoubleMajorProgressTests
{
    private const string Im = "資訊管理學系", Cs = "資訊工程學系";

    private static Student DoubleMajor(AddOnRig r, int curriculumYear, int admission = 113) => r.Student(Im, admission, AddOnType.DoubleMajor, Cs, 115, curriculumYear);

    [Fact]
    public async Task 依學生選擇的年度_要求為該年度資工系必修_頂端顯示採用的科目表()
    {
        var r = new AddOnRig();
        var s = DoubleMajor(r, 114);

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal(("雙主修", "ok", 114), (a.Type, a.State, a.CurriculumYear));
        Assert.Equal("適用：資訊工程學系 114 學年度入學必選修科目表（系必修）", a.Applies);
        Assert.Equal(64m, a.Required);   // 資工 114 系必修 64 學分
        Assert.Equal(26, a.RequiredItems.Count);
        Assert.Contains(a.RequiredItems, i => i.CourseName == "計算機概論");
        Assert.All(a.RequiredItems, i => Assert.Equal(J.NotDone, i.State));
        Assert.Contains(a.Notes, n => n.Contains("以學校核定為準"));
    }

    [Fact]
    public async Task 改選年度並儲存後_重新計算_依新年度版本重新判定()
    {
        var r = new AddOnRig();
        r.Rig.Confirm(Cs, 113);
        r.Rig.Confirm(Cs, 114);
        var s = DoubleMajor(r, 114);
        await r.EnrollCourse(s, Cs, "計算機概論");   // 114 版本的課名；113 版本叫「計算機概論(1)」

        var a = (await r.Progress(s)).AddOns.Single();
        Assert.Equal(3m, a.Confirmed);
        Assert.Equal(J.Done, a.RequiredItems.Single(i => i.CourseName == "計算機概論").State);

        s.DoubleMajorCurriculumYear = 113;
        r.Db.SaveChanges();
        a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal(113, a.CurriculumYear);
        Assert.Equal(63m, a.Required);                       // 資工 113 系必修 63 學分
        Assert.Equal(0m, a.Confirmed);                       // 已通過的「計算機概論」不是 113 版本的必修
        Assert.DoesNotContain(a.RequiredItems, i => i.CourseName == "計算機概論");
        Assert.Contains(a.RequiredItems, i => i.CourseName == "計算機概論(1)" && i.State == J.NotDone);
        Assert.Contains("113 學年度入學必選修科目表", a.Applies);
    }

    [Fact]
    public async Task 部分完成_已通過資工系必修30學分_逐門列出尚未完成的必修()
    {
        var r = new AddOnRig();
        r.Rig.Confirm(Cs, 114);
        var s = DoubleMajor(r, 114);
        // 十門 3 學分的必修
        await r.EnrollCourses(s, Cs, "115-1", "計算機概論", "程式設計", "離散數學", "數位電路", "工程數學", "資料結構與演算法", "計算機組織", "線性代數", "系統程式", "演算法設計");

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal((64m, 30m, 34m), (a.Required, a.Confirmed, a.Missing));
        Assert.Equal(J.NotDone, a.Judge);
        Assert.Equal(16, a.IncompleteRequired.Count);
        Assert.DoesNotContain(a.IncompleteRequired, i => i.CourseName == "程式設計");
    }

    [Fact]
    public async Task 不自動免修_本系已通過同名必修_加修學系的該門仍是未修並附免修說明()
    {
        var r = new AddOnRig();
        r.Rig.Confirm(Cs, 114);
        var s = DoubleMajor(r, 114);
        await r.Enroll(s, null, "計算機概論");   // 資管系的本系必修「計算機概論」

        var p = await r.Progress(s);
        var item = p.AddOns.Single().RequiredItems.Single(i => i.CourseName == "計算機概論");

        Assert.Equal(J.NotDone, item.State);
        Assert.Contains("經加修學系系主任同意得免修", item.Note);
        Assert.Equal(0m, p.AddOns.Single().Confirmed);
        Assert.Equal(J.Done, p.Required.Single(x => x.CourseName == "計算機概論").State);   // 本系必修不受影響
    }

    [Fact]
    public async Task 修習中的雙主修必修_列在修習中學分_判定未完成()
    {
        var r = new AddOnRig();
        r.Rig.Confirm(Cs, 114);
        var s = DoubleMajor(r, 114);
        await r.EnrollCourse(s, Cs, "作業系統", CourseStatus.InProgress, "115-2");

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal((0m, 3m), (a.Confirmed, a.InProgress));
        Assert.Equal(J.NotDone, a.Judge);
    }

    [Fact]
    public async Task 全部必修完成_顯示已完成()
    {
        var r = new AddOnRig();
        r.Rig.Confirm(Cs, 114);
        var s = DoubleMajor(r, 114);
        var ids = r.Db.RequiredCourseRequirements
            .Where(q => q.CurriculumVersion.Department == Cs && q.CurriculumVersion.DocumentYear == 114 && q.Category == CreditCategories.DeptRequired)
            .Select(q => q.CourseId).ToList();
        foreach (var id in ids) await r.EnrollCourseId(s, id);

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal(J.Done, a.Judge);
        Assert.Equal((64m, 64m, 0m), (a.Required, a.Confirmed, a.Missing));
    }

    [Fact]
    public async Task 加修學系版本未核對_判定待確認_已確認學分照算()
    {
        var r = new AddOnRig();   // 資工 114 版本預設未核對
        var s = DoubleMajor(r, 114);
        await r.EnrollCourse(s, Cs, "作業系統");

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal(J.Pending, a.Judge);
        Assert.Equal(3m, a.Confirmed);
        Assert.Contains(a.Notes, n => n.Contains("尚未核對"));
    }

    [Fact]
    public async Task 所選年度已不支援_顯示尚未支援並提示重新選擇_沒有判定()
    {
        var r = new AddOnRig();
        var s = DoubleMajor(r, 110);

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal(AddOnStates.UnsupportedYear, a.State);
        Assert.Contains("尚未支援此年度", a.Label);
        Assert.Contains(a.Notes, n => n.Contains("基本資料"));
        Assert.Null(a.Judge);
        Assert.Empty(a.RequiredItems);
        Assert.DoesNotContain(new[] { a.Label }.Concat(a.Notes), t => t.Contains("未完成") || t.Contains("已完成"));
    }

    [Fact]
    public async Task 沿用年度_說明沿用的版本()
    {
        var r = new AddOnRig();
        // 機械系 115 沿用 114；以機械系作加修學系
        var s = r.Student(Im, 113, AddOnType.DoubleMajor, "機械工程學系", 115, 115);

        var a = (await r.Progress(s)).AddOns.Single();

        Assert.Equal("ok", a.State);
        Assert.Contains("114 學年度入學必選修科目表", a.Applies);
        Assert.Contains(a.Notes, n => n.Contains("沿用 114"));
    }
}
