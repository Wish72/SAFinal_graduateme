using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using SAFinal.Server.Controllers;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>change add-double-major-and-minor 任務 4.1：基本資料的加修欄位、驗證與系所選單（student-profile「加修欄位」「加修欄位驗證」）。</summary>
public class AddOnProfileTests
{
    private const string Im = "資訊管理學系", Cs = "資訊工程學系";

    private static ProfileRequest Req(DoubleMajorInfo? dm = null, MinorInfo? minor = null, string dept = Im, int admission = 113, string? studyMode = null) =>
        new("王小明", dept, null, studyMode, null, admission, 3, dm, minor);

    private static DoubleMajorInfo Dm(string? dept = null, int? year = null, int? curriculumYear = null) => new(dept, year, curriculumYear);
    private static MinorInfo Mn(string? dept = null, int? year = null) => new(dept, year);

    private static async Task<ServiceException> Rejected(AddOnRig r, Student s, ProfileRequest req)
    {
        var ex = await Assert.ThrowsAsync<ServiceException>(() => r.Accounts.UpdateProfileAsync(s, req));
        Assert.Equal(400, ex.Status);
        return ex;
    }

    private static Student Saved(AddOnRig r, Student s) => r.Db.Users.AsNoTracking().Single(u => u.Id == s.Id);

    #region 加修欄位

    [Fact]
    public async Task 登記輔系_儲存並出現在Me與進度頁()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        await r.Accounts.UpdateProfileAsync(s, Req(minor: Mn(Cs, 114)));

