using SAFinal.Server.Models;
using SAFinal.Server.Services.Common;

namespace SAFinal.Server.Services.Progress;

/// <summary>
/// 學分採計（FR-05、BR-01～BR-03；ARCHITECTURE 3.3）。無狀態純函式，輸入版本規則快照與修課紀錄，全程 decimal 不四捨五入（QR-03）。
/// </summary>
public static class CreditProgressCalculator
{
    public const string InDeptKey = "in_dept";
    public const string OtherDeptKey = "other_dept";
    /// <summary>單一領域至少 X 學分的條件在 sub[] 的 key 前綴：domain:&lt;領域&gt;。領域任選是 pick:&lt;名稱&gt;、門數條件是 count:&lt;名稱&gt;。</summary>
    public const string DomainKeyPrefix = SubRequirementEvaluator.DomainKeyPrefix;

    // 原因文字依請求語言產生（Msg）；用屬性而不是常數，測試仍可用 CreditProgressCalculator.ReasonFailed 比對
    public static string ReasonFailed => Msg.T("未通過", "Not passed");
    public static string ReasonUnconfirmed => Msg.T("修課狀態尚未確認", "Course status not yet confirmed");
    public static string ReasonRetake => Msg.T("重修採計規則待註冊組確認", "Retake counting rule pending confirmation by the Registrar");
    public static string ReasonAlreadyCounted => Msg.T("同一門課已採計", "This course has already been counted");
    public static string ReasonOverCap => Msg.T("超過他系承認上限", "Exceeds the other-department credit cap");
    public static string ReasonPeMilitary => Msg.T("體育／全民國防不計入畢業學分", "Physical education / national defense education do not count toward graduation credits");
    public static string ReasonLegacyCategory => Msg.T("舊類別紀錄，不計入畢業學分", "Legacy category record; does not count toward graduation credits");
    public static string ReasonNoCategory => Msg.T("未分類：不在適用科目表內，也未宣告類別", "Uncategorized: not in the applicable curriculum and no category declared");
    public static string ReasonCapMissing => Msg.T("他系選修承認上限的規則未取得", "The rule for the other-department elective cap is not available");
    public static string ReasonDoubleMajor => Msg.T("雙主修學分，在本系畢業學分以外加修", "Double major credits; taken in addition to your department's graduation credits");
    public static string ReasonDeptElectiveMissing => Msg.T("自填系選修，目前學系沒有系選修類別", "Custom department elective, but the current department has no department-elective category");
    public static string ReasonCategoryNotInVersion => Msg.T("課程的類別不在適用科目表的類別內，待確認", "The course's category is not in the applicable curriculum; pending confirmation");

    private static readonly string[] AllCategories =
        [CreditCategories.CollegeRequired, CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd];

    // 版本有學分要求且完整度為 Full：只列規則中有要求的類別（照固定順序）；
    // 沒有任何要求或只有必修資料：維持固定集合（學院共構必修只有版本定義了才列），讓「規則未取得」照常顯示
    private static string[] CategoriesFor(RuleSnapshot rules)
    {
        var defined = rules.CreditRequirements.Select(r => r.Category).ToHashSet();
        if (rules.Completeness == Completeness.Full && defined.Any(c => c != CreditCategories.Total))
            return AllCategories.Where(defined.Contains).ToArray();
        return defined.Contains(CreditCategories.CollegeRequired)
            ? AllCategories
            : AllCategories.Where(c => c != CreditCategories.CollegeRequired).ToArray();
    }

    private static string DefaultName(string category) => category switch
    {
        CreditCategories.CollegeRequired => Msg.T("學院共構必修", "College core required courses"),
        CreditCategories.DeptRequired => Msg.T("系必修", "Department required courses"),
        CreditCategories.DeptElective => Msg.T("系選修", "Department electives"),
        _ => Msg.T("通識", "General education"),
    };

    // 課程落在哪裡：列出的類別之一、他系選修（併入系選修）、不採計（體育／全民國防）、未分類
    private enum SlotKind { Category, OtherDept, Excluded, Unclassified }

