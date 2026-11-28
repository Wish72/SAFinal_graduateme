using System.Text.Json;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Chat;
using SAFinal.Server.Services.Progress;
using SAFinal.Server.Services.Seeding;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>
/// 依 Accept-Language 回傳文字（Msg）、資料對照表、英文課名對照、課業諮詢英文模式。
/// 專案沒有 WebApplicationFactory 整合測試基礎，所以用設定 CultureInfo.CurrentUICulture 的方式模擬 RequestLocalization
/// 的結果（TestCulture 會在結束後還原，且文化隨非同步流程保存，平行測試互不影響）。
/// </summary>
public class LocalizationTests
{
    private const string Ip = "10.0.1.1";

    #region Msg 與錯誤訊息

    [Fact]
    public void 沒有指定語言時預設是中文()
    {
        Assert.False(Msg.IsEn);
        Assert.Equal("中文", Msg.T("中文", "English"));
    }

    [Fact]
    public void Msg_T在英文文化回英文_離開後還原中文()
    {
        Assert.Equal("English", TestCulture.En(() => Msg.T("中文", "English")));
        Assert.Equal("中文", Msg.T("中文", "English"));
    }

    [Fact]
    public void 同一個ServiceException_英文回英文_未指定回中文()
    {
        Assert.Equal("找不到這筆紀錄", ServiceException.NotFound().Message);
        Assert.Equal("無權限存取這筆紀錄", ServiceException.Forbidden().Message);
        Assert.Equal("Record not found.", TestCulture.En(() => ServiceException.NotFound().Message));
        Assert.Equal("You do not have permission to access this record.", TestCulture.En(() => ServiceException.Forbidden().Message));
        // 明確給的訊息不被改寫
        Assert.Equal("自訂", ServiceException.NotFound("自訂").Message);
    }

    [Fact]
    public async Task 同一個驗證錯誤_英文回英文_未指定回中文()
    {
        var zh = await Assert.ThrowsAsync<ServiceException>(() => ChatFixtures.Service().AskAsync("", Ip));
        Assert.Equal("請輸入問題", zh.Message);
        Assert.Equal("請輸入問題", zh.Errors!["question"]);

        var en = await TestCulture.EnAsync(async () =>
            await Assert.ThrowsAsync<ServiceException>(() => ChatFixtures.Service().AskAsync("", Ip)));
        Assert.Equal("Please enter a question", en.Message);
        Assert.Equal("Please enter a question", en.Errors!["question"]);
        Assert.Equal(400, en.Status);
    }

    [Fact]
    public void 狀態碼與錯誤代碼不隨語言改變()
    {
        // 前端靠 status 與 code 判斷（例如 unverified），文字只是顯示用
        var zh = new ServiceException(403, Msg.T("請先到學校信箱完成驗證", "Please verify your school email first."), "unverified");
        var en = TestCulture.En(() => new ServiceException(403, Msg.T("請先到學校信箱完成驗證", "Please verify your school email first."), "unverified"));
        Assert.Equal(zh.Status, en.Status);
        Assert.Equal(zh.Code, en.Code);
        Assert.NotEqual(zh.Message, en.Message);
    }

    #endregion