        var saved = Saved(r, s);
        Assert.Equal((Cs, 114), (saved.MinorDepartment, saved.MinorYear));
        Assert.Null(saved.DoubleMajorDepartment);
        var me = await r.Accounts.BuildMeAsync(s);
        Assert.Equal(new MinorInfo(Cs, 114), me.Minor);
        Assert.Null(me.DoubleMajor);
        var addOn = Assert.Single((await r.Progress(s)).AddOns);
        Assert.Equal("加修：資訊工程學系輔系", addOn.Label);
    }

    [Fact]
    public async Task 登記雙主修並選科目表年度_進度依所選年度計算()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        await r.Accounts.UpdateProfileAsync(s, Req(dm: Dm(Cs, 114, 114)));

        var saved = Saved(r, s);
        Assert.Equal((Cs, 114, 114), (saved.DoubleMajorDepartment, saved.DoubleMajorYear, saved.DoubleMajorCurriculumYear));
        Assert.Equal(new DoubleMajorInfo(Cs, 114, 114), (await r.Accounts.BuildMeAsync(s)).DoubleMajor);
        var addOn = Assert.Single((await r.Progress(s)).AddOns);
        Assert.Equal(("雙主修", 114), (addOn.Type, addOn.CurriculumYear));
        Assert.Contains("114 學年度入學必選修科目表", addOn.Applies);
    }

    [Fact]
    public async Task 同時雙主修與輔系_兩項都保存_進度頁兩個區塊_雙主修在前()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        await r.Accounts.UpdateProfileAsync(s, Req(dm: Dm(Cs, 114, 114), minor: Mn("工商管理學系", 115)));

        var saved = Saved(r, s);
        Assert.Equal((Cs, "工商管理學系"), (saved.DoubleMajorDepartment, saved.MinorDepartment));
        var me = await r.Accounts.BuildMeAsync(s);
        Assert.Equal((Cs, "工商管理學系"), (me.DoubleMajor!.Department, me.Minor!.Department));
        var p = await r.Progress(s);
        Assert.Equal(["雙主修", "輔系"], p.AddOns.Select(a => a.Type).ToArray());
    }

    [Fact]
    public async Task 取消其中一項_只清除該項_另一項不變()
    {
        var r = new AddOnRig();
        var s = r.Both(Im, 113, Cs, 114, 114, "工商管理學系", 115);

        await r.Accounts.UpdateProfileAsync(s, Req(dm: Dm(Cs, 114, 114)));   // 輔系改回無

        var saved = Saved(r, s);
        Assert.Null(saved.MinorDepartment);
        Assert.Null(saved.MinorYear);
        Assert.Equal((Cs, 114, 114), (saved.DoubleMajorDepartment, saved.DoubleMajorYear, saved.DoubleMajorCurriculumYear));
        Assert.Equal(["雙主修"], (await r.Progress(s)).AddOns.Select(a => a.Type).ToArray());
    }

    [Fact]
    public async Task 取消加修_所有加修欄位清空_進度頁沒有加修區塊()
    {
        var r = new AddOnRig();
        var s = r.Both(Im, 113, Cs, 114, 114, "工商管理學系", 115);

        // 沒帶加修欄位等同兩項都改回無
        await r.Accounts.UpdateProfileAsync(s, Req());

        var saved = Saved(r, s);
        Assert.Equal((null, null, null, null, null), (saved.DoubleMajorDepartment, saved.DoubleMajorYear, saved.DoubleMajorCurriculumYear, saved.MinorDepartment, saved.MinorYear));
        Assert.Empty((await r.Progress(s)).AddOns);
        Assert.Null((await r.Accounts.BuildMeAsync(s)).DoubleMajor);
        Assert.Null((await r.Accounts.BuildMeAsync(s)).Minor);
    }

    [Fact]
    public async Task 醫學系與中醫學系學生_不能登記加修()
    {
        var r = new AddOnRig();
        var med = r.Student("醫學系", 113);
        var ex = await Rejected(r, med, Req(minor: Mn(Cs, 114), dept: "醫學系"));
        Assert.True(ex.Errors!.ContainsKey("minor"));
        Assert.Contains("修讀方式", ex.Errors["minor"]);
        Assert.Null(Saved(r, med).MinorDepartment);

        var cm = r.Student("中醫學系", 113);
        ex = await Rejected(r, cm, Req(dm: Dm(Cs, 114, 114), dept: "中醫學系", studyMode: "單主修"));
        Assert.True(ex.Errors!.ContainsKey("doubleMajor"));
    }

    #endregion

    #region 加修欄位驗證

    [Fact]
    public async Task 欄位不完整_各欄位顯示必填錯誤_原資料不變()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        var ex = await Rejected(r, s, Req(dm: Dm()));
        Assert.Equal(["doubleMajorDepartment", "doubleMajorYear"], ex.Errors!.Keys.Order().ToArray());

        ex = await Rejected(r, s, Req(dm: Dm(Cs, 114)));   // 雙主修沒選科目表年度
        Assert.Equal(["doubleMajorCurriculumYear"], ex.Errors!.Keys.ToArray());

        ex = await Rejected(r, s, Req(minor: Mn()));
        Assert.Equal(["minorDepartment", "minorYear"], ex.Errors!.Keys.Order().ToArray());

        Assert.Null(Saved(r, s).DoubleMajorDepartment);
        Assert.Equal(113, Saved(r, s).AdmissionYear);
    }

    [Fact]
    public async Task 雙主修科目表年度不在支援範圍_錯誤並列出可選年度()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        var ex = await Rejected(r, s, Req(dm: Dm(Cs, 114, 110)));

        Assert.Equal(["doubleMajorCurriculumYear"], ex.Errors!.Keys.ToArray());
        Assert.Contains("112、113、114、115", ex.Errors["doubleMajorCurriculumYear"]);
    }

    [Theory]
    [InlineData(113, false)]   // 入學年度本身
    [InlineData(112, false)]
    [InlineData(116, false)]   // 超過目前學年度（115）
    [InlineData(114, true)]
    [InlineData(115, true)]
    public async Task 申請學年度須介於入學年度加一與目前學年度(int year, bool ok)
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        if (ok)
        {
            await r.Accounts.UpdateProfileAsync(s, Req(minor: Mn(Cs, year)));
            Assert.Equal(year, Saved(r, s).MinorYear);
        }
        else
        {
            var ex = await Rejected(r, s, Req(minor: Mn(Cs, year)));
            Assert.Equal(["minorYear"], ex.Errors!.Keys.ToArray());
            Assert.Contains("入學年度之後", ex.Errors["minorYear"]);
            ex = await Rejected(r, s, Req(dm: Dm(Cs, year, 114)));
            Assert.Equal(["doubleMajorYear"], ex.Errors!.Keys.ToArray());
        }
    }

    [Fact]
    public async Task 加修本系_或醫學系中醫學系_或沒有輔系科目表的學系_都拒絕()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        var ex = await Rejected(r, s, Req(minor: Mn(Im, 114)));
        Assert.Contains("不能加修目前的學系", ex.Errors!["minorDepartment"]);
        ex = await Rejected(r, s, Req(dm: Dm(Im, 114, 113)));
        Assert.Contains("不能加修目前的學系", ex.Errors!["doubleMajorDepartment"]);

        ex = await Rejected(r, s, Req(dm: Dm("醫學系", 114, 113)));
        Assert.Contains("醫學系或中醫學系", ex.Errors!["doubleMajorDepartment"]);
        ex = await Rejected(r, s, Req(minor: Mn("中醫學系", 114)));
        Assert.Contains("醫學系或中醫學系", ex.Errors!["minorDepartment"]);

        // 測試規則裡護理系沒有輔系科目表
        ex = await Rejected(r, s, Req(minor: Mn("護理學系", 114)));
        Assert.Contains("沒有輔系科目表", ex.Errors!["minorDepartment"]);
        ex = await Rejected(r, s, Req(minor: Mn("不存在學系", 114)));
        Assert.True(ex.Errors!.ContainsKey("minorDepartment"));
    }

    [Fact]
    public async Task 兩項學系重複_拒絕_輔系欄位顯示不能與雙主修相同()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113);

        var ex = await Rejected(r, s, Req(dm: Dm(Cs, 114, 114), minor: Mn(Cs, 114)));

        Assert.Equal(["minorDepartment"], ex.Errors!.Keys.ToArray());
        Assert.Contains("不能與雙主修學系相同", ex.Errors["minorDepartment"]);
        Assert.Null(Saved(r, s).DoubleMajorDepartment);
        Assert.Null(Saved(r, s).MinorDepartment);

        // 兩項學系不同就可以同時保存
        await r.Accounts.UpdateProfileAsync(s, Req(dm: Dm(Cs, 114, 114), minor: Mn("工商管理學系", 114)));
        Assert.Equal((Cs, "工商管理學系"), (Saved(r, s).DoubleMajorDepartment, Saved(r, s).MinorDepartment));
    }

    [Fact]
    public async Task 由輔系改登雙主修_分開欄位_輔系需另外取消()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 114);

        // 輔系保留、再登雙主修（同一學系）：重複被拒絕
        var ex = await Rejected(r, s, Req(dm: Dm(Cs, 114, 114), minor: Mn(Cs, 114)));
        Assert.Equal(["minorDepartment"], ex.Errors!.Keys.ToArray());
        Assert.Equal(Cs, Saved(r, s).MinorDepartment);   // 原登記不變

        // 輔系改回無、改登雙主修
        await r.Accounts.UpdateProfileAsync(s, Req(dm: Dm(Cs, 114, 114)));
        Assert.Equal((Cs, 114, (string?)null), (Saved(r, s).DoubleMajorDepartment, Saved(r, s).DoubleMajorCurriculumYear, Saved(r, s).MinorDepartment));
    }

    [Fact]
    public async Task 轉系衝突_新學系與加修學系相同或轉到醫學系_拒絕並提示先修改加修()
    {
        var r = new AddOnRig();
        var s = r.Student(Im, 113, AddOnType.Minor, Cs, 114);

        // 加修保留、轉到加修學系
        var ex = await Rejected(r, s, Req(minor: Mn(Cs, 114), dept: Cs));
        Assert.Equal(["department"], ex.Errors!.Keys.ToArray());
        Assert.Contains("先修改加修", ex.Errors["department"]);

        // 加修保留、轉到醫學系
        ex = await Rejected(r, s, Req(minor: Mn(Cs, 114), dept: "醫學系"));
        Assert.Equal(["department"], ex.Errors!.Keys.ToArray());

        Assert.Equal(Im, Saved(r, s).Department);   // 資料不變

        // 轉到不衝突的學系：加修保留
        await r.Accounts.UpdateProfileAsync(s, Req(minor: Mn(Cs, 114), dept: "工商管理學系"));
        Assert.Equal(("工商管理學系", Cs), (Saved(r, s).Department, Saved(r, s).MinorDepartment));

        // 雙主修同理：保留雙主修、轉到該學系被拒絕
        var s2 = r.Student(Im, 113, AddOnType.DoubleMajor, Cs, 114, 114);
        ex = await Rejected(r, s2, Req(dm: Dm(Cs, 114, 114), dept: Cs));
        Assert.Equal(["department"], ex.Errors!.Keys.ToArray());

        // 先改回無，再轉到資工系就可以
        await r.Accounts.UpdateProfileAsync(s, Req(dept: Cs));
        Assert.Equal((Cs, (string?)null), (Saved(r, s).Department, Saved(r, s).MinorDepartment));
    }

    #endregion

    #region GET /api/meta/departments

    private sealed class WebEnv : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "t";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string EnvironmentName { get; set; } = "Testing";
        public string WebRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public async Task 系所選單_提供輔系年度_可否被雙主修_與科目表年度()
    {
        var r = new AddOnRig();
        var names = new DepartmentNames(new WebEnv(), new ConfigurationBuilder().Build());
        var ok = Assert.IsType<OkObjectResult>(await new MetaController(r.Db, names).Departments(CancellationToken.None));
        var all = ((IEnumerable<DepartmentOption>)ok.Value!).ToDictionary(d => d.Department);

        var csie = all[Cs];
        Assert.Equal([114, 115], csie.MinorYears);
        Assert.True(csie.AcceptsDoubleMajor);
        Assert.Equal([112, 113, 114, 115], csie.CurriculumYears);

        Assert.Equal([113, 114, 115], all["數位金融科技學系"].MinorYears);   // 112 學年度沒有數金
        Assert.Empty(all[Im].MinorYears);                                       // 測試規則沒有資管輔系
        Assert.False(all["醫學系"].AcceptsDoubleMajor);
        Assert.False(all["中醫學系"].AcceptsDoubleMajor);
    }

    #endregion
}
