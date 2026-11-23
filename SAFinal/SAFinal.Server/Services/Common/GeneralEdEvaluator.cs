using SAFinal.Server.Models;
using SAFinal.Server.Services.Progress;

namespace SAFinal.Server.Services.Common;

#region 輸入快照

/// <summary>通識核心／多元的一筆紀錄。</summary>
public sealed record GeRecordSnapshot(int Id, string Group, string? Domain, string? CatalogKey, string Name, decimal Credits, CommonStatus Status);

/// <summary>全校共同項目的一列狀態。</summary>
public sealed record ItemSnapshot(string Key, CommonStatus? Status, decimal? Value, string? DetailJson);

/// <summary>
/// 一位學生的全校共同資料。College 是學院名稱（可空）；PassedCourseNames 是修課紀錄中狀態為已通過的課名（判定管院抵免用）。
/// </summary>
public sealed record CommonInput(
    IReadOnlyList<GeRecordSnapshot> Records,
    IReadOnlyDictionary<string, ItemSnapshot> Items,
    string? College,
    IReadOnlySet<string> PassedCourseNames)
{
    public static CommonInput Empty(string? college = null) =>
        new([], new Dictionary<string, ItemSnapshot>(), college, new HashSet<string>());
}

#endregion

#region 輸出

public sealed record GeDomainResult(string Name, string? NameEn, decimal? Required, decimal Counted, decimal Total, decimal InProgress, int CourseCount, bool Done, string? Note);

public sealed record GeWaiverResult(string College, string CourseName, string GrantsCourseName, string Domain, decimal Credits, bool Established);

public sealed record GeEnglishCourse(string Key, string Name, decimal Credits, CommonStatus? Status);

/// <summary>通識一個群組（全人、英文、核心、多元）的判定。Required 已扣除該學院的抵免學分（多元）。</summary>
public sealed record GeGroupResult(
    string Key, string Name, decimal Required, decimal Confirmed, decimal InProgress, decimal Pending, string State,
    IReadOnlyList<string> Notes,
    IReadOnlyList<GeDomainResult> Domains,
    int? MinDomains, int? DomainCount, int? DomainMinCourses,
    decimal? FrameworkRequired, decimal? FrameworkConfirmed,
    GeWaiverResult? Waiver,
    IReadOnlyList<GeEnglishCourse> Courses);

public sealed record GeneralEdResult(string RuleSetKey, IReadOnlyList<GeGroupResult> Groups)
{
    public decimal Required => Groups.Sum(g => g.Required);
    public decimal Confirmed => Groups.Sum(g => g.Confirmed);
    public decimal InProgress => Groups.Sum(g => g.InProgress);
    public decimal Pending => Groups.Sum(g => g.Pending);
    public bool AllDone => Groups.All(g => g.State == JudgeStates.Done);
}

#endregion

/// <summary>
/// 通識計算（design D4）。無狀態純函式：規則集＋學生的全校共同資料 → 各群組的學分與領域判定。
/// 全程 decimal，不四捨五入。
/// </summary>
public static class GeneralEdEvaluator
{
    private static string F(decimal v) => TermOrder.Fmt(v);

    public static string DomainMissingNote => Msg.T("請選擇領域", "Please choose a domain");

    public static GeneralEdResult Evaluate(RuleSet rules, CommonInput input, bool shengengDone)
    {
        var groups = new List<GeGroupResult>();
        foreach (var g in rules.GeneralEd.Groups)
        {
            groups.Add(g.Key switch
            {
                "holistic" => Holistic(g, shengengDone),
                "english" => English(g, input),
                "core" => Core(g, input),
                "diverse" => Diverse(rules, g, input),
                _ => throw new InvalidOperationException($"未知的通識群組 {g.Key}"),
            });
        }
        return new GeneralEdResult(rules.Key, groups);
    }

    private static GeGroupResult Make(GroupDef g, decimal required, decimal confirmed, decimal inProgress, decimal pending, bool done, List<string> notes,
        IReadOnlyList<GeDomainResult>? domains = null, int? domainCount = null, decimal? fwRequired = null, decimal? fwConfirmed = null,
        GeWaiverResult? waiver = null, IReadOnlyList<GeEnglishCourse>? courses = null) =>
        new(g.Key, g.DisplayName, required, confirmed, inProgress, pending, done ? JudgeStates.Done : JudgeStates.NotDone, notes,
            domains ?? [], g.MinDomains, domainCount, g.DomainMinCourses, fwRequired, fwConfirmed, waiver, courses ?? []);

