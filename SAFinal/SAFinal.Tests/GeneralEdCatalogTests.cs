using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Controllers;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Common;
using Xunit;

namespace SAFinal.Tests;

/// <summary>預選排課的通識領域對照與每學期上限（change timetable-general-ed-domains 任務 1.3，BR-07⑦）。</summary>
public class GeneralEdCatalogTests
{
    private static string Seed(string file) => Path.Combine(AppContext.BaseDirectory, "Data", "Seed", file);
    private static GeneralEdResponse Build() =>
        GeneralEdCatalog.Build(Seed("ge-fields-latest.json"), new CommonRulesProvider(Seed("common-rules.json")));

    [Fact]
    public void 兩套架構的每學期上限_113以前核心合計1門_114以後核心合計2門_多元都是8學分()
    {
        var r = Build();
        var old = r.RuleSets.Single(x => x.Key == "ge-112");
        var neu = r.RuleSets.Single(x => x.Key == "ge-114");
        Assert.Equal(113, old.AdmissionYearTo);
        Assert.Equal(1, old.PerTermLimits.CoreMaxCourses);
        Assert.Equal(8m, old.PerTermLimits.DiverseMaxCredits);
        Assert.Equal(114, neu.AdmissionYearFrom);
        Assert.Equal(2, neu.PerTermLimits.CoreMaxCourses);
        Assert.Equal(8m, neu.PerTermLimits.DiverseMaxCredits);
        Assert.All(r.RuleSets, x => Assert.False(string.IsNullOrWhiteSpace(x.PerTermLimits.Basis)));
    }

    [Fact]
    public void 學校查詢結果依開課序號對到群組與領域()
    {
        var r = Build();
        Assert.Equal(74, r.TermId);
        Assert.Equal(new GeneralEdDomainRef("core", "藝術與人文思維"), r.Sections["A362T"]);   // 歌劇與歌劇院
        Assert.Equal(new GeneralEdDomainRef("core", "公民與社會探究"), r.Sections["A362Y"]);   // 臺灣史
        Assert.Equal(new GeneralEdDomainRef("diverse", "人文藝術"), r.Sections["A360Q"]);      // 餐桌上的世界史：以 115-2 頁面為準
        Assert.Equal(new GeneralEdDomainRef("diverse", "跨域學習與實踐"), r.Sections["A361Z"]);
        Assert.Equal(new GeneralEdDomainRef("diverse", "運算思維"), r.Sections["A35H8"]);      // 人工智慧概論（非通識中心開課）
        Assert.Equal(102, r.Sections.Count);
    }

    [Fact]
    public void 對照與課名清單的領域都在該架構的領域清單內()
    {
        var r = Build();
        foreach (var rs in r.RuleSets)
        {
            var domains = rs.Domains.Select(d => (d.Group, d.Name)).ToHashSet();
            Assert.Equal(7, domains.Count);
            Assert.All(r.Sections.Values, s => Assert.Contains((s.Group, s.Domain), domains));
            Assert.All(rs.Courses, c => Assert.Contains((c.Group, c.Domain), domains));
        }
    }

    [Fact]
    public void 同一架構的課名清單沒有同時屬於核心與多元的課()
    {
        foreach (var rs in Build().RuleSets)
        {
            var both = rs.Courses.GroupBy(c => c.Name).Where(g => g.Select(c => c.Group).Distinct().Count() > 1).Select(g => g.Key);
            Assert.Empty(both);
        }
    }

    [Fact]
    public void 英文專修學習不屬核心或多元_批判性思考不在排除清單()
    {
        foreach (var rs in Build().RuleSets)
        {
            Assert.Contains("英文專修學習", rs.PerTermLimits.NonCoreDiverse);
            Assert.DoesNotContain(rs.PerTermLimits.NonCoreDiverse, n => n.Contains("批判性思考"));
            Assert.DoesNotContain(rs.Courses, c => rs.PerTermLimits.NonCoreDiverse.Any(n => c.Name.StartsWith(n)));
        }
    }

    [Fact]
    public void 端點免登入()
    {
        Assert.Null(typeof(CoursesController).GetCustomAttribute<AuthorizeAttribute>());
        var m = typeof(CoursesController).GetMethod(nameof(CoursesController.GetGeneralEd))!;
        Assert.Null(m.GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal("general-ed", m.GetCustomAttribute<HttpGetAttribute>()!.Template);
    }
}