    private sealed record Slot(SlotKind Kind, string Category, bool Confirmed, string? PendingReason, string? Domain = null, IReadOnlyList<string>? Tags = null);

    private sealed class Bucket
    {
        public decimal Confirmed, InDept, InProgress, ExtraPending;
        /// <summary>系選修：選修限制條件的候選課程（只含本系、已通過且去重保留、課程採計規則已確認）。</summary>
        public readonly List<SubCandidate> Candidates = [];
        public readonly List<CreditItem> Counted = [], NotCounted = [], Pending = [];
    }

    /// <param name="general">通識計算結果（來自全校共同頁的紀錄）；null 代表沒有任何通識紀錄。通識學分只來自這裡，修課紀錄不產生通識學分。</param>
    /// <param name="addOn">加修上下文（雙主修專用紀錄、輔系課程）；null 代表沒有加修或找不到加修規則，所有課依原規則採計。</param>
    public static CreditProgress Calculate(RuleSnapshot rules, IReadOnlyList<EnrollmentSnapshot> enrollments, GeneralEdResult? general = null, AddOnContext? addOn = null)
    {
        var categories = CategoriesFor(rules);
        // 內部桶子涵蓋全部類別（避免版本沒有該類別時存取失敗）；只有 categories 內的類別會輸出
        var buckets = AllCategories.ToDictionary(c => c, _ => new Bucket());
        var uncatNotCounted = new List<CreditItem>();
        var uncatPending = new List<CreditItem>();
        decimal uncatInProgress = 0;
        var otherPool = new List<EnrollmentSnapshot>();

        // 依學期由早到晚處理：去重取最早、他系超過上限由早採計到滿都靠這個順序
        var ordered = enrollments.OrderBy(e => TermOrder.Parse(e.Term)).ThenBy(e => e.Id).ToList();

        // 採計用的課程與學分（含抵免結果）；清單上的課名維持原課名
        CreditUse Use(EnrollmentSnapshot e) => CreditTransferResolver.Resolve(rules.Classifications, e);

        CreditItem Item(EnrollmentSnapshot e, string? reason = null, string? note = null, decimal? credits = null)
        {
            var use = Use(e);
            var notes = new[] { note, CreditTransferResolver.ItemNote(use, e) }.OfType<string>().ToList();
            return new(e.Id, e.CourseName, e.CourseNameEn, credits ?? use.Credits, e.Term, reason,
                notes.Count == 0 ? null : string.Join(Msg.T("；", "; "), notes));
        }

        // 把「不採計」或「待確認」的紀錄放進所屬位置
        void Put(Slot slot, EnrollmentSnapshot e, bool pending, string reason)
        {
            switch (slot.Kind)
            {
                case SlotKind.Category:
                    (pending ? buckets[slot.Category].Pending : buckets[slot.Category].NotCounted).Add(Item(e, reason));
                    break;
                case SlotKind.OtherDept:
                    (pending ? buckets[CreditCategories.DeptElective].Pending : buckets[CreditCategories.DeptElective].NotCounted).Add(Item(e, reason));
                    break;
                case SlotKind.Excluded:
                    uncatNotCounted.Add(Item(e, reason == ReasonFailed ? ReasonFailed : slot.PendingReason ?? ReasonPeMilitary));
                    break;
                default:
                    (pending ? uncatPending : uncatNotCounted).Add(Item(e, reason));
                    break;
            }
        }

        // 版本沒有通識類別（例如學士後）時不顯示通識，也不併入全校共同的通識學分
        if (general is not null && categories.Contains(CreditCategories.GeneralEd))
        {
            var geBucket = buckets[CreditCategories.GeneralEd];
            geBucket.Confirmed = general.Confirmed;
            geBucket.InProgress = general.InProgress;
            geBucket.ExtraPending = general.Pending;
        }

        // 已採計的課程 Id → 先採計的那一筆是否靠抵免
        var seenPassed = new Dictionary<int, bool>();
        foreach (var e in ordered)
        {
            var use = Use(e);
            var slot = AddOnSlot(rules, categories, e, use, addOn) ?? Classify(rules, categories, e, use);
            switch (e.Status)
            {
                case CourseStatus.InProgress:
                    // 修習中：只計入修習中學分（體育／全民國防不採計，也不列入）
                    if (slot.Kind == SlotKind.Category) buckets[slot.Category].InProgress += use.Credits;
                    else if (slot.Kind == SlotKind.OtherDept) buckets[CreditCategories.DeptElective].InProgress += use.Credits;
                    else if (slot.Kind == SlotKind.Unclassified) uncatInProgress += use.Credits;
                    break;

                case CourseStatus.Failed:
                    Put(slot, e, false, ReasonFailed);
                    break;

                case CourseStatus.Unconfirmed:
                    // BR-03①
                    Put(slot, e, true, ReasonUnconfirmed);
                    break;

                case CourseStatus.Passed:
                    // 步驟 2：同一採計課程多筆通過，只有學期最早的一筆是候選，其餘待確認
                    // （重修採計規則未定；涉及抵免時是同一門課已採計）。不採計的紀錄（含不予抵免）不佔名額
                    if (slot.Kind != SlotKind.Excluded)
                    {
                        if (seenPassed.TryGetValue(use.CourseId, out var firstIsTransfer))
                        {
                            Put(slot, e, true, use.IsTransferCredit || firstIsTransfer ? ReasonAlreadyCounted : ReasonRetake);
                            break;
                        }
                        seenPassed[use.CourseId] = use.IsTransferCredit;
                    }

                    switch (slot.Kind)
                    {
                        case SlotKind.Category when !slot.Confirmed:
                            buckets[slot.Category].Pending.Add(Item(e, Msg.Data(slot.PendingReason) ?? Msg.T("採計規則尚未確認", "Counting rule not yet confirmed")));
                            break;
                        case SlotKind.Category:
                            buckets[slot.Category].Confirmed += use.Credits;
                            buckets[slot.Category].Counted.Add(Item(e));
                            if (slot.Category == CreditCategories.DeptElective)
                            {
                                buckets[slot.Category].InDept += use.Credits;
                                // 標記集合 = {Domain} ∪ Tags
                                var tags = new HashSet<string>(slot.Tags ?? []);
                                if (slot.Domain is not null) tags.Add(slot.Domain);
                                buckets[slot.Category].Candidates.Add(new SubCandidate(e.CourseName, use.Credits, tags));
                            }
                            break;
                        case SlotKind.OtherDept:
                            otherPool.Add(e);
                            break;
                        case SlotKind.Excluded:
                            uncatNotCounted.Add(Item(e, slot.PendingReason ?? ReasonPeMilitary));
                            break;
                        default:
                            uncatPending.Add(Item(e, Msg.Data(slot.PendingReason) ?? ReasonNoCategory));
                            break;
                    }
                    break;
            }
        }

        // 步驟 4：他系選修承認上限（依學期由早到晚採計到滿）
        var elective = rules.CreditRequirements.FirstOrDefault(r => r.Category == CreditCategories.DeptElective);
        var cap = elective?.OtherDeptCap;
        var deptBucket = buckets[CreditCategories.DeptElective];
        var otherPoolTotal = otherPool.Sum(e => Use(e).Credits);
        decimal otherRecognized = 0;
        if (cap is null)
        {
            foreach (var e in otherPool) deptBucket.Pending.Add(Item(e, ReasonCapMissing));
        }
        else
        {
            var remaining = cap.Value;
            foreach (var e in otherPool)
            {
                var credits = Use(e).Credits;
                if (credits <= remaining)
                {
                    deptBucket.Counted.Add(Item(e));
                    remaining -= credits;
                    otherRecognized += credits;
                }
                else if (remaining > 0)
                {
                    // 一門課跨過上限：只承認到上限為止
                    var part = remaining;
                    deptBucket.Counted.Add(Item(e, note: Msg.T($"本課 {TermOrder.Fmt(credits)} 學分，僅承認 {TermOrder.Fmt(part)} 學分", $"This course is worth {TermOrder.Fmt(credits)} credits; only {TermOrder.Fmt(part)} credits are recognized"), credits: part));
                    deptBucket.NotCounted.Add(Item(e, Msg.T($"{ReasonOverCap}（本課僅承認 {TermOrder.Fmt(part)} 學分）", $"{ReasonOverCap} (only {TermOrder.Fmt(part)} credits of this course are recognized)"), credits: credits - part));
                    otherRecognized += part;
                    remaining = 0;
                }
                else
                {
                    deptBucket.NotCounted.Add(Item(e, ReasonOverCap));
                }
            }
        }
        deptBucket.Confirmed += otherRecognized;

        // 步驟 5：各類別判定
        var list = new List<CategoryProgress>();
        foreach (var key in categories)
        {
            var b = buckets[key];
            var req = rules.CreditRequirements.FirstOrDefault(r => r.Category == key);
            // BR-05②：只有必修資料的版本，選修相關類別規則未取得；沒有該類別的學分要求也一樣
            var ruleMissing = req is null ||
                (rules.Completeness == Completeness.RequiredOnly && key is CreditCategories.DeptElective or CreditCategories.GeneralEd);
            decimal? required = ruleMissing ? null : req!.MinCredits;
            decimal? missing = required is null ? null : Math.Max(0, required.Value - b.Confirmed);
            var pendingCredits = b.Pending.Sum(i => i.Credits) + b.ExtraPending;
            var useGeneral = key == CreditCategories.GeneralEd && general is not null;

            // 選修限制條件的判定（只有系選修有）；沒有版本規則時沒有條件
            var subEvals = key == CreditCategories.DeptElective && req is not null
                ? SubRequirementEvaluator.Evaluate(req.SubRequirements ?? [], b.Candidates)
                : [];

            var notes = new List<string>();
            if (!ruleMissing && !string.IsNullOrWhiteSpace(req!.Notes)) notes.Add(Msg.Data(req.Notes)!);

            string state;
            if (ruleMissing)
            {
                state = JudgeStates.RuleMissing;
                notes.Add(Msg.T("這個類別的規則未取得，無法判定。", "The rule for this category is not available, so it cannot be determined."));
            }
            else if (!rules.RulesConfirmed)
            {
                // BR-05③、T-13 F
                state = JudgeStates.Pending;
                notes.Add(Msg.T("規則尚未核對", "Rules not yet verified"));
            }
            else if (!req!.RuleConfirmed)
            {
                state = JudgeStates.Pending;
                notes.Add(Msg.Data(req.PendingReason) ?? Msg.T("規則尚未確認", "Rule not yet confirmed"));
            }
            else
            {
                var inDeptOk = key != CreditCategories.DeptElective || req.InDeptMinCredits is null || b.InDept >= req.InDeptMinCredits;
                // 選修限制條件（只有系選修有）：每個都要達成
                var unmetSubs = subEvals.Where(x => !x.Met).ToList();
                state = b.Confirmed >= req.MinCredits && inDeptOk && unmetSubs.Count == 0 && (!useGeneral || general!.AllDone) ? JudgeStates.Done : JudgeStates.NotDone;
                foreach (var u in unmetSubs) notes.Add(u.CategoryNote!);
                if (useGeneral && general!.Required != req.MinCredits)
                {
                    // 科目表的通識要求與通識課程架構各子項合計不一致：不自行選邊，待確認（已確認學分照算）
                    state = JudgeStates.Pending;
                    notes.Add(Msg.T($"科目表 {TermOrder.Fmt(req.MinCredits)} 學分與通識課程架構 {TermOrder.Fmt(general.Required)} 學分不一致，待通識中心確認",
                        $"The curriculum table's {TermOrder.Fmt(req.MinCredits)} credits do not match the general education framework's {TermOrder.Fmt(general.Required)} credits; pending confirmation by the General Education Center"));
                }
                else if (useGeneral && state == JudgeStates.NotDone)
                {
                    foreach (var g in general!.Groups.Where(g => g.State != JudgeStates.Done && g.Notes.Count > 0))
                        notes.Add($"{g.Name}：{string.Join(Msg.T("；", "; "), g.Notes)}");
                }
                if (state == JudgeStates.NotDone && pendingCredits > 0)
                    notes.Add(Msg.T($"另有 {TermOrder.Fmt(pendingCredits)} 學分待確認，確認後可能影響判定。", $"{TermOrder.Fmt(pendingCredits)} more credits are pending confirmation and may affect the result once confirmed."));
            }

            var sub = new List<CreditSub>();
            if (key == CreditCategories.DeptElective && req is not null)
            {
                string SubState(bool met) => state is JudgeStates.Pending or JudgeStates.RuleMissing ? state : met ? JudgeStates.Done : JudgeStates.NotDone;
                if (req.InDeptMinCredits is { } inMin)
                    sub.Add(new CreditSub(InDeptKey, Msg.T("本系選修至少", "In-department electives (minimum)"), inMin, b.InDept, SubState(b.InDept >= inMin), null));
                if (req.OtherDeptCap is { } c)
                {
                    // 他系選修是「承認上限」：已用滿才算 done，沒用滿不代表有缺
                    var note = otherPoolTotal > c ? Msg.T($"已修 {TermOrder.Fmt(otherPoolTotal)}，最多承認 {TermOrder.Fmt(c)}", $"{TermOrder.Fmt(otherPoolTotal)} taken; at most {TermOrder.Fmt(c)} recognized") : null;
                    sub.Add(new CreditSub(OtherDeptKey, Msg.T("他系選修承認", "Other-department electives (recognized cap)"), c, otherRecognized, SubState(otherRecognized >= c), note));
                }
                // 選修限制條件：key＝domain:<領域>／pick:<名稱>／count:<名稱>；狀態沿用既有規則（類別待確認或規則未取得時沿用類別狀態）
                foreach (var x in subEvals)
                    sub.Add(new CreditSub(x.Key, x.Name, x.Required, x.Confirmed, SubState(x.Met), x.Note));
            }

            var subItems = useGeneral
                ? general!.Groups.Select(g => new GeSubItem(g.Key, g.Name, g.Required, g.Confirmed, g.InProgress, g.Pending, g.State, g.Notes)).ToList()
                : [];
            list.Add(new CategoryProgress(key, req is null ? DefaultName(key) : Msg.DataOrSame(req.Name), state, required, b.Confirmed, missing,
                pendingCredits, b.InProgress, notes, sub, b.Counted, b.NotCounted, b.Pending, subItems));
        }

        // 步驟 6：總學分 = 各類別已確認學分直接相加（每筆修課只落在一類，不會重複）
        var totalReq = rules.CreditRequirements.FirstOrDefault(r => r.Category == CreditCategories.Total);
        var confirmed = list.Sum(c => c.Confirmed);
        var total = new CreditTotal(
            totalReq?.MinCredits,
            confirmed,
            totalReq is null ? null : Math.Max(0, totalReq.MinCredits - confirmed),
            list.Sum(c => c.Pending) + uncatPending.Sum(i => i.Credits),
            list.Sum(c => c.InProgress) + uncatInProgress);

        return new CreditProgress(total, list, new UncategorizedCredits(uncatNotCounted, uncatPending));
    }