    private static GeGroupResult Holistic(GroupDef g, bool shengengDone)
    {
        var notes = new List<string>();
        if (!shengengDone) notes.Add(Msg.T("跟隨深耕學園：深耕學園完成後取得 1 學分", "Follows the Deep Cultivation Program: 1 credit once it is completed"));
        else notes.Add(Msg.T("深耕學園已完成", "Deep Cultivation Program completed"));
        return Make(g, g.MinCredits, shengengDone ? g.MinCredits : 0, 0, 0, shengengDone, notes);
    }

    private static GeGroupResult English(GroupDef g, CommonInput input)
    {
        var courses = new List<GeEnglishCourse>();
        decimal confirmed = 0;
        var waived = 0;
        var missing = new List<string>();
        foreach (var c in g.Courses)
        {
            input.Items.TryGetValue(c.Key, out var item);
            var st = item?.Status is CommonStatus.Passed or CommonStatus.Waived ? item.Status : null;
            courses.Add(new GeEnglishCourse(c.Key, c.Name, c.Credits, st));
            if (st is null) missing.Add(c.Name);
            else
            {
                confirmed += c.Credits;
                if (st == CommonStatus.Waived) waived++;
            }
        }
        var notes = new List<string>();
        if (missing.Count > 0) notes.Add(Msg.T($"尚缺：{string.Join("、", missing)}", $"Still needed: {string.Join(", ", missing)}"));
        if (waived > 0) notes.Add(Msg.T($"其中 {waived} 門為抵免", $"{waived} course(s) credited by waiver"));
        return Make(g, g.MinCredits, Math.Min(confirmed, g.MinCredits), 0, 0, confirmed >= g.MinCredits, notes, courses: courses);
    }

    private sealed class DomainTally
    {
        public decimal Passed, InProgress;
        public int Courses, Waived;
    }

    private static (Dictionary<string, DomainTally> ByDomain, decimal Pending, int NoDomain) Tally(GroupDef g, CommonInput input)
    {
        var by = g.Domains.ToDictionary(d => d.Name, _ => new DomainTally());
        decimal pending = 0;
        var noDomain = 0;
        foreach (var r in input.Records.Where(r => r.Group == g.Key))
        {
            if (r.Domain is null || !by.TryGetValue(r.Domain, out var t))
            {
                // 領域未指定（轉移來的舊紀錄）：不計學分與領域，待確認
                if (r.Status != CommonStatus.InProgress) { pending += r.Credits; noDomain++; }
                continue;
            }
            if (r.Status == CommonStatus.InProgress) t.InProgress += r.Credits;
            else { t.Passed += r.Credits; t.Courses++; if (r.Status == CommonStatus.Waived) t.Waived++; }
        }
        return (by, pending, noDomain);
    }

    private static GeGroupResult Core(GroupDef g, CommonInput input)
    {
        var (by, pending, noDomain) = Tally(g, input);
        var notes = new List<string>();
        var domains = new List<GeDomainResult>();
        decimal confirmed;
        bool done;
        var totalPassed = by.Values.Sum(t => t.Passed);
        var inProgress = by.Values.Sum(t => t.InProgress);

        if (g.DomainMinCourses is { } minCourses)
        {
            // 新制：合計 9 學分，且兩個領域各至少 minCourses 門
            confirmed = Math.Min(totalPassed, g.MinCredits);
            var domainsOk = true;
            foreach (var d in g.Domains)
            {
                var t = by[d.Name];
                var ok = t.Courses >= minCourses;
                domainsOk &= ok;
                string? note = null;
                if (!ok)
                {
                    note = Msg.T($"{d.Name}至少要修 {minCourses} 門", $"At least {minCourses} course(s) required in {d.NameEn ?? d.Name}");
                    notes.Add(note);
                }
                domains.Add(new GeDomainResult(d.Name, d.NameEn, null, t.Passed, t.Passed, t.InProgress, t.Courses, ok, note));
            }
            done = totalPassed >= g.MinCredits && domainsOk;
            if (totalPassed < g.MinCredits)
                notes.Insert(0, Msg.T($"尚缺 {F(g.MinCredits - totalPassed)} 學分", $"{F(g.MinCredits - totalPassed)} credit(s) short"));
            if (totalPassed > g.MinCredits)
                notes.Add(Msg.T($"超修 {F(totalPassed - g.MinCredits)} 學分不採計", $"{F(totalPassed - g.MinCredits)} extra credit(s) are not counted"));
        }
        else
        {
            // 舊制：兩個領域各 MinCredits（6），每個領域最多採計到 6
            confirmed = 0;
            done = true;
            foreach (var d in g.Domains)
            {
                var t = by[d.Name];
                var need = d.MinCredits ?? 0;
                var counted = Math.Min(t.Passed, need);
                confirmed += counted;
                var ok = t.Passed >= need;
                done &= ok;
                var parts = new List<string>();
                if (!ok) parts.Add(Msg.T($"{d.Name}尚缺 {F(need - t.Passed)} 學分", $"{d.NameEn ?? d.Name}: {F(need - t.Passed)} credit(s) short"));
                if (t.Passed > need) parts.Add(Msg.T($"{d.Name}超修 {F(t.Passed - need)} 學分不採計", $"{d.NameEn ?? d.Name}: {F(t.Passed - need)} extra credit(s) are not counted"));
                notes.AddRange(parts);
                domains.Add(new GeDomainResult(d.Name, d.NameEn, need, counted, t.Passed, t.InProgress, t.Courses, ok, parts.Count > 0 ? string.Join(Msg.T("；", "; "), parts) : null));
            }
        }
        if (noDomain > 0) notes.Add(DomainMissingNote);
        return Make(g, g.MinCredits, confirmed, inProgress, pending, done, notes, domains);
    }

