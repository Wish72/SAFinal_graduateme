using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>change add-other-dept-course-picker 任務 1.1～1.3：科目表課程依開課單位區分，與既有共用課程的拆分。</summary>
public class OfferingUnitTests
{
    private const string Im = "資訊管理學系", Ba = "工商管理學系", Hm = "醫務管理學系", Cs = "資訊工程學系", Mgmt = "管理學院";

    private static Course Required(SAFinalContext db, string dept, int year, string name) =>
        db.RequiredCourseRequirements.Include(r => r.Course)
            .Where(r => r.CurriculumVersion.Department == dept && r.CurriculumVersion.DocumentYear == year && r.CurriculumVersion.Program == "學士班"
                        && r.CurriculumVersion.Track == null && r.CurriculumVersion.StudyMode == null && r.CurriculumVersion.Status == VersionStatus.Current && r.Course.Name == name)
            .Select(r => r.Course).Single();

    #region 1.1 唯一索引

    [Fact]
    public void 課程唯一索引含開課單位_SQL沒有IS_NOT_NULL篩選()
    {
        using var db = new SAFinalContext(new DbContextOptionsBuilder<SAFinalContext>().UseSqlServer("Server=.;Database=none").Options);
        var index = db.Model.FindEntityType(typeof(Course))!.GetIndexes().Single(i => i.IsUnique);
        Assert.Equal(["OfferingUnit", "Name", "Credits", "Origin"], index.Properties.Select(p => p.Name));
        Assert.Null(index.GetFilter());

        var script = db.Database.GenerateCreateScript();
        var line = script.Split('\n').Single(l => l.Contains("IX_Courses_OfferingUnit_Name_Credits_Origin"));
        Assert.Contains("UNIQUE", line);
        Assert.DoesNotContain("WHERE", line);
    }

    #endregion

    #region 1.2 匯入依開課單位建課

    [Fact]
    public void 全新匯入_不同系同名課分開_同系各年度共用_管院共構課同一門()
    {
        var rig = new RealSeedRig();
        var db = rig.Db;

        var imCalc = Required(db, Im, 113, "微積分");
        var baCalc = Required(db, Ba, 113, "微積分");
        Assert.NotEqual(imCalc.Id, baCalc.Id);
        Assert.Equal((Im, Ba), (imCalc.OfferingUnit, baCalc.OfferingUnit));
        Assert.Equal(imCalc.Id, Required(db, Im, 112, "微積分").Id);

        var imStat = Required(db, Im, 113, "統計學(1)");
        Assert.Equal(Mgmt, imStat.OfferingUnit);
        Assert.Equal(imStat.Id, Required(db, Ba, 113, "統計學(1)").Id);
        Assert.Equal(imStat.Id, Required(db, Hm, 113, "統計學(1)").Id);

        // 每門科目表課程都有開課單位；同開課單位內不重複
        Assert.DoesNotContain(db.Courses, c => c.Origin == CourseOrigin.Curriculum && c.OfferingUnit == null);
        Assert.DoesNotContain(db.Courses.Where(c => c.Origin == CourseOrigin.Curriculum).AsEnumerable()
            .GroupBy(c => (c.OfferingUnit, c.Name, c.Credits)), g => g.Count() > 1);
    }

    #endregion

    #region 1.3 拆分既有共用課程

