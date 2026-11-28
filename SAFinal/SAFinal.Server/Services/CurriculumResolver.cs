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

/// <summary>
/// 課程在某版本內被採計到哪一類（來自 CourseCreditRule，沒有就看必修要求）。
/// Tags 是第二個以後的領域或標記（標記集合 = {Domain} ∪ Tags）；CountsAsOtherDept 為 true 的課以他系選修計算。
/// </summary>
public sealed record CourseClassification(string Category, string CategoryName, bool RuleConfirmed, string? PendingReason, string? Domain = null,
    IReadOnlyList<string>? Tags = null, bool CountsAsOtherDept = false);

/// <summary>FR-02、BR-04、BR-05：依（系所、學制、修讀方式、入學年度）找適用的規則版本。</summary>
public class CurriculumResolver(SAFinalContext db)
{
    public async Task<Applicability> ResolveAsync(Student s, CancellationToken ct = default)
    {
        Applicability Fail(string state, string label, params string[] notes) =>
            new(state, label, s.Department, s.AdmissionYear, null, false, null, null, null, null, null, null, [.. notes]);

        // 支援年度由適用對照決定（沒有寫死的年度範圍）：同系所同學制其他年度有對照 → 尚未支援此年度，並註明提供的年度範圍；
        // 完全沒有對照 → 尚未支援此系所
        var all = await db.CurriculumAssignments.AsNoTracking()
            .Include(a => a.CurriculumVersion)
            .Where(a => a.Department == s.Department && a.Program == s.Program)
            .ToListAsync(ct);
        var assignments = all.Where(a => a.AdmissionYear == s.AdmissionYear).ToList();
        if (assignments.Count == 0 && all.Count > 0)
        {
            var min = all.Min(a => a.AdmissionYear);
            var max = all.Max(a => a.AdmissionYear);
            return Fail(ApplicabilityStates.UnsupportedYear, Msg.T("尚未支援此年度", "This admission year is not supported yet"),
                Msg.T($"本系目前提供 {min}～{max} 學年度入學的科目表",
                    $"This department currently provides curriculum tables for admission years {min} to {max}"));
        }
        if (assignments.Count == 0)
            return Fail(ApplicabilityStates.NoAssignment, Msg.T("尚未支援此系所或年度", "This department or admission year is not supported yet"));

        CurriculumAssignment? hit;
        if (assignments.Any(a => a.StudyMode != null))
        {
            // BR-04①：有修讀方式而學生沒選，不套用任何版本
            var modes = string.Join("／", assignments.Where(a => a.StudyMode != null).Select(a => a.StudyMode).Order());
            if (string.IsNullOrWhiteSpace(s.StudyMode))
                return Fail(ApplicabilityStates.NeedStudyMode,
                    Msg.T($"請先選擇修讀方式（{modes}）", $"Please select a study mode first ({modes})"),
                    Msg.T($"此系所有不同修讀方式的科目表（{modes}），請先到基本資料選擇修讀方式；在那之前所有類別列為待確認。",
                        $"This department has different curriculum tables for different study modes ({modes}). Please select a study mode in your profile first; until then, all categories are marked pending."));
            hit = assignments.FirstOrDefault(a => a.StudyMode == s.StudyMode);
            if (hit is null)
                return Fail(ApplicabilityStates.NoAssignment, Msg.T("尚未支援此系所或年度", "This department or admission year is not supported yet"),
                    Msg.T($"找不到修讀方式「{s.StudyMode}」的科目表。", $"No curriculum table was found for study mode \"{s.StudyMode}\"."));
        }
        else
        {
            hit = assignments[0];
        }

        var v = hit.CurriculumVersion;
        var carried = hit.Source == AssignmentSource.CarriedOver;
        var notes = new List<string>();

        // 英文 label 沿用時含 "carried over"，前端以此判斷是否為沿用（ARCHITECTURE 第 4 節）
        var label = Msg.T($"適用：{v.DocumentYear} 學年度入學必選修科目表",
            $"Applies: curriculum for students admitted in academic year {v.DocumentYear}");
        if (!string.IsNullOrEmpty(v.VersionLabel)) label += Msg.T($"（{v.VersionLabel}）", $" ({EnglishVersionLabel(v.VersionLabel)})");
        if (carried)
        {
            label += Msg.T($"（沿用；系方未公告 {s.AdmissionYear} 年度）",
                $" (carried over; the department has not published one for {s.AdmissionYear})");
            var from = hit.CarriedOverFromYear ?? v.DocumentYear;
            notes.Add(Msg.T($"系方尚未公告 {s.AdmissionYear} 學年度入學的科目表，暫時沿用 {from} 學年度版本，公告後會改指向正式版本。",
                $"The department has not published a curriculum table for students admitted in academic year {s.AdmissionYear}. The academic year {from} version is used for now and will be replaced once the official one is published."));
        }

        if (!v.RulesConfirmed)
            notes.Add(Msg.T("規則尚未核對，所有類別列為待確認。", "The rules have not been verified yet; all categories are marked pending."));
        if (v.Completeness == Completeness.RequiredOnly)
            notes.Add(Msg.T("系所官網只公告必修科目表，選修相關類別的規則未取得。",
                "The department website only publishes the required-course table, so the rules for elective-related categories are not available."));

        // 畢業總學分類別未確認（學程條件、原始文件數字不符等）：頂端註明待確認與原因
        var total = await db.CreditRequirements.AsNoTracking()
            .Where(r => r.CurriculumVersionId == v.Id && r.Category == CreditCategories.Total)
            .Select(r => new { r.RuleConfirmed, r.PendingReason }).FirstOrDefaultAsync(ct);
        if (total is { RuleConfirmed: false })
            notes.Add(Msg.T($"畢業總學分待確認：{total.PendingReason ?? "原因未註明"}",
                $"Total graduation credits pending confirmation: {Msg.Data(total.PendingReason) ?? "reason not specified"}"));

        // BR-04③：該系該年度有分組版本；學生沒選分組 → 分組要求待確認
        var trackNames = await db.CurriculumVersions.AsNoTracking()
            .Where(t => t.Department == v.Department && t.Program == v.Program && t.StudyMode == v.StudyMode
                        && t.DocumentYear == v.DocumentYear && t.Track != null && t.Status == VersionStatus.Current)
            .Select(t => t.Track!).Distinct().OrderBy(t => t).ToListAsync(ct);
        var needTrack = trackNames.Count > 0 && string.IsNullOrWhiteSpace(s.Track);
        if (needTrack)
            notes.Add(Msg.T($"此年度有分組科目表（{string.Join("／", trackNames)}），尚未選擇分組，分組要求待確認。",
                $"This year has track-specific curriculum tables ({string.Join(", ", trackNames)}). No track has been selected, so track requirements are pending."));
        else if (trackNames.Count > 0)
            notes.Add(Msg.T($"已選分組「{s.Track}」，分組科目表的規則尚未建置，分組要求待確認。",
                $"Track \"{s.Track}\" is selected, but the rules for track-specific tables have not been built yet, so track requirements are pending."));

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
                // 只取課程本身的採計規則；類別規則未確認只影響類別狀態（學分照算）
                RuleConfirmed = r.RuleConfirmed,
                PendingReason = r.PendingReason,
                r.Domain,
                r.Tags,
                r.CountsAsOtherDept,
            }).ToListAsync(ct);

        foreach (var g in rules.GroupBy(r => r.CourseId))
        {
            var best = g.OrderBy(r => CategoryPriority(r.Category)).ThenBy(r => r.SortOrder).First();
            result[g.Key] = new CourseClassification(best.Category, best.Name, best.RuleConfirmed, best.PendingReason, best.Domain, best.Tags, best.CountsAsOtherDept);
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

    /// <summary>版本標籤「115.4.10修訂版」的英文寫法；其他格式原樣。</summary>
    private static string EnglishVersionLabel(string label) =>
        System.Text.RegularExpressions.Regex.Match(label, @"^(\d{3}\.\d{1,2}\.\d{1,2})修訂版$") is { Success: true } m
            ? $"revised {m.Groups[1].Value}"
            : label;

    private static int CategoryPriority(string category) => category switch
    {
        CreditCategories.DeptRequired => 0,
        CreditCategories.CollegeRequired => 1,
        CreditCategories.DeptElective => 2,
        CreditCategories.GeneralEd => 3,
        _ => 9,
    };
}
