namespace SAFinal.Server.Services;

/// <summary>學年度與註冊／基本資料可選範圍（student-profile「入學年度與年級選項」）。8 月 1 日起換新學年度。</summary>
public static class AcademicYear
{
    public const int MinAdmissionYear = 107;
    public const int MinGrade = 1;
    public const int MaxGrade = 7;

    private static readonly TimeZoneInfo Taipei = FindTaipei();

    /// <summary>目前學年度（民國）：西元年－1911，8 月 1 日以前再減 1。以台灣時間判斷。</summary>
    public static int Current(TimeProvider clock)
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Taipei);
        var roc = local.Year - 1911;
        return local.Month >= 8 ? roc : roc - 1;
    }

    public static bool IsValidAdmissionYear(int? year, TimeProvider clock) =>
        year is { } y && y >= MinAdmissionYear && y <= Current(clock);

    public static bool IsValidGrade(int? grade) => grade is >= MinGrade and <= MaxGrade;

    private static TimeZoneInfo FindTaipei()
    {
        foreach (var id in new[] { "Asia/Taipei", "Taipei Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { }
        }
        return TimeZoneInfo.CreateCustomTimeZone("UTC+8", TimeSpan.FromHours(8), "UTC+8", "UTC+8");
    }
}
