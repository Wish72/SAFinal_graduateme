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
}

// devVerifyUrl 只在 Development 出現，Production 不輸出這個欄位
public sealed record RegisterResult(string StudentNo, string Email, string Department, int AdmissionYear,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DevVerifyUrl);
public sealed record ResendResult(string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DevVerifyUrl);
public sealed record MeDto(string StudentNo, string? Name, string Department, string Program, string? StudyMode,
    string? Track, int AdmissionYear, string DeptFromStudentNo, bool Transferred);
public sealed record AccountSummary(int EnrollmentCount, int ThresholdRecordCount);

/// <summary>註冊、驗證、登入檢查、刪除帳號（FR-01、FR-11、BR-08、BR-09）。不依賴 HttpContext；簽發 Cookie 由 Controller 負責。</summary>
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

    public async Task<RegisterResult> RegisterAsync(string? studentNo, string? password, CancellationToken ct = default)
    {
        // BR-08：格式與代碼表都過了才算大學部學號
        var parsed = StudentNoParser.Parse(studentNo);
        var dept = parsed is null ? null : await db.StudentIdDeptCodes.FindAsync([parsed.DeptCode], ct);
        if (parsed is null || dept is null)
            throw ServiceException.Invalid(Msg.T("請輸入長庚大學部學號", "Please enter a valid CGU undergraduate student ID."), "studentNo");
        if (string.IsNullOrEmpty(password) || password.Length < 8)
            throw ServiceException.Invalid(Msg.T("密碼至少 8 碼", "Password must be at least 8 characters."), "password");

        var now = clock.GetUtcNow();

        // BR-09③：舊的待驗證帳號逾期就先刪除，讓學號可以重新註冊
        var existing = await users.FindByNameAsync(parsed.StudentNo);
        if (existing is not null)
        {
            var expired = !existing.EmailConfirmed && existing.VerificationDeadline is { } d && d <= now;
            if (!expired) throw new ServiceException(409, Msg.T("此學號已註冊", "This student ID is already registered."));
            await users.DeleteAsync(existing);
        }

        var student = new Student
        {
            UserName = parsed.StudentNo,
            Email = $"{parsed.StudentNo}@{authOptions.Value.EmailDomain}",
            EmailConfirmed = false,
            Department = dept.Department,
            Program = "學士班",
            AdmissionYear = parsed.AdmissionYear,
            DeptCode = dept.Code,
            VerificationDeadline = now + VerifyWindow,
            CreatedAt = now,
        };

        try
        {
            var result = await users.CreateAsync(student, password);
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

        var url = await SendVerificationAsync(student, ct, deleteOnFailure: true);
        return new RegisterResult(student.UserName!, student.Email!, student.Department, student.AdmissionYear,
            env.IsDevelopment() ? url : null);
    }

    /// <summary>重寄驗證信：不論帳號是否存在都回同樣內容，避免被用來探測學號。</summary>
    public async Task<ResendResult> ResendAsync(string? studentNo, CancellationToken ct = default)
    {
        var msg = Msg.T("若此學號已註冊且尚未驗證，驗證信已重新寄出", "If this student ID is registered and not yet verified, the verification email has been sent again.");
        var no = studentNo?.Trim().ToUpperInvariant();
        var student = string.IsNullOrEmpty(no) ? null : await users.FindByNameAsync(no);
        var now = clock.GetUtcNow();
        if (student is null || student.EmailConfirmed || student.VerificationDeadline is not { } d || d <= now)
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
    public async Task<Student> AuthenticateAsync(string? studentNo, string? password)
    {
        var no = studentNo?.Trim().ToUpperInvariant();
        var student = string.IsNullOrEmpty(no) ? null : await users.FindByNameAsync(no);
        if (student is null || string.IsNullOrEmpty(password) || !await users.CheckPasswordAsync(student, password))
            throw new ServiceException(401, Msg.T("帳號或密碼錯誤", "Incorrect student ID or password."));
        // RequireConfirmedEmail 的效果：密碼正確但尚未驗證 → 403（FR-01）
        if (!student.EmailConfirmed)
            throw new ServiceException(403, Msg.T("請先到學校信箱完成驗證", "Please verify your school email first."), "unverified");
        return student;
    }

    public async Task<MeDto> BuildMeAsync(Student s)
    {
        var deptFromNo = await db.StudentIdDeptCodes.Where(c => c.Code == s.DeptCode)
            .Select(c => c.Department).FirstOrDefaultAsync() ?? s.Department;
        return new MeDto(s.UserName!, s.Name, s.Department, s.Program, s.StudyMode, s.Track, s.AdmissionYear,
            deptFromNo, s.Department != deptFromNo);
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
