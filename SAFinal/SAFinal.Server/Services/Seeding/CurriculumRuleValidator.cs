using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Seeding;

/// <summary>自洽檢查結果。</summary>
/// <param name="Errors">錯誤：有任何一項，該系所整份規則檔不匯入。</param>
/// <param name="Warnings">警告：只記錄，不阻擋匯入（含因 consistencyException 降級的數字錯誤）。</param>
/// <param name="InconsistentCategories">因 consistencyException 降級而對不起來的類別代號；種子程式把它們設為待確認。</param>
public sealed record RuleValidation(
    IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings, IReadOnlySet<string> InconsistentCategories)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// 規則檔版本的學分自洽檢查（純函式，不碰資料庫；匯入前與單元測試共用）。
/// 數字類檢查（各類合計、系選修拆分、必修學分合計）在版本有 consistencyException 時降為警告；
/// 結構類檢查（編號重複、替代指向不存在、類別代號不合法）不受影響，永遠是錯誤。
/// </summary>
public static class CurriculumRuleValidator
{
    private static readonly string[] KnownCategories =
        [CreditCategories.Total, CreditCategories.CollegeRequired, CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd];
    private static readonly string[] RequiredCategories = [CreditCategories.CollegeRequired, CreditCategories.DeptRequired];

    public static RuleValidation Validate(CurriculumRuleVersion v, string? department = null)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var inconsistent = new HashSet<string>();
        var hasException = !string.IsNullOrWhiteSpace(v.ConsistencyException);
        var tag = $"{department} {v.DocumentYear} 學年度".Trim();

        // 數字類問題：有 consistencyException 時降為警告，並記下受影響的類別
        void Numeric(string category, string message)
        {
            if (hasException) { warnings.Add($"{tag}：{message}（已依 consistencyException 降為警告）"); inconsistent.Add(category); }
            else errors.Add($"{tag}：{message}");
        }

        // 學制與修讀方式的值域
        if (!RuleValues.Programs.Contains(v.EffectiveProgram))
            errors.Add($"{tag}：program「{v.Program}」只能是 {string.Join("、", RuleValues.Programs)}");
        if (v.StudyMode is not null && !RuleValues.StudyModes.Contains(v.StudyMode))
            errors.Add($"{tag}：studyMode「{v.StudyMode}」只能是空值、{string.Join("、", RuleValues.StudyModes)}");

        // 類別代號
        foreach (var c in v.CreditRequirements.Where(c => !KnownCategories.Contains(c.Category)))
            errors.Add($"{tag}：學分要求的類別代號「{c.Category}」不是已知值");
        foreach (var g in v.CreditRequirements.GroupBy(c => c.Category).Where(g => g.Count() > 1))
            errors.Add($"{tag}：學分要求的類別「{g.Key}」重複");
        foreach (var r in v.RequiredCourses.Where(r => !RequiredCategories.Contains(r.Category)))
            errors.Add($"{tag}：必修課 {r.Code}「{r.Name}」的類別代號「{r.Category}」不是必修類別（college_required、dept_required）");

        var reqs = v.CreditRequirements.Where(c => KnownCategories.Contains(c.Category))
            .GroupBy(c => c.Category).ToDictionary(g => g.Key, g => g.First());

        // 各類合計 = 總學分
        if (reqs.TryGetValue(CreditCategories.Total, out var total))
        {
            var sum = reqs.Where(kv => kv.Key != CreditCategories.Total).Sum(kv => kv.Value.MinCredits);
            if (sum != total.MinCredits)
                Numeric(CreditCategories.Total, $"各類學分要求合計 {sum} 與畢業總學分 {total.MinCredits} 不符");
        }
        else errors.Add($"{tag}：沒有畢業總學分（total）的學分要求");

        // 系選修 = 本系下限 + 他系上限
        if (reqs.TryGetValue(CreditCategories.DeptElective, out var elective)
            && elective is { InDeptMinCredits: { } inDept, OtherDeptCap: { } cap } && inDept + cap != elective.MinCredits)
            Numeric(CreditCategories.DeptElective, $"系選修要求 {elective.MinCredits} 不等於本系下限 {inDept} 加他系上限 {cap}");

