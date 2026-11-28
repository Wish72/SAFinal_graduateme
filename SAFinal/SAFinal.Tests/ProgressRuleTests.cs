using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>學分採計的狀態分流（BR-03）、T-13、必修檢核 T-04、門檻判定 T-05。</summary>
public class ProgressRuleTests
{
    private static CategoryProgress Cat(CreditProgress r, string key) => r.Categories.Single(c => c.Key == key);

    #region 狀態分流

    [Fact]
    public void 修習中_未通過_尚未確認都不進已確認學分()
    {
        var set = ImRuleSet.Load(113);
        var e = new Scn(set)
            .Add("資料結構", "113-1", CourseStatus.InProgress)
            .Add("電腦網路", "113-1", CourseStatus.Failed)
            .Add("資料庫管理", "113-1", CourseStatus.Unconfirmed).Build();

        var r = CreditProgressCalculator.Calculate(set.Rules, e);
        var dept = Cat(r, CreditCategories.DeptRequired);
        Assert.Equal(0m, dept.Confirmed);
        Assert.Equal(3m, dept.InProgress);
        Assert.Equal(3m, dept.Pending);
        Assert.Equal(0m, r.Total.Confirmed);
        Assert.Equal(CreditProgressCalculator.ReasonFailed, dept.NotCounted.Single().Reason);
        Assert.Equal(CreditProgressCalculator.ReasonUnconfirmed, dept.PendingItems.Single().Reason);
        Assert.Empty(dept.Counted);
    }

    [Fact]
    public void 同課通過兩次只算學期最早的一筆_另一筆待確認()
    {
        var set = ImRuleSet.Load(114);
        // 先建立學期較晚的紀錄，確認以學期而不是建立順序決定
        var e = new Scn(set).Add("資料結構", "114-2").Add("資料結構", "114-1").Build();

        var r = CreditProgressCalculator.Calculate(set.Rules, e);
        var dept = Cat(r, CreditCategories.DeptRequired);
        Assert.Equal(3m, dept.Confirmed);
        Assert.Equal("114-1", dept.Counted.Single().Term);
        var pending = dept.PendingItems.Single();
        Assert.Equal("114-2", pending.Term);
        Assert.Equal(CreditProgressCalculator.ReasonRetake, pending.Reason);
        Assert.Equal(3m, r.Total.Pending);
    }

    [Theory]
    [InlineData("113-1", "113-2", -1)]
    [InlineData("113-2", "113-S", -1)]
    [InlineData("113-S", "114-1", -1)]
    [InlineData("114-1", "113-S", 1)]
    [InlineData("113-2", "113-2", 0)]
    public void 學期排序_學年先於學期_且一二先於暑修(string a, string b, int sign) =>
        Assert.Equal(sign, Math.Sign(TermOrder.Compare(a, b)));

    [Fact]
    public void 體育與全民國防不採計畢業學分_放在uncategorized並說明原因()
    {
        var set = ImRuleSet.Load(112);
        var e = new Scn(set)
            .Ext("體育(一)", 0, "112-1", DeclaredCategory.PhysicalEd)
            .Ext("全民國防", 2, "112-2", DeclaredCategory.Military)
            .Ext("未知課", 2, "112-2", null).Build();

        var r = CreditProgressCalculator.Calculate(set.Rules, e);
        Assert.Equal(0m, r.Total.Confirmed);
        Assert.Equal(2, r.Uncategorized.NotCounted.Count);
        Assert.All(r.Uncategorized.NotCounted, i => Assert.Equal("體育／全民國防不計入畢業學分", i.Reason));
        Assert.Equal("未知課", r.Uncategorized.PendingItems.Single().CourseName);
        Assert.Equal(2m, r.Total.Pending);
    }

    [Fact]
    public void 他系超過上限的說明文字不加多餘小數位()
    {
        var set = ImRuleSet.Load(112);
        var s = new Scn(set);
        for (var i = 1; i <= 5; i++) s.Ext($"他系{i}", 3.0m, $"112-{(i % 2) + 1}", DeclaredCategory.OtherDept);
        var r = CreditProgressCalculator.Calculate(set.Rules, s.Build());
        var other = Cat(r, CreditCategories.DeptElective).Sub.Single(x => x.Key == "other_dept");
        Assert.Equal("已修 15，最多承認 12", other.Note);
    }

