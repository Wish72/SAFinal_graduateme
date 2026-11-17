using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services;

public sealed record CurriculumCourseDto(int CourseId, string Name, string? NameEn, decimal Credits, string? Category, string? CategoryName,
    string? Domain, string? ListedTerm, bool Required);

/// <summary>GET /api/curriculum/courses：適用版本的課程清單，供新增修課紀錄時選課（FR-03）。</summary>
public class CurriculumCourseService(SAFinalContext db, CurriculumResolver resolver)
{
    public async Task<List<CurriculumCourseDto>> GetCoursesAsync(Student s, CancellationToken ct = default)
    {
        var applicability = await resolver.ResolveAsync(s, ct);
        var list = new List<CurriculumCourseDto>();
        var seen = new HashSet<int>();

        if (applicability.CurriculumVersionId is { } vid)
        {
            var classes = await resolver.GetClassificationsAsync(vid, ct);

            var requiredIds = await db.RequiredCourseRequirements.AsNoTracking()
                .Where(r => r.CurriculumVersionId == vid).Select(r => r.CourseId).ToListAsync(ct);
            var requiredSet = requiredIds.ToHashSet();

            var rules = await db.CourseCreditRules.AsNoTracking()
                .Where(r => r.CreditRequirement.CurriculumVersionId == vid)
                .Select(r => new { r.CourseId, r.Course.Name, r.Course.NameEn, r.Course.Credits, r.Domain, r.ListedTerm, r.CreditRequirement.SortOrder })
                .ToListAsync(ct);
            var requiredReqs = await db.RequiredCourseRequirements.AsNoTracking()
                .Where(r => r.CurriculumVersionId == vid)
                .Select(r => new { r.CourseId, r.Course.Name, r.Course.NameEn, r.Course.Credits, r.ListedTerm }).ToListAsync(ct);

            // 同一課只列一筆；必修與選修都掛過時以必修為準（見 CurriculumResolver.GetClassificationsAsync）
            foreach (var r in rules.OrderBy(r => r.SortOrder).ThenBy(r => r.Name))
            {
                if (!seen.Add(r.CourseId)) continue;
                var c = classes.GetValueOrDefault(r.CourseId);
                list.Add(new(r.CourseId, r.Name, r.NameEn, r.Credits, c?.Category, Msg.Data(c?.CategoryName), Msg.Data(r.Domain), Msg.Data(r.ListedTerm), requiredSet.Contains(r.CourseId)));
            }
            foreach (var r in requiredReqs)
            {
                if (!seen.Add(r.CourseId)) continue;
                var c = classes.GetValueOrDefault(r.CourseId);
                list.Add(new(r.CourseId, r.Name, r.NameEn, r.Credits, c?.Category, Msg.Data(c?.CategoryName), null, Msg.Data(r.ListedTerm), true));
            }
        }

        // 學生自填過的課（通識、他系課）：沒有版本類別，category=null
        var mine = await db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == s.Id && e.Course.Origin == CourseOrigin.SelfReported)
            .Select(e => new { e.CourseId, e.Course.Name, e.Course.NameEn, e.Course.Credits }).Distinct().OrderBy(e => e.Name).ToListAsync(ct);
        foreach (var m in mine)
            if (seen.Add(m.CourseId))
                list.Add(new(m.CourseId, m.Name, m.NameEn, m.Credits, null, null, null, null, false));

        return list;
    }
}
