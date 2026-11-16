namespace SAFinal.Server.Services;

/// <summary>業務規則不通過時丟出；由 ApiExceptionFilter 轉成 HTTP 狀態碼與統一錯誤格式（ARCHITECTURE 第 1 節）。</summary>
public class ServiceException(int status, string message, string? code = null, Dictionary<string, string>? errors = null)
    : Exception(message)
{
    public int Status { get; } = status;
    public string? Code { get; } = code;
    public Dictionary<string, string>? Errors { get; } = errors;

    /// <summary>欄位驗證失敗（400），errors 的鍵是前端欄位名（camelCase）。</summary>
    public static ServiceException Invalid(string message, string field, string? fieldMessage = null) =>
        new(400, message, null, new Dictionary<string, string> { [field] = fieldMessage ?? message });

    public static ServiceException NotFound(string message = "找不到這筆紀錄") => new(404, message);

    /// <summary>QR-02：存在但不屬於登入者 → 403，且不得帶出任何內容。</summary>
    public static ServiceException Forbidden(string message = "無權限存取這筆紀錄") => new(403, message);
}