    [Fact]
    public void 跨過上限的那門課說明承認了幾學分()
    {
        var set = ImRuleSet.Load(113);
        var e = new Scn(set)
            .Ext("他系A", 5, "113-1", DeclaredCategory.OtherDept).Ext("他系B", 5, "113-1", DeclaredCategory.OtherDept)
            .Ext("他系C", 4, "113-2", DeclaredCategory.OtherDept).Build();
        var elective = Cat(CreditProgressCalculator.Calculate(set.Rules, e), CreditCategories.DeptElective);

        var partial = elective.Counted.Last();
        Assert.Equal("他系C", partial.CourseName);
        Assert.Equal(2m, partial.Credits);
        Assert.Equal("本課 4 學分，僅承認 2 學分", partial.Note);
        var over = elective.NotCounted.Single();
        Assert.Equal(2m, over.Credits);
        Assert.StartsWith(CreditProgressCalculator.ReasonOverCap, over.Reason);
    }

    #endregion

    #region T-13

    [Fact]
    public void T13_F_版本規則尚未核對_所有類別pending_已確認學分照算()
    {
        var set = ImRuleSet.Load(113);
        var rules = set.Rules with { RulesConfirmed = false };
        var e = new Scn(set).Add("資料結構", "113-1").Add("行銷管理", "113-1").Build();

        var r = CreditProgressCalculator.Calculate(rules, e);
        Assert.All(r.Categories, c =>
        {
            Assert.Equal(S.Pending, c.State);
            Assert.Contains("規則尚未核對", c.Notes);
        });
        Assert.All(Cat(r, CreditCategories.DeptElective).Sub, s => Assert.Equal(S.Pending, s.State));
        Assert.Equal(3m, Cat(r, CreditCategories.DeptRequired).Confirmed);
        Assert.Equal(3m, Cat(r, CreditCategories.DeptElective).Confirmed);
        Assert.Equal(6m, r.Total.Confirmed);
    }

    [Fact]
    public void T13_F_版本規則尚未核對_必修檢核也不宣告完成()
    {
        var set = ImRuleSet.Load(113);
        var rules = set.Rules with { RulesConfirmed = false };
        var e = new Scn(set).Add("資料結構", "113-1").Build();
        var items = RequiredCourseChecker.Check(rules, e);
        Assert.All(items, i => Assert.Equal(S.Pending, i.State));
        Assert.Equal(1, items.Count(i => i.EnrollmentId is not null));
    }

    [Fact]
    public void T13_E_只有必修資料的版本_選修類別rule_missing且不出現零除以學分()
    {
        var set = ImRuleSet.Load(113);
        var rules = set.Rules with { Completeness = Completeness.RequiredOnly };
        var e = new Scn(set).Add("資料結構", "113-1").Add("行銷管理", "113-1").Build();

        var r = CreditProgressCalculator.Calculate(rules, e);
        foreach (var key in new[] { CreditCategories.DeptElective, CreditCategories.GeneralEd })
        {
            var c = Cat(r, key);
            Assert.Equal(S.RuleMissing, c.State);
            Assert.Null(c.Required);
            Assert.Null(c.Missing);
        }
        Assert.Empty(Cat(r, CreditCategories.DeptElective).Sub.Where(s => s.State != S.RuleMissing));
        // 必修類別照常判定
        var dept = Cat(r, CreditCategories.DeptRequired);
        Assert.Equal(49m, dept.Required);
        Assert.Equal(S.NotDone, dept.State);
    }

    [Fact]
    public void T13_版本沒有某類別的學分要求_該類別視為rule_missing()
    {
        var set = ImRuleSet.Load(113);
        var rules = set.Rules with { CreditRequirements = set.Rules.CreditRequirements.Where(c => c.Category != CreditCategories.GeneralEd).ToList() };
        var r = CreditProgressCalculator.Calculate(rules, []);
        // 完整度 Full 的版本沒有通識要求 → 不顯示通識這一類（change add-medical-college-curriculum-rules）
        Assert.DoesNotContain(r.Categories, c => c.Key == CreditCategories.GeneralEd);
    }

    [Fact]
    public void 類別規則未確認時帶出原因()
    {
        // 114、115 版通識已改為確認（24 學分）；這裡用一份把通識標為未確認的規則驗證「帶出 pendingReason」的行為
        var rules = ImRuleSet.Load(114).Rules;
        var unconfirmed = rules with
        {
            CreditRequirements = rules.CreditRequirements
                .Select(c => c.Category == CreditCategories.GeneralEd ? c with { RuleConfirmed = false, PendingReason = "通識各領域學分待通識中心規定確認" } : c)
                .ToList(),
        };
        var ge = Cat(CreditProgressCalculator.Calculate(unconfirmed, []), CreditCategories.GeneralEd);
        Assert.Equal(S.Pending, ge.State);
        Assert.Contains("通識各領域學分待通識中心規定確認", ge.Notes);
    }

