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

    [HttpGet("courses")]
    public async Task<IActionResult> Courses(CancellationToken ct) =>
        Ok(await courses.GetCoursesAsync(await CurrentStudentAsync(), ct));
}
