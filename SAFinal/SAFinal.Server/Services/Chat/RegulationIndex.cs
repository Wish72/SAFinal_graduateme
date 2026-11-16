using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Chat;

/// <summary>檢索用的條文資料（與資料庫、regulations.json 脫鉤，方便測試）。</summary>
public sealed record RegulationArticleData(
    string Id, string RegulationCode, string RegulationName, DateOnly AmendedOn, int ArticleNo,
    string? Title, string Cite, IReadOnlyList<string> Topics, string Text);

public sealed record SearchHit(RegulationArticleData Article, double Score);

/// <summary>檢索結果。Relevant=false 表示相關度低於門檻或與課業規定無關（BR-06②）。</summary>
public sealed record SearchResult(bool Relevant, IReadOnlyList<SearchHit> Hits, double TopScore, bool InDomain);

/// <summary>
/// 條文檢索（FR-09、BR-06、QR-04）。二元字組索引，計分 = 問題字組的 IDF 加權重疊 + 同義詞擴充 + topics 命中。
/// 不依賴外部服務；LLM 只負責把檢索到的條文整理成答案。
/// </summary>
public sealed class RegulationIndex
{
    // 門檻值依 chat-question-bank.json 的 30 題與另外幾題「有學分、選課等字眼但法規沒規定」的探測題實測調整：
    // 有答案的題目最高分最低約 8.7；沒規定的探測題最高分約 3～6；取 6.5。
    public const double MinScore = 6.5;
    public const double RelativeCutoff = 0.45;
    public const int DefaultTake = 4;
    private const double K1 = 1.2, B = 0.75;

    // 問題裡的語助詞、疑問詞：含這些字的二元字組不參與計分
    private const string StopChars = "嗎呢吧啊麼嘛了的我你他她請問們哪什怎";

    // 法規裡幾乎每條都有、且常和後面的字黏成假字組的詞（例如「學生轉系」會產生「生轉」），先換成分隔符再切字組
    private static readonly string[] StopPhrases =
        ["學生", "可以", "可不可以", "能不能", "會不會", "有沒有", "是否", "能否", "如何", "一般", "多少", "哪些", "應該", "需要", "幾"];

    // 同義詞群：問題含其中任一詞，就用群內其他詞擴充檢索（權重較低）
    private static readonly string[][] SynonymGroups =
    [
        ["最少", "最低", "下限", "至少", "不得少於", "不少於"],
        ["最多", "最高", "上限", "至多", "不得超過", "超修"],
        ["最久", "最長", "年限", "期限", "不得超過", "學年"],
        ["學分", "學分數"],
        ["抵免", "抵修", "免修", "扺免"],
        ["選課", "加退選", "加選", "退選", "預選"],
        ["停修", "期中停修"],
        ["休學", "保留入學"],
        ["復學", "休學期滿"],
        ["退學", "令退學", "開除學籍"],
        ["畢業", "畢業學分", "修業期滿"],
        ["及格", "不及格", "成績", "分數", "補考"],
        ["重修", "補修", "重補修", "再修", "重複修習"],
        ["暑修", "暑期", "暑期授課"],
        ["延畢", "延長修業", "修業年限"],
        ["曠課", "缺課", "缺席", "請假"],
        ["轉系", "轉所"],
        ["輔系", "雙主修", "加修"],
        ["衝堂", "衝突"],
        ["先修", "擋修", "先修課程", "先修條件"],
        ["通識", "通識課程", "全校通識"],
        ["體育", "軍訓", "全民國防"],
        ["旁聽", "旁聽生"],
        ["複核", "複查", "申訴"],
        ["提前畢業", "成績優異"],
    ];

    // 問題出現這些詞 → 該 topic 的條文加分
    private static readonly (string Topic, string[] Triggers)[] TopicTriggers =
    [
        ("學分上下限", ["每學期", "應修學分", "修課學分", "最少", "最低", "下限", "至少", "最多", "最高", "上限", "超修", "修幾學分", "修多少學分", "學分數"]),
        ("選課", ["選課", "加退選", "加選", "退選", "預選", "衝堂", "先修", "擋修"]),
        ("停修", ["停修"]),
        ("抵免", ["抵免", "抵修", "免修", "扺免"]),
        ("休學復學", ["休學", "復學", "保留入學"]),
        ("退學", ["退學", "開除"]),
        ("畢業", ["畢業", "學位"]),
        ("成績", ["成績", "及格", "分數", "補考", "考試"]),
        ("重補修", ["重修", "補修", "重補修", "暑修"]),
        ("轉系", ["轉系", "轉所", "轉學"]),
        ("輔系雙主修", ["輔系", "雙主修"]),
        ("請假缺課", ["請假", "缺課", "曠課", "缺席", "缺考"]),
        ("通識", ["通識"]),
        ("體育軍訓", ["體育", "軍訓", "全民國防"]),
        ("校際選課", ["校際", "他校"]),
        ("旁聽", ["旁聽"]),
    ];

