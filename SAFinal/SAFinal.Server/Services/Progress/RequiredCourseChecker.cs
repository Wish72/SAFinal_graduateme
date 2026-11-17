using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Progress;

/// <summary>必修檢核（FR-06、BR-03；ARCHITECTURE 3.4）。不因課名相似自動抵認（T-04）。</summary>
public static class RequiredCourseChecker
{
    public static List<RequiredItem> Check(RuleSnapshot rules, IReadOnlyList<EnrollmentSnapshot> enrollments)
    {
        var byCourse = enrollments.GroupBy(e => e.CourseId)
            .ToDictionary(g => g.Key, g => g.OrderBy(e => TermOrder.Parse(e.Term)).ThenBy(e => e.Id).ToList());

        EnrollmentSnapshot? Find(int courseId, CourseStatus status) =>
            byCourse.TryGetValue(courseId, out var l) ? l.FirstOrDefault(e => e.Status == status) : null;

        var result = new List<RequiredItem>();
        foreach (var r in rules.RequiredCourses)
        {
            RequiredItem Make(string state, EnrollmentSnapshot? e = null, SubstituteUsed? via = null, string? note = null) =>
                new(r.Code, r.CourseName, r.CourseNameEn, r.Credits, Msg.Data(r.ListedTerm), r.Category, state, e?.Id, e?.Term, via, note);

            RequiredItem item;
            var passed = Find(r.CourseId, CourseStatus.Passed);
            var confirmedSub = r.Substitutes.Where(s => s.RuleConfirmed)
                .Select(s => (Sub: s, Enrollment: Find(s.CourseId, CourseStatus.Passed))).FirstOrDefault(x => x.Enrollment is not null);
            var unconfirmedSub = r.Substitutes.Where(s => !s.RuleConfirmed)
                .Select(s => (Sub: s, Enrollment: Find(s.CourseId, CourseStatus.Passed))).FirstOrDefault(x => x.Enrollment is not null);

            if (passed is not null)
                item = Make(JudgeStates.Done, passed);
            else if (confirmedSub.Enrollment is not null)
                item = Make(JudgeStates.Done, confirmedSub.Enrollment,
                    new SubstituteUsed(confirmedSub.Sub.CourseName, Msg.DataOrSame(confirmedSub.Sub.SourceBasis)));
            else if (unconfirmedSub.Enrollment is not null)
                item = Make(JudgeStates.Pending, note: Msg.T($"已通過「{unconfirmedSub.Sub.CourseName}」，但是否可替代本課的規則尚未確認（{unconfirmedSub.Sub.SourceBasis}）",
                    $"Passed \"{unconfirmedSub.Sub.CourseName}\", but whether it can substitute for this course has not been confirmed ({Msg.DataOrSame(unconfirmedSub.Sub.SourceBasis)})"));
            else if (Find(r.CourseId, CourseStatus.Unconfirmed) is { } unconfirmed)
                item = Make(JudgeStates.Pending, unconfirmed, note: Msg.T("修課狀態尚未確認", "Course status not yet confirmed"));
            else if (Find(r.CourseId, CourseStatus.InProgress) is { } inProgress)
                item = Make(JudgeStates.NotDone, inProgress, note: Msg.T("修習中", "In progress"));
            else if (Find(r.CourseId, CourseStatus.Failed) is not null)
                item = Make(JudgeStates.NotDone, note: Msg.T("未通過，需要重修", "Not passed; must retake"));
            else
                item = Make(JudgeStates.NotDone);

            // 版本規則尚未核對（BR-05③）：整份必修表都不宣告完成或未完成
            if (!rules.RulesConfirmed)
                item = item with { State = JudgeStates.Pending, Note = item.Note is null
                        ? Msg.T("規則尚未核對", "Rules not yet verified")
                        : item.Note + Msg.T("；規則尚未核對", "; rules not yet verified") };

            result.Add(item);
        }
        return result;
    }
}
