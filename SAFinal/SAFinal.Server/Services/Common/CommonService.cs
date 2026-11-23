using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Progress;

namespace SAFinal.Server.Services.Common;

#region 請求與回應

/// <summary>PUT /api/common/items/{key}：Status 用於勾選式項目；Value 與 Detail 用於深耕、英檢。</summary>
public sealed record CommonItemRequest(CommonStatus? Status, decimal? Value, JsonElement? Detail);

/// <summary>POST /api/common/courses：CatalogKey 與（Group、Domain、Name、Credits）擇一。</summary>
public sealed record CommonCourseCreateRequest(string? CatalogKey, string? Group, string? Domain, string? Name, decimal? Credits, CommonStatus? Status);

/// <summary>PUT /api/common/courses/{id}：Domain 只有原本未指定領域的舊紀錄可以補。</summary>
public sealed record CommonCourseUpdateRequest(CommonStatus? Status, string? Domain);

public sealed record CommonItemDto(string Key, CommonStatus? Status, decimal? Value, JsonElement? Detail, DateTimeOffset UpdatedAt);

public sealed record CommonCourseDto(int Id, string Group, string? Domain, string? DomainEn, string? CatalogKey, string Name, decimal Credits,
    CommonStatus Status, bool NeedsDomain, DateTimeOffset UpdatedAt);

public sealed record CatalogEntryDto(string Key, string Group, string Domain, string? DomainEn, string Name, decimal Credits,
    bool Selectable, string? ExcludedReason, int? RecordId);

public sealed record RuleSourceDto(string Document, string? Version, string? Url, string RetrievedOn, string? Applies, string? ProvidedBy);

public sealed record RuleSetInfoDto(string Key, string Name, int? AdmissionYearFrom, int? AdmissionYearTo, RuleSourceDto Source);

public sealed record CommonStudentDto(string Department, string? College, int AdmissionYear);

public sealed record SemesterDto(string Key, string Name);

public sealed record PhysicalEdFormDto(int Required, string Basis, List<SemesterDto> Semesters);

public sealed record ShengengCategoryDto(string Key, string Name);

/// <summary>深耕學園的填寫樣式。Mode=hours 用 PublicAffairsMin 等欄位；Mode=score 用 MinScore、MaxScore、Categories。</summary>
public sealed record ShengengFormDto(string Mode, string ItemKey, RuleSourceDto Source,
    decimal? PublicAffairsMin, decimal? ServiceMin, decimal? ArtCap, decimal? HumanitiesCap, decimal? ArtTotalMin,
    decimal? MinScore, decimal? MaxScore, int? MinTimesEach, List<ShengengCategoryDto> Categories);

public sealed record EnglishPartDto(string Key, string Name, decimal Min, string Group);

public sealed record EnglishPartGroupDto(string Key, string Name, decimal Min);

/// <summary>Type：min_score（填分數，達 Min 為通過）／flag（勾選已及格）／peili（填四項分數）／review（須語文中心審核，系統不判定）。</summary>
public sealed record EnglishMethodDto(string Key, string Type, string Name, decimal? Min, string? Unit, string Article,
    List<EnglishPartDto> Parts, List<EnglishPartGroupDto> Groups);

public sealed record EnglishTestFormDto(RuleSourceDto Source, List<EnglishMethodDto> Methods);

public sealed record CommonResponse(
    RuleSetInfoDto RuleSet,
    CommonStudentDto Student,
    GeneralEdResult GeneralEd,
    List<CatalogEntryDto> Catalog,
    List<CommonCourseDto> Courses,
    List<CommonItemDto> Items,
    PhysicalEdFormDto PhysicalEd,
    ShengengFormDto Shengeng,
    EnglishTestFormDto EnglishTest,
    List<ThresholdProgress> Thresholds);

#endregion

