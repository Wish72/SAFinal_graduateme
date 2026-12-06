using System.Text;
using System.Text.RegularExpressions;

namespace SAFinal.Server.Services.Chat;

/// <summary>知識段落的來源類型。</summary>
public static class KnowledgeSourceTypes
{
    public const string Regulation = "regulation";
    public const string Curriculum = "curriculum";
    public const string Common = "common";
}

/// <summary>
/// 統一的知識段落（design D1）：法規條文、各系科目表規則、全校共同規則都轉成這個形狀，由同一套索引檢索。
/// Cite 是「段落標示」：全域唯一、固定不變，LLM 只能照抄本次給它的標示（出處驗證靠它）。
/// </summary>
public sealed record KnowledgeChunk(
    string Id,
    string SourceType,
    string Cite,
    string Section,
    string Text,
    IReadOnlyList<string> Topics,
    string SourceName,
    DateOnly? SourceDate = null,
    string? SourceVersion = null,
    string? SourceUrl = null,
    bool Confirmed = true,
    string? PendingReason = null,
    string? Department = null,
    string? Track = null,
    IReadOnlyList<int>? AdmissionYears = null,
    int? YearFrom = null,
    int? YearTo = null,
    string? RegulationCode = null,
    int? ArticleNo = null,
    string? Title = null,
    string? ContentKey = null,
    string? Program = null,
    IReadOnlyDictionary<int, int>? CarriedOver = null)
{
    /// <summary>
    /// 這個段落是否適用某入學年度：科目表段落看 AdmissionYears 集合；全校共同段落看 YearFrom／YearTo（null 為不設限）；
    /// 法規段落不分年度，一律適用。
    /// </summary>
    public bool AppliesTo(int year) =>
        AdmissionYears is not null ? AdmissionYears.Contains(year)
        : (YearFrom is null || year >= YearFrom) && (YearTo is null || year <= YearTo);

    /// <summary>參與計分的文字開頭：法規沿用條文標題（維持原本的計分），其他段落用段落標示（含系所與年度，讓「資管系 114」這類字眼能命中）。</summary>
    internal string IndexTitle => SourceType == KnowledgeSourceTypes.Regulation ? Title ?? "" : Cite;
}

public sealed record SearchHit(KnowledgeChunk Chunk, double Score);

/// <summary>檢索結果。Relevant=false 表示相關度低於門檻或與課業規定無關（BR-06②）。</summary>
public sealed record SearchResult(bool Relevant, IReadOnlyList<SearchHit> Hits, double TopScore, bool InDomain);

/// <summary>
/// 知識檢索（FR-09、BR-06、QR-04）。二元字組索引，計分 = 問題字組的 IDF 加權重疊 + 同義詞擴充 + topics 命中。
/// 不依賴外部服務；LLM 只負責理解問題與把檢索到的段落整理成答案。
/// </summary>
public sealed class KnowledgeIndex
{
    // 門檻值（任務 4.1 重新校正，過程見 ARCHITECTURE 3.6 第 13 點）：完整索引下，60 題題庫有答案或需反問的題目最高分最低 9.0，
    // 課業範圍內但資料沒規定的探測題最高 3.5，取中間偏上的 6.5（只有法規時的舊校正值也是 6.5，兩側間距 2.5～3.0）。
    public const double MinScore = 6.5;
    public const double RelativeCutoff = 0.45;
    public const int DefaultTake = 4;
    private const double K1 = 1.2, B = 0.75;

    // 問題裡的語助詞、疑問詞：含這些字的二元字組不參與計分
    private const string StopChars = "嗎呢吧啊麼嘛了的我你他她請問們哪什怎";

    // 法規裡幾乎每條都有、且常和後面的字黏成假字組的詞（例如「學生轉系」會產生「生轉」），先換成分隔符再切字組
    private static readonly string[] StopPhrases =
        ["學生", "可以", "可不可以", "能不能", "會不會", "有沒有", "是否", "能否", "如何", "一般", "多少", "哪些", "應該", "需要", "幾"];

    // 同義詞群：問題含其中任一詞（不分大小寫），就用群內其他詞擴充檢索（權重較低）
    private static readonly string[][] SynonymGroups =
    [
        ["最少", "最低", "下限", "至少", "不得少於", "不少於"],
        ["最多", "最高", "上限", "至多", "不得超過", "超修"],
        ["最久", "最長", "年限", "期限", "不得超過", "學年"],
        ["學分", "學分數"],
        ["抵免", "抵修", "免修", "扺免"],
        ["選課", "加退選", "加選", "退選", "預選", "加選退選"],
        ["停修", "期中停修", "停修申請"],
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
        ["先修", "擋修", "先修課程", "先修條件", "先修科目"],
        ["通識", "通識課程", "全校通識"],
        ["體育", "軍訓", "全民國防"],
        ["旁聽", "旁聽生"],
        ["複核", "複查", "申訴"],
        ["提前畢業", "成績優異"],

        // design D2：口語簡稱與常見說法。學則第 28 條的用字是「學期學業成績不及格科目之學分數達……二分之一……應令退學」，
        // 所以「二一」要連到這些字，關鍵字檢索才命中；理解步驟失敗時它是退路。
        ["二一", "二分之一", "學期學業成績不及格", "不及格科目之學分數", "應令退學"],
        ["被當", "當掉", "當科", "不及格", "學期學業成績不及格"],
        ["多益", "TOEIC", "多益測驗"],
        ["托福", "TOEFL", "網路托福"],
        ["雅思", "IELTS"],
        ["全民英檢", "GEPT"],
        ["英文門檻", "英文畢業門檻", "英檢", "英語檢測", "英文能力檢定", "英語能力檢定"],
        ["深耕", "深耕學園"],
        ["他系選修", "外系選修", "他系課", "外系課"],
        ["科目表", "必選修科目表", "必選修"],
    ];

