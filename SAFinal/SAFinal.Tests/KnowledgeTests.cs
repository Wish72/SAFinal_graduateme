using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SAFinal.Server.Models;
using SAFinal.Server.Services.Chat;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Seeding;
using SAFinal.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace SAFinal.Tests;

/// <summary>
/// expand-advising-chat-knowledge-sources 任務 1～2：0670002 條文、系所別名表、同義詞、知識段落與索引。
/// </summary>
public class KnowledgeTests(ITestOutputHelper output)
{
    private static string SeedDir => Path.Combine(AppContext.BaseDirectory, "Data", "Seed");

    // 全部段落只建一次（真實種子資料匯入 InMemory 資料庫，再經 KnowledgeIndexProvider 建立）
    private static readonly Lazy<(RealSeedRig Rig, KnowledgeIndex Index)> Shared = new(() =>
    {
        var rig = new RealSeedRig();
        var services = new ServiceCollection().AddSingleton(rig.Db).BuildServiceProvider();
        var provider = new KnowledgeIndexProvider(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<KnowledgeIndexProvider>.Instance, SeedDir);
        return (rig, provider.GetAsync().GetAwaiter().GetResult());
    });

    private static KnowledgeIndex Full => Shared.Value.Index;
    private static KnowledgeChunk Chunk(string cite) => Full.Chunks.Single(c => c.Cite == cite);

    #region 1.1 全校共同規則可載入

    [Fact]
    public void T1_1_commonRules可被後端載入_兩個規則集()
    {
        var f = CommonRulesProvider.LoadFile(Path.Combine(SeedDir, "common-rules.json"));
        Assert.Equal(["ge-112", "ge-114"], f.RuleSets.Select(r => r.Key));
    }

    #endregion

    #region 1.2 英文畢業門檻實施辦法 0670002

    private sealed record RegItem(string Id, string Code, string Regulation, string Amended, int Article, string? Title, string Cite, string Text);