    private static readonly Regex ChapterLine = new(@"^第[一二三四五六七八九十]+章", RegexOptions.Compiled);

    private readonly RegulationArticleData[] _articles;
    private readonly Dictionary<string, int>[] _docTf;   // 每條文的字組出現次數
    private readonly double[] _docLen;                    // 每條文的字組總數
    private readonly double _avgLen;
    private readonly Dictionary<string, double> _idf = [];
    private readonly Dictionary<string, int> _topicDf = [];

    public IReadOnlyList<RegulationArticleData> Articles => _articles;

    /// <summary>三份法規的名稱與修正日期（依代碼排序）。</summary>
    public IReadOnlyList<(string Name, DateOnly Amended)> Regulations { get; }

    public RegulationIndex(IEnumerable<RegulationArticleData> articles)
    {
        _articles = articles.Select(a => a with { Text = CleanText(a.Text) }).ToArray();
        _docTf = _articles.Select(a =>
        {
            var tf = new Dictionary<string, int>();
            foreach (var b in Bigrams($"{a.Title} {a.Text}")) tf[b] = tf.GetValueOrDefault(b) + 1;
            return tf;
        }).ToArray();
        _docLen = _docTf.Select(t => (double)t.Values.Sum()).ToArray();
        _avgLen = _docLen.Average();

        var n = _articles.Length;
        var df = new Dictionary<string, int>();
        foreach (var tf in _docTf)
            foreach (var b in tf.Keys) df[b] = df.GetValueOrDefault(b) + 1;
        foreach (var (b, c) in df) _idf[b] = Math.Log((n + 1) / (c + 0.5));
        foreach (var a in _articles)
            foreach (var t in a.Topics.Distinct()) _topicDf[t] = _topicDf.GetValueOrDefault(t) + 1;

        Regulations = _articles.GroupBy(a => a.RegulationCode).OrderBy(g => g.Key)
            .Select(g => (g.First().RegulationName, g.Max(a => a.AmendedOn))).ToList();
    }

    #region 載入

    private sealed class RegFile { public List<RegItem> Articles { get; set; } = []; }
    private sealed class RegItem
    {
        public string Id { get; set; } = "";
        public string Regulation { get; set; } = "";
        public string Code { get; set; } = "";
        public DateOnly Amended { get; set; }
        public int Article { get; set; }
        public string? Title { get; set; }
        public string Cite { get; set; } = "";
        public List<string> Topics { get; set; } = [];
        public string Text { get; set; } = "";
    }

    /// <summary>從 regulations.json 載入（測試使用）。</summary>
    public static RegulationIndex FromJsonFile(string path)
    {
        var file = JsonSerializer.Deserialize<RegFile>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("regulations.json 格式不正確");
        return new RegulationIndex(file.Articles.Select(a =>
            new RegulationArticleData(a.Id, a.Code, a.Regulation, a.Amended, a.Article, a.Title, a.Cite, a.Topics, a.Text)));
    }

    public static async Task<RegulationIndex> FromDatabaseAsync(SAFinalContext db, CancellationToken ct = default)
    {
        var rows = await db.RegulationArticles.AsNoTracking().OrderBy(a => a.Id).ToListAsync(ct);
        return new RegulationIndex(rows.Select(a => new RegulationArticleData(
            a.Id, a.RegulationCode, a.RegulationName, a.AmendedOn, a.ArticleNo, a.Title, a.Cite,
            JsonSerializer.Deserialize<List<string>>(a.TopicsJson) ?? [], a.Text)));
    }

    #endregion

    #region 檢索

    /// <summary>問題分析結果：字組權重（原字組 1.0、同義詞擴充 0.6）與命中的 topic。</summary>
    private sealed record Query(Dictionary<string, double> Weights, List<string> Topics, bool InDomain);

    private Query Analyze(string question)
    {
        var weights = new Dictionary<string, double>();
        var cleaned = StopPhrases.Aggregate(question, (t, p) => t.Replace(p, " "));
        foreach (var b in Bigrams(cleaned))
            if (!b.Any(StopChars.Contains)) weights[b] = 1.0;

        var inDomain = false;
        foreach (var group in SynonymGroups)
        {
            if (!group.Any(question.Contains)) continue;
            inDomain = true;
            foreach (var word in group)
                foreach (var b in Bigrams(word))
                    weights.TryAdd(b, 0.6);
        }

        var topics = new List<string>();
        foreach (var (topic, triggers) in TopicTriggers)
            if (triggers.Any(question.Contains)) { topics.Add(topic); inDomain = true; }

        return new Query(weights, topics, inDomain);
    }

    private double Score(int i, Query q)
    {
        double s = 0;
        foreach (var (b, w) in q.Weights)
            if (_docTf[i].TryGetValue(b, out var tf))
                // BM25：重複出現的字組有加分但會飽和，長條文依長度打折
                s += w * _idf[b] * tf * (K1 + 1) / (tf + K1 * (1 - B + B * _docLen[i] / _avgLen));

        // 主題標籤：越少條文有的 topic 越有鑑別力
        foreach (var t in q.Topics)
            if (_articles[i].Topics.Contains(t))
                s += 1.5 * Math.Log((double)_articles.Length / _topicDf[t]);
        return s;
    }

