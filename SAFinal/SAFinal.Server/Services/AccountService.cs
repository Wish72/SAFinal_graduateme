using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services;

public class AuthOptions
{
    public string EmailDomain { get; set; } = "cgu.edu.tw";
    public string ClientBaseUrl { get; set; } = "https://localhost:4567";
    /// <summary>是否要求學校信箱驗證（BR-09②）。目前沒有學校寄信服務，預設關閉：註冊後帳號立即啟用。</summary>
    public bool RequireEmailVerification { get; set; }
}

// devVerifyUrl 只在 Development 出現，Production 不輸出這個欄位
public sealed record RegisterResult(string StudentNo, string Email, string Department, int AdmissionYear, bool VerificationRequired,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DevVerifyUrl);
public sealed record ResendResult(string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DevVerifyUrl);
public sealed record MeDto(string StudentNo, string Email, string? Name, string Department, string Program, string? StudyMode,
    string? Track, int AdmissionYear, int? Grade, string DeptFromStudentNo, bool Transferred);
public sealed record ProfileRequest(string? Name, string? Department, string? Program, string? StudyMode, string? Track, int? AdmissionYear, int? Grade = null);
public sealed record RegisterInput(string? Name, string? StudentNo, string? Department, string? Program, int? AdmissionYear, int? Grade, string? Password);
/// <summary>註冊頁輸入學號後的預填資料（不透露學號是否已註冊）。</summary>
public sealed record StudentNoPreview(string StudentNo, string Email, string Department, string Program, int AdmissionYear);
public sealed record AdmissionOptions(int CurrentYear, int MinYear, int MaxYear, int MinGrade, int MaxGrade);
public sealed record AccountSummary(int EnrollmentCount, int ThresholdRecordCount);

