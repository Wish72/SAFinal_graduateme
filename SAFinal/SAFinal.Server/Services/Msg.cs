using System.Globalization;
using Microsoft.AspNetCore.Localization;

namespace SAFinal.Server.Services;

/// <summary>
/// 依請求語言取文字（ARCHITECTURE 第 1 節「語言」）。語言由 RequestLocalization 依 Accept-Language 設定到
/// CultureInfo.CurrentUICulture；沒指定或不支援的語言為 zh-TW。
/// 訊息就地寫成 Msg.T("中文", "English")；資料庫種子資料裡的中文文字用 Msg.Data 查英文對照。
/// 不翻譯：課程名稱、學生自填內容、教師姓名、驗證信、log，以及存進資料庫與比對用的值（學制、修讀方式、分組、系所中文名）。
/// </summary>
public static class Msg
{
    public static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-TW");
    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    /// <summary>RequestLocalization 的設定：只看 Accept-Language，支援 zh-TW 與 en，其餘（含沒指定）一律 zh-TW。</summary>
    public static RequestLocalizationOptions RequestLocalizationOptions() => new()
    {
        DefaultRequestCulture = new RequestCulture(Chinese),
        SupportedCultures = [Chinese, English],
        SupportedUICultures = [Chinese, English],
        ApplyCurrentCultureToResponseHeaders = false,
        RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()],
    };

    /// <summary>目前請求是否為英文。</summary>
    public static bool IsEn => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en";

    /// <summary>依語言取其一。內插字串請兩邊都寫：Msg.T($"…{x}…", $"…{x}…")。</summary>
    public static string T(string zh, string en) => IsEn ? en : zh;

    /// <summary>
    /// 資料庫種子資料裡的中文文字（類別名稱、門檻名稱／標準／依據、待確認原因、單位、備註、建議學期、領域）的英文對照。
    /// 中文模式原樣回傳；英文模式查 <see cref="DataLabelsEn"/>，查不到回原文（不自行翻譯）。課程名稱不在這張表內。
    /// </summary>
    public static string? Data(string? zh)
    {
        if (zh is null || !IsEn) return zh;
        return DataLabelsEn.Table.TryGetValue(zh.Trim(), out var en) ? en : zh;
    }

    /// <summary>非空字串版本，方便用在不可為 null 的欄位。</summary>
    public static string DataOrSame(string zh) => Data(zh)!;
}