    // BR-06③：學則與選課辦法對同一件事都有規定時，學則優先。分數接近時靠小幅加成決定先後。
    private static double PriorityFactor(string code) => code switch { "0600090" => 1.10, "0600027" => 1.04, _ => 1.0 };

    public SearchResult Search(string question, int take = DefaultTake)
    {
        var q = Analyze(question);
        var scored = Enumerable.Range(0, _articles.Length)
            .Select(i => new SearchHit(_articles[i], Score(i, q) * PriorityFactor(_articles[i].RegulationCode)))
            .Where(h => h.Score > 0)
            .OrderByDescending(h => h.Score).ThenBy(h => h.Article.Id)
            .ToList();

        var top = scored.Count > 0 ? scored[0].Score : 0;
        // 與課業規定無關（問題裡沒有任何學分、選課、抵免、學籍相關詞）或分數低於門檻 → 查不到
        if (!q.InDomain || top < MinScore)
            return new SearchResult(false, [], top, q.InDomain);

        var hits = scored.Where(h => h.Score >= top * RelativeCutoff).Take(take).ToList();
        return new SearchResult(true, hits, top, true);
    }

    #endregion

    #region 摘錄

    /// <summary>
    /// 取條文裡與問題最相關的段落（約 maxChars 字內）。條文依換行與句號切成小段，先找與問題字組重疊最多的一小段，
    /// 再接著放後面的小段直到字數用完；若條文是「下列情形…：」的列舉，列舉的標題句一律放在最前面，避免只剩斷章取義的項目。
    /// </summary>
    public string ExtractPassage(RegulationArticleData article, string question, int maxChars = 200)
    {
        var q = Analyze(question);
        var units = SplitUnits(article.Text);
        if (units.Count == 0) return "";

        double UnitScore(string u)
        {
            double s = 0;
            foreach (var b in Bigrams(u).Distinct())
                if (q.Weights.TryGetValue(b, out var w) && _idf.TryGetValue(b, out var idf)) s += w * idf;
            return s;
        }

        // 列舉標題句（以冒號結尾的第一句）
        var header = units.Count > 1 && units[0].EndsWith('：') ? units[0] : null;
        var first = header is null ? 0 : 1;
        var budget = header is null ? maxChars : maxChars - header.Length - 1;

        var best = first;
        double bestScore = -1;
        for (var i = first; i < units.Count; i++)
        {
            var sc = UnitScore(units[i]);
            if (sc > bestScore) { bestScore = sc; best = i; }
        }

        var picked = new List<string>();
        var len = 0;
        for (var j = best; j < units.Count; j++)
        {
            var add = units[j].Length + (picked.Count > 0 ? 1 : 0);
            if (picked.Count > 0 && len + add > budget) break;
            picked.Add(units[j]);
            len += add;
        }

        var body = Truncate(string.Join("\n", picked), Math.Max(budget, 40));
        if (header is null) return body;
        // 標題句與選中的小段不相連時，中間標上省略
        return best > first ? header + "\n…\n" + body : header + "\n" + body;
    }

    public static string Truncate(string text, int max)
    {
        if (text.Length <= max) return text;
        var cut = text[..max];
        // 盡量斷在標點
        var p = cut.LastIndexOfAny(['。', '；', '：', '\n']);
        if (p > max / 2) return cut[..(p + 1)] + "…";
        return cut + "…";
    }

    private static List<string> SplitUnits(string text)
    {
        var units = new List<string>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            // 太長的一行再依「。」切開
            if (line.Length <= 120) { units.Add(line); continue; }
            var sb = new StringBuilder();
            foreach (var ch in line)
            {
                sb.Append(ch);
                if (ch == '。') { units.Add(sb.ToString()); sb.Clear(); }
            }
            if (sb.Length > 0) units.Add(sb.ToString());
        }
        return units;
    }

    #endregion

    #region 字組

    private static string CleanText(string text) =>
        string.Join("\n", text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !ChapterLine.IsMatch(l)));

    /// <summary>把文字切成連續文字／數字片段，再對每段取相鄰兩字的二元字組。</summary>
    public static IEnumerable<string> Bigrams(string text)
    {
        var run = new StringBuilder();
        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch)) run.Append(char.ToLowerInvariant(ch));
            else
            {
                foreach (var b in RunBigrams(run)) yield return b;
                run.Clear();
            }
        }
        foreach (var b in RunBigrams(run)) yield return b;
    }

    private static IEnumerable<string> RunBigrams(StringBuilder run)
    {
        for (var i = 0; i + 1 < run.Length; i++) yield return run.ToString(i, 2);
    }

    #endregion
}
