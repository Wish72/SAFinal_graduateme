using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Server.Services.Seeding;
using SAFinal.Tests.Support;
using Xunit;
using Rig = SAFinal.Tests.Support.RealSeedRig;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 管理學院四系（工商、數金、醫管、工設）加資管的規則範圍與行為（change add-management-college-curriculum-rules，tasks 2.3、3.3、4.3、5.3、6.3）。
/// 以 Data/Seed 下實際的規則檔匯入 InMemory 資料庫，再透過真實的進度服務與課程清單服務驗證；
/// 規則檔的核對狀態都是未核對，需要「已核對」的情境在測試裡把該版本 RulesConfirmed 設為 true。
/// </summary>
public class ManagementCollegeRuleTests
{
    private const string Ba = "工商管理學系", Dfin = "數位金融科技學系", Hcm = "醫務管理學系", Id = "工業設計學系", Im = "資訊管理學系";

    private static async Task<CreditProgress> Credits(Rig rig, Student s) => (await rig.Progress.GetAsync(s)).Credits!;
    private static CategoryProgress Cat(CreditProgress p, string key) => p.Categories.Single(c => c.Key == key);

    #region 規則範圍（tasks 2.3）

    private const string Ee = "電機工程學系", Ele = "電子工程學系", Me = "機械工程學系", Csie = "資訊工程學系",
        Cme = "化工與材料工程學系", Bme = "生物醫學工程學系", Ai = "人工智慧學系";

    private const string Med = "醫學系", Cm = "中醫學系", Nur = "護理學系", Mt = "醫學生物技術暨檢驗學系", Mirs = "醫學影像暨放射科學系",
        Pt = "物理治療學系", Ot = "職能治療學系", Rt = "呼吸治療學系", Bms = "生物醫學系";

    /// <summary>有規則的 21 個系所，各學制／修讀方式匯入的入學年度（change add-medical-college-curriculum-rules，tasks 10.1）。</summary>
    private static readonly (string Dept, string Program, string? StudyMode, int[] Years)[] Scope =
    [
        (Im, "學士班", null, [112, 113, 114, 115]), (Ba, "學士班", null, [112, 113, 114, 115]), (Id, "學士班", null, [112, 113, 114]),
        (Hcm, "學士班", null, [112, 113, 114, 115]), (Dfin, "學士班", null, [112, 113, 114, 115]),
        (Ee, "學士班", null, [112, 113, 114, 115]), (Ele, "學士班", null, [112, 113]), (Me, "學士班", null, [112, 113, 114]),
        (Csie, "學士班", null, [112, 113, 114, 115]), (Cme, "學士班", null, [112, 113, 114, 115]), (Bme, "學士班", null, [112, 113, 114, 115]),
        (Ai, "學士班", null, [112, 113, 114, 115]),
        (Med, "學士班", null, [110, 111, 112, 113, 114, 115]),
        (Cm, "學士班", "單主修", [109, 110, 111, 112, 113, 114, 115]), (Cm, "學士班", "雙主修", [109, 110, 111, 112, 113, 114, 115]),
        (Nur, "學士班", null, [112, 113, 114, 115]), (Nur, "學士後", null, [112, 113, 114, 115]),
        (Mt, "學士班", null, [112, 113, 114, 115]), (Mirs, "學士班", null, [112, 113, 114, 115]), (Pt, "學士班", null, [112, 113, 114, 115]),
        (Ot, "學士班", null, [112, 113, 114, 115]), (Rt, "學士班", null, [112, 113, 114, 115]), (Bms, "學士班", null, [112, 113, 114, 115]),
    ];

