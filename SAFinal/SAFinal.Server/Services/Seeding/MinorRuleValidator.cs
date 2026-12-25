namespace SAFinal.Server.Services.Seeding;

/// <summary>一份輔系規則的自洽檢查結果：Errors 有內容代表整份檔案不匯入；Warnings 只記錄。</summary>
public sealed record MinorRuleCheck(List<string> Errors, List<string> Warnings);

/// <summary>
/// 輔系規則自洽檢查（純函式，add-on-study「輔系規則的建置與核對」）：
/// 必修學分加各選修群組能達到至少修習學分、群組 M ≤ N、替代指向存在的必修、同版本課名不重複。
/// 必修學分加各群組最低學分超過至少學分時只警告（原表可能就是這樣寫）。
/// </summary>
public static class MinorRuleValidator
{
    private const decimal Tolerance = 0.001m;

    public static MinorRuleCheck Validate(MinorRuleJson rule)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        void E(string m) => errors.Add($"{rule.Department} {rule.ApplicationYear}：{m}");
        void W(string m) => warnings.Add($"{rule.Department} {rule.ApplicationYear}：{m}");

        if (string.IsNullOrWhiteSpace(rule.Department)) E("缺少加修學系");
        if (rule.ApplicationYear <= 0) E("申請學年度無效");
        if (rule.MinCredits <= 0) E("至少修習學分必須大於 0");

        // 同版本課名不重複（必修與各群組合併檢查）
        var names = rule.Required.Select(c => c.Name.Trim()).Concat(rule.Groups.SelectMany(g => g.Courses.Select(c => c.Name.Trim()))).ToList();
        foreach (var dup in names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key)) E($"課名「{dup}」重複出現");
        foreach (var n in names.Where(string.IsNullOrWhiteSpace).Take(1)) E("有課程缺少課名");

        // 必修編號不可空白或重複；替代科目須指向存在的必修
        var codes = rule.Required.Select(r => r.Code.Trim()).ToList();
        if (codes.Any(string.IsNullOrEmpty)) E("必修缺少編號");
        foreach (var dup in codes.Where(c => c.Length > 0).GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key)) E($"必修編號「{dup}」重複");
        var codeSet = codes.ToHashSet();
        foreach (var s in rule.Substitutions.Where(s => !codeSet.Contains(s.RequiredCode.Trim())))
            E($"替代科目「{s.Name}」指向不存在的必修「{s.RequiredCode}」");
        if (rule.Required.Any(r => r.Credits <= 0) || rule.Groups.Any(g => g.Courses.Any(c => c.Credits <= 0))) E("課程學分必須大於 0");

        // 群組：M ≤ N、學分群組的課程學分合計要夠
        var reachable = rule.Required.Sum(r => r.Credits);     // 能修到的最高學分
        var minimum = rule.Required.Sum(r => r.Credits);       // 必修加各群組最低學分
        foreach (var g in rule.Groups)
        {
            if (g.Kind == "courses")
            {
                if (g.Min < 1 || g.Min > g.Courses.Count || g.Min != decimal.Truncate(g.Min))
                    E($"群組「{g.Name}」要修 {g.Min} 門，但只有 {g.Courses.Count} 門課");
                var take = (int)Math.Clamp(g.Min, 0, g.Courses.Count);
                reachable += g.Courses.Select(c => c.Credits).OrderDescending().Take(take).Sum();
                minimum += g.Courses.Select(c => c.Credits).Order().Take(take).Sum();
            }
            else if (g.Kind == "credits")
            {
                var total = g.Courses.Sum(c => c.Credits);
                if (total < g.Min) E($"群組「{g.Name}」課程學分合計 {total} 小於任選 {g.Min} 學分");
                reachable += total;
                minimum += g.Min;
            }
            else E($"群組「{g.Name}」的方式「{g.Kind}」無效（只能是 credits 或 courses）");
        }
        if (reachable + Tolerance < rule.MinCredits) E($"必修加選修群組最多只能修到 {reachable} 學分，達不到至少修習 {rule.MinCredits} 學分");
        if (minimum > rule.MinCredits + Tolerance) W($"必修加各群組最低學分 {minimum} 大於至少修習 {rule.MinCredits} 學分");
        return new MinorRuleCheck(errors, warnings);
    }

    /// <summary>整個檔案：每份規則各檢查，另外檢查（學系, 學年度）不重複。</summary>
    public static MinorRuleCheck ValidateAll(IEnumerable<MinorRuleJson> rules)
    {
        var list = rules.ToList();
        var errors = new List<string>();
        var warnings = new List<string>();
        foreach (var r in list)
        {
            var c = Validate(r);
            errors.AddRange(c.Errors);
            warnings.AddRange(c.Warnings);
        }
        foreach (var dup in list.GroupBy(r => (r.Department, r.ApplicationYear)).Where(g => g.Count() > 1))
            errors.Add($"{dup.Key.Department} {dup.Key.ApplicationYear}：同一個學年度有 {dup.Count()} 份規則");
        return new MinorRuleCheck(errors, warnings);
    }
}