    [Theory]
    [InlineData("en", "en")]
    [InlineData("en-US", "en")]
    [InlineData("en-GB,en;q=0.8", "en")]
    [InlineData("zh-TW", "zh-TW")]
    [InlineData("zh-TW,zh;q=0.9,en;q=0.8", "zh-TW")]
    [InlineData("en;q=0.5,zh-TW;q=0.9", "zh-TW")]
    [InlineData("zh-CN", "zh-TW")]      // 不支援的語言回中文
    [InlineData("fr-FR,fr;q=0.9", "zh-TW")]
    [InlineData("", "zh-TW")]           // 沒指定回中文
    public async Task RequestLocalization_只看AcceptLanguage_不支援或沒指定回中文(string header, string expected)
    {
        string? seen = null, seenCulture = null;
        var middleware = new Microsoft.AspNetCore.Localization.RequestLocalizationMiddleware(
            ctx => { seen = System.Globalization.CultureInfo.CurrentUICulture.Name; seenCulture = System.Globalization.CultureInfo.CurrentCulture.Name; return Task.CompletedTask; },
            Microsoft.Extensions.Options.Options.Create(Msg.RequestLocalizationOptions()),
            Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        if (header.Length > 0) http.Request.Headers.AcceptLanguage = header;
        // 查詢字串不應影響語言
        http.Request.QueryString = new Microsoft.AspNetCore.Http.QueryString("?culture=en&ui-culture=en");

        await middleware.Invoke(http);

        Assert.Equal(expected, seen);
        Assert.Equal(expected, seenCulture);
    }

    #region Msg.Data

    [Fact]
    public void Msg_Data_對得到回英文_對不到回原文_中文原樣()
    {
        Assert.Equal("系必修", Msg.Data("系必修"));
        Assert.Equal("Department required courses", TestCulture.En(() => Msg.Data("系必修")));
        Assert.Equal("Year 1, fall", TestCulture.En(() => Msg.Data("一上")));
        Assert.Equal("Year 2, summer", TestCulture.En(() => Msg.Data("二暑")));
        // 對不到：原文，不自行翻譯
        Assert.Equal("某個不在對照表的中文", TestCulture.En(() => Msg.Data("某個不在對照表的中文")));
        Assert.Null(TestCulture.En(() => Msg.Data(null)));
    }

    /// <summary>Data/Seed 下所有規則檔（curriculum-*.json，不含 curriculum-sources.json）。</summary>
    private static List<string> RuleFiles() =>
        CurriculumRuleFile.FindAll(Path.Combine(AppContext.BaseDirectory, "Data", "Seed"));

    [Fact]
    public void 所有curriculum規則檔的顯示文字都有英文對照_課名除外()
    {
        var files = RuleFiles();
        Assert.NotEmpty(files);
        var texts = new HashSet<string>();
        void Add(JsonElement e, string p)
        {
            if (e.TryGetProperty(p, out var x) && x.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(x.GetString()))
                texts.Add(x.GetString()!);
        }
        void AddList(JsonElement e, string p)
        {
            if (e.TryGetProperty(p, out var x) && x.ValueKind == JsonValueKind.Array)
                foreach (var t in x.EnumerateArray())
                    if (t.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(t.GetString())) texts.Add(t.GetString()!);
        }
        foreach (var path in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var v in doc.RootElement.GetProperty("versions").EnumerateArray())
            {
                // consistencyException 會成為類別的待確認原因，也是顯示給學生的文字
                Add(v, "consistencyException");
                foreach (var c in v.GetProperty("creditRequirements").EnumerateArray())
                {
                    Add(c, "name"); Add(c, "notes"); Add(c, "pendingReason");
                    // 選修限制條件的名稱、領域與計入上限的標記，會出現在條件明細與備註裡
                    if (c.TryGetProperty("subRequirements", out var srs))
                        foreach (var sr in srs.EnumerateArray())
                        {
                            Add(sr, "name"); Add(sr, "domain");
                            AddList(sr, "domains");
                            if (sr.TryGetProperty("caps", out var caps))
                                foreach (var cap in caps.EnumerateArray()) Add(cap, "domain");
                        }
                }
                foreach (var r in v.GetProperty("requiredCourses").EnumerateArray()) Add(r, "listedTerm");
                foreach (var key in new[] { "electives", "collegeElectives" })
                    foreach (var e in v.GetProperty(key).EnumerateArray()) { Add(e, "domain"); AddList(e, "tags"); Add(e, "listedTerm"); Add(e, "pendingReason"); }
                if (v.TryGetProperty("substitutions", out var subs))
                    foreach (var s in subs.EnumerateArray()) Add(s, "basis");
            }
        }
        // DbSeeder 寫死的待確認原因
        texts.Add("管院共構選修是否列入本系選修，待系辦確認");
        texts.Add("工學院共構選修");   // collegeElectivesCountAs＝otherDept 時採計規則的領域

        Assert.NotEmpty(texts);
        var missing = texts.Where(t => !DataLabelsEn.Table.ContainsKey(t.Trim())).ToList();
        Assert.True(missing.Count == 0, "缺英文對照：" + string.Join("｜", missing));
        // 每一筆英文都不是空的，也不含中文
        Assert.All(DataLabelsEn.Table, kv =>
        {
            Assert.False(string.IsNullOrWhiteSpace(kv.Value));
            Assert.DoesNotContain(kv.Value, c => c is >= '一' and <= '鿿' or '（' or '）');
        });
    }

