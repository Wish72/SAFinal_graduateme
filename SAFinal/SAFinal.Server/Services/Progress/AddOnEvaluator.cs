using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Progress;

/// <summary>
/// 加修評估（FR-12、BR-10；add-on-study 規格）：依學生登記的雙主修或輔系，找出加修要求並判定進度，
/// 同時產生給 <see cref="CreditProgressCalculator"/> 的加修上下文。已計入本系必修類別的紀錄不計入加修（本系必修不兼充）。
/// </summary>
public class AddOnEvaluator(SAFinalContext db, CurriculumResolver resolver)
{
    public static string DisclaimerNote => Msg.T("加修資料由學生自行登錄，以學校核定為準", "Add-on study information is entered by the student; the university's decision prevails");
    public static string WaiverNote => Msg.T("與本系必修內容相同者，經加修學系系主任同意得免修", "A course with the same content as one of your own required courses may be waived with the approval of the add-on department chair");

    public async Task<AddOnEvaluations> EvaluateAsync(Student s, RuleSnapshot own, IReadOnlyList<EnrollmentSnapshot> enrollments, CancellationToken ct = default)
    {
        var hasDm = !string.IsNullOrWhiteSpace(s.DoubleMajorDepartment);
        var hasMinor = !string.IsNullOrWhiteSpace(s.MinorDepartment);
        if (!hasDm && !hasMinor) return AddOnEvaluations.None;

        // 已計入本系必修類別（系必修、學院共構必修）的紀錄不能兼充加修
        var excluded = new HashSet<int>();
        var available = new List<EnrollmentSnapshot>();
        foreach (var e in enrollments)
        {
            var use = CreditTransferResolver.Resolve(own.Classifications, e);
            if (own.Classifications.TryGetValue(use.CourseId, out var c) && c.Category is CreditCategories.DeptRequired or CreditCategories.CollegeRequired)
                excluded.Add(e.Id);
            else available.Add(e);
        }
        var excludedPassedCourses = enrollments.Where(e => excluded.Contains(e.Id) && e.Status == CourseStatus.Passed)
            .Select(e => CreditTransferResolver.Resolve(own.Classifications, e).CourseId).ToHashSet();

        // 一筆紀錄只算一個加修：先算雙主修，被雙主修用掉的紀錄不再進輔系評估
        var progresses = new List<AddOnProgress>();
        var dmIds = new HashSet<int>();
        var minorCourseIds = new HashSet<int>();
        if (hasDm)
        {
            var dm = await EvaluateDoubleMajorAsync(s, own, available, ct);
            progresses.Add(dm.Progress);
            dmIds.UnionWith(dm.Context.DoubleMajorEnrollmentIds);
        }
        if (hasMinor)
        {
            var forMinor = available.Where(e => !dmIds.Contains(e.Id)).ToList();
            var minor = await EvaluateMinorAsync(s, own, forMinor, excludedPassedCourses, ct);
            progresses.Add(minor.Progress);
            minorCourseIds.UnionWith(minor.Context.MinorCourseIds);
        }
        return new AddOnEvaluations(progresses, new AddOnContext(dmIds, minorCourseIds));
    }

    private static AddOnEvaluation Plain(string type, string dept, int year, string state, string label, IEnumerable<string> notes, int? curriculumYear = null, IReadOnlyList<int>? years = null) =>
        new(new AddOnProgress(type, dept, year, curriculumYear, state, label, null, [DisclaimerNote, .. notes],
            null, 0, null, 0, 0, null, [], [], [], years ?? []), AddOnContext.Empty);

    #region 輔系

