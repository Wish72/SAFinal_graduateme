using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SAFinal.Server.Controllers;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Chat;
using SAFinal.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace SAFinal.Tests;

/// <summary>
/// expand-advising-chat-knowledge-sources 任務 3.6：POST /api/chat 的 Server-Sent Events。
/// 以 TestServer 掛上真正的 ChatController 與 ChatService（完整知識索引），驗證事件順序、結果形狀、
/// 狀態碼與錯誤格式；ARCHITECTURE 第 4 節「課業諮詢」的事件範例以這裡的實際輸出為準。
/// 五種情境：法規、系所、反問、亂碼（理解模型判斷為引導）、限流。
/// </summary>
public class ChatApiHttpTests(ITestOutputHelper output) : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _http = null!;
    private FakeLlm _llm = null!;
    private FakeTime _clock = null!;

    // 假理解模型：依問題給不同的 JSON；假回答模型：照抄第一段的段落標示
    private static string Router(string user)
    {
        if (user.Contains("irjshopsf"))
            return """{"intent":"guide","reply":"我看不太懂這句話，可以問我學分、選課或畢業門檻的規定。"}""";
        return """{"intent":"query","standaloneQuestion":"","queries":[],"department":null,"admissionYear":null,"clarify":null,"reply":null}""";
    }

    private static string? Answer(string user) => ChatQuestionBank.CiteEverything(user);

    public async Task InitializeAsync()
    {
        _llm = new FakeLlm(Answer, router: Router);
        _clock = new FakeTime(DateTimeOffset.Parse("2026-12-02T00:00:00Z"));

        var b = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory, EnvironmentName = "Testing" });
        b.WebHost.UseTestServer();
        b.Services.AddControllers(o => o.Filters.Add<ApiExceptionFilter>())
            .AddApplicationPart(typeof(ChatController).Assembly)
            .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
                new BadRequestObjectResult(new ApiError(Msg.T("資料格式不正確", "The request data is not in the correct format."))));
        b.Services.AddSingleton<IKnowledgeIndexProvider>(new StaticKnowledgeIndexProvider(ChatFixtures.FullIndex));
        b.Services.AddSingleton<ILlmClient>(_llm);
        b.Services.AddSingleton(new ChatRateLimiter(_clock));
        b.Services.AddSingleton(ChatFixtures.Aliases);
        b.Services.AddSingleton(Options.Create(new LlmOptions { Model = "gpt-6-sol", RouterModel = "gpt-oss-120b" }));
        b.Services.AddScoped<ChatService>();

        _app = b.Build();
        _app.UseRequestLocalization(Msg.RequestLocalizationOptions());
        _app.MapControllers();
        await _app.StartAsync();
        _http = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _app.DisposeAsync();
    }

    private sealed record Sse(string Event, JsonElement Data);

    private static List<Sse> Parse(string body)
    {
        var events = new List<Sse>();
        foreach (var block in body.Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n');
            var name = lines.Single(l => l.StartsWith("event: ")).Substring(7);
            var data = string.Concat(lines.Where(l => l.StartsWith("data: ")).Select(l => l.Substring(6)));
            events.Add(new Sse(name, JsonDocument.Parse(data).RootElement.Clone()));
        }
        return events;
    }

    private async Task<(HttpResponseMessage Resp, List<Sse> Events, string Raw)> Post(object body, string? lang = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/chat") { Content = JsonContent.Create(body) };
        if (lang is not null) req.Headers.AcceptLanguage.ParseAdd(lang);
        var resp = await _http.SendAsync(req);
        var raw = await resp.Content.ReadAsStringAsync();
        output.WriteLine($"{(int)resp.StatusCode} {resp.Content.Headers.ContentType}\n{raw}");
        return (resp, resp.IsSuccessStatusCode ? Parse(raw) : [], raw);
    }

    private static string[] Names(List<Sse> events) => events.Select(e => e.Event).ToArray();

    [Fact]
    public async Task T3_6_情境1_法規問題_三個階段事件加result()
    {
        var (resp, events, raw) = await Post(new { question = "一般學生每學期最多要修幾學分？" });

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("text/event-stream", resp.Content.Headers.ContentType!.MediaType);
        Assert.Equal("no-cache", resp.Headers.CacheControl!.ToString());
        Assert.Equal(["stage", "stage", "stage", "result"], Names(events));
        Assert.Equal(["understanding", "searching", "answering"], events.Take(3).Select(e => e.Data.GetProperty("stage").GetString()));

        var r = events[3].Data;
        Assert.Equal("answer", r.GetProperty("kind").GetString());
        Assert.Equal("llm", r.GetProperty("mode").GetString());
        Assert.Equal(JsonValueKind.Null, r.GetProperty("fallbackReason").ValueKind);
        Assert.Equal(JsonValueKind.Null, r.GetProperty("clarify").ValueKind);
        Assert.Equal(JsonValueKind.Null, r.GetProperty("redirectTo").ValueKind);
        Assert.Contains("[1]", r.GetProperty("answer").GetString());   // 編號已換成 [n]
        Assert.Contains(r.GetProperty("citations").EnumerateArray(), c => c.GetProperty("cite").GetString() == "長庚大學學則 第13條");
        Assert.Equal("僅供參考，正式規定以教務處公告為準", r.GetProperty("disclaimer").GetString());

        var c0 = r.GetProperty("citations")[0];
        Assert.Equal(["articleId", "cite", "excerpt", "sourceType", "sourceUrl"], c0.EnumerateObject().Select(p => p.Name));
        Assert.Equal("0600090-13", c0.GetProperty("articleId").GetString());
        Assert.Equal("regulation", c0.GetProperty("sourceType").GetString());
        Assert.Equal(JsonValueKind.Null, c0.GetProperty("sourceUrl").ValueKind);

        var sources = r.GetProperty("sources").EnumerateArray().ToList();
        Assert.Equal(4, sources.Count);
        Assert.All(sources, s => Assert.Equal(["name", "date", "type"], s.EnumerateObject().Select(p => p.Name)));
        Assert.Contains(sources, s => s.GetProperty("name").GetString() == "長庚大學英文畢業門檻實施辦法" && s.GetProperty("date").GetString() == "2025-02-27");
        Assert.Equal(["kind", "answer", "mode", "fallbackReason", "citations", "clarify", "redirectTo", "disclaimer", "sources"], r.EnumerateObject().Select(p => p.Name));
        Assert.EndsWith("\n\n", raw);
    }

    [Fact]
    public async Task T3_6_情境2_系所問題_請求帶department與admissionYear_科目表出處與sources()
    {
        var (_, events, _) = await Post(new { question = "系選修要修幾學分？", department = "資訊管理學系", admissionYear = 114 });
        Assert.Equal(["stage", "stage", "stage", "result"], Names(events));
        var r = events[^1].Data;
        Assert.Equal("answer", r.GetProperty("kind").GetString());
        var first = r.GetProperty("citations")[0];
        Assert.Equal("資訊管理學系 114 學年度入學科目表：系選修", first.GetProperty("cite").GetString());
        Assert.Equal("curriculum", first.GetProperty("sourceType").GetString());
        Assert.Contains(r.GetProperty("sources").EnumerateArray(), s => s.GetProperty("type").GetString() == "curriculum"
            && s.GetProperty("name").GetString() == "資訊管理學系 114 學年度入學科目表");
        Assert.Equal(5, r.GetProperty("sources").GetArrayLength());
        // 回答與出處一致
        Assert.Contains("[1]", r.GetProperty("answer").GetString());
        Assert.Contains(r.GetProperty("citations").EnumerateArray(), c => c.GetProperty("cite").GetString() == "資訊管理學系 114 學年度入學科目表：系選修");
    }

    [Fact]
    public async Task T3_6_情境3_需要反問_clarify物件_程式反問不進入answering階段()
    {
        var (_, events, _) = await Post(new { question = "系選修要修幾學分？" });
        Assert.Equal(["stage", "stage", "result"], Names(events));
        Assert.Equal("searching", events[1].Data.GetProperty("stage").GetString());
        var r = events[2].Data;
        Assert.Equal("clarify", r.GetProperty("kind").GetString());
        var c = r.GetProperty("clarify");
        Assert.Equal(["question", "need", "options"], c.EnumerateObject().Select(p => p.Name));
        Assert.Equal("department", c.GetProperty("need").GetString());
        Assert.Equal(22, c.GetProperty("options").GetArrayLength());
        Assert.Equal(c.GetProperty("question").GetString(), r.GetProperty("answer").GetString());
        Assert.Equal(0, r.GetProperty("citations").GetArrayLength());

        // 追問：把選項當成下一則訊息，並帶 history
        var (_, events2, _) = await Post(new
        {
            question = "資管系",
            history = new[] { new { role = "user", text = "系選修要修幾學分？" }, new { role = "assistant", text = c.GetProperty("question").GetString() } },
        });
        var r2 = events2[^1].Data;
        Assert.Equal("answer", r2.GetProperty("kind").GetString());
        Assert.StartsWith("資訊管理學系", r2.GetProperty("citations")[0].GetProperty("cite").GetString());
    }

    [Fact]
    public async Task T3_6_情境4_亂碼_理解模型判斷為引導_guide沒有出處()
    {
        var (_, events, _) = await Post(new { question = "irjshopsf" });
        Assert.Equal(["stage", "result"], Names(events));
        Assert.Equal("understanding", events[0].Data.GetProperty("stage").GetString());
        var r = events[1].Data;
        Assert.Equal("guide", r.GetProperty("kind").GetString());
        Assert.Equal("llm", r.GetProperty("mode").GetString());
        Assert.Equal(0, r.GetProperty("citations").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, r.GetProperty("clarify").ValueKind);
        Assert.Contains("看不太懂", r.GetProperty("answer").GetString());
    }

    [Fact]
    public async Task T3_6_情境5_限流_串流開始前回429_統一錯誤格式_不送任何事件()
    {
        for (var i = 0; i < ChatRateLimiter.PerMinute; i++) await Post(new { question = "每學期最多修幾學分？" });
        var (resp, events, raw) = await Post(new { question = "每學期最多修幾學分？" });
        Assert.Equal((HttpStatusCode)429, resp.StatusCode);
        Assert.Equal("application/json", resp.Content.Headers.ContentType!.MediaType);
        Assert.Empty(events);
        using var doc = JsonDocument.Parse(raw);
        Assert.Equal("發問太頻繁，請稍後再試", doc.RootElement.GetProperty("message").GetString());
        Assert.Equal("rate_limited", doc.RootElement.GetProperty("code").GetString());

        var (enResp, _, enRaw) = await Post(new { question = "每學期最多修幾學分？" }, "en");
        Assert.Equal((HttpStatusCode)429, enResp.StatusCode);
        Assert.Equal("Too many questions. Please try again later.", JsonDocument.Parse(enRaw).RootElement.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task T3_6_空白問題_400_errors_question(string q)
    {
        var (resp, events, raw) = await Post(new { question = q });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(events);
        Assert.True(JsonDocument.Parse(raw).RootElement.GetProperty("errors").TryGetProperty("question", out _));
    }

    [Fact]
    public async Task T3_6_超過300字_400_剛好300字可以()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new { question = new string('學', 301) })).Resp.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(new { question = new string('學', 300) })).Resp.StatusCode);
    }

    [Fact]
    public async Task T3_6_history最多6則_各截300字_只送文字給LLM()
    {
        var history = Enumerable.Range(1, 9).Select(i => new { role = i % 2 == 1 ? "user" : "assistant", text = $"第{i}則" + new string('字', 400) }).ToArray();
        await Post(new { question = "每學期最多修幾學分？", history });
        var lines = _llm.RouterUser!.Split('\n').Where(l => l.StartsWith("學生：") || l.StartsWith("助理：")).ToList();
        Assert.Equal(6, lines.Count);
        Assert.StartsWith("助理：第4則", lines[0]);
        Assert.All(lines, l => Assert.True(l.TrimEnd('\r').Length <= 3 + 300));
    }

    [Fact]
    public async Task T3_6_沒有LLM時只有searching階段_摘錄模式加fallbackReason()
    {
        // 不經假 LLM：直接用 NullLlmClient 的服務
        var chat = ChatFixtures.FullService();
        var stages = new List<string>();
        var r = await chat.AskAsync(new ChatRequest("每學期最多修幾學分？"), "9.9.9.9", s => { stages.Add(s); return Task.CompletedTask; });
        Assert.Equal(["searching"], stages);
        Assert.Equal("extract", r.Mode);
        Assert.Equal("not_configured", r.FallbackReason);
    }

    [Fact]
    public async Task T3_6_英文請求_反問與引導文字是英文()
    {
        var (_, events, _) = await Post(new { question = "他系選修最多承認幾學分？" }, "en");
        var r = events[^1].Data;
        Assert.Equal("clarify", r.GetProperty("kind").GetString());
        Assert.StartsWith("Which department", r.GetProperty("answer").GetString());
        Assert.Contains(r.GetProperty("clarify").GetProperty("options").EnumerateArray().Select(o => o.GetString()), o => o == "Department of Information Management");
        Assert.Contains("official rules", r.GetProperty("disclaimer").GetString());
    }
}
