using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Progress;

namespace SAFinal.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/progress")]
public class ProgressController(ProgressService progress, UserManager<Student> users) : StudentControllerBase(users)
{
    /// <summary>FR-05、FR-06、FR-08：學分、必修、門檻一次回傳。</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await progress.GetAsync(await CurrentStudentAsync(), ct));
}