        // 必修課學分合計 = 該類要求
        foreach (var g in v.RequiredCourses.Where(r => RequiredCategories.Contains(r.Category)).GroupBy(r => r.Category))
        {
            var sum = g.Sum(r => r.Credits);
            if (!reqs.TryGetValue(g.Key, out var req))
                errors.Add($"{tag}：有必修課屬於「{g.Key}」，但沒有該類的學分要求");
            else if (sum != req.MinCredits)
                Numeric(g.Key, $"「{g.Key}」的必修課學分合計 {sum} 與該類要求 {req.MinCredits} 不符");
        }

        // 學院共構選修的採計方式只有兩種
        if (v.CollegeElectivesCountAs is not (CollegeElectivesModes.Pending or CollegeElectivesModes.OtherDept))
            errors.Add($"{tag}：collegeElectivesCountAs「{v.CollegeElectivesCountAs}」只能是 {CollegeElectivesModes.Pending} 或 {CollegeElectivesModes.OtherDept}");

        // 選修清單：同名同學分的重複列出合併（標記取聯集）；同名不同學分報錯
        var courses = new Dictionary<string, (decimal Credits, HashSet<string> Tags)>();
        foreach (var e in v.Electives)
        {
            var tags = ElectiveTags(e);
            if (courses.TryGetValue(e.Name, out var seen))
            {
                if (seen.Credits != e.Credits)
                    errors.Add($"{tag}：選修「{e.Name}」同名但學分不同（{TermFmt(seen.Credits)}／{TermFmt(e.Credits)}）");
                seen.Tags.UnionWith(tags);
                warnings.Add($"{tag}：選修「{e.Name}」重複列出，已合併標記");
            }
            else courses[e.Name] = (e.Credits, tags);
        }
        var allTags = courses.Values.SelectMany(c => c.Tags).ToHashSet();

        // 選修限制條件：只能在系選修；名稱不重複；領域或標記要出現在選修清單；在清單內必須可能達成；領域任選不超過本系下限
        foreach (var c in v.CreditRequirements.Where(c => c.SubRequirements.Count > 0))
        {
            if (c.Category != CreditCategories.DeptElective)
            {
                errors.Add($"{tag}：選修限制條件只能放在系選修（dept_elective），不能放在「{c.Category}」");
                continue;
            }
            var names = new HashSet<string>();
            foreach (var s in c.SubRequirements)
            {
                var name = s.EffectiveName;
                var pool = s.EffectiveDomains;
                if (string.IsNullOrWhiteSpace(name)) { errors.Add($"{tag}：系選修有限制條件沒有名稱（多領域條件必須寫 name）"); continue; }
                if (!names.Add(name)) errors.Add($"{tag}：系選修的限制條件名稱「{name}」重複");
                if (pool.Count == 0) { errors.Add($"{tag}：限制條件「{name}」沒有指定領域"); continue; }

                var missing = pool.Where(d => !allTags.Contains(d)).ToList();
                foreach (var d in missing)
                    errors.Add($"{tag}：限制條件「{name}」的領域或標記「{d}」沒有出現在同版本的選修課程中");
                if (s.MinCredits is null && s.MinCourses is null)
                    errors.Add($"{tag}：限制條件「{name}」沒有 minCredits 也沒有 minCourses，至少要有一項");
                if (s.Pick < 1) errors.Add($"{tag}：限制條件「{name}」的 pick {s.Pick} 必須至少 1");
                if (s.Pick > pool.Count) errors.Add($"{tag}：限制條件「{name}」的 pick {s.Pick} 大於領域數 {pool.Count}");
                if (missing.Count > 0) continue;

                if (s.MinCredits is { } minCredits)
                {
                    // 至少 pick 個領域，其清單內課程學分合計要達 minCredits
                    var reachable = pool.Count(d => courses.Values.Where(x => x.Tags.Contains(d)).Sum(x => x.Credits) >= minCredits);
                    if (reachable < s.Pick)
                        errors.Add($"{tag}：限制條件「{name}」要求 {s.Pick} 個領域各至少 {TermFmt(minCredits)} 學分，但選修清單內只有 {reachable} 個領域達得到，永遠達不到");
                    if (c.InDeptMinCredits is { } inDeptMin && s.Pick * minCredits > inDeptMin)
                        errors.Add(s.Pick == 1
                            ? $"{tag}：限制條件「{name}」的 {TermFmt(minCredits)} 學分大於本系選修下限 {TermFmt(inDeptMin)}"
                            : $"{tag}：限制條件「{name}」{s.Pick}×{TermFmt(minCredits)} 超過本系選修下限 {TermFmt(inDeptMin)}");
                }
                if (s.MinCourses is { } minCourses)
                {
                    var caps = s.Caps.GroupBy(x => x.Domain).ToDictionary(g => g.Key, g => g.Last().MaxCourses);
                    foreach (var d in caps.Keys.Where(d => !pool.Contains(d)))
                        errors.Add($"{tag}：限制條件「{name}」計入上限的標記「{d}」不在條件的領域中");
                    var counted = CountableCourses(courses.Values.Select(x => x.Tags), pool, caps);
                    if (counted < minCourses)
                        errors.Add($"{tag}：限制條件「{name}」要求 {minCourses} 門，但選修清單內扣除計入上限後只有 {counted} 門，條件在選修清單內無法達成");
                }
            }
        }