    // 問題出現這些詞（不分大小寫）→ 該 topic 的段落加分
    private static readonly (string Topic, string[] Triggers)[] TopicTriggers =
    [
        ("學分上下限", ["每學期", "應修學分", "修課學分", "最少", "最低", "下限", "至少", "最多", "最高", "上限", "超修", "修幾學分", "修多少學分", "學分數"]),
        ("選課", ["選課", "加退選", "加選", "退選", "預選", "衝堂", "先修", "擋修"]),
        ("停修", ["停修"]),
        ("抵免", ["抵免", "抵修", "免修", "扺免"]),
        ("休學復學", ["休學", "復學", "保留入學"]),
        ("退學", ["退學", "開除", "二一"]),
        ("畢業", ["畢業", "學位"]),
        ("成績", ["成績", "及格", "分數", "補考", "考試", "被當", "當掉"]),
        ("重補修", ["重修", "補修", "重補修", "暑修"]),
        ("轉系", ["轉系", "轉所", "轉學"]),
        ("輔系雙主修", ["輔系", "雙主修"]),
        ("請假缺課", ["請假", "缺課", "曠課", "缺席", "缺考"]),
        ("通識", ["通識"]),
        ("體育軍訓", ["體育", "軍訓", "全民國防"]),
        ("校際選課", ["校際", "他校"]),
        ("旁聽", ["旁聽"]),

        // 科目表與全校共同規則段落使用的 topics（design D2）
        ("畢業學分", ["畢業學分", "畢業總學分", "總學分"]),
        ("系選修", ["系選修", "本系選修", "他系選修", "外系選修", "系上選修"]),
        ("必修", ["必修"]),
        ("課程替代", ["替代", "課程替代"]),
        ("科目表", ["科目表", "必選修"]),
        ("深耕", ["深耕"]),
        ("英文門檻", ["英文門檻", "英文畢業", "英檢", "多益", "TOEIC", "托福", "TOEFL", "雅思", "IELTS", "全民英檢", "GEPT", "英文工作坊", "校內英檢", "Linguaskill", "培力英檢"]),
    ];

    private static readonly Regex ChapterLine = new(@"^第[一二三四五六七八九十]+章", RegexOptions.Compiled);

    private readonly KnowledgeChunk[] _chunks;
    private readonly Dictionary<string, int>[] _docTf;   // 每段的字組出現次數
    private readonly double[] _docLen;                    // 每段的字組總數
    private readonly double _avgLen;
    private readonly Dictionary<string, double> _idf = [];
    private readonly Dictionary<string, int> _topicDf = [];
    private readonly Lazy<KnowledgeIndex> _regulationView;

    public IReadOnlyList<KnowledgeChunk> Chunks => _chunks;

    /// <summary>法規的名稱與修正日期（依代碼排序）。</summary>
    public IReadOnlyList<(string Name, DateOnly Amended)> Regulations { get; }

    /// <summary>
    /// 只含法規段落的索引（惰性建立並快取）。IDF 只用法規計算，所以檢索結果與擴充知識來源之前完全相同（測試用；
    /// 課業諮詢流程已改走完整索引，門檻重新校正見 tasks 4.1）。
    /// </summary>
    public KnowledgeIndex RegulationView => _regulationView.Value;

    public KnowledgeIndex(IEnumerable<KnowledgeChunk> chunks)
    {
        _chunks = chunks.Select(c => c with { Text = CleanText(c.Text) }).ToArray();
        _docTf = _chunks.Select(c =>
        {
            var tf = new Dictionary<string, int>();
            foreach (var b in Bigrams($"{c.IndexTitle} {c.Text}")) tf[b] = tf.GetValueOrDefault(b) + 1;
            return tf;
        }).ToArray();
        _docLen = _docTf.Select(t => (double)t.Values.Sum()).ToArray();
        _avgLen = _docLen.Length > 0 ? _docLen.Average() : 1;

        var n = _chunks.Length;
        var df = new Dictionary<string, int>();
        foreach (var tf in _docTf)
            foreach (var b in tf.Keys) df[b] = df.GetValueOrDefault(b) + 1;
        foreach (var (b, c) in df) _idf[b] = Math.Log((n + 1) / (c + 0.5));
        foreach (var c in _chunks)
            foreach (var t in c.Topics.Distinct()) _topicDf[t] = _topicDf.GetValueOrDefault(t) + 1;

        Regulations = _chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Regulation)
            .GroupBy(c => c.RegulationCode ?? "").OrderBy(g => g.Key)
            .Select(g => (g.First().SourceName, g.Max(c => c.SourceDate ?? DateOnly.MinValue))).ToList();