/// <summary>
/// 全校共同頁（FR-03、FR-07；design D2、D3）：通識核心與多元的課程紀錄、體育／英文三門的勾選、深耕學園、英文門檻的狀態，
/// 以及一次回傳規則、課程清單與判定結果。所有存取都以登入者 Id 為條件（QR-02）。
/// </summary>
public class CommonService(SAFinalContext db, CommonRulesProvider provider, TimeProvider clock)
{
    private const decimal MaxNumber = 9999.9m;

    private static string InvalidMessage => Msg.T("資料有誤，請檢查標示的欄位", "Some fields are invalid. Please check the marked fields.");
    public static string DuplicateMessage => Msg.T("這門課已經登錄", "This course is already registered");
    public static string NegativeMessage => Msg.T("數值需為 0 以上", "Value must be 0 or more");
    public static string ScoreRangeMessage => Msg.T("分數需介於 0 到 100", "Score must be between 0 and 100");
    public static string DomainRequiredMessage => Msg.T("請選擇領域", "Please choose a domain");

    public RuleSet RulesFor(Student s) => provider.ForAdmissionYear(s.AdmissionYear);

    public static RuleVersionInfo ToVersionInfo(RuleSet r) =>
        new(r.Key, Msg.T(r.Name, r.NameEn ?? r.Name), Msg.T(r.Source.Document, r.Source.DocumentEn ?? r.Source.Document),
            r.Source.Version, r.Source.Url, r.Source.RetrievedOn, Msg.T(r.Source.Applies ?? "", r.Source.AppliesEn ?? r.Source.Applies ?? ""));

    /// <summary>學生所屬學院：依目前系所（可因轉系與學號系所不同）查學號系所代碼表；找不到為 null。</summary>
    public async Task<string?> CollegeOfAsync(Student s, CancellationToken ct = default) =>
        await db.StudentIdDeptCodes.AsNoTracking().Where(c => c.Department == s.Department).Select(c => c.College).FirstOrDefaultAsync(ct);

    /// <summary>載入學生的全校共同資料。passedCourseNames＝修課紀錄中已通過的課名（判定管院抵免用）。</summary>
    public async Task<CommonInput> LoadInputAsync(Student s, IEnumerable<string> passedCourseNames, CancellationToken ct = default)
    {
        var records = await db.GeneralEdRecords.AsNoTracking().Where(r => r.StudentId == s.Id)
            .Select(r => new GeRecordSnapshot(r.Id, r.Group, r.Domain, r.CatalogKey, r.Name, r.Credits, r.Status)).ToListAsync(ct);
        var items = await db.CommonItemStates.AsNoTracking().Where(i => i.StudentId == s.Id)
            .Select(i => new ItemSnapshot(i.Key, i.Status, i.Value, i.DetailJson)).ToListAsync(ct);
        return new CommonInput(records, items.ToDictionary(i => i.Key), await CollegeOfAsync(s, ct), passedCourseNames.ToHashSet());
    }

