using System.Text.RegularExpressions;

namespace SAFinal.Server.Services;

/// <summary>學號解析結果（BR-08）。DeptCode 為 2 碼，03 開頭的系所為 3 碼。</summary>
public sealed record ParsedStudentNo(string StudentNo, int AdmissionYear, string DeptCode);

/// <summary>BR-08：學號格式與解析。純函式；代碼是否存在於代碼表由呼叫端查資料庫。</summary>
public static partial class StudentNoParser
{
    [GeneratedRegex(@"^B\d{7}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    /// <summary>格式不符回 null。轉大寫、去頭尾空白後比對 ^B\d{7}$。</summary>
    public static ParsedStudentNo? Parse(string? input)
    {
        var no = input?.Trim().ToUpperInvariant();
        if (no is null || !Pattern().IsMatch(no)) return null;

        // 入學年度 = 第 2～3 碼 + 100（BR-08②）
        var year = int.Parse(no.AsSpan(1, 2)) + 100;
        // 第 4～5 碼為系所代碼；若為 03 則取第 4～6 碼，避免 031／032 被當成同一系
        var code = no.Substring(3, 2) == "03" ? no.Substring(3, 3) : no.Substring(3, 2);
        return new ParsedStudentNo(no, year, code);
    }
}
