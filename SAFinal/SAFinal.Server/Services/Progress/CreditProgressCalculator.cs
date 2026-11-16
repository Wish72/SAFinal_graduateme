using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Progress;

/// <summary>
/// 學分採計（FR-05、BR-01～BR-03；ARCHITECTURE 3.3）。無狀態純函式，輸入版本規則快照與修課紀錄，全程 decimal 不四捨五入（QR-03）。
/// </summary>
public static class CreditProgressCalculator
{
    public const string InDeptKey = "in_dept";
    public const string OtherDeptKey = "other_dept";

    public const string ReasonFailed = "未通過";
    public const string ReasonUnconfirmed = "修課狀態尚未確認";
    public const string ReasonRetake = "重修採計規則待註冊組確認";
    public const string ReasonOverCap = "超過他系承認上限";
    public const string ReasonPeMilitary = "體育／全民國防不計入畢業學分";
    public const string ReasonNoCategory = "未分類：不在適用科目表內，也未宣告類別";
    public const string ReasonOtherCategory = "宣告為「其他」，無法判定是否採計";
    public const string ReasonCapMissing = "他系選修承認上限的規則未取得";

    private static readonly string[] Categories =
        [CreditCategories.CollegeRequired, CreditCategories.DeptRequired, CreditCategories.DeptElective, CreditCategories.GeneralEd];

    private static readonly Dictionary<string, string> DefaultNames = new()
    {
        [CreditCategories.CollegeRequired] = "管院共構必修",
        [CreditCategories.DeptRequired] = "系必修",
        [CreditCategories.DeptElective] = "系選修",
        [CreditCategories.GeneralEd] = "通識",
    };

    // 課程落在哪裡：四大類之一、他系選修（併入系選修）、不採計（體育／全民國防）、未分類
    private enum SlotKind { Category, OtherDept, Excluded, Unclassified }

    private sealed record Slot(SlotKind Kind, string Category, bool Confirmed, string? PendingReason);

    private sealed class Bucket
    {
        public decimal Confirmed, InDept, InProgress;
        public readonly List<CreditItem> Counted = [], NotCounted = [], Pending = [];
    }

