using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/curriculum")]
public class CurriculumController(CurriculumResolver resolver, CurriculumCourseService courses, UserManager<Student> users)
    : StudentControllerBase(users)
{
    [HttpGet("applicability")]
    public async Task<IActionResult> Applicability(CancellationToken ct) =>
        Ok(await resolver.ResolveAsync(await CurrentStudentAsync(), ct));

    /// <summary>department 省略＝本系清單；指定其他系所＝外系科目表清單（不存在回 400，沒有適用版本回 200 []）。</summary>
    [HttpGet("courses")]
    public async Task<IActionResult> Courses([FromQuery] string? department, CancellationToken ct) =>
        Ok(await courses.GetCoursesAsync(await CurrentStudentAsync(), department, ct));
}
