using SAFinal.Server.Models;
using SAFinal.Server.Services.Seeding;
using Xunit;

namespace SAFinal.Tests;

/// <summary>任務 1.1、1.2：規則檔的學分自洽檢查（純函式）與 Data/Seed 下所有規則檔的資料檢查。</summary>
public class CurriculumRuleValidatorTests
{
    /// <summary>通過所有檢查的最小版本：3＋5＋4＋3＝15；系選修 4＝本系 3＋他系 1；系必修 5＝2＋3；管院共構 3。</summary>
    private static CurriculumRuleVersion Good() => new()
    {
        DocumentYear = 115,
        CreditRequirements =
        [
            new() { Category = "total", Name = "畢業總學分", MinCredits = 15 },
            new() { Category = "college_required", Name = "管院共構必修", MinCredits = 3 },
            new() { Category = "dept_required", Name = "系必修", MinCredits = 5 },
            new() { Category = "dept_elective", Name = "系選修", MinCredits = 4, InDeptMinCredits = 3, OtherDeptCap = 1 },
            new() { Category = "general_ed", Name = "通識", MinCredits = 3 },
        ],
        RequiredCourses =
        [
            new() { Code = "R-01", Category = "college_required", Name = "統計學", Credits = 3 },
            new() { Code = "R-02", Category = "dept_required", Name = "甲", Credits = 2 },
            new() { Code = "R-03", Category = "dept_required", Name = "乙", Credits = 3 },
        ],
        Substitutions = [new() { RequiredCode = "R-03", Name = "乙替代", Credits = 3, Basis = "科目表備註", RuleConfirmed = true }],
    };

    [Fact]
    public void 全部通過_沒有錯誤也沒有警告()
    {
        var r = CurriculumRuleValidator.Validate(Good(), "測試系");
        Assert.True(r.IsValid);
        Assert.Empty(r.Errors);
        Assert.Empty(r.Warnings);
        Assert.Empty(r.InconsistentCategories);
    }

    [Fact]
    public void 各類合計不等於總學分_錯誤()
    {
        var v = Good();
        v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 28;   // 例如 OCR 把 128 讀成 28
        var r = CurriculumRuleValidator.Validate(v, "測試系");
        Assert.False(r.IsValid);
        Assert.Contains(r.Errors, e => e.Contains("合計 15") && e.Contains("總學分 28"));
    }

    [Fact]
    public void 系選修不等於本系下限加他系上限_錯誤()
    {
        var v = Good();
        v.CreditRequirements.Single(c => c.Category == "dept_elective").OtherDeptCap = 2;   // 3＋2≠4
        var r = CurriculumRuleValidator.Validate(v);
        Assert.Contains(r.Errors, e => e.Contains("系選修要求 4") && e.Contains("本系下限 3") && e.Contains("他系上限 2"));
    }

    [Fact]
    public void 系選修只有其中一項時不檢查拆分()
    {
        var v = Good();
        v.CreditRequirements.Single(c => c.Category == "dept_elective").OtherDeptCap = null;
        Assert.True(CurriculumRuleValidator.Validate(v).IsValid);
    }

    [Theory]
    [InlineData("college_required")]
    [InlineData("dept_required")]
    public void 必修課學分合計不等於類別要求_錯誤(string category)
    {
        var v = Good();
        v.RequiredCourses.First(r => r.Category == category).Credits += 1;
        // 同時讓總學分仍對得起來，單獨驗證必修合計這一項
        v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 15;
        var r = CurriculumRuleValidator.Validate(v);
        Assert.Contains(r.Errors, e => e.Contains(category) && e.Contains("必修課學分合計"));
    }

    /// <summary>系選修有領域「甲領域」的課程 3 學分，加上子條件至少 3 學分的合法版本。</summary>
    private static CurriculumRuleVersion WithSub(int minCredits = 3)
    {
        var v = Good();
        v.Electives = [new() { Name = "甲課", Credits = 3, Domain = "甲領域" }];
        v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements = [new() { Domain = "甲領域", MinCredits = minCredits }];
        return v;
    }

    [Fact]
    public void 領域子條件合法_通過()
    {
        Assert.True(CurriculumRuleValidator.Validate(WithSub()).IsValid);
    }

