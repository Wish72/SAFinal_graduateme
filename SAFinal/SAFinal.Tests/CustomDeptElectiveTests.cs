using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>change allow-custom-dept-elective 任務 1.2、1.3：自填系選修的驗證、修改與採計（enrollment-records、credit-progress 新情境）。</summary>
public class CustomDeptElectiveTests
{
    private const string Im = "資訊管理學系", Ba = "工商管理學系";

    private static EnrollmentService Enrollments(RealSeedRig rig) => new(rig.Db, new CurriculumResolver(rig.Db), TimeProvider.System);

    private static Task<EnrollmentDto> AddCustom(RealSeedRig rig, Student s, string name, decimal credits, DeclaredCategory? cat, string term = "115-2", CourseStatus status = CourseStatus.Passed) =>
        Enrollments(rig).CreateAsync(s, new EnrollmentCreateRequest(null, new CustomCourseRequest(name, credits, cat), term, status));

    private static async Task<CategoryProgress> Elective(RealSeedRig rig, Student s) =>
        (await rig.Progress.GetAsync(s)).Credits!.Categories.Single(c => c.Key == CreditCategories.DeptElective);

    private static CreditSub Sub(CategoryProgress c, string key) => c.Sub.Single(x => x.Key == key);

    [Fact]
    public async Task 自填系選修_新增後類別為系選修_進度計入本系選修()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var e = await AddCustom(rig, s, "資訊科技使用者研究", 2, DeclaredCategory.DeptElective, status: CourseStatus.InProgress);