        // 必修編號不重複
        foreach (var g in v.RequiredCourses.GroupBy(r => r.Code).Where(g => g.Count() > 1))
            errors.Add($"{tag}：必修編號 {g.Key} 重複");

        // 替代規則指向存在的必修
        var codes = v.RequiredCourses.Select(r => r.Code).ToHashSet();
        foreach (var s in v.Substitutions.Where(s => !codes.Contains(s.RequiredCode)))
            errors.Add($"{tag}：替代課「{s.Name}」指向不存在的必修編號 {s.RequiredCode}");

        // 核對三項不齊：只警告（種子程式會維持未核對）
        if (v.RulesConfirmed && !v.IsFullyReviewed)
            warnings.Add($"{tag}：標為已核對但缺核對者或核對日期，將視為未核對");

        return new RuleValidation(errors, warnings, inconsistent);
    }

    /// <summary>選修的標記集合：{Domain} ∪ Tags。</summary>
    public static HashSet<string> ElectiveTags(RuleElective e)
    {
        var tags = new HashSet<string>();
        if (!string.IsNullOrWhiteSpace(e.Domain)) tags.Add(e.Domain);
        foreach (var t in e.Tags.Where(t => !string.IsNullOrWhiteSpace(t))) tags.Add(t);
        return tags;
    }

    /// <summary>
    /// 門數條件在清單內最多可計入的門數：課程有任一不受上限的池內標記就算 1 門；
    /// 只有受上限標記時，該標記已計入的門數未滿上限才算（與計算器的門數規則一致）。
    /// </summary>
    private static int CountableCourses(IEnumerable<HashSet<string>> courseTags, IReadOnlyList<string> pool, IReadOnlyDictionary<string, int> caps)
    {
        int count = 0;
        var capUsed = new Dictionary<string, int>();
        foreach (var tags in courseTags)
        {
            var hit = pool.Where(tags.Contains).ToList();
            if (hit.Count == 0) continue;
            if (hit.Any(d => !caps.ContainsKey(d))) { count++; continue; }
            var d0 = hit[0];
            if (capUsed.GetValueOrDefault(d0) < caps[d0]) { capUsed[d0] = capUsed.GetValueOrDefault(d0) + 1; count++; }
        }
        return count;
    }

    private static string TermFmt(decimal v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>檢查整個檔案的每個版本；回傳每個版本的結果。同檔內（program、studyMode、documentYear）重複時，後出現的版本加一條錯誤。</summary>
    public static List<(int Year, RuleValidation Result)> ValidateFile(CurriculumRuleFile file)
    {
        var seen = new HashSet<(string, string?, int)>();
        return file.Versions.Select(v =>
        {
            var r = Validate(v, file.Department);
            if (!seen.Add((v.EffectiveProgram, v.StudyMode, v.DocumentYear)))
                r = r with { Errors = [.. r.Errors, $"{file.Department} {v.DocumentYear} 學年度：（program「{v.EffectiveProgram}」、studyMode「{v.StudyMode ?? "空值"}」、documentYear {v.DocumentYear}）在同一檔內重複"] };
            return (v.DocumentYear, r);
        }).ToList();
    }
}
