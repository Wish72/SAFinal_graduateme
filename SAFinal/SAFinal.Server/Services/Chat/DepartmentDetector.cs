using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SAFinal.Server.Services.Chat;

/// <summary>一個已建置的系所或學制（護理學系的學士班與學士後是兩個條目）。Label 是反問選項與系所清單使用的稱呼。</summary>
public sealed record DeptEntry(string Department, string Program, string Label, string? NameEn, IReadOnlyList<string> Terms)
{
    public bool Same(DeptEntry? other) => other is not null && Department == other.Department && Program == other.Program;
}

/// <summary>dept-aliases.json 的一列。</summary>
public sealed record AliasRow(string Department, string Program, IReadOnlyList<string> Aliases, string? NameEn);

/// <summary>
/// 系所別名檔（Data/Seed/dept-aliases.json）的來源，單例。第一次使用時讀檔並快取；讀取失敗不丟例外，回傳空清單
/// （偵測器退回只用科目表裡的系所全名），下一次呼叫會再試。每份知識索引對應一個偵測器，快取在這裡。
/// </summary>
public sealed class DepartmentAliasSource(string? seedDir = null)
{
    private readonly string _path = Path.Combine(seedDir ?? Path.Combine(AppContext.BaseDirectory, "Data", "Seed"), "dept-aliases.json");
    private readonly object _gate = new();
    private IReadOnlyList<AliasRow>? _rows;
    private readonly ConditionalWeakTable<KnowledgeIndex, DepartmentDetector> _detectors = new();

    public IReadOnlyList<AliasRow> Rows
    {
        get
        {
            lock (_gate)
            {
                if (_rows is not null) return _rows;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(_path));
                    var rows = doc.RootElement.GetProperty("departments").EnumerateArray().Select(e => new AliasRow(
                        e.GetProperty("department").GetString()!, e.GetProperty("program").GetString()!,
                        e.GetProperty("aliases").EnumerateArray().Select(a => a.GetString()!).ToList(),
                        e.TryGetProperty("nameEn", out var en) ? en.GetString() : null)).ToList();
                    return _rows = rows;
                }
                catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException)
                {
                    return [];
                }
            }
        }
    }

    /// <summary>某份索引的偵測器（只含該索引已建置科目表的系所）。</summary>
    public DepartmentDetector For(KnowledgeIndex index)
    {
        var rows = Rows;
        // 別名檔讀取失敗（空清單）時不快取，下次再試
        if (rows.Count == 0) return DepartmentDetector.Create(index, rows);
        return _detectors.GetValue(index, i => DepartmentDetector.Create(i, rows));
    }
}

/// <summary>
/// 從文字抓系所、入學年度與修讀方式（design D4）。系所只認已建置科目表的系所；別名比對不分大小寫、最長比對優先
/// （「學士後護理」優先於「護理」、「中醫系」優先於「醫系」），同樣長度取最先出現的。英文字母的別名（AI、英文系名）要整字比對。
/// 入學年度只接受系統有對照的年度。
/// </summary>
public sealed partial class DepartmentDetector
{
    private const string DefaultProgram = "學士班";

    private readonly List<(string Term, DeptEntry Entry)> _terms;

    public IReadOnlyList<DeptEntry> Catalog { get; }

    /// <summary>系統有科目表對照的入學年度（升冪）。</summary>
    public IReadOnlyList<int> SupportedYears { get; }

    private DepartmentDetector(IReadOnlyList<DeptEntry> catalog, IReadOnlyList<int> years)
    {
        Catalog = catalog;
        SupportedYears = years;
        _terms = catalog.SelectMany(e => e.Terms.Select(t => (t, e))).OrderByDescending(x => x.t.Length).ToList();
    }

    public static DepartmentDetector Create(KnowledgeIndex index, IReadOnlyList<AliasRow> rows)
    {
        var cur = index.Chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Curriculum && c.Department is not null).ToList();
        var built = cur.Select(c => (Department: c.Department!, Program: c.Program ?? DefaultProgram)).Distinct().ToList();
        var years = cur.Where(c => c.AdmissionYears is not null).SelectMany(c => c.AdmissionYears!).Distinct().Order().ToList();

