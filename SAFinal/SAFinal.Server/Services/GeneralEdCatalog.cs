using System.Text.Json;
using SAFinal.Server.Services.Common;

namespace SAFinal.Server.Services;

/// <summary>
/// 預選排課的通識領域對照（GET /api/courses/general-ed）。
/// 開課班級的領域以 Data/Seed/ge-fields-latest.json（學校課程查詢「通識領域」條件的查詢結果，需登入取得）為準；
/// 學校結果沒有的課，前端再用 common-rules.json 各架構的課名清單比對。每學期上限來自 common-rules.json 的 perTermLimits。
/// </summary>
public class GeneralEdCatalog
{
    private readonly Lazy<GeneralEdResponse> _response;

    public GeneralEdCatalog(IWebHostEnvironment env, IConfiguration config, CommonRulesProvider rules)
    {
        var dir = Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Seed:Directory"] ?? Path.Combine("Data", "Seed")));
        _response = new Lazy<GeneralEdResponse>(() => Build(Path.Combine(dir, "ge-fields-latest.json"), rules));
    }

    public GeneralEdResponse Response => _response.Value;

    public static GeneralEdResponse Build(string fieldsPath, CommonRulesProvider rules)
    {
        var fields = File.Exists(fieldsPath)
            ? JsonSerializer.Deserialize<FieldsFile>(File.ReadAllText(fieldsPath), CommonRulesProvider.JsonOptions)
            : null;
        var byField = (fields?.Fields ?? []).ToDictionary(f => f.Id);
        var sections = new Dictionary<string, GeneralEdDomainRef>();
        foreach (var s in fields?.Sections ?? [])
            if (byField.TryGetValue(s.Field, out var f) && !sections.ContainsKey(s.Id))
                sections[s.Id] = new GeneralEdDomainRef(f.Group, f.Domain);

        var ruleSets = rules.Data.RuleSets.Select(r =>
        {
            var limits = r.GeneralEd.PerTermLimits
                ?? throw new InvalidOperationException($"common-rules.json 的 {r.Key} 缺少 perTermLimits");
            var domains = r.GeneralEd.Groups
                .Where(g => g.Key is "core" or "diverse")
                .SelectMany(g => g.Domains.Select(d => new GeneralEdDomain(g.Key, d.Name, d.NameEn)))
                .ToList();
            var courses = r.GeneralEd.Catalog
                .Where(c => c.Group is "core" or "diverse")
                .Select(c => new GeneralEdCourse(c.Name, c.Group, c.Domain))
                .ToList();
            return new GeneralEdRuleSet(r.Key, r.Name, r.NameEn, r.AdmissionYearFrom, r.AdmissionYearTo,
                new GeneralEdLimits(limits.CoreMaxCourses, limits.DiverseMaxCredits, limits.Basis, limits.BasisEn,
                    limits.NonCoreDiverse),
                domains, courses);
        }).ToList();

        return new GeneralEdResponse(fields?.Term?.Id, fields?.Source, fields?.FetchedAt, sections, ruleSets);
    }

    private sealed class FieldsFile
    {
        public FieldsTerm? Term { get; set; }
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public List<FieldDef> Fields { get; set; } = [];
        public List<FieldSection> Sections { get; set; } = [];
    }
    private sealed class FieldsTerm { public int Id { get; set; } }
    private sealed class FieldDef { public string Id { get; set; } = ""; public string Group { get; set; } = ""; public string Domain { get; set; } = ""; }
    private sealed class FieldSection { public string Id { get; set; } = ""; public string Field { get; set; } = ""; }
}

/// <param name="TermId">領域查詢結果所屬學期（與開課資料 term.id 相同時，前端才採用 Sections）</param>
/// <param name="Sections">開課序號 → 群組與領域</param>
public record GeneralEdResponse(int? TermId, string? Source, string? FetchedAt,
    Dictionary<string, GeneralEdDomainRef> Sections, List<GeneralEdRuleSet> RuleSets);
public record GeneralEdDomainRef(string Group, string Domain);
public record GeneralEdRuleSet(string Key, string Name, string? NameEn, int? AdmissionYearFrom, int? AdmissionYearTo,
    GeneralEdLimits PerTermLimits, List<GeneralEdDomain> Domains, List<GeneralEdCourse> Courses);
/// <param name="NonCoreDiverse">通識中心開、但不屬核心或多元的課名（前端以正規化課名開頭比對，命中就不標領域、不計上限）</param>
/// <param name="CoreMaxCourses">核心每學期至多門數，兩個核心領域合計</param>
public record GeneralEdLimits(int CoreMaxCourses, decimal DiverseMaxCredits, string Basis, string? BasisEn,
    List<string> NonCoreDiverse);
public record GeneralEdDomain(string Group, string Name, string? NameEn);
public record GeneralEdCourse(string Name, string Group, string Domain);
