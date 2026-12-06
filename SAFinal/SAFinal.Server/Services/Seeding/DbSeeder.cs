using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Common;

namespace SAFinal.Server.Services.Seeding;

/// <summary>
/// 啟動時 Migrate 並匯入種子資料（ARCHITECTURE 第 2 節）。每一類「資料表為空才匯入」，可重複執行；
/// 每一類各自在一個交易內，失敗時只還原該類並記錄錯誤。
/// </summary>
public partial class DbSeeder(SAFinalContext db, IHostEnvironment env, IConfiguration config, ILogger<DbSeeder> log)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private string SeedDir => Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Seed:Directory"] ?? Path.Combine("Data", "Seed")));
    private CourseNameMap? _courseNames;
    private CourseNameMap CourseNames => _courseNames ??= CourseNameMap.Load(Path.Combine(SeedDir, "course-names-en.json"));
    private string CoursesFile => Path.Combine(env.ContentRootPath, "Data", "courses-latest.json");

    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().RunAsync();
    }

    public async Task RunAsync()
    {
        await db.Database.MigrateAsync();
        await SeedAsync();
    }

    /// <summary>匯入種子資料（不含 Migrate，測試用 InMemory 資料庫時直接呼叫）。可重複執行。</summary>
    public async Task SeedAsync()
    {
        await Step("學號系所代碼", () => db.StudentIdDeptCodes.AnyAsync(), SeedDeptCodesAsync);
        // 版本與對照每次啟動補建（冪等）：來源紀錄新增的年度會補進既有資料庫
        await Step("科目表版本與適用對照", () => Task.FromResult(false), SeedCurriculumAsync);
        // 課程依開課單位區分（BR-03）：先彙整各學院的共構課程，再把舊資料中跨開課單位共用的課拆開，之後的規則步驟都依開課單位建課
        try { await LoadCollegeCoursesAsync(); }
        catch (Exception ex) { log.LogError(ex, "彙整學院共構課程失敗，本次啟動學院共構課改依系所建立"); }
        await Step("拆分共用課程", () => Task.FromResult(false), SplitSharedCoursesAsync);
        // 科目表規則：Data/Seed 下每個 curriculum-*.json 一個步驟（依檔名排序）、每次啟動都執行；
        // 未核對版本依規則檔重匯、已核對版本不動，一系失敗不影響其他系
        foreach (var path in CurriculumRuleFile.FindAll(SeedDir))
            await Step("規則：" + PeekDepartment(path), () => Task.FromResult(false), () => SeedDepartmentRulesAsync(path));
        // 全校共同規則（common-rules.json）不進資料庫：每次啟動載入並驗證，格式錯誤時記錄錯誤（頁面第一次使用時才會失敗）
        await Step("全校共同規則", () => Task.FromResult(false), SeedCommonRulesAsync);
        // 英文課名：每次啟動都檢查（便宜），讓既有課程也補上；對照檔更新後重啟即可同步
        await Step("英文課名", () => Task.FromResult(false), SeedCourseNamesEnAsync);
        // 每次啟動補建缺少的條文（新增的法規會補進既有資料庫；已存在的條文不動、不重複）
        await Step("法規條文", () => Task.FromResult(false), SeedRegulationsAsync);
        await Step("開課班級", () => db.CourseSections.AnyAsync(), SeedCourseSectionsAsync);
    }

    private async Task Step(string name, Func<Task<bool>> alreadySeeded, Func<Task<string?>> seed)
    {
        try
        {
            if (await alreadySeeded()) { log.LogInformation("種子資料「{Name}」已存在，略過", name); return; }
            await using var tx = await db.Database.BeginTransactionAsync();
            var summary = await seed();
            if (summary is null) { await tx.RollbackAsync(); return; }
            await tx.CommitAsync();
            log.LogInformation("種子資料「{Name}」匯入完成：{Summary}", name, summary);
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            log.LogError(ex, "種子資料「{Name}」匯入失敗，已還原該類", name);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private async Task<T?> ReadAsync<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        await using var fs = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(fs, Json);
    }

    #region 學號系所代碼

    private sealed record DeptCodeFile([property: JsonPropertyName("代碼")] List<DeptCodeItem> Codes);
    private sealed record DeptCodeItem(
        [property: JsonPropertyName("代碼")] string Code,
        [property: JsonPropertyName("系所")] string Department,
        [property: JsonPropertyName("學院")] string College,
        [property: JsonPropertyName("備註")] string? Note);

    private async Task<string?> SeedDeptCodesAsync()
    {
        var path = Path.Combine(SeedDir, "student-id-dept-codes.json");
        var file = await ReadAsync<DeptCodeFile>(path);
        if (file is null) { log.LogWarning("找不到 {Path}，略過學號系所代碼", path); return null; }
        db.StudentIdDeptCodes.AddRange(file.Codes.Select(c => new StudentIdDeptCode
        {
            Code = c.Code, Department = c.Department, College = c.College, Note = c.Note,
        }));
        await db.SaveChangesAsync();
        return $"{file.Codes.Count} 筆";
    }

    #endregion

    #region 科目表版本與適用對照（BR-04、BR-05；規則見 ARCHITECTURE 2.1）

    private sealed class SourceRecord
    {
        [JsonPropertyName("admission_year_roc")] public int AdmissionYear { get; set; }
        [JsonPropertyName("variant")] public string? Variant { get; set; }
        [JsonPropertyName("college")] public string College { get; set; } = "";
        [JsonPropertyName("department")] public string Department { get; set; } = "";
        [JsonPropertyName("source_type")] public string? SourceType { get; set; }
        [JsonPropertyName("inherited_from_year")] public int? InheritedFromYear { get; set; }
        [JsonPropertyName("source_url")] public string? SourceUrl { get; set; }
        [JsonPropertyName("file_path")] public string? FilePath { get; set; }
        [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
        [JsonPropertyName("text_layer")] public string? TextLayer { get; set; }
    }

    private static readonly string[] StudyModes = ["單主修", "雙主修"];
    private static readonly string[] Tracks = ["化學工程組", "材料工程組"];
    private const string PostBachelor = "學士後";

    [GeneratedRegex(@"^(\d{3})\.(\d{1,2})\.(\d{1,2})")]
    private static partial Regex RevisionPattern();

    private async Task<string?> SeedCurriculumAsync()
    {
        var path = Path.Combine(SeedDir, "curriculum-sources.json");
        var records = await ReadAsync<List<SourceRecord>>(path);
        if (records is null) { log.LogWarning("找不到 {Path}，略過科目表版本", path); return null; }

        // 沒有 text_layer（來源紀錄為空值或空字串）＝系方未公告、沒有檔案 → 不建版本，改建沿用對照
        static bool HasFile(SourceRecord r) =>
            !string.IsNullOrEmpty(r.TextLayer) && !string.IsNullOrEmpty(r.SourceUrl) && r.SourceType != "沿用";

        // 冪等補建（design 決策 2）：版本以（系所、學制、修讀方式、分組、年度、版本標籤）為鍵，
        // 對照以（系所、學制、修讀方式、入學年度）為鍵；只新增缺少的，既有版本與對照不動
        var existing = await db.CurriculumVersions.ToListAsync();
        static (string, string, string?, string?, int, string?) VKey(CurriculumVersion v) =>
            (v.Department, v.Program, v.StudyMode, v.Track, v.DocumentYear, v.VersionLabel);
        var known = existing.Select(VKey).ToHashSet();
        var added = new List<CurriculumVersion>();
        foreach (var r in records.Where(HasFile))
        {
            var (dept, program) = r.Department.EndsWith("（學士後）", StringComparison.Ordinal) || r.Variant == PostBachelor
                ? (r.Department.Replace("（學士後）", ""), PostBachelor)
                : (r.Department, "學士班");
            var label = r.Variant is not null && !StudyModes.Contains(r.Variant) && !Tracks.Contains(r.Variant) && r.Variant != PostBachelor
                ? r.Variant : null;
            DateOnly? revised = null;
            if (label is not null && RevisionPattern().Match(label) is { Success: true } m)
                revised = new DateOnly(int.Parse(m.Groups[1].Value) + 1911, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));

            var version = new CurriculumVersion
            {
                Department = dept,
                College = r.College,
                Program = program,
                StudyMode = r.Variant is not null && StudyModes.Contains(r.Variant) ? r.Variant : null,
                Track = r.Variant is not null && Tracks.Contains(r.Variant) ? r.Variant : null,
                DocumentYear = r.AdmissionYear,
                VersionLabel = label,
                RevisedOn = revised,
                SourceFile = (r.FilePath ?? "").Replace('\\', '/'),
                SourceUrl = r.SourceUrl,
                FileHash = r.Sha256,
                Status = VersionStatus.Current,
                // BR-05②：新版本一律先視為 Full；匯入未核對規則時再依規則內容調整（SeedDepartmentRulesAsync）
                Completeness = Completeness.Full,
                // BR-05③：不是 ok 的文字層一律視為 OCR
                TextSource = r.TextLayer == "ok" ? TextSource.Native : TextSource.Ocr,
                RulesConfirmed = false,
            };
            if (known.Add(VKey(version))) added.Add(version);
        }

        // BR-05①：新增版本所屬的群組（同系所＋學制＋修讀方式＋分組＋年度）重新判定：修訂日最新的為 Current，其餘 Superseded
        var all = existing.Concat(added).ToList();
        var touched = added.Select(v => (v.Department, v.Program, v.StudyMode, v.Track, v.DocumentYear)).ToHashSet();
        var demoted = new HashSet<int>();
        foreach (var g in all.GroupBy(v => (v.Department, v.Program, v.StudyMode, v.Track, v.DocumentYear))
                     .Where(g => g.Count() > 1 && touched.Contains(g.Key)))
        {
            var newest = g.OrderByDescending(v => v.RevisedOn).First();
            foreach (var v in g)
            {
                var status = v == newest ? VersionStatus.Current : VersionStatus.Superseded;
                if (v.Id != 0 && v.Status != status && status == VersionStatus.Superseded) demoted.Add(v.Id);
                v.Status = status;
            }
        }
        db.CurriculumVersions.AddRange(added);
        await db.SaveChangesAsync();

        // 對照：只指向全系表（Track 為空）的 Current 版本；化材 114 分組表不建對照
        var current = all.Where(v => v.Track is null && v.Status == VersionStatus.Current)
            .GroupBy(v => (v.Department, v.Program, v.StudyMode, v.DocumentYear)).ToDictionary(g => g.Key, g => g.First());
        var existingAssignments = await db.CurriculumAssignments.ToListAsync();
        // 既有對照若指向剛被取代的版本，改指向新的現行版（其餘既有對照不動）
        foreach (var a in existingAssignments.Where(a => demoted.Contains(a.CurriculumVersionId)))
            if (current.TryGetValue((a.Department, a.Program, a.StudyMode, a.AdmissionYear), out var nv)) a.CurriculumVersion = nv;
        var knownAssignments = existingAssignments.Select(a => (a.Department, a.Program, a.StudyMode, a.AdmissionYear)).ToHashSet();
        var assignments = new List<CurriculumAssignment>();
        foreach (var r in records.Where(r => r.Variant is null || !Tracks.Contains(r.Variant)))
        {
            var program = r.Variant == PostBachelor ? PostBachelor : "學士班";
            var dept = r.Department.Replace("（學士後）", "");
            var mode = r.Variant is not null && StudyModes.Contains(r.Variant) ? r.Variant : null;
            if (knownAssignments.Contains((dept, program, mode, r.AdmissionYear))) continue;

            if (HasFile(r))
            {
                // 職能 114 有兩份：只有 Current 那份建對照（Superseded 不參與計算）
                if (!current.TryGetValue((dept, program, mode, r.AdmissionYear), out var v)) continue;
                assignments.Add(new CurriculumAssignment
                {
                    Department = dept, Program = program, StudyMode = mode, AdmissionYear = r.AdmissionYear,
                    Source = AssignmentSource.Official, CurriculumVersion = v,
                });
            }
            else
            {
                // 沿用：指向被沿用年度的現行全系版本（BR-04②）
                var from = r.InheritedFromYear ?? throw new InvalidOperationException($"{r.Department} {r.AdmissionYear} 沒有檔案也沒有沿用年度");
                var v = current[(dept, program, mode, from)];
                assignments.Add(new CurriculumAssignment
                {
                    Department = dept, Program = program, StudyMode = mode, AdmissionYear = r.AdmissionYear,
                    Source = AssignmentSource.CarriedOver, CarriedOverFromYear = from, CurriculumVersion = v,
                });
            }
            knownAssignments.Add((dept, program, mode, r.AdmissionYear));
        }
        db.CurriculumAssignments.AddRange(assignments);
        await db.SaveChangesAsync();

        return $"新增版本 {added.Count} 份（Superseded {added.Count(v => v.Status == VersionStatus.Superseded)}），" +
               $"新增對照 {assignments.Count} 筆（沿用 {assignments.Count(a => a.Source == AssignmentSource.CarriedOver)}）；資料庫現有版本 {all.Count} 份";
    }

    #endregion

    #region 科目表規則檔（curriculum-*.json；規則見 ARCHITECTURE 2.2）

    private const string CollegeElectivePending = "管院共構選修是否列入本系選修，待系辦確認";
    /// <summary>學院共構選修列入他系時，採計規則的領域（新增課程清單的分組名稱）。</summary>
    private const string CollegeSharedDomain = "工學院共構選修";

    /// <summary>讀出規則檔的系所名稱（步驟名稱用）；讀不出來時退回檔名，錯誤留給匯入步驟記錄。</summary>
    private static string PeekDepartment(string path)
    {
        try { return CurriculumRuleFile.Load(path).Department is { Length: > 0 } d ? d : Path.GetFileNameWithoutExtension(path); }
        catch { return Path.GetFileNameWithoutExtension(path); }
    }

    /// <summary>
    /// 匯入一份規則檔（design 決策 2）：每次啟動都執行。匯入前先做自洽檢查，任一版本有錯就丟例外（整批不匯入）。
    /// 版本已核對 → 不動；未核對 → 明確刪除現有規則後依規則檔重建。Course 以（開課單位, 課名, 學分）共用且不刪除，學生修課紀錄不受影響。
    /// </summary>
    private async Task<string?> SeedDepartmentRulesAsync(string path)
    {
        var file = CurriculumRuleFile.Load(path);
        var fileName = Path.GetFileName(path);

        // 自洽檢查：先檢查整個檔案，有任何錯誤就整批不匯入
        var checks = CurriculumRuleValidator.ValidateFile(file);
        foreach (var w in checks.SelectMany(c => c.Result.Warnings)) log.LogWarning("{File}：{Warning}", fileName, w);
        var errors = checks.SelectMany(c => c.Result.Errors).ToList();
        if (errors.Count > 0)
            throw new InvalidOperationException($"{fileName} 自洽檢查失敗，{file.Department}整份規則不匯入：" + string.Join("；", errors));

        var versions = await db.CurriculumVersions
            .Where(v => v.Department == file.Department && v.Track == null && v.Status == VersionStatus.Current)
            .ToListAsync();
        // 課程依開課單位（design D2）：該系學院的學院共構課屬於學院、其他課屬於本系；快取只載入這兩個單位的課
        var college = await db.CurriculumVersions.Where(v => v.Department == file.Department && v.College != "").Select(v => v.College).FirstOrDefaultAsync();
        var courseCache = new Dictionary<(string, string, decimal), Course>();
        foreach (var c in await db.Courses.Where(c => c.Origin == CourseOrigin.Curriculum && (c.OfferingUnit == file.Department || (college != null && c.OfferingUnit == college))).ToListAsync())
            courseCache[(c.OfferingUnit!, c.Name, c.Credits)] = c;

        Course GetCourse(string name, decimal credits)
        {
            name = name.Trim();
            var unit = OfferingUnitFor(file.Department, college, name, credits);
            if (courseCache.TryGetValue((unit, name, credits), out var c)) return c;
            c = new Course { Name = name, NameEn = CourseNames.English(name), Credits = credits, Origin = CourseOrigin.Curriculum, OfferingUnit = unit };
            db.Courses.Add(c);
            courseCache[(unit, name, credits)] = c;
            return c;
        }

        int nReq = 0, nRequired = 0, nRules = 0, nSubst = 0, nVersions = 0, nSkipped = 0;
        foreach (var (jv, check) in file.Versions.Zip(checks.Select(c => c.Result)))
        {
            var version = versions.FirstOrDefault(v => v.Program == jv.EffectiveProgram && v.StudyMode == jv.StudyMode && v.DocumentYear == jv.DocumentYear);
            if (version is null)
            {
                log.LogWarning("{File} 的 {Year} 年度（{Program}、{Mode}）在資料庫找不到對應版本，略過", fileName, jv.DocumentYear, jv.EffectiveProgram, jv.StudyMode ?? "無修讀方式");
                continue;
            }
            // 已核對的版本不被規則檔覆寫
            if (version.RulesConfirmed) { nSkipped++; log.LogInformation("{Dept} {Year} 學年度已核對，規則不動", file.Department, jv.DocumentYear); continue; }

            // 未核對：明確刪除現有規則與子資料（不依賴 cascade），再重建
            var vid = version.Id;
            db.CourseSubstitutionRules.RemoveRange(db.CourseSubstitutionRules.Where(s => s.RequiredCourseRequirement.CurriculumVersionId == vid));
            db.CourseCreditRules.RemoveRange(db.CourseCreditRules.Where(r => r.CreditRequirement.CurriculumVersionId == vid));
            db.RequiredCourseRequirements.RemoveRange(db.RequiredCourseRequirements.Where(r => r.CurriculumVersionId == vid));
            db.CreditSubRequirements.RemoveRange(db.CreditSubRequirements.Where(s => s.CreditRequirement.CurriculumVersionId == vid));
            db.CreditRequirements.RemoveRange(db.CreditRequirements.Where(r => r.CurriculumVersionId == vid));
            await db.SaveChangesAsync();

            var reqs = new Dictionary<string, CreditRequirement>();
            var order = 0;
            foreach (var c in jv.CreditRequirements)
            {
                // consistencyException：原始文件數字對不起來的類別列為待確認
                var inconsistent = check.InconsistentCategories.Contains(c.Category) && c.RuleConfirmed;
                var req = new CreditRequirement
                {
                    CurriculumVersion = version, Category = c.Category, Name = c.Name, MinCredits = c.MinCredits,
                    InDeptMinCredits = c.InDeptMinCredits, OtherDeptCap = c.OtherDeptCap, Notes = c.Notes,
                    RuleConfirmed = c.RuleConfirmed && !inconsistent,
                    PendingReason = inconsistent ? jv.ConsistencyException : c.PendingReason,
                    SortOrder = order++,
                };
                var subOrder = 0;
                foreach (var sr in c.SubRequirements)
                    req.SubRequirements.Add(new CreditSubRequirement
                    {
                        Name = sr.EffectiveName, Domains = [.. sr.EffectiveDomains], Pick = sr.Pick,
                        MinCredits = sr.MinCredits, MinCourses = sr.MinCourses,
                        Caps = sr.Caps.Select(x => new SubRequirementCap { Domain = x.Domain, MaxCourses = x.MaxCourses }).ToList(),
                        SortOrder = subOrder++,
                    });
                reqs[c.Category] = req;
                db.CreditRequirements.Add(req);
                nReq++;
            }

            // 同一版本內同一課在同一類只建一筆規則（唯一索引：CreditRequirementId＋CourseId）
            var ruled = new HashSet<(string Category, Course Course)>();
            void AddRule(string category, Course course, string? domain, string? term, bool confirmed, string? pending,
                IReadOnlyList<string>? tags = null, bool countsAsOtherDept = false)
            {
                if (!reqs.TryGetValue(category, out var req))
                {
                    log.LogWarning("{Year} 年度沒有類別 {Category} 的學分要求，課程「{Course}」未建立採計規則", jv.DocumentYear, category, course.Name);
                    return;
                }
                if (!ruled.Add((category, course))) return;
                db.CourseCreditRules.Add(new CourseCreditRule
                {
                    CreditRequirement = req, Course = course, Domain = domain, ListedTerm = term,
                    RuleConfirmed = confirmed, PendingReason = pending,
                    Tags = tags is null ? [] : [.. tags], CountsAsOtherDept = countsAsOtherDept,
                });
                nRules++;
            }

            var requiredByCode = new Dictionary<string, RequiredCourseRequirement>();
            foreach (var r in jv.RequiredCourses)
            {
                var course = GetCourse(r.Name, r.Credits);
                var rr = new RequiredCourseRequirement
                {
                    CurriculumVersion = version, Code = r.Code, Course = course, Category = r.Category, ListedTerm = r.ListedTerm,
                };
                db.RequiredCourseRequirements.Add(rr);
                requiredByCode[r.Code] = rr;
                nRequired++;
                // 必修課也建立所屬類別的採計規則，讓它能被歸類（FR-05）
                AddRule(r.Category, course, null, r.ListedTerm, true, null);
            }
            // 同版本同名同學分的重複選修合併成一筆（PDF 上同一門課出現在兩個領域區塊時）：Domain 取第一筆，
            // 其餘筆的 domain 與所有 tags 併入 Tags（去重，排除與 Domain 相同者）；有任一筆未確認就視為未確認
            foreach (var g in jv.Electives.GroupBy(e => (Name: e.Name.Trim(), e.Credits)))
            {
                var first = g.First();
                var tags = g.SelectMany(e => new[] { e.Domain }.Concat(e.Tags))
                    .Where(t => !string.IsNullOrWhiteSpace(t) && t != first.Domain).Select(t => t!).Distinct().ToList();
                var unconfirmed = g.FirstOrDefault(e => !e.RuleConfirmed);
                AddRule(CreditCategories.DeptElective, GetCourse(first.Name, first.Credits), first.Domain, first.ListedTerm,
                    unconfirmed is null, unconfirmed?.PendingReason, tags);
            }
            // 學院共構選修：pending（預設，管院）＝列入系選修的待確認（BR-03②）；
            // otherDept（工學院寫明列入他系）＝已確認的系選修採計規則，以他系選修計算並與他系課程共用承認上限
            var collegeAsOtherDept = jv.CollegeElectivesCountAs == CollegeElectivesModes.OtherDept;
            foreach (var e in jv.CollegeElectives)
            {
                var course = GetCourse(e.Name, e.Credits);
                if (collegeAsOtherDept) AddRule(CreditCategories.DeptElective, course, CollegeSharedDomain, e.ListedTerm, true, null, countsAsOtherDept: true);
                else AddRule(CreditCategories.DeptElective, course, e.Domain, e.ListedTerm, false, CollegeElectivePending);
            }

            // 科目表本身寫明的替代規則（design 決策 3）。已確認：替代課視同必修，另建同類別採計規則；
            // 未確認：只建替代規則（待確認），不建必修類別的採計規則
            foreach (var s in jv.Substitutions)
            {
                var rr = requiredByCode[s.RequiredCode];   // 自洽檢查已確認存在
                var sub = GetCourse(s.Name, s.Credits);
                db.CourseSubstitutionRules.Add(new CourseSubstitutionRule
                {
                    RequiredCourseRequirement = rr, SubstituteCourse = sub, SourceBasis = s.Basis, RuleConfirmed = s.RuleConfirmed,
                });
                nSubst++;
                if (s.RuleConfirmed) AddRule(rr.Category, sub, null, rr.ListedTerm, true, null);
            }

            // BR-05③：已核對、核對者、核對日期三項齊全才算已核對
            if (jv.RulesConfirmed && !jv.IsFullyReviewed)
                log.LogWarning("{Dept} {Year} 學年度標為已核對但缺核對者或核對日期，維持未核對", file.Department, jv.DocumentYear);
            version.RulesConfirmed = jv.IsFullyReviewed;
            // 資料完整度依規則內容決定（design 決策 4）：有系選修要求 → Full，只有必修 → RequiredOnly（已核對版本不會走到這裡）
            version.Completeness = jv.CreditRequirements.Any(c => c.Category == CreditCategories.DeptElective) ? Completeness.Full : Completeness.RequiredOnly;
            nVersions++;
        }

        await db.SaveChangesAsync();
        return $"版本 {nVersions} 份（已核對略過 {nSkipped} 份）、學分要求 {nReq}、必修 {nRequired}、採計規則 {nRules}、替代規則 {nSubst}、課程 {courseCache.Count}";
    }

    #endregion

    #region 全校共同規則（common-rules.json）

    /// <summary>載入並檢查 common-rules.json：每組規則集都要有通識群組、課程清單與三種門檻；唯讀、可重複執行，不寫資料庫。</summary>
    private Task<string?> SeedCommonRulesAsync()
    {
        var path = Path.Combine(SeedDir, "common-rules.json");
        if (!File.Exists(path)) { log.LogWarning("找不到 {Path}，全校共同頁將無法使用", path); return Task.FromResult<string?>(null); }
        var file = CommonRulesProvider.LoadFile(path);
        foreach (var r in file.RuleSets)
        {
            if (r.GeneralEd.Groups.Count == 0 || r.GeneralEd.Catalog.Count == 0 || r.Thresholds.EnglishTest.Methods.Count == 0)
                throw new InvalidOperationException($"規則集 {r.Key} 內容不完整");
            var dup = r.GeneralEd.Catalog.GroupBy(c => c.Name).FirstOrDefault(g => g.Count() > 1);
            if (dup is not null) throw new InvalidOperationException($"規則集 {r.Key} 的課程清單有重複課名：{dup.Key}");
        }
        return Task.FromResult<string?>("規則集 " + string.Join("、", file.RuleSets.Select(r => $"{r.Key}（課程 {r.GeneralEd.Catalog.Count}）")));
    }

    #endregion

    #region 英文課名

    /// <summary>既有科目表課程補上英文課名：中文課名完全相符才填，對不到留空；已是最新值就不動，重跑不產生任何變更。</summary>
    private async Task<string?> SeedCourseNamesEnAsync()
    {
        if (CourseNames.Count == 0) { log.LogWarning("找不到或讀不到 {Dir}/course-names-en.json，略過英文課名", SeedDir); return null; }
        var courses = await db.Courses.Where(c => c.Origin == CourseOrigin.Curriculum).ToListAsync();
        var changed = CourseNames.Apply(courses);
        if (changed == 0) return null;
        await db.SaveChangesAsync();
        return $"{changed} 門課補上英文課名（科目表課程共 {courses.Count} 門，其餘對不到、保持空白）";
    }

    #endregion

    #region 法規條文

    private sealed class RegulationFile { public List<RegArticle> Articles { get; set; } = []; }

    private sealed class RegArticle
    {
        public string Id { get; set; } = "";
        public string Regulation { get; set; } = "";
        public string Code { get; set; } = "";
        public DateOnly Amended { get; set; }
        public string? Chapter { get; set; }
        public int Article { get; set; }
        public string? Title { get; set; }
        public string Cite { get; set; } = "";
        public List<string> Topics { get; set; } = [];
        public string Text { get; set; } = "";
    }

    private async Task<string?> SeedRegulationsAsync()
    {
        var path = Path.Combine(SeedDir, "regulations.json");
        var file = await ReadAsync<RegulationFile>(path);
        if (file is null) { log.LogWarning("找不到 {Path}，略過法規條文", path); return null; }

        var existing = (await db.RegulationArticles.Select(a => a.Id).ToListAsync()).ToHashSet();
        var missing = file.Articles.Where(a => !existing.Contains(a.Id)).ToList();
        if (missing.Count == 0) return null;

        var topicsJson = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        db.RegulationArticles.AddRange(missing.Select(a => new RegulationArticle
        {
            Id = a.Id, RegulationCode = a.Code, RegulationName = a.Regulation, AmendedOn = a.Amended, Chapter = a.Chapter,
            ArticleNo = a.Article, Title = a.Title, Cite = a.Cite, TopicsJson = JsonSerializer.Serialize(a.Topics, topicsJson), Text = a.Text,
        }));
        await db.SaveChangesAsync();
        return $"新增 {missing.Count} 條（檔案共 {file.Articles.Count} 條）";
    }

    #endregion

    #region 開課班級

    private sealed class CourseFile
    {
        public CourseTerm Term { get; set; } = new();
        public List<CourseItem> Courses { get; set; } = [];
    }
    private sealed class CourseTerm { public int Year { get; set; } public string Semester { get; set; } = ""; }
    private sealed class CourseItem
    {
        public string Id { get; set; } = "";
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Teacher { get; set; }
        public decimal Credits { get; set; }
        public int Year { get; set; }
        public string? Group { get; set; }
        public string? DeptId { get; set; }
        public string? Dept { get; set; }
        public string? Type { get; set; }
        public string? Lang { get; set; }
        public string? Note { get; set; }
        public int? Enrolled { get; set; }
        public int? Capacity { get; set; }
        public List<SlotItem> Slots { get; set; } = [];
    }
    private sealed class SlotItem
    {
        public int Day { get; set; }
        public int Start { get; set; }
        public int End { get; set; }
        public string StartTime { get; set; } = "";
        public string EndTime { get; set; } = "";
    }

    private async Task<string?> SeedCourseSectionsAsync()
    {
        var file = await ReadAsync<CourseFile>(CoursesFile);
        if (file is null) { log.LogWarning("找不到 {Path}，略過開課班級", CoursesFile); return null; }

        var term = $"{file.Term.Year}-{file.Term.Semester}";
        int sections = 0, meetings = 0;
        // 分批存檔，避免一次追蹤上萬筆
        foreach (var batch in file.Courses.Chunk(500))
        {
            db.CourseSections.AddRange(batch.Select(c => new CourseSection
            {
                Id = c.Id, Term = term, CourseCode = c.Code, Name = c.Name, Teacher = c.Teacher ?? "", Credits = c.Credits,
                Year = c.Year, ClassGroup = c.Group ?? "", DeptId = c.DeptId ?? "", Dept = c.Dept ?? "", Type = c.Type ?? "",
                Lang = c.Lang ?? "", Note = c.Note ?? "", Enrolled = c.Enrolled, Capacity = c.Capacity,
                Meetings = c.Slots.Select(s => new ClassMeeting
                {
                    Day = s.Day, StartPeriod = s.Start, EndPeriod = s.End, StartTime = s.StartTime, EndTime = s.EndTime,
                }).ToList(),
            }));
            await db.SaveChangesAsync();
            sections += batch.Length;
            meetings += batch.Sum(c => c.Slots.Count);
            db.ChangeTracker.Clear();
        }
        return $"班級 {sections}、上課時段 {meetings}";
    }

    #endregion
}