    private static List<RegItem> RegItems()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(SeedDir, "regulations.json")));
        return doc.RootElement.GetProperty("articles").EnumerateArray().Select(a => new RegItem(
            a.GetProperty("id").GetString()!, a.GetProperty("code").GetString()!, a.GetProperty("regulation").GetString()!,
            a.GetProperty("amended").GetString()!, a.GetProperty("article").GetInt32(),
            a.GetProperty("title").GetString(), a.GetProperty("cite").GetString()!, a.GetProperty("text").GetString()!)).ToList();
    }

    [Fact]
    public void T1_2_regulationsJson_共98條_0670002有第一到八條與附表_修正日期2025_02_27()
    {
        var all = RegItems();
        Assert.Equal(98, all.Count);
        Assert.Equal(all.Count, all.Select(a => a.Id).Distinct().Count());
        var eng = all.Where(a => a.Code == "0670002").ToList();
        Assert.Equal(9, eng.Count);
        Assert.All(eng, a => Assert.Equal("2025-02-27", a.Amended));
        Assert.All(eng, a => Assert.Equal("長庚大學英文畢業門檻實施辦法", a.Regulation));
        Assert.Equal(Enumerable.Range(1, 8).Select(n => $"長庚大學英文畢業門檻實施辦法 第{n}條"), eng.Take(8).Select(a => a.Cite));
        Assert.Equal("長庚大學英文畢業門檻實施辦法 附表 067000201", eng[8].Cite);

        // 第二條九款，文字與 PDF 一致（PDF 抽出的文字見 資料來源/畢業門檻/英文畢業門檻實施辦法_文字擷取.txt）
        var art2 = eng[1].Text.Split('\n');
        Assert.Equal(10, art2.Length);
        Assert.Equal("本校大學部各院系學生通過下列任何一項英語檢測標準即達英文畢業門檻：", art2[0]);
        Assert.Equal("(一)全民英檢中高級初試及格。", art2[1]);
        Assert.Equal("(二)托福500分（含）以上。", art2[2]);
        Assert.Equal("(三)網路托福61分(含)以上。", art2[3]);
        Assert.Equal("(四)外語能力測驗(FLPT-English)平均成績65分（含）以上。", art2[4]);
        Assert.Equal("(五)IELTS 5級（含）以上。", art2[5]);
        Assert.Equal("(六)多益測驗(TOEIC) 600分（含）以上。", art2[6]);
        Assert.Equal("(七)劍橋領思英語檢測(Linguaskill)145分(含)以上。", art2[7]);
        Assert.Equal("(八)培力英檢聽讀測驗230分(單項不得低於100分)及說寫測驗610分(單項不得低於280分)。", art2[8]);
        Assert.Equal("(九)其他同等級之國際通用英檢能力測驗(須自備考試相關文件)。", art2[9]);

        // 附表：直接通過 550、四個階段
        var table = eng[8].Text;
        Assert.Contains("直接通過550分", table);
        Assert.Contains("第一階：420-459 +30", table);
        Assert.Contains("第四階：530-549 維持530-549", table);
        Assert.Contains("表號：067000201", table);
    }

    [Fact]
    public void T1_2_種子程式把新條文補進資料庫_重跑不重複()
    {
        var rig = new RealSeedRig();
        Assert.Equal(98, rig.Db.RegulationArticles.Count());
        Assert.Equal(9, rig.Db.RegulationArticles.Count(a => a.RegulationCode == "0670002"));

        // 模擬舊資料庫（只有原本 89 條）：重啟後要補上 9 條，已存在的不動、不重複
        rig.Db.RegulationArticles.RemoveRange(rig.Db.RegulationArticles.Where(a => a.RegulationCode == "0670002"));
        rig.Db.SaveChanges();
        Assert.Equal(89, rig.Db.RegulationArticles.Count());

        rig.Reseed();
        Assert.Equal(98, rig.Db.RegulationArticles.Count());
        rig.Reseed();
        Assert.Equal(98, rig.Db.RegulationArticles.Count());
        Assert.Equal(98, rig.Db.RegulationArticles.Select(a => a.Id).Distinct().Count());
    }

    #endregion

    #region 1.3 系所別名表

    private sealed record AliasEntry(string Department, string Program, string[] Aliases, string? NameEn);

    private static List<AliasEntry> Aliases()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(SeedDir, "dept-aliases.json")));
        return doc.RootElement.GetProperty("departments").EnumerateArray().Select(e => new AliasEntry(
            e.GetProperty("department").GetString()!, e.GetProperty("program").GetString()!,
            e.GetProperty("aliases").EnumerateArray().Select(a => a.GetString()!).ToArray(),
            e.TryGetProperty("nameEn", out var en) ? en.GetString() : null)).ToList();
    }

    [Fact]
    public void T1_3_別名表涵蓋每個科目表版本的系所與學制_共22個學系或學制()
    {
        var entries = Aliases();
        Assert.Equal(22, entries.Count);
        Assert.Equal(22, entries.Select(e => (e.Department, e.Program)).Distinct().Count());

        var rig = Shared.Value.Rig;
        var versions = rig.Db.CurriculumVersions.Where(v => v.CreditRequirements.Any()).Select(v => new { v.Department, v.Program }).Distinct().ToList();
        Assert.Equal(22, versions.Count);
        foreach (var v in versions)
        {
            var e = entries.SingleOrDefault(x => x.Department == v.Department && x.Program == v.Program);
            Assert.True(e is not null, $"別名表缺少 {v.Department}（{v.Program}）");
            Assert.NotEmpty(e!.Aliases);
        }
        // 全名以 curriculum-*.json 的 department 為準
        var fileDepts = CurriculumRuleFile.FindAll(SeedDir).Select(f => CurriculumRuleFile.Load(f).Department).ToHashSet();
        Assert.All(entries, e => Assert.Contains(e.Department, fileDepts));
        Assert.All(entries, e => Assert.False(string.IsNullOrWhiteSpace(e.NameEn)));
    }

    [Fact]
    public void T1_3_沒有一個別名對到兩個系所學制()
    {
        var entries = Aliases();
        // 別名（含不同系所的全名）只能屬於一個（系所，學制）；同一系所的全名可同時出現在它的學士班與學士後條目（護理學系）
        var owner = new Dictionary<string, (string Department, string Program)>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in entries)
        {
            Assert.Equal(e.Aliases.Length, e.Aliases.Distinct().Count());
            foreach (var alias in e.Aliases)
            {
                if (owner.TryGetValue(alias, out var o)) Assert.Fail($"別名「{alias}」同時對到 {o} 與 {(e.Department, e.Program)}");
                owner[alias] = (e.Department, e.Program);
                // 別名不得等於別的系所的全名
                Assert.DoesNotContain(entries, x => x.Department == alias && x.Department != e.Department);
            }
        }
    }

    [Theory]
    [InlineData("資管", "資訊管理學系")]
    [InlineData("資工", "資訊工程學系")]
    [InlineData("醫管", "醫務管理學系")]
    [InlineData("電機", "電機工程學系")]
    [InlineData("電子", "電子工程學系")]
    [InlineData("機械", "機械工程學系")]
    [InlineData("化材", "化工與材料工程學系")]
    [InlineData("醫工", "生物醫學工程學系")]
    [InlineData("工管", "工商管理學系")]
    [InlineData("工商", "工商管理學系")]
    [InlineData("工設", "工業設計學系")]
    [InlineData("數金", "數位金融科技學系")]
    [InlineData("醫放", "醫學影像暨放射科學系")]
    [InlineData("醫技", "醫學生物技術暨檢驗學系")]
    [InlineData("物治", "物理治療學系")]
    [InlineData("職治", "職能治療學系")]
    [InlineData("中醫系", "中醫學系")]
    [InlineData("學士後護理", "護理學系")]
    [InlineData("AI系", "人工智慧學系")]
    public void T1_3_常見簡稱對到正確系所(string alias, string department) =>
        Assert.Contains(Aliases(), e => e.Department == department && e.Aliases.Contains(alias));

    [Fact]
    public void T1_3_學士後護理是獨立的學制條目()
    {
        var post = Aliases().Single(e => e.Program == "學士後");
        Assert.Equal("護理學系", post.Department);
        Assert.Contains("學士後護理", post.Aliases);
        Assert.DoesNotContain("護理系", post.Aliases);
    }

    #endregion

    #region 1.4 同義詞與口語簡稱

    [Fact]
    public async Task T1_4_我被二一了怎麼辦_不呼叫LLM也能檢索到學則第28條()
    {
        var llm = new FakeLlm(_ => throw new InvalidOperationException("不得呼叫 LLM"), configured: false);
        var r = await ChatFixtures.Service(llm).AskAsync("我被二一了怎麼辦", "10.0.0.9");
        Assert.Equal(ChatKinds.Answer, r.Kind);
        Assert.Contains("0600090-28", r.Citations.Select(c => c.ArticleId));
        // 條文原文確實有「不及格科目之學分數達……二分之一……應令退學」
        var art = ChatFixtures.Index.Chunks.Single(c => c.Id == "0600090-28").Text;
        Assert.Contains("學分數達該學期修習學分總數之二分之一", art);
        Assert.Equal(0, llm.Calls);
    }

    [Theory]
    [InlineData("被當了會怎樣", "0600090-22")]
    [InlineData("擋修是什麼意思", "0600027-10")]
    [InlineData("停修申請要在什麼時候", "0600027-02")]
    [InlineData("加退選是第幾週", "0600027-02")]
    [InlineData("多益幾分可以通過英文畢業門檻？", "0670002-02")]
    [InlineData("TOEIC 要幾分才能畢業", "0670002-02")]
    [InlineData("托福幾分算通過英文門檻", "0670002-02")]
    [InlineData("校內英檢進步通過怎麼算", "0670002-T1")]
    public void T1_4_口語簡稱與外語名稱能檢索到對應條文(string question, string expectedId)
    {
        var r = ChatFixtures.Index.Search(question);
        Assert.True(r.Relevant, $"「{question}」檢索不到（最高分 {r.TopScore:F1}）");
        Assert.Contains(expectedId, r.Hits.Select(h => h.Chunk.Id));
    }

    #endregion

    #region 2.1 KnowledgeIndex 與 SearchMany

    [Fact]
    public void T2_1_SearchMany_同一段取最高分_原問題與改寫都參與()
    {
        var idx = ChatFixtures.Index;
        var original = "我被二一了怎麼辦";
        var rewritten = "學業成績不及格學分數 二分之一 退學";
        var a = idx.Search(original);
        var b = idx.Search(rewritten);
        var many = idx.SearchMany([original, rewritten]);

        Assert.True(many.Relevant);
        foreach (var h in many.Hits)
        {
            var sa = idx.Search(original, 98).Hits.FirstOrDefault(x => x.Chunk.Id == h.Chunk.Id)?.Score ?? 0;
            var sb = idx.Search(rewritten, 98).Hits.FirstOrDefault(x => x.Chunk.Id == h.Chunk.Id)?.Score ?? 0;
            // 同一段的分數是各組查詢分數的最大值
            Assert.True(Math.Abs(h.Score - Math.Max(sa, sb)) < 1e-9 || h.Score >= Math.Max(sa, sb) - 1e-9, $"{h.Chunk.Id}: {h.Score} vs {sa}/{sb}");
        }
        Assert.True(many.TopScore >= Math.Max(a.TopScore, b.TopScore) - 1e-9);
        // 只給一組查詢時等同 Search
        Assert.Equal(a.Hits.Select(h => (h.Chunk.Id, h.Score)), idx.SearchMany([original]).Hits.Select(h => (h.Chunk.Id, h.Score)));
        // 沒有查詢或全是空白
        Assert.False(idx.SearchMany([]).Relevant);
        Assert.False(idx.SearchMany([" ", ""]).Relevant);
    }

    [Fact]
    public void T2_1_SearchMany_filter限縮段落()
    {
        var idx = Full;
        var r = idx.SearchMany(["電機系選修共要修多少"], 8, c => c.Department == "電機工程學系");
        Assert.True(r.Relevant);
        Assert.All(r.Hits, h => Assert.Equal("電機工程學系", h.Chunk.Department));
    }

    [Fact]
    public void T2_1_法規檢視與只有法規的索引檢索結果相同()
    {
        var q = "一般學生每學期最少要修幾學分？最多呢？";
        var view = Full.RegulationView.Search(q);
        var only = ChatFixtures.Index.Search(q);
        Assert.Equal(only.Hits.Select(h => (h.Chunk.Id, h.Score)), view.Hits.Select(h => (h.Chunk.Id, h.Score)));
        Assert.Same(ChatFixtures.Index.RegulationView, ChatFixtures.Index);
        Assert.Equal(98, Full.RegulationView.Chunks.Count);
        Assert.Equal(4, Full.Regulations.Count);
    }

    #endregion

    #region 2.2 科目表段落

    [Fact]
    public void T2_2_資管114的系選修段落含43_31_12()
    {
        var c = Chunk("資訊管理學系 114 學年度入學科目表：系選修");
        Assert.Equal(KnowledgeSourceTypes.Curriculum, c.SourceType);
        Assert.Equal("資訊管理學系", c.Department);
        Assert.Contains("至少 43 學分", c.Text);
        Assert.Contains("本系選修至少 31 學分", c.Text);
        Assert.Contains("他系選修至多承認 12 學分", c.Text);
        Assert.Contains(114, c.AdmissionYears!);
        Assert.True(c.Confirmed);
        Assert.Equal("資訊管理學系 114 學年度入學科目表", c.SourceName);
    }

    [Fact]
    public void T2_2_每份科目表版本都有畢業學分_各類別_適用年度_有必修的有必修段落()
    {
        var versions = Shared.Value.Rig.Db.CurriculumVersions
            .Where(v => v.Status == VersionStatus.Current && v.Track == null && v.CreditRequirements.Any()).ToList();
        Assert.Equal(96, versions.Count);
        foreach (var v in versions)
        {
            var mode = string.Join("、", new[] { v.Program != "學士班" ? v.Program : null, v.StudyMode }.Where(s => !string.IsNullOrEmpty(s)));
            var prefix = $"{v.Department}{(mode.Length > 0 ? $"（{mode}）" : "")} {v.DocumentYear} 學年度入學科目表：";
            foreach (var section in new[] { "畢業學分", "系必修", "系選修", "必修", "適用年度" })
                Assert.True(Full.Chunks.Any(c => c.Cite == prefix + section), $"缺少段落 {prefix}{section}");
        }
    }

    [Fact]
    public void T2_2_工設115沿用114_適用年度段落註明沿用()
    {
        var c = Chunk("工業設計學系 114 學年度入學科目表：適用年度");
        Assert.Contains("115 學年度入學沿用 114 學年度科目表", c.Text);
        Assert.Contains(115, c.AdmissionYears!);
        Assert.Contains(114, c.AdmissionYears!);
    }

    [Fact]
    public void T2_2_ContentKey_電機112到115的系選修相同_資管113與114不同()
    {
        var ee = new[] { 112, 113, 114, 115 }.Select(y => Chunk($"電機工程學系 {y} 學年度入學科目表：系選修")).ToList();
        // 電機 115 沿用 114 時沒有獨立版本，其年度併入 114 的段落；只比較實際存在的版本
        Assert.Equal(1, ee.Select(c => c.ContentKey).Distinct().Count());
        Assert.Contains("44 學分", ee[0].Text);

        var im113 = Chunk("資訊管理學系 113 學年度入學科目表：系選修");
        var im114 = Chunk("資訊管理學系 114 學年度入學科目表：系選修");
        Assert.NotEqual(im113.ContentKey, im114.ContentKey);
        Assert.Contains("至少 39 學分", im113.Text);
        Assert.Contains("至少 43 學分", im114.Text);
    }

    [Fact]
    public void T2_2_規則待確認的段落開頭加註_段落標示全域唯一()
    {
        var bme = Chunk("生物醫學工程學系 114 學年度入學科目表：系選修");
        Assert.False(bme.Confirmed);
        Assert.StartsWith("〔規則待確認：", bme.Text);
        Assert.Contains("系統未檢核", bme.Text);
        Assert.NotNull(bme.PendingReason);

        var dupes = Full.Chunks.GroupBy(c => c.Cite).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(dupes);
        Assert.Equal(Full.Chunks.Count, Full.Chunks.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void T2_2_必修段落依類別分組_含學分與學期_課程替代段落()
    {
        var c = Chunk("資訊管理學系 114 學年度入學科目表：必修");
        Assert.Contains("管院共構必修（共 ", c.Text);
        Assert.Contains("系必修（共 ", c.Text);
        Assert.Contains("人工智慧語言與產業應用 3 學分（一上）", c.Text);

        var withSubst = Full.Chunks.Where(x => x.Section == "課程替代").ToList();
        Assert.NotEmpty(withSubst);
        Assert.All(withSubst, x => Assert.Contains("可由「", x.Text));
    }

    [Fact]
    public void T2_2_輸出總段落數()
    {
        var by = Full.Chunks.GroupBy(c => c.SourceType).ToDictionary(g => g.Key, g => g.Count());
        output.WriteLine($"總段落數 {Full.Chunks.Count}：法規 {by[KnowledgeSourceTypes.Regulation]}、科目表 {by[KnowledgeSourceTypes.Curriculum]}、全校共同規則 {by[KnowledgeSourceTypes.Common]}");
        foreach (var g in Full.Chunks.Where(c => c.SourceType == KnowledgeSourceTypes.Curriculum).GroupBy(c => c.Section).OrderByDescending(g => g.Count()).Take(10))
            output.WriteLine($"  科目表段落「{g.Key}」{g.Count()} 段");
        Assert.True(Full.Chunks.Count > 98);
        Assert.Equal(98, by[KnowledgeSourceTypes.Regulation]);
        Assert.Equal(13, by[KnowledgeSourceTypes.Common]); // 113 以前 6 段（英文、核心、多元＋深耕、體育、英文門檻）、114 起 7 段（多一個全人）
    }

    #endregion

    #region 2.3 全校共同規則段落

    [Fact]
    public void T2_3_深耕段落文字與commonRules數值一致()
    {
        var f = CommonRulesProvider.LoadFile(Path.Combine(SeedDir, "common-rules.json"));
        var old = Chunk("全校共同規則（113 學年度以前入學）：深耕學園");
        var s112 = f.RuleSets.Single(r => r.Key == "ge-112").Thresholds.Shengeng;
        Assert.Equal("hours", s112.Mode);
        Assert.Contains($"公共事務至少 {s112.PublicAffairsMin} 小時", old.Text);
        Assert.Contains($"服務學習至少 {s112.ServiceMin} 小時", old.Text);
        Assert.Contains($"合計至少 {s112.ArtTotalMin} 小時", old.Text);
        Assert.Contains($"藝術活動最多計 {s112.ArtCap} 小時", old.Text);
        Assert.Contains($"人文講座最多計 {s112.HumanitiesCap} 小時", old.Text);
        Assert.Null(old.YearFrom);
        Assert.Equal(113, old.YearTo);
        Assert.True(old.AppliesTo(112));
        Assert.False(old.AppliesTo(114));

        var neu = Chunk("全校共同規則（114 學年度起入學）：深耕學園");
        var s114 = f.RuleSets.Single(r => r.Key == "ge-114").Thresholds.Shengeng;
        Assert.Equal("score", s114.Mode);
        Assert.Contains($"總分至少 {s114.MinScore} 分", neu.Text);
        Assert.Contains($"都至少參加過 {s114.MinTimesEach} 次", neu.Text);
        foreach (var cat in s114.Categories) Assert.Contains(cat.Name, neu.Text);
        Assert.True(neu.AppliesTo(115));
        Assert.False(neu.AppliesTo(113));
        Assert.Equal(114, neu.YearFrom);
    }

    [Fact]
    public void T2_3_通識_體育_英文門檻段落_每個規則集各一組()
    {
        foreach (var range in new[] { "113 學年度以前入學", "114 學年度起入學" })
        {
            var prefix = $"全校共同規則（{range}）：";
            foreach (var section in new[] { "通識英文", "通識核心", "通識多元", "深耕學園", "體育", "英文畢業門檻通過方式" })
                Assert.Contains(Full.Chunks, c => c.Cite == prefix + section);
        }
        // 全人只有新制
        Assert.Contains(Full.Chunks, c => c.Cite == "全校共同規則（114 學年度起入學）：通識全人");
        Assert.DoesNotContain(Full.Chunks, c => c.Cite == "全校共同規則（113 學年度以前入學）：通識全人");

        var core112 = Chunk("全校共同規則（113 學年度以前入學）：通識核心");
        Assert.Contains("至少 12 學分", core112.Text);
        var core114 = Chunk("全校共同規則（114 學年度起入學）：通識核心");
        Assert.Contains("至少 9 學分", core114.Text);
        Assert.Contains("每個領域至少修 1 門", core114.Text);

        var eng = Chunk("全校共同規則（114 學年度起入學）：英文畢業門檻通過方式");
        Assert.Contains("多益", eng.Text);
        Assert.Contains("600 分以上", eng.Text);
        Assert.Contains("英文畢業門檻實施辦法", eng.SourceName);
        Assert.Equal(new DateOnly(2025, 2, 27), eng.SourceDate);
    }

    #endregion

    #region 2.4 KnowledgeIndexProvider

    private sealed class ThrowingScopeFactory : IServiceScopeFactory
    {
        public int Calls { get; private set; }
        public IServiceScope CreateScope() { Calls++; throw new InvalidOperationException("資料庫無法使用（測試）"); }
    }

    private sealed class CountingScopeFactory(IServiceScopeFactory inner) : IServiceScopeFactory
    {
        public int Calls { get; private set; }
        public IServiceScope CreateScope() { Calls++; return inner.CreateScope(); }
    }

    [Fact]
    public async Task T2_4_資料庫丟例外時退回JSON_仍可檢索法規_且科目表與全校共同規則也退回規則檔()
    {
        var factory = new ThrowingScopeFactory();
        var provider = new KnowledgeIndexProvider(factory, NullLogger<KnowledgeIndexProvider>.Instance, SeedDir);
        var idx = await provider.GetAsync();

        Assert.Equal(98, idx.RegulationView.Chunks.Count);
        var r = idx.RegulationView.Search("一般學生每學期最少要修幾學分？最多呢？");
        Assert.True(r.Relevant);
        Assert.Contains("0600090-13", r.Hits.Select(h => h.Chunk.Id));
        Assert.Contains(idx.Chunks, c => c.SourceType == KnowledgeSourceTypes.Curriculum);
        Assert.Contains(idx.Chunks, c => c.SourceType == KnowledgeSourceTypes.Common);
        // 規則檔沒有適用對照：段落只列文件年度
        var im = idx.Chunks.Single(c => c.Cite == "資訊管理學系 114 學年度入學科目表：系選修");
        Assert.Equal([114], im.AdmissionYears);
        Assert.Contains("至少 43 學分", im.Text);

        // 成功建立後快取，不再碰資料庫
        Assert.Same(idx, await provider.GetAsync());
        Assert.Equal(1, factory.Calls);
    }

    [Fact]
    public async Task T2_4_全部規則檔與資料庫都讀不到時_至少回傳法規段落_失敗不快取()
    {
        // 規則檔目錄不存在 → 退路也失敗 → 例外往外丟、不快取，下次再試
        var factory = new ThrowingScopeFactory();
        var provider = new KnowledgeIndexProvider(factory, NullLogger<KnowledgeIndexProvider>.Instance, Path.Combine(Path.GetTempPath(), "no-such-seed-dir"));
        await Assert.ThrowsAnyAsync<Exception>(() => provider.GetAsync());
        await Assert.ThrowsAnyAsync<Exception>(() => provider.GetAsync());
        Assert.Equal(2, factory.Calls);
    }

    [Fact]
    public async Task T2_4_資料庫正常時第一次使用建立並快取()
    {
        var rig = Shared.Value.Rig;
        var services = new ServiceCollection().AddSingleton(rig.Db).BuildServiceProvider();
        var counting = new CountingScopeFactory(services.GetRequiredService<IServiceScopeFactory>());
        var provider = new KnowledgeIndexProvider(counting, NullLogger<KnowledgeIndexProvider>.Instance, SeedDir);
        Assert.Equal(0, counting.Calls);
        var a = await provider.GetAsync();
        var b = await provider.GetAsync();
        Assert.Same(a, b);
        Assert.Equal(1, counting.Calls);
        Assert.Equal(Full.Chunks.Count, a.Chunks.Count);
        // 資料庫版本有沿用資訊（規則檔退路沒有）
        Assert.Contains(115, a.Chunks.Single(c => c.Cite == "工業設計學系 114 學年度入學科目表：適用年度").AdmissionYears!);
    }

    #endregion
}
