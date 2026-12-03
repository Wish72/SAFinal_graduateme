using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Progress;

/// <summary>一筆修課紀錄的採計方式（change add-transfer-credit-result，design D2）。</summary>
public enum CreditUseKind
{
    /// <summary>原課程在適用版本內：照原課程採計，抵免結果不套用。</summary>
    Original,
    /// <summary>抵免新系課程，抵免對象在版本內：以抵免對象的課程、學分與類別採計。</summary>
    TransferCourse,
    /// <summary>抵免新系課程，但抵免對象不在版本內：未分類待確認。</summary>
    TargetMissing,
    /// <summary>以他系選修承認：以原課程學分併入他系選修。</summary>
    TransferOtherDept,
    /// <summary>不予抵免：不計入畢業學分。</summary>
    NotGranted,
    /// <summary>沒有抵免結果，原課程也不在版本內：看學生宣告的類別。</summary>
    Declared,
}

/// <summary>採計方式：CourseId／Credits 是「採計用」的課程與學分；顯示用的課名仍是原課名。</summary>
public sealed record CreditUse(CreditUseKind Kind, int CourseId, decimal Credits)
{
    /// <summary>靠抵免結果併入學分（新系課程或他系選修）。</summary>
    public bool IsTransferCredit => Kind is CreditUseKind.TransferCourse or CreditUseKind.TransferOtherDept;

    /// <summary>學生登錄的抵免結果目前是否套用。</summary>
    public bool Applies => IsTransferCredit || Kind == CreditUseKind.NotGranted;
}

/// <summary>判斷一筆紀錄實際採計哪一門課、幾學分。學分計算、必修檢核與修課紀錄列表共用，規則只寫在這裡。</summary>
public static class CreditTransferResolver
{
    public static string ReasonTargetMissing => Msg.T("抵免對象不在目前適用的科目表內", "The transfer target course is not in the applicable curriculum");
    public static string ReasonNotGranted => Msg.T("不予抵免（學生自行登錄）", "Credit transfer not granted (recorded by the student)");

    public static CreditUse Resolve(IReadOnlyDictionary<int, CourseClassification> classes, EnrollmentSnapshot e)
    {
        CreditUse Own(CreditUseKind kind) => new(kind, e.CourseId, e.Credits);

        if (classes.ContainsKey(e.CourseId)) return Own(CreditUseKind.Original);
        return e.CreditTransfer switch
        {
            CreditTransferOutcome.Course when e.TransferCourseId is { } id && classes.ContainsKey(id) =>
                new CreditUse(CreditUseKind.TransferCourse, id, e.TransferCredits ?? e.Credits),
            CreditTransferOutcome.Course => Own(CreditUseKind.TargetMissing),
            CreditTransferOutcome.OtherDept => Own(CreditUseKind.TransferOtherDept),
            CreditTransferOutcome.NotGranted => Own(CreditUseKind.NotGranted),
            _ => Own(CreditUseKind.Declared),
        };
    }

    /// <summary>學分清單上的抵免註記；沒有靠抵免併入學分時為 null。</summary>
    public static string? ItemNote(CreditUse use, EnrollmentSnapshot e) => use.Kind switch
    {
        CreditUseKind.TransferCourse => Msg.T(
            $"抵免「{e.TransferCourseName}」，原 {TermOrder.Fmt(e.Credits)} 學分（學生自行登錄，以學校核定為準）",
            $"Transferred to \"{e.TransferCourseName}\"; originally {TermOrder.Fmt(e.Credits)} credits (recorded by the student; the university's decision prevails)"),
        CreditUseKind.TransferOtherDept => Msg.T(
            "抵免結果：以他系選修承認（學生自行登錄，以學校核定為準）",
            "Credit transfer: recognized as an other-department elective (recorded by the student; the university's decision prevails)"),
        _ => null,
    };

    /// <summary>必修檢核上的抵免來源註記。</summary>
    public static string RequiredNote(string originalName) => Msg.T(
        $"抵免自「{originalName}」（學生自行登錄，以學校核定為準）",
        $"Transferred from \"{originalName}\" (recorded by the student; the university's decision prevails)");
}
