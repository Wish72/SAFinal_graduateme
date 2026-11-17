using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

/// <summary>統一錯誤格式（ARCHITECTURE 第 1 節）。</summary>
public sealed record ApiError(
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Code = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, string>? Errors = null);

/// <summary>把 Service 丟出的 ServiceException 轉成對應的 HTTP 狀態碼與錯誤格式。</summary>
public class ApiExceptionFilter(ILogger<ApiExceptionFilter> log) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ServiceException ex)
        {
            context.Result = new ObjectResult(new ApiError(ex.Message, ex.Code, ex.Errors)) { StatusCode = ex.Status };
            context.ExceptionHandled = true;
        }
        else
        {
            log.LogError(context.Exception, "未處理的例外");
            context.Result = new ObjectResult(new ApiError(Msg.T("系統發生錯誤，請稍後再試", "Something went wrong. Please try again later."))) { StatusCode = 500 };
            context.ExceptionHandled = true;
        }
    }
}

/// <summary>需要登入者本人資料的 Controller 共用：取出目前的 Student（QR-02：一律以登入者 Id 為條件）。</summary>
public abstract class StudentControllerBase(UserManager<Student> userManager) : ControllerBase
{
    protected UserManager<Student> Users { get; } = userManager;

    protected async Task<Student> CurrentStudentAsync() =>
        await Users.GetUserAsync(User) ?? throw new ServiceException(401, Msg.T("請先登入", "Please sign in first."));
}
