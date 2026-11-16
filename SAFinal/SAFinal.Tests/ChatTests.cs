using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Chat;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>FR-09、BR-06、QR-04：T-14、T-15、限流、條號驗證、題庫。</summary>
public class ChatTests
{
    private const string Ip = "10.0.0.1";

    #region T-14、T-15

    [Fact]
    public async Task T14_每學期最少最多學分_有出處_學則排在選課辦法前面()
    {
        var r = await ChatFixtures.Service().AskAsync("一般學生每學期最少要修幾學分？最多呢？", Ip);

        Assert.Equal(ChatKinds.Answer, r.Kind);
        Assert.Equal(ChatModes.Extract, r.Mode);
        var ids = r.Citations.Select(c => c.ArticleId).ToList();
        Assert.True(ids.Contains("0600090-13") || ids.Contains("0600027-09"));
        Assert.Contains("0600090-13", ids);
        Assert.Contains("0600027-09", ids);
        Assert.True(ids.IndexOf("0600090-13") < ids.IndexOf("0600027-09"), "學則要排在選課辦法前面（BR-06③）");
        Assert.Contains("長庚大學學則 第13條", r.Citations.Select(c => c.Cite));

        // 答案含最少 12（最高年級 9）、最多 25 的原文，且為摘錄不是編的
        Assert.Contains("十二學分", r.Answer);
        Assert.Contains("二十五學分", r.Answer);
        Assert.Equal(ChatService.Disclaimer, r.Disclaimer);
        Assert.Equal(3, r.Regulations.Count);
        Assert.Contains(r.Regulations, x => x.Name == "長庚大學學則" && x.Amended == "2025-03-13");
        Assert.Contains(r.Regulations, x => x.Name == "長庚大學學生選課實施辦法" && x.Amended == "2026-05-21");
        Assert.Contains(r.Regulations, x => x.Name == "長庚大學學生抵免學分辦法" && x.Amended == "2026-05-21");
    }

    [Fact]
    public async Task T15_1_明天會下雨嗎_查不到()
    {
        var llm = new FakeLlm(_ => "不會被呼叫");
        var r = await ChatFixtures.Service(llm).AskAsync("明天會下雨嗎", Ip);
        Assert.Equal(ChatKinds.NotFound, r.Kind);
        Assert.Contains("教務處註冊組或系辦", r.Answer);
        Assert.Empty(r.Citations);
        Assert.Equal(0, llm.Calls);
    }

    [Fact]
    public async Task T15_2_我還差幾學分才能畢業_導向進度頁()
    {
        var llm = new FakeLlm(_ => "不會被呼叫");
        var r = await ChatFixtures.Service(llm).AskAsync("我還差幾學分才能畢業？", Ip);
        Assert.Equal(ChatKinds.Redirect, r.Kind);
        Assert.Equal("/progress", r.RedirectTo);
        Assert.Empty(r.Citations);
        Assert.Equal(0, llm.Calls);
    }

    [Theory]
    [InlineData("我的學分夠畢業了嗎")]
    [InlineData("我能不能畢業")]
    [InlineData("我目前累積了幾學分")]
    public async Task 個人資料型問題一律導向進度頁(string q) =>
        Assert.Equal(ChatKinds.Redirect, (await ChatFixtures.Service().AskAsync(q, Ip)).Kind);

    [Theory]
    [InlineData("我的學分抵免要怎麼申請？")]
    [InlineData("我可以申請抵免學分嗎？")]
    public async Task 規則型問題不被誤判成個人資料(string q) =>
        Assert.NotEqual(ChatKinds.Redirect, (await ChatFixtures.Service().AskAsync(q, Ip)).Kind);

