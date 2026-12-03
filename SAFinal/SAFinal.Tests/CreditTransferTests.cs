using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>change add-transfer-credit-result：抵免結果的判斷、學分採計、必修檢核、登錄服務與轉系情境（FR-03、FR-05、FR-06）。</summary>
public class CreditTransferTests
{
    #region 2.1～2.3 純函式（合成規則）

    private const int Original = 1, Target = 2, Elective = 3, Outside = 99;

    private static RuleSnapshot Rules(bool confirmed = true, decimal otherCap = 12) => new(
        confirmed, Completeness.Full,
        [
            new(CreditCategories.DeptRequired, "系必修", 6, null, null, null, true, null),
            new(CreditCategories.DeptElective, "系選修", 20, null, otherCap, null, true, null),
        ],
        new Dictionary<int, CourseClassification>
        {
            [Target] = new(CreditCategories.DeptRequired, "系必修", true, null),
            [Elective] = new(CreditCategories.DeptElective, "系選修", true, null),
        },
        [new RequiredCourseSnapshot("R-01", Target, "Python程式設計", 3, CreditCategories.DeptRequired, "一上", [])]);

    private static EnrollmentSnapshot Rec(int id, int courseId = Original, CreditTransferOutcome? outcome = null, int? target = null,
        string term = "113-1", CourseStatus status = CourseStatus.Passed, string name = "程式設計(1)", decimal credits = 4) =>
        new(id, courseId, name, credits, term, status, null, null, outcome, target,
            target is null ? null : 3, target is null ? null : "Python程式設計");

    private static EnrollmentSnapshot Python(int id, string term = "114-1") => Rec(id, Target, term: term, name: "Python程式設計", credits: 3);

    private static CategoryProgress Cat(CreditProgress r, string key) => r.Categories.Single(c => c.Key == key);

    [Theory]
    [InlineData(Elective, CreditTransferOutcome.Course, Target, CreditUseKind.Original, Elective, 4)]
    [InlineData(Original, CreditTransferOutcome.Course, Target, CreditUseKind.TransferCourse, Target, 3)]
    [InlineData(Original, CreditTransferOutcome.Course, Outside, CreditUseKind.TargetMissing, Original, 4)]
    [InlineData(Original, CreditTransferOutcome.OtherDept, null, CreditUseKind.TransferOtherDept, Original, 4)]
    [InlineData(Original, CreditTransferOutcome.NotGranted, null, CreditUseKind.NotGranted, Original, 4)]
    [InlineData(Original, null, null, CreditUseKind.Declared, Original, 4)]
    public void 採計方式的六個分支(int courseId, CreditTransferOutcome? outcome, int? target, CreditUseKind kind, int usedCourse, int usedCredits)
    {
        var use = CreditTransferResolver.Resolve(Rules().Classifications, Rec(1, courseId, outcome, target));
        Assert.Equal((kind, usedCourse, (decimal)usedCredits), (use.Kind, use.CourseId, use.Credits));
    }

    [Fact]
    public void 抵免必修以新課學分計_以原課名列在系必修並註明抵免()
    {
        var r = CreditProgressCalculator.Calculate(Rules(), [Rec(1, outcome: CreditTransferOutcome.Course, target: Target)]);
        var required = Cat(r, CreditCategories.DeptRequired);
        Assert.Equal(3m, required.Confirmed);
        var item = required.Counted.Single();
        Assert.Equal(("程式設計(1)", 3m), (item.CourseName, item.Credits));
        Assert.Contains("抵免「Python程式設計」", item.Note);
        Assert.Contains("以學校核定為準", item.Note);
        Assert.Equal(0m, r.Total.Pending);
    }

