using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Services.Chat;

namespace SAFinal.Server.Controllers;

public sealed record ChatRequest(string? Question);

/// <summary>FR-09：課業諮詢。公開，不讀任何學生資料（即使已登入）。</summary>
[ApiController]
[Route("api/chat")]
public class ChatController(ChatService chat) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request, CancellationToken ct)
    {
        // BR-06⑤：以連線來源 IP 識別（IPv4 對應的 IPv6 位址統一成 IPv4）
        var ip = HttpContext.Connection.RemoteIpAddress;
        if (ip is { IsIPv4MappedToIPv6: true }) ip = ip.MapToIPv4();
        return Ok(await chat.AskAsync(request.Question, ip?.ToString() ?? "unknown", ct));
    }
}
