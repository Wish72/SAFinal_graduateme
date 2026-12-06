using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Chat;

namespace SAFinal.Server.Controllers;

/// <summary>
/// FR-09：課業諮詢。公開，不讀任何學生資料（即使已登入）。
/// 成功時回 Server-Sent Events（text/event-stream）：零到三個 stage 事件，最後一個 result 事件（design D8）。
/// 輸入錯誤（400）與限流（429）發生在串流開始之前，直接回 HTTP 狀態碼與統一錯誤格式；
/// 串流開始後才發生的非預期錯誤，以 error 事件結束串流（{ status: 500, message }）。
/// </summary>
[ApiController]
[Route("api/chat")]
public class ChatController(ChatService chat, IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> json, ILogger<ChatController> log) : ControllerBase
{
    [HttpPost]
    public async Task Ask([FromBody] ChatRequest request, CancellationToken ct)
    {
        // BR-06⑤：以連線來源 IP 識別（IPv4 對應的 IPv6 位址統一成 IPv4）
        var ip = HttpContext.Connection.RemoteIpAddress;
        if (ip is { IsIPv4MappedToIPv6: true }) ip = ip.MapToIPv4();
        // 中文不轉成跳脫序列（SSE 的 data 是單行 JSON，換行字元仍會被跳脫）
        var options = new JsonSerializerOptions(json.Value.JsonSerializerOptions) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        var started = false;
        async Task Send(string name, object data)
        {
            if (!started)
            {
                started = true;
                Response.StatusCode = StatusCodes.Status200OK;
                Response.ContentType = "text/event-stream; charset=utf-8";
                Response.Headers.CacheControl = "no-cache";
                Response.Headers["X-Accel-Buffering"] = "no"; // 反向代理不要緩衝
            }
            var payload = $"event: {name}\ndata: {JsonSerializer.Serialize(data, options)}\n\n";
            await Response.Body.WriteAsync(Encoding.UTF8.GetBytes(payload), ct);
            await Response.Body.FlushAsync(ct);
        }

        try
        {
            var result = await chat.AskAsync(request, ip?.ToString() ?? "unknown",
                stage => Send("stage", new { stage }), ct);
            await Send("result", result);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // 使用者離開，沒有人在等回應
        }
        catch (Exception ex) when (started)
        {
            // 串流已經開始，無法再改狀態碼：以 error 事件結束
            var status = ex is ServiceException se ? se.Status : 500;
            if (ex is not ServiceException) log.LogError(ex, "課業諮詢串流中發生未處理的例外");
            await Send("error", new
            {
                status,
                message = ex is ServiceException s2 ? s2.Message : Msg.T("系統發生錯誤，請稍後再試", "Something went wrong. Please try again later."),
            });
        }
        // 串流開始前的錯誤（400、429、500）往上丟，由 ApiExceptionFilter 轉成 HTTP 狀態碼與統一錯誤格式
    }
}
