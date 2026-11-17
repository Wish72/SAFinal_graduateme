using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Progress;

/// <summary>門檻判定（FR-07、FR-08、BR-03③；ARCHITECTURE 3.5）。</summary>
public static class ThresholdEvaluator
{
    public static List<ThresholdProgress> Evaluate(IReadOnlyList<ThresholdSnapshot> thresholds, IReadOnlyList<ThresholdRecordSnapshot> records)
    {
        var result = new List<ThresholdProgress>();
        foreach (var t in thresholds)
        {
            var mine = records.Where(r => r.RequirementId == t.Id).ToList();
            var completed = mine.Where(r => r.Status == ThresholdRecordStatus.Completed).ToList();
            var unconfirmed = mine.Count(r => r.Status == ThresholdRecordStatus.Unconfirmed);
            var inProgress = mine.Count(r => r.Status == ThresholdRecordStatus.InProgress);

            ThresholdProgress Make(string state, string? basis, string? detail, decimal? shortfall = null) =>
                new(t.Id, Msg.DataOrSame(t.Name), state, Msg.Data(basis), detail, shortfall, Msg.Data(t.Unit), mine.Count);

            // T-05：規定未確認，即使學生已填紀錄也不判定
            if (!t.RuleConfirmed)
            {
                var detail = mine.Count > 0
                    ? Msg.T($"已填 {mine.Count} 筆紀錄；規定尚未確認", $"{mine.Count} record(s) entered; the rule is not yet confirmed")
                    : Msg.T("規定尚未確認，目前沒有紀錄", "Rule not yet confirmed; no records yet");
                result.Add(Make(JudgeStates.Pending, t.PendingReason ?? Msg.T("規定尚未確認", "Rule not yet confirmed"), detail));
                continue;
            }

            var extra = new List<string>();
            if (unconfirmed > 0) extra.Add(Msg.T($"另有 {unconfirmed} 筆紀錄尚未確認", $"{unconfirmed} more record(s) not yet confirmed"));
            if (inProgress > 0) extra.Add(Msg.T($"另有 {inProgress} 筆進行中，完成後才計入", $"{inProgress} more in progress; counted once completed"));
            var sep = Msg.T("；", "; ");
            var tail = extra.Count > 0 ? sep + string.Join(sep, extra) : "";

            if (t.Kind is ThresholdKind.Hours or ThresholdKind.Count)
            {
                if (t.TargetValue is null)
                {
                    result.Add(Make(JudgeStates.Pending, t.SourceBasis, Msg.T("目標值尚未取得，無法判定", "Target value not available; cannot determine")));
                    continue;
                }
                // Count 類型每筆 Value 視為次數，空值當 1；Hours 空值當 0
                var sum = completed.Sum(r => r.Value ?? (t.Kind == ThresholdKind.Count ? 1m : 0m));
                var u = string.IsNullOrEmpty(t.Unit) ? "" : " " + Msg.Data(t.Unit);
                if (sum >= t.TargetValue)
                {
                    result.Add(Make(JudgeStates.Done, t.SourceBasis, Msg.T($"已完成 {TermOrder.Fmt(sum)}／{TermOrder.Fmt(t.TargetValue.Value)}{u}", $"Completed {TermOrder.Fmt(sum)}/{TermOrder.Fmt(t.TargetValue.Value)}{u}") + tail));
                    continue;
                }
                var shortfall = t.TargetValue.Value - sum;
                var state = unconfirmed > 0 ? JudgeStates.Pending : JudgeStates.NotDone;
                result.Add(Make(state, t.SourceBasis,
                    Msg.T($"已完成 {TermOrder.Fmt(sum)}／{TermOrder.Fmt(t.TargetValue.Value)}{u}，尚缺 {TermOrder.Fmt(shortfall)}{u}",
                        $"Completed {TermOrder.Fmt(sum)}/{TermOrder.Fmt(t.TargetValue.Value)}{u}, {TermOrder.Fmt(shortfall)}{u} short") + tail, shortfall));
            }
            else
            {
                // Flag、Score：有任一筆已完成紀錄即達成
                if (completed.Count > 0)
                    result.Add(Make(JudgeStates.Done, t.SourceBasis, Msg.T($"已有 {completed.Count} 筆已完成紀錄", $"{completed.Count} completed record(s)") + tail));
                else
                    result.Add(Make(unconfirmed > 0 ? JudgeStates.Pending : JudgeStates.NotDone, t.SourceBasis,
                        (t.Criterion.Length > 0
                            ? Msg.T($"尚無已完成紀錄；標準：{t.Criterion}", $"No completed records yet; criterion: {Msg.DataOrSame(t.Criterion)}")
                            : Msg.T("尚無已完成紀錄", "No completed records yet")) + tail));
            }
        }
        return result;
    }
}
