using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace SAFinal.Server.Services.Chat;

/// <summary>
/// 課業諮詢流程（FR-09、BR-06、QR-04；ARCHITECTURE 3.6）。不讀取任何學生資料。
/// 流程：限流 → 個人資料判斷 → 理解問題（LLM，失敗改走關鍵字）→ 決定系所與入學年度 → 檢索（依系所與年度限縮）
/// → 缺系所或年度時由程式反問 → 回答（LLM，只讀檢索到的段落，出處經程式驗證）→ 失敗退回摘錄。
/// </summary>
public partial class ChatService(
    IKnowledgeIndexProvider indexes, ILlmClient llm, ChatRateLimiter limiter,
    DepartmentAliasSource aliases, IOptions<LlmOptions> llmOptions, ILogger<ChatService> log)
{
    public const int MaxQuestionLength = 300;
    public const int MaxHistoryTurns = 6;
    public const int MaxHistoryTextLength = 300;
    /// <summary>一次最多送給回答模型的段落數（含各版本展開）。</summary>
    public const int MaxChunks = 12;
    private const int SearchTake = 8;
    /// <summary>科目表段落最高分達到全體最高分的這個比例（85%，4.1 以 60 題重新校正），就當成科目表（系所規定）的問題（沒有系所就反問，design D5）。</summary>
    public const double CurriculumFocusRatio = 0.85;
    /// <summary>展開各版本比對時，只看分數達科目表最高分這個比例的段落（避免把不相關的類別也展開）。</summary>
    public const double SeriesRelevance = 0.7;
    private const string DefaultProgram = "學士班";

    public static string Disclaimer => ChatPrompts.Disclaimer;
    public static string RedirectAnswer => ChatPrompts.RedirectAnswer;
    public const string RedirectTo = "/progress";
    public static string RateLimitedMessage => ChatPrompts.RateLimitedMessage;

    /// <summary>英文模式下 LLM 回答「條文沒寫」時要說的固定句；ChatService 靠它辨認並改成查不到。</summary>
    public const string EnglishNotFoundPhrase = "Not found in the provided regulations";
    private const string ChineseNotFoundPhrase = "資料中查不到";

    // BR-06④：需要個人資料的問題不回答，改為引導到進度頁。規則型問題（怎麼申請、規定為何）不算。
    [GeneratedRegex(@"我(還|已經|現在|目前|總共|一共)?(差|缺|修了|修過|累積|拿到|共有|有)[^，。？?]{0,8}學分|(還差|還缺|還需要修|還要修)[^，。？?]{0,6}學分")]
    private static partial Regex PersonalCredits();

    [GeneratedRegex(@"我的(學分|成績|必修|修課|進度|畢業進度|畢業門檻)(?!.*(怎麼|如何|申請|辦法|規定))")]
    private static partial Regex PersonalRecords();

    [GeneratedRegex(@"我(能不能|可不可以|可以|會不會|有沒有|是否|夠不夠|符不符合)[^，。？?]{0,10}(畢業|退學|延畢|達到畢業|符合畢業)")]
    private static partial Regex PersonalEligibility();

    [GeneratedRegex(@"我.{0,8}(哪些|哪幾門|哪門)[^，。？?]{0,6}(沒修|未修|沒過|不及格|沒通過)")]
    private static partial Regex PersonalMissing();

    /// <summary>
    /// 段落編號標記（design D6）：半形 [S1]、全形［S1］，可合寫成 [S1, S3]、[S1，S3]、[S1、S3]；[S1][S3] 是兩個標記。
    /// 前面的空白一併吃掉，換成 [n] 後不留多餘空白。
    /// </summary>
    [GeneratedRegex(@"[ \t]*[\[［][ \t]*[SsＳｓ][ \t]*[0-9０-９]+(?:[ \t]*[,，、;；][ \t]*[SsＳｓ]?[ \t]*[0-9０-９]+)*[ \t]*[\]］]")]
    private static partial Regex SourceTag();

    [GeneratedRegex(@"[0-9０-９]+")]
    private static partial Regex Digits();

    /// <summary>回答重試時，回答逾時剩餘時間少於這個值就不重試（design D6）。</summary>
    public static readonly TimeSpan MinRetryRemaining = TimeSpan.FromSeconds(3);

    public Task<ChatResult> AskAsync(string? question, string source, CancellationToken ct = default) =>
        AskAsync(new ChatRequest(question), source, null, ct);

    /// <summary>
    /// 回答一則問題。onStage 在每個處理階段開始時呼叫（understanding／searching／answering，只送實際執行的步驟）。
    /// 輸入錯誤（400）與限流（429）丟 <see cref="ServiceException"/>，這些都發生在任何階段事件之前。
    /// </summary>
    public async Task<ChatResult> AskAsync(ChatRequest request, string source, Func<string, Task>? onStage = null, CancellationToken ct = default)
    {
        // 輸入驗證
        var q = request.Question?.Trim();
        if (string.IsNullOrEmpty(q)) throw ServiceException.Invalid(Msg.T("請輸入問題", "Please enter a question"), "question");
        if (q.Length > MaxQuestionLength) throw ServiceException.Invalid(Msg.T($"問題請在 {MaxQuestionLength} 字以內", $"Please keep your question within {MaxQuestionLength} characters"), "question");

        // 步驟 1：限流（每則問題計一次，不論後面呼叫幾次 LLM）。超過就在這裡結束，不檢索也不呼叫 LLM
        if (!limiter.TryAcquire(source))
            throw new ServiceException(429, RateLimitedMessage, "rate_limited");

        var index = await indexes.GetAsync(ct);
        var detector = aliases.For(index);
        var history = CleanHistory(request.History);
        var regulationSources = index.Regulations.Select(r => new ChatSource(r.Name, r.Amended.ToString("yyyy-MM-dd"), KnowledgeSourceTypes.Regulation)).ToList();

        async Task Stage(string name) { if (onStage is not null) await onStage(name); }

        IReadOnlyList<ChatSource> SourcesOf(IEnumerable<KnowledgeChunk>? used)
        {
            var list = new List<ChatSource>(regulationSources);
            foreach (var c in (used ?? []).Where(c => c.SourceType != KnowledgeSourceTypes.Regulation).DistinctBy(c => (c.SourceType, c.SourceName)))
                list.Add(new ChatSource(c.SourceName, c.SourceDate?.ToString("yyyy-MM-dd"), c.SourceType));
            return list;
        }

        ChatResult Result(string kind, string answer, string mode, IReadOnlyList<KnowledgeChunk>? used = null,
            string? fallbackReason = null, ChatClarify? clarify = null, string? redirectTo = null) =>
            new(kind, answer, mode, fallbackReason,
                (used ?? []).Select(c => new ChatCitation(c.Id, c.Cite, KnowledgeIndex.Truncate(c.Text, 400), c.SourceType, c.SourceUrl)).ToList(),
                clarify, redirectTo, Disclaimer, SourcesOf(used));

        // 步驟 2：個人資料問題（正規式先執行，命中就直接引導，不呼叫 LLM）
        if (IsPersonalQuestion(q)) return Result(ChatKinds.Redirect, RedirectAnswer, ChatModes.Extract, redirectTo: RedirectTo);

        // 步驟 3：理解問題（LLM）。沒有設定 LLM、逾時、失敗或輸出不合格都改走關鍵字流程，不直接回覆查不到
        RouterPlan? plan = null;
        if (llm.IsConfigured)
        {
            await Stage(ChatStages.Understanding);
            plan = (await new QuestionRouter(llm, llmOptions.Value, log).RouteAsync(q, history, detector, ct)).Plan;
        }

        switch (plan?.Intent)
        {
            case RouterIntents.Personal:
                return Result(ChatKinds.Redirect, RedirectAnswer, ChatModes.Extract, redirectTo: RedirectTo);
            case RouterIntents.Guide or RouterIntents.OffTopic when plan is not null:
            {
                var fixedText = plan.Intent == RouterIntents.Guide ? ChatPrompts.GuideText : ChatPrompts.OffTopicText;
                return Result(ChatKinds.Guide, plan.Reply ?? fixedText, plan.Reply is null ? ChatModes.Extract : ChatModes.Llm);
            }
            case RouterIntents.Clarify when plan is not null:
            {
                var text = plan.Clarify?.Question ?? ChatPrompts.ClarifyMeaningText;
                var options = plan.Clarify?.Options ?? [];
                return Result(ChatKinds.Clarify, text, plan.Clarify?.Question is null ? ChatModes.Extract : ChatModes.Llm,
                    clarify: new ChatClarify(text, ChatClarifyNeeds.Meaning, options));
            }
        }

        // 步驟 4：決定系所、入學年度與修讀方式。順序：本則問題 → 對話中先前提過的 → 聊天框選擇
        var userTexts = history.Where(t => t.Role == "user").Select(t => t.Text).Reverse().ToList();
        var dept = detector.Detect(q) ?? plan?.Department ?? userTexts.Select(detector.Detect).FirstOrDefault(d => d is not null) ?? detector.Resolve(request.Department);
        var year = detector.DetectYear(q) ?? plan?.AdmissionYear ?? userTexts.Select(detector.DetectYear).FirstOrDefault(y => y is not null)
                   ?? (request.AdmissionYear is { } ry && detector.SupportedYears.Contains(ry) ? ry : null);
        var studyMode = DepartmentDetector.DetectStudyMode(q) ?? userTexts.Select(DepartmentDetector.DetectStudyMode).FirstOrDefault(m => m is not null);

        // 步驟 5：檢索。原問題一定是其中一組查詢；理解模型改寫的字詞、補完的問題一起查
        await Stage(ChatStages.Searching);
        // 問題本身（含補完的問題、追問退路）；理解模型改寫的檢索字詞另外加在後面
        var texts = new List<string> { Expand(q) };
        if (plan is not null && plan.StandaloneQuestion != q) texts.Add(Expand(plan.StandaloneQuestion));
        // 追問的退路：短句（例如反問後只回答「資管系」「114」）把上一則提問接在前面再查一次。
        // 理解模型沒補完問題（失敗，或原樣照抄）時才需要
        if (userTexts.Count > 0 && q.Length <= 20 && (plan is null || plan.StandaloneQuestion == q)
            && (plan is null || detector.Detect(q) is not null || detector.DetectYear(q) is not null))
            texts.Add(Expand(userTexts[0] + " " + q));
        var queries = new List<string>(texts);
        if (plan is not null) queries.AddRange(plan.Queries);
        // 科目表段落的標示用系所全名（「資訊管理學系 114 學年度入學科目表：必修」），學生寫的是簡稱（「資管系」）；
        // 把簡稱換成全名再查一次，關鍵字流程才對得到（原問題仍是其中一組查詢）
        if (dept is not null) queries.AddRange(texts.Select(t => WithDeptName(detector, dept, t)));

        bool InScope(KnowledgeChunk c) => c.SourceType switch
        {
            KnowledgeSourceTypes.Curriculum =>
                (year is null || c.AdmissionYears?.Contains(year.Value) == true)
                && (dept is null || (c.Department == dept.Department && (c.Program ?? DefaultProgram) == dept.Program))
                && (studyMode is null || c.Track is null || c.Track.Contains(studyMode, StringComparison.Ordinal)),
            KnowledgeSourceTypes.Common => year is null || c.AppliesTo(year.Value),
            _ => true,
        };

        var found = index.SearchMany(queries, SearchTake, InScope);
        // 校正 MinScore 用的紀錄（不含問題文字）：最高分、是否屬於課業範圍、是否過門檻
        log.LogDebug("課業諮詢檢索：最高分 {TopScore:0.00}，課業範圍 {InDomain}，通過門檻 {Relevant}", found.TopScore, found.InDomain, found.Relevant);
        var summary = SummaryOf(plan?.StandaloneQuestion ?? q);
        if (!found.Relevant) return Result(ChatKinds.NotFound, ChatPrompts.NotFound(summary), ChatModes.Extract);

        // 步驟 6：缺少系所或年度時，由程式判斷是否反問（design D5），不交給模型決定
        var hits = found.Hits.ToList();
        var notes = new List<string>();
        ChatClarify? appended = null;

        // 這是不是科目表（系所規定）的問題：科目表段落的最高分達到全體最高分的 85%（見 CurriculumFocusRatio）
        var topCurriculum = hits.Where(h => h.Chunk.SourceType == KnowledgeSourceTypes.Curriculum).Select(h => h.Score).DefaultIfEmpty(0).Max();
        var focusRatio = CurriculumRatio(hits);
        // 理解模型改寫的檢索字詞常帶「最低學分」這類法規也常見的字，會把法規分數拉高而蓋過科目表段落；
        // 所以也單看學生自己的說法（原問題、補完的問題與系所全名版本）：任何一種說法單獨查時科目表段落夠突出，就算科目表問題
        if (plan is not null)
            foreach (var t in queries.Take(texts.Count).Concat(dept is null ? Enumerable.Empty<string>() : texts.Select(x => WithDeptName(detector, dept, x))))
            {
                var own = index.SearchMany([t], SearchTake, InScope);
                if (own.Relevant) focusRatio = Math.Max(focusRatio, CurriculumRatio(own.Hits));
            }
        var curriculumFocus = focusRatio >= CurriculumFocusRatio;
        log.LogDebug("課業諮詢科目表比例 {Ratio:0.00}（門檻 {Threshold}）", focusRatio, CurriculumFocusRatio);

        if (dept is null)
        {
            // 問「必修有哪些」這類要看清單的問題，一定要有系所（必修段落很長、詞面分數低，不能只靠分數判斷）
            var needsDept = curriculumFocus
                || (WantsRequiredList(q + " " + (plan?.StandaloneQuestion ?? "")) && hits.Any(h => h.Chunk.SourceType == KnowledgeSourceTypes.Curriculum));
            var regularHits = new List<SearchHit>();
            // 多段問題（「…？另外…？」）逐段判斷：有一段需要系所、另一段是法規問題時，照常回答法規部分，最後附上反問
            var parts = SplitSentences(q);
            if (parts.Count >= 2)
            {
                needsDept = false;
                foreach (var part in parts)
                {
                    var r = index.SearchMany([Expand(part)], SearchTake, InScope);
                    if (!r.Relevant) continue;
                    var topPart = r.Hits.Where(h => h.Chunk.SourceType == KnowledgeSourceTypes.Curriculum).Select(h => h.Score).DefaultIfEmpty(0).Max();
                    if (topPart >= CurriculumFocusRatio * r.Hits[0].Score) needsDept = true;
                    else regularHits.AddRange(r.Hits.Where(h => h.Chunk.SourceType != KnowledgeSourceTypes.Curriculum));
                }
            }

            if (needsDept)
            {
                var clarify = DepartmentClarify(detector, plan);
                var regHits = regularHits.Where(h => h.Score >= KnowledgeIndex.MinScore).GroupBy(h => h.Chunk.Id).Select(g => g.MaxBy(h => h.Score)!)
                    .OrderByDescending(h => h.Score).ToList();
                if (regHits.Count == 0)
                    return Result(ChatKinds.Clarify, clarify.Question, plan?.Clarify?.Question is null ? ChatModes.Extract : ChatModes.Llm, clarify: clarify);
                // 同時有超過門檻的法規段落：照常回答法規部分，最後附上反問
                hits = regHits;
                appended = clarify;
                notes.Add("學生沒有指定系所；這裡只回答與系所無關的部分，不要回答任何系所的學分或必修規定，反問系所的句子由系統接在回答後面。");
            }
            else
            {
                hits = hits.Where(h => h.Chunk.SourceType != KnowledgeSourceTypes.Curriculum).ToList();
            }
        }

        // 補上這類問題一定要看的段落：詞面檢索常把長內容的段落（必修清單）排在後面
        var wanted = new List<string>();
        if (dept is not null)
        {
            var asked = q + " " + (plan?.StandaloneQuestion ?? "");
            if (WantsRequiredList(asked)) wanted.Add("必修");
            if (asked.Contains("替代")) wanted.Add("課程替代");
            if (asked.Contains("學分") && (year is not null || curriculumFocus)) wanted.Add("畢業學分");
            // 必修清單、課程替代放在最前面；畢業學分放在最相關的類別段落後面（摘錄模式只取前兩段，不能被其他類別搶先）
            var forced = index.Chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Curriculum && wanted.Contains(c.Section) && InScope(c)).ToList();
            var topScore = hits[0].Score;
            hits.RemoveAll(h => forced.Any(c => c.Id == h.Chunk.Id));
            SearchHit Forced(KnowledgeChunk c) => new(c, Math.Max(topCurriculum, topScore));
            var credit = forced.Where(c => c.Section == "畢業學分").Select(Forced).ToList();
            var front = forced.Where(c => c.Section != "畢業學分").OrderBy(c => wanted.IndexOf(c.Section)).Select(Forced).ToList();
            var topCategory = hits.FindIndex(h => h.Chunk.SourceType == KnowledgeSourceTypes.Curriculum && h.Chunk.Section is not ("必修" or "課程替代" or "適用年度"));
            hits.InsertRange(front.Count == 0 && topCategory >= 0 ? topCategory + 1 : 0, credit);
            hits.InsertRange(0, front);
            if (wanted.Contains("必修") || wanted.Contains("課程替代")) { curriculumFocus = true; topCurriculum = Math.Max(topCurriculum, hits[0].Score * 0.5); }
        }

        var chunks = hits.Select(h => h.Chunk).ToList();
        if (dept is not null && chunks.Any(c => c.SourceType == KnowledgeSourceTypes.Curriculum))
        {
            notes.Add(year is null
                ? $"學生的系所：{dept.Label}；沒有提供入學年度。"
                : $"學生的系所：{dept.Label}；入學年度：{year}。");

            if (year is null && curriculumFocus)
            {
                // 科目表的問題：只留夠相關的科目表段落，並把該系所各版本的同一段都拿來比對
                // （ContentKey 只依學分數字與選修限制，不含備註）
                var relevant = hits.Where(h => h.Chunk.SourceType == KnowledgeSourceTypes.Curriculum && h.Chunk.Section != "適用年度" && h.Score >= SeriesRelevance * topCurriculum)
                    .Select(h => h.Chunk).ToList();
                chunks = chunks.Where(c => c.SourceType != KnowledgeSourceTypes.Curriculum || relevant.Contains(c)).ToList();
                foreach (var series in relevant.GroupBy(SeriesKey).ToList())
                {
                    var versions = index.Chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Curriculum && SeriesKey(c) == series.Key && InScope(c))
                        .OrderBy(c => c.AdmissionYears?.Min() ?? 0).ToList();
                    var years = versions.SelectMany(c => c.AdmissionYears ?? []).Distinct().Order().ToList();
                    var section = series.First().Section;
                    var same = versions.Select(c => c.ContentKey).Distinct().Count() == 1;

                    if (!same && IsLongSection(section))
                    {
                        // 必修、課程替代這類長內容各年度不同：反問入學年度，不再呼叫回答模型
                        var what = section == "必修" ? Msg.T("必修課", "required courses") : Msg.T("課程替代規則", "course substitution rules");
                        var text = plan?.Clarify?.Question ?? ChatPrompts.ClarifyYear(Msg.IsEn && dept.NameEn is not null ? dept.NameEn : dept.Label, what);
                        return Result(ChatKinds.Clarify, text, plan?.Clarify?.Question is null ? ChatModes.Extract : ChatModes.Llm,
                            clarify: new ChatClarify(text, ChatClarifyNeeds.AdmissionYear, years.Select(ChatPrompts.YearOption).ToList()));
                    }

                    notes.Add(same
                        ? $"「{section}」各版本（適用入學學年度 {YearRange(years)}）的內容相同：請把相同的數字合併說明並寫出適用的學年度；備註有差異時，分年度註明。"
                        : $"「{section}」各版本的內容不同（適用入學學年度 {YearRange(years)}）：請依入學學年度分別列出。");
                    foreach (var v in versions)
                        if (!chunks.Contains(v) && chunks.Count < MaxChunks) chunks.Add(v);
                }
            }
            else if (year is null)
            {
                // 這不是科目表的問題：只留簡短的科目表段落，不展開版本、不反問
                chunks = chunks.Where(c => c.SourceType != KnowledgeSourceTypes.Curriculum || !IsLongSection(c.Section)).ToList();
            }

            // 沿用他年版本：回答要註明
            if (year is { } yr)
                foreach (var c in chunks.Where(c => c.CarriedOver?.ContainsKey(yr) == true).DistinctBy(c => c.SourceName))
                    notes.Add($"{yr} 學年度入學沿用 {c.CarriedOver![yr]} 學年度科目表（{c.SourceName}）：系方尚未公告該年度的科目表。回答時要註明這點。");

            var tracks = chunks.Where(c => c.Track is not null).Select(c => c.Track!).Distinct().ToList();
            if (tracks.Count > 1) notes.Add($"此系所有不同修讀方式的科目表（{string.Join("、", tracks)}），學生沒有指定，請分別說明。");
        }

        // 沒有入學年度時，全校共同規則的兩組規則集（113 以前／114 起）：內容相同的段落只送一段並註明兩組相同，不同就都送
        if (year is null)
            foreach (var g in chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Common).GroupBy(c => c.Section).Where(g => g.Count() > 1).ToList())
            {
                if (g.Select(c => c.ContentKey).Distinct().Count() == 1)
                {
                    foreach (var dup in g.Skip(1)) chunks.Remove(dup);
                    notes.Add($"「{g.Key}」在各入學年度的規則集內容相同（{string.Join("、", g.Select(c => c.Cite.Split('：')[0].Replace("全校共同規則（", "").TrimEnd('）')))}），請合併說明並註明各入學年度相同。");
                }
                else
                {
                    notes.Add($"「{g.Key}」在不同入學年度適用不同的規則集：請依入學學年度分別說明。");
                }
            }
        chunks = chunks.DistinctBy(c => c.Id).Take(MaxChunks).ToList();
        var shownHits = hits.Where(h => chunks.Contains(h.Chunk)).ToList();

        // used：出處清單用到的段落；LLM 模式只含回答實際引用的（依首次出現順序），摘錄模式含全部檢索結果
        ChatResult Final(string answer, string mode, string? reason, IReadOnlyList<KnowledgeChunk>? used = null) =>
            appended is null
                ? Result(ChatKinds.Answer, answer, mode, used ?? chunks, reason)
                : Result(ChatKinds.Answer, answer + "\n\n" + appended.Question, mode, used ?? chunks, reason, appended);

        // 步驟 7：LLM 回答；呼叫失敗或空白、出處編號驗證未通過時各重試一次（共用回答逾時的剩餘時間），
        // 最後仍失敗才退回摘錄模式（QR-04）
        string? fallback;
        if (llm.IsConfigured)
        {
            await Stage(ChatStages.Answering);
            var user = ChatPrompts.BuildAnswerUser(q, plan?.StandaloneQuestion ?? q, chunks, history, notes);
            var system = Msg.IsEn ? ChatPrompts.AnswerSystemEn : ChatPrompts.AnswerSystem;
            var baseCall = llmOptions.Value.ForAnswer();
            var clock = Stopwatch.StartNew();
            var content = user;
            fallback = FallbackReasons.LlmError;

            for (var attempt = 0; ; attempt++)
            {
                var call = attempt == 0 ? baseCall : baseCall with { Timeout = baseCall.Timeout - clock.Elapsed };
                LlmReply reply;
                try
                {
                    reply = await llm.CompleteAsync(system, content, call, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (OperationCanceledException) { reply = LlmReply.TimedOut; }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "課業諮詢回答呼叫丟出例外（第 {Attempt} 次）", attempt + 1);
                    reply = LlmReply.Failed;
                }

                string retryReason;
                if (reply.Failure == LlmFailure.Timeout)
                {
                    fallback = FallbackReasons.Timeout;
                    log.LogWarning("課業諮詢退回摘錄模式：{Reason}（第 {Attempt} 次呼叫）", fallback, attempt + 1);
                    break;
                }
                if (!reply.Ok || string.IsNullOrWhiteSpace(reply.Text))
                {
                    fallback = FallbackReasons.LlmError;
                    retryReason = reply.Ok ? "回答內容空白" : "回答呼叫失敗";
                    content = user;
                }
                else
                {
                    var check = CheckCitations(reply.Text, chunks.Count);
                    if (check.Ok)
                    {
                        var cited = check.Order.Select(n => chunks[n - 1]).ToList();
                        return Final(RenumberCitations(reply.Text, check.Order), ChatModes.Llm, null, cited);
                    }
                    if (check.NoMarks && SaysNotFound(reply.Text))
                        return Result(ChatKinds.NotFound, ChatPrompts.NotFound(summary), ChatModes.Extract);
                    fallback = FallbackReasons.CitationMismatch;
                    retryReason = ChatPrompts.CitationFailureReason(check.Missing, chunks.Count);
                    log.LogWarning("課業諮詢回答出處驗證未通過（第 {Attempt} 次）：{Reason}。模型原文（前 500 字）：{Raw}", attempt + 1, retryReason, KnowledgeIndex.Truncate(reply.Text, 500));
                    content = ChatPrompts.BuildCitationRetryUser(user, reply.Text, retryReason);
                }

                if (attempt >= 1) break;
                var remaining = baseCall.Timeout - clock.Elapsed;
                if (remaining < MinRetryRemaining)
                {
                    log.LogWarning("課業諮詢回答不重試：剩餘時間 {Remaining:0.#} 秒不足 {Min:0.#} 秒（原因：{Reason}）", remaining.TotalSeconds, MinRetryRemaining.TotalSeconds, retryReason);
                    break;
                }
                log.LogWarning("課業諮詢回答重試第 {Retry} 次，原因：{Reason}，剩餘 {Remaining:0.#} 秒", attempt + 1, retryReason, remaining.TotalSeconds);
            }
            log.LogWarning("課業諮詢退回摘錄模式：{Reason}", fallback);
        }
        else
        {
            fallback = FallbackReasons.NotConfigured;
        }

        return Final(BuildExtractAnswer(index, queries[0], shownHits, chunks, year), ChatModes.Extract, fallback);
    }

    #region 輔助

    /// <summary>把文字中的系所簡稱換成全名；文字沒提到系所（系所來自對話或聊天框選擇）就在前面加上全名。</summary>
    private static string WithDeptName(DepartmentDetector detector, DeptEntry dept, string text)
    {
        if (detector.DetectMatch(text) is { } m && m.Entry.Same(dept))
            return text[..m.Pos] + dept.Department + " " + text[(m.Pos + m.Term.Length)..];
        return dept.Department + " " + text;
    }

    /// <summary>科目表段落的最高分占全體最高分的比例（hits 已依分數排序）；沒有結果為 0。</summary>
    private static double CurriculumRatio(IReadOnlyList<SearchHit> hits) =>
        hits.Count == 0 ? 0 : hits.Where(h => h.Chunk.SourceType == KnowledgeSourceTypes.Curriculum).Select(h => h.Score).DefaultIfEmpty(0).Max() / hits[0].Score;

    private string Expand(string text) => Msg.IsEn ? EnglishQuestion.SearchQuery(text) : text;

    /// <summary>把問題依問號、句號、分號切成幾段（每段至少 4 個字）。</summary>
    private static List<string> SplitSentences(string q) =>
        Regex.Split(q, @"[？?。；;！!]").Select(p => p.Trim()).Where(p => p.Length >= 4).ToList();

    private static string SummaryOf(string text) => text.Length <= 40 ? text : text[..40] + "…";

    private static bool IsPersonalQuestion(string q) => IsPersonal(q) || (Msg.IsEn && EnglishQuestion.IsPersonal(q));

    private static bool IsPersonal(string q) =>
        PersonalCredits().IsMatch(q) || PersonalRecords().IsMatch(q) || PersonalEligibility().IsMatch(q) || PersonalMissing().IsMatch(q);

    private static bool SaysNotFound(string text) =>
        text.Contains(ChineseNotFoundPhrase) || (Msg.IsEn && text.Contains(EnglishNotFoundPhrase, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 整理前端送來的對話紀錄（design D8）：只留 user／assistant 且有內容的，最多最近 6 則，每則截到 300 字；
    /// 學生自己打的、命中個人資料樣式的問題不送給 LLM（BR-06）。
    /// </summary>
    public static IReadOnlyList<ChatTurn> CleanHistory(IReadOnlyList<ChatTurn>? raw)
    {
        if (raw is null) return [];
        var turns = new List<ChatTurn>();
        foreach (var t in raw)
        {
            var role = t?.Role?.Trim().ToLowerInvariant();
            var text = t?.Text?.Trim();
            if (role is not ("user" or "assistant") || string.IsNullOrEmpty(text)) continue;
            turns.Add(new ChatTurn(role, text.Length > MaxHistoryTextLength ? text[..MaxHistoryTextLength] : text));
        }
        return turns.TakeLast(MaxHistoryTurns).Where(t => t.Role != "user" || !IsPersonalQuestion(t.Text)).ToList();
    }

    private static string SeriesKey(KnowledgeChunk c) => $"{c.Department}|{c.Program}|{c.Track}|{c.Section}";

    // 問「必修有哪些」這類要看清單的問題（只問必修學分數的不算）
    [GeneratedRegex(@"必修[^，。？?]{0,8}(哪些|哪幾|什麼|清單|列出|科目|課程)|(哪些|哪幾|什麼|列出|有)[^，。？?]{0,4}必修|必修課|必修科目|必修課程")]
    private static partial Regex RequiredListIntent();

    private static bool WantsRequiredList(string text) => RequiredListIntent().IsMatch(text);

    private static bool IsLongSection(string section) => section is "必修" or "課程替代";

    /// <summary>連續年度寫成「112～115」，不連續就用頓號列出。</summary>
    public static string YearRange(IEnumerable<int> years)
    {
        var ys = years.Distinct().Order().ToList();
        if (ys.Count == 0) return "";
        return ys.Count > 1 && ys[^1] - ys[0] == ys.Count - 1 ? $"{ys[0]}～{ys[^1]}" : string.Join("、", ys);
    }

    private static ChatClarify DepartmentClarify(DepartmentDetector detector, RouterPlan? plan)
    {
        var options = detector.Catalog.Select(e => Msg.IsEn && !string.IsNullOrEmpty(e.NameEn) ? e.NameEn! : e.Label).ToList();
        return new ChatClarify(plan?.Clarify?.Question ?? ChatPrompts.ClarifyDepartment, ChatClarifyNeeds.Department, options);
    }

    /// <summary>
    /// 摘錄模式（design D6）：第一句說明、最多 2 段的重點句（ExtractPassage，不貼整條），其餘段落只放在出處清單。
    /// 各版本內容相同的段落只列一次；沿用他年版本時註明。
    /// </summary>
    private static string BuildExtractAnswer(KnowledgeIndex index, string question, IReadOnlyList<SearchHit> hits, IReadOnlyList<KnowledgeChunk> chunks, int? year)
    {
        var sb = new StringBuilder(Msg.T("我找到以下相關規定，但沒辦法自動整理成答案，請參考原文：",
            "I found the following relevant rules, but could not turn them into an answer automatically. Please see the original text:"));
        var shown = new List<SearchHit>();
        foreach (var h in hits)
        {
            if (shown.Count >= 2) break;
            // 第二段分數明顯較低時不放進答案（仍在出處清單裡）
            if (shown.Count == 1 && h.Score < hits[0].Score * 0.6) break;
            // 同一系所同一段、內容相同的其他版本不重複列
            if (h.Chunk.ContentKey is not null && shown.Any(s => s.Chunk.ContentKey == h.Chunk.ContentKey && s.Chunk.Department == h.Chunk.Department && s.Chunk.Section == h.Chunk.Section)) continue;
            shown.Add(h);
        }
        foreach (var h in shown)
        {
            sb.Append("\n\n【").Append(h.Chunk.Cite).Append("】\n");
            sb.Append(index.ExtractPassage(h.Chunk, question));
            if (year is null && h.Chunk.SourceType == KnowledgeSourceTypes.Curriculum)
            {
                // 沒有入學年度：註明這段適用哪些年度（各版本內容相同的合併成一段）；其他年度內容不同時提醒看出處清單
                var series = chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Curriculum && SeriesKey(c) == SeriesKey(h.Chunk)).ToList();
                var ys = series.Where(c => c.ContentKey == h.Chunk.ContentKey).SelectMany(c => c.AdmissionYears ?? []).Distinct().ToList();
                var others = series.Any(c => c.ContentKey != h.Chunk.ContentKey);
                if (ys.Count > 0)
                    sb.Append('\n').Append(Msg.T(
                        $"（適用 {YearRange(ys)} 學年度入學{(others ? "；其他入學年度的內容不同，請見出處清單" : "")}）",
                        $"(Applies to admission years {YearRange(ys)}{(others ? "; other admission years differ, see the sources list" : "")})"));
            }
            if (year is { } y && h.Chunk.CarriedOver?.TryGetValue(y, out var from) == true)
                sb.Append('\n').Append(Msg.T($"（{y} 學年度入學沿用 {from} 學年度科目表）", $"(Admission year {y} uses the year {from} curriculum table)"));
        }
        return sb.ToString();
    }

    /// <summary>出處驗證結果：Order 是合法編號（1 起算）依首次出現順序；Missing 是不存在的編號；NoMarks 表示完全沒有編號。</summary>
    public sealed record CitationCheck(bool Ok, IReadOnlyList<int> Order, IReadOnlyList<int> Missing, bool NoMarks);

    /// <summary>
    /// 出處驗證（design D6），只檢查段落編號：① 回答中所有 [S數字]（半形、全形、合寫都可）都必須是本次送出的編號（1～chunkCount）；
    /// ② 至少要有一個編號。正文的「第N條」與括號文字不再檢查。
    /// </summary>
    public static CitationCheck CheckCitations(string answer, int chunkCount)
    {
        var order = new List<int>();
        var missing = new List<int>();
        var any = false;
        foreach (Match tag in SourceTag().Matches(answer))
            foreach (Match d in Digits().Matches(tag.Value))
            {
                any = true;
                var n = ParseNumber(d.Value) ?? 0;
                if (n < 1 || n > chunkCount) { if (!missing.Contains(n)) missing.Add(n); }
                else if (!order.Contains(n)) order.Add(n);
            }
        return new(any && missing.Count == 0, order, missing, !any);
    }

    /// <summary>出處驗證是否通過（見 <see cref="CheckCitations"/>）。</summary>
    public static bool CitesOnlyRetrieved(string answer, IReadOnlyList<KnowledgeChunk> chunks) => CheckCitations(answer, chunks.Count).Ok;

    /// <summary>把回答中的編號依首次出現順序換成 [1]、[2]……（order 是 <see cref="CheckCitations"/> 的 Order）；合寫的編號拆開對應。</summary>
    public static string RenumberCitations(string answer, IReadOnlyList<int> order) =>
        SourceTag().Replace(answer, m => string.Concat(Digits().Matches(m.Value)
            .Select(d => $"[{((List<int>)[.. order]).IndexOf(ParseNumber(d.Value) ?? 0) + 1}]"))).Trim();

    /// <summary>阿拉伯數字（含全形）與中文數字（到 999）轉整數；無法解析回傳 null。</summary>
    public static int? ParseNumber(string s)
    {
        var ascii = new string(s.Select(c => c is >= '０' and <= '９' ? (char)(c - '０' + '0') : c).ToArray());
        if (int.TryParse(ascii, out var n)) return n;

        const string digits = "〇一二三四五六七八九";
        int total = 0, current = 0;
        foreach (var c in s)
        {
            var d = c == '零' ? 0 : digits.IndexOf(c);
            if (d >= 0) current = d;
            else if (c == '十') { total += (current == 0 ? 1 : current) * 10; current = 0; }
            else if (c == '百') { total += (current == 0 ? 1 : current) * 100; current = 0; }
            else return null;
        }
        return total + current;
    }

    #endregion
}
