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
                new(t.Id, t.Name, state, basis, detail, shortfall, t.Unit, mine.Count);

            // T-05：規定未確認，即使學生已填紀錄也不判定
            if (!t.RuleConfirmed)
            {
                var detail = mine.Count > 0 ? $"已填 {mine.Count} 筆紀錄；規定尚未確認" : "規定尚未確認，目前沒有紀錄";
                result.Add(Make(JudgeStates.Pending, t.PendingReason ?? "規定尚未確認", detail));
                continue;
            }

            var extra = new List<string>();
            if (unconfirmed > 0) extra.Add($"另有 {unconfirmed} 筆紀錄尚未確認");
            if (inProgress > 0) extra.Add($"另有 {inProgress} 筆進行中，完成後才計入");
            var tail = extra.Count > 0 ? "；" + string.Join("；", extra) : "";

            if (t.Kind is ThresholdKind.Hours or ThresholdKind.Count)
            {
                if (t.TargetValue is null)
                {
                    result.Add(Make(JudgeStates.Pending, t.SourceBasis, "目標值尚未取得，無法判定"));
                    continue;
                }
                // Count 類型每筆 Value 視為次數，空值當 1；Hours 空值當 0
                var sum = completed.Sum(r => r.Value ?? (t.Kind == ThresholdKind.Count ? 1m : 0m));
                var u = string.IsNullOrEmpty(t.Unit) ? "" : " " + t.Unit;
                if (sum >= t.TargetValue)
                {
                    result.Add(Make(JudgeStates.Done, t.SourceBasis, $"已完成 {TermOrder.Fmt(sum)}／{TermOrder.Fmt(t.TargetValue.Value)}{u}" + tail));
                    continue;
                }
                var shortfall = t.TargetValue.Value - sum;
                var state = unconfirmed > 0 ? JudgeStates.Pending : JudgeStates.NotDone;
                result.Add(Make(state, t.SourceBasis,
                    $"已完成 {TermOrder.Fmt(sum)}／{TermOrder.Fmt(t.TargetValue.Value)}{u}，尚缺 {TermOrder.Fmt(shortfall)}{u}" + tail, shortfall));
            }
            else
            {
                // Flag、Score：有任一筆已完成紀錄即達成
                if (completed.Count > 0)
                    result.Add(Make(JudgeStates.Done, t.SourceBasis, $"已有 {completed.Count} 筆已完成紀錄" + tail));
                else
                    result.Add(Make(unconfirmed > 0 ? JudgeStates.Pending : JudgeStates.NotDone, t.SourceBasis,
                        (t.Criterion.Length > 0 ? $"尚無已完成紀錄；標準：{t.Criterion}" : "尚無已完成紀錄") + tail));
            }
        }
        return result;
    }
}