    [Fact]
    public void 通識規則已確認_114版沒有紀錄時為未完成_要求24()
    {
        var ge = Cat(CreditProgressCalculator.Calculate(ImRuleSet.Load(114).Rules, []), CreditCategories.GeneralEd);
        Assert.Equal(S.NotDone, ge.State);
        Assert.Equal(24m, ge.Required);
    }

    #endregion

    #region T-04 必修檢核

    private static RuleSnapshot MgmtRules(IReadOnlyList<SubstituteSnapshot> subs, bool confirmed = true) =>
        new(confirmed, Completeness.Full, [], new Dictionary<int, CourseClassification>(),
            [new RequiredCourseSnapshot("R-10", 10, "管理學", 3, CreditCategories.DeptRequired, "二上", subs)]);

    private static EnrollmentSnapshot Enr(int id, int courseId, string name, CourseStatus status, string term = "112-1") =>
        new(id, courseId, name, 3, term, status, null);

    [Fact]
    public void T04_已通過企業概論_沒修管理學_無替代規則_管理學not_done()
    {
        var enrollments = new[] { Enr(1, 20, "企業概論", CourseStatus.Passed) };
        var item = RequiredCourseChecker.Check(MgmtRules([]), enrollments).Single();
        Assert.Equal(S.NotDone, item.State);
        Assert.Null(item.EnrollmentId);
        Assert.Null(item.ViaSubstitute);
        Assert.Equal("管理學", item.CourseName);
        Assert.Equal("企業概論", enrollments[0].CourseName); // 修課紀錄不被改寫
    }

    [Fact]
    public void T04_有已確認的替代規則_done且viaSubstitute有值()
    {
        var subs = new[] { new SubstituteSnapshot(20, "企業概論", true, "抵修清單第3點") };
        var item = RequiredCourseChecker.Check(MgmtRules(subs), [Enr(7, 20, "企業概論", CourseStatus.Passed, "113-1")]).Single();
        Assert.Equal(S.Done, item.State);
        Assert.Equal(new SubstituteUsed("企業概論", "抵修清單第3點"), item.ViaSubstitute);
        Assert.Equal(7, item.EnrollmentId);
        Assert.Equal("113-1", item.Term);
    }

    [Fact]
    public void T04_有未確認的替代規則_pending()
    {
        var subs = new[] { new SubstituteSnapshot(20, "企業概論", false, "待系辦確認") };
        var item = RequiredCourseChecker.Check(MgmtRules(subs), [Enr(7, 20, "企業概論", CourseStatus.Passed)]).Single();
        Assert.Equal(S.Pending, item.State);
        Assert.Null(item.ViaSubstitute);
        Assert.Contains("企業概論", item.Note);
    }

    [Fact]
    public void 必修本身的各種紀錄狀態()
    {
        var rules = MgmtRules([]);
        var done = RequiredCourseChecker.Check(rules, [Enr(1, 10, "管理學", CourseStatus.Passed, "112-2")]).Single();
        Assert.Equal((S.Done, 1, "112-2"), (done.State, done.EnrollmentId, done.Term));

        var unconfirmed = RequiredCourseChecker.Check(rules, [Enr(1, 10, "管理學", CourseStatus.Unconfirmed)]).Single();
        Assert.Equal(S.Pending, unconfirmed.State);

        var inProgress = RequiredCourseChecker.Check(rules, [Enr(1, 10, "管理學", CourseStatus.InProgress)]).Single();
        Assert.Equal(S.NotDone, inProgress.State);
        Assert.Equal("修習中", inProgress.Note);

        var failed = RequiredCourseChecker.Check(rules, [Enr(1, 10, "管理學", CourseStatus.Failed)]).Single();
        Assert.Equal(S.NotDone, failed.State);
    }

    [Fact]
    public void 必修清單照科目表逐門列出()
    {
        var set = ImRuleSet.Load(114);
        var items = RequiredCourseChecker.Check(set.Rules, new Scn(set).Add("企業概論", "114-1").Build());
        Assert.Equal(20, items.Count);
        Assert.Equal(1, items.Count(i => i.State == S.Done));
        Assert.Equal("企業概論", items.Single(i => i.State == S.Done).CourseName);
    }

    #endregion

    // T-05 門檻判定（體育、深耕、英檢）見 CommonRuleTests。
}
