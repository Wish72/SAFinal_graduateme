using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Seeding;

namespace SAFinal.Server.Services.Chat;

// 科目表段落的來源資料（與 EF 實體、規則檔脫鉤）：資料庫與 curriculum-*.json 都先轉成這個形狀，再由同一段程式產生段落，
// 所以資料庫讀取失敗退回 JSON 時，段落文字的格式一致。

public sealed record DocSubRequirement(string Name, IReadOnlyList<string> Domains, int Pick, decimal? MinCredits, int? MinCourses, IReadOnlyList<(string Domain, int MaxCourses)> Caps);

public sealed record DocRequirement(
    string Category, string Name, decimal MinCredits, decimal? InDeptMinCredits, decimal? OtherDeptCap, string? Notes,
    bool Confirmed, string? PendingReason, IReadOnlyList<DocSubRequirement> SubRequirements);

public sealed record DocRequiredCourse(string Category, string Name, decimal Credits, string? ListedTerm, string? Track);

public sealed record DocSubstitution(string RequiredName, string SubstituteName, string? Condition, string Basis, bool Confirmed);

/// <summary>某入學年度適用這份版本；CarriedOver 為沿用他年版本（FromYear 為被沿用的文件年度）。</summary>
public sealed record DocYear(int Year, bool CarriedOver, int? FromYear);

public sealed record CurriculumDoc(
    string Department, string Program, string? StudyMode, int DocumentYear, string? VersionLabel, DateOnly? RevisedOn,
    string? SourceUrl, bool RulesConfirmed,
    IReadOnlyList<DocRequirement> Requirements, IReadOnlyList<DocRequiredCourse> RequiredCourses,
    IReadOnlyList<DocSubstitution> Substitutions, IReadOnlyList<DocYear> Years);

/// <summary>
/// 把法規、科目表與全校共同規則轉成知識段落（design D2）。段落在啟動後第一次使用時產生，不另存文字複本；
/// 規則資料只有一個來源（資料庫或規則檔）。選修課清單不做成段落（每系六十門以上，會干擾檢索）。
/// </summary>
public static class KnowledgeChunkBuilder
{
    private const string PendingPrefix = "〔規則待確認：{0}〕";

    #region 法規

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

    private static KnowledgeChunk Regulation(string id, string code, string name, DateOnly amended, int articleNo, string? title, string cite, IReadOnlyList<string> topics, string text) =>
        new(id, KnowledgeSourceTypes.Regulation, cite, title ?? $"第{articleNo}條", text, topics, name, SourceDate: amended,
            RegulationCode: code, ArticleNo: articleNo, Title: title);

    /// <summary>從 regulations.json 載入法規段落（資料庫讀取失敗時的退路，也供測試使用）。</summary>
    public static IReadOnlyList<KnowledgeChunk> RegulationsFromJson(string path)
    {
        var file = JsonSerializer.Deserialize<RegFile>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                   ?? throw new InvalidDataException("regulations.json 格式不正確");
        return file.Articles.Select(a => Regulation(a.Id, a.Code, a.Regulation, a.Amended, a.Article, a.Title, a.Cite, a.Topics, a.Text)).ToList();
    }

    public static IReadOnlyList<KnowledgeChunk> FromRegulationRows(IEnumerable<RegulationArticle> rows) =>
        rows.OrderBy(a => a.Id, StringComparer.Ordinal).Select(a => Regulation(a.Id, a.RegulationCode, a.RegulationName, a.AmendedOn, a.ArticleNo, a.Title, a.Cite,
            JsonSerializer.Deserialize<List<string>>(a.TopicsJson) ?? [], a.Text)).ToList();

    #endregion

    #region 科目表

