using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Common;

namespace SAFinal.Server.Controllers;

/// <summary>全校共同頁（FR-03、FR-07）：通識、體育、深耕學園、英文畢業門檻。</summary>
[ApiController]
[Authorize]
[Route("api/common")]
public class CommonController(CommonService common, UserManager<Student> users) : StudentControllerBase(users)
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await common.GetAsync(await CurrentStudentAsync(), ct));

    [HttpPut("items/{key}")]
    public async Task<IActionResult> PutItem(string key, CommonItemRequest req, CancellationToken ct) =>
        Ok(await common.PutItemAsync(await CurrentStudentAsync(), key, req, ct));

    [HttpDelete("items/{key}")]
    public async Task<IActionResult> DeleteItem(string key, CancellationToken ct)
    {
        await common.DeleteItemAsync(await CurrentStudentAsync(), key, ct);
        return NoContent();
    }

    [HttpPost("courses")]
    public async Task<IActionResult> AddCourse(CommonCourseCreateRequest req, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await common.AddCourseAsync(await CurrentStudentAsync(), req, ct));

    [HttpPut("courses/{id:int}")]
    public async Task<IActionResult> UpdateCourse(int id, CommonCourseUpdateRequest req, CancellationToken ct) =>
        Ok(await common.UpdateCourseAsync(await CurrentStudentAsync(), id, req, ct));

    [HttpDelete("courses/{id:int}")]
    public async Task<IActionResult> DeleteCourse(int id, CancellationToken ct)
    {
        await common.DeleteCourseAsync(await CurrentStudentAsync(), id, ct);
        return NoContent();
    }
}
