using System.Globalization;
using System.Runtime.CompilerServices;
using SAFinal.Server.Services;

namespace SAFinal.Tests.Support;

/// <summary>
/// 測試的語言設定。後端沒有請求語言時預設中文（Program.cs 也這樣設）；測試要先把預設固定成 zh-TW，
/// 否則在英文作業系統上，所有比對中文訊息的既有測試都會變成英文。
/// 要測英文時用 <see cref="Run{T}"/>／<see cref="RunAsync{T}"/>：只在該次呼叫內改 CurrentUICulture，結束後還原，
/// CurrentUICulture 隨非同步流程（AsyncLocal）保存，平行執行的其他測試不受影響。
/// </summary>
public static class TestCulture
{
    [ModuleInitializer]
    public static void UseChineseByDefault()
    {
        CultureInfo.DefaultThreadCurrentUICulture = Msg.Chinese;
        CultureInfo.DefaultThreadCurrentCulture = Msg.Chinese;
    }

    public static T Run<T>(CultureInfo culture, Func<T> action)
    {
        var (oldUi, old) = (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        try { return action(); }
        finally { CultureInfo.CurrentUICulture = oldUi; CultureInfo.CurrentCulture = old; }
    }

    public static async Task<T> RunAsync<T>(CultureInfo culture, Func<Task<T>> action)
    {
        var (oldUi, old) = (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        try { return await action(); }
        finally { CultureInfo.CurrentUICulture = oldUi; CultureInfo.CurrentCulture = old; }
    }

    /// <summary>英文（Accept-Language: en）。</summary>
    public static T En<T>(Func<T> action) => Run(Msg.English, action);
    public static Task<T> EnAsync<T>(Func<Task<T>> action) => RunAsync(Msg.English, action);
}
