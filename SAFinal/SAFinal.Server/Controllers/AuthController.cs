using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

public sealed record RegisterRequest(string? Name, string? StudentNo, string? Department, string? Program, int? AdmissionYear, int? Grade, string? Password);
public sealed record ResendRequest(string? Email);
public sealed record VerifyRequest(string? UserId, string? Token);
public sealed record LoginRequest(string? Email, string? Password);

[ApiController]
[Route("api/auth")]
public class AuthController(AccountService accounts, SignInManager<Student> signIn, UserManager<Student> users) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterRequest req, CancellationToken ct)
    {
        var r = await accounts.RegisterAsync(new RegisterInput(req.Name, req.StudentNo, req.Department, req.Program, req.AdmissionYear, req.Grade, req.Password), ct);
        return StatusCode(StatusCodes.Status201Created, r);
    }

    /// <summary>註冊頁輸入學號後預填學系、入學年度與帳號；不透露學號是否已註冊。</summary>
    [HttpGet("student-no-preview")]
    [AllowAnonymous]
    public async Task<IActionResult> Preview([FromQuery] string? studentNo, CancellationToken ct) =>
        Ok(await accounts.PreviewStudentNoAsync(studentNo, ct));

    [HttpPost("resend")]
    [AllowAnonymous]
    public async Task<IActionResult> Resend(ResendRequest req, CancellationToken ct) =>
        Ok(await accounts.ResendAsync(req.Email, ct));

    [HttpPost("verify")]
    [AllowAnonymous]
    public async Task<IActionResult> Verify(VerifyRequest req)
    {
        await accounts.VerifyAsync(req.UserId, req.Token);
        return Ok(new { message = Msg.T("信箱驗證完成，請登入", "Email verified. Please sign in.") });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var student = await accounts.AuthenticateAsync(req.Email, req.Password);
        await signIn.SignInAsync(student, isPersistent: true);
        return Ok(await accounts.BuildMeAsync(student));
    }

    /// <summary>登出不要求已登入：Cookie 過期後前端再呼叫也應該成功。</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [AllowAnonymous]
    public async Task<IActionResult> Me()
    {
        var student = User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(User) : null;
        if (student is null) return Unauthorized(new ApiError(Msg.T("請先登入", "Please sign in first.")));
        return Ok(await accounts.BuildMeAsync(student));
    }
}