/// <summary>註冊、驗證、登入檢查、基本資料、刪除帳號（FR-01、FR-02、FR-11、BR-08、BR-09）。不依賴 HttpContext；簽發 Cookie 由 Controller 負責。</summary>
public class AccountService(
    SAFinalContext db,
    UserManager<Student> users,
    IEmailSender mail,
    TimeProvider clock,
    IOptions<AuthOptions> authOptions,
    IHostEnvironment env,
    ILogger<AccountService> log)
{
    private static readonly TimeSpan VerifyWindow = TimeSpan.FromHours(24);

    private bool RequireVerification => authOptions.Value.RequireEmailVerification;

    public AdmissionOptions GetAdmissionOptions()
    {
        var current = AcademicYear.Current(clock);
        return new AdmissionOptions(current, AcademicYear.MinAdmissionYear, current, AcademicYear.MinGrade, AcademicYear.MaxGrade);
    }

    private static ServiceException InvalidStudentNo() =>
        ServiceException.Invalid(Msg.T("請輸入長庚大學部學號", "Please enter a valid CGU undergraduate student ID."), "studentNo");

    /// <summary>BR-08：格式與代碼表都過了才算大學部學號。</summary>
    private async Task<(ParsedStudentNo Parsed, StudentIdDeptCode Dept)> ParseStudentNoAsync(string? studentNo, CancellationToken ct)
    {
        var parsed = StudentNoParser.Parse(studentNo);
        var dept = parsed is null ? null : await db.StudentIdDeptCodes.FindAsync([parsed.DeptCode], ct);
        if (parsed is null || dept is null) throw InvalidStudentNo();
        return (parsed, dept);
    }

    private string EmailOf(string studentNo) => $"{studentNo}@{authOptions.Value.EmailDomain}";

    /// <summary>註冊頁依學號預填學系、入學年度與帳號（student-account「依學號預填」）。</summary>
    public async Task<StudentNoPreview> PreviewStudentNoAsync(string? studentNo, CancellationToken ct = default)
    {
        var (parsed, dept) = await ParseStudentNoAsync(studentNo, ct);
        return new StudentNoPreview(parsed.StudentNo, EmailOf(parsed.StudentNo), dept.Department, "學士班", parsed.AdmissionYear);
    }

    public async Task<RegisterResult> RegisterAsync(RegisterInput req, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string>();
        ParsedStudentNo? parsed = null;
        StudentIdDeptCode? deptCode = null;
        try { (parsed, deptCode) = await ParseStudentNoAsync(req.StudentNo, ct); }
        catch (ServiceException ex) { errors["studentNo"] = ex.Message; }
        if (string.IsNullOrEmpty(req.Password) || req.Password.Length < 8) errors["password"] = Msg.T("密碼至少 8 碼", "Password must be at least 8 characters.");

        var fields = await ValidateProfileFieldsAsync(req.Name, req.Department, req.Program, null, null, req.AdmissionYear, req.Grade, errors, ct);
        if (errors.Count > 0) throw new ServiceException(400, Msg.T("資料有誤，請檢查標示的欄位", "Some fields are invalid. Please check the marked fields."), null, errors);

        var now = clock.GetUtcNow();

        // BR-09③：舊的待驗證帳號逾期就先刪除，讓學號可以重新註冊
        var existing = await users.FindByNameAsync(parsed!.StudentNo);
        if (existing is not null)
        {
            var expired = !existing.EmailConfirmed && existing.VerificationDeadline is { } d && d <= now;
            if (!expired) throw new ServiceException(409, Msg.T("此學號已註冊", "This student ID is already registered."));
            await users.DeleteAsync(existing);
        }

        var verify = RequireVerification;
        var student = new Student
        {
            UserName = parsed.StudentNo,
            Email = EmailOf(parsed.StudentNo),
            EmailConfirmed = !verify,
            Name = fields.Name,
            Department = fields.Department,
            Program = fields.Program,
            AdmissionYear = fields.AdmissionYear,
            Grade = fields.Grade,
            DeptCode = deptCode!.Code,
            VerificationDeadline = verify ? now + VerifyWindow : null,
            CreatedAt = now,
        };

        try
        {
            var result = await users.CreateAsync(student, req.Password!);
            if (!result.Succeeded)
            {
                // BR-09①：重複學號；兩人同時註冊時輸的一方會走到這裡或下面的 DbUpdateException（T-06）
                if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
                    throw new ServiceException(409, Msg.T("此學號已註冊", "This student ID is already registered."));
                throw ServiceException.Invalid(Msg.T("密碼至少 8 碼", "Password must be at least 8 characters."), "password");
            }
        }
        catch (DbUpdateException)
        {
            throw new ServiceException(409, Msg.T("此學號已註冊", "This student ID is already registered."));
        }

        string? url = null;
        if (verify) url = await SendVerificationAsync(student, ct, deleteOnFailure: true);
        return new RegisterResult(student.UserName!, student.Email!, student.Department, student.AdmissionYear, verify,
            env.IsDevelopment() ? url : null);
    }

    /// <summary>學校信箱 → 學號：網域須等於設定（不分大小寫），本地部分須是合法學號格式；不合格回 null。</summary>
    private string? StudentNoFromEmail(string? email)
    {
        var e = email?.Trim();
        var at = e?.LastIndexOf('@') ?? -1;
        if (e is null || at <= 0) return null;
        if (!string.Equals(e[(at + 1)..], authOptions.Value.EmailDomain, StringComparison.OrdinalIgnoreCase)) return null;
        return StudentNoParser.Parse(e[..at])?.StudentNo;
    }

    /// <summary>重寄驗證信：不論帳號是否存在都回同樣內容，避免被用來探測學號。</summary>
    public async Task<ResendResult> ResendAsync(string? email, CancellationToken ct = default)
    {
        var msg = Msg.T("若此信箱已註冊且尚未驗證，驗證信已重新寄出", "If this email is registered and not yet verified, the verification email has been sent again.");
        var no = StudentNoFromEmail(email);
        var student = string.IsNullOrEmpty(no) ? null : await users.FindByNameAsync(no);
        var now = clock.GetUtcNow();
        if (!RequireVerification || student is null || student.EmailConfirmed || student.VerificationDeadline is not { } d || d <= now)
            return new ResendResult(msg, null);

        // 新權杖有效 24 小時，期限同步延長，兩者才一致
        student.VerificationDeadline = now + VerifyWindow;
        await users.UpdateAsync(student);
        var url = await SendVerificationAsync(student, ct, deleteOnFailure: false);
        return new ResendResult(msg, env.IsDevelopment() ? url : null);
    }

    public async Task VerifyAsync(string? userId, string? token)
    {
        var student = string.IsNullOrEmpty(userId) ? null : await users.FindByIdAsync(userId);
        // 帳號不存在、已驗證過（連結只能用一次）、逾期或權杖無效，一律回同一句（BR-09②）。
        // 逾期也看 VerificationDeadline：權杖本身用系統時鐘判斷，T-19 調 TimeProvider 時才會一致。
        if (student is null || student.EmailConfirmed || string.IsNullOrEmpty(token)
            || student.VerificationDeadline is not { } d || d <= clock.GetUtcNow())
            throw new ServiceException(400, Msg.T("連結已失效", "This link is no longer valid."));

        var result = await users.ConfirmEmailAsync(student, token);
        if (!result.Succeeded) throw new ServiceException(400, Msg.T("連結已失效", "This link is no longer valid."));

        student.VerificationDeadline = null;
        await users.UpdateAsync(student);
    }

    /// <summary>驗證帳密與信箱狀態。帳號不存在與密碼錯誤不區分（T-11）。</summary>
    public async Task<Student> AuthenticateAsync(string? email, string? password)
    {
        var no = StudentNoFromEmail(email);
        var student = no is null ? null : await users.FindByNameAsync(no);
        if (student is null || string.IsNullOrEmpty(password) || !await users.CheckPasswordAsync(student, password))
            throw new ServiceException(401, Msg.T("帳號或密碼錯誤", "Incorrect email or password."));
        // 要求驗證時：密碼正確但尚未驗證 → 403（FR-01）
        if (RequireVerification && !student.EmailConfirmed)
            throw new ServiceException(403, Msg.T("請先到學校信箱完成驗證", "Please verify your school email first."), "unverified");
        return student;
    }

    private sealed record ProfileFields(string? Name, string Department, string Program, string? StudyMode, string? Track, int AdmissionYear, int Grade);

    /// <summary>註冊與基本資料共用的欄位檢查：姓名、學系＋學制、修讀方式、分組、入學年度、年級。錯誤寫進 errors。</summary>
    private async Task<ProfileFields> ValidateProfileFieldsAsync(string? rawName, string? rawDept, string? rawProgram, string? rawMode, string? rawTrack,
        int? admissionYear, int? grade, Dictionary<string, string> errors, CancellationToken ct)
    {
        var department = rawDept?.Trim();
        var program = string.IsNullOrWhiteSpace(rawProgram) ? "學士班" : rawProgram.Trim();
        var studyMode = string.IsNullOrWhiteSpace(rawMode) ? null : rawMode.Trim();
        var track = string.IsNullOrWhiteSpace(rawTrack) ? null : rawTrack.Trim();
        var name = string.IsNullOrWhiteSpace(rawName) ? null : rawName.Trim();

        if (name is null) errors["name"] = Msg.T("請輸入姓名", "Please enter your name");
        else if (name.Length > 40) errors["name"] = Msg.T("姓名最多 40 字", "Name must be at most 40 characters");
        if (!AcademicYear.IsValidAdmissionYear(admissionYear, clock))
            errors["admissionYear"] = Msg.T($"入學年度需為 {AcademicYear.MinAdmissionYear}～{AcademicYear.Current(clock)}",
                $"Admission year must be between {AcademicYear.MinAdmissionYear} and {AcademicYear.Current(clock)}");
        if (!AcademicYear.IsValidGrade(grade)) errors["grade"] = Msg.T("請選擇目前年級", "Please select your current year of study");

        if (string.IsNullOrEmpty(department) || !await db.StudentIdDeptCodes.AnyAsync(c => c.Department == department, ct))
        {
            errors["department"] = Msg.T("請選擇系所", "Please select a department");
        }
        else
        {
            var vs = await db.CurriculumVersions.AsNoTracking().Where(v => v.Department == department)
                .Select(v => new { v.Program, v.StudyMode, v.Track }).ToListAsync(ct);
            var programs = vs.Select(v => v.Program).Distinct().ToList();
            if (programs.Count == 0) programs.Add("學士班");
            if (!programs.Contains(program)) errors["department"] = Msg.T("此系所沒有這個學制", "This department does not offer this program");
            else
            {
                var modes = vs.Where(v => v.Program == program && v.StudyMode != null).Select(v => v.StudyMode!).Distinct().ToList();
                if (modes.Count == 0) studyMode = null;                     // 該系沒有修讀方式：忽略
                else if (studyMode is not null && !modes.Contains(studyMode)) errors["studyMode"] = Msg.T("此系所沒有這個修讀方式", "This department does not offer this study mode");

                var tracks = vs.Where(v => v.Program == program && v.Track != null).Select(v => v.Track!).Distinct().ToList();
                if (tracks.Count == 0) track = null;
                else if (track is not null && !tracks.Contains(track)) errors["track"] = Msg.T("此系所沒有這個分組", "This department does not offer this track");
            }
        }
        return new ProfileFields(name, department ?? "", program, studyMode, track, admissionYear ?? 0, grade ?? 0);
    }

    /// <summary>FR-02、類別圖 Student.updateProfile(基本資料)：驗證姓名、學系＋學制、修讀方式、分組、入學年度與年級後儲存。
    /// 入學年度須在 107～目前學年度；不在該系支援範圍的年度照常保存，由適用判定處理。</summary>
    public async Task UpdateProfileAsync(Student student, ProfileRequest req, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string>();
        var f = await ValidateProfileFieldsAsync(req.Name, req.Department, req.Program, req.StudyMode, req.Track, req.AdmissionYear, req.Grade, errors, ct);
        if (errors.Count > 0) throw new ServiceException(400, Msg.T("資料有誤，請檢查標示的欄位", "Some fields are invalid. Please check the marked fields."), null, errors);

        student.Name = f.Name;
        student.Department = f.Department;
        student.Program = f.Program;
        student.StudyMode = f.StudyMode;
        student.Track = f.Track;
        student.AdmissionYear = f.AdmissionYear;
        student.Grade = f.Grade;
        var result = await users.UpdateAsync(student);
        if (!result.Succeeded) throw new ServiceException(500, Msg.T("儲存失敗，請稍後再試", "Could not save. Please try again later."));
    }

    public async Task<MeDto> BuildMeAsync(Student s)
    {
        var deptFromNo = await db.StudentIdDeptCodes.Where(c => c.Code == s.DeptCode)
            .Select(c => c.Department).FirstOrDefaultAsync() ?? s.Department;
        return new MeDto(s.UserName!, s.Email ?? EmailOf(s.UserName!), s.Name, s.Department, s.Program, s.StudyMode, s.Track, s.AdmissionYear,
            s.Grade, deptFromNo, s.Department != deptFromNo);
    }

    public async Task<AccountSummary> GetSummaryAsync(Student s) => new(
        await db.Enrollments.CountAsync(e => e.StudentId == s.Id),
        await db.CommonItemStates.CountAsync(r => r.StudentId == s.Id) + await db.GeneralEdRecords.CountAsync(r => r.StudentId == s.Id));

    /// <summary>FR-11、BR-09④：驗密碼後在同一交易刪除帳號與本人紀錄（資料庫串聯刪除）。</summary>
    public async Task DeleteAccountAsync(Student s, string? password, bool acknowledge)
    {
        if (!acknowledge) throw ServiceException.Invalid(Msg.T("請勾選「我了解無法復原」", "Please check \"I understand this cannot be undone\"."), "acknowledge");
        if (string.IsNullOrEmpty(password) || !await users.CheckPasswordAsync(s, password))
            throw new ServiceException(400, Msg.T("密碼錯誤", "Incorrect password."));

        await using var tx = await db.Database.BeginTransactionAsync();
        var result = await users.DeleteAsync(s);
        if (!result.Succeeded) throw new ServiceException(500, Msg.T("刪除帳號失敗，資料未變動", "Could not delete the account. No data was changed."));
        await tx.CommitAsync();
    }

    private async Task<string> SendVerificationAsync(Student student, CancellationToken ct, bool deleteOnFailure)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(student);
        var url = $"{authOptions.Value.ClientBaseUrl.TrimEnd('/')}/verify?userId={Uri.EscapeDataString(student.Id)}&token={Uri.EscapeDataString(token)}";
        var body = $"""
            您好，

            請在 24 小時內點選下列連結完成長庚大學畢業學分檢視系統的帳號驗證：
            {url}

            若您沒有註冊，請忽略此信。
            """;
        try
        {
            await mail.SendAsync(student.Email!, "【長庚大學畢業學分檢視系統】帳號驗證", body, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "驗證信寄送失敗：{StudentNo}", student.UserName);
            // 信沒寄出就不留下佔住學號的待驗證帳號
            if (deleteOnFailure) await users.DeleteAsync(student);
            throw new ServiceException(503, Msg.T("驗證信寄送失敗，請稍後再試", "Could not send the verification email. Please try again later."));
        }
        return url;
    }
}