    /// <summary>資料庫實體轉成段落來源資料。versions 需含 CreditRequirements.SubRequirements、RequiredCourses.Course、RequiredCourses.Substitutions.SubstituteCourse。</summary>
    public static IReadOnlyList<CurriculumDoc> DocsFromEntities(IEnumerable<CurriculumVersion> versions, IEnumerable<CurriculumAssignment> assignments)
    {
        var byVersion = assignments.GroupBy(a => a.CurriculumVersionId).ToDictionary(g => g.Key, g => g.ToList());
        var docs = new List<CurriculumDoc>();
        foreach (var v in versions.OrderBy(v => v.Department, StringComparer.Ordinal).ThenBy(v => v.Program, StringComparer.Ordinal)
                     .ThenBy(v => v.StudyMode, StringComparer.Ordinal).ThenBy(v => v.DocumentYear))
        {
            var reqNames = v.CreditRequirements.GroupBy(r => r.Category).ToDictionary(g => g.Key, g => g.First().Name);
            var years = (byVersion.GetValueOrDefault(v.Id) ?? [])
                .Select(a => new DocYear(a.AdmissionYear, a.Source == AssignmentSource.CarriedOver, a.CarriedOverFromYear ?? v.DocumentYear))
                .OrderBy(y => y.Year).ToList();
            docs.Add(new CurriculumDoc(
                v.Department, v.Program, v.StudyMode, v.DocumentYear, v.VersionLabel, v.RevisedOn, v.SourceUrl, v.RulesConfirmed,
                v.CreditRequirements.OrderBy(r => r.SortOrder).ThenBy(r => r.Id).Select(r => new DocRequirement(
                    r.Category, r.Name, r.MinCredits, r.InDeptMinCredits, r.OtherDeptCap, r.Notes, r.RuleConfirmed, r.PendingReason,
                    r.SubRequirements.OrderBy(s => s.SortOrder).ThenBy(s => s.Id).Select(s => new DocSubRequirement(
                        s.Name, s.Domains, s.Pick, s.MinCredits, s.MinCourses, s.Caps.Select(c => (c.Domain, c.MaxCourses)).ToList())).ToList())).ToList(),
                v.RequiredCourses.OrderBy(r => r.Id).Select(r => new DocRequiredCourse(r.Category, r.Course.Name, r.Course.Credits, r.ListedTerm, r.ApplicableTrack)).ToList(),
                v.RequiredCourses.OrderBy(r => r.Id).SelectMany(r => r.Substitutions.OrderBy(s => s.Id).Select(s =>
                    new DocSubstitution(r.Course.Name, s.SubstituteCourse.Name, s.Condition, s.SourceBasis, s.RuleConfirmed))).ToList(),
                years));
        }
        return docs;
    }

    /// <summary>從 curriculum-*.json 規則檔載入段落來源資料（資料庫讀取失敗時的退路）。沒有適用對照，所以只列文件年度。</summary>
    public static IReadOnlyList<CurriculumDoc> DocsFromRuleFiles(string seedDir)
    {
        var docs = new List<CurriculumDoc>();
        foreach (var path in CurriculumRuleFile.FindAll(seedDir))
        {
            var file = CurriculumRuleFile.Load(path);
            foreach (var v in file.Versions)
            {
                var names = v.RequiredCourses.ToDictionary(r => r.Code, r => r.Name);
                docs.Add(new CurriculumDoc(
                    file.Department, v.EffectiveProgram, v.StudyMode, v.DocumentYear, null, null, null, v.IsFullyReviewed,
                    v.CreditRequirements.Select(r => new DocRequirement(
                        r.Category, r.Name, r.MinCredits, r.InDeptMinCredits, r.OtherDeptCap, r.Notes, r.RuleConfirmed, r.PendingReason,
                        r.SubRequirements.Select(s => new DocSubRequirement(
                            s.EffectiveName, s.EffectiveDomains, s.Pick, s.MinCredits, s.MinCourses, s.Caps.Select(c => (c.Domain, c.MaxCourses)).ToList())).ToList())).ToList(),
                    v.RequiredCourses.Select(r => new DocRequiredCourse(r.Category, r.Name, r.Credits, r.ListedTerm, null)).ToList(),
                    v.Substitutions.Select(s => new DocSubstitution(names.GetValueOrDefault(s.RequiredCode, s.RequiredCode), s.Name, null, s.Basis, s.RuleConfirmed)).ToList(),
                    [new DocYear(v.DocumentYear, false, null)]));
            }
        }
        return docs;
    }

