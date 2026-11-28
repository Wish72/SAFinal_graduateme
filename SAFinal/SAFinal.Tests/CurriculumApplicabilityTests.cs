using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using Rig = SAFinal.Tests.Support.RealSeedRig;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 支援年度改由適用對照決定、版本沒有的類別不顯示、總學分待確認註記
/// （change add-medical-college-curriculum-rules，tasks 3.1、3.3、3.4）。
/// </summary>
public class CurriculumApplicabilityTests
{
    private static Student WithProgram(Student s, string department, string program, string? studyMode = null)
    {
        s.Department = department; s.Program = program; s.StudyMode = studyMode;
        return s;
    }

    #region 3.1 支援年度由對照決定

    [Fact]
    public async Task 醫學系110是長學制在校生_適用110版_不顯示尚未支援()
    {
        var rig = new Rig();
        var a = await new CurriculumResolver(rig.Db).ResolveAsync(rig.Student("醫學系", 110));
        Assert.Equal(ApplicabilityStates.Ok, a.State);
        Assert.Equal(110, a.DocumentYear);
        Assert.Contains("110 學年度入學必選修科目表", a.Label);
    }

    [Fact]
    public async Task 醫學系109不在範圍_尚未支援並列出110到115()
    {
        var rig = new Rig();
        var resolver = new CurriculumResolver(rig.Db);
        var s = rig.Student("醫學系", 109);

        var a = await resolver.ResolveAsync(s);
        Assert.Equal(ApplicabilityStates.UnsupportedYear, a.State);
        Assert.Contains("尚未支援", a.Label);
        Assert.Contains(a.Notes, n => n.Contains("本系目前提供 110～115 學年度入學的科目表"));

        var en = await TestCulture.EnAsync(() => resolver.ResolveAsync(s));
        Assert.Contains(en.Notes, n => n.Contains("110 to 115"));
    }

    [Fact]
    public async Task 資管111與116都是尚未支援_註記範圍是112到115()
    {
        var rig = new Rig();
        var resolver = new CurriculumResolver(rig.Db);
        foreach (var year in new[] { 111, 116 })
        {
            var a = await resolver.ResolveAsync(rig.Student("資訊管理學系", year));
            Assert.Equal(ApplicabilityStates.UnsupportedYear, a.State);
            Assert.Contains(a.Notes, n => n.Contains("112～115"));
            Assert.Null(a.CurriculumVersionId);
        }
    }

    [Fact]
    public async Task 完全沒有對照的系所仍是no_assignment()
    {
        var rig = new Rig();
        var s = rig.Student("資訊管理學系", 115);
        s.Department = "不存在學系";
        var a = await new CurriculumResolver(rig.Db).ResolveAsync(s);
        Assert.Equal(ApplicabilityStates.NoAssignment, a.State);
        Assert.Empty(a.Notes);
    }

    [Fact]
    public async Task 中醫109單雙主修_未選修讀方式是need_study_mode_選了就適用109版()
    {
        var rig = new Rig();
        var resolver = new CurriculumResolver(rig.Db);

        var none = await resolver.ResolveAsync(rig.Student("中醫學系", 109));
        Assert.Equal(ApplicabilityStates.NeedStudyMode, none.State);

        var dual = await resolver.ResolveAsync(WithProgram(rig.Student("中醫學系", 109), "中醫學系", "學士班", "雙主修"));
        Assert.Equal(ApplicabilityStates.Ok, dual.State);
        Assert.Equal(109, dual.DocumentYear);
        var single = await resolver.ResolveAsync(WithProgram(rig.Student("中醫學系", 109), "中醫學系", "學士班", "單主修"));
        Assert.Equal(ApplicabilityStates.Ok, single.State);
        Assert.NotEqual(dual.CurriculumVersionId, single.CurriculumVersionId);
    }

    [Fact]
    public async Task 護理學士後只看學士後的年度範圍()
    {
        var rig = new Rig();
        var resolver = new CurriculumResolver(rig.Db);
        var ok = await resolver.ResolveAsync(WithProgram(rig.Student("護理學系", 115), "護理學系", "學士後"));
        Assert.Equal(ApplicabilityStates.Ok, ok.State);

        var bad = await resolver.ResolveAsync(WithProgram(rig.Student("護理學系", 111), "護理學系", "學士後"));
        Assert.Equal(ApplicabilityStates.UnsupportedYear, bad.State);
        Assert.Contains(bad.Notes, n => n.Contains("112～115"));
    }

    #endregion

    #region 3.3 版本沒有的類別不顯示