    private async Task<CommonInput> LoadInputAsync(Student s, CancellationToken ct)
    {
        var passed = await db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == s.Id && e.Status == CourseStatus.Passed).Select(e => e.Course.Name).ToListAsync(ct);
        return await LoadInputAsync(s, passed, ct);
    }

    #region GET /api/common

    public async Task<CommonResponse> GetAsync(Student s, CancellationToken ct = default)
    {
        var rules = RulesFor(s);
        var input = await LoadInputAsync(s, ct);
        var thresholds = ThresholdEvaluator.Evaluate(rules, input);
        var shengengDone = thresholds.Single(t => t.Key == ThresholdEvaluator.ShengengKey).State == JudgeStates.Done;
        var general = GeneralEdEvaluator.Evaluate(rules, input, shengengDone);

        var domainEn = rules.GeneralEd.Groups.SelectMany(g => g.Domains).GroupBy(d => d.Name).ToDictionary(g => g.Key, g => g.First().NameEn);

        var recordByName = input.Records.ToDictionary(r => r.Name, r => r.Id);
        var catalog = rules.GeneralEd.Catalog.Select(c =>
        {
            var reason = ExcludedReason(rules, c, s, input.College);
            return new CatalogEntryDto(c.Key, c.Group, c.Domain, domainEn.GetValueOrDefault(c.Domain), c.Name, c.Credits,
                reason is null, reason, recordByName.TryGetValue(c.Name, out var id) ? id : null);
        }).ToList();

        var stored = await db.GeneralEdRecords.AsNoTracking().Where(r => r.StudentId == s.Id)
            .OrderBy(r => r.Group).ThenBy(r => r.Domain).ThenBy(r => r.Name).ToListAsync(ct);
        var courses = stored.Select(r => new CommonCourseDto(r.Id, r.Group, r.Domain, domainEn.GetValueOrDefault(r.Domain ?? ""), r.CatalogKey, r.Name,
            r.Credits, r.Status, r.Domain is null, r.UpdatedAt)).ToList();

        var activeShengeng = rules.Thresholds.Shengeng.ItemKey;
        var items = await db.CommonItemStates.AsNoTracking().Where(i => i.StudentId == s.Id).OrderBy(i => i.Key).ToListAsync(ct);
        var itemDtos = items
            .Where(i => i.Key is not (CommonKeys.ShengengHours or CommonKeys.ShengengScore) || i.Key == activeShengeng)
            .Select(ToItemDto).ToList();

        return new CommonResponse(
            new RuleSetInfoDto(rules.Key, Msg.T(rules.Name, rules.NameEn ?? rules.Name), rules.AdmissionYearFrom, rules.AdmissionYearTo, ToSource(rules.Source)),
            new CommonStudentDto(s.Department, input.College, s.AdmissionYear),
            general, catalog, courses, itemDtos,
            ToPhysicalEdForm(rules.Thresholds.PhysicalEd), ToShengengForm(rules.Thresholds.Shengeng), ToEnglishForm(rules.Thresholds.EnglishTest),
            thresholds);
    }

    private static RuleSourceDto ToSource(RuleSource r) =>
        new(Msg.T(r.Document, r.DocumentEn ?? r.Document), r.Version, r.Url, r.RetrievedOn, Msg.T(r.Applies ?? "", r.AppliesEn ?? r.Applies ?? "") is { Length: > 0 } a ? a : null, r.ProvidedBy);

    private static PhysicalEdFormDto ToPhysicalEdForm(PhysicalEdRules r) =>
        new(r.Required, Msg.T(r.Basis, r.BasisEn ?? r.Basis), r.Semesters.Select(x => new SemesterDto(x.Key, x.DisplayName)).ToList());

    private static ShengengFormDto ToShengengForm(ShengengRules r) =>
        r.Mode == "hours"
            ? new(r.Mode, r.ItemKey, ToSource(r.Source), r.PublicAffairsMin, r.ServiceMin, r.ArtCap, r.HumanitiesCap, r.ArtTotalMin, null, null, null, [])
            : new(r.Mode, r.ItemKey, ToSource(r.Source), null, null, null, null, null, r.MinScore, r.MaxScore, r.MinTimesEach,
                r.Categories.Select(c => new ShengengCategoryDto(c.Key, c.DisplayName)).ToList());

    private static EnglishTestFormDto ToEnglishForm(EnglishTestRules r) =>
        new(ToSource(r.Source), r.Methods.Select(m => new EnglishMethodDto(m.Key, m.Type, m.DisplayName, m.Min,
            Msg.T(m.Unit ?? "", m.UnitEn ?? m.Unit ?? "") is { Length: > 0 } u ? u : null, m.Article,
            m.Parts.Select(p => new EnglishPartDto(p.Key, Msg.T(p.Name, p.NameEn ?? p.Name), p.Min, p.Group)).ToList(),
            m.Groups.Select(g => new EnglishPartGroupDto(g.Key, Msg.T(g.Name, g.NameEn ?? g.Name), g.Min)).ToList())).ToList());

    /// <summary>不能選的原因；可以選為 null。依系所、學院限制，以及管院抵免的人工智慧概論。</summary>
    private static string? ExcludedReason(RuleSet rules, CatalogCourse c, Student s, string? college)
    {
        if (c.ExcludedDepartments.Contains(s.Department)) return Msg.T("本系不得選修", "Not open to students of your department");
        if (college is not null && c.ExcludedColleges.Contains(college)) return Msg.T("本學院不得選修", "Not open to students of your college");
        var w = rules.GeneralEd.Waivers.FirstOrDefault(w => w.College == college && w.GrantsCourseName == c.Name && w.Domain == c.Domain);
        if (w is not null) return Msg.T($"已由必修「{w.ByCourseName}」抵免", $"Already credited through the required course \"{w.ByCourseName}\"");
        return null;
    }

    private static CommonItemDto ToItemDto(CommonItemState i) =>
        new(i.Key, i.Status, i.Value, string.IsNullOrWhiteSpace(i.DetailJson) ? null : JsonDocument.Parse(i.DetailJson).RootElement.Clone(), i.UpdatedAt);

    #endregion

    #region 項目狀態

    public async Task<CommonItemDto> PutItemAsync(Student s, string key, CommonItemRequest req, CancellationToken ct = default)
    {
        if (!CommonKeys.All.Contains(key)) throw ServiceException.NotFound(Msg.T("找不到這個項目", "Item not found."));
        var rules = RulesFor(s);

        CommonStatus? status = null;
        decimal? value = null;
        string? detailJson = null;
        var errors = new Dictionary<string, string>();

        if (key is CommonKeys.EnglishA or CommonKeys.EnglishB or CommonKeys.EnglishRw || CommonKeys.Pe.Contains(key))
        {
            if (req.Status is not (CommonStatus.Passed or CommonStatus.Waived))
                errors["status"] = Msg.T("請選擇已通過或已抵免", "Please choose Passed or Waived");
            status = req.Status;
        }
        else if (key == CommonKeys.ShengengHours)
        {
            var o = new Dictionary<string, object?>();
            foreach (var f in new[] { "publicAffairs", "service", "art", "humanities" })
                o[f] = NumberField(req.Detail, f, $"detail.{f}", errors) ?? 0m;
            detailJson = JsonSerializer.Serialize(o);
        }
        else if (key == CommonKeys.ShengengScore)
        {
            value = req.Value ?? 0m;
            var max = rules.Thresholds.Shengeng.Mode == "score" ? rules.Thresholds.Shengeng.MaxScore : 100m;
            if (value < 0) errors["value"] = NegativeMessage;
            else if (value > max || decimal.Round(value.Value, 1) != value) errors["value"] = ScoreRangeMessage;
            var o = new Dictionary<string, object?>();
            foreach (var f in new[] { "publicAffairs", "art", "humanities", "service" })
                o[f] = BoolField(req.Detail, f);
            detailJson = JsonSerializer.Serialize(o);
        }
        else // english_test
        {
            var methodKey = StringField(req.Detail, "method");
            var m = methodKey is null ? null : rules.Thresholds.EnglishTest.Methods.FirstOrDefault(x => x.Key == methodKey);
            if (m is null) errors["detail.method"] = Msg.T("請選擇通過方式", "Please choose a passing method");
            else
            {
                var o = new Dictionary<string, object?> { ["method"] = m.Key };
                switch (m.Type)
                {
                    case "min_score":
                        o["score"] = NumberField(req.Detail, "score", "detail.score", errors, required: true);
                        break;
                    case "flag":
                        o["passed"] = BoolField(req.Detail, "passed");
                        break;
                    case "peili":
                        foreach (var p in m.Parts) o[p.Key] = NumberField(req.Detail, p.Key, $"detail.{p.Key}", errors, required: true);
                        break;
                }
                detailJson = JsonSerializer.Serialize(o);
            }
        }

        if (errors.Count > 0)
        {
            // T-09：負數用專屬訊息當主訊息
            var negative = errors.Values.Any(v => v == NegativeMessage);
            throw new ServiceException(400, negative ? NegativeMessage : errors.Values.All(v => v == ScoreRangeMessage) ? ScoreRangeMessage : InvalidMessage, null, errors);
        }

        var row = await db.CommonItemStates.FirstOrDefaultAsync(i => i.StudentId == s.Id && i.Key == key, ct);
        if (row is null)
        {
            row = new CommonItemState { StudentId = s.Id, Key = key };
            db.CommonItemStates.Add(row);
        }
        row.Status = status;
        row.Value = value;
        row.DetailJson = detailJson;
        row.UpdatedAt = clock.GetUtcNow();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            // 同時送出兩次建立：另一個請求先寫入了，改成更新它
            db.ChangeTracker.Clear();
            row = await db.CommonItemStates.FirstAsync(i => i.StudentId == s.Id && i.Key == key, ct);
            row.Status = status; row.Value = value; row.DetailJson = detailJson; row.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
        return ToItemDto(row);
    }

    public async Task DeleteItemAsync(Student s, string key, CancellationToken ct = default)
    {
        if (!CommonKeys.All.Contains(key)) throw ServiceException.NotFound(Msg.T("找不到這個項目", "Item not found."));
        var row = await db.CommonItemStates.FirstOrDefaultAsync(i => i.StudentId == s.Id && i.Key == key, ct);
        if (row is null) return; // 沒有內容可清除：視為完成
        db.CommonItemStates.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    private static decimal? NumberField(JsonElement? detail, string name, string errorKey, Dictionary<string, string> errors, bool required = false)
    {
        if (detail is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null)
        {
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetDecimal(out var d))
            {
                errors[errorKey] = Msg.T("請填寫數字", "Please enter a number");
                return null;
            }
            if (d < 0) { errors[errorKey] = NegativeMessage; return null; }
            if (d > MaxNumber || decimal.Round(d, 1) != d)
            {
                errors[errorKey] = Msg.T("數值最多一位小數，且不可超過 9999.9", "Value can have at most one decimal place and cannot exceed 9999.9");
                return null;
            }
            return d;
        }
        if (required) errors[errorKey] = Msg.T("請填寫分數", "Please enter a score");
        return null;
    }

    private static bool BoolField(JsonElement? detail, string name) =>
        detail is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static string? StringField(JsonElement? detail, string name) =>
        detail is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    #endregion

    #region 通識課程（核心、多元）

    public async Task<CommonCourseDto> AddCourseAsync(Student s, CommonCourseCreateRequest req, CancellationToken ct = default)
    {
        var rules = RulesFor(s);
        var errors = new Dictionary<string, string>();
        if (req.Status is null) errors["status"] = Msg.T("請選擇狀態", "Please select a status");

        string group, name;
        string? domain, catalogKey = null;
        decimal credits;
        if (!string.IsNullOrWhiteSpace(req.CatalogKey))
        {
            var c = rules.GeneralEd.Catalog.FirstOrDefault(x => x.Key == req.CatalogKey);
            if (c is null) throw ServiceException.Invalid(Msg.T("清單中找不到這門課", "This course is not in the list."), "catalogKey");
            var reason = ExcludedReason(rules, c, s, await CollegeOfAsync(s, ct));
            if (reason is not null) throw ServiceException.Invalid(reason, "catalogKey");
            (group, domain, name, credits, catalogKey) = (c.Group, c.Domain, c.Name, c.Credits, c.Key);
        }
        else
        {
            group = req.Group ?? "";
            var g = group is "core" or "diverse" ? rules.FindGroup(group) : null;
            if (g is null) errors["group"] = Msg.T("請選擇核心或多元", "Please choose Core or Diverse");
            domain = req.Domain;
            if (g is not null && (string.IsNullOrWhiteSpace(domain) || !g.Domains.Any(d => d.Name == domain)))
                errors["domain"] = DomainRequiredMessage;
            name = req.Name?.Trim() ?? "";
            if (name.Length == 0) errors["name"] = Msg.T("請填寫課程名稱", "Please enter a course name");
            else if (name.Length > 80) errors["name"] = Msg.T("課程名稱最多 80 字", "Course name must be at most 80 characters");
            credits = req.Credits ?? 0;
            if (req.Credits is null) errors["credits"] = Msg.T("請填寫學分", "Please enter the credits");
            else if (credits <= 0 || credits > 30 || decimal.Round(credits, 1) != credits)
                errors["credits"] = Msg.T("學分需大於 0，最多一位小數", "Credits must be greater than 0, with at most one decimal place");
        }
        if (errors.Count > 0)
            throw new ServiceException(400, errors.Count == 1 && errors.ContainsKey("domain") ? DomainRequiredMessage : InvalidMessage, null, errors);

        if (await db.GeneralEdRecords.AnyAsync(r => r.StudentId == s.Id && r.Name == name, ct))
            throw new ServiceException(409, DuplicateMessage);

        var rec = new GeneralEdRecord
        {
            StudentId = s.Id, Group = group, Domain = domain, CatalogKey = catalogKey, Name = name, Credits = credits,
            Status = req.Status!.Value, UpdatedAt = clock.GetUtcNow(),
        };
        db.GeneralEdRecords.Add(rec);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ServiceException(409, DuplicateMessage); }
        return ToCourseDto(rules, rec);
    }

    public async Task<CommonCourseDto> UpdateCourseAsync(Student s, int id, CommonCourseUpdateRequest req, CancellationToken ct = default)
    {
        var rules = RulesFor(s);
        var rec = await GetOwnedAsync(s, id, ct);
        var errors = new Dictionary<string, string>();
        if (req.Status is null) errors["status"] = Msg.T("請選擇狀態", "Please select a status");

        if (!string.IsNullOrWhiteSpace(req.Domain) && req.Domain != rec.Domain)
        {
            var g = rules.FindGroup(rec.Group);
            if (rec.Domain is not null) errors["domain"] = Msg.T("已指定的領域不能修改", "The domain cannot be changed once set");
            else if (g is null || !g.Domains.Any(d => d.Name == req.Domain)) errors["domain"] = DomainRequiredMessage;
        }
        if (errors.Count > 0) throw new ServiceException(400, InvalidMessage, null, errors);

        rec.Status = req.Status!.Value;
        if (rec.Domain is null && !string.IsNullOrWhiteSpace(req.Domain)) rec.Domain = req.Domain;
        rec.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return ToCourseDto(rules, rec);
    }

    public async Task DeleteCourseAsync(Student s, int id, CancellationToken ct = default)
    {
        var rec = await GetOwnedAsync(s, id, ct);
        db.GeneralEdRecords.Remove(rec);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>QR-02：不存在 404；存在但不是登入者的 403，不回傳任何內容。</summary>
    private async Task<GeneralEdRecord> GetOwnedAsync(Student s, int id, CancellationToken ct)
    {
        var r = await db.GeneralEdRecords.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ServiceException.NotFound();
        if (r.StudentId != s.Id) throw ServiceException.Forbidden();
        return r;
    }

    private static CommonCourseDto ToCourseDto(RuleSet rules, GeneralEdRecord r)
    {
        var en = r.Domain is not null
            ? rules.GeneralEd.Groups.SelectMany(g => g.Domains).FirstOrDefault(d => d.Name == r.Domain)?.NameEn : null;
        return new CommonCourseDto(r.Id, r.Group, r.Domain, en, r.CatalogKey, r.Name, r.Credits, r.Status, r.Domain is null, r.UpdatedAt);
    }

    #endregion
}
