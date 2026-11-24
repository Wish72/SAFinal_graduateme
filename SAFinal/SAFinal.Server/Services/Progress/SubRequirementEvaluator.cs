namespace SAFinal.Server.Services.Progress;

/// <summary>系選修限制條件的候選課程：已通過且去重保留的那一筆、採計規則已確認、歸在系選修的本系課程。Tags 是標記集合 {Domain} ∪ Tags。</summary>
public sealed record SubCandidate(string CourseName, decimal Credits, IReadOnlySet<string> Tags);

/// <summary>一項限制條件的判定結果。UnmetNote 只在未達時有值（條件明細用）；CategoryNote 是未達時加進類別備註的一行。</summary>
public sealed record SubEvaluation(string Key, string Name, decimal Required, decimal Confirmed, bool Met, string? Note, string? UnmetNote, string? CategoryNote);

/// <summary>
/// 選修限制條件的判定（credit-progress「類別的選修限制條件」；ARCHITECTURE 3.3）。純函式。
/// 只計候選課程：他系、修習中、待確認的學分都不在候選內（BR-03）。三種條件：
/// 單一領域至少 X 學分（key domain:&lt;領域&gt;）、領域任選（key pick:&lt;名稱&gt;）、門數條件（key count:&lt;名稱&gt;）。
/// 條件同時有 MinCredits 與 MinCourses 時兩種各出一項。
/// </summary>
public static class SubRequirementEvaluator
{
    public const string DomainKeyPrefix = "domain:";
    public const string PickKeyPrefix = "pick:";
    public const string CountKeyPrefix = "count:";
    /// <summary>多領域課程的分配方式枚舉上限；超過改用貪婪法（結果只會少算、不會多算）。</summary>
    public const int MaxEnumeration = 4096;

    public static List<SubEvaluation> Evaluate(IReadOnlyList<SubRequirementSnapshot> subs, IReadOnlyList<SubCandidate> candidates)
    {
        var result = new List<SubEvaluation>();
        foreach (var sr in subs)
        {
            var pool = sr.Domains.Distinct().ToList();
            if (pool.Count == 0) continue;   // 沒有領域的條件無法判定（規則檔自洽檢查會擋下，這裡只是防呆）
            if (sr.MinCredits is { } minCredits)
                result.Add(pool.Count == 1 && sr.Pick == 1 ? Single(sr, pool[0], minCredits, candidates) : Pick(sr, pool, minCredits, candidates));
            if (sr.MinCourses is { } minCourses)
                result.Add(Count(sr, pool, minCourses, candidates));
        }
        return result;
    }

    private static string Fmt(decimal v) => TermOrder.Fmt(v);
    private static string En(string zh) => Msg.DataOrSame(zh);

    // 單一領域至少 X 學分：key、名稱、英文與備註維持醫管既有寫法
    private static SubEvaluation Single(SubRequirementSnapshot sr, string domain, decimal min, IReadOnlyList<SubCandidate> candidates)
    {
        var done = candidates.Where(c => c.Tags.Contains(domain)).Sum(c => c.Credits);
        var met = done >= min;
        var name = sr.Name == domain + "至少"
            ? Msg.T(sr.Name, $"{En(domain)} (minimum)")
            : Msg.T(sr.Name, En(sr.Name));
        var lack = Fmt(min - done);
        var unmet = met ? null : Msg.T($"{domain}尚缺 {lack} 學分", $"{En(domain)} is short by {lack} credits");
        return new SubEvaluation(DomainKeyPrefix + domain, name, min, done, met, null, unmet, unmet);
    }

    // 領域任選：至少 Pick 個領域各達 MinCredits
    private static SubEvaluation Pick(SubRequirementSnapshot sr, List<string> pool, decimal min, IReadOnlyList<SubCandidate> candidates)
    {
        var totals = AssignDomains(pool, min, candidates);
        var reached = pool.Count(d => totals[d] >= min);
        var met = reached >= sr.Pick;
        var perDomain = Msg.T("各領域已確認學分：", "Confirmed credits by domain: ")
                        + string.Join(Msg.T("、", ", "), pool.Select(d => Msg.T($"{d} {Fmt(totals[d])}", $"{En(d)} {Fmt(totals[d])}")));
        string? unmet = null;
        if (!met)
        {
            var needMore = sr.Pick - reached;
            var closest = pool.Where(d => totals[d] < min).OrderByDescending(d => totals[d]).First();   // 同分取清單中較前面的
            var gap = Fmt(min - totals[closest]);
            unmet = Msg.T(
                $"還需 {needMore} 個領域達 {Fmt(min)} 學分；最接近：{closest} {Fmt(totals[closest])} 學分，尚缺 {gap} 學分",
                $"needs {needMore} more domain(s) with at least {Fmt(min)} credits; closest: {En(closest)} {Fmt(totals[closest])} credits, {gap} short");
        }
        var note = unmet is null ? perDomain : perDomain + Msg.T("；", "; ") + unmet;
        var catNote = unmet is null ? null : Msg.T($"{sr.Name}未達：{unmet}", $"{En(sr.Name)} not met: {unmet}");
        // confirmed 是達標領域數；超過 Pick 的部分不顯示（3／2 會讓人誤會）
        return new SubEvaluation(PickKeyPrefix + sr.Name, Msg.T(sr.Name, En(sr.Name)), sr.Pick, Math.Min(reached, sr.Pick), met, note, unmet, catNote);
    }