    /// <summary>每份已建置（有學分要求）的科目表版本產生：畢業學分、各類別、必修、課程替代、適用年度。</summary>
    public static IReadOnlyList<KnowledgeChunk> FromCurriculum(IEnumerable<CurriculumDoc> docs)
    {
        var chunks = new List<KnowledgeChunk>();
        foreach (var d in docs.Where(d => d.Requirements.Count > 0))
        {
            var years = d.Years.Select(y => y.Year).Distinct().Order().ToList();
            var mode = string.Join("、", new[] { d.Program != RuleValues.DefaultProgram ? d.Program : null, d.StudyMode }.Where(s => !string.IsNullOrEmpty(s)));
            var label = mode.Length > 0 ? $"（{mode}）" : "";
            var docName = $"{d.Department}{label} {d.DocumentYear} 學年度入學科目表";
            var used = new HashSet<string>();
            // 沿用關係：入學年度 → 被沿用的文件年度（回答時要註明沿用來源）
            var carried = d.Years.Where(y => y.CarriedOver).GroupBy(y => y.Year).ToDictionary(g => g.Key, g => g.First().FromYear ?? d.DocumentYear);

            KnowledgeChunk Make(string section, string body, IEnumerable<string> topics, bool confirmed = true, string? pending = null, string? keyBasis = null)
            {
                // 同一份版本內段落名稱必須唯一（段落標示不可重複）
                var name = section;
                for (var n = 2; !used.Add(name); n++) name = $"{section}({n})";
                var cite = $"{docName}：{name}";
                return new KnowledgeChunk(
                    $"curriculum:{d.Department}:{d.Program}:{d.StudyMode}:{d.DocumentYear}:{name}", KnowledgeSourceTypes.Curriculum, cite, name, body,
                    topics.Distinct().ToList(), docName, d.RevisedOn, d.VersionLabel, d.SourceUrl, confirmed, pending,
                    Department: d.Department, Track: mode.Length > 0 ? mode : null, AdmissionYears: years, ContentKey: Hash(keyBasis ?? body),
                    Program: d.Program, CarriedOver: carried);
            }

            // 1. 畢業學分：總學分、各類最低學分、他系承認上限、各類 notes
            {
                var sb = new StringBuilder();
                var pending = d.Requirements.Where(r => !r.Confirmed).ToList();
                var total = d.Requirements.FirstOrDefault(r => r.Category == CreditCategories.Total);
                if (total is { Confirmed: false }) sb.AppendLine(string.Format(PendingPrefix, total.PendingReason ?? "原因未註明"));
                foreach (var r in d.Requirements)
                {
                    sb.Append(r.Name).Append("：").Append(r.Category == CreditCategories.Total ? "" : "至少 ").Append(N(r.MinCredits)).Append(" 學分");
                    var parts = Parts(r);
                    if (parts.Count > 0) sb.Append("（").Append(string.Join("；", parts)).Append("）");
                    sb.Append('。');
                    if (!r.Confirmed && r != total) sb.Append(string.Format(PendingPrefix, r.PendingReason ?? "原因未註明"));
                    sb.AppendLine();
                }
                foreach (var r in d.Requirements.Where(r => !string.IsNullOrWhiteSpace(r.Notes)))
                    sb.Append(r.Name).Append("備註：").AppendLine(r.Notes);
                chunks.Add(Make("畢業學分", sb.ToString().TrimEnd(), ["畢業學分", "畢業", "科目表"],
                    pending.Count == 0, pending.Count == 0 ? null : string.Join("；", pending.Select(r => $"{r.Name}：{r.PendingReason}")),
                    string.Join("\n", d.Requirements.Select(CoreKey))));
            }

            // 2. 各類別一段（總學分已在畢業學分）
            foreach (var r in d.Requirements.Where(r => r.Category != CreditCategories.Total))
            {
                var sb = new StringBuilder();
                if (!r.Confirmed) sb.AppendLine(string.Format(PendingPrefix, r.PendingReason ?? "原因未註明"));
                sb.Append(r.Name).Append("：至少 ").Append(N(r.MinCredits)).AppendLine(" 學分。");
                foreach (var p in Parts(r)) sb.Append(p).AppendLine("。");
                if (!string.IsNullOrWhiteSpace(r.Notes)) sb.Append("備註：").AppendLine(r.Notes);
                if (r.SubRequirements.Count > 0)
                {
                    sb.AppendLine("選修限制條件：");
                    foreach (var s in r.SubRequirements) sb.Append("．").AppendLine(Describe(s));
                }
                var topics = new List<string> { r.Name, "科目表" };
                topics.AddRange(r.Category switch
                {
                    CreditCategories.DeptElective => ["系選修"],
                    CreditCategories.DeptRequired or CreditCategories.CollegeRequired => ["必修"],
                    CreditCategories.GeneralEd => ["通識"],
                    _ => [],
                });
                chunks.Add(Make(r.Name, sb.ToString().TrimEnd(), topics, r.Confirmed, r.Confirmed ? null : r.PendingReason, CoreKey(r)));
            }

            // 3. 必修：課名、學分、建議學期，依類別分組
            if (d.RequiredCourses.Count > 0)
            {
                var sb = new StringBuilder();
                var names = d.Requirements.GroupBy(r => r.Category).ToDictionary(g => g.Key, g => g.First().Name);
                foreach (var g in d.RequiredCourses.GroupBy(c => c.Category).OrderBy(g => CategoryOrder(g.Key)))
                {
                    sb.Append(names.GetValueOrDefault(g.Key, g.Key)).Append("（共 ").Append(g.Count()).Append(" 門、").Append(N(g.Sum(c => c.Credits))).AppendLine(" 學分）：");
                    foreach (var c in g)
                    {
                        sb.Append(c.Name).Append(' ').Append(N(c.Credits)).Append(" 學分");
                        var extra = new[] { c.ListedTerm, string.IsNullOrEmpty(c.Track) ? null : $"分組：{c.Track}" }.Where(s => !string.IsNullOrEmpty(s)).ToList();
                        if (extra.Count > 0) sb.Append('（').Append(string.Join("，", extra)).Append('）');
                        sb.AppendLine();
                    }
                }
                chunks.Add(Make("必修", sb.ToString().TrimEnd(), ["必修", "科目表"]));
            }

            // 4. 課程替代
            if (d.Substitutions.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (var s in d.Substitutions)
                {
                    sb.Append("必修「").Append(s.RequiredName).Append("」可由「").Append(s.SubstituteName).Append("」替代");
                    if (!string.IsNullOrWhiteSpace(s.Condition)) sb.Append("，條件：").Append(s.Condition);
                    sb.Append("；依據：").Append(s.Basis);
                    sb.AppendLine(s.Confirmed ? "；規則已確認。" : "；" + string.Format(PendingPrefix, "替代規則尚未確認，系統不自動採計"));
                }
                chunks.Add(Make("課程替代", sb.ToString().TrimEnd(), ["課程替代", "科目表"], d.Substitutions.All(s => s.Confirmed),
                    d.Substitutions.All(s => s.Confirmed) ? null : "替代規則尚未確認"));
            }

            // 5. 適用年度：哪些入學年度適用這份版本，哪些年度是沿用
            {
                var sb = new StringBuilder();
                sb.Append("這份科目表").Append(string.IsNullOrEmpty(d.VersionLabel) ? "" : $"（{d.VersionLabel}）")
                    .Append("適用於 ").Append(years.Count > 0 ? string.Join("、", years) : d.DocumentYear.ToString()).AppendLine(" 學年度入學。");
                foreach (var y in d.Years.Where(y => y.CarriedOver).OrderBy(y => y.Year))
                    sb.Append(y.Year).Append(" 學年度入學沿用 ").Append(y.FromYear ?? d.DocumentYear)
                        .AppendLine(" 學年度科目表（系方尚未公告該年度的科目表，暫時沿用，公告後會改指向正式版本）。");
                sb.Append("規則核對狀態：").Append(d.RulesConfirmed ? "已核對。" : "尚未核對。");
                chunks.Add(Make("適用年度", sb.ToString(), ["適用年度", "科目表"]));
            }
        }
        return chunks;
    }

