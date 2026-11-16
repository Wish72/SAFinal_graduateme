namespace SAFinal.Server.Services;

/// <summary>
/// 最新學期全校開課資料（Data/courses-latest.json）。
/// 檔案由 資料來源/課表/fetch_courses.py 從長庚公開課程查詢抓取產生；
/// 新學期開課資料公布後重跑腳本、重啟後端即可更新。
/// </summary>
public class CourseCatalog
{
    private readonly Lazy<string> _json;

    public CourseCatalog(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "courses-latest.json");
        _json = new Lazy<string>(() =>
        {
            if (!File.Exists(path))
                throw new FileNotFoundException(
                    "找不到開課資料，請先執行 資料來源/課表/fetch_courses.py", path);
            return File.ReadAllText(path);
        });
    }

    /// <summary>原樣回傳 JSON 字串（不反序列化，前端直接使用）。</summary>
    public string Json => _json.Value;
}