    // 門數條件：池中標記的課程至少 MinCourses 門；受上限的標記最多計入 MaxCourses 門
    private static SubEvaluation Count(SubRequirementSnapshot sr, List<string> pool, int minCourses, IReadOnlyList<SubCandidate> candidates)
    {
        var caps = sr.Caps.GroupBy(c => c.Domain).ToDictionary(g => g.Key, g => g.Last().MaxCourses);
        var used = new Dictionary<string, int>();
        var counted = 0;
        foreach (var c in candidates)
        {
            var hit = pool.Where(c.Tags.Contains).ToList();
            if (hit.Count == 0) continue;
            // 同時有不受上限與受上限標記的課，優先算進不受上限的
            if (hit.Any(d => !caps.ContainsKey(d))) { counted++; continue; }
            var d0 = hit[0];
            if (used.GetValueOrDefault(d0) < caps[d0]) { used[d0] = used.GetValueOrDefault(d0) + 1; counted++; }
        }
        var met = counted >= minCourses;
        string? unmet = null;
        if (!met)
        {
            var capText = caps.Count == 0 ? "" : Msg.T("；", "; ") + string.Join(Msg.T("；", "; "),
                caps.Select(kv => Msg.T($"{kv.Key}最多計入 {kv.Value} 門", $"{En(kv.Key)} counts for at most {kv.Value} course(s)")));
            var need = minCourses - counted;
            unmet = Msg.T($"尚需 {need} 門", $"needs {need} more course(s)") + capText;
        }
        var catNote = unmet is null ? null : Msg.T($"{sr.Name}未達：{unmet}", $"{En(sr.Name)} not met: {unmet}");
        return new SubEvaluation(CountKeyPrefix + sr.Name, Msg.T(sr.Name, En(sr.Name)), minCourses, counted, met, unmet, unmet, catNote);
    }

    /// <summary>
    /// 把候選課程分配到池中的領域，回傳各領域學分。只屬於池中一個領域的課固定計入；屬於多個領域的課枚舉所有分配，
    /// 目標依序是達標領域數最多、其次各領域 min(學分, X) 的總和最大；組合數超過 <see cref="MaxEnumeration"/> 改用貪婪法。
    /// </summary>
    internal static Dictionary<string, decimal> AssignDomains(IReadOnlyList<string> pool, decimal x, IReadOnlyList<SubCandidate> candidates)
    {
        var index = pool.Select((d, i) => (d, i)).ToDictionary(t => t.d, t => t.i);
        var fixedTotals = new decimal[pool.Count];
        var multi = new List<(decimal Credits, int[] Hits)>();
        foreach (var c in candidates)
        {
            var hits = pool.Where(c.Tags.Contains).Select(d => index[d]).ToArray();
            if (hits.Length == 1) fixedTotals[hits[0]] += c.Credits;
            else if (hits.Length > 1) multi.Add((c.Credits, hits));
        }

        long combos = 1;
        foreach (var m in multi)
        {
            combos *= m.Hits.Length;
            if (combos > MaxEnumeration) break;
        }
        var totals = combos <= MaxEnumeration ? Enumerate(fixedTotals, multi, x) : Greedy(fixedTotals, multi, x);
        return pool.Select((d, i) => (d, total: totals[i])).ToDictionary(t => t.d, t => t.total);
    }

    private static (int Reached, decimal Score) Score(decimal[] totals, decimal x)
    {
        int reached = 0; decimal score = 0;
        foreach (var t in totals) { if (t >= x) reached++; score += Math.Min(t, x); }
        return (reached, score);
    }

    private static decimal[] Enumerate(decimal[] fixedTotals, List<(decimal Credits, int[] Hits)> multi, decimal x)
    {
        var cur = (decimal[])fixedTotals.Clone();
        var best = (decimal[])fixedTotals.Clone();
        var bestScore = (Reached: -1, Score: -1m);

        void Walk(int i)
        {
            if (i == multi.Count)
            {
                var s = Score(cur, x);
                if (s.Reached > bestScore.Reached || (s.Reached == bestScore.Reached && s.Score > bestScore.Score))
                {
                    bestScore = s;
                    Array.Copy(cur, best, cur.Length);
                }
                return;
            }
            foreach (var d in multi[i].Hits)
            {
                cur[d] += multi[i].Credits;
                Walk(i + 1);
                cur[d] -= multi[i].Credits;
            }
        }
        Walk(0);
        return best;
    }

    // 貪婪法：學分大的課先放，逐門放進目前尚未達標且缺最多的領域（都已達標就放第一個）；這是一種合法的分配，所以只會少算、不會多算
    private static decimal[] Greedy(decimal[] fixedTotals, List<(decimal Credits, int[] Hits)> multi, decimal x)
    {
        var totals = (decimal[])fixedTotals.Clone();
        foreach (var (credits, hits) in multi.OrderByDescending(m => m.Credits))
        {
            var open = hits.Where(d => totals[d] < x).OrderByDescending(d => x - totals[d]).ToList();
            totals[open.Count > 0 ? open[0] : hits[0]] += credits;
        }
        return totals;
    }
}
