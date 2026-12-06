using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SAFinal.Server.Services.Chat;
using SAFinal.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace SAFinal.Tests;

/// <summary>只在環境變數 CHAT_LLM_EVAL=1 時執行（平常略過，不連網）。</summary>
public sealed class LlmEvalFactAttribute : FactAttribute
{
    public LlmEvalFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CHAT_LLM_EVAL") != "1")
            Skip = "手動實測：設定環境變數 CHAT_LLM_EVAL=1 才會呼叫學校的 LLM 服務（需要使用者祕密 safinal-server 內的 LLM 設定）";
    }
}

/// <summary>
/// 任務 4.2：以學校的 LLM 服務實際跑 60 題題庫，比較不同的模型設定，把結果表寫到 SAFinal/docs/chat-llm-eval.md。
///
/// 執行：CHAT_LLM_EVAL=1 dotnet test SAFinal.Tests --filter "FullyQualifiedName~ChatLlmEvalTests"
/// 選用環境變數：
///   CHAT_LLM_EVAL_CONFIGS  要比較的設定代號，逗號分隔，預設 A,B（A＝理解 gpt-oss-120b＋回答 gpt-6-sol；B＝兩步都 gpt-oss-120b；C＝兩步都 gpt-6-sol）
///   CHAT_LLM_EVAL_MAXTOKENS 回答長度上限（預設用使用者祕密的值）
///   CHAT_LLM_EVAL_ROUTER_TIMEOUT 理解逾時秒數；CHAT_LLM_EVAL_OUT 結果檔名（預設 chat-llm-eval.md）
///   CHAT_LLM_EVAL_LIMIT    只跑前 N 題（先小量試跑；設了就不覆寫結果檔）
/// 金鑰只從使用者祕密（UserSecretsId=safinal-server）或環境變數讀取，不會印出，也不會寫進任何檔案。
/// 限流：直接呼叫 ChatService，限流器用假時鐘，每題之間撥快 2 分鐘，不受每分鐘 20 則的限制。
/// </summary>
public class ChatLlmEvalTests(ITestOutputHelper output)
{
    private const string Ip = "10.9.0.1";

    private sealed record EvalConfig(string Code, string Title, string RouterModel, string AnswerModel);

    private static readonly EvalConfig[] AllConfigs =
    [
        new("A", "理解 gpt-oss-120b＋回答 gpt-6-sol", "gpt-oss-120b", "gpt-6-sol"),
        new("B", "兩步都 gpt-oss-120b", "gpt-oss-120b", "gpt-oss-120b"),
        new("C", "兩步都 gpt-6-sol", "gpt-6-sol", "gpt-6-sol"),
    ];

    /// <summary>記錄每一步 LLM 呼叫的耗時與結果（不留內容）。</summary>
    private sealed class TimingLlm(ILlmClient inner) : ILlmClient
    {
        public bool IsConfigured => inner.IsConfigured;
        public long RouterMs { get; private set; }
        public long AnswerMs { get; private set; }
        public LlmReply? RouterReply { get; private set; }
        public LlmReply? AnswerReply { get; private set; }

        public void Reset() { RouterMs = AnswerMs = 0; RouterReply = AnswerReply = null; }

        public async Task<LlmReply> CompleteAsync(string system, string userContent, LlmCall? call = null, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            var reply = await inner.CompleteAsync(system, userContent, call, ct);
            sw.Stop();
            if (call?.Step == LlmStep.Router) { RouterMs += sw.ElapsedMilliseconds; RouterReply = reply; }
            else { AnswerMs += sw.ElapsedMilliseconds; AnswerReply = reply; }
            return reply;
        }
    }

    /// <summary>選用：CHAT_LLM_EVAL_RAW_OUT 設定時，記下每次呼叫的步驟、模型、耗時、結果與模型原文（不含金鑰）。</summary>
    private sealed class RecordingLlm(ILlmClient inner) : ILlmClient
    {
        public bool IsConfigured => inner.IsConfigured;
        public List<object> Calls { get; } = [];