    [Fact]
    public void 規則範圍_二十一系所共二十三個學制修讀方式都有學分要求()
    {
        var rig = new Rig();
        var depts = rig.Db.CreditRequirements.Select(r => r.CurriculumVersion.Department).Distinct().ToList();
        Assert.Equal(Scope.Select(x => x.Dept).Distinct().Order(StringComparer.Ordinal).ToList(), depts.Order(StringComparer.Ordinal).ToList());
        Assert.Equal(21, depts.Count);

        // 規則檔的每個版本都匯入，每版本的類別數依規則檔（各系不同）
        var dir = Path.Combine(AppContext.BaseDirectory, "Data", "Seed");
        var files = CurriculumRuleFile.FindAll(dir).Select(CurriculumRuleFile.Load).ToDictionary(f => f.Department);
        foreach (var (dept, program, mode, years) in Scope)
        {
            var versions = files[dept].Versions.Where(v => (v.Program ?? "學士班") == program && v.StudyMode == mode).ToList();
            Assert.Equal(years, versions.Select(v => v.DocumentYear).Order().ToArray());
            foreach (var v in versions)
            {
                var count = rig.Db.CreditRequirements.Count(r => r.CurriculumVersion.Department == dept && r.CurriculumVersion.Program == program
                    && r.CurriculumVersion.StudyMode == mode && r.CurriculumVersion.DocumentYear == v.DocumentYear);
                Assert.True(count > 0, $"{dept} {program} {mode} {v.DocumentYear} 沒有學分要求");
                Assert.Equal(v.CreditRequirements.Count, count);
            }
        }
        Assert.Equal(Scope.Length, Scope.Select(x => (x.Dept, x.Program, x.StudyMode)).Distinct().Count());

        // 實際規則檔：資管已核對，其餘二十系都是未核對（待組員核對）
        Assert.All(rig.Db.CurriculumVersions.Where(v => v.Department == Im && v.Track == null), v => Assert.True(v.RulesConfirmed));
        var others = Scope.Select(x => x.Dept).Where(d => d != Im).Distinct().ToArray();
        Assert.All(rig.Db.CurriculumVersions.Where(v => others.Contains(v.Department)), v => Assert.False(v.RulesConfirmed));
    }

