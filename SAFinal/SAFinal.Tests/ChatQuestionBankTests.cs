using SAFinal.Server.Services.Chat;
using SAFinal.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace SAFinal.Tests;

/// <summary>
/// QR-04 回答可信度題庫（任務 4.1）：60 題。有答案 40（法規 20、系所與全校共同 14、口語 6）、無關或未規定 10、需反問 6、亂碼或打招呼 4。
/// 三種執行方式都不呼叫真的 LLM：假理解模型＋假回答模型、理解失敗（關鍵字流程）、未設定 LLM（摘錄模式）。
/// 真的 LLM 實測見 ChatLlmEvalTests（手動啟用）。
/// </summary>
public class ChatQuestionBankTests(ITestOutputHelper output)
{
    private const string Ip = "10.2.0.1";

    // 有「學分」字眼（屬於課業範圍），但資料沒規定的探測題：分數偏低 → 查不到（不在 60 題題庫內，用來校正 MinScore）。
    // 另有兩題「學分費怎麼計算」（7.1）、「一學分的學分費是多少錢」（10.3）會命中學則第 20 條的學分計算，分數落在門檻與反問題之間，
    // 單靠分數分不開（見 ARCHITECTURE 3.6），所以不放在這裡，由回答模型說「資料中查不到」把關。
    private static readonly string[] ProbeQuestions =
    [
        "學分費可以分期付款嗎", "學分費要怎麼繳", "學分費可以退費嗎",
    ];

    private static readonly (string Group, int Count)[] GroupSizes =
        [("regulation", 20), ("curriculum", 14), ("colloquial", 6), ("irrelevant", 10), ("clarify", 6), ("guide", 4)];

    private static string GroupLine(IReadOnlyList<BankQuestion> bank, ICollection<string> failedIds) =>
        string.Join("，", GroupSizes.Select(g =>
        {
            var qs = bank.Where(q => q.Group == g.Group).ToList();
            return $"{g.Group} {qs.Count(q => !failedIds.Contains(q.Id))}／{qs.Count}";
        }));

    [Fact]
    public void 題庫共60題_組成符合規格_且期望出處都存在()
    {
        var bank = ChatQuestionBank.Load();
        Assert.Equal(60, bank.Count);
        Assert.Equal(60, bank.Select(q => q.Id).Distinct().Count());
        foreach (var (group, count) in GroupSizes) Assert.Equal(count, bank.Count(q => q.Group == group));
        Assert.Equal(40, bank.Count(q => q.Kind == ChatKinds.Answer));
        Assert.Equal(10, bank.Count(q => q.Group == "irrelevant"));
        Assert.Equal(6, bank.Count(q => q.Kind == ChatKinds.Clarify));
        Assert.Equal(4, bank.Count(q => q.Group == "guide" && q.Kind == ChatKinds.Guide));

        var ids = ChatFixtures.FullIndex.Chunks.Select(c => c.Id).ToHashSet();
        Assert.All(bank.Where(q => q.Kind == ChatKinds.Answer), q =>
        {
            Assert.NotEmpty(q.ExpectedIds);
            Assert.All(q.ExpectedIds, id => Assert.Contains(id, ids));
        });
        Assert.All(bank.Where(q => q.Kind == ChatKinds.Clarify), q => Assert.Contains(q.Need, new[] { "department", "admissionYear", "meaning" }));

        // 假理解模型要輸出的 JSON 都能通過 QuestionRouter 的重新檢查
        var detector = ChatFixtures.Aliases.For(ChatFixtures.FullIndex);
        foreach (var q in bank.Where(q => q.RouterJson() is not null))
        {
            var outcome = QuestionRouter.Parse(q.RouterJson()!, q.Question, detector);
            Assert.True(outcome.Plan is not null, $"{q.Id} 的 router JSON 無法通過理解步驟的檢查：{outcome.Failure}");
        }
        // 追問題的系所與年度對得到已建置的系所與支援的年度（程式不會丟棄）
        var c02 = QuestionRouter.Parse(bank.Single(q => q.Id == "C02").RouterJson()!, "x", detector).Plan!;
        Assert.Equal("資訊管理學系", c02.Department!.Department);
        Assert.Equal(112, c02.AdmissionYear);
    }

