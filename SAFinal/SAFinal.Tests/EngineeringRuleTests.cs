using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Progress;
using Xunit;
using Rig = SAFinal.Tests.Support.RealSeedRig;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 工學院各系與人工智慧學系的規則行為（change add-engineering-and-ai-curriculum-rules，tasks 4.2、5.2、6.2、7.2、8.2、9.2、10.2）。
/// 以 Data/Seed 下實際的規則檔匯入 InMemory 資料庫，再透過真實的進度服務與課程清單服務驗證；
/// 規則檔的核對狀態都是未核對，需要「已核對」的情境以 Rig.Confirm 把該版本標為已核對。
/// 每個測試的課名、領域與學分都取自實際規則檔（curriculum-ee/ele/me/csie/cme/bme/ai.json）。
/// </summary>
public class EngineeringRuleTests
{
    private const string Ee = "電機工程學系", Ele = "電子工程學系", Me = "機械工程學系", Csie = "資訊工程學系",
        Cme = "化工與材料工程學系", Bme = "生物醫學工程學系", Ai = "人工智慧學系";
    private const string De = CreditCategories.DeptElective;

    private static async Task<CategoryProgress> Elective(Rig rig, Student s) =>
        (await rig.Progress.GetAsync(s)).Credits!.Categories.Single(c => c.Key == De);

    private static CreditSub SubOf(CategoryProgress c, string key) => c.Sub.Single(x => x.Key == key);

    /// <summary>資工 115：四大領域各取不重複歸屬的課（每門 3 學分），避開多領域課程讓判定結果單純。</summary>
    private static readonly string[] CsSystem = ["物件導向軟體設計", "作業系統實務", "編譯器設計"];                                        // 資訊系統設計 9
    private static readonly string[] CsApplied = ["訊號與系統", "計算機圖學", "多媒體資訊概論", "生物統計"];                                    // 資訊應用技術 12
    private static readonly string[] CsAi = ["AI程式語言", "大數據應用", "智慧感測與識別", "人工智慧應用於工業 4.0", "深度學習"];                  // 人工智慧 15

    #region 電機（tasks 4.2）

