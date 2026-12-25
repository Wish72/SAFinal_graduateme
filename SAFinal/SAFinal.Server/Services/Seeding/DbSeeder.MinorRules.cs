using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Seeding;

/// <summary>
/// 輔系規則匯入（change add-double-major-and-minor，design 決策 2、3）：Data/Seed/minor-rules.json 每次啟動冪等補建。
/// 檔案不存在或為空陣列時略過；自洽檢查有錯整檔不匯入；內容雜湊沒變的版本不動，已核對的版本不被覆寫。
/// </summary>
public partial class DbSeeder
{
    public const string MinorRulesFileName = "minor-rules.json";

    private async Task<string?> SeedMinorRulesAsync()
    {
        var path = Path.Combine(SeedDir, MinorRulesFileName);
        var rules = MinorRuleJson.Load(path);
        if (rules.Count == 0) return null;

        var check = MinorRuleValidator.ValidateAll(rules);
        foreach (var w in check.Warnings) log.LogWarning("{File}：{Warning}", MinorRulesFileName, w);
        if (check.Errors.Count > 0)
            throw new InvalidOperationException($"{MinorRulesFileName} 自洽檢查失敗，整檔不匯入：" + string.Join("；", check.Errors));

        var colleges = await DepartmentCollegesAsync();
        // 課程對應快取：只載入會用到的開課單位（加修學系與其學院）
        var units = rules.Select(r => r.Department).Concat(rules.Select(r => colleges.GetValueOrDefault(r.Department)).OfType<string>()).ToHashSet();
        var courseCache = new Dictionary<(string, string, decimal), Course>();
        foreach (var c in await db.Courses.Where(c => c.Origin == CourseOrigin.Curriculum && c.OfferingUnit != null && units.Contains(c.OfferingUnit)).ToListAsync())
            courseCache[(c.OfferingUnit!, c.Name, c.Credits)] = c;
        int nNewCourses = 0;

        // 依序對應：加修學系開課單位 → 所屬學院共構課 → 新建（開課單位＝加修學系）
        Course GetCourse(string department, string name, decimal credits)
        {
            name = name.Trim();
            if (courseCache.TryGetValue((department, name, credits), out var c)) return c;
            if (colleges.TryGetValue(department, out var college) && courseCache.TryGetValue((college, name, credits), out c)) return c;
            c = new Course { Name = name, NameEn = CourseNames.English(name), Credits = credits, Origin = CourseOrigin.Curriculum, OfferingUnit = department };
            db.Courses.Add(c);
            courseCache[(department, name, credits)] = c;
            nNewCourses++;
            return c;
        }

        var existing = await db.MinorRules.ToListAsync();
        int nAdded = 0, nRebuilt = 0, nSame = 0, nConfirmedSkipped = 0;
        foreach (var jr in rules)
        {
            var hash = jr.Hash();
            var old = existing.FirstOrDefault(r => r.Department == jr.Department && r.ApplicationYear == jr.ApplicationYear);
            if (old is not null)
            {
                if (old.RuleConfirmed) { nConfirmedSkipped++; continue; }     // 已核對：不被規則檔覆寫
                if (old.ContentHash == hash) { nSame++; continue; }           // 內容沒變：不動
                // 未核對且內容變了：明確刪除舊規則與子資料（不依賴 cascade）後重建
                db.MinorRuleSubstitutions.RemoveRange(db.MinorRuleSubstitutions.Where(s => s.MinorRuleId == old.Id));
                db.MinorRuleItems.RemoveRange(db.MinorRuleItems.Where(i => i.MinorRuleId == old.Id));
                db.MinorRuleGroups.RemoveRange(db.MinorRuleGroups.Where(g => g.MinorRuleId == old.Id));
                db.MinorRules.Remove(old);
                await db.SaveChangesAsync();
                nRebuilt++;
            }
            else nAdded++;

            var rule = new MinorRule
            {
                Department = jr.Department,
                ApplicationYear = jr.ApplicationYear,
                MinCredits = jr.MinCredits,
                RuleConfirmed = jr.RuleConfirmed,
                PendingReason = string.IsNullOrWhiteSpace(jr.PendingReason) ? null : jr.PendingReason.Trim(),
                Notes = string.IsNullOrWhiteSpace(jr.Notes) ? null : jr.Notes.Trim(),
                SourceNamesJson = jr.SourceNames.Count == 0 ? null : JsonSerializer.Serialize(jr.SourceNames, MinorRuleJson.JsonOptions),
                ContentHash = hash,
            };
            var requiredByCode = new Dictionary<string, MinorRuleItem>();
            var order = 0;
            foreach (var r in jr.Required)
            {
                var item = new MinorRuleItem { MinorRule = rule, Course = GetCourse(jr.Department, r.Name, r.Credits), IsRequired = true, Code = r.Code.Trim(), SortOrder = order++ };
                rule.Items.Add(item);
                requiredByCode[item.Code!] = item;
            }
            var gOrder = 0;
            foreach (var jg in jr.Groups)
            {
                var group = new MinorRuleGroup
                {
                    MinorRule = rule, Name = jg.Name.Trim(), Min = jg.Min, SortOrder = gOrder++,
                    Kind = jg.Kind == "courses" ? MinorGroupKind.Courses : MinorGroupKind.Credits,
                };
                rule.Groups.Add(group);
                foreach (var c in jg.Courses)
                    rule.Items.Add(new MinorRuleItem { MinorRule = rule, Group = group, Course = GetCourse(jr.Department, c.Name, c.Credits), SortOrder = order++ });
            }
            foreach (var s in jr.Substitutions)
                rule.Substitutions.Add(new MinorRuleSubstitution
                {
                    MinorRule = rule, RequiredItem = requiredByCode[s.RequiredCode.Trim()],
                    SubstituteCourse = GetCourse(jr.Department, s.Name, s.Credits), Basis = string.IsNullOrWhiteSpace(s.Basis) ? "可替代科目" : s.Basis.Trim(),
                });
            db.MinorRules.Add(rule);
            await db.SaveChangesAsync();
        }
        if (nAdded + nRebuilt == 0) return null;
        return $"輔系規則：新增 {nAdded} 份、重建 {nRebuilt} 份、內容未變 {nSame} 份、已核對略過 {nConfirmedSkipped} 份；只在輔系表上而新建的課程 {nNewCourses} 門";
    }
}