    [Fact]
    public async Task 題庫60題_假理解模型加假回答模型_檢索限縮反問與出處驗證()
    {
        var bank = ChatQuestionBank.Load();
        var llm = new FakeLlm(ChatQuestionBank.CiteEverything, configured: true, router: ChatQuestionBank.FakeRouter(bank));
        var clock = new FakeTime(DateTimeOffset.UnixEpoch);
        var chat = ChatFixtures.FullService(llm, new ChatRateLimiter(clock), clock);
        var failures = new List<string>();
        var fabricated = 0;

        foreach (var q in bank)
        {
            clock.Advance(TimeSpan.FromMinutes(2)); // 避開限流
            var calls = llm.Calls;
            var routerCalls = llm.RouterCalls;
            var r = await chat.AskAsync(new ChatRequest(q.Question, History: q.History), Ip);
            fabricated += ChatQuestionBank.Fabricated(r, ChatFixtures.FullIndex);

            var problem = ChatQuestionBank.Check(q, r, q.Kind, q.ExpectedIds, ChatFixtures.FullIndex);
            if (problem is null && q.Kind == ChatKinds.Answer)
            {
                // 有答案題：由回答模型整理（不是摘錄），資料裡要有限縮後該有的內容（沿用說明、待確認標記、各版本數字）
                if (r.Mode != ChatModes.Llm || r.FallbackReason is not null) problem = $"{q.Id} 回答模式 {r.Mode}／{r.FallbackReason}，應為 llm";
                else if (llm.Calls != calls + 1) problem = $"{q.Id} 應呼叫回答模型一次";
                else if (q.PromptContains.FirstOrDefault(t => !llm.LastUser!.Contains(t)) is { } absent) problem = $"{q.Id} 送給回答模型的資料沒有「{absent}」";
            }
            else if (problem is null && q.Kind == ChatKinds.Redirect)
            {
                if (llm.RouterCalls != routerCalls || llm.Calls != calls) problem = $"{q.Id} 個人資料問題不得呼叫任何 LLM";
            }
            else if (problem is null && llm.Calls != calls)
            {
                problem = $"{q.Id} 不是有答案題，不得呼叫回答模型";
            }
            if (problem is not null) failures.Add(problem);
        }

        var failed = failures.Select(f => f[..f.IndexOf(' ')]).ToHashSet();
        output.WriteLine($"題庫（假理解模型）：{GroupLine(bank, failed)}；捏造出處 {fabricated} 次");
        Assert.True(failures.Count == 0, $"題庫 {60 - failures.Count}／60 通過（{GroupLine(bank, failed)}），未通過：\n" + string.Join("\n", failures));
        Assert.Equal(0, fabricated);
    }