        var catalog = new List<DeptEntry>();
        foreach (var (dept, program) in built.OrderBy(b => b.Department, StringComparer.Ordinal).ThenBy(b => b.Program, StringComparer.Ordinal))
        {
            var row = rows.FirstOrDefault(r => r.Department == dept && r.Program == program);
            var terms = new List<string>();
            // 全名一定可用；護理學系的學士班與學士後共用全名，只讓學士班使用（學士後用自己的別名）
            if (program == DefaultProgram) terms.Add(dept);
            if (row is not null)
            {
                terms.AddRange(row.Aliases);
                if (!string.IsNullOrWhiteSpace(row.NameEn))
                {
                    terms.Add(row.NameEn);
                    // 「Information Management」這類去掉 Department of／School of 的寫法
                    var bare = Regex.Replace(row.NameEn, @"^(Department|School) of ", "");
                    if (bare != row.NameEn && bare.Length >= 10) terms.Add(bare);
                }
            }
            var label = program == DefaultProgram ? dept : row?.Aliases.FirstOrDefault(a => a.Contains(program, StringComparison.Ordinal)) ?? $"{dept}（{program}）";
            catalog.Add(new DeptEntry(dept, program, label, row?.NameEn, terms.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()));
        }
        return new DepartmentDetector(catalog, years);
    }

    private static bool IsAsciiWord(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9';

    /// <summary>文字中出現的系所；多個時取別名最長的、同長取最先出現的。找不到回 null。</summary>
    public DeptEntry? Detect(string? text) => DetectMatch(text)?.Entry;

    /// <summary>偵測到的系所與它在文字中的位置（Term 是學生實際寫的別名，Pos 為起點）。</summary>
    public sealed record DeptMatch(DeptEntry Entry, string Term, int Pos);

    public DeptMatch? DetectMatch(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        DeptEntry? best = null;
        var bestTerm = "";
        var bestLen = 0;
        var bestPos = int.MaxValue;
        foreach (var (term, entry) in _terms)
        {
            if (term.Length < bestLen) break; // 依長度遞減排序，更短的不可能勝出
            var from = 0;
            while (from <= text.Length - term.Length)
            {
                var pos = text.IndexOf(term, from, StringComparison.OrdinalIgnoreCase);
                if (pos < 0) break;
                from = pos + 1;
                // 英文字母的別名要整字比對（避免 email 裡的 ai 被當成 AI 系）
                if (IsAsciiWord(term[0]) && pos > 0 && IsAsciiWord(text[pos - 1])) continue;
                var end = pos + term.Length;
                if (IsAsciiWord(term[^1]) && end < text.Length && IsAsciiWord(text[end])) continue;
                if (term.Length > bestLen || (term.Length == bestLen && pos < bestPos))
                {
                    best = entry; bestTerm = term; bestLen = term.Length; bestPos = pos;
                }
                break; // 同一個別名只需要最先出現的位置
            }
        }
        return best is null ? null : new DeptMatch(best, bestTerm, bestPos);
    }

    /// <summary>把請求參數或理解模型給的系所名稱對照到已建置系所：先完全相等（全名、別名、英文名），再當成一段文字偵測。對照不到回 null。</summary>
    public DeptEntry? Resolve(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var n = name.Trim();
        foreach (var e in Catalog)
            if (e.Terms.Any(t => string.Equals(t, n, StringComparison.OrdinalIgnoreCase)) || string.Equals(e.Label, n, StringComparison.OrdinalIgnoreCase))
                return e;
        // 只有系所全名（沒指定學制）時，優先學士班
        return Detect(n);
    }

    [GeneratedRegex(@"(?<![0-9])(1[0-3][0-9])\s*(?:學年度|學年|年度|年入學|級|入學)")]
    private static partial Regex YearZh();

    [GeneratedRegex(@"大[一1]\s*(?:是|在|為)?\s*(1[0-3][0-9])(?![0-9])")]
    private static partial Regex YearFreshman();

    [GeneratedRegex(@"(?:admission year|admitted(?: in)?|class of|entered(?: in)?|enrolled(?: in)?|entering|AY)\s*(?:the\s*)?(?:academic year\s*)?(1[0-3][0-9])(?![0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex YearEn();

    [GeneratedRegex(@"^\s*(1[0-3][0-9])\s*$")]
    private static partial Regex YearOnly();

    // 「資管系 114 單主修」這類沒有寫學年度或入學的三位數；後面接學分、小時、條等單位的不算
    [GeneratedRegex(@"(?<![0-9第])(1[0-3][0-9])(?![0-9])(?!\s*(?:學分|小時|分|條|門|週|周|天|年級|個|堂|人|次|年))")]
    private static partial Regex YearBare();

    /// <summary>文字中的入學年度（「114 學年度」「114 入學」「大一 115」「114級」，或整句只有三位數）；不在系統支援範圍的年度視為沒有。</summary>
    public int? DetectYear(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        foreach (var re in new[] { YearZh(), YearFreshman(), YearEn(), YearOnly(), YearBare() })
            foreach (Match m in re.Matches(text))
                if (int.Parse(m.Groups[1].Value) is var y && SupportedYears.Contains(y))
                    return y;
        return null;
    }

    /// <summary>學生寫了單主修或雙主修（中醫學系有兩種修讀方式的科目表）；沒寫回 null。</summary>
    public static string? DetectStudyMode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var single = text.IndexOf("單主修", StringComparison.Ordinal);
        var dual = text.IndexOf("雙主修", StringComparison.Ordinal);
        if (single < 0 && dual < 0) return null;
        if (single < 0) return "雙主修";
        if (dual < 0) return "單主修";
        return single < dual ? "單主修" : "雙主修";
    }
}
