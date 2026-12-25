using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Seeding;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>change add-double-major-and-minor 任務 3.3：輔系規則匯入（冪等、課程對應、檔案缺漏不當機）。</summary>
public class MinorRuleSeedTests
{
    private static List<(string, int)> Keys(SAFinalContext db) =>
        db.MinorRules.AsEnumerable().Select(r => (r.Department, r.ApplicationYear)).OrderBy(k => k).ToList();

    private static Dictionary<string, int> Counts(SAFinalContext db) => new()
    {
        ["rules"] = db.MinorRules.Count(), ["items"] = db.MinorRuleItems.Count(), ["groups"] = db.MinorRuleGroups.Count(),
        ["subs"] = db.MinorRuleSubstitutions.Count(), ["courses"] = db.Courses.Count(),
    };

    [Fact]
    public void 實際規則檔_每份都通過自洽檢查_匯入份數與檔案相同_重複啟動不變動()
    {
        var real = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", DbSeeder.MinorRulesFileName);
        var file = MinorRuleJson.Load(real);
        Assert.Empty(MinorRuleValidator.ValidateAll(file).Errors);

        var rig = new RealSeedRig();
        Assert.Equal(file.Count, rig.Db.MinorRules.Count());
        Assert.All(rig.Db.MinorRules.AsNoTracking().ToList(), r => Assert.False(r.RuleConfirmed));   // 新建規則預設未核對
        var before = Counts(rig.Db);
        var ids = rig.Db.MinorRules.OrderBy(r => r.Id).Select(r => r.Id).ToList();

        rig.Reseed();

        Assert.Equal(before, Counts(rig.Db));
        Assert.Equal(ids, rig.Db.MinorRules.OrderBy(r => r.Id).Select(r => r.Id).ToList());   // 內容沒變不重建
    }

    [Fact]
    public void 實際規則檔_有資工115時_必修與選修的課都連到資工系的Course()
    {
        var rig = new RealSeedRig();
        var rule = rig.Db.MinorRules.Include(r => r.Items).ThenInclude(i => i.Course)
            .FirstOrDefault(r => r.Department == "資訊工程學系" && r.ApplicationYear == 115);
        if (rule is null) return;   // 規則檔尚未含資工 115 時略過
        Assert.NotEmpty(rule.Items);
        Assert.All(rule.Items, i => Assert.Equal("資訊工程學系", i.Course.OfferingUnit));
    }

    [Fact]
    public void 匯入測試規則_課程對應到加修學系_學院共構課_或新建()
    {
        var rig = new RealSeedRig(AddOnTestRules.All());
        Assert.Equal(AddOnTestRules.All().Count, rig.Db.MinorRules.Count());

        // 資工 115：每門課都是資工系開課單位，且與資工科目表是同一門 Course（不重複建立）
        var csie = rig.Db.MinorRules.Include(r => r.Items).ThenInclude(i => i.Course).Single(r => r.Department == "資訊工程學系" && r.ApplicationYear == 115);
        Assert.Equal(10, csie.Items.Count);
        Assert.All(csie.Items, i => Assert.Equal("資訊工程學系", i.Course.OfferingUnit));
        Assert.Single(rig.Db.Courses.Where(c => c.OfferingUnit == "資訊工程學系" && c.Name == "作業系統" && c.Credits == 3 && c.Origin == CourseOrigin.Curriculum));
        var osId = csie.Items.Single(i => i.Course.Name == "作業系統").CourseId;
        var csieVersion = rig.Db.CurriculumAssignments.Single(a => a.Department == "資訊工程學系" && a.AdmissionYear == 115).CurriculumVersionId;
        Assert.Contains(rig.Db.RequiredCourseRequirements.Where(r => r.CurriculumVersionId == csieVersion), r => r.CourseId == osId);

        // 工商：會計學(1) 是管理學院的學院共構課 → 連到學院開課單位的 Course；工商科目表上的「行銷管理」連到工商系
        var ba = rig.Db.MinorRules.Include(r => r.Items).ThenInclude(i => i.Course).Single(r => r.Department == "工商管理學系" && r.ApplicationYear == 115);
        Assert.Equal("管理學院", ba.Items.Single(i => i.Course.Name == "會計學(1)").Course.OfferingUnit);
        Assert.Equal("工商管理學系", ba.Items.Single(i => i.Course.Name == "行銷管理").Course.OfferingUnit);

        // 只在輔系表上的課：新建，開課單位＝加修學系
        var me = rig.Db.MinorRules.Include(r => r.Items).ThenInclude(i => i.Course).Single(r => r.Department == "機械工程學系");
        var only = me.Items.Single(i => i.Course.Name == "機械材料").Course;
        Assert.Equal("機械工程學系", only.OfferingUnit);
        Assert.Equal(CourseOrigin.Curriculum, only.Origin);

        // 替代規則指向必修與替代課
        var hcm = rig.Db.MinorRuleSubstitutions.Include(s => s.RequiredItem).ThenInclude(i => i.Course).Include(s => s.SubstituteCourse)
            .Single(s => s.MinorRule.Department == "醫務管理學系");
        Assert.Equal("公共衛生學", hcm.RequiredItem.Course.Name);
        Assert.Equal("健康保險制度", hcm.SubstituteCourse.Name);
        Assert.Equal("醫務管理學系", hcm.SubstituteCourse.OfferingUnit);
    }