    #endregion

    #region 學分進度：數字相同，文字依語言

    private static CreditProgress Scenario(out ImRuleSet set)
    {
        set = ImRuleSet.Load(113);
        var e = new Scn(set)
            .Add("資料結構", "113-1")
            .Add("電腦網路", "113-1", CourseStatus.Failed)
            .Add("資料庫管理", "113-1", CourseStatus.Unconfirmed)
            .Add("計算機概論", "113-1", CourseStatus.InProgress)
            .Add("資料結構", "113-2")                              // 重修：待確認
            .Ext("他系課甲", 3, "113-1", DeclaredCategory.OtherDept)
            .Ext("他系課乙", 3, "113-1", DeclaredCategory.OtherDept)
            .Ext("他系課丙", 3, "113-2", DeclaredCategory.OtherDept)
            .Ext("他系課丁", 3, "113-2", DeclaredCategory.OtherDept)
            .Ext("他系課戊", 3, "114-1", DeclaredCategory.OtherDept) // 超過上限
            .Ext("籃球", 0, "113-1", DeclaredCategory.PhysicalEd)
            .Ext("神祕課", 2, "113-1", null)
            .Build();
        return CreditProgressCalculator.Calculate(set.Rules, e);
    }

    /// <summary>只留數字與狀態，供中英文比對。</summary>
    private static string Numbers(CreditProgress r)
    {
        var parts = new List<string> { $"T:{r.Total.Required}/{r.Total.Confirmed}/{r.Total.Missing}/{r.Total.Pending}/{r.Total.InProgress}" };
        foreach (var c in r.Categories)
        {
            parts.Add($"{c.Key}:{c.State}:{c.Required}/{c.Confirmed}/{c.Missing}/{c.Pending}/{c.InProgress}:" +
                      $"{c.Counted.Count}/{c.NotCounted.Count}/{c.PendingItems.Count}:{c.Notes.Count}");
            parts.AddRange(c.Sub.Select(s => $"  {s.Key}:{s.State}:{s.Required}/{s.Confirmed}"));
            parts.AddRange(c.Counted.Concat(c.NotCounted).Concat(c.PendingItems).Select(i => $"  #{i.EnrollmentId}:{i.Credits}:{i.Term}"));
        }
        parts.AddRange(r.Uncategorized.NotCounted.Concat(r.Uncategorized.PendingItems).Select(i => $"U#{i.EnrollmentId}:{i.Credits}"));
        return string.Join("\n", parts);
    }

    [Fact]
    public void 英文文化下學分進度的數字與中文完全相同()
    {
        var zh = Scenario(out _);
        var en = TestCulture.En(() => Scenario(out _));
        Assert.Equal(Numbers(zh), Numbers(en));
        // 有東西可比：確實有不採計與待確認的項目
        Assert.Contains(zh.Categories, c => c.NotCounted.Count > 0);
        Assert.Contains(zh.Categories, c => c.PendingItems.Count > 0);
    }

