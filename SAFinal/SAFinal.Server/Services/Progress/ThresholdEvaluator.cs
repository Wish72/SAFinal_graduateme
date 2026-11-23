using System.Text.Json;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Common;

namespace SAFinal.Server.Services.Progress;

/// <summary>
/// 門檻判定（FR-07、FR-08、BR-03③；design D5）：體育、深耕學園（時數制／分數制）、英文畢業門檻。
/// 沒有填任何內容是「未完成」，不是待確認；待確認只用在規定或方式無法由系統判定的情形。
/// </summary>
public static class ThresholdEvaluator
{
    public const string PhysicalEdKey = "physical_ed", ShengengKey = "shengeng", EnglishTestKey = "english_test";

    private static string F(decimal v) => TermOrder.Fmt(v);
    private static string Sep => Msg.T("；", "; ");

    public static List<ThresholdProgress> Evaluate(RuleSet rules, CommonInput input) =>
    [
        PhysicalEd(rules.Thresholds.PhysicalEd, input),
        Shengeng(rules.Thresholds.Shengeng, input),
        EnglishTest(rules.Thresholds.EnglishTest, input),
    ];

    private static CommonStatus? Passed(CommonInput input, string key) =>
        input.Items.TryGetValue(key, out var i) && i.Status is CommonStatus.Passed or CommonStatus.Waived ? i.Status : null;

    #region 體育

    private static ThresholdProgress PhysicalEd(PhysicalEdRules r, CommonInput input)
    {
        var items = new List<ThresholdItem>();
        var done = 0;
        var waived = 0;
        foreach (var s in r.Semesters)
        {
            var st = Passed(input, s.Key);
            if (st is not null) { done++; if (st == CommonStatus.Waived) waived++; }
            items.Add(new ThresholdItem(s.DisplayName, st is null ? 0 : 1, 1, Msg.T("學期", "semester"),
                st is null ? JudgeStates.NotDone : JudgeStates.Done, st == CommonStatus.Waived ? Msg.T("已抵免", "Waived") : null));
        }
        var ok = done >= r.Required;
        var unit = Msg.T("學期", "semesters");
        var detail = ok
            ? Msg.T($"已完成 {done}／{r.Required} 學期", $"Completed {done}/{r.Required} semesters")
            : Msg.T($"已完成 {done}／{r.Required} 學期，尚缺 {r.Required - done} 學期", $"Completed {done}/{r.Required} semesters, {r.Required - done} short");
        if (waived > 0) detail += Sep + Msg.T($"其中 {waived} 學期為抵免", $"{waived} semester(s) waived");
        return new ThresholdProgress(PhysicalEdKey, Msg.T("體育", "Physical education"), ok ? JudgeStates.Done : JudgeStates.NotDone,
            Msg.T(r.Basis, r.BasisEn ?? r.Basis), detail, ok ? null : r.Required - done, unit, items);
    }

    #endregion

    #region 深耕學園

    private static JsonElement? Detail(CommonInput input, string key)
    {
        if (!input.Items.TryGetValue(key, out var i) || string.IsNullOrWhiteSpace(i.DetailJson)) return null;
        try { return JsonDocument.Parse(i.DetailJson).RootElement.Clone(); }
        catch (JsonException) { return null; }
    }

