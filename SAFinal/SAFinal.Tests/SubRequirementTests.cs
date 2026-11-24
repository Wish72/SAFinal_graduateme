using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 選修限制條件的判定與學院共構列入他系（change add-engineering-and-ai-curriculum-rules，tasks 2.1、2.2）。
/// 以記憶體內的測試規則（RuleSnapshot）直接餵給計算器，不經資料庫；版本固定為已核對、系選修 39＝本系 30＋他系上限 9。
/// </summary>
public class SubRequirementTests
{
    private const string De = CreditCategories.DeptElective;
    private const string Pick2Name = "四大領域任選二";
    private static readonly string[] Four = ["資訊系統設計", "資訊應用技術", "計算機網路技術", "人工智慧"];

    private static SubRequirementSnapshot Pick2() => new(Pick2Name, Four, 2, 12m, null, []);
    private static SubRequirementSnapshot LabCount() =>
        new("＋選修實驗課", ["＋實驗課", "實驗課（專題類）"], 1, null, 4, [new SubCapSnapshot("實驗課（專題類）", 1)]);

    /// <summary>測試情境：逐門加入課程與修課紀錄，最後算出系選修進度。</summary>
    private sealed class Scn(decimal otherCap = 9, decimal inDept = 30, params SubRequirementSnapshot[] subs)
    {
        private readonly Dictionary<int, CourseClassification> _classes = [];
        private readonly List<EnrollmentSnapshot> _enrollments = [];
        private int _id;

        /// <summary>版本內的系選修課程（領域＋標記），學生以指定狀態修過。</summary>
        public Scn Course(string name, decimal credits, string? domain, string[]? tags = null, string term = "115-1",
            CourseStatus status = CourseStatus.Passed, bool confirmed = true, bool countsAsOtherDept = false)
        {
            var courseId = ++_id;
            _classes[courseId] = new CourseClassification(De, "系選修", confirmed, confirmed ? null : "待確認的原因", domain, tags, countsAsOtherDept);
            _enrollments.Add(new EnrollmentSnapshot(courseId, courseId, name, credits, term, status, null));
            return this;
        }

        /// <summary>同一門課再通過一次（重修）。</summary>
        public Scn Retake(string name, string term)
        {
            var first = _enrollments.First(e => e.CourseName == name);
            _enrollments.Add(new EnrollmentSnapshot(++_id + 1000, first.CourseId, name, first.Credits, term, CourseStatus.Passed, null));
            return this;
        }

        /// <summary>學生自填的他系課（版本內沒有採計規則）。</summary>
        public Scn Other(string name, decimal credits, string term = "115-1")
        {
            var courseId = ++_id;
            _enrollments.Add(new EnrollmentSnapshot(courseId, courseId, name, credits, term, CourseStatus.Passed, DeclaredCategory.OtherDept));
            return this;
        }

        public CategoryProgress Run()
        {
            CreditRequirementSnapshot[] credits =
            [
                new(CreditCategories.Total, "畢業總學分", 100, null, null, null, true, null),
                new(De, "系選修", inDept + otherCap, inDept, otherCap, null, true, null, subs),
            ];
            var rules = new RuleSnapshot(true, Completeness.Full, credits, _classes, []);
            return CreditProgressCalculator.Calculate(rules, _enrollments).Categories.Single(c => c.Key == De);
        }
    }

    private static CreditSub SubOf(CategoryProgress c, string key) => c.Sub.Single(x => x.Key == key);

    /// <summary>資工式情境：四大領域任選二（各至少 12 學分）；每門課 3 學分。</summary>
    private static Scn Cs() => new(9, 30, Pick2());

    private static Scn Courses(Scn s, string domain, int n, string[]? tags = null)
    {
        for (var i = 1; i <= n; i++) s.Course($"{domain}{i}", 3, domain, tags);
        return s;
    }

    #region 領域任選