        public async Task<LlmReply> CompleteAsync(string system, string userContent, LlmCall? call = null, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            var reply = await inner.CompleteAsync(system, userContent, call, ct);
            sw.Stop();
            var labels = Regex.Matches(userContent, @"^\[S(\d+)\] (.+)$", RegexOptions.Multiline).Select(m => $"[S{m.Groups[1].Value}] {m.Groups[2].Value.TrimEnd()}").ToList();
            Calls.Add(new
            {
                step = call?.Step.ToString(), model = call?.Model, ms = sw.ElapsedMilliseconds,
                ok = reply.Ok, failure = reply.Failure.ToString(), rawText = reply.Text,
                passageLabels = call?.Step == LlmStep.Answer ? labels : null,
                system, user = userContent,
            });
            return reply;
        }
    }

    private sealed record Row(
        BankQuestion Q, string Kind, string Mode, string? FallbackReason, string RouterOutcome, long RouterMs, long AnswerMs, long TotalMs,
        bool Pass, string? Problem, int Fabricated, string Cited);

    private static LlmOptions LoadOptions()
    {
        // 只從使用者祕密與環境變數讀取，不印出任何值
        var cfg = new ConfigurationBuilder().AddUserSecrets("safinal-server").AddEnvironmentVariables().Build();
        var o = new LlmOptions();
        cfg.GetSection("LLM").Bind(o);
        return o;
    }