    [Fact]
    public void 領域子條件放在系選修以外的類別_錯誤()
    {
        var v = WithSub();
        v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements.Clear();
        v.CreditRequirements.Single(c => c.Category == "dept_required").SubRequirements = [new() { Domain = "甲領域", MinCredits = 1 }];
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("只能放在系選修"));
    }

    [Fact]
    public void 領域子條件的領域沒有出現在選修課程_錯誤()
    {
        var v = WithSub();
        v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements[0].Domain = "系管理五選二";
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("系管理五選二") && e.Contains("沒有出現"));
    }

    [Fact]
    public void 領域課程學分合計不足子條件要求_錯誤()
    {
        var v = WithSub(minCredits: 4);   // 該領域只有 3 學分
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("甲領域") && e.Contains("永遠達不到"));
    }

    [Fact]
    public void 子條件學分大於本系選修下限_錯誤()
    {
        var v = WithSub();
        v.Electives.Add(new() { Name = "乙課", Credits = 3, Domain = "甲領域" });   // 領域合計 6，夠
        v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements[0].MinCredits = 4;   // 本系下限只有 3
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("大於本系選修下限"));
    }

    [Fact]
    public void 必修編號重複_錯誤()
    {
        var v = Good();
        v.RequiredCourses[2].Code = "R-02";
        var r = CurriculumRuleValidator.Validate(v);
        Assert.Contains(r.Errors, e => e.Contains("必修編號 R-02 重複"));
    }

    [Fact]
    public void 替代規則指向不存在的必修_錯誤()
    {
        var v = Good();
        v.Substitutions[0].RequiredCode = "R-99";
        var r = CurriculumRuleValidator.Validate(v);
        Assert.Contains(r.Errors, e => e.Contains("R-99"));
    }

    [Fact]
    public void 類別代號不是已知值_錯誤()
    {
        var v = Good();
        v.CreditRequirements.Single(c => c.Category == "general_ed").Category = "gen_ed";
        var r = CurriculumRuleValidator.Validate(v);
        Assert.Contains(r.Errors, e => e.Contains("gen_ed"));

        var v2 = Good();
        v2.RequiredCourses[0].Category = "dept_elective";   // 必修課只能是兩個必修類別
        Assert.Contains(CurriculumRuleValidator.Validate(v2).Errors, e => e.Contains("不是必修類別"));
    }

    [Fact]
    public void 沒有畢業總學分_錯誤()
    {
        var v = Good();
        v.CreditRequirements.RemoveAll(c => c.Category == "total");
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("total"));
    }

    [Fact]
    public void consistencyException_數字錯誤降為警告_並記下對不起來的類別()
    {
        var v = Good();
        v.ConsistencyException = "原始科目表總學分標示有誤";
        v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 28;
        v.CreditRequirements.Single(c => c.Category == "dept_elective").OtherDeptCap = 2;

        var r = CurriculumRuleValidator.Validate(v, "測試系");
        Assert.True(r.IsValid);
        Assert.Empty(r.Errors);
        Assert.Equal(2, r.Warnings.Count);
        Assert.Contains(r.Warnings, w => w.Contains("consistencyException"));
        Assert.Equal(new[] { "dept_elective", "total" }, r.InconsistentCategories.Order().ToArray());
    }

    [Fact]
    public void consistencyException_結構錯誤仍是錯誤()
    {
        var v = Good();
        v.ConsistencyException = "說明";
        v.RequiredCourses[2].Code = "R-02";
        Assert.False(CurriculumRuleValidator.Validate(v).IsValid);
    }

    [Fact]
    public void 標已核對但缺核對者或日期_只警告()
    {
        var v = Good();
        v.RulesConfirmed = true;
        var r = CurriculumRuleValidator.Validate(v);
        Assert.True(r.IsValid);
        Assert.Contains(r.Warnings, w => w.Contains("已核對"));

        v.ReviewedBy = "組員";
        v.ReviewedOn = new DateOnly(2026, 11, 16);
        Assert.Empty(CurriculumRuleValidator.Validate(v).Warnings);
    }

    /// <summary>任務 1.2：Data/Seed 下每個規則檔（curriculum-*.json，不含 curriculum-sources.json）的每個版本都通過自洽檢查。</summary>
    [Fact]
    public void 種子目錄下每個規則檔的每個版本都通過自洽檢查()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Data", "Seed");
        var files = CurriculumRuleFile.FindAll(dir);
        Assert.NotEmpty(files);
        Assert.DoesNotContain(files, f => Path.GetFileName(f) == "curriculum-sources.json");

        foreach (var path in files)
        {
            var file = CurriculumRuleFile.Load(path);
            Assert.False(string.IsNullOrWhiteSpace(file.Department), $"{Path.GetFileName(path)} 沒有 department");
            Assert.NotEmpty(file.Versions);
            foreach (var (year, result) in CurriculumRuleValidator.ValidateFile(file))
                Assert.True(result.IsValid, $"{Path.GetFileName(path)} {year}：" + string.Join("；", result.Errors));
        }
    }

    [Fact]
    public void 資管四份都已核對且記錄了核對者與日期()
    {
        var file = CurriculumRuleFile.Load(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "curriculum-im.json"));
        Assert.Equal("資訊管理學系", file.Department);
        Assert.Equal(new[] { 112, 113, 114, 115 }, file.Versions.Select(v => v.DocumentYear).ToArray());
        Assert.All(file.Versions, v => Assert.True(v.IsFullyReviewed));
    }
}
