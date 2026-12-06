using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SAFinal.Server.Services.Chat;

namespace SAFinal.Tests.Support;

/// <summary>題庫的一題（Data/chat-question-bank.json）。</summary>
public sealed record BankQuestion(
    string Id, string Group, string Question, string Kind, string[] ExpectedIds, string? KeywordKind, string? Need,
    string[] PromptContains, IReadOnlyList<ChatTurn> History, JsonElement? Router, string Note)
{
    /// <summary>理解失敗或未設定 LLM（關鍵字流程）時的期望結果；題庫沒寫就與 Kind 相同。</summary>
    public string KeywordFlowKind => KeywordKind ?? Kind;

    /// <summary>假理解模型要輸出的 JSON：題庫的 router 物件，缺的欄位補預設值；沒有 router 的題目回 null（理解步驟之前就被攔下）。</summary>
    public string? RouterJson()
    {
        if (Router is not { } r) return null;
        var dict = new Dictionary<string, object?>
        {
            ["intent"] = "query", ["standaloneQuestion"] = "", ["queries"] = Array.Empty<string>(),
            ["department"] = null, ["admissionYear"] = null, ["clarify"] = null, ["reply"] = null,
        };
        foreach (var p in r.EnumerateObject()) dict[p.Name] = p.Value.Clone();
        return JsonSerializer.Serialize(dict);
    }
}

/// <summary>題庫（QR-04）的載入、假回答與判斷工具，自動題庫測試與手動 LLM 實測共用。</summary>
public static class ChatQuestionBank
{
    public static readonly string[] Groups = ["regulation", "curriculum", "colloquial", "irrelevant", "clarify", "guide"];

    public static List<BankQuestion> Load() => Load(Path.Combine(AppContext.BaseDirectory, "Data", "chat-question-bank.json"));