    [Fact]
    public void 英文文化下類別名稱與原因是英文()
    {
        var en = TestCulture.En(() => Scenario(out _));
        var zh = Scenario(out _);

        Assert.Equal("Department required courses", en.Categories.Single(c => c.Key == CreditCategories.DeptRequired).Name);
        Assert.Equal("系必修", zh.Categories.Single(c => c.Key == CreditCategories.DeptRequired).Name);
        Assert.Equal("General education", en.Categories.Single(c => c.Key == CreditCategories.GeneralEd).Name);

        var items = en.Categories.SelectMany(c => c.NotCounted.Concat(c.PendingItems)).Concat(en.Uncategorized.NotCounted).Concat(en.Uncategorized.PendingItems).ToList();
        Assert.NotEmpty(items);
        Assert.Contains(items, i => i.Reason == "Not passed");
        Assert.Contains(items, i => i.Reason == "Course status not yet confirmed");
        Assert.Contains(items, i => i.Reason == "Exceeds the other-department credit cap");
        // 所有原因、備註、類別名稱、子項名稱都不含中文
        var texts = en.Categories.SelectMany(c => new[] { c.Name }.Concat(c.Notes).Concat(c.Sub.Select(s => s.Name)))
            .Concat(items.SelectMany(i => new[] { i.Reason, i.Note }.OfType<string>()));
        Assert.All(texts, t => Assert.DoesNotContain(t, c => c is >= '一' and <= '鿿'));

        // 資料庫來的備註（系選修的備註）也是英文
        var elective = en.Categories.Single(c => c.Key == CreditCategories.DeptElective);
        Assert.Contains(elective.Notes, n => n.StartsWith("At least"));
    }

    [Fact]
    public void 中文文化下進度文字與修改前一字不差()
    {
        var zh = Scenario(out _);
        Assert.Equal("未通過", CreditProgressCalculator.ReasonFailed);
        Assert.Equal("修課狀態尚未確認", CreditProgressCalculator.ReasonUnconfirmed);
        Assert.Equal("超過他系承認上限", CreditProgressCalculator.ReasonOverCap);
        Assert.Equal("系必修", zh.Categories.Single(c => c.Key == CreditCategories.DeptRequired).Name);
        Assert.Contains(zh.Categories.SelectMany(c => c.NotCounted), i => i.Reason == "未通過");
        Assert.Equal("本系選修至少", zh.Categories.Single(c => c.Key == CreditCategories.DeptElective).Sub.First().Name);
    }

    [Fact]
    public void 英文文化下必修清單與門檻判定是英文_狀態不變()
    {
        var set = ImRuleSet.Load(113);
        var enrollments = new Scn(set).Add("資料結構", "113-1").Build();

        var zhReq = RequiredCourseChecker.Check(set.Rules, enrollments);
        var enReq = TestCulture.En(() => RequiredCourseChecker.Check(set.Rules, enrollments));
        Assert.Equal(zhReq.Select(r => (r.Code, r.State)), enReq.Select(r => (r.Code, r.State)));
        Assert.Contains(enReq, r => r.ListedTerm == "Year 1, fall");
        // 課程名稱不翻譯：中文名維持原樣
        Assert.Equal(zhReq.Select(r => r.CourseName), enReq.Select(r => r.CourseName));

        var scn = new Scn(set);
        var zhTh = ThresholdEvaluator.Evaluate(scn.CommonRules, scn.CommonInput());
        var enTh = TestCulture.En(() => ThresholdEvaluator.Evaluate(scn.CommonRules, scn.CommonInput()));
        Assert.Equal(zhTh.Select(t => (t.Key, t.State, t.Shortfall)), enTh.Select(t => (t.Key, t.State, t.Shortfall)));
        Assert.All(enTh, t => Assert.DoesNotContain(t.Name, c => c is >= '一' and <= '鿿' or '（'));
    }

    #endregion

    #region 英文課名對照

