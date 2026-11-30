using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>change add-other-dept-course-picker 任務 2.1、3.1、3.2：外系科目表清單、新增時的宣告類別、轉系後重新判斷。</summary>
public class OtherDeptCourseTests
{
    private const string Im = "資訊管理學系", Ba = "工商管理學系", Cs = "資訊工程學系", Mt = "醫學生物技術暨檢驗學系", Cm = "中醫學系";

    private static EnrollmentService Enrollments(RealSeedRig rig) => new(rig.Db, new CurriculumResolver(rig.Db), TimeProvider.System);

    private static async Task<CurriculumCourseDto> Pick(RealSeedRig rig, Student s, string? dept, string name) =>
        (await rig.Courses.GetCoursesAsync(s, dept)).Single(c => c.Name == name);

    private static async Task<EnrollmentDto> Add(RealSeedRig rig, Student s, string? dept, string name, CourseStatus status = CourseStatus.Passed, string term = "115-1") =>
        await Enrollments(rig).CreateAsync(s, new EnrollmentCreateRequest((await Pick(rig, s, dept, name)).CourseId, null, term, status));

    private static void Transfer(RealSeedRig rig, Student s, string dept)
    {
        s.Department = dept;
        rig.Db.SaveChanges();
    }

    private static async Task<RequiredItem> RequiredItem(RealSeedRig rig, Student s, string name) =>
        (await rig.Progress.GetAsync(s)).Required.Single(r => r.CourseName == name);

    #region 2.1 外系科目表清單