    public static List<BankQuestion> Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("questions").EnumerateArray().Select(q => new BankQuestion(
            q.GetProperty("id").GetString()!,
            q.GetProperty("group").GetString()!,
            q.GetProperty("question").GetString()!,
            q.GetProperty("kind").GetString()!,
            q.TryGetProperty("expectedIds", out var ids) ? ids.EnumerateArray().Select(x => x.GetString()!).ToArray() : [],
            q.TryGetProperty("keywordKind", out var kk) ? kk.GetString() : null,
            q.TryGetProperty("need", out var need) ? need.GetString() : null,
            q.TryGetProperty("promptContains", out var pc) ? pc.EnumerateArray().Select(x => x.GetString()!).ToArray() : [],
            q.TryGetProperty("history", out var h) ? h.EnumerateArray().Select(t => new ChatTurn(t.GetProperty("role").GetString()!, t.GetProperty("text").GetString()!)).ToList() : [],
            q.TryGetProperty("router", out var r) ? r.Clone() : null,
            q.TryGetProperty("note", out var note) ? note.GetString() ?? "" : "")).ToList();
    }

    /// <summary>
    /// 假理解模型：從理解步驟收到的內容取出「【問題】」區塊，回傳題庫裡那一題的 router JSON。
    /// 題庫裡沒有這題（或這題沒有 router）時回 null＝理解失敗。
    /// </summary>
    public static Func<string, string?> FakeRouter(IReadOnlyList<BankQuestion> bank) => user =>
    {
        var m = Regex.Match(user, @"【問題】\r?\n(.*?)\r?\n\r?\n【可用系所】", RegexOptions.Singleline);
        var text = m.Success ? m.Groups[1].Value.Trim() : "";
        return bank.FirstOrDefault(q => q.Question == text)?.RouterJson();
    };

    /// <summary>
    /// 假回答模型：把資料區塊每一段的編號都標上（等於一個守規矩的模型）。
    /// 沒有任何資料段落時回 null。
    /// </summary>
    public static string? CiteEverything(string user)
    {
        var nos = Regex.Matches(user, @"^\[S(\d+)\] ", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
        return nos.Count == 0 ? null : "依規定回答如下：" + string.Concat(nos.Select(n => $"[S{n}]")) + "。";
    }

    /// <summary>捏造出處的次數：回答與出處清單裡，有幾個不在知識索引裡、或和回答模式不符的出處。</summary>
    public static int Fabricated(ChatResult r, KnowledgeIndex index)
    {
        var byId = index.Chunks.ToDictionary(c => c.Id);
        var n = 0;
        var chunks = new List<KnowledgeChunk>();
        foreach (var c in r.Citations)
        {
            if (byId.TryGetValue(c.ArticleId, out var k) && k.Cite == c.Cite) chunks.Add(k);
            else n++;
        }
        if (r.Kind != ChatKinds.Answer) return n + (r.Citations.Count > 0 ? 1 : 0);

        if (r.Mode == ChatModes.Llm)
        {
            // LLM 模式：回答裡只有 [1]、[2]… 這種編號，且都對得到出處清單；不可殘留 [S#]
            var nums = Regex.Matches(r.Answer, @"\[(\d+)\]").Select(m => int.Parse(m.Groups[1].Value)).ToList();
            if (r.Citations.Count == 0 || nums.Count == 0 || nums.Any(x => x < 1 || x > r.Citations.Count) || Regex.IsMatch(r.Answer, @"\[S\d+\]")) n++;
        }
        else
        {
            // 摘錄模式的出處以「【段落標示】」標在每段原文前面
            foreach (Match m in Regex.Matches(r.Answer, @"【(.+?)】"))
                if (!chunks.Any(c => c.Cite == m.Groups[1].Value)) n++;
        }
        return n;
    }

    /// <summary>檢查一則結果是否符合期望：回傳 null 表示通過，否則說明哪裡不對。</summary>
    public static string? Check(BankQuestion q, ChatResult r, string expectedKind, string[] expectedIds, KnowledgeIndex index)
    {
        var got = string.Join(",", r.Citations.Select(c => c.ArticleId));
        var problems = new List<string>();
        if (r.Kind != expectedKind) problems.Add($"期望 kind={expectedKind}，實際 {r.Kind}");
        if (expectedKind == ChatKinds.Answer)
        {
            var missing = expectedIds.Where(id => r.Citations.All(c => c.ArticleId != id)).ToList();
            if (missing.Count > 0) problems.Add($"出處缺少 {string.Join(",", missing)}（實際 [{got}]）");
        }
        else if (r.Citations.Count > 0)
        {
            problems.Add($"不應有出處（實際 [{got}]）");
        }
        if (expectedKind == ChatKinds.Redirect && r.RedirectTo != ChatService.RedirectTo) problems.Add("沒有導向進度頁");
        if (expectedKind == ChatKinds.Clarify && q.Need is not null && r.Kind == ChatKinds.Clarify && r.Clarify?.Need != q.Need)
            problems.Add($"反問種類期望 {q.Need}，實際 {r.Clarify?.Need}");
        var fab = Fabricated(r, index);
        if (fab > 0) problems.Add($"捏造出處 {fab} 個");
        return problems.Count == 0 ? null : $"{q.Id} 「{q.Question}」" + string.Join("；", problems);
    }

    /// <summary>從 ChatService 的 Debug 紀錄取出檢索最高分與是否屬於課業範圍；沒有檢索（例如被導向或引導）回 null。</summary>
    public static (double Top, bool InDomain)? TopScoreOf(IEnumerable<(Microsoft.Extensions.Logging.LogLevel Level, string Message)> entries)
    {
        var m = entries.Select(e => Regex.Match(e.Message, @"最高分 ([0-9.]+)，課業範圍 (True|False)")).LastOrDefault(x => x.Success);
        return m is null ? null : (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), m.Groups[2].Value == "True");
    }

    /// <summary>從 ChatService 的 Debug 紀錄取出科目表比例（科目表段落最高分占全體最高分的比例）；沒有紀錄回 null。</summary>
    public static double? CurriculumRatioOf(IEnumerable<(Microsoft.Extensions.Logging.LogLevel Level, string Message)> entries)
    {
        var m = entries.Select(e => Regex.Match(e.Message, @"科目表比例 ([0-9.]+)")).LastOrDefault(x => x.Success);
        return m is null ? null : double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }
}
