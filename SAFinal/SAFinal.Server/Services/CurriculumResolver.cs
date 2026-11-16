using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services;

public static class ApplicabilityStates
{
    public const string UnsupportedYear = "unsupported_year";
    public const string NeedStudyMode = "need_study_mode";
    public const string NoAssignment = "no_assignment";
    public const string Ok = "ok";
}

/// <summary>適用版本的判定結果（ARCHITECTURE 3.2、第 4 節）。CurriculumVersionId 只給伺服器內部使用，不輸出到 JSON。</summary>
public sealed record Applicability(
    string State,
    string Label,
    string Department,
    int AdmissionYear,
    int? DocumentYear,
    bool CarriedOver,
    int? CarriedOverFromYear,
    string? VersionLabel,
    DateOnly? RevisedOn,
    Completeness? Completeness,
    bool? RulesConfirmed,
    bool? NeedTrack,
    List<string> Notes)
{
    /// <summary>state=ok 時才有值；進度計算用它取版本規則。</summary>
    [JsonIgnore] public int? CurriculumVersionId { get; init; }
    [JsonIgnore] public bool IsOk => State == ApplicabilityStates.Ok;
}

/// <summary>課程在某版本內被採計到哪一類（來自 CourseCreditRule，沒有就看必修要求）。</summary>
public sealed record CourseClassification(string Category, string CategoryName, bool RuleConfirmed, string? PendingReason);

/// <summary>FR-02、BR-04、BR-05：依（系所、學制、修讀方式、入學年度）找適用的規則版本。</summary>
public class CurriculumResolver(SAFinalContext db)
{
    public const int MinSupportedYear = 112;
    public const int MaxSupportedYear = 115;

    public async Task<Applicability> ResolveAsync(Student s, CancellationToken ct = default)
    {
        Applicability Fail(string state, string label, params string[] notes) =>
            new(state, label, s.Department, s.AdmissionYear, null, false, null, null, null, null, null, null, [.. notes]);

        // 年度不在 112～115：資料保留，但不做任何判定（FR-02）
        if (s.AdmissionYear is < MinSupportedYear or > MaxSupportedYear)
            return Fail(ApplicabilityStates.UnsupportedYear, "尚未支援此年度");

        var assignments = await db.CurriculumAssignments.AsNoTracking()
            .Include(a => a.CurriculumVersion)
            .Where(a => a.Department == s.Department && a.Program == s.Program && a.AdmissionYear == s.AdmissionYear)
            .ToListAsync(ct);
        if (assignments.Count == 0)
            return Fail(ApplicabilityStates.NoAssignment, "尚未支援此系所或年度");

        CurriculumAssignment? hit;
        if (assignments.Any(a => a.StudyMode != null))
        {
            // BR-04①：有修讀方式而學生沒選，不套用任何版本
            var modes = string.Join("／", assignments.Where(a => a.StudyMode != null).Select(a => a.StudyMode).Order());
            if (string.IsNullOrWhiteSpace(s.StudyMode))
                return Fail(ApplicabilityStates.NeedStudyMode, $"請先選擇修讀方式（{modes}）",
                    $"此系所有不同修讀方式的科目表（{modes}），請先到基本資料選擇修讀方式；在那之前所有類別列為待確認。");
            hit = assignments.FirstOrDefault(a => a.StudyMode == s.StudyMode);
            if (hit is null)
                return Fail(ApplicabilityStates.NoAssignment, "尚未支援此系所或年度", $"找不到修讀方式「{s.StudyMode}」的科目表。");
        }
        else
        {
            hit = assignments[0];
        }

        var v = hit.CurriculumVersion;
        var carried = hit.Source == AssignmentSource.CarriedOver;
        var notes = new List<string>();

        var label = $"適用：{v.DocumentYear} 學年度入學必選修科目表";
        if (!string.IsNullOrEmpty(v.VersionLabel)) label += $"（{v.VersionLabel}）";
        if (carried)
        {
            label += $"（沿用；系方未公告 {s.AdmissionYear} 年度）";
            notes.Add($"系方尚未公告 {s.AdmissionYear} 學年度入學的科目表，暫時沿用 {hit.CarriedOverFromYear ?? v.DocumentYear} 學年度版本，公告後會改指向正式版本。");
        }

        if (!v.RulesConfirmed)
            notes.Add("規則尚未核對，所有類別列為待確認。");
        if (v.Completeness == Completeness.RequiredOnly)
            notes.Add("系所官網只公告必修科目表，選修相關類別的規則未取得。");

        // BR-04③：該系該年度有分組版本；學生沒選分組 → 分組要求待確認
        var trackNames = await db.CurriculumVersions.AsNoTracking()
            .Where(t => t.Department == v.Department && t.Program == v.Program && t.StudyMode == v.StudyMode
                        && t.DocumentYear == v.DocumentYear && t.Track != null && t.Status == VersionStatus.Current)
            .Select(t => t.Track!).Distinct().OrderBy(t => t).ToListAsync(ct);
        var needTrack = trackNames.Count > 0 && string.IsNullOrWhiteSpace(s.Track);
        if (needTrack)
            notes.Add($"此年度有分組科目表（{string.Join("／", trackNames)}），尚未選擇分組，分組要求待確認。");
        else if (trackNames.Count > 0)
            notes.Add($"已選分組「{s.Track}」，分組科目表的規則尚未建置，分組要求待確認。");

        return new Applicability(ApplicabilityStates.Ok, label, s.Department, s.AdmissionYear, v.DocumentYear,
            carried, carried ? hit.CarriedOverFromYear : null, v.VersionLabel, v.RevisedOn, v.Completeness,
            v.RulesConfirmed, trackNames.Count > 0 ? needTrack : false, notes)
        { CurriculumVersionId = v.Id };
    }