    [Fact]
    public async Task 電機實驗課建為門數條件()
    {
        var rig = new Rig();
        rig.Confirm(Ee, 115);

        // 規則：系選修有一項門數條件，專題類（專題研究(1)(2)、嵌入式系統設計與實作）合計最多計入 1 門
        var req = rig.Db.CreditRequirements.Include(r => r.SubRequirements)
            .Single(r => r.CurriculumVersion.Department == Ee && r.CurriculumVersion.DocumentYear == 115 && r.Category == De);
        var sr = Assert.Single(req.SubRequirements);
        Assert.Equal("＋選修實驗課", sr.Name);
        Assert.Equal(4, sr.MinCourses);
        Assert.Null(sr.MinCredits);
        var cap = Assert.Single(sr.Caps);
        Assert.Equal(("實驗課（專題類）", 1), (cap.Domain, cap.MaxCourses));
        var projectCourses = rig.Db.CourseCreditRules.Include(r => r.Course)
            .Where(r => r.CreditRequirementId == req.Id).AsEnumerable()
            .Where(r => r.Tags.Contains("實驗課（專題類）")).Select(r => r.Course.Name).Order().ToList();
        Assert.Equal(new[] { "專題研究(1)", "專題研究(2)", "嵌入式系統設計與實作" }.Order().ToList(), projectCourses);

        // 進度：子條件顯示「＋選修實驗課」至少 4 門，尚未修任何課為 0／4
        var s = rig.Student(Ee, 115);
        var sub = SubOf(await Elective(rig, s), SubRequirementEvaluator.CountKeyPrefix + "＋選修實驗課");
        Assert.Equal((4m, 0m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
    }

    [Fact]
    public async Task 電機門數條件與計入上限()
    {
        var rig = new Rig();
        rig.Confirm(Ee, 115);
        var s = rig.Student(Ee, 115);
        rig.Pass(s, "深度學習實作", "通訊實驗", "電機機械實驗");   // 三門「＋實驗課」
        rig.Pass(s, "專題研究(1)", "專題研究(2)");                // 專題類合計只算 1 門

        var elective = await Elective(rig, s);
        var sub = SubOf(elective, SubRequirementEvaluator.CountKeyPrefix + "＋選修實驗課");
        Assert.Equal((4m, 4m, S.Done), (sub.Required, sub.Confirmed, sub.State));

        // 只通過兩門專題類課程：專題類算 1 門，不是 2 門
        var s2 = rig.Student(Ee, 115);
        rig.Pass(s2, "專題研究(1)", "專題研究(2)");
        Assert.Equal(1m, SubOf(await Elective(rig, s2), SubRequirementEvaluator.CountKeyPrefix + "＋選修實驗課").Confirmed);
    }

    #endregion

    #region 電子（tasks 5.2）

    [Fact]
    public async Task 電子系沿用年度()
    {
        var rig = new Rig();
        var s113 = rig.Student(Ele, 113);
        var s115 = rig.Student(Ele, 115);

        var p113 = await rig.Progress.GetAsync(s113);
        var p115 = await rig.Progress.GetAsync(s115);
        Assert.False(p113.Applicability.CarriedOver);
        Assert.True(p115.Applicability.CarriedOver);
        Assert.Equal(113, p115.Applicability.CarriedOverFromYear);
        Assert.Equal(113, p115.Applicability.DocumentYear);
        Assert.Contains("沿用", p115.Applicability.Label);
        Assert.Contains(p115.Applicability.Notes, n => n.Contains("沿用 113"));
        Assert.Equal(p113.Credits!.Categories.Select(c => (c.Key, c.Required)), p115.Credits!.Categories.Select(c => (c.Key, c.Required)));
        Assert.Equal(69m, p115.Credits.Categories.Single(c => c.Key == CreditCategories.DeptRequired).Required);
        Assert.Equal(31m, p115.Credits.Categories.Single(c => c.Key == De).Required);
    }

    [Fact]
    public async Task 電子系暑期學制()
    {
        var rig = new Rig();
        var s = rig.Student(Ele, 113);

        var elective = await Elective(rig, s);
        Assert.Equal(31m, elective.Required);   // 要求依常規學制顯示
        Assert.Contains(elective.Notes, n => n.Contains("暑期學制") && n.Contains("系統未建置"));
        Assert.Contains(elective.Notes, n => n.Contains("暑期學制為必修68學分") && n.Contains("選修32學分"));
    }

    #endregion

    #region 機械（tasks 6.2）

    [Fact]
    public async Task 機械115入學套用114版()
    {
        var rig = new Rig();
        var s114 = rig.Student(Me, 114);
        var s115 = rig.Student(Me, 115);

        var p114 = await rig.Progress.GetAsync(s114);
        var p115 = await rig.Progress.GetAsync(s115);
        Assert.True(p115.Applicability.CarriedOver);
        Assert.Equal(114, p115.Applicability.CarriedOverFromYear);
        Assert.Equal(114, p115.Applicability.DocumentYear);
        Assert.Contains(p115.Applicability.Notes, n => n.Contains("沿用 114"));
        Assert.Equal(p114.Credits!.Categories.Select(c => (c.Key, c.Required)), p115.Credits!.Categories.Select(c => (c.Key, c.Required)));
        Assert.Equal(34m, p115.Credits.Categories.Single(c => c.Key == De).Required);
    }

    [Fact]
    public async Task 機械學院共構英語課與他系共用上限_他系承認9比9_不採計1()
    {
        var rig = new Rig();
        rig.Confirm(Me, 114);
        var s = rig.Student(Me, 114);
        rig.PassOtherDeptIn(s, "115-1", 3, 3, 2);                       // 他系自填 8
        rig.PassIn(s, "115-2", "英語口說與報告(1)");                    // 學院共構 2，依學期較晚，跨過上限

        var elective = await Elective(rig, s);
        var other = SubOf(elective, CreditProgressCalculator.OtherDeptKey);
        Assert.Equal((9m, 9m), (other.Required, other.Confirmed));      // 114 版他系承認上限 9
        Assert.Equal(9m, elective.Confirmed);
        Assert.Equal(1m, elective.NotCounted.Sum(i => i.Credits));      // 超過的 1 學分不採計
        Assert.Contains(elective.Counted, i => i.CourseName == "英語口說與報告(1)");
        Assert.Empty(elective.PendingItems);                            // 學院共構不是待確認
    }

    [Fact]
    public async Task 機械112版只標選修的課列為待確認()
    {
        var rig = new Rig();
        rig.Confirm(Me, 112);
        var s = rig.Student(Me, 112);
        rig.Pass(s, "振動學", "海外研習");   // 振動學：機械設計領域（已確認）；海外研習：科目表只標「選修」區塊（ruleConfirmed=false）

        var elective = await Elective(rig, s);
        Assert.Equal(3m, elective.Confirmed);
        Assert.Equal(1m, elective.Pending);
        var item = Assert.Single(elective.PendingItems);
        Assert.Equal("海外研習", item.CourseName);
        Assert.Contains("僅標示「選修」", item.Reason);
        Assert.Contains("待系辦確認", item.Reason);
        Assert.Contains(elective.Counted, i => i.CourseName == "振動學");
    }

    #endregion

    #region 資工（tasks 7.2）

    [Fact]
    public async Task 資工_工學院學生看得到本系課程()
    {
        var rig = new Rig();
        var s = rig.Student(Csie, 115);

        var list = await rig.Courses.GetCoursesAsync(s);
        var ds = list.Single(c => c.Name == "資料結構與演算法");
        Assert.Equal(CreditCategories.DeptRequired, ds.Category);
        Assert.Equal("系必修", ds.CategoryName);
        Assert.True(ds.Required);

        // 四大領域的系選修課程，各課標示所屬類別與領域
        foreach (var (name, domain) in new[] { ("物件導向軟體設計", "資訊系統設計"), ("計算機圖學", "資訊應用技術"), ("網路應用軟體設計", "計算機網路技術"), ("深度學習", "人工智慧") })
        {
            var c = list.Single(x => x.Name == name);
            Assert.Equal(De, c.Category);
            Assert.Equal(domain, c.Domain);
            Assert.False(c.Required);
        }
        // 學院共構的英語課也在清單裡
        Assert.Contains(list, c => c.Name == "英語口說與報告(1)");
    }

    [Fact]
    public async Task 資工四選二建為領域任選()
    {
        var rig = new Rig();
        rig.Confirm(Csie, 115);

        // 規則：四大領域至少二個領域各 12 學分
        var req = rig.Db.CreditRequirements.Include(r => r.SubRequirements)
            .Single(r => r.CurriculumVersion.Department == Csie && r.CurriculumVersion.DocumentYear == 115 && r.Category == De);
        var sr = Assert.Single(req.SubRequirements);
        Assert.Equal("四大領域任選二", sr.Name);
        Assert.Equal(2, sr.Pick);
        Assert.Equal(12m, sr.MinCredits);
        Assert.Equal(new[] { "資訊系統設計", "資訊應用技術", "計算機網路技術", "人工智慧" }, sr.Domains);

        // 「資料庫系統設計」同時標在「資訊應用技術」（領域）與「計算機網路技術」（標記）
        var db = rig.Db.CourseCreditRules.Include(r => r.Course).Single(r => r.CreditRequirementId == req.Id && r.Course.Name == "資料庫系統設計");
        Assert.Equal("資訊應用技術", db.Domain);
        Assert.Contains("計算機網路技術", db.Tags);

        // 進度：領域任選的子條件要求 2 個領域，尚未修課為 0／2
        var s = rig.Student(Csie, 115);
        var sub = SubOf(await Elective(rig, s), SubRequirementEvaluator.PickKeyPrefix + "四大領域任選二");
        Assert.Equal((2m, 0m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
    }

    [Fact]
    public async Task 資工_領域任選達成_兩個領域各12學分以上()
    {
        var rig = new Rig();
        rig.Confirm(Csie, 115);
        var s = rig.Student(Csie, 115);
        rig.Pass(s, [.. CsApplied, .. CsAi, "物件導向軟體設計"]);   // 資訊應用技術 12、人工智慧 15、資訊系統設計 3＝本系 30
        rig.PassOtherDept(s, 3, 3, 3);                            // 他系 9

        var elective = await Elective(rig, s);
        Assert.Equal(39m, elective.Required);
        Assert.Equal(39m, elective.Confirmed);
        Assert.Equal(S.Done, elective.State);
        var sub = SubOf(elective, SubRequirementEvaluator.PickKeyPrefix + "四大領域任選二");
        Assert.Equal((2m, 2m, S.Done), (sub.Required, sub.Confirmed, sub.State));
        Assert.Contains("資訊應用技術 12", sub.Note);   // 備註列出各領域已確認學分
        Assert.Contains("人工智慧 15", sub.Note);
        Assert.Contains("資訊系統設計 3", sub.Note);
    }

    [Fact]
    public async Task 資工_領域任選未達_只有一個領域達12學分()
    {
        var rig = new Rig();
        rig.Confirm(Csie, 115);
        var s = rig.Student(Csie, 115);
        // 資訊應用技術 12、資訊系統設計 9、人工智慧 9＝本系 30，只有一個領域達 12 學分
        rig.Pass(s, [.. CsApplied, .. CsSystem, "AI程式語言", "大數據應用", "深度學習"]);
        rig.PassOtherDept(s, 3, 3, 3);

        var elective = await Elective(rig, s);
        Assert.Equal(39m, elective.Confirmed);                      // 已確認學分照算
        Assert.Equal(0m, elective.Missing);
        Assert.Equal(S.NotDone, elective.State);
        var sub = SubOf(elective, SubRequirementEvaluator.PickKeyPrefix + "四大領域任選二");
        Assert.Equal((2m, 1m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
        Assert.Contains("還需 1 個領域", sub.Note);
        Assert.Contains(elective.Notes, n => n.Contains("四大領域任選二未達") && n.Contains("還需 1 個領域") && n.Contains("尚缺 3 學分"));
    }

    [Fact]
    public async Task 資工學生修學院共構英語課_與他系共用9學分上限()
    {
        var rig = new Rig();
        rig.Confirm(Csie, 115);
        var s = rig.Student(Csie, 115);
        rig.PassOtherDeptIn(s, "115-1", 3, 3, 2);                   // 他系 8
        rig.PassIn(s, "115-2", "英語口說與報告(1)");                // 學院共構 2：合計 10，超過 1

        var elective = await Elective(rig, s);
        var other = SubOf(elective, CreditProgressCalculator.OtherDeptKey);
        Assert.Equal((9m, 9m), (other.Required, other.Confirmed));
        Assert.Equal(1m, elective.NotCounted.Sum(i => i.Credits));  // 超過的 1 學分不採計
        Assert.Contains(elective.Counted, i => i.CourseName == "英語口說與報告(1)");
        Assert.DoesNotContain(elective.PendingItems, i => i.CourseName == "英語口說與報告(1)");   // 不列為待確認
        Assert.Equal(0m, elective.Pending);
    }

    [Fact]
    public async Task 資工_跨系認列只列備註_狀態不因此待確認()
    {
        var rig = new Rig();
        rig.Confirm(Csie, 115);
        var s = rig.Student(Csie, 115);

        var elective = await Elective(rig, s);
        Assert.Contains(elective.Notes, n => n.Contains("人工智慧學系") && n.Contains("認列") && n.Contains("最多以12學分為限"));
        Assert.NotEqual(S.Pending, elective.State);                 // 放寬型規定只列備註，不改變狀態
        Assert.Equal(S.NotDone, elective.State);
    }

    #endregion

    #region 化材（tasks 8.2）

    [Fact]
    public async Task 化材系選修待確認_分組選修條件_已確認21_尚缺0()
    {
        var rig = new Rig();
        rig.Confirm(Cme, 115);
        var s = rig.Student(Cme, 115);
        rig.Pass(s, "數值方法與分析", "工程統計", "環保政策與技術", "工業安全衛生", "環境工程(1)", "環境工程(2)");   // 本系 18
        rig.PassOtherDept(s, 3);                                                                             // 他系 3

        var elective = await Elective(rig, s);
        Assert.Equal(S.Pending, elective.State);
        Assert.Equal(21m, elective.Required);
        Assert.Equal(21m, elective.Confirmed);
        Assert.Equal(0m, elective.Missing);
        Assert.Contains(elective.Notes, n => n.Contains("化學工程組") && n.Contains("材料工程組") && n.Contains("系統未檢核"));
    }

    [Fact]
    public async Task 化材115系必修待確認_分組必修()
    {
        var rig = new Rig();
        rig.Confirm(Cme, 115);
        var s = rig.Student(Cme, 115);

        var required = (await rig.Progress.GetAsync(s)).Credits!.Categories.Single(c => c.Key == CreditCategories.DeptRequired);
        Assert.Equal(S.Pending, required.State);
        Assert.Contains(required.Notes, n => n.Contains("化學工程組") && n.Contains("依學生分組而定"));
    }

    [Fact]
    public async Task 化材114學生選化學工程組_註明分組科目表規則尚未建置()
    {
        var rig = new Rig();
        var s = rig.Student(Cme, 114, "化學工程組");

        var applicability = (await rig.Progress.GetAsync(s)).Applicability;
        Assert.Contains(applicability.Notes, n => n.Contains("化學工程組") && n.Contains("分組科目表的規則尚未建置"));
    }

    #endregion

    #region 醫工（tasks 9.2）

    // 再生創新醫材 23（≥21）；精準數位診斷 9；合計本系 32，另加必選三選一時再多 1
    private static readonly string[] BmeRegen = ["有機化學(1)", "生物化學", "生醫材料概論", "儀器分析", "有機化學(2)", "有機化學實驗", "生物力學導論", "高分子材料導論", "材料力學"];
    private static readonly string[] BmePrecision = ["程式設計與演算法", "電路學(2)", "電子學(2)"];

    [Fact]
    public async Task 醫工_單一領域21學分_通過必選三選一_本系30_總系選修42_已完成()
    {
        var rig = new Rig();
        rig.Confirm(Bme, 115);
        var s = rig.Student(Bme, 115);
        rig.Pass(s, [.. BmeRegen, .. BmePrecision, "學士論文"]);   // 本系 23＋9＋1＝33（含必選三選一的「學士論文」）
        rig.PassOtherDept(s, 3, 3, 3, 3);                          // 他系 12

        var elective = await Elective(rig, s);
        Assert.Equal(42m, elective.Required);
        Assert.Equal(45m, elective.Confirmed);
        Assert.Equal(S.Done, elective.State);
        var domain = SubOf(elective, SubRequirementEvaluator.PickKeyPrefix + "專業領域擇一");
        Assert.Equal((1m, 1m, S.Done), (domain.Required, domain.Confirmed, domain.State));
        var pick = SubOf(elective, SubRequirementEvaluator.CountKeyPrefix + "必選三選一");
        Assert.Equal((1m, 1m, S.Done), (pick.Required, pick.Confirmed, pick.State));
        Assert.True(SubOf(elective, CreditProgressCalculator.InDeptKey).Confirmed >= 30);
    }

    [Fact]
    public async Task 醫工_必選三選一都沒修_系選修未完成_0比1()
    {
        var rig = new Rig();
        rig.Confirm(Bme, 115);
        var s = rig.Student(Bme, 115);
        rig.Pass(s, [.. BmeRegen, .. BmePrecision]);                // 本系 32，領域與下限都已達成，只缺必選三選一
        rig.PassOtherDept(s, 3, 3, 3, 3);                           // 他系 12

        var elective = await Elective(rig, s);
        Assert.Equal(44m, elective.Confirmed);                      // 學分已足
        Assert.Equal(0m, elective.Missing);
        Assert.Equal(S.NotDone, elective.State);
        var pick = SubOf(elective, SubRequirementEvaluator.CountKeyPrefix + "必選三選一");
        Assert.Equal((1m, 0m, S.NotDone), (pick.Required, pick.Confirmed, pick.State));
        Assert.Equal(S.Done, SubOf(elective, SubRequirementEvaluator.PickKeyPrefix + "專業領域擇一").State);
        Assert.Contains(elective.Notes, n => n.Contains("必選三選一未達"));
    }

    #endregion

    #region 人工智慧（tasks 10.2）

    [Fact]
    public async Task 人工智慧_三選一未修()
    {
        var rig = new Rig();
        rig.Confirm(Ai, 115);
        var s = rig.Student(Ai, 115);
        // 本系選修 33（不含普通物理學、有機化學、普通生物學）
        rig.Pass(s, "計算機概論", "行動應用程式開發", "大腦與認知科學", "Web應用程式開發", "電腦網路", "全端智慧系統實務",
            "平行程式設計", "作業系統", "虛擬與擴充實境", "資訊檢索與擷取", "智慧物聯網");
        rig.PassOtherDept(s, 3, 3, 4);                              // 他系 10

        var elective = await Elective(rig, s);
        Assert.Equal(43m, elective.Required);
        Assert.Equal(43m, elective.Confirmed);                      // 系選修學分已足
        Assert.Equal(0m, elective.Missing);
        Assert.Equal(33m, SubOf(elective, CreditProgressCalculator.InDeptKey).Confirmed);
        Assert.Equal(10m, SubOf(elective, CreditProgressCalculator.OtherDeptKey).Confirmed);
        Assert.Equal(S.NotDone, elective.State);
        var sub = SubOf(elective, SubRequirementEvaluator.CountKeyPrefix + "選修三選一");
        Assert.Equal((1m, 0m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
        Assert.Contains(elective.Notes, n => n.Contains("選修三選一未達"));
    }

    [Fact]
    public async Task 人工智慧_修了三選一其中一門_系選修完成()
    {
        var rig = new Rig();
        rig.Confirm(Ai, 115);
        var s = rig.Student(Ai, 115);
        // 本系 35：普通物理學 2（三選一其中一門）＋11 門 3 學分的系選修
        rig.Pass(s, "普通物理學", "計算機概論", "行動應用程式開發", "大腦與認知科學", "Web應用程式開發", "電腦網路", "全端智慧系統實務",
            "平行程式設計", "作業系統", "虛擬與擴充實境", "資訊檢索與擷取", "智慧物聯網");
        rig.PassOtherDept(s, 3, 3, 4);

        var elective = await Elective(rig, s);
        Assert.Equal(S.Done, elective.State);
        var sub = SubOf(elective, SubRequirementEvaluator.CountKeyPrefix + "選修三選一");
        Assert.Equal((1m, 1m, S.Done), (sub.Required, sub.Confirmed, sub.State));
    }

    #endregion
}
