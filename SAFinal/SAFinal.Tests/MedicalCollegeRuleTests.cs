using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using Xunit;
using Rig = SAFinal.Tests.Support.RealSeedRig;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// 醫學院各系的規則行為（change add-medical-college-curriculum-rules，tasks 5.2、6.2、7.2、8.2）。
/// 以 Data/Seed 下實際的規則檔（curriculum-med/cm/nur/mt/mirs/pt/ot/rt/bms.json）匯入 InMemory 資料庫，
/// 再透過真實的進度服務與課程清單服務驗證；規則檔的核對狀態都是未核對，需要「已核對」的情境以 Rig.Confirm 標記。
/// 課名、學分與類別都取自實際規則檔。
/// </summary>
public class MedicalCollegeRuleTests
{
    private const string Med = "醫學系", Cm = "中醫學系", Nur = "護理學系", Mirs = "醫學影像暨放射科學系",
        Pt = "物理治療學系", Ot = "職能治療學系", Bms = "生物醫學系";
    private const string Single = "單主修", Dual = "雙主修", PostBach = "學士後";

    private static async Task<CreditProgress> Credits(Rig rig, Student s) => (await rig.Progress.GetAsync(s)).Credits!;
    private static CategoryProgress Cat(CreditProgress p, string key) => p.Categories.Single(c => c.Key == key);

    #region 醫學系（tasks 5.2）