    private static decimal Dec(JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : 0m;

    private static bool Bool(JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static string? Str(JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static ThresholdProgress Shengeng(ShengengRules r, CommonInput input) =>
        r.Mode == "hours" ? ShengengHours(r, input) : ShengengScore(r, input);

    private static ThresholdProgress ShengengHours(ShengengRules r, CommonInput input)
    {
        var d = Detail(input, CommonKeys.ShengengHours);
        decimal pa = Dec(d, "publicAffairs"), svc = Dec(d, "service"), art = Dec(d, "art"), hum = Dec(d, "humanities");
        var artCounted = Math.Min(art, r.ArtCap);
        var humCounted = Math.Min(hum, r.HumanitiesCap);
        var hours = Msg.T("小時", "hours");

        ThresholdItem Item(string zh, string en, decimal cur, decimal target, string? note = null) =>
            new(Msg.T(zh, en), cur, target, hours, cur >= target ? JudgeStates.Done : JudgeStates.NotDone, note);

        var items = new List<ThresholdItem>
        {
            Item("公共事務", "Public affairs", pa, r.PublicAffairsMin),
            Item("服務學習", "Service learning", svc, r.ServiceMin),
            Item("藝文：藝術類", "Arts: art", artCounted, r.ArtCap,
                art > r.ArtCap ? Msg.T($"超過上限的 {F(art - r.ArtCap)} 小時不計入", $"{F(art - r.ArtCap)} hours over the cap are not counted") : null),
            Item("藝文：人文類", "Arts: humanities", humCounted, r.HumanitiesCap,
                hum > r.HumanitiesCap ? Msg.T($"超過上限的 {F(hum - r.HumanitiesCap)} 小時不計入", $"{F(hum - r.HumanitiesCap)} hours over the cap are not counted") : null),
            Item("藝文合計", "Arts total", artCounted + humCounted, r.ArtTotalMin),
        };
        var ok = items.All(i => i.State == JudgeStates.Done);

        var parts = new List<string>();
        if (pa < r.PublicAffairsMin) parts.Add(Msg.T($"公共事務尚缺 {F(r.PublicAffairsMin - pa)} 小時", $"public affairs {F(r.PublicAffairsMin - pa)} h short"));
        if (svc < r.ServiceMin) parts.Add(Msg.T($"服務學習尚缺 {F(r.ServiceMin - svc)} 小時", $"service learning {F(r.ServiceMin - svc)} h short"));
        if (artCounted < r.ArtCap) parts.Add(Msg.T($"藝術類尚缺 {F(r.ArtCap - artCounted)} 小時", $"arts (art) {F(r.ArtCap - artCounted)} h short"));
        if (humCounted < r.HumanitiesCap) parts.Add(Msg.T($"人文類尚缺 {F(r.HumanitiesCap - humCounted)} 小時", $"arts (humanities) {F(r.HumanitiesCap - humCounted)} h short"));
        var over = new List<string>();
        if (art > r.ArtCap) over.Add(Msg.T($"藝術類超過上限的 {F(art - r.ArtCap)} 小時不計入", $"{F(art - r.ArtCap)} h of the art category over the cap not counted"));
        if (hum > r.HumanitiesCap) over.Add(Msg.T($"人文類超過上限的 {F(hum - r.HumanitiesCap)} 小時不計入", $"{F(hum - r.HumanitiesCap)} h of the humanities category over the cap not counted"));

        string detail;
        if (ok) detail = Msg.T("四項時數都已達標", "All hour requirements are met");
        else detail = Msg.T($"藝文合計 {F(artCounted + humCounted)}／{F(r.ArtTotalMin)} 小時；尚缺：", $"Arts total {F(artCounted + humCounted)}/{F(r.ArtTotalMin)} h; still needed: ") + string.Join(Msg.T("、", ", "), parts);
        if (over.Count > 0) detail += Sep + string.Join(Sep, over);
        if (d is null) detail = Msg.T("尚未填寫；", "Nothing entered yet; ") + detail;

        var shortfall = Math.Max(0, r.PublicAffairsMin - pa) + Math.Max(0, r.ServiceMin - svc) + (r.ArtCap - artCounted) + (r.HumanitiesCap - humCounted);
        return new ThresholdProgress(ShengengKey, Msg.T("深耕學園", "Deep Cultivation Program"), ok ? JudgeStates.Done : JudgeStates.NotDone,
            Msg.T(r.Source.Document, r.Source.DocumentEn ?? r.Source.Document), detail, ok ? null : shortfall, hours, items);
    }

    private static ThresholdProgress ShengengScore(ShengengRules r, CommonInput input)
    {
        var d = Detail(input, CommonKeys.ShengengScore);
        input.Items.TryGetValue(CommonKeys.ShengengScore, out var item);
        var score = item?.Value ?? 0;
        var points = Msg.T("分", "points");
        var items = new List<ThresholdItem>
        {
            new(Msg.T("總分", "Total score"), score, r.MinScore, points, score >= r.MinScore ? JudgeStates.Done : JudgeStates.NotDone, null),
        };
        var missing = new List<string>();
        foreach (var c in r.Categories)
        {
            var joined = Bool(d, c.Key);
            items.Add(new ThresholdItem(c.DisplayName, joined ? r.MinTimesEach : 0, r.MinTimesEach, Msg.T("次", "times"),
                joined ? JudgeStates.Done : JudgeStates.NotDone, null));
            if (!joined) missing.Add(c.DisplayName);
        }
        var ok = score >= r.MinScore && missing.Count == 0;
        var parts = new List<string>();
        if (score < r.MinScore) parts.Add(Msg.T($"尚缺 {F(r.MinScore - score)} 分", $"{F(r.MinScore - score)} point(s) short"));
        if (missing.Count > 0) parts.Add(Msg.T($"尚未參加：{string.Join("、", missing)}", $"Not yet joined: {string.Join(", ", missing)}"));
        var detail = ok
            ? Msg.T($"總分 {F(score)}／{F(r.MinScore)}，四類都已參加", $"Score {F(score)}/{F(r.MinScore)}; all four categories joined")
            : Msg.T($"總分 {F(score)}／{F(r.MinScore)}；", $"Score {F(score)}/{F(r.MinScore)}; ") + string.Join(Sep, parts);
        if (item is null) detail = Msg.T("尚未填寫；", "Nothing entered yet; ") + detail;
        return new ThresholdProgress(ShengengKey, Msg.T("深耕學園", "Deep Cultivation Program"), ok ? JudgeStates.Done : JudgeStates.NotDone,
            Msg.T(r.Source.Document, r.Source.DocumentEn ?? r.Source.Document), detail, ok || score >= r.MinScore ? null : r.MinScore - score, points, items);
    }

    #endregion

    #region 英文畢業門檻

    public static string ReviewNote => Msg.T("須經語文中心審核登錄", "Must be reviewed and registered by the Language Center");
    public static string RegisterReminder => Msg.T("須持成績單正本至語文中心辦理登錄", "Bring the original transcript to the Language Center to register it");

    private static ThresholdProgress EnglishTest(EnglishTestRules r, CommonInput input)
    {
        var name = Msg.T("英文畢業門檻", "English graduation requirement");
        var doc = Msg.T("長庚大學英文畢業門檻實施辦法", r.Source.DocumentEn ?? r.Source.Document);
        var d = Detail(input, CommonKeys.EnglishTest);
        var key = Str(d, "method");
        var method = key is null ? null : r.Methods.FirstOrDefault(m => m.Key == key);
        if (method is null)
            return new ThresholdProgress(EnglishTestKey, name, JudgeStates.NotDone, doc, Msg.T("尚未選擇通過方式", "No passing method selected yet"), null, null,
                [new ThresholdItem(Msg.T("通過方式", "Passing method"), null, null, null, JudgeStates.NotDone, null)]);

        var basis = Msg.T($"{doc} {method.Article}", $"{doc}, {method.Article}");
        var mname = method.DisplayName;
        ThresholdProgress Result(string state, string detail, decimal? shortfall, string? unit, ThresholdItem item) =>
            new(EnglishTestKey, name, state, basis, detail, shortfall, unit, [item]);

        switch (method.Type)
        {
            case "review":
                return Result(JudgeStates.Pending, ReviewNote, null, null,
                    new ThresholdItem(mname, null, null, null, JudgeStates.Pending, ReviewNote));

            case "flag":
            {
                var ok = Bool(d, "passed");
                var detail = ok ? Msg.T($"{mname}：已通過", $"{mname}: passed") + Sep + RegisterReminder : Msg.T($"{mname}：尚未通過", $"{mname}: not passed yet");
                return Result(ok ? JudgeStates.Done : JudgeStates.NotDone, detail, null, null,
                    new ThresholdItem(mname, ok ? 1 : 0, 1, null, ok ? JudgeStates.Done : JudgeStates.NotDone, ok ? RegisterReminder : null));
            }

            case "min_score":
            {
                var min = method.Min ?? 0;
                var unit = Msg.T(method.Unit ?? "", method.UnitEn ?? method.Unit ?? "");
                var has = d is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty("score", out var sv) && sv.ValueKind == JsonValueKind.Number;
                var score = Dec(d, "score");
                if (!has)
                    return Result(JudgeStates.NotDone, Msg.T($"{mname}：尚未填寫分數（標準 {F(min)}）", $"{mname}: no score entered (standard {F(min)})"), min, unit,
                        new ThresholdItem(mname, null, min, unit, JudgeStates.NotDone, null));
                if (score >= min)
                    return Result(JudgeStates.Done, Msg.T($"{mname} {F(score)}，已達標準 {F(min)}", $"{mname} {F(score)} meets the standard of {F(min)}") + Sep + RegisterReminder, null, unit,
                        new ThresholdItem(mname, score, min, unit, JudgeStates.Done, RegisterReminder));
                var diff = min - score;
                var note = Msg.T($"{mname}差 {F(diff)} {unit}（標準 {F(min)}）", $"{mname} is {F(diff)} {unit} below the standard of {F(min)}");
                return Result(JudgeStates.NotDone, note, diff, unit, new ThresholdItem(mname, score, min, unit, JudgeStates.NotDone, note));
            }

            default: // peili
            {
                var notes = new List<string>();
                var sums = method.Groups.ToDictionary(g => g.Key, _ => 0m);
                var filled = true;
                foreach (var p in method.Parts)
                {
                    var has = d is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(p.Key, out var pv) && pv.ValueKind == JsonValueKind.Number;
                    var v = Dec(d, p.Key);
                    if (!has) { filled = false; continue; }
                    sums[p.Group] += v;
                    if (v < p.Min)
                        notes.Add(Msg.T($"{p.Name} {F(v)} 低於單項標準 {F(p.Min)}", $"{p.NameEn ?? p.Name} {F(v)} is below the per-part standard of {F(p.Min)}"));
                }
                if (!filled)
                    return Result(JudgeStates.NotDone, Msg.T($"{mname}：四項分數都要填寫", $"{mname}: all four scores are required"), null, null,
                        new ThresholdItem(mname, null, null, null, JudgeStates.NotDone, null));
                foreach (var g in method.Groups)
                    if (sums[g.Key] < g.Min)
                        notes.Add(Msg.T($"{g.Name}合計 {F(sums[g.Key])} 低於標準 {F(g.Min)}", $"{g.NameEn ?? g.Name} total {F(sums[g.Key])} is below the standard of {F(g.Min)}"));
                var ok = notes.Count == 0;
                var detail = ok ? Msg.T($"{mname}：各項都達標準", $"{mname}: all standards met") + Sep + RegisterReminder : string.Join(Sep, notes);
                return Result(ok ? JudgeStates.Done : JudgeStates.NotDone, detail, null, null,
                    new ThresholdItem(mname, null, null, null, ok ? JudgeStates.Done : JudgeStates.NotDone, ok ? RegisterReminder : detail));
            }
        }
    }

    #endregion
}