    [Fact]
    public void 重複啟動不變動_沒有重複課程或規則()
    {
        var rig = new RealSeedRig(AddOnTestRules.All());
        var before = Counts(rig.Db);
        rig.Reseed();
        rig.Reseed();
        Assert.Equal(before, Counts(rig.Db));
        Assert.Equal(Keys(rig.Db).Distinct().Count(), rig.Db.MinorRules.Count());
    }

    [Fact]
    public void 規則檔內容變更_未核對規則重建_已核對規則不被覆寫()
    {
        var rig = new RealSeedRig(AddOnTestRules.All());
        var confirmed = rig.Db.MinorRules.Single(r => r.Department == "資訊工程學系" && r.ApplicationYear == 115);
        confirmed.RuleConfirmed = true;
        confirmed.MinCredits = 99;     // 模擬核對時人工修正
        rig.Db.SaveChanges();
        var unconfirmedId = rig.Db.MinorRules.Single(r => r.Department == "資訊工程學系" && r.ApplicationYear == 114).Id;

        // 規則檔更新：兩份資工規則的至少學分都改成 24
        var updated = AddOnTestRules.All();
        foreach (var r in updated.Where(r => r.Department == "資訊工程學系")) r.MinCredits = 24;
        rig.WriteMinorRules(updated);
        rig.Reseed();

        var c115 = rig.Db.MinorRules.Single(r => r.Department == "資訊工程學系" && r.ApplicationYear == 115);
        Assert.True(c115.RuleConfirmed);
        Assert.Equal(99, c115.MinCredits);                                    // 已核對的版本不被覆寫
        var c114 = rig.Db.MinorRules.Single(r => r.Department == "資訊工程學系" && r.ApplicationYear == 114);
        Assert.Equal(24, c114.MinCredits);                                    // 未核對且內容變了：重建
        Assert.NotEqual(unconfirmedId, c114.Id);
        Assert.Equal(10, rig.Db.MinorRuleItems.Count(i => i.MinorRuleId == c114.Id));
        Assert.Equal(AddOnTestRules.All().Count, rig.Db.MinorRules.Count());
    }

    [Fact]
    public void 規則檔為空陣列或被刪除_不當機_既有規則保留()
    {
        var empty = new RealSeedRig([]);
        Assert.Empty(empty.Db.MinorRules);
        Assert.NotEmpty(empty.Db.CurriculumVersions);   // 其他種子照常匯入

        var rig = new RealSeedRig(AddOnTestRules.All());
        var count = rig.Db.MinorRules.Count();
        rig.WriteMinorRules(null);
        rig.Reseed();
        Assert.Equal(count, rig.Db.MinorRules.Count());
        rig.WriteMinorRules([]);
        rig.Reseed();
        Assert.Equal(count, rig.Db.MinorRules.Count());
    }

    [Fact]
    public void 自洽檢查失敗_整檔不匯入_其他種子不受影響()
    {
        var bad = AddOnTestRules.Csie(115);
        bad.Groups[0].Min = 99;
        var rig = new RealSeedRig([AddOnTestRules.Hcm(115), bad]);
        Assert.Empty(rig.Db.MinorRules);
        Assert.NotEmpty(rig.Db.CreditRequirements);
    }
}