    private static CourseNameMap Names() =>
        CourseNameMap.Load(Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "course-names-en.json"));

    [Fact]
    public void 英文課名_完全相符才有_對不到為空()
    {
        var map = new CourseNameMap(new Dictionary<string, string>
        {
            ["計算機概論"] = "  Introduction to Computers ",
            ["統計學(1)"] = "Statistics (I)",
            ["空白英文"] = "   ",
        });
        Assert.Equal("Introduction to Computers", map.English("計算機概論"));
        Assert.Equal("Introduction to Computers", map.English(" 計算機概論 "));
        Assert.Equal("Statistics (I)", map.English("統計學(1)"));
        Assert.Null(map.English("統計學(一)"));   // 不做模糊比對
        Assert.Null(map.English("統計學"));
        Assert.Null(map.English("空白英文"));
        Assert.Null(map.English("完全沒有的課"));
    }

    [Fact]
    public void 種子補英文課名_對得到有英文名_對不到為空_重跑不變_自填課不補()
    {
        var map = new CourseNameMap(new Dictionary<string, string> { ["計算機概論"] = "Introduction to Computers" });
        var courses = new List<Course>
        {
            new() { Id = 1, Name = "計算機概論", Credits = 3, Origin = CourseOrigin.Curriculum },
            new() { Id = 2, Name = "找不到英文的課", Credits = 3, Origin = CourseOrigin.Curriculum },
            new() { Id = 3, Name = "計算機概論", Credits = 3, Origin = CourseOrigin.SelfReported },
            new() { Id = 4, Name = "計算機概論", Credits = 2, Origin = CourseOrigin.Curriculum, NameEn = "舊的寫法" },
        };

        Assert.Equal(2, map.Apply(courses));                       // 第 1 與第 4 筆
        Assert.Equal("Introduction to Computers", courses[0].NameEn);
        Assert.Null(courses[1].NameEn);
        Assert.Null(courses[2].NameEn);
        Assert.Equal("Introduction to Computers", courses[3].NameEn);

        // 重跑：沒有任何變更，也不會多出課程
        Assert.Equal(0, map.Apply(courses));
        Assert.Equal(4, courses.Count);
    }

    [Fact]
    public void 真實對照檔_已知課名有英文_已知對不到的為空()
    {
        var map = Names();
        Assert.True(map.Count > 1000, "對照檔應涵蓋多個學期的課名");
        Assert.Equal("AI Language and the Industrial Applications", map.English("人工智慧語言與產業應用"));
        Assert.Equal("Introduction to Artificial Intelligence", map.English("人工智慧概論"));
        // 選課網頁寫成 (1)，科目表寫成 (一)：完全相符的原則下對不到
        Assert.Null(map.English("實用英文(一)：聽與說"));
        // 所有英文名都已去頭尾空白、沒有空值
        Assert.All(map.AllEnglishNames(), en => Assert.Equal(en.Trim(), en));
    }

    [Fact]
    public void 各規則檔科目表課程_英文課名對得到的比例()
    {
        var map = Names();
        var files = RuleFiles();
        Assert.NotEmpty(files);
        foreach (var path in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var names = new HashSet<string>();
            foreach (var v in doc.RootElement.GetProperty("versions").EnumerateArray())
            {
                foreach (var key in new[] { "requiredCourses", "electives", "collegeElectives", "substitutions" })
                    if (v.TryGetProperty(key, out var list))
                        foreach (var c in list.EnumerateArray())
                            names.Add(c.GetProperty("name").GetString()!.Trim());
            }

            var hit = names.Count(n => map.English(n) is not null);
            // 資管目前 82／89；下限放寬一點，避免日後重抓對照檔時因課名變動而失敗，但要能發現對照檔壞掉。
            // 醫技（55／77）例外：科目表把講課與實驗合寫成「普通化學(實驗)」等一格，選課網頁則是兩門課，
            // 須由核對者對照 PDF 拆開（見醫學院規則核對紀錄），在那之前下限設 65。
            var min = Path.GetFileName(path) == "curriculum-mt.json" ? 65 : 80;
            Assert.True(hit * 100 / names.Count >= min, $"{Path.GetFileName(path)} 只對到 {hit}／{names.Count} 門課的英文名");
        }
    }

    #endregion

    #region 課業諮詢英文模式

    [Fact]
    public async Task 英文_摘錄模式_中文條文加英文說明_出處與數字不變()
    {
        var zh = await ChatFixtures.Service().AskAsync("一般學生每學期最少要修幾學分？最多呢？", Ip);
        var en = await TestCulture.EnAsync(() => ChatFixtures.Service().AskAsync("What is the minimum and maximum number of credits per semester?", Ip));

        Assert.Equal(ChatKinds.Answer, en.Kind);
        Assert.Equal(ChatModes.Extract, en.Mode);
        Assert.StartsWith("Here are the regulation articles", en.Answer);
        Assert.Contains("十二學分", en.Answer);     // 摘錄仍是中文原文
        Assert.Contains("二十五學分", en.Answer);
        var ids = en.Citations.Select(c => c.ArticleId).ToList();
        Assert.Contains("0600090-13", ids);
        Assert.Contains("0600027-09", ids);
        Assert.Contains("長庚大學學則 第13條", en.Citations.Select(c => c.Cite));
        // 英文與中文提問檢索到同樣的核心條文
        Assert.Contains("0600090-13", zh.Citations.Select(c => c.ArticleId));
        Assert.Contains("official rules", en.Disclaimer);
        Assert.Contains("Chinese text", en.Disclaimer);
        Assert.Equal(3, en.Regulations.Count);
        Assert.Contains(en.Regulations, x => x.Name == "長庚大學學則");
    }

    [Fact]
    public async Task 英文_LLM模式_系統提示要求英文_條號驗證不變()
    {
        var ok = new FakeLlm(_ => "A full-time student takes at least 12 and at most 25 credits per semester （長庚大學學則 第13條）.");
        var r = await TestCulture.EnAsync(() => ChatFixtures.Service(ok).AskAsync("What is the maximum number of credits per semester?", Ip));
        Assert.Equal(ChatModes.Llm, r.Mode);
        Assert.Equal(ChatKinds.Answer, r.Kind);
        Assert.Contains("Answer in English", ok.LastSystem);
        Assert.Contains("長庚大學學則 第13條", ok.LastSystem);   // 出處保留中文法規名稱與條號
        Assert.Contains("official rules", r.Disclaimer);

        // 引用了檢索結果以外的條號 → 退回摘錄模式（與中文相同）
        var bad = new FakeLlm(_ => "You may take 40 credits （長庚大學學則 第99條）.");
        var r2 = await TestCulture.EnAsync(() => ChatFixtures.Service(bad).AskAsync("What is the maximum number of credits per semester?", Ip));
        Assert.Equal(ChatModes.Extract, r2.Mode);
        Assert.StartsWith("Here are the regulation articles", r2.Answer);
        Assert.NotEmpty(r2.Citations);

        // LLM 失敗（回 null）→ 摘錄模式
        var failing = new FakeLlm(_ => null);
        var r3 = await TestCulture.EnAsync(() => ChatFixtures.Service(failing).AskAsync("What is the maximum number of credits per semester?", Ip));
        Assert.Equal(ChatModes.Extract, r3.Mode);

        // 中文請求仍用中文提示詞
        var zhLlm = new FakeLlm(_ => "每學期最多 25 學分（長庚大學學則 第13條）。");
        await ChatFixtures.Service(zhLlm).AskAsync("每學期最多修幾學分？", Ip);
        Assert.Contains("使用繁體中文", zhLlm.LastSystem);
        Assert.DoesNotContain("Answer in English", zhLlm.LastSystem);
    }

    [Fact]
    public async Task 英文_LLM說條文沒寫_改成英文的查不到()
    {
        var llm = new FakeLlm(_ => "Not found in the provided regulations.");
        var r = await TestCulture.EnAsync(() => ChatFixtures.Service(llm).AskAsync("What is the maximum number of credits per semester?", Ip));
        Assert.Equal(ChatKinds.NotFound, r.Kind);
        Assert.StartsWith("No relevant regulation was found", r.Answer);
        Assert.Empty(r.Citations);
    }

    [Fact]
    public async Task 英文_查不到_與課業無關的問題回英文查不到_不呼叫LLM()
    {
        var llm = new FakeLlm(_ => "不會被呼叫");
        var r = await TestCulture.EnAsync(() => ChatFixtures.Service(llm).AskAsync("Will it rain tomorrow?", Ip));
        Assert.Equal(ChatKinds.NotFound, r.Kind);
        Assert.Contains("Registration Division", r.Answer);
        Assert.Contains("department office", r.Answer);
        Assert.Empty(r.Citations);
        Assert.Equal(0, llm.Calls);
        Assert.Contains("official rules", r.Disclaimer);

        // 同一題換成中文仍是中文的查不到
        var zh = await ChatFixtures.Service(llm).AskAsync("明天會下雨嗎", Ip);
        Assert.Contains("教務處註冊組或系辦", zh.Answer);
        Assert.Equal("僅供參考，正式規定以教務處公告為準", zh.Disclaimer);
    }

    [Theory]
    [InlineData("How many credits do I still lack to graduate?")]
    [InlineData("Do I have enough credits to graduate?")]
    [InlineData("What are my credits so far?")]
    [InlineData("Can I graduate this year?")]
    public async Task 英文_需要個人資料的問題導向進度頁(string q)
    {
        var llm = new FakeLlm(_ => "不會被呼叫");
        var r = await TestCulture.EnAsync(() => ChatFixtures.Service(llm).AskAsync(q, Ip));
        Assert.Equal(ChatKinds.Redirect, r.Kind);
        Assert.Equal("/progress", r.RedirectTo);
        Assert.StartsWith("This question needs your own course records", r.Answer);
        Assert.Equal(0, llm.Calls);
    }

    [Theory]
    [InlineData("How many credits do I need to take per semester?")]
    [InlineData("How do I apply for a leave of absence?")]
    public async Task 英文_規則型問題不被誤判成個人資料(string q) =>
        Assert.NotEqual(ChatKinds.Redirect, (await TestCulture.EnAsync(() => ChatFixtures.Service().AskAsync(q, Ip))).Kind);

    [Fact]
    public async Task 英文_限流訊息是英文_狀態碼與代碼不變()
    {
        var clock = new FakeTime(DateTimeOffset.Parse("2026-11-17T00:00:00Z"));
        var chat = ChatFixtures.Service(limiter: new ChatRateLimiter(clock), clock: clock);
        for (var i = 0; i < ChatRateLimiter.PerMinute; i++) await chat.AskAsync("每學期最少要修幾學分？", "10.0.9.9");

        var ex = await TestCulture.EnAsync(async () =>
            await Assert.ThrowsAsync<ServiceException>(() => chat.AskAsync("每學期最少要修幾學分？", "10.0.9.9")));
        Assert.Equal(429, ex.Status);
        Assert.Equal("rate_limited", ex.Code);
        Assert.Equal("Too many questions. Please try again later.", ex.Message);

        var zh = await Assert.ThrowsAsync<ServiceException>(() => chat.AskAsync("每學期最少要修幾學分？", "10.0.9.9"));
        Assert.Equal("發問太頻繁，請稍後再試", zh.Message);
    }

    [Theory]
    [InlineData("What happens if I withdraw from a course?", "停修")]
    [InlineData("Can I transfer credits from another school?", "抵免")]
    [InlineData("How do I take a leave of absence?", "休學")]
    [InlineData("What is the minimum number of credits per semester", "學分")]
    [InlineData("When can I retake a failed course?", "重修")]
    [InlineData("What are the graduation requirements?", "畢業")]
    [InlineData("What happens if I fail a required course?", "必修")]
    public void 英文關鍵詞展開成中文檢索詞(string q, string expected) =>
        Assert.Contains(expected, EnglishQuestion.ChineseKeywords(q));

    [Fact]
    public void 英文關鍵詞_沒有命中回空字串_純英文問題只用中文詞檢索()
    {
        Assert.Equal("", EnglishQuestion.ChineseKeywords("Will it rain tomorrow?"));
        Assert.Equal("Will it rain tomorrow?", EnglishQuestion.SearchQuery("Will it rain tomorrow?"));
        Assert.DoesNotContain("credits", EnglishQuestion.SearchQuery("minimum credits per semester"));
        Assert.Contains("學分", EnglishQuestion.SearchQuery("minimum credits per semester"));
        // 問題含中文字時保留原文
        Assert.StartsWith("學則 credits", EnglishQuestion.SearchQuery("學則 credits"));
    }

    #endregion
}