    private static GeGroupResult Diverse(RuleSet rules, GroupDef g, CommonInput input)
    {
        var (by, pending, noDomain) = Tally(g, input);
        var waiverDef = rules.GeneralEd.Waivers.FirstOrDefault(w => w.Group == g.Key && w.College == input.College);
        var established = waiverDef is not null && input.PassedCourseNames.Contains(waiverDef.ByCourseName);
        var waiverCredits = waiverDef?.Credits ?? 0;
        GeWaiverResult? waiver = waiverDef is null ? null
            : new GeWaiverResult(waiverDef.College, waiverDef.ByCourseName, waiverDef.GrantsCourseName, waiverDef.Domain, waiverDef.Credits, established);

        var required = g.MinCredits - waiverCredits;
        var passed = by.Values.Sum(t => t.Passed);
        var inProgress = by.Values.Sum(t => t.InProgress);
        var confirmed = Math.Min(passed, required);
        var fwConfirmed = Math.Min(passed + (established ? waiverCredits : 0), g.MinCredits);

        var domainSet = g.Domains.Where(d => by[d.Name].Passed > 0).Select(d => d.Name).ToHashSet();
        if (established) domainSet.Add(waiverDef!.Domain);
        var domainCount = domainSet.Count;
        var minDomains = g.MinDomains ?? 0;

        var domains = g.Domains.Select(d =>
        {
            var t = by[d.Name];
            var viaWaiver = established && waiverDef!.Domain == d.Name;
            var total = t.Passed + (viaWaiver ? waiverCredits : 0);
            return new GeDomainResult(d.Name, d.NameEn, null, total, total, t.InProgress, t.Courses + (viaWaiver ? 1 : 0), total > 0,
                viaWaiver ? Msg.T($"含管院共構必修抵免「{waiverDef!.GrantsCourseName}」{F(waiverCredits)} 學分", $"Includes {F(waiverCredits)} credit waived through the college core course") : null);
        }).ToList();

        var done = passed >= required && domainCount >= minDomains;
        var notes = new List<string>();
        if (passed < required) notes.Add(Msg.T($"尚缺 {F(required - passed)} 學分", $"{F(required - passed)} credit(s) short"));
        if (domainCount < minDomains)
            notes.Add(Msg.T($"還需要 {minDomains - domainCount} 個領域", $"{minDomains - domainCount} more domain(s) needed"));
        if (passed > required) notes.Add(Msg.T($"超修 {F(passed - required)} 學分不採計", $"{F(passed - required)} extra credit(s) are not counted"));
        if (waiverDef is not null)
            notes.Add(established
                ? Msg.T($"管院共構必修「{waiverDef.ByCourseName}」已通過，視同修畢運算思維「{waiverDef.GrantsCourseName}」{F(waiverCredits)} 學分，算作一個領域",
                    $"The college core course has been passed, which counts as {F(waiverCredits)} credit in Computational Thinking and as one domain")
                : Msg.T($"管院共構必修「{waiverDef.ByCourseName}」通過後，視同修畢運算思維「{waiverDef.GrantsCourseName}」{F(waiverCredits)} 學分並算作一個領域；架構 {F(g.MinCredits)} 學分已扣除這 {F(waiverCredits)} 學分",
                    $"Passing the college core course counts as {F(waiverCredits)} credit in Computational Thinking and as one domain; the {F(g.MinCredits)}-credit framework is reduced by it"));
        if (noDomain > 0) notes.Add(DomainMissingNote);

        return Make(g, required, confirmed, inProgress, pending, done, notes, domains, domainCount, g.MinCredits, fwConfirmed, waiver);
    }
}