    [Fact]
    public void 以他系選修承認受上限限制_依學期由早到晚()
    {
        var r = CreditProgressCalculator.Calculate(Rules(otherCap: 3),
        [
            Rec(2, 11, CreditTransferOutcome.OtherDept, term: "113-2", name: "晚", credits: 3),
            Rec(1, 10, CreditTransferOutcome.OtherDept, term: "113-1", name: "早", credits: 3),
        ]);
        var elective = Cat(r, CreditCategories.DeptElective);
        var other = elective.Sub.Single(x => x.Key == CreditProgressCalculator.OtherDeptKey);
        Assert.Equal((3m, 3m), (other.Confirmed, other.Required));
        Assert.Equal("早", elective.Counted.Single().CourseName);
        Assert.Contains("以他系選修承認", elective.Counted.Single().Note);
        var rejected = elective.NotCounted.Single();
        Assert.Equal(("晚", 3m, CreditProgressCalculator.ReasonOverCap), (rejected.CourseName, rejected.Credits, rejected.Reason));
    }

    [Fact]
    public void 不予抵免列在不計入畢業學分_不算待確認()
    {
        var r = CreditProgressCalculator.Calculate(Rules(), [Rec(1, outcome: CreditTransferOutcome.NotGranted)]);
        Assert.Equal(CreditTransferResolver.ReasonNotGranted, r.Uncategorized.NotCounted.Single().Reason);
        Assert.Empty(r.Uncategorized.PendingItems);
        Assert.Equal((0m, 0m), (r.Total.Confirmed, r.Total.Pending));
    }

    [Fact]
    public void 抵免對象已另有通過紀錄_同一門課只採計一次()
    {
        var r = CreditProgressCalculator.Calculate(Rules(), [Python(1, "113-1"), Rec(2, outcome: CreditTransferOutcome.Course, target: Target, term: "113-2")]);
        var required = Cat(r, CreditCategories.DeptRequired);
        Assert.Equal(3m, required.Confirmed);
        var pending = required.PendingItems.Single();
        Assert.Equal((2, CreditProgressCalculator.ReasonAlreadyCounted), (pending.EnrollmentId, pending.Reason));
    }

    [Fact]
    public void 原課程在版本內時照原課程採計_抵免結果不套用()
    {
        var r = CreditProgressCalculator.Calculate(Rules(), [Rec(1, Elective, CreditTransferOutcome.Course, Target)]);
        Assert.Equal(0m, Cat(r, CreditCategories.DeptRequired).Confirmed);
        var item = Cat(r, CreditCategories.DeptElective).Counted.Single();
        Assert.Equal((4m, (string?)null), (item.Credits, item.Note));
    }

    [Fact]
    public void 抵免對象不在版本內_未分類待確認並說明()
    {
        var r = CreditProgressCalculator.Calculate(Rules(), [Rec(1, outcome: CreditTransferOutcome.Course, target: Outside)]);
        var item = r.Uncategorized.PendingItems.Single();
        Assert.Equal((4m, CreditTransferResolver.ReasonTargetMissing), (item.Credits, item.Reason));
        Assert.Equal(0m, r.Total.Confirmed);
    }

    [Fact]
    public void 抵免後狀態改成未通過_不採計()
    {
        var r = CreditProgressCalculator.Calculate(Rules(), [Rec(1, outcome: CreditTransferOutcome.Course, target: Target, status: CourseStatus.Failed)]);
        Assert.Equal(0m, r.Total.Confirmed);
        Assert.Equal(CreditProgressCalculator.ReasonFailed, Cat(r, CreditCategories.DeptRequired).NotCounted.Single().Reason);
    }

    [Fact]
    public void 抵免完成必修_連結原紀錄並註明來源()
    {
        var item = RequiredCourseChecker.Check(Rules(), [Rec(1, outcome: CreditTransferOutcome.Course, target: Target)]).Single();
        Assert.Equal((S.Done, 1), (item.State, item.EnrollmentId!.Value));
        Assert.Equal("抵免自「程式設計(1)」（學生自行登錄，以學校核定為準）", item.Note);
    }

    [Fact]
    public void 沒有登錄抵免_必修未完成()
    {
        var item = RequiredCourseChecker.Check(Rules(), [Rec(1)]).Single();
        Assert.Equal((S.NotDone, (int?)null, (string?)null), (item.State, item.EnrollmentId, item.Note));
        Assert.Equal(CreditProgressCalculator.ReasonNoCategory, CreditProgressCalculator.Calculate(Rules(), [Rec(1)]).Uncategorized.PendingItems.Single().Reason);
    }