    /// <summary>
    /// 加修的採計（design 決策 5），在 <see cref="Classify"/> 之前判斷：
    /// 雙主修專用紀錄不計入本系任何類別與畢業總學分；輔系規則上的課，本系版本沒有採計規則、也沒有被學生宣告成其他類別時，以本系選修採計（不進他系池）。
    /// 回傳 null 代表沒有加修處理，交給原本的分類。
    /// </summary>
    private static Slot? AddOnSlot(RuleSnapshot rules, string[] categories, EnrollmentSnapshot e, CreditUse use, AddOnContext? addOn)
    {
        if (addOn is null) return null;
        if (addOn.DoubleMajorEnrollmentIds.Contains(e.Id)) return new Slot(SlotKind.Excluded, "", true, ReasonDoubleMajor);
        if (addOn.MinorCourseIds.Contains(use.CourseId)
            && !rules.Classifications.ContainsKey(use.CourseId)
            && use.Kind is CreditUseKind.Declared or CreditUseKind.TransferOtherDept
            && (e.DeclaredCategory is null or Models.DeclaredCategory.OtherDept || use.Kind == CreditUseKind.TransferOtherDept)
            && categories.Contains(CreditCategories.DeptElective))
            return new Slot(SlotKind.Category, CreditCategories.DeptElective, true, null);
        return null;
    }