    [Fact]
    public void 建置輸出包含全部規則檔_共二十一個()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Data", "Seed");
        var names = CurriculumRuleFile.FindAll(dir).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(21, names.Count);
        Assert.Equal(new[]
        {
            "curriculum-ai.json", "curriculum-ba.json", "curriculum-bme.json", "curriculum-bms.json", "curriculum-cm.json", "curriculum-cme.json",
            "curriculum-csie.json", "curriculum-dfin.json", "curriculum-ee.json", "curriculum-ele.json", "curriculum-hcm.json", "curriculum-id.json",
            "curriculum-im.json", "curriculum-me.json", "curriculum-med.json", "curriculum-mirs.json", "curriculum-mt.json", "curriculum-nur.json",
            "curriculum-ot.json", "curriculum-pt.json", "curriculum-rt.json",
        }.Order(StringComparer.Ordinal).ToList(), names);
    }

    [Fact]
    public async Task 範圍外年度的系所顯示尚未支援此年度_不顯示判定()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Im, 111));
        Assert.Equal(ApplicabilityStates.UnsupportedYear, p.Applicability.State);
        Assert.Null(p.Credits);
        Assert.Empty(p.Required);
    }

    #endregion

    #region 工商（tasks 3.3）

    [Fact]
    public async Task 工商115_他系已通過15學分_承認15比27_全部計入系選修()
    {
        var rig = new Rig();
        rig.Confirm(Ba, 115);
        var s = rig.Student(Ba, 115);
        rig.PassOtherDept(s, 3, 3, 3, 3, 3);

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(59m, elective.Required);
        Assert.Equal(15m, elective.Confirmed);
        var other = elective.Sub.Single(x => x.Key == CreditProgressCalculator.OtherDeptKey);
        Assert.Equal((27m, 15m), (other.Required, other.Confirmed));
        Assert.Empty(elective.NotCounted);   // 沒有任何一門被判超過上限
    }

    [Fact]
    public async Task 工商學生通過平台策略_計入系選修已確認學分_不是待確認()
    {
        var rig = new Rig();
        rig.Confirm(Ba, 115);
        var s = rig.Student(Ba, 115);
        rig.Pass(s, "平台策略");

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(3m, elective.Confirmed);
        Assert.Equal(0m, elective.Pending);
        Assert.Contains(elective.Counted, i => i.CourseName == "平台策略");
        Assert.Empty(elective.PendingItems);
    }

    [Fact]
    public async Task 工商112_沒修企業實習_只通過創新創業實務講座與策略管理_企業實習待確認_註明須同時修畢兩門()
    {
        var rig = new Rig();
        rig.Confirm(Ba, 112);
        var s = rig.Student(Ba, 112);
        rig.Pass(s, "創新創業實務講座", "策略管理");

        var required = (await rig.Progress.GetAsync(s)).Required.Single(r => r.CourseName == "企業實習");
        Assert.Equal(S.Pending, required.State);          // 不是已完成
        Assert.Null(required.ViaSubstitute);
        Assert.NotNull(required.Note);
        Assert.Contains("同時修畢", required.Note);
        Assert.Contains("科目表備註 8", required.Note);
        // 學生沒有修企業實習時其他必修不受影響
        Assert.Equal(S.NotDone, (await rig.Progress.GetAsync(s)).Required.Single(r => r.CourseName == "微積分").State);
    }

    [Fact]
    public async Task 工商115學生的新增課程清單_含管理數學且標示系必修()
    {
        var rig = new Rig();
        var s = rig.Student(Ba, 115);

        var list = await rig.Courses.GetCoursesAsync(s);
        var math = list.Single(c => c.Name == "管理數學");
        Assert.Equal(CreditCategories.DeptRequired, math.Category);
        Assert.Equal("系必修", math.CategoryName);
        Assert.True(math.Required);
        // 系選修與管院共構必修也在清單裡，各課標示所屬類別
        Assert.Equal(CreditCategories.DeptElective, list.Single(c => c.Name == "平台策略").Category);
        Assert.Equal(CreditCategories.CollegeRequired, list.Single(c => c.Name == "統計學(1)").Category);
    }

    #endregion

    #region 數金（tasks 4.3）

    [Fact]
    public async Task 數金115_本系選修20_他系16_版本已核對_系選修已完成_要求36()
    {
        var rig = new Rig();
        rig.Confirm(Dfin, 115);
        var s = rig.Student(Dfin, 115);
        rig.Pass(s, "企業概論", "永續金融導論", "財務報表分析", "財務理論與評價", "國際金融與投資", "數量方法與應用", "資料庫管理", "金融創新實務演講");   // 2+2+3+3+3+3+3+1＝20
        rig.PassOtherDept(s, 3, 3, 3, 3, 4);                                                                                                         // 16

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(36m, elective.Required);
        Assert.Equal(36m, elective.Confirmed);
        Assert.Equal(S.Done, elective.State);
        Assert.Equal(20m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.InDeptKey).Confirmed);
    }

    [Fact]
    public async Task 數金系選修備註含資產管理所碩士班課程認列_類別狀態不因此待確認()
    {
        var rig = new Rig();
        rig.Confirm(Dfin, 115);
        var s = rig.Student(Dfin, 115);
        rig.Pass(s, "企業概論", "永續金融導論", "財務報表分析", "財務理論與評價", "國際金融與投資", "數量方法與應用", "資料庫管理", "金融創新實務演講");
        rig.PassOtherDept(s, 3, 3, 3, 3, 4);

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Contains(elective.Notes, n => n.Contains("修讀資產管理研究所碩士班課程，其課程學分得認列為系選修學分"));
        Assert.Equal(S.Done, elective.State);   // 放寬型規定只列備註，不改變狀態
        Assert.DoesNotContain(elective.Notes, n => n.Contains("尚未確認") || n.Contains("尚未核對"));
    }

    #endregion

    #region 醫管（tasks 5.3）

    // 本系選修 26 學分：系管理四選二的「財務管理」「行銷管理」共 6 學分，加上 20 學分其他本系選修（領域為「系選修」）
    private static readonly string[] HcmNonCore =
        ["管理學", "設計導論", "溝通技巧與表達", "英文口語溝通", "精神醫學", "生物科技與社會", "慢性醫療照護管理", "高齡社會學", "醫療健康生態系管理實務"];   // 3＋3＋2＋2＋2＋2＋2＋2＋2＝20
    private static readonly string[] HcmElectives26 = ["財務管理", "行銷管理", .. HcmNonCore];

    private static string SubKey(string domain) => CreditProgressCalculator.DomainKeyPrefix + domain;

    [Fact]
    public async Task 醫管115_版本已核對_系選修37學分_四選二通過6學分_系選修已完成_子條件明細6比6()
    {
        var rig = new Rig();
        rig.Confirm(Hcm, 115);
        var s = rig.Student(Hcm, 115);
        rig.Pass(s, HcmElectives26);        // 含財務管理、行銷管理，四選二 6 學分
        rig.PassOtherDept(s, 3, 3, 3, 2);   // 11

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(37m, elective.Required);
        Assert.Equal(37m, elective.Confirmed);
        Assert.Equal(S.Done, elective.State);                        // 由系統檢核，不再是待確認
        Assert.DoesNotContain(elective.Notes, n => n.Contains("系統未檢核"));
        var sub = elective.Sub.Single(x => x.Key == SubKey("系管理四選二"));
        Assert.Equal("系管理四選二至少", sub.Name);
        Assert.Equal((6m, 6m, S.Done), (sub.Required, sub.Confirmed, sub.State));
        Assert.Equal(26m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.InDeptKey).Confirmed);
        Assert.Equal(11m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.OtherDeptKey).Confirmed);
    }

    [Fact]
    public async Task 醫管115_四選二只通過財務管理3學分_系選修未完成_備註尚缺3學分_已確認仍37()
    {
        var rig = new Rig();
        rig.Confirm(Hcm, 115);
        var s = rig.Student(Hcm, 115);
        // 本系 26：財務管理 3＋其他本系選修 20＋再補 3 學分的非四選二課程
        rig.Pass(s, ["財務管理", .. HcmNonCore, "設計思考概論"]);
        rig.PassOtherDept(s, 3, 3, 3, 2);

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(26m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.InDeptKey).Confirmed);
        Assert.Equal(37m, elective.Confirmed);                       // 已確認學分照算
        Assert.Equal(0m, elective.Missing);
        Assert.Equal(S.NotDone, elective.State);                     // 子條件未達 → 未完成
        Assert.Contains("系管理四選二尚缺 3 學分", elective.Notes);
        var sub = elective.Sub.Single(x => x.Key == SubKey("系管理四選二"));
        Assert.Equal((6m, 3m, S.NotDone), (sub.Required, sub.Confirmed, sub.State));
    }

    [Fact]
    public async Task 醫管115_財務管理已通過_行銷管理修習中_子條件3學分_未完成_行銷管理列修習中()
    {
        var rig = new Rig();
        rig.Confirm(Hcm, 115);
        var s = rig.Student(Hcm, 115);
        rig.Pass(s, ["財務管理", .. HcmNonCore, "設計思考概論"]);
        rig.PassOtherDept(s, 3, 3, 3, 2);
        rig.Take(s, "行銷管理");

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        var sub = elective.Sub.Single(x => x.Key == SubKey("系管理四選二"));
        Assert.Equal(3m, sub.Confirmed);                             // 修習中不算
        Assert.Equal(S.NotDone, elective.State);
        Assert.Equal(3m, elective.InProgress);                       // 行銷管理 3 學分列在修習中
        Assert.DoesNotContain(elective.Counted, i => i.CourseName == "行銷管理");
        Assert.Contains("系管理四選二尚缺 3 學分", elective.Notes);
    }

    [Fact]
    public async Task 醫管115_他系課程不算進四選二子條件_英文備註為英文()
    {
        var rig = new Rig();
        rig.Confirm(Hcm, 115);
        var s = rig.Student(Hcm, 115);
        rig.PassOtherDept(s, 3, 3, 3, 2);   // 他系即使有同名課，也沒有採計規則，不算領域學分
        var zh = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(0m, zh.Sub.Single(x => x.Key == SubKey("系管理四選二")).Confirmed);
        Assert.Contains("系管理四選二尚缺 6 學分", zh.Notes);

        var en = TestCulture.En(() => Cat(rig.Progress.GetAsync(s).GetAwaiter().GetResult().Credits!, CreditCategories.DeptElective));
        Assert.Contains(en.Sub, x => x.Key == SubKey("系管理四選二") && x.Name == "Department management courses (choose two of four) (minimum)");
        Assert.Contains(en.Notes, n => n.Contains("is short by 6 credits"));
        Assert.All(en.Notes.Concat(en.Sub.Select(x => x.Name)), t => Assert.DoesNotContain(t, c => c is >= '一' and <= '鿿'));
    }

    [Fact]
    public async Task 類別規則未確認時學分照算_類別待確認並顯示原因_已確認37_尚缺0_26學分不在待確認()
    {
        var rig = new Rig();
        rig.Confirm(Hcm, 115);
        // 模擬「無法寫成子條件的限制」：把醫管 115 系選修類別標為未確認並寫明原因（不含子條件）
        var req = rig.Db.CreditRequirements.Include(r => r.SubRequirements)
            .Single(r => r.CurriculumVersion.Department == Hcm && r.CurriculumVersion.DocumentYear == 115 && r.Category == CreditCategories.DeptElective);
        req.RuleConfirmed = false;
        req.PendingReason = "系統無法檢核的條件";
        rig.Db.CreditSubRequirements.RemoveRange(req.SubRequirements);
        rig.Db.SaveChanges();
        var s = rig.Student(Hcm, 115);
        rig.Pass(s, HcmElectives26);
        rig.PassOtherDept(s, 3, 3, 3, 2);

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(S.Pending, elective.State);
        Assert.Contains("系統無法檢核的條件", elective.Notes);
        Assert.Equal(37m, elective.Confirmed);
        Assert.Equal(0m, elective.Missing);
        Assert.Equal(0m, elective.Pending);
        Assert.Empty(elective.PendingItems);                         // 這 26 學分不列在待確認
        Assert.Equal(26m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.InDeptKey).Confirmed);
    }

    [Fact]
    public async Task 醫管113未核對_各類別與必修都是待確認並註明規則尚未核對()
    {
        var rig = new Rig();
        var s = rig.Student(Hcm, 113);
        rig.Pass(s, "微積分", "公共衛生學");

        var r = await rig.Progress.GetAsync(s);
        Assert.False(r.Applicability.RulesConfirmed);
        Assert.Contains(r.Applicability.Notes, n => n.Contains("規則尚未核對"));
        Assert.All(r.Credits!.Categories, c =>
        {
            Assert.Equal(S.Pending, c.State);
            Assert.Contains(c.Notes, n => n.Contains("規則尚未核對"));
        });
        Assert.NotEmpty(r.Required);
        Assert.All(r.Required, x =>
        {
            Assert.Equal(S.Pending, x.State);
            Assert.Contains("規則尚未核對", x.Note);
        });
    }

    #endregion

    #region 工設（tasks 6.3）

    [Fact]
    public async Task 工設114已核對_通過跨領域創新設計_未修工業設計1_工業設計1已完成_註明替代課與依據()
    {
        var rig = new Rig();
        rig.Confirm(Id, 114);
        var s = rig.Student(Id, 114);
        rig.Pass(s, "跨領域創新設計");

        var item = (await rig.Progress.GetAsync(s)).Required.Single(r => r.CourseName == "工業設計(1)");
        Assert.Equal(S.Done, item.State);
        Assert.NotNull(item.ViaSubstitute);
        Assert.Equal("跨領域創新設計", item.ViaSubstitute!.CourseName);
        Assert.Contains("科目表備註 4", item.ViaSubstitute.Basis);
        // 另一學期的主軸必修（工業設計(2)）沒修就仍是未完成
        Assert.Equal(S.NotDone, (await rig.Progress.GetAsync(s)).Required.Single(r => r.CourseName == "工業設計(2)").State);
        // 替代課視同必修：學分算進系必修，課程清單也列得出來並標示系必修
        Assert.Equal(5m, Cat(await Credits(rig, s), CreditCategories.DeptRequired).Confirmed);
        Assert.Equal(CreditCategories.DeptRequired, (await rig.Courses.GetCoursesAsync(s)).Single(c => c.Name == "跨領域創新設計").Category);
    }

    [Fact]
    public async Task 工設115入學_套用114版規則_各類要求同114_註明沿用114()
    {
        var rig = new Rig();
        var s114 = rig.Student(Id, 114);
        var s115 = rig.Student(Id, 115);

        var p115 = await rig.Progress.GetAsync(s115);
        var p114 = await rig.Progress.GetAsync(s114);
        Assert.True(p115.Applicability.CarriedOver);
        Assert.Equal(114, p115.Applicability.CarriedOverFromYear);
        Assert.Equal(114, p115.Applicability.DocumentYear);
        Assert.Contains("沿用", p115.Applicability.Label);
        Assert.Contains(p115.Applicability.Notes, n => n.Contains("沿用 114"));
        Assert.Equal(p114.Credits!.Categories.Select(c => (c.Key, c.Required)), p115.Credits!.Categories.Select(c => (c.Key, c.Required)));
        Assert.Equal(63m, Cat(p115.Credits, CreditCategories.DeptRequired).Required);
        Assert.Equal(38m, Cat(p115.Credits, CreditCategories.DeptElective).Required);
    }

    [Fact]
    public async Task 工設學生通過平台策略_列為系選修待確認_原因是待系辦確認()
    {
        var rig = new Rig();
        rig.Confirm(Id, 114);
        var s = rig.Student(Id, 114);
        rig.Pass(s, "平台策略");

        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(0m, elective.Confirmed);
        Assert.Equal(3m, elective.Pending);
        var item = Assert.Single(elective.PendingItems);
        Assert.Equal("平台策略", item.CourseName);
        Assert.Equal("管院共構選修是否列入本系選修，待系辦確認", item.Reason);
    }

    #endregion

    #region 資管（T-04）

    [Fact]
    public async Task 資管112_通過企業概論_未修管理學_管理學仍未完成()
    {
        var rig = new Rig();
        var s = rig.Student(Im, 112);
        rig.Pass(s, "企業概論");

        var required = (await rig.Progress.GetAsync(s)).Required;
        Assert.Equal(S.NotDone, required.Single(r => r.CourseName == "管理學").State);   // 不因課名相近自動抵認
        Assert.Null(required.Single(r => r.CourseName == "管理學").ViaSubstitute);
        Assert.False(rig.Db.CourseSubstitutionRules.Any(x => x.RequiredCourseRequirement.CurriculumVersion.Department == Im));
    }

    #endregion
}
