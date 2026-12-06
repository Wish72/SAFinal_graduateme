using System.Text.RegularExpressions;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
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
        Assert.Equal(4, r.Sources.Count);
        Assert.Contains(r.Sources, x => x.Type == "regulation" && x.Name == "長庚大學英文畢業門檻實施辦法" && x.Date == "2025-02-27");
        Assert.Contains(r.Sources, x => x.Type == "regulation" && x.Name == "長庚大學學則" && x.Date == "2025-03-13");
        Assert.Contains(r.Sources, x => x.Type == "regulation" && x.Name == "長庚大學學生選課實施辦法" && x.Date == "2026-05-21");
        Assert.Contains(r.Sources, x => x.Type == "regulation" && x.Name == "長庚大學學生抵免學分辦法" && x.Date == "2026-05-21");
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
        var llm = new FakeLlm(_ => "依規定 [S1]。");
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
    public async Task LLM回答只引用檢索結果內的編號_採用LLM回答_編號換成n且出處依序()
    {
        var llm = new FakeLlm(_ => "每學期最少 12 學分 [S2]、最多 25 學分 [S1]，再提一次 [S2]。");
        var r = await ChatFixtures.Service(llm).AskAsync("每學期最少要修幾學分？", Ip);
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Equal("每學期最少 12 學分[1]、最多 25 學分[2]，再提一次[1]。", r.Answer);
        Assert.Equal(1, llm.Calls);
        // citations[] 與 [n] 同順序、只含被引用的段落，名稱取自段落的 Cite
        Assert.Equal(2, r.Citations.Count);
        var s1 = Regex.Match(llm.LastUser!, @"^\[S1\] (.+?)?$", RegexOptions.Multiline).Groups[1].Value;
        var s2 = Regex.Match(llm.LastUser!, @"^\[S2\] (.+?)?$", RegexOptions.Multiline).Groups[1].Value;
        Assert.Equal(s2, r.Citations[0].Cite);
        Assert.Equal(s1, r.Citations[1].Cite);
        Assert.Contains("【資料】", llm.LastUser);
    }

    [Theory]
    [InlineData("每學期至少 12 學分 [S99]。", "S99")]                   // 編號不存在（兩次都一樣）
    [InlineData("每學期至少 12 學分（長庚大學學則 第13條）。", "沒有標示")]   // 只寫出處名稱、沒有編號
    [InlineData("每學期至少 12 學分。", "沒有標示")]                      // 沒有任何出處
    public async Task LLM編號不存在或沒有編號_重試仍失敗_退回摘錄模式(string llmAnswer, string reason)
    {
        var llm = new FakeLlm(_ => llmAnswer);
        var r = await ChatFixtures.Service(llm).AskAsync("每學期最少要修幾學分？", Ip);
        Assert.Equal(2, llm.Calls);   // 重寫一次
        Assert.Contains(reason, llm.LastUser);   // 重試時附上不合格原因
        Assert.Equal(ChatKinds.Answer, r.Kind);
        Assert.Equal(ChatModes.Extract, r.Mode);
        Assert.Equal(FallbackReasons.CitationMismatch, r.FallbackReason);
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
        var articles = ChatFixtures.Index.Chunks.ToDictionary(a => a.Id);

        Assert.StartsWith("我找到以下相關規定，但沒辦法自動整理成答案", r.Answer);
        Assert.InRange(r.Answer.Split("【").Length - 1, 1, 2);
        Assert.All(r.Citations, c =>
        {
            Assert.True(c.Excerpt.Length <= 401);
            Assert.StartsWith(c.Excerpt.TrimEnd('…')[..10], articles[c.ArticleId].Text.Replace("\r", ""));
        });
        // 摘錄段落的每一行都能在原條文中找到
        foreach (var line in r.Answer.Split('\n').Where(l => l.Length > 0 && !l.StartsWith("【") && !l.StartsWith("我找到以下")))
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
        var text = await Client(h).CompleteAsync("系統提示", "使用者內容").Text();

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
        Assert.Equal("內容", await Client(h).CompleteAsync("s", "u").Text());
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task 非2xx回null(HttpStatusCode code) =>
        Assert.Null(await Client(new StubHandler(_ => Json("""{"error":{}}""", code))).CompleteAsync("s", "u").Text());

    [Fact]
    public async Task 逾時或連線失敗回null()
    {
        Assert.Null(await Client(new StubHandler(_ => throw new TaskCanceledException())).CompleteAsync("s", "u").Text());
        Assert.Null(await Client(new StubHandler(_ => throw new HttpRequestException("down"))).CompleteAsync("s", "u").Text());
    }

    [Fact]
    public async Task 拒絕回答或空內容回null()
    {
        Assert.Null(await Client(new StubHandler(_ => Json("""{"content":[],"stop_reason":"refusal"}"""))).CompleteAsync("s", "u").Text());
        Assert.Null(await Client(new StubHandler(_ => Json("""{"content":[{"type":"text","text":"  "}]}"""))).CompleteAsync("s", "u").Text());
    }

    [Fact]
    public async Task 沒有金鑰不送出請求()
    {
        var h = new StubHandler(_ => Json("{}"));
        var c = Client(h, key: null);
        Assert.False(c.IsConfigured);
        Assert.Null(await c.CompleteAsync("s", "u").Text());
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
        var text = await OpenAi(h).CompleteAsync("系統提示", "使用者內容").Text();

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
        await OpenAi(h, o => { o.Temperature = 0; o.MaxTokensParameter = "max_tokens"; o.MaxTokens = 500; }).CompleteAsync("s", "u").Text();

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
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"error":{"message":"bad model"}}""", code))).CompleteAsync("s", "u").Text());

    [Fact]
    public async Task OpenAI相容_逾時連線失敗或JSON錯誤回null()
    {
        Assert.Null(await OpenAi(new StubHandler(_ => throw new TaskCanceledException())).CompleteAsync("s", "u").Text());
        Assert.Null(await OpenAi(new StubHandler(_ => throw new HttpRequestException("down"))).CompleteAsync("s", "u").Text());
        Assert.Null(await OpenAi(new StubHandler(_ => Json("不是 JSON"))).CompleteAsync("s", "u").Text());
    }

    [Fact]
    public async Task OpenAI相容_內容過濾或空內容回null()
    {
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[{"message":{"content":"x"},"finish_reason":"content_filter"}]}"""))).CompleteAsync("s", "u").Text());
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[{"message":{"content":"  "},"finish_reason":"stop"}]}"""))).CompleteAsync("s", "u").Text());
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[{"message":{"content":null},"finish_reason":"stop"}]}"""))).CompleteAsync("s", "u").Text());
        Assert.Null(await OpenAi(new StubHandler(_ => Json("""{"choices":[]}"""))).CompleteAsync("s", "u").Text());
    }

    [Fact]
    public async Task OpenAI相容_缺金鑰或模型時不算設定完成且不送出()
    {
        var h = new StubHandler(_ => Json(OpenAiOk));
        var noModel = OpenAi(h, o => o.Model = null);
        Assert.False(noModel.IsConfigured);
        Assert.Null(await noModel.CompleteAsync("s", "u").Text());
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

    #region 7.1～7.4 回答品質改善（編號出處、重試、推理強度、教練式提示詞）

    private static KnowledgeChunk Chunk(string id, string cite) => new(id, "regulation", cite, "x", "x", [], "n");

    // 7.1：編號驗證
    [Theory]
    [InlineData("最多 25 學分 [S1]。", new[] { 1 })]
    [InlineData("最多 25 學分［S2］。", new[] { 2 })]                      // 全形方括號
    [InlineData("最多 25 學分 [S1][S3]。", new[] { 1, 3 })]               // 合寫
    [InlineData("最多 25 學分 [S1, S3]。", new[] { 1, 3 })]
    [InlineData("最多 25 學分 [S1，S3]。", new[] { 1, 3 })]
    [InlineData("先 [S3] 再 [S1] 又 [S3]。", new[] { 3, 1 })]            // 依首次出現順序、不重複
    [InlineData("依本辦法第九條規定（見附表、科目表）上限 25 學分 [S1]。", new[] { 1 })]   // 正文條號與括號文字不再檢查
    public void CheckCitations_合法編號通過(string answer, int[] order)
    {
        var c = ChatService.CheckCitations(answer, 3);
        Assert.True(c.Ok);
        Assert.Equal(order, c.Order);
    }

    [Fact]
    public void CheckCitations_編號不存在或完全沒有編號_不通過()
    {
        var bad = ChatService.CheckCitations("上限 25 學分 [S7]。", 3);
        Assert.False(bad.Ok);
        Assert.Equal([7], bad.Missing);
        Assert.False(bad.NoMarks);

        var mixed = ChatService.CheckCitations("[S1] 與 [S4]。", 3);
        Assert.False(mixed.Ok);
        Assert.Equal([4], mixed.Missing);

        var none = ChatService.CheckCitations("上限 25 學分（長庚大學學則 第13條）。", 3);
        Assert.False(none.Ok);
        Assert.True(none.NoMarks);

        Assert.False(ChatService.CheckCitations("[S0]", 3).Ok);
        Assert.False(ChatService.CitesOnlyRetrieved("沒有編號", [Chunk("a", "A")]));
        Assert.True(ChatService.CitesOnlyRetrieved("有 [S1]", [Chunk("a", "A")]));
    }

    [Fact]
    public void RenumberCitations_依首次出現順序換成n_合寫拆開()
    {
        var text = "甲 [S3]，乙 ［S1］，丙 [S3, S2]，丁 [S1][S3]。";
        var c = ChatService.CheckCitations(text, 3);
        Assert.Equal([3, 1, 2], c.Order);
        Assert.Equal("甲[1]，乙[2]，丙[1][3]，丁[2][1]。", ChatService.RenumberCitations(text, c.Order));
    }

    [Fact]
    public async Task 正文提到本辦法第九條仍通過_citations只含被引用段落且與n同順序()
    {
        var llm = new FakeLlm(_ => "依本辦法第九條，每學期最多 25 學分 [S2]；最少 12 學分 [S1]。");
        var r = await ChatFixtures.Service(llm).AskAsync("每學期最少要修幾學分？", Ip);
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Equal("依本辦法第九條，每學期最多 25 學分[1]；最少 12 學分[2]。", r.Answer);
        Assert.Equal(2, r.Citations.Count);
        var s2 = Regex.Match(llm.LastUser!, @"^\[S2\] (.+?)\r?$", RegexOptions.Multiline).Groups[1].Value;
        Assert.Equal(s2, r.Citations[0].Cite);
    }

    // 診斷（115-12-02）被退回的原文，改寫為編號格式後的樣本：(模型原文改寫, 當時送出的段落數, 預期的編號順序)
    public static IEnumerable<object[]> DiagnosisSamples()
    {
        yield return ["資管系 112 學年度入學的系選修必須修滿至少 39 學分，其中本系選修需至少 27 學分，他系選修最多可認列 12 學分 [S1]。", 8, new[] { 1 }];
        yield return ["要通過 114 學年度入學的深耕學園，必須總分至少 60 分，且四類都至少參加過 1 次 [S1]。若有其他細節疑問，建議洽詢教務處註冊組或系辦。", 3, new[] { 1 }];
        yield return ["113 學年度入學的深耕學園：公共事務至少 4 小時、服務學習至少 8 小時，藝文合計至少 16 小時 [S1]。", 1, new[] { 1 }];
        yield return ["體育大一、大二共 4 個學期必修，不計入畢業學分（0 學分）。依據：科目表備註：體育大一、大二必修 0 學分 [S1]。", 6, new[] { 1 }];
        yield return ["114 學年度起入學的通識核心至少 9 學分，每個領域至少修一門 [S8]。", 8, new[] { 8 }];
        yield return ["停修請在第 9 至 14 週提出，經課程負責人同意 [S1]。停修後仍須維持最低修習學分，本辦法第九條另有規定 [S1][S3]。", 6, new[] { 1, 3 }];
        yield return ["期中停修請於第九週至第十四週透過校務資訊系統申請 [S1]。", 2, new[] { 1 }];
        yield return ["體育一至二年級必修，三年級以上選修 [S1][S2]；計算最低畢業學分時體育選修不列入 [S1, S2]。", 2, new[] { 1, 2 }];
        yield return ["通識課程入學前修讀及格但已超過十年，無法申請抵免 [S3]。", 5, new[] { 3 }];
    }

    [Theory]
    [MemberData(nameof(DiagnosisSamples))]
    public void 診斷保存的被退回原文改寫為編號格式後_判定通過(string answer, int chunkCount, int[] order)
    {
        var c = ChatService.CheckCitations(answer, chunkCount);
        Assert.True(c.Ok);
        Assert.Equal(order, c.Order);
        Assert.DoesNotContain("[S", ChatService.RenumberCitations(answer, c.Order));
    }

    // 7.2：重試
    private static FakeLlm Sequence(params object[] replies)
    {
        var i = 0;
        return new FakeLlm(_ =>
        {
            var r = replies[Math.Min(i++, replies.Length - 1)];
            return r switch
            {
                Exception ex => throw ex,
                LlmReply lr => lr,
                string s => LlmReply.Success(s),
                _ => LlmReply.Failed,
            };
        }, _ => LlmReply.Failed);
    }

    private static Task<ChatResult> AskRetry(FakeLlm llm, LlmOptions? o = null, ListLogger<ChatService>? log = null) =>
        ChatFixtures.Service(llm, options: o, log: log).AskAsync("每學期最少要修幾學分？", Ip);

    [Fact]
    public async Task 重試_第一次空白第二次正常_採用LLM回答()
    {
        var llm = Sequence("   ", "每學期最少 12 學分 [S1]。");
        var log = new ListLogger<ChatService>();
        var r = await AskRetry(llm, log: log);
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Null(r.FallbackReason);
        Assert.Equal(2, llm.Calls);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("重試第 1 次") && e.Message.Contains("空白"));
    }

    [Fact]
    public async Task 重試_第一次丟例外第二次正常()
    {
        var llm = Sequence(new InvalidOperationException("boom"), "每學期最少 12 學分 [S1]。");
        var r = await AskRetry(llm);
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Equal(2, llm.Calls);
    }

    [Fact]
    public async Task 重試_第一次編號不存在_附上原因請模型重寫_第二次正確()
    {
        var llm = Sequence("每學期最少 12 學分 [S7]。", "每學期最少 12 學分 [S1]。");
        var log = new ListLogger<ChatService>();
        var r = await AskRetry(llm, log: log);
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Null(r.FallbackReason);
        Assert.Equal(2, llm.Calls);
        Assert.Contains("S7", llm.LastUser);                       // 不合格原因：哪個編號不存在
        Assert.Contains("每學期最少 12 學分 [S7]。", llm.LastUser);  // 上一次的回答
        Assert.Contains(log.Entries, e => e.Message.Contains("重試第 1 次") && e.Message.Contains("S7"));
    }

    [Fact]
    public async Task 重試_沒有編號_原因寫沒有標示任何編號()
    {
        var llm = Sequence("每學期最少 12 學分。", "每學期最少 12 學分 [S1]。");
        var r = await AskRetry(llm);
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Contains("沒有標示任何", llm.LastUser);
    }

    [Fact]
    public async Task 重試_兩次都失敗_退回摘錄_原因依最後一次()
    {
        var both = Sequence(LlmReply.Failed, LlmReply.Failed);
        var r1 = await AskRetry(both);
        Assert.Equal(2, both.Calls);
        Assert.Equal(ChatModes.Extract, r1.Mode);
        Assert.Equal(FallbackReasons.LlmError, r1.FallbackReason);

        var mismatch = Sequence("沒有編號", "還是 [S9]");
        var r2 = await AskRetry(mismatch);
        Assert.Equal(2, mismatch.Calls);
        Assert.Equal(FallbackReasons.CitationMismatch, r2.FallbackReason);

        var mixed = Sequence("沒有編號", LlmReply.Failed);
        Assert.Equal(FallbackReasons.LlmError, (await AskRetry(mixed)).FallbackReason);

        var timedOutSecond = Sequence(LlmReply.Failed, LlmReply.TimedOut);
        Assert.Equal(FallbackReasons.Timeout, (await AskRetry(timedOutSecond)).FallbackReason);
    }

    [Fact]
    public async Task 重試_逾時不重試_且重試共用剩餘時間()
    {
        var timeout = Sequence(LlmReply.TimedOut, "每學期最少 12 學分 [S1]。");
        var r = await AskRetry(timeout);
        Assert.Equal(1, timeout.Calls);
        Assert.Equal(FallbackReasons.Timeout, r.FallbackReason);

        var llm = Sequence(LlmReply.Failed, "每學期最少 12 學分 [S1]。");
        await AskRetry(llm, new LlmOptions { AnswerTimeoutSeconds = 30 });
        Assert.Equal(2, llm.Calls);
        Assert.True(llm.LastAnswerCall!.Timeout <= TimeSpan.FromSeconds(30));
        Assert.True(llm.LastAnswerCall.Timeout >= ChatService.MinRetryRemaining);
    }

    [Fact]
    public async Task 重試_剩餘時間不足時不重試()
    {
        var llm = Sequence(LlmReply.Failed, "每學期最少 12 學分 [S1]。");
        var log = new ListLogger<ChatService>();
        var r = await AskRetry(llm, new LlmOptions { AnswerTimeoutSeconds = 2 }, log);   // 總時間 2 秒 < 3 秒
        Assert.Equal(1, llm.Calls);
        Assert.Equal(ChatModes.Extract, r.Mode);
        Assert.Equal(FallbackReasons.LlmError, r.FallbackReason);
        Assert.Contains(log.Entries, e => e.Message.Contains("不重試"));
    }

    [Fact]
    public async Task 重試_沒有編號且說查不到_直接回查不到不重試()
    {
        var llm = Sequence("資料中查不到這項規定，建議洽詢系辦。");
        var r = await AskRetry(llm);
        Assert.Equal(ChatKinds.NotFound, r.Kind);
        Assert.Equal(1, llm.Calls);
    }

    // 7.3：推理強度
    private static async Task<JsonElement> BodyOf(LlmCall? call, Action<LlmOptions> edit)
    {
        var h = new StubHandler(_ => Json(OpenAiOk));
        await OpenAi(h, edit).CompleteAsync("s", "u", call);
        return JsonDocument.Parse(h.Body!).RootElement.Clone();
    }

    [Fact]
    public async Task 推理強度_有設定才送出_兩步各自獨立()
    {
        var o = new LlmOptions { Model = "m" };
        var none = await BodyOf(o.ForAnswer(), _ => { });
        Assert.False(none.TryGetProperty("reasoning_effort", out _));
        var blank = await BodyOf(o.ForAnswer(), x => x.AnswerReasoningEffort = "  ");
        Assert.False(blank.TryGetProperty("reasoning_effort", out _));

        void Both(LlmOptions x) { x.RouterReasoningEffort = "low"; x.AnswerReasoningEffort = "high"; }
        var opt = new LlmOptions { Model = "m" }; Both(opt);
        Assert.Equal("low", (await BodyOf(opt.ForRouter(), Both)).GetProperty("reasoning_effort").GetString());
        Assert.Equal("high", (await BodyOf(opt.ForAnswer(), Both)).GetProperty("reasoning_effort").GetString());

        // 只設定理解步驟：回答步驟不送
        void OnlyRouter(LlmOptions x) => x.RouterReasoningEffort = "low";
        var r = new LlmOptions { Model = "m" }; OnlyRouter(r);
        Assert.Equal("low", (await BodyOf(r.ForRouter(), OnlyRouter)).GetProperty("reasoning_effort").GetString());
        Assert.False((await BodyOf(r.ForAnswer(), OnlyRouter)).TryGetProperty("reasoning_effort", out _));
    }

    [Fact]
    public async Task 推理強度_Anthropic用戶端忽略()
    {
        var h = new StubHandler(_ => Json("""{"content":[{"type":"text","text":"x"}]}"""));
        var o = new LlmOptions { ApiKey = "k", RouterReasoningEffort = "low", AnswerReasoningEffort = "low" };
        await new AnthropicLlmClient(new HttpClient(h), Options.Create(o), NullLogger<AnthropicLlmClient>.Instance).CompleteAsync("s", "u", o.ForAnswer());
        Assert.DoesNotContain("reasoning", h.Body);
    }

    [Fact]
    public void 推理強度_啟動紀錄列出兩步且不含金鑰()
    {
        var s = LlmSelection.From(new LlmOptions { ApiKey = "secret-123", Model = "gpt-oss-120b", BaseUrl = "https://ai.example.edu/v1", RouterReasoningEffort = "low", AnswerReasoningEffort = "medium" });
        Assert.Contains("推理強度 理解 low／回答 medium", s.Summary);
        Assert.DoesNotContain("secret-123", s.Summary);
        var unset = LlmSelection.From(new LlmOptions { ApiKey = "secret-123", Model = "m", BaseUrl = "https://ai.example.edu/v1", AnswerReasoningEffort = "low" });
        Assert.Contains("理解 未設定／回答 low", unset.Summary);
    }

    // 7.4：教練式提示詞
    [Fact]
    public void 提示詞_教練式結構_只寫編號_示範標明為格式範例()
    {
        foreach (var p in new[] { ChatPrompts.AnswerSystem, ChatPrompts.AnswerSystemEn })
        {
            Assert.Contains("[S2]", p);
            Assert.Contains("[S1][S3]", p);
            Assert.Contains("[S1]", p);
        }
        // 中文：先結論、再白話解釋與例外、最後下一步；只寫編號；示範標示
        var zh = ChatPrompts.AnswerSystem;
        Assert.Contains("第一句直接回答結論", zh);
        Assert.Contains("白話", zh);
        Assert.Contains("例外", zh);
        Assert.Contains("下一步", zh);
        Assert.Contains("只寫編號", zh);
        Assert.Contains("不可省略任何一門", zh);
        Assert.Contains("不要整段貼上條文", zh);
        Assert.Equal(2, Regex.Matches(zh, "格式範例[一二]（內容不可當作資料引用）").Count);
        Assert.DoesNotContain("全形括號", zh);
        // 英文版
        var en = ChatPrompts.AnswerSystemEn;
        Assert.Contains("one sentence that answers directly", en);
        Assert.Contains("plain words", en);
        Assert.Contains("next step", en);
        Assert.Contains("Cite by number only", en);
        Assert.Equal(2, Regex.Matches(en, @"\[Format example \d \(content must not be cited as data\)\]").Count);
        Assert.DoesNotContain("full-width parentheses", en);
    }

    #endregion

    // 問題裡有學分、成績等字眼，但三份法規沒有規定：分數偏低 → 查不到（探測題，不在 30 題題庫內）
    [Theory]
    [InlineData("學分費可以分期付款嗎")]
    [InlineData("一學分的學分費是多少錢？")]
    public async Task 有關鍵字但法規沒規定且相關度偏低_查不到(string q) =>
        Assert.Equal(ChatKinds.NotFound, (await ChatFixtures.Service().AskAsync(q, Ip)).Kind);
}