    [Fact]
    public async Task 外系清單_資工含軟體工程_醫技微積分提示同名_工商統計學為同一門_本系清單不變()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);

        var se = await Pick(rig, s, Cs, "軟體工程");
        Assert.Equal((3m, CreditCategories.DeptRequired, false, false), (se.Credits, se.Category, se.InOwnVersion, se.SameNameInOwnDept));

        var calc = (await rig.Courses.GetCoursesAsync(s, Mt)).Single(c => c.Name == "微積分" && c.Credits == 3);
        Assert.Equal((false, true), (calc.InOwnVersion, calc.SameNameInOwnDept));

        var stat = await Pick(rig, s, Ba, "統計學(1)");
        Assert.Equal((true, false), (stat.InOwnVersion, stat.SameNameInOwnDept));
        Assert.Equal(stat.CourseId, (await Pick(rig, s, null, "統計學(1)")).CourseId);

        // 外系清單不附自填課程；department 與本系相同時視同省略
        rig.PassOtherDept(s, 2);
        Assert.DoesNotContain(await rig.Courses.GetCoursesAsync(s, Cs), c => c.Name.StartsWith("他系課"));
        var own = await rig.Courses.GetCoursesAsync(s);
        Assert.Equal(own.Select(c => c.CourseId), (await rig.Courses.GetCoursesAsync(s, Im)).Select(c => c.CourseId));
        Assert.Contains(own, c => c.Name.StartsWith("他系課"));
        Assert.All(own, c => Assert.False(c.InOwnVersion || c.SameNameInOwnDept));
    }

    [Fact]
    public async Task 外系清單_有修讀方式的系合併各修讀方式版本_沒有適用版本回空清單_系所不存在丟400()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);

        var merged = (await rig.Courses.GetCoursesAsync(s, Cm)).Select(c => c.CourseId).ToHashSet();
        var single = (await rig.Courses.GetCoursesAsync(rig.Student(Cm, 113, studyMode: "單主修"))).Select(c => c.CourseId);
        var dual = (await rig.Courses.GetCoursesAsync(rig.Student(Cm, 113, studyMode: "雙主修"))).Select(c => c.CourseId);
        Assert.NotEmpty(merged);
        Assert.Equal(single.Union(dual).ToHashSet(), merged);

        // 該系在學生的入學年度沒有適用版本
        Assert.Empty(await rig.Courses.GetCoursesAsync(rig.Student(Im, 109), Cs));

        var ex = await Assert.ThrowsAsync<ServiceException>(() => rig.Courses.GetCoursesAsync(s, "不存在學系"));
        Assert.Equal(400, ex.Status);
        Assert.True(ex.Errors!.ContainsKey("department"));
    }

    #endregion

    #region 3.1 新增時的宣告類別

    [Fact]
    public async Task 從外系清單新增_一般外系課為他系選修_醫技微積分不完成本系必修_工商統計學依本系類別_同課同學期409()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);

        var se = await Add(rig, s, Cs, "軟體工程", CourseStatus.InProgress);
        Assert.Equal((DeclaredCategory?)DeclaredCategory.OtherDept, se.DeclaredCategory);
        Assert.Equal("other_dept", se.Category);

        var calcId = (await rig.Courses.GetCoursesAsync(s, Mt)).Single(c => c.Name == "微積分" && c.Credits == 3).CourseId;
        var calc = await Enrollments(rig).CreateAsync(s, new EnrollmentCreateRequest(calcId, null, "113-1", CourseStatus.Passed));
        Assert.Equal("other_dept", calc.Category);
        var req = await RequiredItem(rig, s, "微積分");
        Assert.Equal((S.NotDone, (int?)null), (req.State, req.EnrollmentId));

        var stat = await Add(rig, s, Ba, "統計學(1)", term: "113-1");
        Assert.Equal((CreditCategories.CollegeRequired, (DeclaredCategory?)null), (stat.Category, stat.DeclaredCategory));
        var statReq = await RequiredItem(rig, s, "統計學(1)");
        Assert.Equal((S.Done, (int?)stat.Id), (statReq.State, statReq.EnrollmentId));

        // 本系清單的課照舊不宣告
        var own = await Add(rig, s, null, "程式設計(1)", term: "113-1");
        Assert.Equal((CreditCategories.DeptRequired, (DeclaredCategory?)null), (own.Category, own.DeclaredCategory));

        var dup = await Assert.ThrowsAsync<ServiceException>(() => Add(rig, s, Cs, "軟體工程", CourseStatus.InProgress));
        Assert.Equal(409, dup.Status);
    }

    #endregion

    #region 3.2 轉系後依新系科目表重新判斷

    [Fact]
    public async Task 轉到資工系_資工清單選的軟體工程變系必修修習中_自填的軟體工程仍為他系選修()
    {
        var rig = new RealSeedRig();
        var picked = rig.Student(Im, 113);
        var se = await Add(rig, picked, Cs, "軟體工程", CourseStatus.InProgress);
        var custom = rig.Student(Im, 113);
        var own = await Enrollments(rig).CreateAsync(custom, new EnrollmentCreateRequest(null, new CustomCourseRequest("軟體工程", 3), "115-1", CourseStatus.InProgress));

        Transfer(rig, picked, Cs);
        Transfer(rig, custom, Cs);

        var row = (await Enrollments(rig).ListAsync(picked)).Single();
        Assert.Equal(CreditCategories.DeptRequired, row.Category);
        var req = await RequiredItem(rig, picked, "軟體工程");
        Assert.Equal(se.Id, req.EnrollmentId);
        Assert.Contains("修習中", req.Note);

        Assert.Equal("other_dept", (await Enrollments(rig).ListAsync(custom)).Single().Category);
        Assert.Null((await RequiredItem(rig, custom, "軟體工程")).EnrollmentId);
        Assert.NotEqual(se.CourseId, own.CourseId);
    }

    [Fact]
    public async Task 管院內轉系_統計學仍完成_轉出原系_工商微積分列為未分類待確認()
    {
        var rig = new RealSeedRig();
        rig.Confirm(Ba, 113);
        var im = rig.Student(Im, 113);
        var stat = await Add(rig, im, null, "統計學(1)", term: "113-1");
        Transfer(rig, im, Ba);
        var statReq = await RequiredItem(rig, im, "統計學(1)");
        Assert.Equal((S.Done, (int?)stat.Id), (statReq.State, statReq.EnrollmentId));
        Assert.Equal(CreditCategories.CollegeRequired, (await Enrollments(rig).ListAsync(im)).Single().Category);

        var ba = rig.Student(Ba, 113);
        var calc = await Add(rig, ba, null, "微積分", term: "113-1");
        Assert.Equal(CreditCategories.DeptRequired, calc.Category);
        Transfer(rig, ba, Im);
        var row = (await Enrollments(rig).ListAsync(ba)).Single();
        Assert.Equal(((string?)null, (DeclaredCategory?)null), (row.Category, row.DeclaredCategory));
        Assert.Null((await RequiredItem(rig, ba, "微積分")).EnrollmentId);
    }

    #endregion
}
