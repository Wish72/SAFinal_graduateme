using System.Text.Json;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Progress;

namespace SAFinal.Tests.Support;

/// <summary>
/// 從 curriculum-im.json 讀出某年度的規則快照，建置方式與 DbSeeder 相同
/// （必修課也有所屬類別的採計規則；管院共構選修為「採計規則未確認」），讓測試跑在真實種子資料上。
/// </summary>
public sealed class ImRuleSet
{
    public int Year { get; }
    public RuleSnapshot Rules { get; private set; } = null!;

    private readonly Dictionary<string, (int Id, decimal Credits)> _courses = [];
    private readonly Dictionary<(string, decimal), int> _external = [];

    private ImRuleSet(int year) => Year = year;

    public static ImRuleSet Load(int year)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "curriculum-im.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var v = doc.RootElement.GetProperty("versions").EnumerateArray().Single(x => x.GetProperty("documentYear").GetInt32() == year);

        var set = new ImRuleSet(year);
        var nextId = 1000;
        int Course(string name, decimal credits)
        {
            if (!set._courses.TryGetValue(name, out var c)) set._courses[name] = c = (nextId++, credits);
            return c.Id;
        }

        string Str(JsonElement e, string p) => e.GetProperty(p).GetString()!;
        decimal Dec(JsonElement e, string p) => e.GetProperty(p).GetDecimal();
        decimal? OptDec(JsonElement e, string p) => e.TryGetProperty(p, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDecimal() : null;
        string? OptStr(JsonElement e, string p) => e.TryGetProperty(p, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;
        bool Confirmed(JsonElement e) => !e.TryGetProperty("ruleConfirmed", out var x) || x.GetBoolean();

        var credits = v.GetProperty("creditRequirements").EnumerateArray().Select(c => new CreditRequirementSnapshot(
            Str(c, "category"), Str(c, "name"), Dec(c, "minCredits"), OptDec(c, "inDeptMinCredits"), OptDec(c, "otherDeptCap"),
            OptStr(c, "notes"), Confirmed(c), OptStr(c, "pendingReason"))).ToList();
        var names = credits.ToDictionary(c => c.Category, c => c.Name);

        var classes = new Dictionary<int, CourseClassification>();
        var required = new List<RequiredCourseSnapshot>();
        foreach (var r in v.GetProperty("requiredCourses").EnumerateArray())
        {
            var id = Course(Str(r, "name"), Dec(r, "credits"));
            var cat = Str(r, "category");
            required.Add(new RequiredCourseSnapshot(Str(r, "code"), id, Str(r, "name"), Dec(r, "credits"), cat, OptStr(r, "listedTerm"), []));
            classes.TryAdd(id, new CourseClassification(cat, names[cat], true, null));
        }
        foreach (var e in v.GetProperty("electives").EnumerateArray())
            classes.TryAdd(Course(Str(e, "name"), Dec(e, "credits")),
                new CourseClassification(CreditCategories.DeptElective, names[CreditCategories.DeptElective], true, null));
        foreach (var e in v.GetProperty("collegeElectives").EnumerateArray())
            classes.TryAdd(Course(Str(e, "name"), Dec(e, "credits")),
                new CourseClassification(CreditCategories.DeptElective, names[CreditCategories.DeptElective], false, "管院共構選修是否列入本系選修，待系辦確認"));

        var thresholds = new List<ThresholdSnapshot>();
        var tid = 1;
        foreach (var t in v.GetProperty("thresholds").EnumerateArray())
            thresholds.Add(new ThresholdSnapshot(tid++, Str(t, "key"), Str(t, "name"), Enum.Parse<ThresholdKind>(Str(t, "kind")),
                OptDec(t, "targetValue"), OptStr(t, "unit"), Str(t, "criterion"), Str(t, "sourceBasis"), Confirmed(t), OptStr(t, "pendingReason")));

        set.Rules = new RuleSnapshot(true, Completeness.Full, credits, classes, required, thresholds);
        return set;
    }

    /// <summary>科目表內課程的 Id 與學分。</summary>
    public (int Id, decimal Credits) Course(string name) =>
        _courses.TryGetValue(name, out var c) ? c : throw new KeyNotFoundException($"{Year} 年度科目表沒有「{name}」");

    /// <summary>不在科目表內的課（他系、通識、體育…，學生自填）。</summary>
    public int External(string name, decimal credits)
    {
        if (!_external.TryGetValue((name, credits), out var id)) _external[(name, credits)] = id = 100000 + _external.Count;
        return id;
    }
}

/// <summary>組修課紀錄的小工具。</summary>
public sealed class Scn(ImRuleSet rules)
{
    private readonly List<EnrollmentSnapshot> _list = [];
    private int _id;

    public ImRuleSet Rules => rules;

    /// <summary>科目表內的課。</summary>
    public Scn Add(string name, string term, CourseStatus status = CourseStatus.Passed)
    {
        var (cid, credits) = rules.Course(name);
        _list.Add(new EnrollmentSnapshot(++_id, cid, name, credits, term, status, null));
        return this;
    }

    /// <summary>學生自填（不在科目表內）的課。</summary>
    public Scn Ext(string name, decimal credits, string term, DeclaredCategory? cat, CourseStatus status = CourseStatus.Passed)
    {
        _list.Add(new EnrollmentSnapshot(++_id, rules.External(name, credits), name, credits, term, status, cat));
        return this;
    }

    /// <summary>科目表內必修全部通過。</summary>
    public Scn PassAllRequired(string term)
    {
        foreach (var r in rules.Rules.RequiredCourses) Add(r.CourseName, term);
        return this;
    }

    public IReadOnlyList<EnrollmentSnapshot> Build() => _list;
}