    [Fact]
    public void 領域任選達成_兩個領域各達12學分_系選修已完成_明細2比2_備註列出各領域學分()
    {
        var s = Cs();
        Courses(s, "資訊系統設計", 5);   // 15
        Courses(s, "人工智慧", 4);       // 12
        Courses(s, "資訊應用技術", 1);   // 3
        s.Other("他系甲", 3).Other("他系乙", 3).Other("他系丙", 3);   // 9

        var c = s.Run();
        Assert.Equal(39m, c.Confirmed);
        Assert.Equal(S.Done, c.State);
        var sub = SubOf(c, "pick:" + Pick2Name);
        Assert.Equal((Pick2Name, 2m, 2m, S.Done), (sub.Name, sub.Required, sub.Confirmed, sub.State));
        Assert.Contains("資訊系統設計 15", sub.Note);
        Assert.Contains("人工智慧 12", sub.Note);
        Assert.Contains("資訊應用技術 3", sub.Note);
        Assert.DoesNotContain(c.Notes, n => n.Contains("未達"));
    }

    [Fact]
    public void 領域任選未達_人工智慧只有9學分_明細1比2_備註寫還需一個領域_列出最接近的領域與尚缺學分()
    {
        var s = Cs();
        Courses(s, "資訊系統設計", 5);   // 15
        Courses(s, "人工智慧", 3);       // 9
        Courses(s, "資訊應用技術", 2);   // 6：本系合計 30
        s.Other("他系甲", 3).Other("他系乙", 3).Other("他系丙", 3);

        var c = s.Run();
        Assert.Equal(39m, c.Confirmed);
        Assert.Equal(S.NotDone, c.State);
        var sub = SubOf(c, "pick:" + Pick2Name);
        Assert.Equal((2m, 1m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
        Assert.Contains("還需 1 個領域達 12 學分", sub.Note);
        Assert.Contains("最接近：人工智慧 9 學分，尚缺 3 學分", sub.Note);
        Assert.Contains(c.Notes, n => n.StartsWith(Pick2Name + "未達：") && n.Contains("最接近：人工智慧 9 學分"));
    }

    [Fact]
    public void 多領域課程只算一次_資料庫系統設計只算進其中一個領域_系選修已確認只加3()
    {
        var s = Cs();
        Courses(s, "資訊應用技術", 3);   // 9
        Courses(s, "計算機網路技術", 3); // 9
        s.Course("資料庫系統設計", 3, "資訊應用技術", ["計算機網路技術"]);

        var c = s.Run();
        Assert.Equal(21m, SubOf(c, CreditProgressCalculator.InDeptKey).Confirmed);   // 9＋9＋3，不是 24
        var sub = SubOf(c, "pick:" + Pick2Name);
        Assert.Equal(1m, sub.Confirmed);   // 只有一個領域達 12
        Assert.True(
            sub.Note!.Contains("資訊應用技術 12、計算機網路技術 9") || sub.Note.Contains("資訊應用技術 9、計算機網路技術 12"),
            sub.Note);
    }

    [Fact]
    public void 多領域課程枚舉所有分配_找出讓最多領域達標的分配_而不是固定算進第一個領域()
    {
        // A、B 各有固定 3 學分，兩門 3 學分課程同時屬於 A 與 B：一門給 A、一門給 B 才能兩個都到 6；全給 A 只有一個領域達標
        var s = new Scn(9, 30, new SubRequirementSnapshot("甲乙任選二", ["甲", "乙"], 2, 6m, null, []));
        s.Course("甲固定", 3, "甲").Course("乙固定", 3, "乙");
        s.Course("共用一", 3, "甲", ["乙"]).Course("共用二", 3, "甲", ["乙"]);

        var sub = SubOf(s.Run(), "pick:甲乙任選二");
        Assert.Equal((2m, 2m, S.Done), (sub.Required, sub.Confirmed, sub.State));
        Assert.Contains("甲 6", sub.Note);
        Assert.Contains("乙 6", sub.Note);
    }

    [Fact]
    public void 超過枚舉上限改用貪婪法_結果只會少算不會多算()
    {
        // 13 門各 1 學分、同時屬於甲與乙的課：2^13 > 4096 → 貪婪法。13 學分最多讓一個領域達 7，不可能兩個領域各達 7
        var s = new Scn(9, 30, new SubRequirementSnapshot("甲乙任選二", ["甲", "乙"], 2, 7m, null, []));
        for (var i = 1; i <= 13; i++) s.Course($"共用{i}", 1, "甲", ["乙"]);
        Assert.True(Math.Pow(2, 13) > SubRequirementEvaluator.MaxEnumeration);

        var c = s.Run();
        var sub = SubOf(c, "pick:甲乙任選二");
        Assert.Equal(1m, sub.Confirmed);
        Assert.Equal(S.NotDone, c.State);
        Assert.Equal(13m, SubOf(c, CreditProgressCalculator.InDeptKey).Confirmed);   // 學分只算一次
    }

    [Fact]
    public void 超過枚舉上限時貪婪法仍能讓兩個領域都達標_只要一種合法分配做得到()
    {
        var s = new Scn(9, 30, new SubRequirementSnapshot("甲乙任選二", ["甲", "乙"], 2, 6m, null, []));
        for (var i = 1; i <= 13; i++) s.Course($"共用{i}", 1, "甲", ["乙"]);   // 13 學分，6＋7
        var sub = SubOf(s.Run(), "pick:甲乙任選二");
        Assert.Equal(2m, sub.Confirmed);
    }

    [Fact]
    public void 領域任選的英文備註為英文()
    {
        var s = Cs();
        Courses(s, "資訊系統設計", 5);
        Courses(s, "人工智慧", 3);
        var c = TestCulture.En(() => s.Run());
        var sub = SubOf(c, "pick:" + Pick2Name);
        Assert.Contains("needs 1 more domain(s) with at least 12 credits", sub.Note);
        Assert.Contains("closest:", sub.Note);
        Assert.Contains(c.Notes, n => n.Contains("not met: needs 1 more domain(s)"));
    }

    #endregion

    #region 門數條件

    [Fact]
    public void 門數條件與計入上限_三門實驗課加專題研究兩門_專題類合計只算1門_4比4()
    {
        var s = new Scn(9, 30, LabCount());
        s.Course("實驗一", 1, "＋實驗課").Course("實驗二", 1, "＋實驗課").Course("實驗三", 1, "＋實驗課");
        s.Course("專題研究(1)", 3, "實驗課（專題類）").Course("專題研究(2)", 3, "實驗課（專題類）");

        var c = s.Run();
        var sub = SubOf(c, "count:＋選修實驗課");
        Assert.Equal(("＋選修實驗課", 4m, 4m, S.Done), (sub.Name, sub.Required, sub.Confirmed, sub.State));
        Assert.DoesNotContain(c.Notes, n => n.Contains("未達"));
    }

    [Fact]
    public void 門數條件未達_備註尚需幾門_並註明受上限標記最多計入幾門()
    {
        var s = new Scn(9, 30, LabCount());
        s.Course("實驗一", 1, "＋實驗課").Course("實驗二", 1, "＋實驗課");
        s.Course("專題研究(1)", 3, "實驗課（專題類）").Course("專題研究(2)", 3, "實驗課（專題類）");

        var c = s.Run();
        var sub = SubOf(c, "count:＋選修實驗課");
        Assert.Equal((4m, 3m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));   // 2＋專題類只算 1
        Assert.Contains("尚需 1 門", sub.Note);
        Assert.Contains("實驗課（專題類）最多計入 1 門", sub.Note);
        Assert.Contains(c.Notes, n => n.StartsWith("＋選修實驗課未達：") && n.Contains("尚需 1 門"));
        Assert.Equal(S.NotDone, c.State);
    }

    [Fact]
    public void 同時有受上限與不受上限標記的課_優先算進不受上限的()
    {
        // 專題研究同時標了不受上限的「＋實驗課」：每門都算
        var s = new Scn(9, 30, LabCount());
        s.Course("實驗一", 1, "＋實驗課").Course("實驗二", 1, "＋實驗課");
        s.Course("專題研究(1)", 3, "實驗課（專題類）", ["＋實驗課"]).Course("專題研究(2)", 3, "實驗課（專題類）", ["＋實驗課"]);

        Assert.Equal(4m, SubOf(s.Run(), "count:＋選修實驗課").Confirmed);
    }

    [Fact]
    public void 三選一未修_學分已足仍未完成_明細0比1_備註需通過其中一門()
    {
        var one = new SubRequirementSnapshot("三選一", ["三選一"], 1, null, 1, []);
        var s = new Scn(9, 30, one);
        Courses(s, "其他選修", 10);   // 30 學分本系選修
        s.Other("他系甲", 3).Other("他系乙", 3).Other("他系丙", 3);

        var c = s.Run();
        Assert.Equal(39m, c.Confirmed);
        Assert.Equal(S.NotDone, c.State);
        var sub = SubOf(c, "count:三選一");
        Assert.Equal((1m, 0m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
        Assert.Contains("尚需 1 門", sub.Note);

        // 修過其中一門就達成
        s.Course("普通物理學", 3, "三選一");
        Assert.Equal(1m, SubOf(s.Run(), "count:三選一").Confirmed);
    }

    #endregion

    #region 不計入：修習中、待確認、他系、重修

    [Fact]
    public void 修習中_待確認_他系_重複通過_都不計入限制條件()
    {
        var count3 = new SubRequirementSnapshot("甲領域三門", ["甲領域"], 1, null, 3, []);
        var s = new Scn(9, 30, count3);
        s.Course("已通過", 3, "甲領域", term: "114-1");
        s.Course("修習中", 3, "甲領域", status: CourseStatus.InProgress);
        s.Course("待確認課", 3, "甲領域", confirmed: false);                  // 採計規則待確認
        s.Course("修課狀態待確認", 3, "甲領域", status: CourseStatus.Unconfirmed);
        s.Course("未通過", 3, "甲領域", status: CourseStatus.Failed);
        s.Other("他系同名課", 3);                                               // 他系：沒有採計規則
        s.Retake("已通過", "115-1");                                           // 重修：第二筆待確認，不算第二門

        var c = s.Run();
        var sub = SubOf(c, "count:甲領域三門");
        Assert.Equal((3m, 1m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
        Assert.Equal(3m, c.InProgress);   // 修習中的 3 學分只列在修習中
    }

    [Fact]
    public void 單一領域至少X學分_他系與修習中不算_key名稱備註與英文維持醫管既有寫法()
    {
        var single = new SubRequirementSnapshot("系管理四選二", 6m);   // 舊寫法：名稱「系管理四選二至少」、key domain:
        var s = new Scn(9, 30, single);
        s.Course("財務管理", 3, "系管理四選二").Course("行銷管理", 3, "系管理四選二", status: CourseStatus.InProgress);
        s.Other("他系課", 3);

        var c = s.Run();
        var sub = SubOf(c, "domain:系管理四選二");
        Assert.Equal(("系管理四選二至少", 6m, 3m, S.NotDone), (sub.Name, sub.Required, sub.Confirmed, sub.State));
        Assert.Null(sub.Note);
        Assert.Contains("系管理四選二尚缺 3 學分", c.Notes);

        var en = TestCulture.En(() => s.Run());
        Assert.Equal("Department management courses (choose two of four) (minimum)", SubOf(en, "domain:系管理四選二").Name);
        Assert.Contains(en.Notes, n => n.Contains("is short by 3 credits"));
    }

    [Fact]
    public void 單一領域條件也看標記_第二個領域的課算進去()
    {
        var single = new SubRequirementSnapshot("計算機網路技術", 3m);
        var s = new Scn(9, 30, single);
        s.Course("資料庫系統設計", 3, "資訊應用技術", ["計算機網路技術"]);
        Assert.Equal(3m, SubOf(s.Run(), "domain:計算機網路技術").Confirmed);
    }

    [Fact]
    public void 類別規則未確認時_限制條件沿用待確認狀態()
    {
        var credits = new CreditRequirementSnapshot[]
        {
            new(CreditCategories.Total, "畢業總學分", 100, null, null, null, true, null),
            new(De, "系選修", 39, 30, 9, null, false, "分組條件待確認", [Pick2()]),
        };
        // 直接重建規則快照：類別規則未確認
        var classes = Enumerable.Range(1, 4).ToDictionary(i => i, i => new CourseClassification(De, "系選修", true, null, "人工智慧"));
        var enrollments = Enumerable.Range(1, 4).Select(i => new EnrollmentSnapshot(i, i, $"人工智慧{i}", 3, "115-1", CourseStatus.Passed, null)).ToList();
        var cat = CreditProgressCalculator.Calculate(new RuleSnapshot(true, Completeness.Full, credits, classes, []), enrollments)
            .Categories.Single(c => c.Key == De);
        Assert.Equal(S.Pending, cat.State);
        Assert.Equal(S.Pending, SubOf(cat, "pick:" + Pick2Name).State);
    }

    #endregion

    #region 學院共構列入他系

    [Fact]
    public void 學院共構與他系共用上限_上限3_共構2加他系3_承認3_超過2學分不採計()
    {
        var s = new Scn(otherCap: 3, inDept: 9);
        s.Course("英語口說與報告(1)", 2, "工學院共構選修", term: "115-1", countsAsOtherDept: true);   // 學院共構：以他系計算
        s.Other("他系課", 3, term: "115-2");

        var c = s.Run();
        var other = SubOf(c, CreditProgressCalculator.OtherDeptKey);
        Assert.Equal((3m, 3m, "已修 5，最多承認 3"), (other.Required, other.Confirmed, other.Note));
        Assert.Equal(3m, c.Confirmed);
        Assert.Equal(0m, SubOf(c, CreditProgressCalculator.InDeptKey).Confirmed);   // 不算本系選修
        // 依學期由早到晚：共構 2 學分全數承認，他系課跨過上限，只承認 1 學分，超過的 2 學分不採計
        Assert.Contains(c.Counted, i => i.CourseName == "英語口說與報告(1)" && i.Credits == 2);
        Assert.Contains(c.Counted, i => i.CourseName == "他系課" && i.Credits == 1 && i.Note!.Contains("僅承認 1 學分"));
        var notCounted = Assert.Single(c.NotCounted);
        Assert.Equal(("他系課", 2m), (notCounted.CourseName, notCounted.Credits));
        Assert.Empty(c.PendingItems);   // 學院共構不列為待確認
    }

    [Fact]
    public void 學院共構列入他系_修習中也列在選修的修習中學分()
    {
        var s = new Scn(otherCap: 9, inDept: 30);
        s.Course("英語口說與報告(1)", 2, "工學院共構選修", status: CourseStatus.InProgress, countsAsOtherDept: true);
        var c = s.Run();
        Assert.Equal(2m, c.InProgress);
        Assert.Equal(0m, c.Confirmed);
    }

    [Fact]
    public void 管院共構維持原規則_採計規則待確認時學分列在待確認_不列入他系()
    {
        // 管院共構：建為待確認的系選修採計規則（RuleConfirmed=false），CountsAsOtherDept 為 false
        var s = new Scn(otherCap: 9, inDept: 30);
        s.Course("平台策略", 3, null, confirmed: false);
        var c = s.Run();
        Assert.Equal(0m, c.Confirmed);
        var pending = Assert.Single(c.PendingItems);
        Assert.Equal("平台策略", pending.CourseName);
        Assert.Equal(0m, SubOf(c, CreditProgressCalculator.OtherDeptKey).Confirmed);
    }

    #endregion
}