    public static CreditProgress Calculate(RuleSnapshot rules, IReadOnlyList<EnrollmentSnapshot> enrollments)
    {
        var buckets = Categories.ToDictionary(c => c, _ => new Bucket());
        var uncatNotCounted = new List<CreditItem>();
        var uncatPending = new List<CreditItem>();
        decimal uncatInProgress = 0;
        var otherPool = new List<EnrollmentSnapshot>();

        // 依學期由早到晚處理：去重取最早、他系超過上限由早採計到滿都靠這個順序
        var ordered = enrollments.OrderBy(e => TermOrder.Parse(e.Term)).ThenBy(e => e.Id).ToList();

        CreditItem Item(EnrollmentSnapshot e, string? reason = null, string? note = null, decimal? credits = null) =>
            new(e.Id, e.CourseName, credits ?? e.Credits, e.Term, reason, note);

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
                    uncatNotCounted.Add(Item(e, reason == ReasonFailed ? ReasonFailed : ReasonPeMilitary));
                    break;
                default:
                    (pending ? uncatPending : uncatNotCounted).Add(Item(e, reason));
                    break;
            }
        }

        var seenPassed = new HashSet<int>();
        foreach (var e in ordered)
        {
            var slot = Classify(rules, e);
            switch (e.Status)
            {
                case CourseStatus.InProgress:
                    // 修習中：只計入修習中學分（體育／全民國防不採計，也不列入）
                    if (slot.Kind == SlotKind.Category) buckets[slot.Category].InProgress += e.Credits;
                    else if (slot.Kind == SlotKind.OtherDept) buckets[CreditCategories.DeptElective].InProgress += e.Credits;
                    else if (slot.Kind == SlotKind.Unclassified) uncatInProgress += e.Credits;
                    break;

                case CourseStatus.Failed:
                    Put(slot, e, false, ReasonFailed);
                    break;

                case CourseStatus.Unconfirmed:
                    // BR-03①
                    Put(slot, e, true, ReasonUnconfirmed);
                    break;

                case CourseStatus.Passed:
                    // 步驟 2：同課多筆通過，只有學期最早的一筆是候選，其餘待確認（重修採計規則未定）
                    if (!seenPassed.Add(e.CourseId)) { Put(slot, e, true, ReasonRetake); break; }

                    switch (slot.Kind)
                    {
                        case SlotKind.Category when !slot.Confirmed:
                            buckets[slot.Category].Pending.Add(Item(e, slot.PendingReason ?? "採計規則尚未確認"));
                            break;
                        case SlotKind.Category:
                            buckets[slot.Category].Confirmed += e.Credits;
                            buckets[slot.Category].Counted.Add(Item(e));
                            if (slot.Category == CreditCategories.DeptElective) buckets[slot.Category].InDept += e.Credits;
                            break;
                        case SlotKind.OtherDept:
                            otherPool.Add(e);
                            break;
                        case SlotKind.Excluded:
                            uncatNotCounted.Add(Item(e, ReasonPeMilitary));
                            break;
                        default:
                            uncatPending.Add(Item(e, e.DeclaredCategory == DeclaredCategory.Other ? ReasonOtherCategory : ReasonNoCategory));
                            break;
                    }
                    break;
            }
        }

        // 步驟 4：他系選修承認上限（依學期由早到晚採計到滿）
        var elective = rules.CreditRequirements.FirstOrDefault(r => r.Category == CreditCategories.DeptElective);
        var cap = elective?.OtherDeptCap;
        var deptBucket = buckets[CreditCategories.DeptElective];
        var otherPoolTotal = otherPool.Sum(e => e.Credits);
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
                if (e.Credits <= remaining)
                {
                    deptBucket.Counted.Add(Item(e));
                    remaining -= e.Credits;
                    otherRecognized += e.Credits;
                }
                else if (remaining > 0)
                {
                    // 一門課跨過上限：只承認到上限為止
                    var part = remaining;
                    deptBucket.Counted.Add(Item(e, note: $"本課 {TermOrder.Fmt(e.Credits)} 學分，僅承認 {TermOrder.Fmt(part)} 學分", credits: part));
                    deptBucket.NotCounted.Add(Item(e, $"{ReasonOverCap}（本課僅承認 {TermOrder.Fmt(part)} 學分）", credits: e.Credits - part));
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
        foreach (var key in Categories)
        {
            var b = buckets[key];
            var req = rules.CreditRequirements.FirstOrDefault(r => r.Category == key);
            // BR-05②：只有必修資料的版本，選修相關類別規則未取得；沒有該類別的學分要求也一樣
            var ruleMissing = req is null ||
                (rules.Completeness == Completeness.RequiredOnly && key is CreditCategories.DeptElective or CreditCategories.GeneralEd);
            decimal? required = ruleMissing ? null : req!.MinCredits;
            decimal? missing = required is null ? null : Math.Max(0, required.Value - b.Confirmed);
            var pendingCredits = b.Pending.Sum(i => i.Credits);

            var notes = new List<string>();
            if (!ruleMissing && !string.IsNullOrWhiteSpace(req!.Notes)) notes.Add(req.Notes!);

            string state;
            if (ruleMissing)
            {
                state = JudgeStates.RuleMissing;
                notes.Add("這個類別的規則未取得，無法判定。");
            }
            else if (!rules.RulesConfirmed)
            {
                // BR-05③、T-13 F
                state = JudgeStates.Pending;
                notes.Add("規則尚未核對");
            }
            else if (!req!.RuleConfirmed)
            {
                state = JudgeStates.Pending;
                notes.Add(req.PendingReason ?? "規則尚未確認");
            }
            else
            {
                var inDeptOk = key != CreditCategories.DeptElective || req.InDeptMinCredits is null || b.InDept >= req.InDeptMinCredits;
                state = b.Confirmed >= req.MinCredits && inDeptOk ? JudgeStates.Done : JudgeStates.NotDone;
                if (state == JudgeStates.NotDone && pendingCredits > 0)
                    notes.Add($"另有 {TermOrder.Fmt(pendingCredits)} 學分待確認，確認後可能影響判定。");
            }

            var sub = new List<CreditSub>();
            if (key == CreditCategories.DeptElective && req is not null)
            {
                string SubState(bool met) => state is JudgeStates.Pending or JudgeStates.RuleMissing ? state : met ? JudgeStates.Done : JudgeStates.NotDone;
                if (req.InDeptMinCredits is { } inMin)
                    sub.Add(new CreditSub(InDeptKey, "本系選修至少", inMin, b.InDept, SubState(b.InDept >= inMin), null));
                if (req.OtherDeptCap is { } c)
                {
                    // 他系選修是「承認上限」：已用滿才算 done，沒用滿不代表有缺
                    var note = otherPoolTotal > c ? $"已修 {TermOrder.Fmt(otherPoolTotal)}，最多承認 {TermOrder.Fmt(c)}" : null;
                    sub.Add(new CreditSub(OtherDeptKey, "他系選修承認", c, otherRecognized, SubState(otherRecognized >= c), note));
                }
            }

            list.Add(new CategoryProgress(key, req?.Name ?? DefaultNames[key], state, required, b.Confirmed, missing,
                pendingCredits, b.InProgress, notes, sub, b.Counted, b.NotCounted, b.Pending));
        }

        // 步驟 6：總學分 = 四大類已確認學分直接相加（每筆修課只落在一類，不會重複）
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

    /// <summary>步驟 3：版本內的採計規則優先；沒有就看學生宣告的類別。</summary>
    private static Slot Classify(RuleSnapshot rules, EnrollmentSnapshot e)
    {
        if (rules.Classifications.TryGetValue(e.CourseId, out var c) && Categories.Contains(c.Category))
            return new Slot(SlotKind.Category, c.Category, c.RuleConfirmed, c.PendingReason);

        return e.DeclaredCategory switch
        {
            DeclaredCategory.GeneralEd => new Slot(SlotKind.Category, CreditCategories.GeneralEd, true, null),
            DeclaredCategory.OtherDept => new Slot(SlotKind.OtherDept, CreditCategories.DeptElective, true, null),
            DeclaredCategory.PhysicalEd or DeclaredCategory.Military => new Slot(SlotKind.Excluded, "", true, null),
            _ => new Slot(SlotKind.Unclassified, "", true, null),
        };
    }
}