    /// <summary>步驟 3：版本內的採計規則優先（原課程或抵免對象）；其次抵免結果；都沒有就看學生宣告的類別。</summary>
    private static Slot Classify(RuleSnapshot rules, string[] categories, EnrollmentSnapshot e, CreditUse use)
    {
        if (use.Kind == CreditUseKind.TargetMissing) return new Slot(SlotKind.Unclassified, "", true, CreditTransferResolver.ReasonTargetMissing);
        if (use.Kind == CreditUseKind.NotGranted) return new Slot(SlotKind.Excluded, "", true, CreditTransferResolver.ReasonNotGranted);
        var declared = use.Kind == CreditUseKind.TransferOtherDept ? Models.DeclaredCategory.OtherDept : e.DeclaredCategory;

        if (rules.Classifications.TryGetValue(use.CourseId, out var c) && AllCategories.Contains(c.Category) && c.Category != CreditCategories.GeneralEd)
        {
            // 資料不一致：課程被分到這個版本沒有列出的類別 → 未分類待確認，不建立隱藏的類別
            return categories.Contains(c.Category)
                ? (c is { CountsAsOtherDept: true, Category: CreditCategories.DeptElective }
                    // 學院共構列入他系：以他系選修計算，與學生自填的他系課共用承認上限
                    ? new Slot(SlotKind.OtherDept, CreditCategories.DeptElective, true, null)
                    : new Slot(SlotKind.Category, c.Category, c.RuleConfirmed, c.PendingReason, c.Domain, c.Tags))
                : new Slot(SlotKind.Unclassified, "", true, ReasonCategoryNotInVersion);
        }

        return declared switch
        {
            // 版本沒有系選修類別：他系選修無處採計，列為未分類待確認
            DeclaredCategory.OtherDept when !categories.Contains(CreditCategories.DeptElective) =>
                new Slot(SlotKind.Unclassified, "", true, ReasonCategoryNotInVersion),
            DeclaredCategory.OtherDept => new Slot(SlotKind.OtherDept, CreditCategories.DeptElective, true, null),
            // 自填系選修：計入本系選修，不進他系池；版本沒有系選修類別（例如轉系後）→ 未分類待確認
            DeclaredCategory.DeptElective when categories.Contains(CreditCategories.DeptElective) =>
                new Slot(SlotKind.Category, CreditCategories.DeptElective, true, null),
            DeclaredCategory.DeptElective => new Slot(SlotKind.Unclassified, "", true, ReasonDeptElectiveMissing),
            DeclaredCategory.PhysicalEd or DeclaredCategory.Military => new Slot(SlotKind.Excluded, "", true, ReasonPeMilitary),
            // 改版前留下的通識（正常情況下已轉入全校共同頁）與其他類別：不計入畢業學分，只能刪除
            DeclaredCategory.GeneralEd or DeclaredCategory.Other => new Slot(SlotKind.Excluded, "", true, ReasonLegacyCategory),
            _ => new Slot(SlotKind.Unclassified, "", true, null),
        };
    }
}