    [Fact]
    public void 規則未核對時抵免必修為待確認_註明抵免來源()
    {
        var item = RequiredCourseChecker.Check(Rules(confirmed: false), [Rec(1, outcome: CreditTransferOutcome.Course, target: Target)]).Single();
        Assert.Equal(S.Pending, item.State);
        Assert.Contains("抵免自「程式設計(1)」", item.Note);
        Assert.Contains("規則尚未核對", item.Note);
    }

    [Fact]
    public void 本課另有通過紀錄時以本課為準()
    {
        var item = RequiredCourseChecker.Check(Rules(), [Rec(1, outcome: CreditTransferOutcome.Course, target: Target, term: "113-1"), Python(2)]).Single();
        Assert.Equal((S.Done, 2, (string?)null), (item.State, item.EnrollmentId!.Value, item.Note));
    }

    #endregion

    #region 3.1、3.3 登錄服務與轉系情境（實際規則檔）

    private const string Im = "資訊管理學系", Df = "數位金融科技學系", Cs = "資訊工程學系", Ba = "工商管理學系";

    private static EnrollmentService Enrollments(RealSeedRig rig) => new(rig.Db, new CurriculumResolver(rig.Db), TimeProvider.System);

    private static async Task<CurriculumCourseDto> Pick(RealSeedRig rig, Student s, string name, string? dept = null) =>
        (await rig.Courses.GetCoursesAsync(s, dept)).Single(c => c.Name == name);

    private static async Task<EnrollmentDto> Add(RealSeedRig rig, Student s, string name, CourseStatus status = CourseStatus.Passed, string term = "113-1", string? dept = null) =>
        await Enrollments(rig).CreateAsync(s, new EnrollmentCreateRequest((await Pick(rig, s, name, dept)).CourseId, null, term, status));

    private static void MoveTo(RealSeedRig rig, Student s, string dept)
    {
        s.Department = dept;
        rig.Db.SaveChanges();
    }

    private static async Task<EnrollmentDto> Row(RealSeedRig rig, Student s, int id) => (await Enrollments(rig).ListAsync(s)).Single(e => e.Id == id);

    private static Task<EnrollmentDto> Set(RealSeedRig rig, Student s, int id, CreditTransferOutcome? outcome, int? target = null) =>
        Enrollments(rig).SetCreditTransferAsync(s, id, new CreditTransferRequest(outcome, target));

    /// <summary>113 入學的資管學生通過「程式設計(1)」後轉到數位金融科技學系。</summary>
    private static async Task<(RealSeedRig Rig, Student Student, EnrollmentDto Record, int Python)> Transferred()
    {
        var rig = new RealSeedRig();
        rig.Confirm(Df, 113);
        var s = rig.Student(Im, 113);
        var record = await Add(rig, s, "程式設計(1)");
        MoveTo(rig, s, Df);
        return (rig, s, await Row(rig, s, record.Id), (await Pick(rig, s, "Python程式設計")).CourseId);
    }