    private static RuleSnapshot Rules(Completeness completeness, params string[] categories)
    {
        var all = new Dictionary<string, (string Name, decimal Min)>
        {
            [CreditCategories.CollegeRequired] = ("學院共構必修", 10),
            [CreditCategories.DeptRequired] = ("系必修", 40),
            [CreditCategories.DeptElective] = ("系選修", 30),
            [CreditCategories.GeneralEd] = ("通識", 20),
        };
        var credits = categories.Select(c => new CreditRequirementSnapshot(c, all[c].Name, all[c].Min, null, null, null, true, null)).ToList();
        credits.Insert(0, new CreditRequirementSnapshot(CreditCategories.Total, "畢業總學分", credits.Sum(c => c.MinCredits), null, null, null, true, null));
        return new RuleSnapshot(true, completeness, credits, new Dictionary<int, CourseClassification>(), []);
    }

    [Fact]
    public void 沒有通識的版本不顯示通識_也不併入全校共同的通識學分()
    {
        var rules = Rules(Completeness.Full, CreditCategories.DeptRequired, CreditCategories.DeptElective);
        // 全校共同頁有通識結果（空群組代表沒有任何子項），版本沒有通識時仍不得出現這一類
        var r = CreditProgressCalculator.Calculate(rules, [], new GeneralEdResult("ge-test", []));
        Assert.Equal([CreditCategories.DeptRequired, CreditCategories.DeptElective], r.Categories.Select(c => c.Key));
        Assert.Equal(70m, r.Total.Required);
    }

    [Fact]
    public void 版本只列有學分要求的類別_照固定順序()
    {
        var rules = Rules(Completeness.Full, CreditCategories.CollegeRequired, CreditCategories.DeptRequired, CreditCategories.GeneralEd);
        var r = CreditProgressCalculator.Calculate(rules, []);
        Assert.Equal([CreditCategories.CollegeRequired, CreditCategories.DeptRequired, CreditCategories.GeneralEd], r.Categories.Select(c => c.Key));
        Assert.All(r.Categories, c => Assert.NotEqual(S.RuleMissing, c.State));
    }

    [Fact]
    public void 沒有任何類別要求的版本_維持固定集合_規則未取得()
    {
        var r = CreditProgressCalculator.Calculate(Rules(Completeness.Full), []);
        Assert.Equal([CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd], r.Categories.Select(c => c.Key));
        Assert.All(r.Categories, c => Assert.Equal(S.RuleMissing, c.State));
    }

    [Fact]
    public void RequiredOnly的版本仍是固定集合_選修與通識顯示規則未取得()
    {
        var rules = Rules(Completeness.RequiredOnly, CreditCategories.DeptRequired);
        var r = CreditProgressCalculator.Calculate(rules, []);
        Assert.Equal([CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd], r.Categories.Select(c => c.Key));
        Assert.Equal(S.RuleMissing, r.Categories.Single(c => c.Key == CreditCategories.DeptElective).State);
        Assert.Equal(S.RuleMissing, r.Categories.Single(c => c.Key == CreditCategories.GeneralEd).State);
        Assert.NotEqual(S.RuleMissing, r.Categories.Single(c => c.Key == CreditCategories.DeptRequired).State);
    }

    [Fact]
    public void 版本沒有系選修時_自填的他系課列為未分類待確認而不是例外()
    {
        var rules = Rules(Completeness.Full, CreditCategories.DeptRequired, CreditCategories.GeneralEd);
        var e = new EnrollmentSnapshot(1, 1, "他系課", 2, "115-1", CourseStatus.Passed, DeclaredCategory.OtherDept);
        var r = CreditProgressCalculator.Calculate(rules, [e]);
        Assert.Equal(0m, r.Total.Confirmed);
        Assert.Single(r.Uncategorized.PendingItems);
    }

    #endregion

    #region 3.4 畢業總學分待確認註記

    [Fact]
    public async Task 電機115頂端註明畢業總學分待確認_原因寫明133與129不符()
    {
        var rig = new Rig();
        var s = rig.Student("電機工程學系", 115);
        var p = await rig.Progress.GetAsync(s);
        var note = Assert.Single(p.Applicability.Notes, n => n.StartsWith("畢業總學分待確認："));
        Assert.Contains("133", note);
        Assert.Contains("129", note);
    }

    [Fact]
    public async Task 英文介面的總學分待確認註記()
    {
        var rig = new Rig();
        var s = rig.Student("電機工程學系", 115);
        var a = await TestCulture.EnAsync(() => new CurriculumResolver(rig.Db).ResolveAsync(s));
        Assert.Contains(a.Notes, n => n.StartsWith("Total graduation credits pending confirmation:"));
    }

    [Fact]
    public async Task 總學分已確認的版本沒有待確認註記()
    {
        var rig = new Rig();
        var a = await new CurriculumResolver(rig.Db).ResolveAsync(rig.Student("資訊管理學系", 115));
        Assert.DoesNotContain(a.Notes, n => n.Contains("畢業總學分待確認"));
    }

    #endregion
}
