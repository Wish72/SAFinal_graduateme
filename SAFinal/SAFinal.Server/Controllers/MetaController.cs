using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;

namespace SAFinal.Server.Controllers;

public sealed record ProgramOption(string Program, List<string> StudyModes);
public sealed record TrackOption(int Year, List<string> Names);
/// <summary>
/// MinorYears＝有輔系規則的申請學年度；AcceptsDoubleMajor＝可被雙主修加修（不是醫學系、中醫學系，且學士班有適用對照）；
/// CurriculumYears＝學士班有適用對照的入學年度（雙主修科目表年度的選項）。
/// </summary>
public sealed record DepartmentOption(string Department, string? NameEn, string College, List<ProgramOption> Programs, List<TrackOption> Tracks,
    List<int> MinorYears, bool AcceptsDoubleMajor, List<int> CurriculumYears);

[ApiController]
[AllowAnonymous]
[Route("api/meta")]
public class MetaController(SAFinalContext db, DepartmentNames deptNames) : ControllerBase
{
    /// <summary>入學年度（107～目前學年度）與年級（1～7）選項；目前學年度由伺服器時間決定。</summary>
    [HttpGet("admission-options")]
    public IActionResult AdmissionOptions([FromServices] AccountService accounts) => Ok(accounts.GetAdmissionOptions());

    /// <summary>基本資料頁的下拉選項：系所來自學號代碼表，學制／修讀方式／分組來自科目表版本。</summary>
    [HttpGet("departments")]
    public async Task<IActionResult> Departments(CancellationToken ct)
    {
        var codes = await db.StudentIdDeptCodes.AsNoTracking().OrderBy(c => c.Code).ToListAsync(ct);
        var versions = await db.CurriculumVersions.AsNoTracking()
            .Select(v => new { v.Department, v.Program, v.StudyMode, v.Track, v.DocumentYear })
            .ToListAsync(ct);
        var minorYears = (await db.MinorRules.AsNoTracking().Select(r => new { r.Department, r.ApplicationYear }).ToListAsync(ct))
            .GroupBy(r => r.Department).ToDictionary(g => g.Key, g => g.Select(r => r.ApplicationYear).Distinct().Order().ToList());
        var curriculumYears = (await db.CurriculumAssignments.AsNoTracking()
                .Where(a => a.Program == "學士班" && a.StudyMode == null).Select(a => new { a.Department, a.AdmissionYear }).ToListAsync(ct))
            .GroupBy(a => a.Department).ToDictionary(g => g.Key, g => g.Select(a => a.AdmissionYear).Distinct().Order().ToList());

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
            var years = curriculumYears.GetValueOrDefault(c.Department) ?? [];
            return new DepartmentOption(c.Department, deptNames.English(c.Department), c.College, programs, tracks,
                minorYears.GetValueOrDefault(c.Department) ?? [], !AddOnDepartments.IsExcluded(c.Department) && years.Count > 0, years);
        });
        return Ok(result);
    }
}