        _regulationView = new Lazy<KnowledgeIndex>(() =>
            _chunks.All(c => c.SourceType == KnowledgeSourceTypes.Regulation)
                ? this
                : new KnowledgeIndex(_chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Regulation)));
    }

    #region 檢索

    /// <summary>問題分析結果：字組權重（原字組 1.0、同義詞擴充 0.6）與命中的 topic。</summary>
    private sealed record Query(Dictionary<string, double> Weights, List<string> Topics, bool InDomain);

    private static bool Has(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);

    private Query Analyze(string question)
    {
        var weights = new Dictionary<string, double>();
        var cleaned = StopPhrases.Aggregate(question, (t, p) => t.Replace(p, " "));
        foreach (var b in Bigrams(cleaned))
            if (!b.Any(StopChars.Contains)) weights[b] = 1.0;

        var inDomain = false;
        foreach (var group in SynonymGroups)
        {
            if (!group.Any(w => Has(question, w))) continue;
            inDomain = true;
            foreach (var word in group)
                foreach (var b in Bigrams(word))
                    weights.TryAdd(b, 0.6);
        }

        var topics = new List<string>();
        foreach (var (topic, triggers) in TopicTriggers)
            if (triggers.Any(t => Has(question, t))) { topics.Add(topic); inDomain = true; }

        return new Query(weights, topics, inDomain);
    }

    private double Score(int i, Query q)
    {
        double s = 0;
        foreach (var (b, w) in q.Weights)
            if (_docTf[i].TryGetValue(b, out var tf))
                // BM25：重複出現的字組有加分但會飽和，長段落依長度打折
                s += w * _idf[b] * tf * (K1 + 1) / (tf + K1 * (1 - B + B * _docLen[i] / _avgLen));

        // 主題標籤：越少段落有的 topic 越有鑑別力
        foreach (var t in q.Topics)
            if (_chunks[i].Topics.Contains(t))
                s += 1.5 * Math.Log((double)_chunks.Length / _topicDf[t]);
        return s;
    }

    // BR-06③：學則與選課辦法對同一件事都有規定時，學則優先。分數接近時靠小幅加成決定先後。
    private static double PriorityFactor(string? code) => code switch { "0600090" => 1.10, "0600027" => 1.04, _ => 1.0 };

    /// <summary>單一問題的檢索（等同 <see cref="SearchMany"/> 只給一組查詢）。</summary>
    public SearchResult Search(string question, int take = DefaultTake, Func<KnowledgeChunk, bool>? filter = null) =>
        SearchMany([question], take, filter);

    /// <summary>
    /// 多組查詢的檢索（design D1）：每組查詢各自計分，同一段取最高分，合併後排序。
    /// 呼叫端負責讓原問題本身一定是其中一組查詢，避免改寫把原意改掉。filter 為 null 表示不限縮。
    /// 任一組查詢屬於課業範圍、且最高分達門檻才算有結果。
    /// </summary>
    public SearchResult SearchMany(IEnumerable<string> queries, int take = DefaultTake, Func<KnowledgeChunk, bool>? filter = null)
    {
        var qs = queries.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Select(Analyze).ToList();
        var inDomain = qs.Any(q => q.InDomain);

        var scored = new List<SearchHit>();
        for (var i = 0; i < _chunks.Length; i++)
        {
            if (filter is not null && !filter(_chunks[i])) continue;
            var best = qs.Count == 0 ? 0 : qs.Max(q => Score(i, q));
            if (best > 0) scored.Add(new SearchHit(_chunks[i], best * PriorityFactor(_chunks[i].RegulationCode)));
        }
        scored = scored.OrderByDescending(h => h.Score).ThenBy(h => h.Chunk.Id, StringComparer.Ordinal).ToList();

        var top = scored.Count > 0 ? scored[0].Score : 0;
        // 與課業規定無關（問題裡沒有任何學分、選課、抵免、學籍相關詞）或分數低於門檻 → 查不到
        if (!inDomain || top < MinScore)
            return new SearchResult(false, [], top, inDomain);

        var hits = scored.Where(h => h.Score >= top * RelativeCutoff).Take(take).ToList();
        return new SearchResult(true, hits, top, true);
    }

    #endregion

    #region 摘錄

    /// <summary>
    /// 取段落裡與問題最相關的部分（約 maxChars 字內）。內容依換行與句號切成小段，先找與問題字組重疊最多的一小段，
    /// 再接著放後面的小段直到字數用完；若內容是「下列情形…：」的列舉，列舉的標題句一律放在最前面，避免只剩斷章取義的項目。
    /// </summary>
    public string ExtractPassage(KnowledgeChunk chunk, string question, int maxChars = 200)
    {
        var q = Analyze(question);
        var units = SplitUnits(chunk.Text);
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