    /// <summary>把資料庫還原成升級前的樣子：同名同學分的科目表課程合併成一筆（保留最小 Id）、開課單位清空。</summary>
    private static void Unsplit(SAFinalContext db)
    {
        var courses = db.Courses.Where(c => c.Origin == CourseOrigin.Curriculum).ToList();
        foreach (var g in courses.GroupBy(c => (c.Name, c.Credits)))
        {
            var keep = g.OrderBy(c => c.Id).First();
            var others = g.Where(c => c != keep).Select(c => c.Id).ToList();
            foreach (var r in db.CourseCreditRules.Where(r => others.Contains(r.CourseId))) r.CourseId = keep.Id;
            foreach (var r in db.RequiredCourseRequirements.Where(r => others.Contains(r.CourseId))) r.CourseId = keep.Id;
            foreach (var s in db.CourseSubstitutionRules.Where(s => others.Contains(s.SubstituteCourseId))) s.SubstituteCourseId = keep.Id;
            db.Courses.RemoveRange(g.Where(c => c != keep));
            keep.OfferingUnit = null;
        }
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    private static Dictionary<int, string> VersionShapes(SAFinalContext db) =>
        db.CurriculumVersions.ToList().ToDictionary(v => v.Id, v => string.Join("|",
            db.RequiredCourseRequirements.Where(r => r.CurriculumVersionId == v.Id).OrderBy(r => r.Id).Select(r => $"R{r.Id}:{r.Code}:{r.Course.Name}:{r.Course.Credits}")
                .AsEnumerable()
                .Concat(db.CreditRequirements.Where(r => r.CurriculumVersionId == v.Id).OrderBy(r => r.Id).Select(r => $"Q{r.Id}:{r.Category}:{r.MinCredits}:{r.RuleConfirmed}"))
                .Concat(db.CourseCreditRules.Where(r => r.CreditRequirement.CurriculumVersionId == v.Id).OrderBy(r => r.Id).Select(r => $"C{r.Id}:{r.Course.Name}:{r.RuleConfirmed}"))));

    [Fact]
    public void 升級後拆分_各系各一門_管院共構課維持一門_已核對版本規則不變_學生紀錄跟著本系_重複啟動不變()
    {
        var rig = new RealSeedRig();
        var db = rig.Db;
        Unsplit(db);
        var calc = db.Courses.Single(c => c.Name == "微積分" && c.Credits == 3 && c.Origin == CourseOrigin.Curriculum);
        var stat = db.Courses.Single(c => c.Name == "統計學(1)" && c.Credits == 3 && c.Origin == CourseOrigin.Curriculum);
        Assert.Null(calc.OfferingUnit);
        var confirmedBefore = db.CurriculumVersions.Count(v => v.RulesConfirmed);
        var shapes = VersionShapes(db);

        // 升級前的學生紀錄：資管生的微積分、資工生在資管時從清單選的微積分、工商生的統計學(1)
        var im = rig.Student(Im, 113);
        var cs = rig.Student(Cs, 113);
        var ba = rig.Student(Ba, 113);
        db.Enrollments.AddRange(
            new Enrollment { StudentId = im.Id, CourseId = calc.Id, Term = "113-1", Status = CourseStatus.Passed },
            new Enrollment { StudentId = cs.Id, CourseId = calc.Id, Term = "113-1", Status = CourseStatus.Passed },
            new Enrollment { StudentId = ba.Id, CourseId = stat.Id, Term = "113-1", Status = CourseStatus.Passed });
        db.SaveChanges();
        db.ChangeTracker.Clear();

        rig.Reseed();
        db.ChangeTracker.Clear();

        // 拆分共用課程：每個系各有一門微積分 3 學分，各系必修仍列出
        var imCalc = Required(db, Im, 113, "微積分");
        var baCalc = Required(db, Ba, 113, "微積分");
        var hmCalc = Required(db, Hm, 113, "微積分");
        Assert.Equal(3, new[] { imCalc.Id, baCalc.Id, hmCalc.Id }.Distinct().Count());
        Assert.Equal((Im, Ba, Hm), (imCalc.OfferingUnit, baCalc.OfferingUnit, hmCalc.OfferingUnit));
        // 已核對版本的規則內容不變（規則列 Id、課名、學分、要求都相同，只改指向的課程）
        Assert.Equal(confirmedBefore, db.CurriculumVersions.Count(v => v.RulesConfirmed));
        var after = VersionShapes(db);
        foreach (var v in db.CurriculumVersions.Where(v => v.RulesConfirmed).ToList()) Assert.Equal(shapes[v.Id], after[v.Id]);

        // 學院共構課維持一門
        var imStat = Required(db, Im, 113, "統計學(1)");
        Assert.Equal((stat.Id, Mgmt), (imStat.Id, imStat.OfferingUnit));
        Assert.Equal(stat.Id, Required(db, Ba, 113, "統計學(1)").Id);

        // 學生紀錄跟著本系
        var eIm = db.Enrollments.Single(e => e.StudentId == im.Id);
        Assert.Equal((imCalc.Id, (DeclaredCategory?)null), (eIm.CourseId, eIm.DeclaredCategory));
        Assert.Equal(stat.Id, db.Enrollments.Single(e => e.StudentId == ba.Id).CourseId);
        // 本系沒有這門課：改為自填的微積分 3 學分，宣告為他系選修
        var eCs = db.Enrollments.Include(e => e.Course).Single(e => e.StudentId == cs.Id);
        Assert.Equal((CourseOrigin.SelfReported, "微積分", 3m, (string?)null, (DeclaredCategory?)DeclaredCategory.OtherDept),
            (eCs.Course.Origin, eCs.Course.Name, eCs.Course.Credits, eCs.Course.OfferingUnit, eCs.DeclaredCategory));

        // 重複啟動：課程、規則與修課紀錄都不再變動
        var snapshot = Snapshot(db);
        rig.Reseed();
        db.ChangeTracker.Clear();
        Assert.Equal(snapshot, Snapshot(db));
    }

    [Fact]
    public void 拆分時改指向與同學期既有紀錄重複_保留原指向()
    {
        var rig = new RealSeedRig();
        var db = rig.Db;
        Unsplit(db);
        var shared = db.Courses.Single(c => c.Name == "微積分" && c.Credits == 3 && c.Origin == CourseOrigin.Curriculum);
        // 已有一門資管系的微積分（例如上次拆分中斷後留下），學生同學期在共用課與資管課各有一筆紀錄
        var imOwn = new Course { Name = "微積分", Credits = 3, Origin = CourseOrigin.Curriculum, OfferingUnit = Im };
        db.Courses.Add(imOwn);
        db.SaveChanges();
        var im = rig.Student(Im, 113);
        db.Enrollments.AddRange(
            new Enrollment { StudentId = im.Id, CourseId = shared.Id, Term = "113-1", Status = CourseStatus.Passed },
            new Enrollment { StudentId = im.Id, CourseId = imOwn.Id, Term = "113-1", Status = CourseStatus.Failed });
        db.SaveChanges();
        db.ChangeTracker.Clear();

        rig.Reseed();
        db.ChangeTracker.Clear();

        var rows = db.Enrollments.Where(e => e.StudentId == im.Id).Select(e => e.CourseId).OrderBy(i => i).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Contains(shared.Id, rows);   // 衝突：保留原指向
        Assert.Contains(imOwn.Id, rows);
        Assert.Equal(imOwn.Id, Required(db, Im, 113, "微積分").Id);   // 規則改指向既有的資管課
    }

    [Fact]
    public void 拆分時抵免對象改指向目前系所的課_找不到就清除_重跑不再變動()
    {
        var rig = new RealSeedRig();
        var db = rig.Db;
        Unsplit(db);
        var calc = db.Courses.Single(c => c.Name == "微積分" && c.Credits == 3 && c.Origin == CourseOrigin.Curriculum);
        var original = new Course { Name = "原系的課", Credits = 3, Origin = CourseOrigin.SelfReported };
        db.Courses.Add(original);
        db.SaveChanges();
        var ba = rig.Student(Ba, 113);
        var cm = rig.Student("中醫學系", 113, studyMode: "單主修");   // 中醫系沒有「微積分」3 學分
        Enrollment Transfer(Student s) => new() { StudentId = s.Id, CourseId = original.Id, Term = "113-1", Status = CourseStatus.Passed, CreditTransfer = CreditTransferOutcome.Course, TransferCourseId = calc.Id };
        db.Enrollments.AddRange(Transfer(ba), Transfer(cm));
        db.SaveChanges();
        db.ChangeTracker.Clear();

        rig.Reseed();
        db.ChangeTracker.Clear();

        var baCalc = Required(db, Ba, 113, "微積分");
        Assert.Equal(Ba, baCalc.OfferingUnit);
        var eBa = db.Enrollments.Single(e => e.StudentId == ba.Id);
        Assert.Equal((CreditTransferOutcome.Course, baCalc.Id, original.Id), (eBa.CreditTransfer!.Value, eBa.TransferCourseId!.Value, eBa.CourseId));
        var eCm = db.Enrollments.Single(e => e.StudentId == cm.Id);
        Assert.Equal(((CreditTransferOutcome?)null, (int?)null), (eCm.CreditTransfer, eCm.TransferCourseId));

        db.ChangeTracker.Clear();
        rig.Reseed();
        db.ChangeTracker.Clear();
        eBa = db.Enrollments.Single(e => e.StudentId == ba.Id);
        Assert.Equal((CreditTransferOutcome.Course, baCalc.Id), (eBa.CreditTransfer!.Value, eBa.TransferCourseId!.Value));
    }

    /// <summary>課程、各版本規則指向的課程與修課紀錄。未核對版本每次啟動會重建規則列（Id 會變），所以規則以內容比對、不比 Id。</summary>
    private static string Snapshot(SAFinalContext db) => string.Join("\n",
        db.Courses.OrderBy(c => c.Id).Select(c => $"{c.Id}:{c.OfferingUnit}:{c.Name}:{c.Credits}:{c.Origin}").AsEnumerable()
            .Concat(db.CourseCreditRules.Select(r => $"C{r.CreditRequirement.CurriculumVersionId}:{r.CreditRequirement.Category}:{r.CourseId}").AsEnumerable().Order(StringComparer.Ordinal))
            .Concat(db.RequiredCourseRequirements.Select(r => $"R{r.CurriculumVersionId}:{r.Code}:{r.CourseId}").AsEnumerable().Order(StringComparer.Ordinal))
            .Concat(db.CourseSubstitutionRules.Select(r => $"S{r.RequiredCourseRequirement.CurriculumVersionId}:{r.RequiredCourseRequirement.Code}:{r.SubstituteCourseId}").AsEnumerable().Order(StringComparer.Ordinal))
            .Concat(db.Enrollments.OrderBy(e => e.Id).Select(e => $"E{e.Id}:{e.CourseId}:{e.DeclaredCategory}")));

    #endregion
}
