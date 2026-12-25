using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>change block-repeat-enrollment：已通過或修習中的課不得再新增，也不得再改成已通過／修習中（enrollment-records）。</summary>
public class RepeatEnrollmentTests
{
    private const string Im = "資訊管理學系";

    private static EnrollmentService Enrollments(RealSeedRig rig) => new(rig.Db, new CurriculumResolver(rig.Db), TimeProvider.System);

    private static int CourseId(RealSeedRig rig, string name) =>
        rig.Db.Courses.First(c => c.Name == name && c.Origin == CourseOrigin.Curriculum).Id;

    private static Task<EnrollmentDto> Add(RealSeedRig rig, Student s, int courseId, string term, CourseStatus status) =>
        Enrollments(rig).CreateAsync(s, new EnrollmentCreateRequest(courseId, null, term, status));

    [Fact]
    public async Task 已通過後換學期再新增_被擋()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var id = CourseId(rig, "程式設計(1)");
        await Add(rig, s, id, "113-1", CourseStatus.Passed);

        var ex = await Assert.ThrowsAsync<ServiceException>(() => Add(rig, s, id, "114-1", CourseStatus.Passed));
        Assert.Equal(409, ex.Status);
        Assert.Equal("這門課在 113-1 已通過，不能再新增", ex.Message);
        Assert.Single(rig.Db.Enrollments);
    }

    [Fact]
    public async Task 修習中再新增_被擋()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var id = CourseId(rig, "程式設計(1)");
        await Add(rig, s, id, "115-1", CourseStatus.InProgress);

        var ex = await Assert.ThrowsAsync<ServiceException>(() => Add(rig, s, id, "115-2", CourseStatus.InProgress));
        Assert.Equal(409, ex.Status);
        Assert.Equal("這門課在 115-1 修習中，請修改那一筆紀錄", ex.Message);
        Assert.Single(rig.Db.Enrollments);
    }

    [Fact]
    public async Task 未通過後重修_可以新增()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var id = CourseId(rig, "程式設計(1)");
        await Add(rig, s, id, "113-1", CourseStatus.Failed);
        await Add(rig, s, id, "114-1", CourseStatus.InProgress);
        Assert.Equal(2, rig.Db.Enrollments.Count());
    }

    [Fact]
    public async Task 自填課程同名同學分_被擋()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var svc = Enrollments(rig);
        await svc.CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest("智慧工廠", 3, DeclaredCategory.DeptElective), "115-1", CourseStatus.Passed));

        var ex = await Assert.ThrowsAsync<ServiceException>(() => svc.CreateAsync(s,
            new EnrollmentCreateRequest(null, new CustomCourseRequest("智慧工廠", 3, DeclaredCategory.DeptElective), "115-2", CourseStatus.Passed)));
        Assert.Equal("這門課在 115-1 已通過，不能再新增", ex.Message);
        Assert.Single(rig.Db.Enrollments);
    }

    [Fact]
    public async Task 同課同學期_仍是原本訊息()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var id = CourseId(rig, "程式設計(1)");
        await Add(rig, s, id, "113-1", CourseStatus.Passed);
        var ex = await Assert.ThrowsAsync<ServiceException>(() => Add(rig, s, id, "113-1", CourseStatus.Passed));
        Assert.Equal("同課程同學期已有紀錄", ex.Message);
    }

    [Fact]
    public async Task 改成已通過但另一學期已通過_被擋_改成未通過不擋()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var id = CourseId(rig, "程式設計(1)");
        await Add(rig, s, id, "113-1", CourseStatus.Passed);
        // 改版前留下的第二筆（直接寫入資料庫）
        var old = new Enrollment { StudentId = s.Id, CourseId = id, Term = "114-1", Status = CourseStatus.Failed, UpdatedAt = DateTimeOffset.UtcNow };
        rig.Db.Enrollments.Add(old);
        rig.Db.SaveChanges();

        var svc = Enrollments(rig);
        var ex = await Assert.ThrowsAsync<ServiceException>(() => svc.UpdateAsync(s, old.Id, new EnrollmentUpdateRequest("114-1", CourseStatus.Passed, null)));
        Assert.Equal(409, ex.Status);
        Assert.Equal("這門課在 113-1 已通過，這筆不能改成已通過或修習中", ex.Message);

        var ok = await svc.UpdateAsync(s, old.Id, new EnrollmentUpdateRequest("114-2", CourseStatus.Unconfirmed, null));
        Assert.Equal(CourseStatus.Unconfirmed, ok.Status);
    }

    [Fact]
    public async Task 修改自己那一筆_不會被自己擋()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var e = await Add(rig, s, CourseId(rig, "程式設計(1)"), "115-1", CourseStatus.InProgress);
        var ok = await Enrollments(rig).UpdateAsync(s, e.Id, new EnrollmentUpdateRequest("115-1", CourseStatus.Passed, null));
        Assert.Equal(CourseStatus.Passed, ok.Status);
    }
}
