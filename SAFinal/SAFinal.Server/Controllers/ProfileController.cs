using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

public sealed record ProfileRequest(string? Name, string? Department, string? Program, string? StudyMode, string? Track, int? AdmissionYear);

[ApiController]
[Authorize]
[Route("api/profile")]
public class ProfileController(SAFinalContext db, AccountService accounts, UserManager<Student> userManager) : StudentControllerBase(userManager)
{
    /// <summary>FR-02：儲存系所、學制、修讀方式、分組與入學年度。年度可存 100～130 任何值，不支援的年度由適用判定處理。</summary>
    [HttpPut]
    public async Task<IActionResult> Put(ProfileRequest req, CancellationToken ct)
    {
        var student = await CurrentStudentAsync();
        var errors = new Dictionary<string, string>();

        var department = req.Department?.Trim();
        var program = string.IsNullOrWhiteSpace(req.Program) ? "學士班" : req.Program.Trim();
        var studyMode = string.IsNullOrWhiteSpace(req.StudyMode) ? null : req.StudyMode.Trim();
        var track = string.IsNullOrWhiteSpace(req.Track) ? null : req.Track.Trim();
        var name = string.IsNullOrWhiteSpace(req.Name) ? null : req.Name.Trim();

        if (req.AdmissionYear is not (>= 100 and <= 130)) errors["admissionYear"] = Msg.T("入學年度需為 100～130", "Admission year must be between 100 and 130");
        if (name is { Length: > 40 }) errors["name"] = Msg.T("姓名最多 40 字", "Name must be at most 40 characters");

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
            if (!programs.Contains(program)) errors["program"] = Msg.T("此系所沒有這個學制", "This department does not offer this program");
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
        if (errors.Count > 0) throw new ServiceException(400, Msg.T("資料有誤，請檢查標示的欄位", "Some fields are invalid. Please check the marked fields."), null, errors);

        student.Name = name;
        student.Department = department!;
        student.Program = program;
        student.StudyMode = studyMode;
        student.Track = track;
        student.AdmissionYear = req.AdmissionYear!.Value;
        var result = await Users.UpdateAsync(student);
        if (!result.Succeeded) throw new ServiceException(500, Msg.T("儲存失敗，請稍後再試", "Could not save. Please try again later."));
        return Ok(await accounts.BuildMeAsync(student));
    }
}