    [Fact]
    public async Task T15_3_同一來源一分鐘內第21則被限流_且不呼叫LLM()
    {
        var clock = new FakeTime(new DateTimeOffset(2026, 11, 16, 9, 0, 0, TimeSpan.Zero));
        var llm = new FakeLlm(_ => "依規定（長庚大學學則 第13條）。");
        var chat = ChatFixtures.Service(llm, new ChatRateLimiter(clock), clock);

        for (var i = 0; i < 20; i++)
        {
            await chat.AskAsync("每學期最少要修幾學分？", Ip);
            clock.Advance(TimeSpan.FromSeconds(1));
        }
        var callsBefore = llm.Calls;
        Assert.Equal(20, callsBefore);

        var ex = await Assert.ThrowsAsync<ServiceException>(() => chat.AskAsync("每學期最少要修幾學分？", Ip));
        Assert.Equal(429, ex.Status);
        Assert.Equal("發問太頻繁，請稍後再試", ex.Message);
        Assert.Equal(callsBefore, llm.Calls);

        // 另一個來源不受影響
        await chat.AskAsync("每學期最少要修幾學分？", "10.0.0.2");

        // 一分鐘後恢復
        clock.Advance(TimeSpan.FromSeconds(61));
        await chat.AskAsync("每學期最少要修幾學分？", Ip);
    }

    [Fact]
    public async Task 被限流的請求不檢索_連不相關的問題也一樣是429()
    {
        var clock = new FakeTime(DateTimeOffset.UnixEpoch);
        var limiter = new ChatRateLimiter(clock);
        for (var i = 0; i < ChatRateLimiter.PerMinute; i++) Assert.True(limiter.TryAcquire(Ip));
        var chat = ChatFixtures.Service(limiter: limiter, clock: clock);
        var ex = await Assert.ThrowsAsync<ServiceException>(() => chat.AskAsync("明天會下雨嗎", Ip));
        Assert.Equal(429, ex.Status);
    }

    #endregion

    #region 限流器

    [Fact]
    public void 每天最多100則_被拒絕的不計次()
    {
        var clock = new FakeTime(DateTimeOffset.UnixEpoch);
        var limiter = new ChatRateLimiter(clock);
        var ok = 0;
        // 每 5 分鐘 10 則，避開每分鐘上限
        for (var round = 0; round < 15; round++)
        {
            for (var i = 0; i < 10; i++) if (limiter.TryAcquire(Ip)) ok++;
            clock.Advance(TimeSpan.FromMinutes(5));
        }
        Assert.Equal(100, ok);
        Assert.False(limiter.TryAcquire(Ip));

        // 24 小時後最早的紀錄過期，又可以發問
        clock.Advance(TimeSpan.FromDays(1));
        Assert.True(limiter.TryAcquire(Ip));
    }

    #endregion