    private async Task<AddOnEvaluation> EvaluateMinorAsync(Student s, RuleSnapshot own, List<EnrollmentSnapshot> available, HashSet<int> excludedPassedCourses, CancellationToken ct)
    {
        var dept = s.MinorDepartment!;
        var year = s.MinorYear ?? 0;
        var label = Msg.T($"加修：{dept}輔系", $"Add-on: minor in {dept}");

        var rule = await db.MinorRules.AsNoTracking().AsSplitQuery()
            .Include(r => r.Items).ThenInclude(i => i.Course)
            .Include(r => r.Groups)
            .Include(r => r.Substitutions).ThenInclude(x => x.SubstituteCourse)
            .FirstOrDefaultAsync(r => r.Department == dept && r.ApplicationYear == year, ct);
        if (rule is null)
        {
            var years = await db.MinorRules.AsNoTracking().Where(r => r.Department == dept).Select(r => r.ApplicationYear).Distinct().OrderBy(y => y).ToListAsync(ct);
            var note = years.Count == 0
                ? Msg.T($"{dept}目前沒有輔系科目表。", $"No minor curriculum table is available for {dept} yet.")
                : Msg.T($"{dept}目前提供 {FormatYears(years)} 學年度的輔系科目表。", $"{dept} currently provides minor curriculum tables for academic years {FormatYears(years)}.");
            return Plain(AddOnTypes.Minor, dept, year, AddOnStates.NoRule, Msg.T("尚未提供此學年度的輔系科目表", "The minor curriculum table for this academic year is not available yet"),
                [label, note], null, years);
        }

        // 修課紀錄 → 課程（抵免結果沿用本系的採計方式；不予抵免與抵免對象不明的紀錄不認列）
        var uses = available
            .Select(e => (E: e, Use: CreditTransferResolver.Resolve(own.Classifications, e)))
            .Where(x => x.Use.Kind is not (CreditUseKind.NotGranted or CreditUseKind.TargetMissing))
            .OrderBy(x => TermOrder.Parse(x.E.Term)).ThenBy(x => x.E.Id).ToList();
        EnrollmentSnapshot? Find(int courseId, CourseStatus st) => uses.FirstOrDefault(x => x.Use.CourseId == courseId && x.E.Status == st).E;

        var items = rule.Items.OrderBy(i => i.SortOrder).ToList();
        var itemById = items.ToDictionary(i => i.Id);
        var assigned = new HashSet<int>();   // 已分配給必修或群組的課程，同一門課只算一次

        // 1. 必修（含替代）
        var requiredItems = new List<AddOnRequiredItem>();
        foreach (var r in items.Where(i => i.IsRequired))
        {
            var subs = rule.Substitutions.Where(x => x.RequiredItemId == r.Id).ToList();
            var subNames = subs.Select(x => x.SubstituteCourse.Name).ToList();
            string state; EnrollmentSnapshot? hit = null; SubstituteUsed? via = null; string? note = null;
            var passed = Find(r.CourseId, CourseStatus.Passed);
            var subPassed = subs.Where(x => !assigned.Contains(x.SubstituteCourseId))
                .Select(x => (Sub: x, E: Find(x.SubstituteCourseId, CourseStatus.Passed))).FirstOrDefault(x => x.E is not null);
            if (passed is not null) { state = JudgeStates.Done; hit = passed; assigned.Add(r.CourseId); }
            else if (subPassed.E is not null)
            {
                state = JudgeStates.Done; hit = subPassed.E; assigned.Add(subPassed.Sub.SubstituteCourseId);
                via = new SubstituteUsed(subPassed.Sub.SubstituteCourse.Name, Msg.DataOrSame(subPassed.Sub.Basis));
            }
            else if ((Find(r.CourseId, CourseStatus.Unconfirmed) ?? subs.Select(x => Find(x.SubstituteCourseId, CourseStatus.Unconfirmed)).FirstOrDefault(e => e is not null)) is { } unconf)
            { state = JudgeStates.Pending; hit = unconf; note = Msg.T("修課狀態尚未確認", "Course status not yet confirmed"); }
            else if ((Find(r.CourseId, CourseStatus.InProgress) ?? subs.Select(x => Find(x.SubstituteCourseId, CourseStatus.InProgress)).FirstOrDefault(e => e is not null)) is { } prog)
            { state = JudgeStates.NotDone; hit = prog; note = Msg.T("修習中", "In progress"); }
            else
            {
                state = JudgeStates.NotDone;
                if (Find(r.CourseId, CourseStatus.Failed) is not null) note = Msg.T("未通過，需要重修", "Not passed; must retake");
                else if (excludedPassedCourses.Contains(r.CourseId) || subs.Any(x => excludedPassedCourses.Contains(x.SubstituteCourseId)))
                    note = Msg.T("這門課已計入本系必修，不能兼充輔系" + (subNames.Count > 0 ? $"；可改修替代科目：{string.Join("、", subNames)}" : ""),
                        "This course is already counted as a required course of your own department and cannot also count toward the minor" + (subNames.Count > 0 ? $"; you may take a substitute instead: {string.Join(", ", subNames)}" : ""));
            }
            requiredItems.Add(new AddOnRequiredItem(r.Code ?? "", r.Course.Name, r.Course.NameEn, r.Course.Credits, state, hit?.Id, hit?.Term, via, note, subNames));
        }

        // 2. 選修群組：courses 群組取學分最高的 M 門；credits 群組所有已通過的課都計入
        var groups = new List<AddOnGroupProgress>();
        var notes = new List<string>();
        foreach (var g in rule.Groups.OrderBy(g => g.SortOrder))
        {
            var gItems = items.Where(i => i.GroupId == g.Id).ToList();
            var candidates = gItems.Where(i => !assigned.Contains(i.CourseId) && Find(i.CourseId, CourseStatus.Passed) is not null).ToList();
            decimal done; string? note = null;
            if (g.Kind == MinorGroupKind.Courses)
            {
                var take = candidates.OrderByDescending(i => i.Course.Credits).ThenBy(i => TermOrder.Parse(Find(i.CourseId, CourseStatus.Passed)!.Term))
                    .Take((int)g.Min).ToList();
                foreach (var t in take) assigned.Add(t.CourseId);
                done = take.Count;
                if (done < g.Min) note = Msg.T($"尚缺 {TermOrder.Fmt(g.Min - done)} 門", $"{TermOrder.Fmt(g.Min - done)} more course(s) needed");
            }
            else
            {
                foreach (var c in candidates) assigned.Add(c.CourseId);
                done = candidates.Sum(c => Find(c.CourseId, CourseStatus.Passed)!.Credits);
                if (done < g.Min) note = Msg.T($"尚缺 {TermOrder.Fmt(g.Min - done)} 學分", $"{TermOrder.Fmt(g.Min - done)} more credit(s) needed");
            }
            if (note is not null) notes.Add(Msg.T($"「{Msg.DataOrSame(g.Name)}」{note}", $"\"{Msg.DataOrSame(g.Name)}\": {note}"));
            groups.Add(new AddOnGroupProgress(Msg.DataOrSame(g.Name), g.Kind == MinorGroupKind.Courses ? "courses" : "credits", g.Min, done,
                done >= g.Min ? JudgeStates.Done : JudgeStates.NotDone, note,
                gItems.Select(i => new AddOnGroupCourse(i.Course.Name, i.Course.NameEn, i.Course.Credits, CourseState(i.CourseId))).ToList()));
        }

        string CourseState(int courseId) =>
            Find(courseId, CourseStatus.Passed) is not null ? "done"
            : Find(courseId, CourseStatus.Unconfirmed) is not null ? "pending"
            : Find(courseId, CourseStatus.InProgress) is not null ? "in_progress" : "todo";

        // 3. 學分：輔系科目表上（含可替代科目）已通過的課各算一次，群組外與多修的課也計入
        var minorCourses = items.Select(i => i.CourseId).Concat(rule.Substitutions.Select(x => x.SubstituteCourseId)).ToHashSet();
        decimal confirmed = 0, pending = 0, inProgress = 0;
        foreach (var id in minorCourses)
        {
            if (Find(id, CourseStatus.Passed) is { } p) confirmed += p.Credits;
            else if (Find(id, CourseStatus.Unconfirmed) is { } u) pending += u.Credits;
            else if (Find(id, CourseStatus.InProgress) is { } ip) inProgress += ip.Credits;
        }
        var missing = Math.Max(0, rule.MinCredits - confirmed);

        // 4. 判定
        var requiredDone = requiredItems.All(r => r.State == JudgeStates.Done);
        var met = requiredDone && groups.All(g => g.State == JudgeStates.Done) && confirmed >= rule.MinCredits;
        var unverified = !rule.RuleConfirmed || !string.IsNullOrWhiteSpace(rule.PendingReason);
        var judge = unverified ? JudgeStates.Pending : met ? JudgeStates.Done : JudgeStates.NotDone;

        var allNotes = new List<string> { DisclaimerNote };
        if (!rule.RuleConfirmed) allNotes.Add(Msg.T("規則尚未核對，判定列為待確認（已確認學分照常計算）。", "The rules have not been verified yet, so the result is marked pending (confirmed credits are still counted)."));
        if (!string.IsNullOrWhiteSpace(rule.PendingReason)) allNotes.Add(Msg.Data(rule.PendingReason)!);
        allNotes.AddRange(notes);
        if (requiredDone && groups.All(g => g.State == JudgeStates.Done) && confirmed < rule.MinCredits)
            allNotes.Add(Msg.T($"已確認學分尚缺 {TermOrder.Fmt(missing)} 學分", $"{TermOrder.Fmt(missing)} more confirmed credits needed"));
        if (judge == JudgeStates.NotDone && pending > 0)
            allNotes.Add(Msg.T($"另有 {TermOrder.Fmt(pending)} 學分待確認，確認後可能影響判定。", $"{TermOrder.Fmt(pending)} more credits are pending confirmation and may affect the result once confirmed."));
        if (!string.IsNullOrWhiteSpace(rule.Notes)) allNotes.Add(Msg.T($"原表備註：{rule.Notes}（系統不檢核）", $"Original table remarks: {rule.Notes} (not checked by the system)"));

        var progress = new AddOnProgress(AddOnTypes.Minor, dept, year, null, AddOnStates.Ok, label,
            Msg.T($"適用：{dept} {rule.ApplicationYear} 學年度輔系科目表", $"Applies: minor curriculum of {dept} for academic year {rule.ApplicationYear}"),
            allNotes, rule.MinCredits, confirmed, missing, pending, inProgress, judge, groups, requiredItems,
            requiredItems.Where(r => r.State != JudgeStates.Done).ToList(), []);
        return new AddOnEvaluation(progress, new AddOnContext(new HashSet<int>(), minorCourses));
    }

