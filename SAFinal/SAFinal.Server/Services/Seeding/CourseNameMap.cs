using System.Text.Json;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services.Seeding;

/// <summary>
/// 中文課名 → 英文課名對照（Data/Seed/course-names-en.json）。檔案由 資料來源/課表/fetch_courses.py 從選課網站彙整，
/// 同一中文課名有多種英文寫法時取最新學期的。比對規則：中文課名（去頭尾空白）完全相符，不做任何模糊比對
/// （與 BR-03「不因課名相似自動抵認」一致）；對不到回 null，前端改顯示中文課名。
/// </summary>
public sealed class CourseNameMap(IReadOnlyDictionary<string, string> names)
{
    public static readonly CourseNameMap Empty = new(new Dictionary<string, string>());

    public int Count => names.Count;

    /// <summary>對照檔內所有英文課名（測試用）。</summary>
    public IEnumerable<string> AllEnglishNames() => names.Values;

    /// <summary>完全相符才回傳；英文名去頭尾空白，空白字串視為沒有。</summary>
    public string? English(string chineseName)
    {
        if (!names.TryGetValue(chineseName.Trim(), out var en)) return null;
        en = en.Trim();
        return en.Length == 0 ? null : en;
    }

    /// <summary>檔案不存在或格式不對時回傳空對照（不影響其他種子資料）。</summary>
    public static CourseNameMap Load(string path)
    {
        if (!File.Exists(path)) return Empty;
        var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
        return dict is null ? Empty : new CourseNameMap(dict);
    }

    /// <summary>
    /// 把英文課名補到科目表課程（Origin=Curriculum）上：對得到且與現有不同才寫入，對不到的不動（保持 null）。
    /// 學生自填的課不補。可重複執行：第二次回傳 0。回傳實際更新的筆數。
    /// </summary>
    public int Apply(IEnumerable<Course> courses)
    {
        var changed = 0;
        foreach (var c in courses.Where(c => c.Origin == CourseOrigin.Curriculum))
        {
            var en = English(c.Name);
            if (en is null || c.NameEn == en) continue;
            c.NameEn = en;
            changed++;
        }
        return changed;
    }
}
