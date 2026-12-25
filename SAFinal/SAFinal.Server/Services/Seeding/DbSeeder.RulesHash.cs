using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SAFinal.Server.Services.Seeding;

/// <summary>
/// 科目表規則的內容指紋（change curriculum-rule-hash-skip，design D2）：未核對版本內容未變時，啟動匯入不重建。
/// </summary>
public partial class DbSeeder
{
    /// <summary>
    /// 規則載入邏輯的版本。修改 SeedDepartmentRulesAsync 或 OfferingUnitFor 等「會改變重建結果」的程式時，
    /// 一定要把這個數字加 1，否則規則檔沒變的版本不會用新邏輯重建。
    /// </summary>
    public const int RulesLogicVersion = 1;

    /// <summary>
    /// 一個版本的規則內容指紋：版本內容（正規化序列化，排版不影響）＋所屬學院的學院共構課程（排序後）＋載入邏輯版本，取 SHA256。
    /// </summary>
    internal string RulesContentHash(CurriculumRuleVersion version, string? college)
    {
        var sb = new StringBuilder();
        sb.Append("logic=").Append(RulesLogicVersion.ToString(CultureInfo.InvariantCulture)).Append('\n');
        sb.Append("version=").Append(JsonSerializer.Serialize(version, CurriculumRuleFile.JsonOptions)).Append('\n');
        sb.Append("college=").Append(college ?? "").Append('\n');
        if (college is not null && _collegeCourses.TryGetValue(college, out var set))
            foreach (var (name, credits) in set.OrderBy(x => x.Name, StringComparer.Ordinal).ThenBy(x => x.Credits))
                sb.Append(name).Append('|').Append(credits.ToString("0.##", CultureInfo.InvariantCulture)).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}