        Assert.Equal((DeclaredCategory?)DeclaredCategory.DeptElective, e.DeclaredCategory);
        Assert.Equal((CreditCategories.DeptElective, false), (e.Category, e.LegacyCategory));
        var elective = await Elective(rig, s);
        Assert.Equal(2m, elective.InProgress);
        Assert.Equal(0m, Sub(elective, CreditProgressCalculator.OtherDeptKey).Confirmed);
    }

    [Fact]
    public async Task 自填類別省略為他系選修_沒有系選修類別的版本選系選修被拒()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        Assert.Equal((DeclaredCategory?)DeclaredCategory.OtherDept, (await AddCustom(rig, s, "他系課", 3, null)).DeclaredCategory);

        // 拿掉版本的系選修類別 → 只能選他系選修
        var version = rig.Db.CurriculumVersions.Single(v => v.Department == Im && v.DocumentYear == 113 && v.Track == null && v.Status == VersionStatus.Current);
        rig.Db.CreditRequirements.RemoveRange(rig.Db.CreditRequirements.Where(r => r.CurriculumVersionId == version.Id && r.Category == CreditCategories.DeptElective));
        rig.Db.SaveChanges();

        var ex = await Assert.ThrowsAsync<ServiceException>(() => AddCustom(rig, s, "智慧工廠", 3, DeclaredCategory.DeptElective));
        Assert.Equal(400, ex.Status);
        Assert.True(ex.Errors!.ContainsKey("custom.category"));
        Assert.Single(rig.Db.Enrollments);
    }

    [Fact]
    public async Task 其他類別被拒_訊息為系選修或他系選修()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        foreach (var cat in new[] { DeclaredCategory.GeneralEd, DeclaredCategory.PhysicalEd, DeclaredCategory.Military, DeclaredCategory.Other })
        {
            var ex = await Assert.ThrowsAsync<ServiceException>(() => AddCustom(rig, s, "x", 3, cat));
            Assert.Equal("自填課程只能是系選修或他系選修", ex.Message);
        }
        Assert.Empty(rig.Db.Enrollments);
    }

    [Fact]
    public async Task 自填課改成系選修_學分從他系承認改計入本系選修_可改回()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var e = await AddCustom(rig, s, "智慧工廠", 3, DeclaredCategory.OtherDept);
        Assert.Equal(3m, Sub(await Elective(rig, s), CreditProgressCalculator.OtherDeptKey).Confirmed);

        var svc = Enrollments(rig);
        var up = await svc.UpdateAsync(s, e.Id, new EnrollmentUpdateRequest(e.Term, e.Status, DeclaredCategory.DeptElective));
        Assert.Equal((DeclaredCategory?)DeclaredCategory.DeptElective, up.DeclaredCategory);
        Assert.Equal(CreditCategories.DeptElective, up.Category);
        var elective = await Elective(rig, s);
        Assert.Equal((3m, 0m), (Sub(elective, CreditProgressCalculator.InDeptKey).Confirmed, Sub(elective, CreditProgressCalculator.OtherDeptKey).Confirmed));
        Assert.Single(rig.Db.Enrollments);

        var back = await svc.UpdateAsync(s, e.Id, new EnrollmentUpdateRequest(e.Term, e.Status, DeclaredCategory.OtherDept));
        Assert.Equal((DeclaredCategory?)DeclaredCategory.OtherDept, back.DeclaredCategory);
    }

    [Fact]
    public async Task 修改類別_不能改成其他類別_科目表課程不能改_舊類別仍只能刪除()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        var svc = Enrollments(rig);
        var e = await AddCustom(rig, s, "智慧工廠", 3, null);
        var bad = await Assert.ThrowsAsync<ServiceException>(() => svc.UpdateAsync(s, e.Id, new EnrollmentUpdateRequest(e.Term, e.Status, DeclaredCategory.GeneralEd)));
        Assert.Equal(400, bad.Status);

        rig.Pass(s, "程式設計(1)");
        var curr = rig.Db.Enrollments.Include(x => x.Course).Single(x => x.Course.Name == "程式設計(1)");
        var bad2 = await Assert.ThrowsAsync<ServiceException>(() => svc.UpdateAsync(s, curr.Id, new EnrollmentUpdateRequest(curr.Term, curr.Status, DeclaredCategory.DeptElective)));
        Assert.Equal(400, bad2.Status);

        var legacyCourse = new Course { Name = "體育(一)", Credits = 0, Origin = CourseOrigin.SelfReported };
        rig.Db.Courses.Add(legacyCourse);
        rig.Db.SaveChanges();
        var legacy = new Enrollment { StudentId = s.Id, CourseId = legacyCourse.Id, Term = "113-1", Status = CourseStatus.Passed, DeclaredCategory = DeclaredCategory.PhysicalEd };
        rig.Db.Enrollments.Add(legacy);
        rig.Db.SaveChanges();
        var ex = await Assert.ThrowsAsync<ServiceException>(() => svc.UpdateAsync(s, legacy.Id, new EnrollmentUpdateRequest("113-2", CourseStatus.Passed, DeclaredCategory.DeptElective)));
        Assert.Equal("legacy_category", ex.Code);
    }

    [Fact]
    public async Task 他系承認已達上限_自填系選修仍增加本系部分_他系承認不變()
    {
        var rig = new RealSeedRig();
        var s = rig.Student(Im, 113);
        rig.PassOtherDept(s, 3, 3, 3, 3, 3); // 15 學分，超過上限 12
        var before = await Elective(rig, s);
        var otherBefore = Sub(before, CreditProgressCalculator.OtherDeptKey).Confirmed;
        var inBefore = Sub(before, CreditProgressCalculator.InDeptKey).Confirmed;

        await AddCustom(rig, s, "資訊科技使用者研究", 2, DeclaredCategory.DeptElective);

        var after = await Elective(rig, s);
        Assert.Equal(inBefore + 2, Sub(after, CreditProgressCalculator.InDeptKey).Confirmed);
        Assert.Equal(otherBefore, Sub(after, CreditProgressCalculator.OtherDeptKey).Confirmed);
    }

    [Fact]
    public async Task 轉系後自填系選修計入新系系選修_新系沒有系選修類別時待確認()
    {
        var rig = new RealSeedRig();
        rig.Confirm(Ba, 113);
        var s = rig.Student(Im, 113);
        await AddCustom(rig, s, "資訊科技使用者研究", 2, DeclaredCategory.DeptElective);

        s.Department = Ba;
        rig.Db.SaveChanges();
        var elective = await Elective(rig, s);
        Assert.Equal(2m, Sub(elective, CreditProgressCalculator.InDeptKey).Confirmed);
        Assert.Contains(elective.Counted, i => i.CourseName == "資訊科技使用者研究");

        var version = rig.Db.CurriculumVersions.Single(v => v.Department == Ba && v.DocumentYear == 113 && v.Track == null && v.Status == VersionStatus.Current);
        rig.Db.CreditRequirements.RemoveRange(rig.Db.CreditRequirements.Where(r => r.CurriculumVersionId == version.Id && r.Category == CreditCategories.DeptElective));
        rig.Db.SaveChanges();
        var p = await rig.Progress.GetAsync(s);
        Assert.DoesNotContain(p.Credits!.Categories, c => c.Key == CreditCategories.DeptElective);
        Assert.Contains(p.Credits.Uncategorized.PendingItems, i => i.CourseName == "資訊科技使用者研究" && i.Reason == CreditProgressCalculator.ReasonDeptElectiveMissing);
    }
}
