using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 全校共同規則：common-rules.json（任務 1.2）、通識判定（3.1，general-education 與 credit-progress 規格）、
/// 門檻判定（3.2，graduation-thresholds 規格、T-05）。
/// </summary>
public class CommonRuleTests
{
    private const string Art = "藝術與人文思維", Civ = "公民與社會探究";
    private const string Hum = "人文藝術", Soc = "社會科學", Nat = "自然科學", Com = "運算思維", Cross = "跨域學習與實踐";

    private static string RulesPath => Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "common-rules.json");
    private static CommonRulesProvider Provider => new(RulesPath);

    private static GeGroupResult Group(GeneralEdResult r, string key) => r.Groups.Single(g => g.Key == key);

    #region common-rules.json（1.2）

    [Fact]
    public void 兩組規則集依入學學年度選擇_113以前舊制_114以後新制()
    {
        var p = Provider;
        Assert.Equal(["ge-112", "ge-114"], p.Data.RuleSets.Select(r => r.Key));
        foreach (var y in new[] { 112, 113 }) Assert.Equal("ge-112", p.ForAdmissionYear(y).Key);
        foreach (var y in new[] { 114, 115 }) Assert.Equal("ge-114", p.ForAdmissionYear(y).Key);
    }

    [Fact]
    public void 核心課程數_舊制12加12_新制12加10()
    {
        var p = Provider;
        int N(string set, string domain) => p.Find(set)!.GeneralEd.Catalog.Count(c => c.Group == "core" && c.Domain == domain);
        Assert.Equal((12, 12), (N("ge-112", Art), N("ge-112", Civ)));
        Assert.Equal((12, 10), (N("ge-114", Art), N("ge-114", Civ)));
    }

    [Fact]
    public void 多元各領域課程數與PDF一致()
    {
        var p = Provider;
        int N(string set, string domain) => p.Find(set)!.GeneralEd.Catalog.Count(c => c.Group == "diverse" && c.Domain == domain);
        // 113.11.20 版（含編號重複的 38 初階法文，實際 42 門人文藝術）
        Assert.Equal([42, 36, 23, 8, 42], new[] { Hum, Soc, Nat, Com, Cross }.Select(d => N("ge-112", d)));
        // 114.05.08 版
        Assert.Equal([39, 32, 23, 8, 43], new[] { Hum, Soc, Nat, Com, Cross }.Select(d => N("ge-114", d)));
    }

    [Fact]
    public void 每門課學分大於0_課名在規則集內不重複_key不重複()
    {
        foreach (var rs in Provider.Data.RuleSets)
        {
            Assert.All(rs.GeneralEd.Catalog, c => Assert.True(c.Credits > 0, $"{rs.Key} {c.Name}"));
            Assert.Equal(rs.GeneralEd.Catalog.Count, rs.GeneralEd.Catalog.Select(c => c.Name).Distinct().Count());
            Assert.Equal(rs.GeneralEd.Catalog.Count, rs.GeneralEd.Catalog.Select(c => c.Key).Distinct().Count());
            Assert.All(rs.GeneralEd.Catalog, c => Assert.Contains(c.Domain, rs.Group(c.Group).Domains.Select(d => d.Name)));
        }
    }

    [Fact]
    public void 臺灣史在兩制屬不同領域_新制兩筆合併成一筆()
    {
        var p = Provider;
        Assert.Equal(Civ, p.Find("ge-112")!.GeneralEd.Catalog.Single(c => c.Name == "臺灣史").Domain);
        Assert.Equal(Art, p.Find("ge-114")!.GeneralEd.Catalog.Single(c => c.Name == "臺灣史").Domain);
    }

    [Fact]
    public void 不得選修的系所_用系統實際系名_學院限制用另一欄位()
    {
        var p = Provider;
        var codes = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "student-id-dept-codes.json")));
        var depts = codes.RootElement.GetProperty("代碼").EnumerateArray().Select(x => x.GetProperty("系所").GetString()!).ToHashSet();
        var colleges = codes.RootElement.GetProperty("代碼").EnumerateArray().Select(x => x.GetProperty("學院").GetString()!).ToHashSet();
        foreach (var rs in p.Data.RuleSets)
        {
            foreach (var c in rs.GeneralEd.Catalog)
            {
                // AI 學位學程不是系統內的系所，規則檔只列「人工智慧學系」
                Assert.All(c.ExcludedDepartments, d => Assert.Contains(d, depts));
                Assert.All(c.ExcludedColleges, d => Assert.Contains(d, colleges));
            }
        }
        var econ = p.Find("ge-114")!.GeneralEd.Catalog.Single(c => c.Name == "經濟學與現代社會");
        Assert.Equal(["醫務管理學系", "資訊管理學系", "工商管理學系", "數位金融科技學系"], econ.ExcludedDepartments);
        var econOld = p.Find("ge-112")!.GeneralEd.Catalog.Single(c => c.Name == "經濟學與現代社會");
        Assert.Equal(["醫務管理學系", "資訊管理學系", "工商管理學系"], econOld.ExcludedDepartments);
        var life = p.Find("ge-114")!.GeneralEd.Catalog.Single(c => c.Name == "生命科學導論");
        Assert.Equal(["醫學院"], life.ExcludedColleges);
        var prog = p.Find("ge-114")!.GeneralEd.Catalog.Single(c => c.Name == "程式語言及其醫學應用");
        Assert.Equal(2m, prog.Credits);
        Assert.Equal(["工學院", "管理學院", "智慧運算學院"], prog.ExcludedColleges);
    }

    [Fact]
    public void 特殊學分照備註_人工智慧概論1_小數學分()
    {
        var cat = Provider.Find("ge-114")!.GeneralEd.Catalog;
        Assert.Equal(1m, cat.Single(c => c.Name == "人工智慧概論").Credits);
        Assert.Equal(0.3m, cat.Single(c => c.Name == "生態調查方法導論").Credits);
        Assert.Equal(0.5m, cat.Single(c => c.Name == "服務學習與營隊活動導論9-團體動力經營實作").Credits);
        Assert.Equal(0.2m, cat.Single(c => c.Name == "長庚大學周遭的人文與自然生態").Credits);
        Assert.Equal(1m, cat.Single(c => c.Name == "團體領導實作課程(1)").Credits);
        Assert.Equal(2m, cat.Single(c => c.Name == "賽局理論").Credits);
        Assert.Equal(Soc, cat.Single(c => c.Name == "賽局理論").Domain);
    }

    [Fact]
    public void 資管不得選修_經濟學與現代社會_管理與現代社會()
    {
        foreach (var rs in Provider.Data.RuleSets)
            foreach (var n in new[] { "經濟學與現代社會", "管理與現代社會" })
                Assert.Contains("資訊管理學系", rs.GeneralEd.Catalog.Single(c => c.Name == n).ExcludedDepartments);
    }

    [Fact]
    public void 規則檔結構_架構學分_管院抵免_英檢方式數()
    {
        var p = Provider;
        var ge112 = p.Find("ge-112")!;
        var ge114 = p.Find("ge-114")!;
        Assert.Equal([6m, 12m, 11m], ge112.GeneralEd.Groups.Select(g => g.MinCredits));
        Assert.Equal([1m, 6m, 9m, 9m], ge114.GeneralEd.Groups.Select(g => g.MinCredits));
        Assert.Null(ge112.FindGroup("holistic"));
        Assert.All(new[] { ge112, ge114 }, rs =>
        {
            var w = rs.GeneralEd.Waivers.Single();
            Assert.Equal(("管理學院", "人工智慧語言與產業應用", Com, 1m), (w.College, w.ByCourseName, w.Domain, w.Credits));
            Assert.Equal(13, rs.Thresholds.EnglishTest.Methods.Count);
            Assert.Equal(10, rs.Thresholds.EnglishTest.Methods.Count(m => m.Type != "review"));
            Assert.Equal(3, rs.Thresholds.EnglishTest.Methods.Count(m => m.Type == "review"));
            Assert.All([rs.Source, rs.Thresholds.EnglishTest.Source, rs.Thresholds.Shengeng.Source], s => Assert.Equal("2026-11-17", s.RetrievedOn));
        });
        Assert.Equal("hours", ge112.Thresholds.Shengeng.Mode);
        Assert.Equal("score", ge114.Thresholds.Shengeng.Mode);
        Assert.Equal(4, ge114.Thresholds.PhysicalEd.Required);
    }

    [Fact]
    public void 各版本的通識要求與架構子項合計一致_資管()
    {
        // 112、113：6＋12＋(11－1)＝28；114、115：1＋6＋9＋(9－1)＝24
        foreach (var (year, expect) in new[] { (112, 28m), (113, 28m), (114, 24m), (115, 24m) })
        {
            var set = ImRuleSet.Load(year);
            var g = new Scn(set).GeneralEd();
            Assert.Equal(expect, g.Required);
            Assert.Equal(expect, set.Rules.CreditRequirements.Single(c => c.Category == CreditCategories.GeneralEd).MinCredits);
            Assert.True(set.Rules.CreditRequirements.Single(c => c.Category == CreditCategories.GeneralEd).RuleConfirmed);
        }
    }

    #endregion

    #region 通識判定（3.1）

    [Fact]
    public void 版本改入學年度_規則集改用新制_已登錄紀錄保留()
    {
        var scn113 = new Scn(ImRuleSet.Load(113)).Core(Art, "甲").Core(Art, "乙");
        var scn114 = new Scn(ImRuleSet.Load(114)).Core(Art, "甲").Core(Art, "乙");
        var g113 = Group(scn113.GeneralEd(), "core");
        var g114 = Group(scn114.GeneralEd(), "core");
        Assert.Equal((12m, 6m), (g113.Required, g113.Confirmed));
        Assert.Equal((9m, 6m), (g114.Required, g114.Confirmed));
    }

    [Fact]
    public void 通識英文_兩門通過四分_三門抵免六分()
    {
        var two = Group(new Scn(ImRuleSet.Load(113)).English(CommonStatus.Passed, "english_a", "english_b").GeneralEd(), "english");
        Assert.Equal((6m, 4m, S.NotDone), (two.Required, two.Confirmed, two.State));
        Assert.Contains(two.Notes, n => n.Contains("英文閱讀與寫作"));

        var waived = Group(new Scn(ImRuleSet.Load(113)).English(CommonStatus.Waived, "english_a", "english_b", "english_rw").GeneralEd(), "english");
        Assert.Equal((6m, S.Done), (waived.Confirmed, waived.State));
        Assert.Contains(waived.Notes, n => n.Contains("抵免"));
    }

    [Fact]
    public void 舊制核心單一領域超修_超修不採計()
    {
        var g = Group(new Scn(ImRuleSet.Load(113))
            .Core(Art, "甲").Core(Art, "乙").Core(Art, "丙").Core(Civ, "丁").GeneralEd(), "core");
        Assert.Equal(S.NotDone, g.State);
        Assert.Equal(9m, g.Confirmed); // 藝術 6（超修 3 不採計）＋公民 3
        var art = g.Domains.Single(d => d.Name == Art);
        var civ = g.Domains.Single(d => d.Name == Civ);
        Assert.Equal((6m, 9m), (art.Counted, art.Total));
        Assert.Equal(3m, civ.Counted);
        Assert.Contains(g.Notes, n => n == "公民與社會探究尚缺 3 學分");
        Assert.Contains(g.Notes, n => n == "藝術與人文思維超修 3 學分不採計");
    }

    [Fact]
    public void 舊制核心兩領域各6學分_完成()
    {
        var g = Group(new Scn(ImRuleSet.Load(112))
            .Core(Art, "甲").Core(Art, "乙").Core(Civ, "丙").Core(Civ, "丁").GeneralEd(), "core");
        Assert.Equal((12m, S.Done), (g.Confirmed, g.State));
    }

    [Fact]
    public void 新制核心缺一個領域_合計9學分但未完成()
    {
        var g = Group(new Scn(ImRuleSet.Load(114)).Core(Art, "甲").Core(Art, "乙").Core(Art, "丙").GeneralEd(), "core");
        Assert.Equal((9m, 9m, S.NotDone), (g.Required, g.Confirmed, g.State));
        Assert.Contains("公民與社會探究至少要修 1 門", g.Notes);
    }

    [Fact]
    public void 新制核心合計9且兩領域各1門_完成()
    {
        var g = Group(new Scn(ImRuleSet.Load(114)).Core(Art, "甲").Core(Art, "乙").Core(Civ, "丙").GeneralEd(), "core");
        Assert.Equal(S.Done, g.State);
        Assert.Equal(2, g.Domains.Single(d => d.Name == Art).CourseCount);
    }

    [Fact]
    public void 修習中的核心課不計入已確認_另列修習中()
    {
        var g = Group(new Scn(ImRuleSet.Load(114)).Core(Art, "甲").Core(Civ, "乙", CommonStatus.InProgress).GeneralEd(), "core");
        Assert.Equal((3m, 3m), (g.Confirmed, g.InProgress));
        Assert.Equal(0, g.Domains.Single(d => d.Name == Civ).CourseCount);
    }

    [Fact]
    public void 小數學分不被捨入()
    {
        var g = Group(new Scn(ImRuleSet.Load(114)).Div(Cross, "生態調查方法導論", 0.3m).Div(Cross, "另一門", 0.2m).GeneralEd(), "diverse");
        Assert.Equal(0.5m, g.Confirmed);
    }

    [Fact]
    public void 多元抵免算一個領域_114資管9比9已修三領域()
    {
        var scn = new Scn(ImRuleSet.Load(114))
            .Add("人工智慧語言與產業應用", "114-1")
            .Div(Hum, "甲", 2).Div(Hum, "乙", 2).Div(Soc, "丙", 2).Div(Soc, "丁", 2);
        var g = Group(scn.GeneralEd(), "diverse");
        Assert.Equal(S.Done, g.State);
        Assert.Equal((9m, 9m), (g.FrameworkRequired, g.FrameworkConfirmed));
        Assert.Equal((8m, 8m), (g.Required, g.Confirmed)); // 計入通識的學分不含抵免的 1 學分
        Assert.Equal(3, g.DomainCount);
        Assert.True(g.Waiver!.Established);
        Assert.Contains(g.Domains, d => d.Name == Com && d.Done);
    }

    [Fact]
    public void 多元領域不足_12學分只在兩領域_註明還需要1個領域()
    {
        var scn = new Scn(ImRuleSet.Load(113))
            .Div(Hum, "a").Div(Hum, "b").Div(Hum, "c").Div(Soc, "d").Div(Soc, "e").Div(Soc, "f");
        var g = Group(scn.GeneralEd(), "diverse");
        Assert.Equal(S.NotDone, g.State);
        Assert.Contains("還需要 1 個領域", g.Notes);
        Assert.False(g.Waiver!.Established); // 尚未通過人工智慧語言與產業應用
        Assert.Equal(2, g.DomainCount);
    }

    [Fact]
    public void 非管理學院沒有抵免_要求不扣1學分()
    {
        var scn = new Scn(ImRuleSet.Load(114)) { College = "工學院" }.Div(Hum, "a", 2);
        var g = Group(scn.GeneralEd(), "diverse");
        Assert.Null(g.Waiver);
        Assert.Equal(9m, g.Required);
        Assert.Equal(2m, g.Confirmed);
    }

    [Fact]
    public void 多元領域未指定的紀錄_待確認_不計學分與領域()
    {
        var scn = new Scn(ImRuleSet.Load(113)).Ge("diverse", null, "舊紀錄", 2).Div(Hum, "a");
        var g = Group(scn.GeneralEd(), "diverse");
        Assert.Equal(2m, g.Pending);
        Assert.Equal(2m, g.Confirmed);
        Assert.Equal(1, g.DomainCount);
        Assert.Contains("請選擇領域", g.Notes);
    }

    [Fact]
    public void 多元超修不灌進總學分_113資管14學分只採計10()
    {
        var scn = new Scn(ImRuleSet.Load(113));
        for (var i = 0; i < 7; i++) scn.Div(new[] { Hum, Soc, Nat, Cross }[i % 4], $"課{i}");
        var ge = scn.GeneralEd();
        var g = Group(ge, "diverse");
        Assert.Equal((10m, 10m), (g.Required, g.Confirmed));
        Assert.Contains("超修 4 學分不採計", g.Notes);
        var credits = CreditProgressCalculator.Calculate(scn.Rules.Rules, scn.Build(), ge);
        var gen = credits.Categories.Single(c => c.Key == CreditCategories.GeneralEd);
        Assert.Equal(10m, gen.Confirmed);
        Assert.True(gen.Confirmed <= 28m);
        Assert.Equal(10m, credits.Total.Confirmed);
    }

    [Fact]
    public void 通識類別_學分夠但多元只兩領域_未完成並註明()
    {
        // 113 資管：英文 6、核心 12、多元 10（只兩個領域）＝28
        var scn = new Scn(ImRuleSet.Load(113))
            .English(CommonStatus.Passed, "english_a", "english_b", "english_rw")
            .Core(Art, "甲").Core(Art, "乙").Core(Civ, "丙").Core(Civ, "丁")
            .Div(Hum, "a").Div(Hum, "b").Div(Soc, "c").Div(Soc, "d").Div(Soc, "e");
        var r = CreditProgressCalculator.Calculate(scn.Rules.Rules, [], scn.GeneralEd());
        var gen = r.Categories.Single(c => c.Key == CreditCategories.GeneralEd);
        Assert.Equal(28m, gen.Confirmed);
        Assert.Equal(S.NotDone, gen.State);
        Assert.Contains(gen.Notes, n => n.Contains("還需要 1 個領域"));
    }

    [Fact]
    public void 通識類別_114資管子項合計24_113資管合計28_各子項列出()
    {
        var r114 = CreditProgressCalculator.Calculate(ImRuleSet.Load(114).Rules, [], new Scn(ImRuleSet.Load(114)).GeneralEd());
        var gen114 = r114.Categories.Single(c => c.Key == CreditCategories.GeneralEd);
        Assert.Equal(["holistic", "english", "core", "diverse"], gen114.SubItems.Select(s => s.Key));
        Assert.Equal([1m, 6m, 9m, 8m], gen114.SubItems.Select(s => s.Required));
        Assert.Equal(24m, gen114.SubItems.Sum(s => s.Required));
        Assert.Equal(24m, gen114.Required);

        var r113 = CreditProgressCalculator.Calculate(ImRuleSet.Load(113).Rules, [], new Scn(ImRuleSet.Load(113)).GeneralEd());
        var gen113 = r113.Categories.Single(c => c.Key == CreditCategories.GeneralEd);
        Assert.Equal(["english", "core", "diverse"], gen113.SubItems.Select(s => s.Key));
        Assert.Equal([6m, 12m, 10m], gen113.SubItems.Select(s => s.Required));
        Assert.Equal(28m, gen113.Required);
    }

    [Fact]
    public void 科目表通識學分與架構不一致_待確認並註明兩個數字()
    {
        // 工學院：113 架構 6＋12＋11＝29（沒有抵免）；把科目表的通識要求改成 30
        var set = ImRuleSet.Load(113);
        var rules = set.Rules with
        {
            CreditRequirements = set.Rules.CreditRequirements
                .Select(c => c.Category == CreditCategories.GeneralEd ? c with { MinCredits = 30 } : c).ToList(),
        };
        var scn = new Scn(set) { College = "工學院" };
        var gen = CreditProgressCalculator.Calculate(rules, [], scn.GeneralEd()).Categories.Single(c => c.Key == CreditCategories.GeneralEd);
        Assert.Equal(S.Pending, gen.State);
        Assert.Contains("科目表 30 學分與通識課程架構 29 學分不一致，待通識中心確認", gen.Notes);
    }

    [Fact]
    public void 全人領域跟隨深耕學園_新制完成才有1學分_舊制沒有全人()
    {
        var scn = new Scn(ImRuleSet.Load(114));
        Assert.Equal((0m, S.NotDone), (Group(scn.GeneralEd(false), "holistic").Confirmed, Group(scn.GeneralEd(false), "holistic").State));
        var done = Group(scn.GeneralEd(true), "holistic");
        Assert.Equal((1m, 1m, S.Done), (done.Required, done.Confirmed, done.State));
        Assert.DoesNotContain(new Scn(ImRuleSet.Load(113)).GeneralEd().Groups, g => g.Key == "holistic");
    }

    [Fact]
    public void 修課紀錄不產生通識學分_舊類別通識與其他不計入畢業學分()
    {
        var set = ImRuleSet.Load(113);
        var enrollments = new Scn(set).Ext("通識舊", 2, "113-1", DeclaredCategory.GeneralEd).Ext("其他舊", 3, "113-1", DeclaredCategory.Other).Build();
        var r = CreditProgressCalculator.Calculate(set.Rules, enrollments, new Scn(set).GeneralEd());
        Assert.Equal(0m, r.Categories.Single(c => c.Key == CreditCategories.GeneralEd).Confirmed);
        Assert.Equal(0m, r.Total.Confirmed);
        Assert.Equal(2, r.Uncategorized.NotCounted.Count);
        Assert.All(r.Uncategorized.NotCounted, i => Assert.Equal(CreditProgressCalculator.ReasonLegacyCategory, i.Reason));
        Assert.Empty(r.Uncategorized.PendingItems);
    }

    #endregion

    #region 門檻判定（3.2）

    private static ThresholdProgress Th(Scn scn, string key) =>
        ThresholdEvaluator.Evaluate(scn.CommonRules, scn.CommonInput()).Single(t => t.Key == key);

    private static Scn S113() => new(ImRuleSet.Load(113));
    private static Scn S114() => new(ImRuleSet.Load(114));

    [Fact]
    public void 體育_兩學期尚缺2_含抵免註記_四學期完成()
    {
        var two = Th(S113().Item("pe_1", CommonStatus.Passed).Item("pe_2", CommonStatus.Passed), "physical_ed");
        Assert.Equal((S.NotDone, 2m), (two.State, two.Shortfall));
        Assert.Contains("已完成 2／4 學期，尚缺 2 學期", two.Detail);

        var four = Th(S113().Item("pe_1", CommonStatus.Waived).Item("pe_2", CommonStatus.Waived)
            .Item("pe_3", CommonStatus.Passed).Item("pe_4", CommonStatus.Passed), "physical_ed");
        Assert.Equal(S.Done, four.State);
        Assert.Contains("其中 2 學期為抵免", four.Detail);

        Assert.Equal("1／4", $"{Th(S113().Item("pe_1", CommonStatus.Passed), "physical_ed").Items.Sum(i => i.Current)}／4");
    }

    [Fact]
    public void 沒有填任何內容是未完成_不是待確認()
    {
        var scn = S113();
        foreach (var t in ThresholdEvaluator.Evaluate(scn.CommonRules, scn.CommonInput()).Where(t => t.Key != "english_test"))
            Assert.Equal(S.NotDone, t.State);
        Assert.Equal(S.NotDone, Th(scn, "english_test").State);
    }

    private static string Hours(decimal pa, decimal svc, decimal art, decimal hum) =>
        System.Text.Json.JsonSerializer.Serialize(new { publicAffairs = pa, service = svc, art, humanities = hum });

    [Fact]
    public void 深耕時數制_四項達標已完成()
    {
        var t = Th(new Scn(ImRuleSet.Load(112)).Item(CommonKeys.ShengengHours, detailJson: Hours(4, 8, 8, 8)), "shengeng");
        Assert.Equal(S.Done, t.State);
    }

    [Fact]
    public void 深耕時數制_藝文單類超過上限只計8_人文類尚缺4()
    {
        var t = Th(S113().Item(CommonKeys.ShengengHours, detailJson: Hours(4, 8, 12, 4)), "shengeng");
        Assert.Equal(S.NotDone, t.State);
        var total = t.Items.Single(i => i.Name == "藝文合計");
        Assert.Equal((12m, 16m), (total.Current, total.Target));
        Assert.Equal(8m, t.Items.Single(i => i.Name == "藝文：藝術類").Current);
        Assert.Contains("人文類尚缺 4 小時", t.Detail);
        Assert.Contains("藝術類超過上限的 4 小時不計入", t.Detail);
    }

    [Fact]
    public void 深耕時數制_公共事務不足_尚缺2小時()
    {
        var t = Th(S113().Item(CommonKeys.ShengengHours, detailJson: Hours(2, 8, 8, 8)), "shengeng");
        Assert.Equal(S.NotDone, t.State);
        Assert.Contains("公共事務尚缺 2 小時", t.Detail);
        Assert.Equal(2m, t.Shortfall);
    }

    private static string Score(bool pa, bool art, bool hum, bool svc) =>
        System.Text.Json.JsonSerializer.Serialize(new { publicAffairs = pa, art, humanities = hum, service = svc });

    [Fact]
    public void 深耕分數制_達標_缺類別_分數不足()
    {
        Assert.Equal(S.Done, Th(S114().Item(CommonKeys.ShengengScore, value: 64, detailJson: Score(true, true, true, true)), "shengeng").State);

        var missing = Th(S114().Item(CommonKeys.ShengengScore, value: 64, detailJson: Score(true, true, false, true)), "shengeng");
        Assert.Equal(S.NotDone, missing.State);
        Assert.Contains("尚未參加：人文講座", missing.Detail);

        var low = Th(S114().Item(CommonKeys.ShengengScore, value: 58, detailJson: Score(true, true, true, true)), "shengeng");
        Assert.Equal((S.NotDone, 2m), (low.State, low.Shortfall));
        Assert.Contains("尚缺 2 分", low.Detail);
    }

    [Fact]
    public void 深耕依入學學年度用不同的項目key()
    {
        Assert.Equal(CommonKeys.ShengengHours, S113().CommonRules.Thresholds.Shengeng.ItemKey);
        Assert.Equal(CommonKeys.ShengengScore, S114().CommonRules.Thresholds.Shengeng.ItemKey);
        // 114 入學學生有時數制紀錄時不影響新制判定（兩邊資料分開存放）
        var t = Th(S114().Item(CommonKeys.ShengengHours, detailJson: Hours(4, 8, 8, 8)), "shengeng");
        Assert.Equal(S.NotDone, t.State);
    }

    private static string Eng(string method, decimal? score = null, bool? passed = null, decimal? l = null, decimal? r = null, decimal? sp = null, decimal? w = null)
    {
        var o = new Dictionary<string, object?> { ["method"] = method };
        if (score is not null) o["score"] = score;
        if (passed is not null) o["passed"] = passed;
        if (l is not null) o["listening"] = l;
        if (r is not null) o["reading"] = r;
        if (sp is not null) o["speaking"] = sp;
        if (w is not null) o["writing"] = w;
        return System.Text.Json.JsonSerializer.Serialize(o);
    }

    private static ThresholdProgress English(string json) => Th(S113().Item(CommonKeys.EnglishTest, detailJson: json), "english_test");

    [Fact]
    public void 英檢_多益650達標_580差20分()
    {
        var ok = English(Eng("toeic", 650));
        Assert.Equal(S.Done, ok.State);
        Assert.Contains("英文畢業門檻實施辦法", ok.Basis);
        Assert.Contains("第二條", ok.Basis);
        Assert.Contains("語文中心", ok.Detail);

        var no = English(Eng("toeic", 580));
        Assert.Equal(S.NotDone, no.State);
        Assert.Contains("多益差 20 分（標準 600）", no.Detail);
        Assert.Equal(20m, no.Shortfall);
    }

    [Fact]
    public void 英檢_各方式的標準分數()
    {
        foreach (var (m, pass, fail) in new[]
        {
            ("toefl_pbt", 500m, 499m), ("toefl_ibt", 61m, 60m), ("flpt", 65m, 64m), ("ielts", 5m, 4.5m),
            ("toeic", 600m, 599m), ("linguaskill", 145m, 144m), ("campus", 550m, 549m),
        })
        {
            Assert.Equal(S.Done, English(Eng(m, pass)).State);
            Assert.Equal(S.NotDone, English(Eng(m, fail)).State);
        }
    }

    [Fact]
    public void 英檢_培力英檢單項未達_讀95低於100()
    {
        var t = English(Eng("peili", l: 140, r: 95, sp: 300, w: 320));
        Assert.Equal(S.NotDone, t.State);
        Assert.Contains("讀 95 低於單項標準 100", t.Detail);
    }

    [Fact]
    public void 英檢_培力英檢全部達標_聽讀230說寫610()
    {
        Assert.Equal(S.Done, English(Eng("peili", l: 130, r: 100, sp: 290, w: 320)).State);
        // 聽讀合計 229
        Assert.Equal(S.NotDone, English(Eng("peili", l: 129, r: 100, sp: 290, w: 320)).State);
        // 說寫合計 609
        Assert.Equal(S.NotDone, English(Eng("peili", l: 130, r: 100, sp: 289, w: 320)).State);
    }

    [Fact]
    public void 英檢_旗標類方式_全民英檢與英文工作坊_不需要分數()
    {
        Assert.Equal(S.Done, English(Eng("workshop", passed: true)).State);
        Assert.Equal(S.NotDone, English(Eng("workshop", passed: false)).State);
        Assert.Equal(S.Done, English(Eng("gept_ih", passed: true)).State);
    }

    [Fact]
    public void T05_需語文中心審核的方式一律待確認()
    {
        foreach (var m in new[] { "other_equivalent", "campus_progress", "sat_act" })
        {
            var t = English(Eng(m));
            Assert.Equal(S.Pending, t.State);
            Assert.Contains("須經語文中心審核登錄", t.Detail);
        }
    }

    [Fact]
    public void 英檢_英文模式文字為英文_狀態不變()
    {
        var zh = English(Eng("toeic", 580));
        var en = TestCulture.En(() => English(Eng("toeic", 580)));
        Assert.Equal((zh.State, zh.Shortfall), (en.State, en.Shortfall));
        Assert.DoesNotContain(en.Detail!, c => c is >= '一' and <= '鿿');
    }

    [Fact]
    public void 通識判定英文模式_數字與狀態和中文相同()
    {
        var scn = new Scn(ImRuleSet.Load(114)).English(CommonStatus.Waived, "english_a").Core(Art, "甲").Div(Hum, "a").Ge("diverse", null, "x", 2);
        string Summary(GeneralEdResult r) => string.Join("|", r.Groups.Select(g => $"{g.Key}:{g.State}:{g.Required}/{g.Confirmed}/{g.Pending}/{g.Notes.Count}"));
        Assert.Equal(Summary(scn.GeneralEd()), TestCulture.En(() => Summary(scn.GeneralEd())));
    }

    #endregion
}