    /// <summary>
    /// ContentKey 的依據（design D5 判斷各年度內容是否相同）：只看學分數字與選修限制條件，不含備註原文。
    /// 備註常有逐年的文字差異（例如電機系 115 多一句碩士班課程可認列），但學分要求相同時，學生問「要修幾學分」不必分年度回答。
    /// </summary>
    private static string CoreKey(DocRequirement r) =>
        $"{r.Category}|{r.Name}|{N(r.MinCredits)}|{r.InDeptMinCredits}|{r.OtherDeptCap}|{r.Confirmed}|{string.Join(";", r.SubRequirements.Select(Describe))}";

    private static int CategoryOrder(string c) => c switch { CreditCategories.CollegeRequired => 0, CreditCategories.DeptRequired => 1, _ => 2 };

    private static List<string> Parts(DocRequirement r)
    {
        var parts = new List<string>();
        if (r.InDeptMinCredits is not null) parts.Add($"其中本系選修至少 {N(r.InDeptMinCredits.Value)} 學分");
        if (r.OtherDeptCap is not null) parts.Add($"他系選修至多承認 {N(r.OtherDeptCap.Value)} 學分");
        return parts;
    }

    private static string Describe(DocSubRequirement s)
    {
        var pool = string.Join("、", s.Domains.Select(d => $"「{d}」"));
        var sb = new StringBuilder(s.Name).Append('：');
        if (s.MinCredits is not null)
            sb.Append(s.Domains.Count > 1 || s.Pick > 1 ? $"{pool}中任選 {s.Pick} 個領域，各至少 {N(s.MinCredits.Value)} 學分" : $"{pool}至少 {N(s.MinCredits.Value)} 學分");
        if (s.MinCourses is not null)
        {
            sb.Append($"{pool}至少 {s.MinCourses} 門");
            if (s.Caps.Count > 0) sb.Append("，其中").Append(string.Join("、", s.Caps.Select(c => $"「{c.Domain}」最多計入 {c.MaxCourses} 門")));
        }
        return sb.ToString();
    }