    /// <summary>
    /// 版本內每門課的採計類別。必修課在建置時也會有對應的 CourseCreditRule，所以同一課可能在多類出現，
    /// 以必修優先、再看類別排序決定；沒有 CourseCreditRule 的必修要求也補進來。
    /// </summary>
    public async Task<Dictionary<int, CourseClassification>> GetClassificationsAsync(int? versionId, CancellationToken ct = default)
    {
        var result = new Dictionary<int, CourseClassification>();
        if (versionId is null) return result;

        var rules = await db.CourseCreditRules.AsNoTracking()
            .Where(r => r.CreditRequirement.CurriculumVersionId == versionId)
            .Select(r => new
            {
                r.CourseId,
                r.CreditRequirement.Category,
                r.CreditRequirement.Name,
                r.CreditRequirement.SortOrder,
                RuleConfirmed = r.RuleConfirmed && r.CreditRequirement.RuleConfirmed,
                PendingReason = r.PendingReason ?? r.CreditRequirement.PendingReason,
            }).ToListAsync(ct);

        foreach (var g in rules.GroupBy(r => r.CourseId))
        {
            var best = g.OrderBy(r => CategoryPriority(r.Category)).ThenBy(r => r.SortOrder).First();
            result[g.Key] = new CourseClassification(best.Category, best.Name, best.RuleConfirmed, best.PendingReason);
        }

        var names = await db.CreditRequirements.AsNoTracking()
            .Where(r => r.CurriculumVersionId == versionId).ToDictionaryAsync(r => r.Category, r => r.Name, ct);
        var required = await db.RequiredCourseRequirements.AsNoTracking()
            .Where(r => r.CurriculumVersionId == versionId).Select(r => new { r.CourseId, r.Category }).ToListAsync(ct);
        foreach (var r in required)
            if (!result.ContainsKey(r.CourseId))
                result[r.CourseId] = new CourseClassification(r.Category, names.GetValueOrDefault(r.Category, r.Category), true, null);

        return result;
    }

    private static int CategoryPriority(string category) => category switch
    {
        CreditCategories.DeptRequired => 0,
        CreditCategories.CollegeRequired => 1,
        CreditCategories.DeptElective => 2,
        CreditCategories.GeneralEd => 3,
        _ => 9,
    };
}