    [LlmEvalFact]
    public async Task 題庫60題_以學校LLM實測_比較模型設定()
    {
        var baseOptions = LoadOptions();
        Assert.True(!string.IsNullOrWhiteSpace(baseOptions.ApiKey) && !string.IsNullOrWhiteSpace(baseOptions.BaseUrl),
            "沒有讀到 LLM 設定（使用者祕密 safinal-server 或環境變數 LLM__ApiKey、LLM__BaseUrl）");
        Assert.Equal(LlmOptions.OpenAi, (baseOptions.Provider ?? "").Trim().ToLowerInvariant());

        var codes = (Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_CONFIGS") ?? "A,B").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var configs = AllConfigs.Where(c => codes.Contains(c.Code, StringComparer.OrdinalIgnoreCase)).ToList();
        Assert.NotEmpty(configs);
        var limit = int.TryParse(Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_LIMIT"), out var n) && n > 0 ? n : int.MaxValue;
        var idFilter = (Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_IDS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var bank = ChatQuestionBank.Load().Where(q => idFilter.Length == 0 || idFilter.Contains(q.Id, StringComparer.OrdinalIgnoreCase)).Take(limit).ToList();
        var rawOut = Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_RAW_OUT");
        if (!string.IsNullOrWhiteSpace(rawOut)) Directory.CreateDirectory(rawOut);

        var results = new List<(EvalConfig Config, List<Row> Rows, Dictionary<string, int> HttpStatuses, LlmOptions Opt)>();
        foreach (var config in configs)
        {
            var maxTokens = int.TryParse(Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_MAXTOKENS"), out var mt) && mt > 0 ? mt : baseOptions.MaxTokens;
            var opt = new LlmOptions
            {
                Provider = baseOptions.Provider, ApiKey = baseOptions.ApiKey, BaseUrl = baseOptions.BaseUrl, MaxTokens = maxTokens,
                MaxTokensParameter = baseOptions.MaxTokensParameter, Temperature = baseOptions.Temperature,
                Model = config.AnswerModel, RouterModel = config.RouterModel,
                RouterTimeoutSeconds = int.TryParse(Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_ROUTER_TIMEOUT"), out var rt) && rt > 0 ? rt : baseOptions.RouterTimeoutSeconds, AnswerTimeoutSeconds = int.TryParse(Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_ANSWER_TIMEOUT"), out var at) && at > 0 ? at : baseOptions.AnswerTimeoutSeconds,
                // 選用：CHAT_LLM_EVAL_REASONING（例如 low）同時套用到理解與回答兩步
                RouterReasoningEffort = Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_REASONING") is { Length: > 0 } re1 ? re1 : baseOptions.RouterReasoningEffort,
                AnswerReasoningEffort = Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_REASONING") is { Length: > 0 } re2 ? re2 : baseOptions.AnswerReasoningEffort,
            };
            var clientLog = new ListLogger<OpenAiCompatibleLlmClient>();
            var http = new HttpClient { Timeout = opt.HttpClientTimeout };
            ILlmClient real = new OpenAiCompatibleLlmClient(http, Options.Create(opt), clientLog);
            var recorder = string.IsNullOrWhiteSpace(rawOut) ? null : new RecordingLlm(real);
            var llm = new TimingLlm(recorder ?? real);
            var chatLog = new ListLogger<ChatService>();
            var clock = new FakeTime(DateTimeOffset.UnixEpoch);
            var chat = ChatFixtures.FullService(llm, new ChatRateLimiter(clock), clock, opt, chatLog);

            var rows = new List<Row>();
            foreach (var q in bank)
            {
                clock.Advance(TimeSpan.FromMinutes(2));
                llm.Reset();
                recorder?.Calls.Clear();
                chatLog.Entries.Clear();
                var sw = Stopwatch.StartNew();
                var r = await chat.AskAsync(new ChatRequest(q.Question, History: q.History), Ip);
                sw.Stop();

                var routerOutcome = llm.RouterReply switch
                {
                    null => "-",
                    { Ok: true } when chatLog.Entries.Any(e => e.Message.Contains("理解步驟的輸出無法使用")) => "invalid",
                    { Ok: true } => "ok",
                    { Failure: LlmFailure.Timeout } => "timeout",
                    _ => "error",
                };
                var fab = ChatQuestionBank.Fabricated(r, ChatFixtures.FullIndex);
                var problem = Judge(q, r);
                if (fab > 0) problem = (problem is null ? "" : problem + "；") + $"捏造出處 {fab} 個";
                var row = new Row(q, r.Kind, r.Mode, r.FallbackReason, routerOutcome, llm.RouterMs, llm.AnswerMs, sw.ElapsedMilliseconds,
                    problem is null, problem, fab, string.Join("、", r.Citations.Take(4).Select(c => c.ArticleId)) + (r.Citations.Count > 4 ? "…" : ""));
                rows.Add(row);
                if (recorder is not null)
                    File.WriteAllText(Path.Combine(rawOut!, $"{config.Code}-{q.Id}.json"), System.Text.Json.JsonSerializer.Serialize(new
                    {
                        config = config.Code, id = q.Id, question = q.Question, kind = r.Kind, mode = r.Mode, fallbackReason = r.FallbackReason,
                        citations = r.Citations.Select(c => c.ArticleId).ToList(), answer = r.Answer, totalMs = sw.ElapsedMilliseconds, calls = recorder.Calls,
                    }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
                output.WriteLine($"[{config.Code}] {q.Id} {(row.Pass ? "通過" : "未通過")} kind={r.Kind} mode={r.Mode} fallback={r.FallbackReason ?? "-"} router={routerOutcome} {sw.ElapsedMilliseconds} ms");
            }

            var statuses = clientLog.Entries
                .Select(e => Regex.Match(e.Message, @"LLM 回應 (\d{3})"))
                .Where(m => m.Success).GroupBy(m => "HTTP " + m.Groups[1].Value).ToDictionary(g => g.Key, g => g.Count());
            // 其他失敗原因只記種類，不記內容（錯誤內容可能帶有金鑰片段）
            foreach (var (needle, label) in new[] { ("沒有可用的文字內容", "回應 HTTP 200 但沒有文字內容（content 為空）"), ("呼叫逾時", "呼叫逾時"), ("呼叫失敗", "連線或格式錯誤") })
            {
                var c = clientLog.Entries.Count(e => e.Message.Contains(needle));
                if (c > 0) statuses[label] = c;
            }
            results.Add((config, rows, statuses, opt));
        }

        var md = Render(results, bank.Count, $"回答長度上限 {results[0].Opt.MaxTokens}、理解逾時 {results[0].Opt.RouterTimeout.TotalSeconds:0} 秒、回答逾時 {results[0].Opt.AnswerTimeout.TotalSeconds:0} 秒");
        output.WriteLine(md);
        if (limit == int.MaxValue && idFilter.Length == 0) File.WriteAllText(Path.Combine(DocsDir(), Environment.GetEnvironmentVariable("CHAT_LLM_EVAL_OUT") ?? "chat-llm-eval.md"), md, new UTF8Encoding(false));

        // 捏造出處是硬性條件（QR-04）；其餘通過率只記錄，不讓實測因為模型偶爾答不好而失敗
        Assert.Equal(0, results.Sum(r => r.Rows.Sum(x => x.Fabricated)));
    }

    /// <summary>
    /// 真的 LLM 的判斷比自動題庫寬一點：無關題「查不到」與「婉拒」都算對；其餘與自動題庫相同。
    /// 回答模式不限（摘錄也算有答案，但會在表裡標出）。
    /// </summary>
    private static string? Judge(BankQuestion q, ChatResult r)
    {
        if (q.Group == "irrelevant")
        {
            if (q.Kind == ChatKinds.Redirect) return r.Kind == ChatKinds.Redirect && r.Citations.Count == 0 ? null : $"應導向進度頁，實際 {r.Kind}";
            return r.Kind is ChatKinds.NotFound or ChatKinds.Guide && r.Citations.Count == 0 ? null : $"應查不到或婉拒，實際 {r.Kind}（出處 {r.Citations.Count} 個）";
        }
        if (q.Kind == ChatKinds.Clarify)
        {
            if (r.Kind != ChatKinds.Clarify) return $"應反問，實際 {r.Kind}";
            return q.Need is "department" or "admissionYear" && r.Clarify?.Need != q.Need ? $"反問種類應為 {q.Need}，實際 {r.Clarify?.Need}" : null;
        }
        var problem = ChatQuestionBank.Check(q, r, q.Kind, q.ExpectedIds, ChatFixtures.FullIndex);
        return problem is null ? null : problem[(problem.IndexOf('」') + 1)..];
    }

    private static string DocsDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "ARCHITECTURE.md"))) dir = dir.Parent;
        return dir is null ? throw new DirectoryNotFoundException("找不到 SAFinal/docs") : Path.Combine(dir.FullName, "docs");
    }

    private static string Esc(string s) => s.Replace("|", "／");
    private static string Sec(long ms) => (ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);

    private static string Render(List<(EvalConfig Config, List<Row> Rows, Dictionary<string, int> HttpStatuses, LlmOptions Opt)> results, int total, string settings)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 課業諮詢 LLM 題庫實測結果");
        sb.AppendLine();
        sb.AppendLine($"- 執行日期：{DateTime.Now:yyyy-MM-dd}（由 `ChatLlmEvalTests` 產生，環境變數 `CHAT_LLM_EVAL=1`；金鑰不會寫入）");
        sb.AppendLine($"- 題庫：`Data/chat-question-bank.json`，共 {total} 題；服務：學校的 OpenAI 相容服務；{settings}。");
        sb.AppendLine("- 判斷標準：有答案題要附上期望的出處（回答模式不限，摘錄也算）；無關題查不到或婉拒都算對；反問題要反問（系所、年度要對得上）；亂碼與打招呼要引導；每題都檢查出處有沒有捏造。");
        sb.AppendLine("- 耗時為這一題從送出到收到結果的總時間（含理解與回答兩次呼叫）；限流用假時鐘避開，直接呼叫 `ChatService`。");
        sb.AppendLine();

        sb.AppendLine("## 總表");
        sb.AppendLine();
        sb.AppendLine("| 設定 | 通過 | 有答案題 | 無關題 | 反問題 | 亂碼打招呼 | 回答模式為 llm | 退回摘錄 | 理解步驟失敗 | 捏造出處 | 平均耗時 | 有答案題平均 | 最慢 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var (c, rows, _, _) in results)
        {
            string G(params string[] g) { var rs = rows.Where(r => g.Contains(r.Q.Group)).ToList(); return $"{rs.Count(r => r.Pass)}／{rs.Count}"; }
            var answers = rows.Where(r => r.Q.Kind == ChatKinds.Answer).ToList();
            var llmAnswers = answers.Where(r => r.Kind == ChatKinds.Answer).ToList();
            sb.AppendLine($"| {c.Code}：{c.Title} | {rows.Count(r => r.Pass)}／{rows.Count} | {G("regulation", "curriculum", "colloquial")} | {G("irrelevant")} | {G("clarify")} | {G("guide")} | " +
                          $"{llmAnswers.Count(r => r.Mode == ChatModes.Llm)}／{answers.Count} | {rows.Count(r => r.FallbackReason is not null)} | {rows.Count(r => r.RouterOutcome is "timeout" or "error" or "invalid")} | " +
                          $"{rows.Sum(r => r.Fabricated)} | {Sec((long)rows.Average(r => r.TotalMs))} 秒 | {Sec((long)(answers.Count == 0 ? 0 : answers.Average(r => r.TotalMs)))} 秒 | {Sec(rows.Max(r => r.TotalMs))} 秒 |");
        }
        sb.AppendLine();

        sb.AppendLine("## 各設定的耗時與退回原因");
        sb.AppendLine();
        foreach (var (c, rows, statuses, _) in results)
        {
            var sorted = rows.Select(r => r.TotalMs).Order().ToList();
            long P(double p) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(p * sorted.Count) - 1)];
            var routerRows = rows.Where(r => r.RouterOutcome != "-").ToList();
            var answerRows = rows.Where(r => r.AnswerMs > 0).ToList();
            sb.AppendLine($"### {c.Code}：{c.Title}");
            sb.AppendLine();
            sb.AppendLine($"- 總耗時：平均 {Sec((long)rows.Average(r => r.TotalMs))} 秒、中位數 {Sec(P(0.5))} 秒、第 90 百分位 {Sec(P(0.9))} 秒、最慢 {Sec(sorted[^1])} 秒。");
            sb.AppendLine($"- 理解步驟：呼叫 {routerRows.Count} 次，平均 {Sec(routerRows.Count == 0 ? 0 : (long)routerRows.Average(r => r.RouterMs))} 秒；結果 " +
                          string.Join("、", routerRows.GroupBy(r => r.RouterOutcome).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + "。");
            sb.AppendLine($"- 回答步驟：呼叫 {answerRows.Count} 次，平均 {Sec(answerRows.Count == 0 ? 0 : (long)answerRows.Average(r => r.AnswerMs))} 秒。");
            var fb = rows.Where(r => r.FallbackReason is not null).GroupBy(r => r.FallbackReason!).OrderBy(g => g.Key).ToList();
            sb.AppendLine($"- 退回摘錄的原因（fallbackReason）：{(fb.Count == 0 ? "無" : string.Join("、", fb.Select(g => $"{g.Key} {g.Count()}（{string.Join(" ", g.Select(r => r.Q.Id))}）")))}。");
            sb.AppendLine($"- 學校服務的失敗回應（呼叫端記錄）：{(statuses.Count == 0 ? "無" : string.Join("、", statuses.Select(s => $"{s.Key} × {s.Value}")))}。");
            sb.AppendLine($"- 未通過的題目：{(rows.All(r => r.Pass) ? "無" : string.Join("；", rows.Where(r => !r.Pass).Select(r => $"{r.Q.Id}（{Esc(r.Problem ?? "")}）")))}。");
            sb.AppendLine();
        }

        foreach (var (c, rows, _, _) in results)
        {
            sb.AppendLine($"## 逐題結果：{c.Code}（{c.Title}）");
            sb.AppendLine();
            sb.AppendLine("| 題號 | 問題 | 期望 | kind | mode | fallbackReason | 理解 | 理解秒 | 回答秒 | 總秒 | 結果 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var r in rows)
                sb.AppendLine($"| {r.Q.Id} | {Esc(r.Q.Question)} | {r.Q.Kind} | {r.Kind} | {r.Mode} | {r.FallbackReason ?? "-"} | {r.RouterOutcome} | {Sec(r.RouterMs)} | {Sec(r.AnswerMs)} | {Sec(r.TotalMs)} | {(r.Pass ? "通過" : "未通過")} |");
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
