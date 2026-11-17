using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

public sealed record DeleteAccountRequest(string? Password, bool? Acknowledge);

[ApiController]
[Authorize]
[Route("api/account")]
public class AccountController(AccountService accounts, SignInManager<Student> signIn, UserManager<Student> users)
    : StudentControllerBase(users)
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary() => Ok(await accounts.GetSummaryAsync(await CurrentStudentAsync()));

    [HttpDelete]
    public async Task<IActionResult> Delete(DeleteAccountRequest req)
    {
        await accounts.DeleteAccountAsync(await CurrentStudentAsync(), req.Password, req.Acknowledge == true);
        await signIn.SignOutAsync();
        return Ok(new { message = Msg.T("帳號已刪除", "Your account has been deleted.") });
    }
}
