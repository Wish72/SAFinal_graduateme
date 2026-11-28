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

    #region 選修限制條件（領域任選、門數條件、標記）

    /// <summary>
    /// 工學院式版本：系選修 33＝本系 30＋他系 3；領域「甲」「乙」各 12 學分、「丙」9 學分（「資料庫」屬甲並標乙）；
    /// 「＋實驗課」3 門、「實驗課（專題類）」2 門。總 44＝3＋5＋33＋3。
    /// </summary>
    private static CurriculumRuleVersion Eng()
    {
        var v = Good();
        v.CreditRequirements.Single(c => c.Category == "total").MinCredits = 44;
        var el = v.CreditRequirements.Single(c => c.Category == "dept_elective");
        (el.MinCredits, el.InDeptMinCredits, el.OtherDeptCap) = (33, 30, 3);
        v.Electives =
        [
            .. Enumerable.Range(1, 3).Select(i => new RuleElective { Name = $"甲{i}", Credits = 3, Domain = "甲" }),
            new() { Name = "資料庫", Credits = 3, Domain = "甲", Tags = ["乙"] },
            .. Enumerable.Range(1, 3).Select(i => new RuleElective { Name = $"乙{i}", Credits = 3, Domain = "乙" }),
            .. Enumerable.Range(1, 3).Select(i => new RuleElective { Name = $"丙{i}", Credits = 3, Domain = "丙" }),
            .. Enumerable.Range(1, 3).Select(i => new RuleElective { Name = $"實驗{i}", Credits = 1, Domain = "＋實驗課" }),
            .. Enumerable.Range(1, 2).Select(i => new RuleElective { Name = $"專題{i}", Credits = 3, Domain = "實驗課（專題類）" }),
        ];
        el.SubRequirements =
        [
            new() { Name = "甲乙丙任選二", Domains = ["甲", "乙", "丙"], Pick = 2, MinCredits = 12 },
            new() { Name = "＋選修實驗課", Domains = ["＋實驗課", "實驗課（專題類）"], MinCourses = 4, Caps = [new() { Domain = "實驗課（專題類）", MaxCourses = 1 }] },
        ];
        return v;
    }

    private static RuleSubRequirement Sub0(CurriculumRuleVersion v) => v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements[0];
    private static RuleSubRequirement Sub1(CurriculumRuleVersion v) => v.CreditRequirements.Single(c => c.Category == "dept_elective").SubRequirements[1];

    [Fact]
    public void 領域任選與門數條件合法_通過_重複選修同名同學分只警告並併入標記()
    {
        var v = Eng();
        Assert.True(CurriculumRuleValidator.Validate(v).IsValid);

        // 「資料庫」再列在乙領域：同名同學分，合併；乙不受影響
        v.Electives.Add(new() { Name = "資料庫", Credits = 3, Domain = "乙" });
        var r = CurriculumRuleValidator.Validate(v, "測試系");
        Assert.True(r.IsValid);
        Assert.Contains(r.Warnings, w => w.Contains("資料庫") && w.Contains("合併"));
    }

    [Fact]
    public void 條件引用的領域或標記不在選修清單_錯誤()
    {
        var v = Eng();
        Sub0(v).Domains = ["甲", "乙", "丁"];
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("丁") && e.Contains("沒有出現"));
    }

    [Fact]
    public void pick大於領域數_錯誤()
    {
        var v = Eng();
        Sub0(v).Pick = 4;
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("pick 4") && e.Contains("領域數 3"));
    }

    [Fact]
    public void 領域任選_達得到學分的領域不足pick個_錯誤()
    {
        var v = Eng();
        Sub0(v).MinCredits = 13;   // 甲、乙 12、丙 9：沒有任何領域達 13
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("甲乙丙任選二") && e.Contains("永遠達不到"));
    }

    [Fact]
    public void 領域任選學分超過本系選修下限_錯誤()
    {
        var v = Eng();
        // 至少三個領域各 12 學分：3×12＝36 超過本系下限 30（丙只有 9 學分，也同時達不到）
        (Sub0(v).Pick, Sub0(v).MinCredits) = (3, 12);
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("3×12") && e.Contains("超過本系選修下限 30"));
    }

    [Fact]
    public void 門數條件不可能達成_錯誤()
    {
        var v = Eng();
        Sub1(v).MinCourses = 5;   // 實驗課 3 門＋專題類最多計入 1 門＝4
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("＋選修實驗課") && e.Contains("無法達成"));
        Sub1(v).MinCourses = 4;
        Sub1(v).Caps = [];         // 不設上限：5 門都算
        Assert.True(CurriculumRuleValidator.Validate(v).IsValid);
        Sub1(v).MinCourses = 6;
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("無法達成"));
    }

    [Fact]
    public void minCredits與minCourses至少一項_錯誤()
    {
        var v = Eng();
        (Sub1(v).MinCourses, Sub1(v).Caps) = (null, []);
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("minCredits") && e.Contains("minCourses"));
    }

    [Fact]
    public void 計入上限的標記不在條件領域中_錯誤()
    {
        var v = Eng();
        Sub1(v).Caps = [new() { Domain = "甲", MaxCourses = 1 }];
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("計入上限") && e.Contains("甲"));
    }

    [Fact]
    public void 條件名稱重複_多領域條件缺名稱_錯誤()
    {
        var v = Eng();
        Sub1(v).Name = "甲乙丙任選二";
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("名稱") && e.Contains("重複"));

        var v2 = Eng();
        Sub0(v2).Name = null;
        Assert.Contains(CurriculumRuleValidator.Validate(v2).Errors, e => e.Contains("沒有名稱"));
    }

    [Fact]
    public void 同名不同學分的選修_錯誤()
    {
        var v = Eng();
        v.Electives.Add(new() { Name = "資料庫", Credits = 2, Domain = "丙" });
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("資料庫") && e.Contains("學分不同"));
    }

    [Fact]
    public void collegeElectivesCountAs只能是pending或otherDept_錯誤()
    {
        var v = Good();
        Assert.True(CurriculumRuleValidator.Validate(v).IsValid);
        v.CollegeElectivesCountAs = CollegeElectivesModes.OtherDept;
        Assert.True(CurriculumRuleValidator.Validate(v).IsValid);
        v.CollegeElectivesCountAs = "counted";
        Assert.Contains(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("collegeElectivesCountAs"));
    }

    [Fact]
    public void 解析規則檔_新舊兩種寫法都能讀()
    {
        var file = CurriculumRuleFile.Parse("""
        { "department": "測試系", "versions": [ {
          "documentYear": 115,
          "collegeElectivesCountAs": "otherDept",
          "creditRequirements": [ { "category": "dept_elective", "name": "系選修", "minCredits": 39, "inDeptMinCredits": 30, "otherDeptCap": 9,
            "subRequirements": [
              { "domain": "系管理四選二", "minCredits": 6 },
              { "name": "四大領域任選二", "domains": ["A", "B", "C"], "pick": 2, "minCredits": 12 },
              { "name": "＋選修實驗課", "domains": ["＋實驗課", "專題"], "minCourses": 4, "caps": [ { "domain": "專題", "maxCourses": 1 } ] }
            ] } ],
          "electives": [ { "name": "資料庫系統設計", "credits": 3, "domain": "A", "tags": ["B"], "listedTerm": "二上" } ]
        } ] }
        """);
        var v = file.Versions.Single();
        Assert.Equal(CollegeElectivesModes.OtherDept, v.CollegeElectivesCountAs);
        Assert.Equal(["B"], v.Electives[0].Tags);

        var subs = v.CreditRequirements[0].SubRequirements;
        // 舊寫法：Name 預設「<領域>至少」、Domains＝[領域]、Pick＝1
        Assert.Equal(("系管理四選二至少", 1, 6m), (subs[0].EffectiveName, subs[0].Pick, subs[0].MinCredits));
        Assert.Null(subs[0].MinCourses);
        Assert.Equal(["系管理四選二"], subs[0].EffectiveDomains);
        Assert.Equal(("四大領域任選二", 2, 12m), (subs[1].EffectiveName, subs[1].Pick, subs[1].MinCredits));
        Assert.Equal(["A", "B", "C"], subs[1].EffectiveDomains);
        Assert.Equal(("＋選修實驗課", 4), (subs[2].EffectiveName, subs[2].MinCourses));
        var cap = Assert.Single(subs[2].Caps);
        Assert.Equal(("專題", 1), (cap.Domain, cap.MaxCourses));

        // 省略時行為與現在相同：預設 pending、沒有標記
        var plain = CurriculumRuleFile.Parse("""{ "department": "測試系", "versions": [ { "documentYear": 115 } ] }""").Versions.Single();
        Assert.Equal(CollegeElectivesModes.Pending, plain.CollegeElectivesCountAs);
    }

    #endregion

    #region 學制與修讀方式（change add-medical-college-curriculum-rules，任務 2.2）

    [Fact]
    public void program與studyMode沒寫_預設學士班且沒有修讀方式_檢查通過()
    {
        var v = CurriculumRuleFile.Parse("""{ "department": "測試系", "versions": [ { "documentYear": 115 } ] }""").Versions.Single();
        Assert.Equal(("學士班", null), (v.EffectiveProgram, v.StudyMode));
        Assert.DoesNotContain(CurriculumRuleValidator.Validate(Good()).Errors, e => e.Contains("program") || e.Contains("studyMode"));
    }

    [Theory]
    [InlineData("學士班", null)]
    [InlineData("學士後", null)]
    [InlineData("學士班", "單主修")]
    [InlineData("學士班", "雙主修")]
    public void program與studyMode合法值_沒有值域錯誤(string program, string? mode)
    {
        var v = Good(); v.Program = program; v.StudyMode = mode;
        Assert.DoesNotContain(CurriculumRuleValidator.Validate(v).Errors, e => e.Contains("program") || e.Contains("studyMode"));
    }

    [Fact]
    public void program不是學士班或學士後_錯誤()
    {
        var v = Good(); v.Program = "碩士班";
        var r = CurriculumRuleValidator.Validate(v, "測試系");
        Assert.False(r.IsValid);
        Assert.Contains(r.Errors, e => e.Contains("program「碩士班」") && e.Contains("學士班") && e.Contains("學士後"));
    }

    [Fact]
    public void studyMode不是單主修或雙主修_錯誤()
    {
        var v = Good(); v.StudyMode = "三主修";
        var r = CurriculumRuleValidator.Validate(v, "測試系");
        Assert.Contains(r.Errors, e => e.Contains("studyMode「三主修」") && e.Contains("單主修") && e.Contains("雙主修"));
    }

    [Fact]
    public void 同檔內program_studyMode_documentYear重複_錯誤_只差一項不算重複()
    {
        CurriculumRuleVersion V(string? program, string? mode, int year) { var v = Good(); v.Program = program; v.StudyMode = mode; v.DocumentYear = year; return v; }

        var dup = new CurriculumRuleFile { Department = "測試系", Versions = [V(null, "單主修", 115), V("學士班", "單主修", 115)] };   // null 與學士班視為相同
        var results = CurriculumRuleValidator.ValidateFile(dup);
        Assert.True(results[0].Result.IsValid);
        Assert.Contains(results[1].Result.Errors, e => e.Contains("同一檔內重複"));

        var ok = new CurriculumRuleFile
        {
            Department = "測試系",
            Versions = [V(null, "單主修", 115), V(null, "雙主修", 115), V("學士後", null, 115), V(null, null, 115), V(null, "單主修", 114)],
        };
        Assert.All(CurriculumRuleValidator.ValidateFile(ok), x => Assert.True(x.Result.IsValid, string.Join("；", x.Result.Errors)));
    }

    #endregion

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