    [Fact]
    public async Task 醫學系110_適用110版_不是尚未支援()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Med, 110));
        Assert.Equal(ApplicabilityStates.Ok, p.Applicability.State);
        Assert.NotEqual(ApplicabilityStates.UnsupportedYear, p.Applicability.State);
        Assert.Equal(110, p.Applicability.DocumentYear);
        Assert.Contains("110 學年度入學必選修科目表", p.Applicability.Label);
        Assert.NotNull(p.Credits);
        Assert.Equal(162m, Cat(p.Credits!, CreditCategories.DeptRequired).Required);   // 110 版系必修 162
        Assert.Equal(224m, p.Credits.Total.Required);
    }

    [Fact]
    public async Task 醫學系113_系選修有要求與本系下限_不是規則未取得()
    {
        var rig = new Rig();
        var elective = Cat(await Credits(rig, rig.Student(Med, 113)), CreditCategories.DeptElective);
        Assert.NotEqual(S.RuleMissing, elective.State);
        Assert.Equal(33m, elective.Required);
        // 規則檔：醫學人文系選修（領域條件）至少 13 學分；本系選修合計下限 29（13＋六年級實習選修 16）
        Assert.Contains(elective.Sub, x => x.Key.StartsWith(CreditProgressCalculator.DomainKeyPrefix) && x.Name.Contains("醫學人文系選修") && x.Required == 13m);
        Assert.Equal(29m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.InDeptKey).Required);
        Assert.Equal(4m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.OtherDeptKey).Required);
    }

    [Fact]
    public async Task 醫學系109_尚未支援_註記110到115()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Med, 109));
        Assert.Equal(ApplicabilityStates.UnsupportedYear, p.Applicability.State);
        Assert.Contains(p.Applicability.Notes, n => n.Contains("110～115"));
        Assert.Null(p.Credits);
    }

    #endregion

    #region 中醫學系（tasks 6.2）

    [Fact]
    public async Task 中醫115單主修與雙主修_總學分297點5與314_必修清單不同()
    {
        var rig = new Rig();
        var ps = await rig.Progress.GetAsync(rig.Student(Cm, 115, studyMode: Single));
        var pd = await rig.Progress.GetAsync(rig.Student(Cm, 115, studyMode: Dual));
        Assert.Equal(297.5m, ps.Credits!.Total.Required);
        Assert.Equal(314m, pd.Credits!.Total.Required);
        Assert.Equal(262.5m, Cat(ps.Credits, CreditCategories.DeptRequired).Required);
        Assert.Equal(267m, Cat(pd.Credits, CreditCategories.DeptRequired).Required);
        Assert.NotEqual(ps.Required.Select(r => r.CourseName).Order().ToList(), pd.Required.Select(r => r.CourseName).Order().ToList());
        Assert.NotEqual(ps.Required.Count, pd.Required.Count);   // 單主修 111 門、雙主修 115 門
    }

    [Fact]
    public async Task 中醫109雙主修_適用109版()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Cm, 109, studyMode: Dual));
        Assert.Equal(ApplicabilityStates.Ok, p.Applicability.State);
        Assert.Equal(109, p.Applicability.DocumentYear);
        Assert.Contains("109 學年度入學必選修科目表", p.Applicability.Label);
        Assert.Equal(317m, p.Credits!.Total.Required);   // 109 雙主修版
        Assert.Equal(266m, Cat(p.Credits, CreditCategories.DeptRequired).Required);
    }

    [Fact]
    public async Task 中醫109單主修_長學制舊年度_不是尚未支援()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Cm, 109, studyMode: Single));
        Assert.Equal(ApplicabilityStates.Ok, p.Applicability.State);
        Assert.Equal(109, p.Applicability.DocumentYear);
        Assert.Contains("109 學年度入學必選修科目表", p.Applicability.Label);
        Assert.Equal(300m, p.Credits!.Total.Required);   // 109 單主修版
    }

    [Fact]
    public async Task 中醫未選修讀方式_仍是need_study_mode()
    {
        var rig = new Rig();
        foreach (var year in new[] { 109, 115 })
        {
            var p = await rig.Progress.GetAsync(rig.Student(Cm, year));
            Assert.Equal(ApplicabilityStates.NeedStudyMode, p.Applicability.State);
            Assert.Null(p.Credits);
        }
    }

    #endregion

    #region 護理學系（tasks 7.2）

    [Fact]
    public async Task 護理學士後115_總學分88_只有系必修與系選修_沒有通識()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Nur, 115, program: PostBach));
        Assert.Equal(ApplicabilityStates.Ok, p.Applicability.State);
        Assert.Equal(88m, p.Credits!.Total.Required);
        Assert.Equal([CreditCategories.DeptRequired, CreditCategories.DeptElective], p.Credits.Categories.Select(c => c.Key));
        Assert.DoesNotContain(p.Credits.Categories, c => c.Key == CreditCategories.GeneralEd);
        Assert.Equal(83m, Cat(p.Credits, CreditCategories.DeptRequired).Required);
        Assert.Equal(5m, Cat(p.Credits, CreditCategories.DeptElective).Required);
        Assert.Equal(34, p.Required.Count);   // 學士後必修清單（學士班為 35 門、129 學分）
    }

    [Fact]
    public async Task 護理學士班115_仍顯示通識_總學分129()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Nur, 115));
        Assert.Equal(ApplicabilityStates.Ok, p.Applicability.State);
        Assert.Equal(129m, p.Credits!.Total.Required);
        Assert.Equal([CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd], p.Credits.Categories.Select(c => c.Key));
        Assert.Equal(25m, Cat(p.Credits, CreditCategories.GeneralEd).Required);
        Assert.Equal(35, p.Required.Count);
    }

    #endregion

    #region 醫技、醫放、物治、職治、呼治、生醫（tasks 8.2）

    [Fact]
    public async Task 生醫115_頂端註明畢業總學分待確認與學程_各類別判定照常()
    {
        var rig = new Rig();
        rig.Confirm(Bms, 115);
        var s = rig.Student(Bms, 115);

        // 通過全部系必修課（類別判定照常計算，不因總學分待確認而受影響）
        var vid = rig.Db.CurriculumAssignments.Single(a => a.Department == Bms && a.AdmissionYear == 115).CurriculumVersionId;
        foreach (var r in rig.Db.RequiredCourseRequirements.Where(r => r.CurriculumVersionId == vid))
            rig.Db.Enrollments.Add(new Enrollment { StudentId = s.Id, CourseId = r.CourseId, Term = "115-1", Status = CourseStatus.Passed });
        rig.Db.SaveChanges();

        var p = await rig.Progress.GetAsync(s);
        var note = Assert.Single(p.Applicability.Notes, n => n.StartsWith("畢業總學分待確認："));
        Assert.Contains("學程", note);
        Assert.Contains("生醫研究專業學程", note);
        var required = Cat(p.Credits!, CreditCategories.DeptRequired);
        Assert.Equal(56m, required.Required);
        Assert.Equal(56m, required.Confirmed);
        Assert.Equal(S.Done, required.State);
    }

    [Fact]
    public async Task 職治114_採用115點4點10修訂版()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Ot, 114));
        Assert.Equal(ApplicabilityStates.Ok, p.Applicability.State);
        Assert.Equal(114, p.Applicability.DocumentYear);
        Assert.Equal("115.4.10修訂版", p.Applicability.VersionLabel);
        Assert.Contains("115.4.10", p.Applicability.Label);
        // 114.4.11 版不在規則內：職治 114 只有一份現行版本
        Assert.Single(rig.Db.CurriculumVersions.Where(v => v.Department == Ot && v.DocumentYear == 114 && v.Status == VersionStatus.Current));
        Assert.Equal(138m, p.Credits!.Total.Required);
    }

    [Fact]
    public async Task 醫放_通過列為系選修的他系課程_計入系選修已確認學分()
    {
        var rig = new Rig();
        rig.Confirm(Mirs, 115);
        var s = rig.Student(Mirs, 115);
        var vid = rig.Db.CurriculumAssignments.Single(a => a.Department == Mirs && a.AdmissionYear == 115).CurriculumVersionId;

        // 規則檔 domain 為「他系課程（列為系選修）」的課（細胞生物學、生物化學、分子生物學、藥理學概論，各 2 學分）
        var listed = rig.Db.CourseCreditRules.Include(r => r.Course)
            .Where(r => r.CreditRequirement.CurriculumVersionId == vid && r.Domain == "他系課程（列為系選修）")
            .Select(r => r.Course.Name).ToList();
        Assert.Contains("細胞生物學", listed);

        rig.Pass(s, "細胞生物學");
        var elective = Cat(await Credits(rig, s), CreditCategories.DeptElective);
        Assert.Equal(2m, elective.Confirmed);
        Assert.Contains(elective.Counted, i => i.CourseName == "細胞生物學");
        Assert.Equal(2m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.InDeptKey).Confirmed);   // 列為系選修，不是他系選修
        Assert.Equal(0m, elective.Sub.Single(x => x.Key == CreditProgressCalculator.OtherDeptKey).Confirmed);
    }

    [Fact]
    public async Task 物治114_頂端註明畢業總學分待確認_原始數字不符()
    {
        var rig = new Rig();
        var p = await rig.Progress.GetAsync(rig.Student(Pt, 114));
        var note = Assert.Single(p.Applicability.Notes, n => n.StartsWith("畢業總學分待確認："));
        Assert.Contains("143", note);
        Assert.Contains("139", note);
    }

    #endregion
}
