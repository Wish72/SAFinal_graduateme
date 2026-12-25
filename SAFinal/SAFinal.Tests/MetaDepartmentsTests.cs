using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using SAFinal.Server.Controllers;
using SAFinal.Server.Services;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>GET /api/meta/departments：基本資料頁的系所、學制與分組選項。</summary>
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
    public async Task 系所清單包含各系所與學制()
    {
        var all = await Load();
        Assert.NotEmpty(all);
        var d = all.Single(x => x.Department == "資訊管理學系");
        Assert.NotEmpty(d.Programs);
        Assert.False(string.IsNullOrEmpty(d.College));
    }
}
