using System.Text.Json;
using System.Text.RegularExpressions;

namespace SAFinal.Server.Services.Chat;

public static class RouterIntents
{
    public const string Query = "query";
    public const string Clarify = "clarify";
    public const string Guide = "guide";
    public const string OffTopic = "off_topic";
    public const string Personal = "personal";
}

/// <summary>理解模型的反問草稿：Question 為 null 表示模型給的文字沒通過檢查，由程式改用固定文字。</summary>
public sealed record ClarifyDraft(string? Question, IReadOnlyList<string> Options);

/// <summary>
/// 理解步驟通過重新檢查後的結果（design D3）。Reply 為 null 表示沒給或沒通過檢查（guide／off_topic 改用固定引導文字）；
/// Department 一定是已建置的系所；AdmissionYear 一定在系統支援範圍內。
/// </summary>
public sealed record RouterPlan(
    string Intent, string StandaloneQuestion, IReadOnlyList<string> Queries,
    DeptEntry? Department, int? AdmissionYear, ClarifyDraft? Clarify, string? Reply);

/// <summary>理解步驟的結果：成功有 Plan；失敗時 Failure 為 timeout／llm_error／invalid（呼叫端改走關鍵字流程）。</summary>
public sealed record RouterOutcome(RouterPlan? Plan, string? Failure)
{
    public static RouterOutcome Fail(string reason) => new(null, reason);
}

/// <summary>
/// 理解步驟（design D3）：LLM 讀問題與最近幾輪對話，輸出 JSON（意圖、改寫的查詢字詞、系所與入學年度、反問、回應）。
/// 程式對輸出一律重新檢查：JSON 壞掉或欄位不合法視為理解失敗；系所必須對照到已建置系所；年度必須在支援範圍；
/// guide／off_topic 的回應含條號、出處字樣或過長時，換成固定文字，避免模型在這裡夾帶規定內容。
/// </summary>
public sealed partial class QuestionRouter(ILlmClient llm, LlmOptions options, ILogger log)
{
    public const int MaxQueries = 3;
    public const int MaxQueryLength = 60;
    public const int MaxReplyLength = 150;
    public const int MaxOptions = 3;
    public const int MaxOptionLength = 40;
    public const int MaxStandaloneLength = 200;

    public async Task<RouterOutcome> RouteAsync(string question, IReadOnlyList<ChatTurn> history, DepartmentDetector detector, CancellationToken ct)
    {
        var reply = await llm.CompleteAsync(ChatPrompts.RouterSystem, ChatPrompts.BuildRouterUser(question, history, detector.Catalog), options.ForRouter(), ct);
        if (!reply.Ok)
        {
            var reason = reply.Failure == LlmFailure.Timeout ? "timeout" : "llm_error";
            log.LogInformation("理解步驟{Reason}，改走關鍵字流程", reason == "timeout" ? "逾時" : "失敗");
            return RouterOutcome.Fail(reason);
        }

        var outcome = Parse(reply.Text!, question, detector);
        if (outcome.Plan is null)
            log.LogWarning("理解步驟的輸出無法使用（{Reason}），改走關鍵字流程。模型原文（前 300 字）：{Raw}", outcome.Failure,
                reply.Text!.Length > 300 ? reply.Text[..300] : reply.Text);
        return outcome;
    }

    /// <summary>從模型輸出取出 JSON：支援 ```json 區塊、前後有說明文字的情況。找不到回 null。</summary>
    public static string? ExtractJson(string raw)
    {
        var t = raw.Trim();
        var fenced = JsonFence().Match(t);
        if (fenced.Success) return fenced.Groups[1].Value;
        var a = t.IndexOf('{');
        var b = t.LastIndexOf('}');
        return a >= 0 && b > a ? t[a..(b + 1)] : null;
    }

    [GeneratedRegex(@"```(?:json|JSON)?\s*(\{.*?\})\s*```", RegexOptions.Singleline)]
    private static partial Regex JsonFence();

    [GeneratedRegex(@"第\s*[0-9０-９零〇一二三四五六七八九十百]+\s*條")]
    private static partial Regex ArticleRef();

    /// <summary>guide／off_topic 的回應與反問文字是否安全：不空白、不過長、不含條號與出處字樣。</summary>
    public static bool IsSafeText(string? text, int maxLength = MaxReplyLength) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= maxLength && !ArticleRef().IsMatch(text)
        && !new[] { "科目表", "全校共同規則", "附表", "學年度入學", "[S" }.Any(k => text.Contains(k, StringComparison.Ordinal));

    /// <summary>解析並重新檢查模型輸出（純函式，方便測試）。</summary>
    public static RouterOutcome Parse(string raw, string question, DepartmentDetector detector)
    {
        var json = ExtractJson(raw);
        if (json is null) return RouterOutcome.Fail("invalid_json");
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return RouterOutcome.Fail("invalid_json");

            var intent = Str(root, "intent")?.Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
            if (intent is not (RouterIntents.Query or RouterIntents.Clarify or RouterIntents.Guide or RouterIntents.OffTopic or RouterIntents.Personal))
                return RouterOutcome.Fail("invalid_intent");

            var standalone = Str(root, "standaloneQuestion")?.Trim();
            standalone = string.IsNullOrEmpty(standalone) ? question : standalone.Length > MaxStandaloneLength ? standalone[..MaxStandaloneLength] : standalone;

            var queries = new List<string>();
            if (root.TryGetProperty("queries", out var qs) && qs.ValueKind == JsonValueKind.Array)
                foreach (var e in qs.EnumerateArray())
                {
                    if (e.ValueKind != JsonValueKind.String) continue;
                    var s = e.GetString()!.Trim();
                    if (s.Length == 0 || s == question || queries.Contains(s)) continue;
                    queries.Add(s.Length > MaxQueryLength ? s[..MaxQueryLength] : s);
                    if (queries.Count == MaxQueries) break;
                }

            // 系所必須對照到已建置系所、年度必須在支援範圍，否則丟棄（不視為失敗）
            var dept = detector.Resolve(Str(root, "department"));
            int? year = null;
            if (root.TryGetProperty("admissionYear", out var y))
            {
                var n = y.ValueKind == JsonValueKind.Number && y.TryGetInt32(out var i) ? i
                    : y.ValueKind == JsonValueKind.String && int.TryParse(Regex.Match(y.GetString() ?? "", @"1[0-3][0-9]").Value, out var j) ? j : (int?)null;
                if (n is { } v && detector.SupportedYears.Contains(v)) year = v;
            }

            ClarifyDraft? clarify = null;
            if (root.TryGetProperty("clarify", out var c) && c.ValueKind == JsonValueKind.Object)
            {
                var cq = Str(c, "question")?.Trim();
                var options = new List<string>();
                if (c.TryGetProperty("options", out var os) && os.ValueKind == JsonValueKind.Array)
                    foreach (var o in os.EnumerateArray())
                    {
                        var t = o.ValueKind == JsonValueKind.String ? o.GetString()?.Trim() : null;
                        if (IsSafeText(t, MaxOptionLength) && !options.Contains(t!)) options.Add(t!);
                        if (options.Count == MaxOptions) break;
                    }
                clarify = new ClarifyDraft(IsSafeText(cq) ? cq : null, options);
            }

            var reply = Str(root, "reply")?.Trim();
            return new RouterOutcome(new RouterPlan(intent, standalone, queries, dept, year, clarify, IsSafeText(reply) ? reply : null), null);
        }
        catch (JsonException)
        {
            return RouterOutcome.Fail("invalid_json");
        }
    }

    private static string? Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