    [Theory]
    [InlineData(true)]   // 理解模型失敗（逾時、壞掉）：回答模型仍可用
    [InlineData(false)]  // 沒有設定 LLM：兩步都沒有，直接摘錄
    public async Task 題庫60題_理解失敗或未設定LLM_走關鍵字流程_口語題一樣通過(bool answerModelAvailable)
    {
        var bank = ChatQuestionBank.Load();
        var fake = new FakeLlm(ChatQuestionBank.CiteEverything, configured: true, router: _ => null);
        ILlmClient llm = answerModelAvailable ? fake : new NullLlmClient();
        var clock = new FakeTime(DateTimeOffset.UnixEpoch);
        var chat = ChatFixtures.FullService(llm, new ChatRateLimiter(clock), clock);
        var failures = new List<string>();
        var fabricated = 0;

        foreach (var q in bank)
        {
            clock.Advance(TimeSpan.FromMinutes(2));
            var r = await chat.AskAsync(new ChatRequest(q.Question, History: q.History), Ip);
            fabricated += ChatQuestionBank.Fabricated(r, ChatFixtures.FullIndex);
            var problem = ChatQuestionBank.Check(q, r, q.KeywordFlowKind, q.ExpectedIds, ChatFixtures.FullIndex);
            if (problem is null && q.KeywordFlowKind == ChatKinds.Answer)
            {
                var wantMode = answerModelAvailable ? ChatModes.Llm : ChatModes.Extract;
                if (r.Mode != wantMode) problem = $"{q.Id} 回答模式 {r.Mode}，應為 {wantMode}";
                else if (!answerModelAvailable && r.FallbackReason != FallbackReasons.NotConfigured) problem = $"{q.Id} fallbackReason={r.FallbackReason}，應為 not_configured";
            }
            if (problem is not null) failures.Add(problem);
        }

        var failed = failures.Select(f => f[..f.IndexOf(' ')]).ToHashSet();
        output.WriteLine($"題庫（{(answerModelAvailable ? "理解失敗" : "未設定 LLM")}）：{GroupLine(bank, failed)}；捏造出處 {fabricated} 次");
        Assert.True(failures.Count == 0, $"題庫 {60 - failures.Count}／60 通過（{GroupLine(bank, failed)}），未通過：\n" + string.Join("\n", failures));
        Assert.Equal(0, fabricated);
        if (answerModelAvailable) Assert.True(fake.RouterCalls > 0 && fake.Calls > 0);
        else Assert.Equal(0, fake.TotalCalls);
    }

    [Theory]
    [MemberData(nameof(ProbeData))]
    public async Task 有關鍵字但資料沒規定的探測題_完整索引下一樣查不到(string q)
    {
        var r = await ChatFixtures.FullService().AskAsync(q, Ip);
        Assert.Equal(ChatKinds.NotFound, r.Kind);
        Assert.Empty(r.Citations);
    }

    public static IEnumerable<object[]> ProbeData => ProbeQuestions.Select(q => new object[] { q });