    #endregion

    #region 全校共同規則

    /// <summary>每個規則集產生：通識架構（一個群組一段）、深耕學園、體育、英文門檻通過方式。</summary>
    public static IReadOnlyList<KnowledgeChunk> FromCommonRules(CommonRulesFile file)
    {
        var chunks = new List<KnowledgeChunk>();
        foreach (var rs in file.RuleSets)
        {
            var range = rs switch
            {
                { AdmissionYearFrom: not null, AdmissionYearTo: not null } => $"{rs.AdmissionYearFrom}～{rs.AdmissionYearTo} 學年度入學",
                { AdmissionYearTo: not null } => $"{rs.AdmissionYearTo} 學年度以前入學",
                { AdmissionYearFrom: not null } => $"{rs.AdmissionYearFrom} 學年度起入學",
                _ => "各學年度入學",
            };

            KnowledgeChunk Make(string section, string body, IEnumerable<string> topics, string sourceName, RuleSource? src)
            {
                var cite = $"全校共同規則（{range}）：{section}";
                var version = src?.Version ?? (src is null ? null : string.Join("，", new[] { src.ProvidedBy, $"{src.RetrievedOn} 取得" }.Where(s => !string.IsNullOrEmpty(s))));
                return new KnowledgeChunk($"common:{rs.Key}:{section}", KnowledgeSourceTypes.Common, cite, section, body, topics.Distinct().ToList(),
                    sourceName, RocDate(src?.Version), version, src?.Url,
                    YearFrom: rs.AdmissionYearFrom, YearTo: rs.AdmissionYearTo, ContentKey: Hash(body));
            }

            // 通識架構：一個群組一段（全人、英文、核心、多元）
            foreach (var g in rs.GeneralEd.Groups)
            {
                var sb = new StringBuilder($"通識{g.Name}：至少 {N(g.MinCredits)} 學分。");
                if (g.MinDomains is not null) sb.Append($"至少涵蓋 {g.MinDomains} 個領域。");
                if (g.DomainMinCourses is not null) sb.Append($"每個領域至少修 {g.DomainMinCourses} 門。");
                sb.AppendLine();
                if (g.Domains.Count > 0)
                    sb.AppendLine("領域：" + string.Join("、", g.Domains.Select(d => d.MinCredits is null ? d.Name : $"{d.Name}（至少 {N(d.MinCredits.Value)} 學分）")) + "。");
                if (g.Courses.Count > 0)
                    sb.AppendLine("必修課程：" + string.Join("、", g.Courses.Select(c => $"{c.Name} {N(c.Credits)} 學分")) + "。");
                if (!string.IsNullOrEmpty(g.CourseName)) sb.AppendLine($"課程：{g.CourseName}。");
                foreach (var w in rs.GeneralEd.Waivers.Where(w => w.Group == g.Key))
                    sb.AppendLine($"{w.College}學生已通過科目表必修「{w.ByCourseName}」，視同取得「{w.Domain}」領域「{w.GrantsCourseName}」{N(w.Credits)} 學分。");
                chunks.Add(Make($"通識{g.Name}", sb.ToString().TrimEnd(), ["通識", "通識架構", g.Name], rs.Source.Document, rs.Source));
            }

            // 深耕學園
            {
                var s = rs.Thresholds.Shengeng;
                var sb = new StringBuilder();
                if (s.Mode == "hours")
                {
                    sb.Append($"深耕學園（時數制）：公共事務至少 {N(s.PublicAffairsMin)} 小時、服務學習至少 {N(s.ServiceMin)} 小時、藝文（藝術活動與人文講座）合計至少 {N(s.ArtTotalMin)} 小時，")
                      .Append($"其中藝術活動最多計 {N(s.ArtCap)} 小時、人文講座最多計 {N(s.HumanitiesCap)} 小時。");
                }
                else
                {
                    sb.Append($"深耕學園（分數制）：總分至少 {N(s.MinScore)} 分（滿分 {N(s.MaxScore)} 分），")
                      .Append(string.Join("、", s.Categories.Select(c => c.Name))).Append($"四類都至少參加過 {s.MinTimesEach} 次。");
                }
                chunks.Add(Make("深耕學園", sb.ToString(), ["深耕"], s.Source.Document, s.Source));
            }

            // 體育
            {
                var p = rs.Thresholds.PhysicalEd;
                var body = $"體育：{string.Join("、", p.Semesters.Select(s => s.Name))}共 {p.Required} 個學期必修，不計入畢業學分（0 學分）。依據：{p.Basis}";
                chunks.Add(Make("體育", body, ["體育軍訓", "體育"], p.Basis, null));
            }

            // 英文門檻通過方式（與 0670002 互相補充）
            {
                var e = rs.Thresholds.EnglishTest;
                var sb = new StringBuilder($"英文畢業門檻通過方式（依{e.Source.Document}，{e.Source.Version}），通過下列任何一項即達標：");
                foreach (var m in e.Methods) sb.AppendLine().Append("．").Append(DescribeMethod(m));
                chunks.Add(Make("英文畢業門檻通過方式", sb.ToString(), ["英文門檻", "英文"], e.Source.Document, e.Source));
            }
        }
        return chunks;
    }

