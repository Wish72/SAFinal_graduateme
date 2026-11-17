using System.Text.RegularExpressions;

namespace SAFinal.Server.Services.Chat;

/// <summary>
/// 英文問題的處理（課業諮詢英文模式，design D5）：條文索引是中文，所以英文問題先展開成中文關鍵詞再檢索；
/// 並辨識「需要個人修課資料」的英文問法，導向畢業進度頁（BR-06④）。只在請求語言為英文時使用，中文問題完全不經過這裡。
/// </summary>
public static partial class EnglishQuestion
{
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    // 英文詞（正規表示式）→ 對應的中文檢索詞；多條規則可同時命中，結果去重後接在問題後面
    private static readonly (Regex Pattern, string[] Terms)[] Keywords =
    [
        (new(@"\bcredits?\b", Opts), ["學分"]),
        (new(@"\b(semesters?|terms?)\b", Opts), ["學期"]),
        (new(@"\b(minimum|min|at least|lowest|lower limit|least)\b", Opts), ["最少", "最低", "下限"]),
        (new(@"\b(maximum|max|at most|highest|upper limit|limit|cap)\b|\boverload", Opts), ["最多", "最高", "上限"]),
        (new(@"\b(withdraw|withdrawal|withdrawing|drop|dropping)\b", Opts), ["停修", "退選"]),
        (new(@"\b(transfer(red|ring)? credits?|credit transfers?|credit waivers?|waive|waiver|exempt(ion)?|recogni[sz]e)\b", Opts), ["抵免", "免修"]),
        (new(@"\b(suspension|suspend(ed|ing)?|leave of absence|take a leave|taking a leave|interrupt(ing)? (my )?studies)\b", Opts), ["休學"]),
        (new(@"\b(resume|resuming|reinstat\w*|return(ing)? (to|from) (school|study))\b", Opts), ["復學"]),
        (new(@"\b(retake|retaking|repeat(ing)?|re-?sit|make-?up course)\b", Opts), ["重修", "補修"]),
        (new(@"\b(graduat\w*|diploma|degree requirements?)\b", Opts), ["畢業"]),
        (new(@"\b(tuition|fees?)\b", Opts), ["學費"]),
        (new(@"\b(grades?|gpa|scores?|marks?|passing|pass mark)\b", Opts), ["成績", "及格", "分數"]),
        (new(@"\b(fail(s|ed|ing|ure)?)\b", Opts), ["不及格", "成績"]),
        (new(@"\b(electives?|optional courses?)\b", Opts), ["選修"]),
        (new(@"\b(required|compulsory|mandatory)\b", Opts), ["必修"]),
        (new(@"\b(course selection|select(ing)? courses?|enrol+(ment|ing)?|regist(er|ration|ering)( for)? (a )?(courses?|classes?)|add(ing)? (a )?(courses?|classes?)|add/drop|pre-?registration)\b", Opts), ["選課", "加退選", "預選"]),
        (new(@"\b(summer (school|session|term|course|courses|class|classes)|summer)\b", Opts), ["暑修", "暑期"]),
        (new(@"\b(double major|second major|dual major)\b", Opts), ["雙主修"]),
        (new(@"\b(minor|minoring)\b", Opts), ["輔系"]),
        (new(@"\b(change (my |of )?(major|department)|switch(ing)? (my )?(major|department)|transfer(ring)? (to|into) (another |a different )?(department|major))\b", Opts), ["轉系"]),
        (new(@"\b(dismiss(al|ed)?|expel(led|sion)?|academic probation|forced withdrawal)\b", Opts), ["退學"]),
        (new(@"\b(prerequisites?|pre-?requisite)\b", Opts), ["先修", "擋修"]),
        (new(@"\b(time conflicts?|schedule conflicts?|clash(es)?|overlap(ping)?)\b", Opts), ["衝堂"]),
        (new(@"\b(general education|gen ?ed)\b", Opts), ["通識"]),
        (new(@"\b(physical education|pe class|military training|national defense)\b", Opts), ["體育", "軍訓", "全民國防"]),
        (new(@"\b(audit(ing)?|sit in)\b", Opts), ["旁聽"]),
        (new(@"\b(absen(ce|t)|attendance|skip(ping)? class|sick leave|ask(ing)? for leave|leave from class)\b|\bleave\b(?! of absence)", Opts), ["請假", "缺課", "曠課"]),
        (new(@"\b(exams?|examinations?|midterms?|finals?|make-?up exams?)\b", Opts), ["考試", "補考"]),
        (new(@"\b(duration of study|years? of study|extend(ed|ing)? (my )?(studies|graduation)|extra year|maximum (study )?period)\b", Opts), ["修業年限", "延畢", "年限"]),
        (new(@"\b(appeal|complain(t)?|review of (my )?grade)\b", Opts), ["申訴", "複核"]),
        (new(@"\b(early graduation|graduate early|graduating early)\b", Opts), ["提前畢業"]),
        (new(@"\b(cross-?school|other universit(y|ies)|inter-?school)\b", Opts), ["校際", "他校"]),
    ];

    /// <summary>問題中的英文關鍵詞對應的中文檢索詞（去重、保持出現順序）；沒有命中回空字串。</summary>
    public static string ChineseKeywords(string question)
    {
        var terms = new List<string>();
        foreach (var (pattern, zh) in Keywords)
            if (pattern.IsMatch(question))
                foreach (var t in zh)
                    if (!terms.Contains(t)) terms.Add(t);
        return string.Join(' ', terms);
    }

    /// <summary>
    /// 英文模式實際送去檢索的文字：問題含中文字時保留原文再加中文關鍵詞；純英文問題只用中文關鍵詞
    /// （英文字母的二元字組對中文條文沒有意義，只會增加雜訊）。
    /// </summary>
    public static string SearchQuery(string question)
    {
        var expanded = ChineseKeywords(question);
        if (question.Any(IsCjk)) return expanded.Length == 0 ? question : $"{question} {expanded}";
        return expanded.Length == 0 ? question : expanded;
    }

    private static bool IsCjk(char c) => c is >= '㐀' and <= '鿿';

    /// <summary>需要用到個人修課資料的英文問法（對應中文的 PersonalCredits／PersonalRecords／PersonalEligibility／PersonalMissing）。</summary>
    public static bool IsPersonal(string q) =>
        PersonalCredits().IsMatch(q) || PersonalRecords().IsMatch(q) || PersonalEligibility().IsMatch(q) || PersonalMissing().IsMatch(q);

    [GeneratedRegex(@"\bhow many (more )?credits (do i (still )?(have|lack|miss|need to (get|earn|take) (to|before) graduat\w*)|have i (earned|taken|completed|passed|got)|am i (still )?(short|missing|lacking))|\bdo i have enough credits\b|\bhow many credits (i have|i've|i currently have)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PersonalCredits();

    [GeneratedRegex(@"\bmy (credits|grades|transcript|progress|graduation (progress|status))\b(?!.*\b(how|apply|rule|regulations?|policy|policies|work|calculated?)\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PersonalRecords();

    [GeneratedRegex(@"\b(can|could|will|am|do) i\b[^.,?]{0,12}\b(graduate|graduating|be expelled|be dismissed|meet (the )?graduation)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PersonalEligibility();

    [GeneratedRegex(@"\bwhich (required )?(courses|classes)\b[^.,?]{0,25}\b(i (haven'?t|have not|still|am missing|didn'?t|did not)|am i missing)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PersonalMissing();
}