    [Fact]
    public async Task 抵免新系課程_紀錄內容不變_列表帶抵免對象_進度與必修認列()
    {
        var (rig, s, before, python) = await Transferred();
        Assert.Equal((true, (string?)null, (CreditTransferDto?)null, 4m), (before.CanTransfer, before.Category, before.CreditTransfer, before.Credits));
        var confirmedBefore = (await rig.Progress.GetAsync(s)).Credits!.Categories.Single(c => c.Key == CreditCategories.DeptRequired).Confirmed;

        var saved = await Set(rig, s, before.Id, CreditTransferOutcome.Course, python);

        Assert.Equal((before.CourseName, before.Credits, before.Term, before.Status), (saved.CourseName, saved.Credits, saved.Term, saved.Status));
        Assert.Equal((CreditCategories.DeptRequired, true), (saved.Category, saved.CanTransfer));
        var t = saved.CreditTransfer!;
        Assert.Equal((CreditTransferOutcome.Course, python, "Python程式設計", true), (t.Outcome, t.TargetCourseId!.Value, t.TargetCourseName, t.Applies));
        Assert.Equal(saved.CategoryName, t.TargetCategoryName);
        Assert.Equal(saved.CreditTransfer, (await Row(rig, s, before.Id)).CreditTransfer);

        var progress = await rig.Progress.GetAsync(s);
        Assert.Equal(confirmedBefore + 3, progress.Credits!.Categories.Single(c => c.Key == CreditCategories.DeptRequired).Confirmed);
        var required = progress.Required.Single(r => r.CourseName == "Python程式設計");
        Assert.Equal((S.Done, before.Id), (required.State, required.EnrollmentId!.Value));
        Assert.Contains("抵免自「程式設計(1)」", required.Note);
    }

    [Fact]
    public async Task 改選他系選修與不予抵免_清除後回到未分類()
    {
        var (rig, s, record, python) = await Transferred();
        await Set(rig, s, record.Id, CreditTransferOutcome.Course, python);

        var other = await Set(rig, s, record.Id, CreditTransferOutcome.OtherDept);
        Assert.Equal(("other_dept", (int?)null, true), (other.Category, other.CreditTransfer!.TargetCourseId, other.CreditTransfer.Applies));
        var progress = await rig.Progress.GetAsync(s);
        Assert.Contains(progress.Credits!.Categories.Single(c => c.Key == CreditCategories.DeptElective).Counted, i => i.EnrollmentId == record.Id && i.Credits == 4);
        Assert.NotEqual(record.Id, progress.Required.Single(r => r.CourseName == "Python程式設計").EnrollmentId);

        var none = await Set(rig, s, record.Id, CreditTransferOutcome.NotGranted);
        Assert.Equal("excluded", none.Category);
        progress = await rig.Progress.GetAsync(s);
        Assert.Contains(progress.Credits!.Uncategorized.NotCounted, i => i.EnrollmentId == record.Id);
        Assert.Equal(0m, progress.Credits.Total.Pending);

        var cleared = await Enrollments(rig).ClearCreditTransferAsync(s, record.Id);
        Assert.Equal(((string?)null, (CreditTransferDto?)null, true), (cleared.Category, cleared.CreditTransfer, cleared.CanTransfer));
        Assert.Equal((record.CourseName, record.Term, record.Status), (cleared.CourseName, cleared.Term, cleared.Status));
        Assert.Contains((await rig.Progress.GetAsync(s)).Credits!.Uncategorized.PendingItems, i => i.EnrollmentId == record.Id);
        // 沒有登錄過再清除一次也成功
        await Enrollments(rig).ClearCreditTransferAsync(s, record.Id);
    }

