using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/profile")]
public class ProfileController(AccountService accounts, UserManager<Student> userManager) : StudentControllerBase(userManager)
{
    /// <summary>FR-02：儲存系所、學制、修讀方式、分組與入學年度。年度可存 100～130 任何值，不支援的年度由適用判定處理。</summary>
    [HttpPut]
    public async Task<IActionResult> Put(ProfileRequest req, CancellationToken ct)
    {
        var student = await CurrentStudentAsync();
        await accounts.UpdateProfileAsync(student, req, ct);
        return Ok(await accounts.BuildMeAsync(student));
    }
}
