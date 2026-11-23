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

        // 領域學分子條件：只能在系選修、領域要出現在選修課程中、該領域課程學分夠、不可超過本系下限
        foreach (var c in v.CreditRequirements.Where(c => c.SubRequirements.Count > 0))
        {
            if (c.Category != CreditCategories.DeptElective)
            {
                errors.Add($"{tag}：領域子條件只能放在系選修（dept_elective），不能放在「{c.Category}」");
                continue;
            }
            foreach (var g in c.SubRequirements.GroupBy(s => s.Domain).Where(g => g.Count() > 1))
                errors.Add($"{tag}：系選修的領域子條件「{g.Key}」重複");
            foreach (var s in c.SubRequirements)
            {
                var domainCredits = v.Electives.Where(e => e.Domain == s.Domain).Sum(e => e.Credits);
                if (!v.Electives.Any(e => e.Domain == s.Domain))
                    errors.Add($"{tag}：子條件的領域「{s.Domain}」沒有出現在同版本的選修課程中");
                else if (domainCredits < s.MinCredits)
                    errors.Add($"{tag}：子條件「{s.Domain}」要求 {s.MinCredits} 學分，但該領域課程學分合計只有 {domainCredits}，永遠達不到");
                if (c.InDeptMinCredits is { } inDeptMin && s.MinCredits > inDeptMin)
                    errors.Add($"{tag}：子條件「{s.Domain}」的 {s.MinCredits} 學分大於本系選修下限 {inDeptMin}");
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

    /// <summary>檢查整個檔案的每個版本；回傳每個版本的結果。</summary>
    public static List<(int Year, RuleValidation Result)> ValidateFile(CurriculumRuleFile file) =>
        file.Versions.Select(v => (v.DocumentYear, Validate(v, file.Department))).ToList();
}