    /// <summary>
    /// MinScore 校正（任務 4.1）：完整索引下，有答案題（含程式判斷要反問的題目）的最高分，
    /// 與「該查不到的題目」的最高分要分得開，並留下安全間距。分數分布與校正過程寫在 ARCHITECTURE 3.6；這裡把分布印出來並檢查間距。
    /// </summary>
    [Fact]
    public async Task MinScore校正_有答案題與查不到題的最高分分得開_且留有間距()
    {
        var bank = ChatQuestionBank.Load();
        var probes = ProbeQuestions.Select((p, i) => new BankQuestion($"P{i + 1:00}", "probe", p, ChatKinds.NotFound, [], null, null, [], [], null, "探測題"));
        var answers = new List<(string Id, string Flow, double Top)>();
        var misses = new List<(string Id, string Flow, double Top)>();
        var ratios = new List<(string Id, string Flow, double Ratio)>();

        foreach (var flow in new[] { "keyword", "router" })
        {
            var log = new ListLogger<ChatService>();
            var llm = flow == "router"
                ? new FakeLlm(ChatQuestionBank.CiteEverything, configured: true, router: ChatQuestionBank.FakeRouter(bank))
                : new FakeLlm(ChatQuestionBank.CiteEverything, configured: true, router: _ => null);
            var clock = new FakeTime(DateTimeOffset.UnixEpoch);
            var chat = ChatFixtures.FullService(llm, new ChatRateLimiter(clock), clock, log: log);

            foreach (var q in bank.Concat(probes))
            {
                clock.Advance(TimeSpan.FromMinutes(2));
                log.Entries.Clear();
                await chat.AskAsync(new ChatRequest(q.Question, History: q.History), Ip);
                if (ChatQuestionBank.TopScoreOf(log.Entries) is not { } found) continue; // 沒有檢索（導向、引導）
                var top = found.Top;
                if (ChatQuestionBank.CurriculumRatioOf(log.Entries) is { } ratio) ratios.Add((q.Id, flow, ratio));
                var expected = flow == "router" ? q.Kind : q.KeywordFlowKind;
                if (expected == ChatKinds.Answer || (expected == ChatKinds.Clarify && q.Need is "department" or "admissionYear")) answers.Add((q.Id, flow, top));
                else if (expected == ChatKinds.NotFound && found.InDomain) misses.Add((q.Id, flow, top)); // 不在課業範圍的題目由同義詞與 topics 的範圍判斷擋下，與 MinScore 無關
            }
        }

        foreach (var flow in new[] { "keyword", "router" })
        {
            var a = answers.Where(x => x.Flow == flow).OrderBy(x => x.Top).ToList();
            var m = misses.Where(x => x.Flow == flow).OrderByDescending(x => x.Top).ToList();
            output.WriteLine($"[{flow}] 有答案或需反問（共 {a.Count} 題）最低 6 題：{string.Join("、", a.Take(6).Select(x => $"{x.Id}={x.Top:0.0}"))}");
            output.WriteLine($"[{flow}] 該查不到（共 {m.Count} 題）最高 6 題：{string.Join("、", m.Take(6).Select(x => $"{x.Id}={x.Top:0.0}"))}");
        }

        // 試算：MinScore 取不同值時，會有幾題被誤判（有答案或需反問的題目被擋掉、該查不到的題目放行）
        foreach (var m in new[] { 4.0, 5.0, 6.5, 8.0, 9.5, 11.0, 12.0, 14.0 })
            output.WriteLine($"MinScore={m}：有答案題被擋 {answers.Select(x => x.Id).Distinct().Count(id => answers.Where(x => x.Id == id).Any(x => x.Top < m))} 題，該查不到題放行 {misses.Select(x => x.Id).Distinct().Count(id => misses.Where(x => x.Id == id).Any(x => x.Top >= m))} 題");

        // CurriculumFocusRatio：需要科目表判斷的題目（要反問系所或年度、各版本展開）的比例要達門檻；不是科目表問題的題目要低於門檻
        string[] needFocus = ["R01", "R03", "R04", "C03", "C13"]; // R02（必修有哪些）的科目表比例低（必修段落很長），靠「必修清單」字樣判斷，不看比例
        foreach (var flow in new[] { "keyword", "router" })
        {
            var a = ratios.Where(x => x.Flow == flow && needFocus.Contains(x.Id)).OrderBy(x => x.Ratio).ToList();
            var b = ratios.Where(x => x.Flow == flow && (x.Id.StartsWith('Q') || x.Id.StartsWith('K'))).OrderByDescending(x => x.Ratio).ToList();
            output.WriteLine($"[{flow}] 科目表比例：需要科目表判斷的題目最低 {string.Join("、", a.Take(4).Select(x => $"{x.Id}={x.Ratio:0.00}"))}；法規與口語題最高 {string.Join("、", b.Take(4).Select(x => $"{x.Id}={x.Ratio:0.00}"))}");
            Assert.True(a.Min(x => x.Ratio) >= ChatService.CurriculumFocusRatio, $"{flow}：需要科目表判斷的題目比例 {a.Min(x => x.Ratio):0.00} 低於門檻");
            Assert.True(b.Max(x => x.Ratio) < ChatService.CurriculumFocusRatio, $"{flow}：法規題的科目表比例 {b.Max(x => x.Ratio):0.00} 達到門檻");
        }

        var minAnswer = answers.Min(x => x.Top);
        var maxMiss = misses.Max(x => x.Top);
        output.WriteLine($"MinScore={KnowledgeIndex.MinScore}；有答案最低 {minAnswer:0.00}，查不到最高 {maxMiss:0.00}");
        Assert.True(maxMiss < KnowledgeIndex.MinScore - 0.5, $"查不到題的最高分 {maxMiss:0.00} 距離門檻 {KnowledgeIndex.MinScore} 太近");
        Assert.True(minAnswer > KnowledgeIndex.MinScore + 0.5, $"有答案題的最低分 {minAnswer:0.00} 距離門檻 {KnowledgeIndex.MinScore} 太近");
    }
}