    private static string DescribeMethod(EnglishMethod m)
    {
        switch (m.Type)
        {
            case "min_score":
                return $"{m.Name}：{N(m.Min ?? 0)} {m.Unit}以上（{m.Article}）";
            case "peili":
            {
                var groups = m.Groups.Select(g =>
                {
                    var parts = m.Parts.Where(p => p.Group == g.Key).ToList();
                    return $"{g.Name}合計 {N(g.Min)} 分（{string.Join("、", parts.Select(p => $"{p.Name}不得低於 {N(p.Min)} 分"))}）";
                });
                return $"{m.Name}：{string.Join("、", groups)}（{m.Article}）";
            }
            case "review":
                return $"{m.Name}（{m.Article}，須經語文中心審核）";
            default:
                return $"{m.Name}（{m.Article}）";
        }
    }

    #endregion

    #region 共用

    private static string N(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    /// <summary>「113.11.20」或「114.02.27 修正」之類的民國日期；解析不了回傳 null。</summary>
    private static DateOnly? RocDate(string? s)
    {
        var m = s is null ? null : Regex.Match(s, @"(\d{2,3})\.(\d{1,2})\.(\d{1,2})");
        if (m is not { Success: true }) return null;
        try { return new DateOnly(int.Parse(m.Groups[1].Value) + 1911, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    #endregion
}