    #region 輸入驗證

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task 空白問題回400(string? q)
    {
        var ex = await Assert.ThrowsAsync<ServiceException>(() => ChatFixtures.Service().AskAsync(q, Ip));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public async Task 超過300字回400_剛好300字可以()
    {
        var chat = ChatFixtures.Service();
        var ex = await Assert.ThrowsAsync<ServiceException>(() => chat.AskAsync(new string('學', 301), Ip));
        Assert.Equal(400, ex.Status);
        await chat.AskAsync(new string('學', 300), Ip);
    }

    #endregion

    #region LLM 與條號驗證（QR-04）

    [Fact]
    public async Task LLM回答只引用檢索結果內的條號_採用LLM回答()
    {
        var llm = new FakeLlm(_ => "每學期最少 12 學分（長庚大學學則 第13條）、最多 25 學分（學生選課實施辦法 第9條）。");
        var r = await ChatFixtures.Service(llm).AskAsync("每學期最少要修幾學分？", Ip);
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Contains("第13條", r.Answer);
        Assert.Equal(1, llm.Calls);
        // 送給 LLM 的只有條文與問題
        Assert.Contains("【條文】", llm.LastUser);
        Assert.Contains("長庚大學學則 第13條", llm.LastUser);
    }

    [Theory]
    [InlineData("依學則第99條規定，每學期至少 12 學分。")]           // 不存在的條號
    [InlineData("每學期至少 12 學分（長庚大學學則 第58條）。")]       // 存在，但不在本次檢索結果內
    [InlineData("每學期至少 12 學分（長庚大學學生抵免學分辦法 第13條）。")] // 條號存在於別的法規，與法規名稱對不上
    [InlineData("每學期至少 12 學分。")]                              // 沒有任何出處
    public async Task LLM引用檢索結果以外的條號_退回摘錄模式(string llmAnswer)
    {
        var llm = new FakeLlm(_ => llmAnswer);
        var r = await ChatFixtures.Service(llm).AskAsync("每學期最少要修幾學分？", Ip);
        Assert.Equal(1, llm.Calls);
        Assert.Equal(ChatKinds.Answer, r.Kind);
        Assert.Equal(ChatModes.Extract, r.Mode);
        Assert.DoesNotContain("第99條", r.Answer);
        Assert.Contains("十二學分", r.Answer);
        Assert.Contains(r.Citations, c => c.ArticleId == "0600090-13");
    }

    [Fact]
    public async Task LLM失敗時退回摘錄模式_使用者看不到錯誤()
    {
        var llm = new FakeLlm(_ => null);
        var r = await ChatFixtures.Service(llm).AskAsync("每學期最少要修幾學分？", Ip);
        Assert.Equal(ChatModes.Extract, r.Mode);
        Assert.Equal(ChatKinds.Answer, r.Kind);
    }

    [Fact]
    public async Task 沒有設定金鑰時走摘錄模式()
    {
        var r = await ChatFixtures.Service(new NullLlmClient()).AskAsync("每學期最少要修幾學分？", Ip);
        Assert.Equal(ChatModes.Extract, r.Mode);
    }

    [Fact]
    public async Task 摘錄的內容是條文原文_引導語加一到兩條重點()
    {
        var r = await ChatFixtures.Service().AskAsync("每學期最少要修幾學分？", Ip);
        var articles = ChatFixtures.Index.Articles.ToDictionary(a => a.Id);

        Assert.StartsWith("以下是法規中與您的問題最相關的條文", r.Answer);
        Assert.InRange(r.Answer.Split("【").Length - 1, 1, 2);
        Assert.All(r.Citations, c =>
        {
            Assert.True(c.Excerpt.Length <= 401);
            Assert.StartsWith(c.Excerpt.TrimEnd('…')[..10], articles[c.ArticleId].Text.Replace("\r", ""));
        });
        // 摘錄段落的每一行都能在原條文中找到
        foreach (var line in r.Answer.Split('\n').Where(l => l.Length > 0 && !l.StartsWith("【") && !l.StartsWith("以下是")))
            Assert.Contains(r.Citations, c => articles[c.ArticleId].Text.Contains(line.TrimEnd('…')));
    }

    [Theory]
    [InlineData("十三", 13)]
    [InlineData("九", 9)]
    [InlineData("十", 10)]
    [InlineData("二十五", 25)]
    [InlineData("一百零二", 102)]
    [InlineData("47", 47)]
    [InlineData("４７", 47)]
    public void 條號解析(string s, int expected) => Assert.Equal(expected, ChatService.ParseNumber(s));

    #endregion

    #region AnthropicLlmClient

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return respond(request);
        }
    }

    private static AnthropicLlmClient Client(StubHandler h, string? key = "test-key") =>
        new(new HttpClient(h), Options.Create(new LlmOptions { ApiKey = key }), NullLogger<AnthropicLlmClient>.Instance);

    private static HttpResponseMessage Json(string json, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task 請求格式_標頭與內容_且不傳temperature()
    {
        var h = new StubHandler(_ => Json("""{"content":[{"type":"text","text":" 答案 "}],"stop_reason":"end_turn"}"""));
        var text = await Client(h).CompleteAsync("系統提示", "使用者內容");

        Assert.Equal("答案", text);
        Assert.Equal("https://api.anthropic.com/v1/messages", h.Request!.RequestUri!.ToString());
        Assert.Equal("test-key", h.Request.Headers.GetValues("x-api-key").Single());
        Assert.Equal("2023-06-01", h.Request.Headers.GetValues("anthropic-version").Single());
        Assert.StartsWith("application/json", h.Request.Content!.Headers.ContentType!.MediaType);

        using var doc = JsonDocument.Parse(h.Body!);
        var root = doc.RootElement;
        Assert.Equal("claude-haiku-5-5", root.GetProperty("model").GetString());
        Assert.Equal(800, root.GetProperty("max_tokens").GetInt32());
        Assert.Equal("系統提示", root.GetProperty("system").GetString());
        var m = root.GetProperty("messages")[0];
        Assert.Equal("user", m.GetProperty("role").GetString());
        Assert.Equal("使用者內容", m.GetProperty("content").GetString());
        Assert.False(root.TryGetProperty("temperature", out _));
    }

    [Fact]
    public async Task 回應先有thinking區塊時仍取得text()
    {
        var h = new StubHandler(_ => Json("""{"content":[{"type":"thinking","thinking":""},{"type":"text","text":"內容"}]}"""));
        Assert.Equal("內容", await Client(h).CompleteAsync("s", "u"));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task 非2xx回null(HttpStatusCode code) =>
        Assert.Null(await Client(new StubHandler(_ => Json("""{"error":{}}""", code))).CompleteAsync("s", "u"));

    [Fact]
    public async Task 逾時或連線失敗回null()
    {
        Assert.Null(await Client(new StubHandler(_ => throw new TaskCanceledException())).CompleteAsync("s", "u"));
        Assert.Null(await Client(new StubHandler(_ => throw new HttpRequestException("down"))).CompleteAsync("s", "u"));
    }

    [Fact]
    public async Task 拒絕回答或空內容回null()
    {
        Assert.Null(await Client(new StubHandler(_ => Json("""{"content":[],"stop_reason":"refusal"}"""))).CompleteAsync("s", "u"));
        Assert.Null(await Client(new StubHandler(_ => Json("""{"content":[{"type":"text","text":"  "}]}"""))).CompleteAsync("s", "u"));
    }

    [Fact]
    public async Task 沒有金鑰不送出請求()
    {
        var h = new StubHandler(_ => Json("{}"));
        var c = Client(h, key: null);
        Assert.False(c.IsConfigured);
        Assert.Null(await c.CompleteAsync("s", "u"));
        Assert.Null(h.Request);
    }

    #endregion

    #region OpenAiCompatibleLlmClient

    private static OpenAiCompatibleLlmClient OpenAi(StubHandler h, Action<LlmOptions>? edit = null)
    {
        var o = new LlmOptions { ApiKey = "test-key", BaseUrl = "https://ai.example.edu/v1/", Model = "gpt-6-luna" };
        edit?.Invoke(o);
        return new(new HttpClient(h), Options.Create(o), NullLogger<OpenAiCompatibleLlmClient>.Instance);
    }

    private const string OpenAiOk = """{"choices":[{"index":0,"message":{"role":"assistant","content":" 答案 "},"finish_reason":"stop"}]}""";

    [Fact]
    public async Task OpenAI相容_請求網址標頭與內容()
    {
        var h = new StubHandler(_ => Json(OpenAiOk));
        var text = await OpenAi(h).CompleteAsync("系統提示", "使用者內容");

        Assert.Equal("答案", text);
        Assert.Equal("https://ai.example.edu/v1/chat/completions", h.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer", h.Request.Headers.Authorization!.Scheme);
        Assert.Equal("test-key", h.Request.Headers.Authorization.Parameter);

        using var doc = JsonDocument.Parse(h.Body!);
        var root = doc.RootElement;
        Assert.Equal("gpt-6-luna", root.GetProperty("model").GetString());
        Assert.Equal(800, root.GetProperty("max_completion_tokens").GetInt32());
        Assert.False(root.TryGetProperty("max_tokens", out _));
        Assert.False(root.TryGetProperty("temperature", out _));
        var msgs = root.GetProperty("messages");
        Assert.Equal("system", msgs[0].GetProperty("role").GetString());
        Assert.Equal("系統提示", msgs[0].GetProperty("content").GetString());
        Assert.Equal("user", msgs[1].GetProperty("role").GetString());
        Assert.Equal("使用者內容", msgs[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task OpenAI相容_可設定溫度與長度參數名稱()
    {
        var h = new StubHandler(_ => Json(OpenAiOk));
        await OpenAi(h, o => { o.Temperature = 0; o.MaxTokensParameter = "max_tokens"; o.MaxTokens = 500; }).CompleteAsync("s", "u");

        using var doc = JsonDocument.Parse(h.Body!);
        Assert.Equal(0, doc.RootElement.GetProperty("temperature").GetDouble());
        Assert.Equal(500, doc.RootElement.GetProperty("max_tokens").GetInt32());
        Assert.False(doc.RootElement.TryGetProperty("max_completion_tokens", out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task OpenAI相容_非2xx回null(HttpStatusCode code) =>
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"error":{"message":"bad model"}}""", code))).CompleteAsync("s", "u"));

    [Fact]
    public async Task OpenAI相容_逾時連線失敗或JSON錯誤回null()
    {
        Assert.Null(await OpenAi(new StubHandler(_ => throw new TaskCanceledException())).CompleteAsync("s", "u"));
        Assert.Null(await OpenAi(new StubHandler(_ => throw new HttpRequestException("down"))).CompleteAsync("s", "u"));
        Assert.Null(await OpenAi(new StubHandler(_ => Json("不是 JSON"))).CompleteAsync("s", "u"));
    }

    [Fact]
    public async Task OpenAI相容_內容過濾或空內容回null()
    {
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[{"message":{"content":"x"},"finish_reason":"content_filter"}]}"""))).CompleteAsync("s", "u"));
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[{"message":{"content":"  "},"finish_reason":"stop"}]}"""))).CompleteAsync("s", "u"));
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[{"message":{"content":null},"finish_reason":"stop"}]}"""))).CompleteAsync("s", "u"));
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[]}"""))).CompleteAsync("s", "u"));
    }

    [Fact]
    public async Task OpenAI相容_缺金鑰或模型時不算設定完成且不送出()
    {
        var h = new StubHandler(_ => Json(OpenAiOk));
        var noModel = OpenAi(h, o => o.Model = null);
        Assert.False(noModel.IsConfigured);
        Assert.Null(await noModel.CompleteAsync("s", "u"));
        Assert.False(OpenAi(h, o => o.ApiKey = " ").IsConfigured);
        Assert.Null(h.Request);
        Assert.True(OpenAi(h).IsConfigured);
    }

    [Fact]
    public void 選用供應商_設定完整時用LLM且紀錄不含金鑰()
    {
        var s = LlmSelection.From(new LlmOptions { ApiKey = "secret-123", Model = "gpt-6-luna", BaseUrl = "https://ai.example.edu/v1" });
        Assert.Equal(LlmOptions.OpenAi, s.Provider);
        Assert.Contains("gpt-6-luna", s.Summary);
        Assert.Contains("ai.example.edu", s.Summary);
        Assert.DoesNotContain("secret-123", s.Summary);

        var a = LlmSelection.From(new LlmOptions { Provider = "Anthropic", ApiKey = "k" });
        Assert.Equal(LlmOptions.Anthropic, a.Provider);
        Assert.Contains(AnthropicLlmClient.DefaultModel, a.Summary);
    }

    [Theory]
    [InlineData("openai", null, "gpt-6-luna", "https://ai.example.edu/v1", "ApiKey")]
    [InlineData("openai", "k", null, "https://ai.example.edu/v1", "Model")]
    [InlineData("openai", "k", "gpt-6-luna", "不是網址", "BaseUrl")]
    [InlineData("gemini", "k", "m", "https://ai.example.edu/v1", "不支援")]
    public void 選用供應商_設定不完整時摘錄模式並說明原因(string provider, string? key, string? model, string baseUrl, string reason)
    {
        var s = LlmSelection.From(new LlmOptions { Provider = provider, ApiKey = key, Model = model, BaseUrl = baseUrl });
        Assert.False(s.UsesLlm);
        Assert.Contains("摘錄模式", s.Summary);
        Assert.Contains(reason, s.Summary);
    }

    #endregion

    // 問題裡有學分、成績等字眼，但三份法規沒有規定：分數偏低 → 查不到（探測題，不在 30 題題庫內）
    [Theory]
    [InlineData("學分費可以分期付款嗎")]
    [InlineData("一學分的學分費是多少錢？")]
    public async Task 有關鍵字但法規沒規定且相關度偏低_查不到(string q) =>
        Assert.Equal(ChatKinds.NotFound, (await ChatFixtures.Service().AskAsync(q, Ip)).Kind);

    #region 題庫（QR-04）

    private sealed record Question(string Id, string Question1, string Kind, string[]? ExpectedIds);

    private static List<Question> LoadBank()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "chat-question-bank.json")));
        return doc.RootElement.GetProperty("questions").EnumerateArray().Select(q => new Question(
            q.GetProperty("id").GetString()!, q.GetProperty("question").GetString()!, q.GetProperty("kind").GetString()!,
            q.TryGetProperty("expectedIds", out var ids) ? ids.EnumerateArray().Select(x => x.GetString()!).ToArray() : null)).ToList();
    }

    [Fact]
    public void 題庫共30題_20題有答案_10題無關或法規沒有規定_且期望條文都存在()
    {
        var bank = LoadBank();
        Assert.Equal(30, bank.Count);
        Assert.Equal(20, bank.Count(q => q.Kind == "answer"));
        Assert.Equal(10, bank.Count(q => q.Kind != "answer"));
        var ids = ChatFixtures.Index.Articles.Select(a => a.Id).ToHashSet();
        Assert.Equal(89, ids.Count);
        Assert.All(bank.Where(q => q.Kind == "answer"), q => Assert.All(q.ExpectedIds!, id => Assert.Contains(id, ids)));
    }

    [Fact]
    public async Task 題庫30題_摘錄模式_不呼叫LLM()
    {
        var bank = LoadBank();
        var failures = new List<string>();
        var llm = new FakeLlm(_ => throw new InvalidOperationException("題庫測試不得呼叫 LLM"), configured: false);
        var clock = new FakeTime(DateTimeOffset.UnixEpoch);
        var chat = ChatFixtures.Service(llm, new ChatRateLimiter(clock), clock);

        foreach (var q in bank)
        {
            clock.Advance(TimeSpan.FromMinutes(2)); // 避開限流
            var r = await chat.AskAsync(q.Question1, Ip);
            var got = string.Join(",", r.Citations.Select(c => c.ArticleId));
            if (q.Kind == "answer")
            {
                var missing = q.ExpectedIds!.Where(id => !r.Citations.Any(c => c.ArticleId == id)).ToList();
                if (r.Kind != ChatKinds.Answer || missing.Count > 0)
                    failures.Add($"{q.Id} 「{q.Question1}」期望 {string.Join(",", q.ExpectedIds!)}，實際 kind={r.Kind} citations=[{got}]");
            }
            else if (r.Kind is not (ChatKinds.NotFound or ChatKinds.Redirect))
            {
                failures.Add($"{q.Id} 「{q.Question1}」應為 not_found／redirect，實際 kind={r.Kind} citations=[{got}]");
            }
            else
            {
                Assert.Empty(r.Citations);
            }
        }

        Assert.True(failures.Count == 0, $"題庫 {30 - failures.Count}／30 通過，未通過：\n" + string.Join("\n", failures));
        Assert.Equal(0, llm.Calls);
    }

    #endregion
}
