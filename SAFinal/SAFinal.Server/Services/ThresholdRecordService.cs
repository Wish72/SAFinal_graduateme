using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Models;

namespace SAFinal.Server.Services;

public sealed record ThresholdRequirementDto(int Id, string Key, string Name, ThresholdKind Kind, decimal? TargetValue, string? Unit,
    string Criterion, string SourceBasis, bool RuleConfirmed, string? PendingReason);

public sealed record ThresholdRecordRequest(int? ThresholdRequirementId, decimal? Value, ThresholdRecordStatus? Status, DateOnly? OccurredOn, string? Note);

public sealed record ThresholdRecordDto(int Id, int ThresholdRequirementId, string RequirementName, ThresholdKind Kind, string? Unit,
    decimal? Value, ThresholdRecordStatus Status, DateOnly OccurredOn, string? Note, DateTimeOffset UpdatedAt);

/// <summary>門檻項目查詢與學生門檻紀錄 CRUD（FR-07、QR-02、T-09）。</summary>
public class ThresholdRecordService(SAFinalContext db, CurriculumResolver resolver, TimeProvider clock)
{
    private const decimal MaxValue = 99999.9m;

    /// <summary>學生目前適用版本的門檻項目；版本不適用（年度不支援等）時為空。</summary>
    public async Task<List<ThresholdRequirementDto>> GetRequirementsAsync(Student s, CancellationToken ct = default)
    {
        var versionId = (await resolver.ResolveAsync(s, ct)).CurriculumVersionId;
        if (versionId is null) return [];
        return (await db.ThresholdRequirements.AsNoTracking()
            .Where(t => t.CurriculumVersionId == versionId).OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new ThresholdRequirementDto(t.Id, t.Key, t.Name, t.Kind, t.TargetValue, t.Unit, t.Criterion,
                t.SourceBasis, t.RuleConfirmed, t.PendingReason))
            .ToListAsync(ct))
            .Select(LocalizeReq).ToList();
    }

    public async Task<List<ThresholdRecordDto>> ListAsync(Student s, CancellationToken ct = default) =>
        (await db.StudentThresholdRecords.AsNoTracking()
            .Where(r => r.StudentId == s.Id)
            .OrderByDescending(r => r.OccurredOn).ThenByDescending(r => r.Id)
            .Select(ToDto)
            .ToListAsync(ct)).Select(LocalizeRec).ToList();

    /// <summary>資料庫裡的中文名稱、標準、依據與單位，依請求語言換成英文（中文時原樣）。</summary>
    private static ThresholdRequirementDto LocalizeReq(ThresholdRequirementDto t) => t with
    {
        Name = Msg.DataOrSame(t.Name), Unit = Msg.Data(t.Unit), Criterion = Msg.DataOrSame(t.Criterion),
        SourceBasis = Msg.DataOrSame(t.SourceBasis), PendingReason = Msg.Data(t.PendingReason),
    };

    private static ThresholdRecordDto LocalizeRec(ThresholdRecordDto r) => r with
    {
        RequirementName = Msg.DataOrSame(r.RequirementName), Unit = Msg.Data(r.Unit),
    };

    public async Task<ThresholdRecordDto> CreateAsync(Student s, ThresholdRecordRequest req, CancellationToken ct = default)
    {
        Validate(req);
        await EnsureApplicableAsync(s, req.ThresholdRequirementId!.Value, ct);

        var record = new StudentThresholdRecord
        {
            StudentId = s.Id,
            ThresholdRequirementId = req.ThresholdRequirementId!.Value,
            Value = req.Value,
            Status = req.Status!.Value,
            OccurredOn = req.OccurredOn!.Value,
            Note = Clean(req.Note),
            UpdatedAt = clock.GetUtcNow(),
        };
        db.StudentThresholdRecords.Add(record);
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(record.Id, ct);
    }

    public async Task<ThresholdRecordDto> UpdateAsync(Student s, int id, ThresholdRecordRequest req, CancellationToken ct = default)
    {
        var record = await GetOwnedAsync(s, id, ct);
        Validate(req);
        // 只有換成別的門檻項目才需要檢查適用性；原本就有的紀錄（例如轉系前建立）仍可修改內容
        if (req.ThresholdRequirementId != record.ThresholdRequirementId)
            await EnsureApplicableAsync(s, req.ThresholdRequirementId!.Value, ct);

        record.ThresholdRequirementId = req.ThresholdRequirementId!.Value;
        record.Value = req.Value;
        record.Status = req.Status!.Value;
        record.OccurredOn = req.OccurredOn!.Value;
        record.Note = Clean(req.Note);
        record.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(record.Id, ct);
    }

    public async Task DeleteAsync(Student s, int id, CancellationToken ct = default)
    {
        var record = await GetOwnedAsync(s, id, ct);
        db.StudentThresholdRecords.Remove(record);
        await db.SaveChangesAsync(ct);
    }

    private async Task<StudentThresholdRecord> GetOwnedAsync(Student s, int id, CancellationToken ct)
    {
        var r = await db.StudentThresholdRecords.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ServiceException.NotFound();
        if (r.StudentId != s.Id) throw ServiceException.Forbidden();
        return r;
    }

    private static void Validate(ThresholdRecordRequest req)
    {
        // T-09：負數用專屬訊息
        if (req.Value is < 0)
            throw ServiceException.Invalid(Msg.T("時數需為 0 以上", "Hours must be 0 or more"), "value");

        var errors = new Dictionary<string, string>();
        if (req.ThresholdRequirementId is null) errors["thresholdRequirementId"] = Msg.T("請選擇門檻項目", "Please select a requirement");
        if (req.Status is null) errors["status"] = Msg.T("請選擇狀態", "Please select a status");
        if (req.OccurredOn is null) errors["occurredOn"] = Msg.T("請填寫日期", "Please enter a date");
        if (req.Value is { } v && (v > MaxValue || decimal.Round(v, 1) != v)) errors["value"] = Msg.T("數值最多一位小數，且不可超過 99999.9", "Value can have at most one decimal place and cannot exceed 99999.9");
        if (req.Note is { Length: > 200 }) errors["note"] = Msg.T("備註最多 200 字", "Note must be at most 200 characters");
        if (errors.Count > 0) throw new ServiceException(400, Msg.T("資料有誤，請檢查標示的欄位", "Some fields are invalid. Please check the marked fields."), null, errors);
    }

    /// <summary>門檻紀錄只能掛在學生目前適用版本的門檻項目上。</summary>
    private async Task EnsureApplicableAsync(Student s, int requirementId, CancellationToken ct)
    {
        var versionId = (await resolver.ResolveAsync(s, ct)).CurriculumVersionId;
        var ok = versionId is not null && await db.ThresholdRequirements
            .AnyAsync(t => t.Id == requirementId && t.CurriculumVersionId == versionId, ct);
        if (!ok) throw ServiceException.Invalid(Msg.T("此門檻項目不適用於你目前的系所與入學年度", "This requirement does not apply to your current department and admission year."), "thresholdRequirementId");
    }

    private async Task<ThresholdRecordDto> LoadDtoAsync(int id, CancellationToken ct) =>
        LocalizeRec(await db.StudentThresholdRecords.AsNoTracking().Where(r => r.Id == id).Select(ToDto).FirstAsync(ct));

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // 用運算式而不是方法，EF 才會把導覽屬性翻成 JOIN
    private static readonly System.Linq.Expressions.Expression<Func<StudentThresholdRecord, ThresholdRecordDto>> ToDto =
        r => new ThresholdRecordDto(r.Id, r.ThresholdRequirementId, r.ThresholdRequirement.Name, r.ThresholdRequirement.Kind,
            r.ThresholdRequirement.Unit, r.Value, r.Status, r.OccurredOn, r.Note, r.UpdatedAt);
}
