using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

public sealed record ProgramOption(string Program, List<string> StudyModes);
public sealed record TrackOption(int Year, List<string> Names);
public sealed record DepartmentOption(string Department, string? NameEn, string College, List<ProgramOption> Programs, List<TrackOption> Tracks);

[ApiController]
[AllowAnonymous]
[Route("api/meta")]
public class MetaController(SAFinalContext db, DepartmentNames deptNames) : ControllerBase
{
    /// <summary>基本資料頁的下拉選項：系所來自學號代碼表，學制／修讀方式／分組來自科目表版本。</summary>
    [HttpGet("departments")]
    public async Task<IActionResult> Departments(CancellationToken ct)
    {
        var codes = await db.StudentIdDeptCodes.AsNoTracking().OrderBy(c => c.Code).ToListAsync(ct);
        var versions = await db.CurriculumVersions.AsNoTracking()
            .Select(v => new { v.Department, v.Program, v.StudyMode, v.Track, v.DocumentYear })
            .ToListAsync(ct);

        var result = codes.Select(c =>
        {
            var vs = versions.Where(v => v.Department == c.Department).ToList();
            var programs = vs.GroupBy(v => v.Program)
                .OrderBy(g => g.Key == "學士班" ? 0 : 1).ThenBy(g => g.Key)
                .Select(g => new ProgramOption(g.Key, g.Where(v => v.StudyMode != null).Select(v => v.StudyMode!).Distinct().Order().ToList()))
                .ToList();
            if (programs.Count == 0) programs.Add(new ProgramOption("學士班", []));
            var tracks = vs.Where(v => v.Track != null).GroupBy(v => v.DocumentYear).OrderBy(g => g.Key)
                .Select(g => new TrackOption(g.Key, g.Select(v => v.Track!).Distinct().Order().ToList()))
                .ToList();
            return new DepartmentOption(c.Department, deptNames.English(c.Department), c.College, programs, tracks);
        });
        return Ok(result);
    }
}
