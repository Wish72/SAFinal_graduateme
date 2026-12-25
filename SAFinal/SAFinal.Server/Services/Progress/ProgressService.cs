using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Common;

namespace SAFinal.Server.Services.Progress;

/// <summary>
/// 畢業進度（FR-05、FR-06、FR-08）：一次把規則與學生資料載入記憶體（AsNoTracking、無 N+1，QR-01），
/// 交給三個純函式計算器。任何讀取失敗都整體失敗，不回傳部分結果（用例 E1）。
/// </summary>
public class ProgressService(SAFinalContext db, CurriculumResolver resolver, CommonService common, ILogger<ProgressService> log)
{
    public static string LoadFailedMessage => Msg.T("資料讀取失敗，請稍後再試", "Could not load your data. Please try again later.");

    public async Task<ProgressResponse> GetAsync(Student s, CancellationToken ct = default)
    {
        try
        {
            var applicability = await resolver.ResolveAsync(s, ct);
            // 不是 ok（年度不支援、需先選修讀方式、找不到對照）：不做任何判定，前端只顯示提示
            if (!applicability.IsOk || applicability.CurriculumVersionId is not { } versionId)
                return new ProgressResponse(applicability, null, [], [], null, []);

            var version = await db.CurriculumVersions.AsNoTracking().Where(v => v.Id == versionId)
                .Select(v => new { v.RulesConfirmed, v.Completeness }).FirstAsync(ct);

            // 分組專屬的要求只在學生選了該分組才套用（BR-04③）
            var track = s.Track;
            var credits = await db.CreditRequirements.AsNoTracking()
                .Where(r => r.CurriculumVersionId == versionId && (r.ApplicableTrack == null || r.ApplicableTrack == track))
                .OrderBy(r => r.SortOrder)
                .Include(r => r.SubRequirements)
                .ToListAsync(ct);
            var creditSnapshots = credits.Select(r => new CreditRequirementSnapshot(r.Category, r.Name, r.MinCredits, r.InDeptMinCredits, r.OtherDeptCap,
                r.Notes, r.RuleConfirmed, r.PendingReason,
                r.SubRequirements.OrderBy(x => x.SortOrder).Select(x => new SubRequirementSnapshot(
                    x.Name, x.Domains, x.Pick, x.MinCredits, x.MinCourses, x.Caps.Select(c => new SubCapSnapshot(c.Domain, c.MaxCourses)).ToList())).ToList())).ToList();

            var classifications = await resolver.GetClassificationsAsync(versionId, ct);

            var requiredRows = await db.RequiredCourseRequirements.AsNoTracking()
                .Where(r => r.CurriculumVersionId == versionId && (r.ApplicableTrack == null || r.ApplicableTrack == track))
                .OrderBy(r => r.Id)
                .Select(r => new
                {
                    r.Code, r.CourseId, CourseName = r.Course.Name, CourseNameEn = r.Course.NameEn, r.Course.Credits, r.Category, r.ListedTerm,
                    Subs = r.Substitutions.Select(x => new SubstituteSnapshot(x.SubstituteCourseId, x.SubstituteCourse.Name, x.RuleConfirmed, x.SourceBasis)).ToList(),
                })
                .ToListAsync(ct);
            var required = requiredRows
                .Select(r => new RequiredCourseSnapshot(r.Code, r.CourseId, r.CourseName, r.Credits, r.Category, r.ListedTerm, r.Subs, r.CourseNameEn))
                .ToList();

            // QR-02：只讀登入者自己的資料
            var enrollments = await db.Enrollments.AsNoTracking()
                .Where(e => e.StudentId == s.Id)
                .Select(e => new EnrollmentSnapshot(e.Id, e.CourseId, e.Course.Name, e.Course.Credits, e.Term, e.Status, e.DeclaredCategory, e.Course.NameEn,
                    e.CreditTransfer, e.TransferCourseId,
                    e.TransferCourse == null ? null : e.TransferCourse.Credits,
                    e.TransferCourse == null ? null : e.TransferCourse.Name))
                .ToListAsync(ct);

            // 全校共同（通識、體育、深耕、英檢）：依入學學年度選規則集，通識學分與門檻都由這裡判定
            var ruleSet = common.RulesFor(s);
            var input = await common.LoadInputAsync(s, enrollments.Where(e => e.Status == CourseStatus.Passed).Select(e => e.CourseName), ct);
            var thresholds = ThresholdEvaluator.Evaluate(ruleSet, input);
            var shengengDone = thresholds.Single(t => t.Key == ThresholdEvaluator.ShengengKey).State == JudgeStates.Done;
            var general = GeneralEdEvaluator.Evaluate(ruleSet, input, shengengDone);

            var rules = new RuleSnapshot(version.RulesConfirmed, version.Completeness, creditSnapshots, classifications, required);
            // 加修（雙主修、輔系）：先評估，再把加修上下文交給學分計算（雙主修專用的課不計入本系、輔系課算本系選修）
            var addOns = await new AddOnEvaluator(db, resolver).EvaluateAsync(s, rules, enrollments, ct);
            var progress = CreditProgressCalculator.Calculate(rules, enrollments, general, addOns.Context);
            return new ProgressResponse(
                applicability,
                WithAddOnTotal(progress, addOns.Progresses),
                RequiredCourseChecker.Check(rules, enrollments),
                thresholds,
                CommonService.ToVersionInfo(ruleSet),
                addOns.Progresses);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ServiceException)
        {
            log.LogError(ex, "讀取畢業進度失敗");
            throw new ServiceException(500, LoadFailedMessage);
        }
    }

    /// <summary>
    /// 總學分加上加修要求（add-on-study「總學分圓圈含加修要求」）：只計入狀態為 ok 且有要求的加修；
    /// 組成 Parts 依序為畢業、雙主修、輔系。本系各類別不變。
    /// </summary>
    private static CreditProgress? WithAddOnTotal(CreditProgress? credits, IReadOnlyList<AddOnProgress> addOns)
    {
        if (credits is null) return null;
        var counted = addOns.Where(a => a.State == AddOnStates.Ok && a.Required is not null).ToList();
        if (counted.Count == 0) return credits;
        var parts = new List<TotalPart>();
        if (credits.Total.Required is { } own) parts.Add(new TotalPart("graduation", Msg.T("畢業", "Graduation"), own));
        foreach (var a in counted)
            parts.Add(a.Type == AddOnTypes.DoubleMajor
                ? new TotalPart("double_major", Msg.T("雙主修", "Double major"), a.Required!.Value)
                : new TotalPart("minor", Msg.T("輔系", "Minor"), a.Required!.Value));
        return credits with
        {
            Total = credits.Total with
            {
                AddOnRequired = counted.Sum(a => a.Required!.Value),
                AddOnConfirmed = counted.Sum(a => a.Confirmed),
                Parts = parts,
            },
        };
    }
}