    #endregion

    #region 雙主修

    private async Task<AddOnEvaluation> EvaluateDoubleMajorAsync(Student s, RuleSnapshot own, List<EnrollmentSnapshot> available, CancellationToken ct)
    {
        var dept = s.DoubleMajorDepartment!;
        var label = Msg.T($"加修：{dept}雙主修", $"Add-on: double major in {dept}");
        var unsupported = () => Plain(AddOnTypes.DoubleMajor, dept, s.DoubleMajorYear ?? 0, AddOnStates.UnsupportedYear, Msg.T("尚未支援此年度", "This academic year is not supported yet"),
            [label, Msg.T("所選的雙主修科目表年度目前不在加修學系的支援範圍，請到基本資料重新選擇。", "The double major curriculum year you selected is no longer supported for the add-on department. Please select another one in your profile.")],
            s.DoubleMajorCurriculumYear);

        if (s.DoubleMajorCurriculumYear is not { } cy) return unsupported();
        // 與基本資料驗證同一套解析：學士班、無修讀方式、所選入學年度（含沿用其他年度版本）
        var app = await resolver.ResolveAsync(new Student { Id = s.Id, Department = dept, Program = "學士班", AdmissionYear = cy }, ct);
        if (!app.IsOk || app.CurriculumVersionId is not { } versionId) return unsupported();

        var versionConfirmed = await db.CurriculumVersions.AsNoTracking().Where(v => v.Id == versionId).Select(v => v.RulesConfirmed).FirstAsync(ct);
        var classes = await resolver.GetClassificationsAsync(versionId, ct);
        var requiredRows = await db.RequiredCourseRequirements.AsNoTracking()
            .Where(r => r.CurriculumVersionId == versionId && r.Category == CreditCategories.DeptRequired && r.ApplicableTrack == null)
            .OrderBy(r => r.Id)
            .Select(r => new
            {
                r.Code, r.CourseId, CourseName = r.Course.Name, CourseNameEn = r.Course.NameEn, r.Course.Credits, r.Category, r.ListedTerm,
                Subs = r.Substitutions.Select(x => new SubstituteSnapshot(x.SubstituteCourseId, x.SubstituteCourse.Name, x.RuleConfirmed, x.SourceBasis)).ToList(),
            }).ToListAsync(ct);
        var required = requiredRows.Select(r => new RequiredCourseSnapshot(r.Code, r.CourseId, r.CourseName, r.Credits, r.Category, r.ListedTerm, r.Subs, r.CourseNameEn)).ToList();

        var applies = Msg.T($"適用：{dept} {app.DocumentYear} 學年度入學必選修科目表（系必修）",
            $"Applies: required and elective curriculum of {dept} for students admitted in academic year {app.DocumentYear} (department required courses)");
        var notes = new List<string> { DisclaimerNote };
        if (app.CarriedOver)
            notes.Add(Msg.T($"加修學系尚未公告 {cy} 學年度入學的科目表，暫時沿用 {app.CarriedOverFromYear ?? app.DocumentYear} 學年度版本。",
                $"The add-on department has not published a curriculum table for academic year {cy}; the academic year {app.CarriedOverFromYear ?? app.DocumentYear} version is used for now."));
        notes.Add(Msg.T("雙主修的要求為加修學系科目表的全部系必修；所選科目表年度依學校核定的結果填寫。", "The double major requirement is all department required courses in the add-on department's curriculum table; select the curriculum year the university approved."));
        notes.Add(Msg.T("雙主修學分在本系最低畢業學分以外加修，不計入本系任何類別與畢業總學分。", "Double major credits are taken in addition to the minimum graduation credits of your own department and do not count toward any of its categories or the total."));
        notes.Add(WaiverNote);

        if (required.Count == 0)
        {
            notes.Add(Msg.T("加修學系科目表的系必修尚未取得，無法判定。", "The department required courses of the add-on department's curriculum table are not available, so the result cannot be determined."));
            var p = new AddOnProgress(AddOnTypes.DoubleMajor, dept, s.DoubleMajorYear ?? 0, cy, AddOnStates.Ok, label, applies, notes,
                null, 0, null, 0, 0, JudgeStates.RuleMissing, [], [], [], []);
            return new AddOnEvaluation(p, AddOnContext.Empty);
        }

        // 以「規則已核對」的快照取得每門課的實際完成狀態；版本未核對只影響判定，不影響已確認學分
        var snapshot = new RuleSnapshot(true, Completeness.Full, [], classes, required);
        var checkedItems = RequiredCourseChecker.Check(snapshot, available);
        var ownRequiredKeys = own.RequiredCourses.Select(r => (r.CourseName, r.Credits)).ToHashSet();
        var substitutesByCode = required.ToDictionary(r => r.Code, r => (IReadOnlyList<string>)r.Substitutes.Select(x => x.CourseName).ToList());

        var items = checkedItems.Select(i =>
        {
            var note = i.Note;
            // 與本系必修同名同學分：不自動免修，維持未修並說明
            if (i.State == JudgeStates.NotDone && ownRequiredKeys.Contains((i.CourseName, i.Credits)))
                note = note is null ? WaiverNote : note + Msg.T("；", "; ") + WaiverNote;
            return new AddOnRequiredItem(i.Code, i.CourseName, i.CourseNameEn, i.Credits, i.State, i.EnrollmentId, i.Term, i.ViaSubstitute, note, substitutesByCode[i.Code]);
        }).ToList();

        var totalRequired = items.Sum(i => i.Credits);
        var confirmed = items.Where(i => i.State == JudgeStates.Done).Sum(i => i.Credits);
        var pending = items.Where(i => i.State == JudgeStates.Pending).Sum(i => i.Credits);
        var inProgress = items.Where(i => i.State == JudgeStates.NotDone && i.EnrollmentId is not null).Sum(i => i.Credits);
        var judge = !versionConfirmed ? JudgeStates.Pending
            : items.All(i => i.State == JudgeStates.Done) ? JudgeStates.Done
            : items.Any(i => i.State == JudgeStates.NotDone) ? JudgeStates.NotDone : JudgeStates.Pending;
        if (!versionConfirmed) notes.Add(Msg.T("加修學系科目表的規則尚未核對，判定列為待確認（已確認學分照常計算）。", "The rules of the add-on department's curriculum table have not been verified yet, so the result is marked pending (confirmed credits are still counted)."));
        if (judge == JudgeStates.NotDone && pending > 0)
            notes.Add(Msg.T($"另有 {TermOrder.Fmt(pending)} 學分待確認，確認後可能影響判定。", $"{TermOrder.Fmt(pending)} more credits are pending confirmation and may affect the result once confirmed."));

        // 雙主修專用的紀錄：用來完成必修的那門課的所有修課紀錄（重修、未通過的紀錄也不計入本系）
        var usedEnrollmentIds = items.Where(i => i.State == JudgeStates.Done && i.EnrollmentId is not null).Select(i => i.EnrollmentId!.Value).ToHashSet();
        var usedCourseIds = available.Where(e => usedEnrollmentIds.Contains(e.Id)).Select(e => CreditTransferResolver.Resolve(classes, e).CourseId).ToHashSet();
        var dmIds = available.Where(e => CreditTransferResolver.Resolve(classes, e) is { Kind: not (CreditUseKind.NotGranted or CreditUseKind.TargetMissing) } u && usedCourseIds.Contains(u.CourseId))
            .Select(e => e.Id).ToHashSet();
        var progress = new AddOnProgress(AddOnTypes.DoubleMajor, dept, s.DoubleMajorYear ?? 0, cy, AddOnStates.Ok, label, applies, notes,
            totalRequired, confirmed, Math.Max(0, totalRequired - confirmed), pending, inProgress, judge, [], items,
            items.Where(i => i.State != JudgeStates.Done).ToList(), []);
        return new AddOnEvaluation(progress, new AddOnContext(dmIds, new HashSet<int>()));
    }

    #endregion

    /// <summary>學年度清單的口語寫法：連續年度寫成「113～115」，否則用頓號。</summary>
    public static string FormatYears(IReadOnlyList<int> years)
    {
        if (years.Count == 0) return "";
        if (years.Count > 1 && years.Zip(years.Skip(1), (a, b) => b - a).All(d => d == 1)) return $"{years[0]}～{years[^1]}";
        return string.Join("、", years);
    }
}
