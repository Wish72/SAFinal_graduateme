using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using SAFinal.Server.Controllers;
using SAFinal.Server.Services;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>GET /api/meta/departments 的 admissionYears：依系統已建置的適用對照產生，聊天框的年度選單使用。</summary>
public class MetaDepartmentsTests
{
    private sealed class WebEnv : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "t";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string EnvironmentName { get; set; } = "Testing";
        public string WebRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static async Task<List<DepartmentOption>> Load()
    {
        var rig = new RealSeedRig();
        var names = new DepartmentNames(new WebEnv(), new ConfigurationBuilder().Build());
        var ok = Assert.IsType<OkObjectResult>(await new MetaController(rig.Db, names).Departments(CancellationToken.None));
        return ((IEnumerable<DepartmentOption>)ok.Value!).ToList();
    }

    [Fact]
    public async Task 醫學系年度從110開始()
    {
        var d = (await Load()).Single(x => x.Department == "醫學系");
        Assert.Equal([110, 111, 112, 113, 114, 115], d.AdmissionYears);
    }

    [Fact]
    public async Task 中醫學系年度含109()
    {
        var d = (await Load()).Single(x => x.Department == "中醫學系");
        Assert.Contains(109, d.AdmissionYears);
        Assert.Contains(115, d.AdmissionYears);
    }

    [Fact]
    public async Task 一般系所是112到115()
    {
        var d = (await Load()).Single(x => x.Department == "資訊管理學系");
        Assert.Equal([112, 113, 114, 115], d.AdmissionYears);
    }

    [Fact]
    public async Task 年度由小到大且不重複()
    {
        var all = await Load();
        Assert.All(all, d =>
        {
            Assert.Equal(d.AdmissionYears.Distinct().Order().ToList(), d.AdmissionYears);
        });
        Assert.Contains(all, d => d.AdmissionYears.Count > 0);
    }
}
