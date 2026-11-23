using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 學院共構必修類別依適用版本決定是否列出（FR-05、FR-06；change fix-college-core-category）。
/// 並非每個系所都有學院共構必修：工學院的共構課程對學生而言是他系選修。
/// </summary>
public class CollegeCoreCategoryTests
{
    private const int DeptRequiredCourse = 1;
    private const int MisclassifiedCourse = 2;

    /// <summary>沒有學院共構必修的版本（例如工學院系所）：系必修 60、系選修 40（他系承認上限 12）、通識 28。</summary>
    private static RuleSnapshot NoCollegeCore(bool withRequirements = true)
    {
        List<CreditRequirementSnapshot> credits = withRequirements
            ?
            [
                new(CreditCategories.Total, "畢業總學分", 128, null, null, null, true, null),
                new(CreditCategories.DeptRequired, "系必修", 60, null, null, null, true, null),
                new(CreditCategories.DeptElective, "系選修", 40, null, 12, null, true, null),
                new(CreditCategories.GeneralEd, "通識", 28, null, null, null, true, null),
            ]
            : [];
        var classes = new Dictionary<int, CourseClassification>
        {
            [DeptRequiredCourse] = new(CreditCategories.DeptRequired, "系必修", true, null),
            // 資料不一致：課程被分到這個版本沒有的類別
            [MisclassifiedCourse] = new(CreditCategories.CollegeRequired, "學院共構必修", true, null),
        };
        List<RequiredCourseSnapshot> required =
            [new("R-01", DeptRequiredCourse, "工程數學", 3, CreditCategories.DeptRequired, "二上", [])];
        return new RuleSnapshot(withRequirements, withRequirements ? Completeness.Full : Completeness.RequiredOnly, credits, classes, required);
    }

    private static EnrollmentSnapshot E(int id, int courseId, string name, decimal credits, string term,
        DeclaredCategory? cat = null, CourseStatus status = CourseStatus.Passed) =>
        new(id, courseId, name, credits, term, status, cat);

    [Fact]
    public void 沒有共構必修的版本只列系必修_系選修_通識()
    {
        var r = CreditProgressCalculator.Calculate(NoCollegeCore(), []);

        Assert.Equal(
            [CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd],
            r.Categories.Select(c => c.Key));
        Assert.DoesNotContain(r.Categories, c => c.Name.Contains("共構"));
    }

    [Fact]
    public void 規則尚未建置的版本也不出現共構必修()
    {
        // 規則範圍外的系所（沒有規則檔，例如資訊工程學系）沒有任何學分要求：三類都是規則未取得，但不得出現「管院共構必修」
        var r = CreditProgressCalculator.Calculate(NoCollegeCore(withRequirements: false), []);

        Assert.Equal(3, r.Categories.Count);
        Assert.All(r.Categories, c => Assert.Equal(S.RuleMissing, c.State));
        Assert.DoesNotContain(r.Categories, c => c.Key == CreditCategories.CollegeRequired);
        Assert.DoesNotContain(r.Categories, c => c.Name.Contains("管院"));
    }

    [Theory]
    [InlineData(112)]
    [InlineData(113)]
    [InlineData(114)]
    [InlineData(115)]
    public void 資管各年度仍依序列出管院共構必修等四類(int year)
    {
        var r = CreditProgressCalculator.Calculate(ImRuleSet.Load(year).Rules, []);

        Assert.Equal(
            [CreditCategories.CollegeRequired, CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd],
            r.Categories.Select(c => c.Key));
        Assert.Equal("管院共構必修", r.Categories[0].Name);
    }

    [Fact]
    public void 工學院共構課程宣告為他系選修_併入他系承認上限()
    {
        // 共構課不在學生的版本內（課程 Id 沒有採計規則），依宣告採計：3＋3＋3＋3＝12 用滿上限，第五門 3 學分超過上限
        var e = new List<EnrollmentSnapshot>
        {
            E(1, 101, "工學院共構：工程概論", 3, "113-1", DeclaredCategory.OtherDept),
            E(2, 102, "工學院共構：計算機程式", 3, "113-1", DeclaredCategory.OtherDept),
            E(3, 103, "工學院共構：工程倫理", 3, "113-2", DeclaredCategory.OtherDept),
            E(4, 104, "他系選修甲", 3, "113-2", DeclaredCategory.OtherDept),
            E(5, 105, "工學院共構：創意設計", 3, "114-1", DeclaredCategory.OtherDept),
        };

        var r = CreditProgressCalculator.Calculate(NoCollegeCore(), e);
        var elective = r.Categories.Single(c => c.Key == CreditCategories.DeptElective);
        var other = elective.Sub.Single(s => s.Key == CreditProgressCalculator.OtherDeptKey);

        Assert.Equal(12m, elective.Confirmed);
        Assert.Equal(12m, other.Confirmed);
        Assert.Equal(4, elective.Counted.Count);
        var over = elective.NotCounted.Single();
        Assert.Equal("工學院共構：創意設計", over.CourseName);
        Assert.Equal(CreditProgressCalculator.ReasonOverCap, over.Reason);
        Assert.Equal(12m, r.Total.Confirmed);
        Assert.DoesNotContain(r.Categories, c => c.Key == CreditCategories.CollegeRequired);
    }

    [Fact]
    public void 課程被分到版本沒有的類別_列入未分類待確認()
    {
        var e = new List<EnrollmentSnapshot>
        {
            E(1, MisclassifiedCourse, "某學院共構課", 3, "113-1"),
            E(2, DeptRequiredCourse, "工程數學", 3, "113-1"),
        };

        var r = CreditProgressCalculator.Calculate(NoCollegeCore(), e);

        var pending = r.Uncategorized.PendingItems.Single();
        Assert.Equal("某學院共構課", pending.CourseName);
        Assert.Equal(CreditProgressCalculator.ReasonCategoryNotInVersion, pending.Reason);
        Assert.Equal(3m, r.Total.Confirmed);   // 只有工程數學
        Assert.Equal(3m, r.Total.Pending);
        Assert.Equal(3, r.Categories.Count);
    }

    [Fact]
    public void 沒有共構必修的版本_必修清單只有系必修()
    {
        var list = RequiredCourseChecker.Check(NoCollegeCore(), [E(1, DeptRequiredCourse, "工程數學", 3, "113-1")]);

        var item = Assert.Single(list);
        Assert.Equal(CreditCategories.DeptRequired, item.Category);
        Assert.Equal(S.Done, item.State);
        Assert.DoesNotContain(list, i => i.Category == CreditCategories.CollegeRequired);
    }
}