    [Fact]
    public async Task 修習中_外系清單選的課_版本內的課_自填課程都不能登錄()
    {
        var (rig, s, _, _) = await Transferred();
        MoveTo(rig, s, Im);
        var inProgress = await Add(rig, s, "資料結構", CourseStatus.InProgress);
        MoveTo(rig, s, Df);
        var otherDept = await Add(rig, s, "軟體工程", dept: Cs);
        var own = await Add(rig, s, "Python程式設計", term: "114-1");
        var custom = await Enrollments(rig).CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("自填的課", 2), "113-1", CourseStatus.Passed));

        foreach (var id in new[] { inProgress.Id, otherDept.Id, own.Id, custom.Id })
        {
            Assert.False((await Row(rig, s, id)).CanTransfer);
            var ex = await Assert.ThrowsAsync<ServiceException>(() => Set(rig, s, id, CreditTransferOutcome.OtherDept));
            Assert.Equal((400, "not_transferable", EnrollmentService.NotTransferableMessage), (ex.Status, ex.Code, ex.Message));
        }
    }

    [Fact]
    public async Task 抵免清單依必修選修分組_版本外的課與欄位錯誤不儲存()
    {
        var (rig, s, record, python) = await Transferred();
        var list = await rig.Courses.GetCoursesAsync(s);
        Assert.Equal(CreditCategories.DeptRequired, list.Single(c => c.Name == "Python程式設計").Category);
        Assert.Equal(CreditCategories.DeptElective, list.Single(c => c.Name == "程式設計(1)").Category);

        async Task Rejected(CreditTransferOutcome? outcome, int? target, string field)
        {
            var ex = await Assert.ThrowsAsync<ServiceException>(() => Set(rig, s, record.Id, outcome, target));
            Assert.Equal(400, ex.Status);
            Assert.True(ex.Errors!.ContainsKey(field));
        }

        await Rejected(CreditTransferOutcome.Course, record.CourseId, "targetCourseId");   // 原系的課不在數金版本內
        await Rejected(CreditTransferOutcome.Course, 987654, "targetCourseId");
        await Rejected(CreditTransferOutcome.Course, null, "targetCourseId");
        await Rejected(CreditTransferOutcome.OtherDept, python, "targetCourseId");
        await Rejected(CreditTransferOutcome.NotGranted, python, "targetCourseId");
        await Rejected(null, null, "outcome");
        Assert.Null((await Row(rig, s, record.Id)).CreditTransfer);

        // 沒有適用版本時不能抵免新系課程
        s.AdmissionYear = 90;
        rig.Db.SaveChanges();
        await Rejected(CreditTransferOutcome.Course, python, "targetCourseId");
    }

    [Fact]
    public async Task 不存在的紀錄404_他人的紀錄403()
    {
        var (rig, s, record, _) = await Transferred();
        var other = rig.Student(Df, 113);
        Assert.Equal(403, (await Assert.ThrowsAsync<ServiceException>(() => Set(rig, other, record.Id, CreditTransferOutcome.OtherDept))).Status);
        Assert.Equal(403, (await Assert.ThrowsAsync<ServiceException>(() => Enrollments(rig).ClearCreditTransferAsync(other, record.Id))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<ServiceException>(() => Set(rig, s, 987654, CreditTransferOutcome.OtherDept))).Status);
    }

    [Fact]
    public async Task 再次轉系後抵免對象不適用_轉回數金仍有效_轉回原系照原課程()
    {
        var (rig, s, record, python) = await Transferred();
        await Set(rig, s, record.Id, CreditTransferOutcome.Course, python);

        MoveTo(rig, s, Cs);
        var inCs = await Row(rig, s, record.Id);
        Assert.Equal(((string?)null, true, false), (inCs.Category, inCs.CanTransfer, inCs.CreditTransfer!.Applies));
        Assert.Null(inCs.CreditTransfer.TargetCategoryName);
        Assert.Equal(CreditTransferResolver.ReasonTargetMissing,
            (await rig.Progress.GetAsync(s)).Credits!.Uncategorized.PendingItems.Single(i => i.EnrollmentId == record.Id).Reason);

        MoveTo(rig, s, Df);
        var back = await Row(rig, s, record.Id);
        Assert.Equal((CreditCategories.DeptRequired, true), (back.Category, back.CreditTransfer!.Applies));
        Assert.Equal(S.Done, (await rig.Progress.GetAsync(s)).Required.Single(r => r.CourseName == "Python程式設計").State);

        // 轉回原系：原課程在版本內，依原課程採計，抵免結果保留但不套用
        MoveTo(rig, s, Im);
        var home = await Row(rig, s, record.Id);
        Assert.Equal((false, false, python), (home.CanTransfer, home.CreditTransfer!.Applies, home.CreditTransfer.TargetCourseId!.Value));
        Assert.NotNull(home.Category);
        var counted = (await rig.Progress.GetAsync(s)).Credits!.Categories.SelectMany(c => c.Counted.Concat(c.PendingItems)).Single(i => i.EnrollmentId == record.Id);
        Assert.Equal((4m, (string?)null), (counted.Credits, counted.Note));
    }

    #endregion
}
